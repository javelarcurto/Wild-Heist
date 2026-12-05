using System;
using Unity.Netcode;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerNetworkController))]
[RequireComponent(typeof(PlayerInfiltrator))]
public class PlayerPickpocket : NetworkBehaviour
{
    [Header("Animation Integration")]
    [SerializeField] private Animator animator;
    private string pickpocketPrepareBoolParam = "IsPickpocketing";
    private string pickpocketExecuteTriggerParam = "PickpocketExecute";

    private readonly NetworkVariable<bool> isPickpocketing = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private PlayerNetworkController networkController;
    private PlayerInventory playerInventory;
    private PlayerController playerController;
    private PlayerSuspicion playerSuspicion;
    private PlayerInteraction playerInteraction;
    private EnemyPickpocketTarget serverTarget;
    private ulong serverThiefClientId = ulong.MaxValue;
    private float serverStartTime;
    public bool IsPickpocketing => isPickpocketing.Value;

    public event Action<EnemyPickpocketTarget> OnPickpocketStarted;
    public event Action OnPickpocketCancelled;
    public event Action<ItemData> OnPickpocketSucceeded;
    public static event Action<ItemData> OnLocalPickpocketSucceeded;

    private void Awake()
    {
        networkController = GetComponent<PlayerNetworkController>();
        playerInventory = GetComponent<PlayerInventory>();
        playerController = GetComponent<PlayerController>();
        playerSuspicion = GetComponent<PlayerSuspicion>();
        playerInteraction = GetComponent<PlayerInteraction>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isPickpocketing.OnValueChanged += HandleIsPickpocketingChanged;
        ApplyPrepareAnimation(isPickpocketing.Value);
    }

    public override void OnNetworkDespawn()
    {
        isPickpocketing.OnValueChanged -= HandleIsPickpocketingChanged;

        if (IsServer && isPickpocketing.Value)
            CancelPickpocketServer(notifyClient: false);

        ApplyPrepareAnimation(false);
        base.OnNetworkDespawn();
    }

    public override void OnLostOwnership()
    {
        base.OnLostOwnership();

        if (IsServer && isPickpocketing.Value)
            CancelPickpocketServer(notifyClient: false);
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer || !isPickpocketing.Value) return;

        if (networkController == null || networkController.ControllingClientId != serverThiefClientId)
        {
            CancelPickpocketServer(notifyClient: true);
            return;
        }

