using Unity.Netcode;
using UnityEngine;

public class ElevatorControl : NetworkBehaviour
{
    [SerializeField] private Elevator elevator;
    [SerializeField] private Transform floorLevel;

    private Interactable interactable;

    private void Awake()
    {
        interactable = GetComponent<Interactable>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (interactable != null)
            interactable.OnInteracted.AddListener(CallElevator);
    }

    public override void OnNetworkDespawn()
    {
        if (interactable != null)
            interactable.OnInteracted.RemoveListener(CallElevator);

        base.OnNetworkDespawn();
    }

    public void CallElevator(GameObject interactor)
    {

        if (IsServer)
            elevator.ElevatorCall(floorLevel.position, this);
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        elevator.ElevatorCall(floorLevel.position, this);
    }
}
