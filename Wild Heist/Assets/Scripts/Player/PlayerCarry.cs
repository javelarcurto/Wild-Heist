using Unity.Netcode;
using UnityEngine;

public class PlayerCarry : NetworkBehaviour
{
    #region Settings & References

    [Header("Hold Settings")]
    [SerializeField] private Transform carryHoldPoint;
    [SerializeField] private float maxPickupDistance = 3.5f;
    [SerializeField] private Vector3 defaultHoldLocalPosition = new Vector3(0f, 0.7f, 1.2f);
    [SerializeField] private Vector3 defaultDropOffset = new Vector3(0f, 0.2f, 1.2f);

    private readonly NetworkVariable<ulong> carriedNetworkObjectId = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public Transform CarryHoldPoint => carryHoldPoint;
    public bool IsCarrying() => carriedNetworkObjectId.Value != 0;
    public ulong CarriedObjectId => carriedNetworkObjectId.Value;

    #endregion
    #region Initialization

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (carryHoldPoint == null)
        {
            Transform foundHoldPoint = transform.Find("HoldPoint");
            if (foundHoldPoint != null)
                carryHoldPoint = foundHoldPoint;
            
            else
            {
                GameObject newHoldPoint = new GameObject("HoldPoint");
                newHoldPoint.transform.SetParent(transform);
                newHoldPoint.transform.localPosition = defaultHoldLocalPosition;
                newHoldPoint.transform.localRotation = Quaternion.identity;
                carryHoldPoint = newHoldPoint.transform;
            }
        }
    }

    #endregion
    #region Pickup & Drop

    public void TryPickup(Carryable carryable)
    {
        if (carryable == null || IsCarrying())
            return;

        if (TryGetComponent<PlayerController>(out var pc) && pc.IsLocallyControlled)
            RequestPickupServerRpc(carryable.NetworkObjectId);
    }

    public void Drop()
    {
        if (!IsCarrying())
            return;

        if (TryGetComponent<PlayerController>(out var pc) && pc.IsLocallyControlled)
            RequestDropServerRpc();
    }

    public Carryable GetCarriedObject()
    {
        if (carriedNetworkObjectId.Value != 0 && NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carriedNetworkObjectId.Value, out var netObj))
            return netObj.GetComponent<Carryable>();

        return null;
    }

    public void ClearCarriedObjectServer()
    {
        if (!IsServer)
            return;

        carriedNetworkObjectId.Value = 0;
    }

    #endregion
    #region Server Validation & RPCs

    [ServerRpc]
    private void RequestPickupServerRpc(ulong targetObjectId, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (IsCarrying())
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetObjectId, out var targetNetObj))
            return;

        if (!targetNetObj.TryGetComponent<Carryable>(out var carryable))
            return;

        if (carryable.IsCarried)
            return;

        float distance = Vector3.Distance(transform.position, carryable.transform.position);
        if (distance > maxPickupDistance + 1.0f)
            return;

        if (carryable.Pickup(this))
            carriedNetworkObjectId.Value = targetObjectId;
    }

    [ServerRpc]
    private void RequestDropServerRpc(ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (!IsCarrying())
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carriedNetworkObjectId.Value, out var targetNetObj))
        {
            carriedNetworkObjectId.Value = 0;
            return;
        }

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable))
        {
            Vector3 dropPos = transform.position + transform.forward * defaultDropOffset.z + Vector3.up * defaultDropOffset.y;

            if (Physics.Raycast(dropPos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                dropPos.y = hit.point.y + 0.1f;

            carryable.Drop(dropPos, transform.rotation);
        }

        carriedNetworkObjectId.Value = 0;
    }

    #endregion
}