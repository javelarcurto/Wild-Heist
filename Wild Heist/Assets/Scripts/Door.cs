using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(HoldInteractable))]
public class Door : NetworkBehaviour
{
    private bool isLocked = true;
    private HoldInteractable holdInteractable;
    private Rigidbody rb;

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
    }

    public override void OnNetworkDespawn()
    {
        if (holdInteractable != null)
            holdInteractable.OnHoldCompleted.RemoveListener(AttemptOpenDoor);

        base.OnNetworkDespawn();
    }

    public void AttemptOpenDoor(GameObject interactor)
    {
        if (!isLocked)
            return;

        if (IsServer)
            Unlock();
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (!isLocked)
            return;

        Unlock();
    }

    public void Unlock()
    {
        isLocked = false;
        rb.isKinematic = false;
        holdInteractable.IsInteractable = false;
        //TODO add click sound
    }
}