        if (serverTarget == null || !serverTarget.CanContinuePickpocketServer(gameObject))
            CancelPickpocketServer(notifyClient: true);
    }

    private void HandleIsPickpocketingChanged(bool previous, bool current)
    {
        ApplyPrepareAnimation(current);

        if (current)
            OnPickpocketStarted?.Invoke(serverTarget);
        else
            OnPickpocketCancelled?.Invoke();
    }

    #region Client API

    public void BeginPickpocket(EnemyPickpocketTarget target)
    {
        if (target == null || !IsSpawned) return;
        if (networkController == null || !networkController.IsLocallyControlled) return;
        if (target.NetworkObject == null || !target.NetworkObject.IsSpawned) return;

        BeginPickpocketServerRpc(new NetworkObjectReference(target.NetworkObject));
    }

    public void CancelPickpocket()
    {
        if (!IsSpawned)
            return;

        if (networkController == null || !networkController.IsLocallyControlled)
            return;

        CancelPickpocketServerRpc();
    }

    public void CompletePickpocket(EnemyPickpocketTarget target)
    {
        if (target == null || !IsSpawned)
            return;

        if (networkController == null || !networkController.IsLocallyControlled)
            return;

        if (target.NetworkObject == null || !target.NetworkObject.IsSpawned)
            return;

        CompletePickpocketServerRpc(new NetworkObjectReference(target.NetworkObject));
    }

    #endregion
    #region Server RPCs & Authority

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void BeginPickpocketServerRpc(NetworkObjectReference targetRef, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;
        if (networkController == null || networkController.ControllingClientId != senderId)
            return;

        if (isPickpocketing.Value)
            CancelPickpocketServer(notifyClient: false);

        if (!targetRef.TryGet(out NetworkObject targetNetObj) || !targetNetObj.TryGetComponent<EnemyPickpocketTarget>(out var target))
        {
            NotifyPickpocketCancelledClientRpc(senderId);
            return;
        }

        if (!target.CanStartPickpocketServer(gameObject))
        {
            NotifyPickpocketCancelledClientRpc(senderId);
            return;
        }

        serverTarget = target;
        serverThiefClientId = senderId;
        serverStartTime = Time.time;

        target.BeginThiefServer(NetworkObjectId);
        isPickpocketing.Value = true;
        playerSuspicion?.SetPickpocketingServer(true);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void CancelPickpocketServerRpc(RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        if (networkController == null || networkController.ControllingClientId != senderId) return;
        if (isPickpocketing.Value) CancelPickpocketServer(notifyClient: false);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void CompletePickpocketServerRpc(NetworkObjectReference targetRef, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;
        if (networkController == null || networkController.ControllingClientId != senderId)
            return;

        if (!isPickpocketing.Value || serverTarget == null)
        {
            NotifyPickpocketCancelledClientRpc(senderId);
            return;
        }

        if (!targetRef.TryGet(out NetworkObject targetNetObj) || !targetNetObj.TryGetComponent<EnemyPickpocketTarget>(out var target) || target != serverTarget)
        {
            CancelPickpocketServer(notifyClient: true);
            return;
        }

        float elapsed = Time.time - serverStartTime;
        if (elapsed + 0.15f < target.HoldDuration)
        {
            CancelPickpocketServer(notifyClient: true);
            return;
        }

        if (!target.CanContinuePickpocketServer(gameObject))
        {
            CancelPickpocketServer(notifyClient: true);
            return;
        }

        ItemData stolenItem = target.StealableItem;
        if (stolenItem == null || playerInventory == null || !playerInventory.CanStoreAdditionalItem(stolenItem))
        {
            CancelPickpocketServer(notifyClient: true);
            return;
        }

        int emptySlot = playerInventory.FindFirstEmptySlot();
        if (emptySlot == -1 || (playerController != null && !playerController.CanCarryAdditionalWeight(stolenItem.Weight)))
        {
            CancelPickpocketServer(notifyClient: true);
            return;
        }

        if (!target.TryCompleteStealServer(NetworkObjectId))
        {
            CancelPickpocketServer(notifyClient: true);
            return;
        }

        if (playerInventory.SelectedSlotIndex == emptySlot)
            playerInventory.ClearSelectedSlotServer();

        if (!playerInventory.TryStoreItemServer(emptySlot, stolenItem.ItemId))
        {
            CancelPickpocketServer(notifyClient: true);
            return;
        }

        serverTarget = null;
        serverThiefClientId = ulong.MaxValue;
        isPickpocketing.Value = false;
        playerSuspicion?.SetPickpocketingServer(false);

        NotifyPickpocketSucceededClientRpc(stolenItem.ItemId, senderId);
    }

    public void CancelPickpocketServer(bool notifyClient = true)
    {
        if (!IsServer) return;
        ulong clientToNotify = serverThiefClientId;

        if (serverTarget != null)
        {
            serverTarget.ClearThiefServer(NetworkObjectId);
            serverTarget = null;
        }

        serverThiefClientId = ulong.MaxValue;
        isPickpocketing.Value = false;
        playerSuspicion?.SetPickpocketingServer(false);

        if (notifyClient && clientToNotify != ulong.MaxValue)
            NotifyPickpocketCancelledClientRpc(clientToNotify);
    }

    #endregion
    #region Client RPCs & Animation

    [ClientRpc]
    private void NotifyPickpocketCancelledClientRpc(ulong targetClientId)
    {
        if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClientId != targetClientId) return;
        if (playerInteraction == null) playerInteraction = GetComponent<PlayerInteraction>();

        playerInteraction?.CancelHoldFromExternal();
    }

    [ClientRpc]
    private void NotifyPickpocketSucceededClientRpc(int stolenItemId, ulong thiefClientId)
    {
        TriggerExecuteAnimation();

        ItemData item = ItemRegistry.Instance != null ? ItemRegistry.Instance.GetItem(stolenItemId) : null;
        if (item != null)
        {
            OnPickpocketSucceeded?.Invoke(item);

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == thiefClientId)
                OnLocalPickpocketSucceeded?.Invoke(item);
        }
    }

    private void ApplyPrepareAnimation(bool active)
    {
        if (animator == null || string.IsNullOrEmpty(pickpocketPrepareBoolParam)) return;

        if (HasAnimatorParameter(pickpocketPrepareBoolParam, AnimatorControllerParameterType.Bool))
            animator.SetBool(pickpocketPrepareBoolParam, active);
    }

    private void TriggerExecuteAnimation()
    {
        if (animator == null || string.IsNullOrEmpty(pickpocketExecuteTriggerParam)) return;

        if (HasAnimatorParameter(pickpocketExecuteTriggerParam, AnimatorControllerParameterType.Trigger))
            animator.SetTrigger(pickpocketExecuteTriggerParam);
    }

    private bool HasAnimatorParameter(string paramName, AnimatorControllerParameterType type)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return false;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name == paramName && parameters[i].type == type)
                return true;
        }

        return false;
    }

    #endregion
}