using UnityEngine;
using Unity.Netcode;
[RequireComponent(typeof(Interactable))]
public class DigitalPanel : NetworkBehaviour
{
    private bool isLocked = true;
    private Interactable interactable;
    [SerializeField] private Rigidbody doorRb;

    private void Awake()
    {
        interactable = GetComponent<Interactable>();
        if (doorRb == null )
        {
            Debug.LogError(name + " door unlinked");
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (interactable != null)
            interactable.OnInteracted.AddListener(AttemptOpenDoor);
    }

    public override void OnNetworkDespawn()
    {
        if (interactable != null)
            interactable.OnInteracted.RemoveListener(AttemptOpenDoor);

        base.OnNetworkDespawn();
    }

    public void AttemptOpenDoor(GameObject interactor)
    {
        if (!isLocked)
            return;

        if (IsServer)
            UnlockDoor();
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (!isLocked)
            return;

        UnlockDoor();
    }

    public void UnlockDoor()
    {
        isLocked = false;
        doorRb.isKinematic = false;
        interactable.IsInteractable = false;
        //TODO add digital conclude sound
    }
}
