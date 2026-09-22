using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(Interactable))]
public class DigitalPanel : NetworkBehaviour
{
    private readonly NetworkVariable<bool> isLocked = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private Interactable interactable;
    [SerializeField] private DoorController targetDoor;
    [SerializeField] private Rigidbody doorRb;

    public bool IsLocked => isLocked.Value;

    private void Awake()
    {
        interactable = GetComponent<Interactable>();

        if (targetDoor == null && doorRb != null)
            targetDoor = doorRb.GetComponent<DoorController>();

        if (targetDoor == null && doorRb == null)
        {
            Debug.LogError(name + " door unlinked");
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (interactable != null)
            interactable.OnInteracted.AddListener(AttemptOpenDoor);

        isLocked.OnValueChanged += HandleLockStateChanged;
        ApplyPanelState(isLocked.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (interactable != null)
            interactable.OnInteracted.RemoveListener(AttemptOpenDoor);

        isLocked.OnValueChanged -= HandleLockStateChanged;
        base.OnNetworkDespawn();
    }

    private void HandleLockStateChanged(bool previousValue, bool newValue)
    {
        ApplyPanelState(newValue);
    }

    private void ApplyPanelState(bool locked)
    {
        if (interactable != null)
            interactable.IsInteractable = locked;
    }

    public void AttemptOpenDoor(GameObject interactor)
    {
        if (!isLocked.Value)
            return;

        if (IsServer)
            UnlockDoor();
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (!isLocked.Value)
            return;

        UnlockDoor();
    }

    public void UnlockDoor()
    {
        if (!IsServer)
            return;

        isLocked.Value = false;

        if (targetDoor != null)
            targetDoor.Unlock();
        
        else if (doorRb != null)
        {
            if (doorRb.TryGetComponent<DoorController>(out var door))
                door.Unlock();
            
            else
                doorRb.isKinematic = false;
        }

        //TODO add digital conclude sound
    }
}