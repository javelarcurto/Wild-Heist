using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(HoldInteractable))]
public class Door : NetworkBehaviour
{
    private readonly NetworkVariable<bool> isLocked = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private HoldInteractable holdInteractable;
    private Rigidbody rb;

    public bool IsLocked => isLocked.Value;

    private void Awake()
    {
        holdInteractable = GetComponent<HoldInteractable>();
        rb = GetComponent<Rigidbody>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (holdInteractable != null)
            holdInteractable.OnHoldCompleted.AddListener(AttemptOpenDoor);

        isLocked.OnValueChanged += HandleLockStateChanged;
        ApplyDoorLockState(isLocked.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (holdInteractable != null)
            holdInteractable.OnHoldCompleted.RemoveListener(AttemptOpenDoor);

        isLocked.OnValueChanged -= HandleLockStateChanged;
        base.OnNetworkDespawn();
    }

    private void HandleLockStateChanged(bool previousValue, bool newValue)
    {
        ApplyDoorLockState(newValue);
    }

    private void ApplyDoorLockState(bool locked)
    {
        if (holdInteractable != null)
            holdInteractable.IsInteractable = locked;

        if (rb != null)
        {
            if (IsServer)
                rb.isKinematic = locked;
            else
                rb.isKinematic = true;
        }
    }

    public void AttemptOpenDoor(GameObject interactor)
    {
        if (!isLocked.Value)
            return;

        if (IsServer)
            Unlock();
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (!isLocked.Value)
            return;

        Unlock();
    }

    public void Unlock()
    {
        if (!IsServer)
            return;

        isLocked.Value = false;
        //TODO add click sound
    }
}