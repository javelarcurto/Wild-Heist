using Unity.Netcode;
using UnityEngine;

public class PlayerCarry : NetworkBehaviour
{
    #region Settings & References

    [Header("Hold Settings")]
    [SerializeField] private Transform carryHoldPoint;
    [SerializeField] private float maxPickupDistance = 3.5f;
    [SerializeField] private Vector3 defaultHoldLocalPosition = new Vector3(0f, 0.7f, 1.2f);
    [SerializeField] private Vector3 defaultDropOffset = new Vector3(0f, 0.2f, 1.5f);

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

    public void SetCarriedObjectServer(ulong networkObjectId)
    {
        if (!IsServer)
            return;

        carriedNetworkObjectId.Value = networkObjectId;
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

        if (!targetNetObj.TryGetComponent<Carryable>(out var carryable) || !carryable.enabled)
            return;

        if (targetNetObj.TryGetComponent<DraggableProp>(out _))
            return;

        if (carryable.IsCarried)
            return;

        Collider targetCollider = carryable.GetComponent<Collider>();
        float distance = targetCollider != null ? Vector3.Distance(transform.position, targetCollider.ClosestPoint(transform.position)) : Vector3.Distance(transform.position, carryable.transform.position);

        if (distance > maxPickupDistance + 1.5f)
            return;

        if (carryable.Pickup(this))
            carriedNetworkObjectId.Value = targetObjectId;
        else
            Debug.LogWarning($"[{nameof(PlayerCarry)}] Pickup FAILED.");
    }

    [ServerRpc]
    private void RequestDropServerRpc(ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        ForceDropServer();
    }

    public void ForceDropServer()
    {
        if (!IsServer || !IsCarrying())
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carriedNetworkObjectId.Value, out var targetNetObj))
        {
            carriedNetworkObjectId.Value = 0;
            return;
        }

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable))
        {
            Vector3 dropPos = CalculateSafeDropPosition(carryable);
            carryable.Drop(dropPos, transform.rotation);
        }

        carriedNetworkObjectId.Value = 0;
    }

    private Vector3 CalculateSafeDropPosition(Carryable carryable)
    {
        Collider playerCol = GetComponent<Collider>();
        float playerRadius = (playerCol is CapsuleCollider cap) ? cap.radius * transform.lossyScale.x : 0.6f;

        Collider itemCol = carryable.GetComponent<Collider>();
        float itemExtents = 0.5f;
        if (itemCol != null)
        {
            Vector3 ext = itemCol.bounds.extents;
            itemExtents = Mathf.Max(ext.x, ext.z);
        }

        float minForwardDistance = playerRadius + itemExtents + 0.3f;
        float forwardDist = Mathf.Max(defaultDropOffset.z, minForwardDistance);
        float[] angles = new float[] { 0f, 30f, -30f, 60f, -60f };

        Vector3 bestPos = transform.position + transform.forward * forwardDist + Vector3.up * defaultDropOffset.y;

        for (int i = 0; i < angles.Length; i++)
        {
            Quaternion rot = Quaternion.Euler(0f, angles[i], 0f);
            Vector3 dir = rot * transform.forward;
            Vector3 candidatePos = transform.position + dir * forwardDist + Vector3.up * defaultDropOffset.y;

            if (Physics.Raycast(candidatePos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
                candidatePos.y = hit.point.y + 0.1f;

            if (playerCol != null)
            {
                float checkRadius = Mathf.Max(itemExtents * 0.7f, 0.3f);
                Collider[] overlaps = Physics.OverlapSphere(candidatePos + Vector3.up * 0.2f, checkRadius, ~0, QueryTriggerInteraction.Ignore);
                bool collidesWithPlayer = false;
                for (int j = 0; j < overlaps.Length; j++)
                {
                    if (overlaps[j] == playerCol || overlaps[j].transform.IsChildOf(transform))
                    {
                        collidesWithPlayer = true;
                        break;
                    }
                }

                if (!collidesWithPlayer)
                {
                    bestPos = candidatePos;
                    break;
                }
            }
            else
            {
                bestPos = candidatePos;
                break;
            }
        }

        return bestPos;
    }

    #endregion
}