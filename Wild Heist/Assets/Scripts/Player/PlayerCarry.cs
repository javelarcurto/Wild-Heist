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
    private readonly NetworkVariable<ulong> coopCarriedObjectId = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public Transform CarryHoldPoint => carryHoldPoint;
    public bool IsCarrying() => carriedNetworkObjectId.Value != 0;
    public ulong CarriedObjectId => carriedNetworkObjectId.Value;
    public bool IsCoopCarrying() => coopCarriedObjectId.Value != 0;

    public bool IsWaitingForCoopCarry
    {
        get
        {
            if (coopCarriedObjectId.Value == 0) return false;
            var carryable = GetCoopCarriedObject();
            return carryable != null && carryable.IsCoopWaiting;
        }
    }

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

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            if (IsCoopCarrying())
            {
                var coopCarryable = GetCoopCarriedObject();
                if (coopCarryable != null)
                    coopCarryable.OnCoopCarrierRemoved(NetworkObjectId);
                else
                    ClearCoopCarryingServer();
            }

            if (IsCarrying())
                ForceDropServer();
        }

        base.OnNetworkDespawn();
    }

    #endregion
    #region Pickup & Drop

    public void TryPickup(Carryable carryable)
    {
        if (carryable == null || IsCarrying() || IsCoopCarrying())
            return;

        if (TryGetComponent<PlayerController>(out var pc) && pc.IsLocallyControlled)
            RequestPickupServerRpc(carryable.NetworkObjectId);
    }

    public void Drop()
    {
        if (!IsCarrying() && !IsCoopCarrying())
            return;

        if (TryGetComponent<PlayerInteraction>(out var interaction))
            interaction.CancelHoldFromExternal();

        if (TryGetComponent<PlayerController>(out var pc) && pc.IsLocallyControlled)
            RequestDropServerRpc();
    }

    public void Throw(float chargeNormalized, Vector3 aimDirection)
    {
        if (!IsCarrying() || IsCoopCarrying())
            return;

        if (TryGetComponent<PlayerInteraction>(out var interaction))
            interaction.CancelHoldFromExternal();

        if (TryGetComponent<PlayerController>(out var pc) && pc.IsLocallyControlled)
            RequestThrowServerRpc(Mathf.Clamp01(chargeNormalized), aimDirection);
    }

    public Carryable GetCarriedObject()
    {
        if (carriedNetworkObjectId.Value != 0 && NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carriedNetworkObjectId.Value, out var netObj))
            return netObj.GetComponent<Carryable>();

        return null;
    }

    public Carryable GetCoopCarriedObject()
    {
        if (coopCarriedObjectId.Value != 0 && NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(coopCarriedObjectId.Value, out var netObj))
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

    public void SetCoopCarryingServer(ulong objectNetworkId)
    {
        if (!IsServer)
            return;

        coopCarriedObjectId.Value = objectNetworkId;
    }

    public void ClearCoopCarryingServer()
    {
        if (!IsServer)
            return;

        coopCarriedObjectId.Value = 0;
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

        if (carryable.IsCarried && !carryable.IsCoopWaiting)
            return;

        Collider targetCollider = carryable.GetComponent<Collider>();
        float distance = targetCollider != null ? Vector3.Distance(transform.position, targetCollider.ClosestPoint(transform.position)) : Vector3.Distance(transform.position, carryable.transform.position);

        if (distance > maxPickupDistance + 1.5f)
            return;

        if (carryable.IsCoopWaiting)
        {
            if (IsCoopCarrying())
                return;

            if (carryable.TryJoinCoopCarry(this))
                Debug.Log($"[{nameof(PlayerCarry)}] Successfully joined cooperative carry for '{carryable.name}'.");
            else
                Debug.LogWarning($"[{nameof(PlayerCarry)}] Failed to join cooperative carry for '{carryable.name}'.");
            
            return;
        }

        if (carryable.Pickup(this))
        {
            carriedNetworkObjectId.Value = targetObjectId;
            return;
        }

        if (carryable.GetCanBeCooperativelyCarried() && !IsCoopCarrying())
        {
            if (carryable.TryStartCoopCarry(this))
                Debug.Log($"[{nameof(PlayerCarry)}] Started cooperative carry waiting for '{carryable.name}'.");
            else
                Debug.LogWarning($"[{nameof(PlayerCarry)}] Cannot start cooperative carry for '{carryable.name}'.");
            
            return;
        }
    }

    [ServerRpc]
    private void RequestDropServerRpc(ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;

        if (IsCoopCarrying())
        {
            var coopCarryable = GetCoopCarriedObject();
            if (coopCarryable != null)
            {
                if (coopCarryable.IsCoopWaiting)
                    coopCarryable.CancelCoopWaiting();
                else if (coopCarryable.IsCoopCarrying)
                    coopCarryable.EndCoopCarry("Player dropped");
            }
            else
                ClearCoopCarryingServer();
            
            return;
        }

        ForceDropServer();
    }

    [ServerRpc]
    private void RequestThrowServerRpc(float chargeNormalized, Vector3 aimDirection, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (IsCoopCarrying() || !IsCarrying())
            return;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carriedNetworkObjectId.Value, out var targetNetObj))
        {
            carriedNetworkObjectId.Value = 0;
            return;
        }

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable))
        {
            float weight = carryable.GetWeight();
            Vector3 releasePos = ThrowPhysicsUtility.CalculateSafeThrowReleasePosition(transform, GetComponent<Collider>(), carryHoldPoint, carryable.GetComponent<Collider>());
            Vector3 throwVelocity = ThrowPhysicsUtility.CalculateThrowVelocity(aimDirection, transform.forward, chargeNormalized, weight);
            Vector3 throwAngularVelocity = ThrowPhysicsUtility.CalculateThrowAngularVelocity(transform, chargeNormalized, weight);

            carryable.Throw(releasePos, transform.rotation, throwVelocity, throwAngularVelocity);
        }

        carriedNetworkObjectId.Value = 0;
    }

    public void ForceDropServer()
    {
        if (!IsServer)
            return;

        if (IsCoopCarrying())
        {
            var coopCarryable = GetCoopCarriedObject();
            if (coopCarryable != null)
            {
                if (coopCarryable.IsCoopWaiting)
                    coopCarryable.CancelCoopWaiting();
                else if (coopCarryable.IsCoopCarrying)
                    coopCarryable.EndCoopCarry("Carrier force-dropped");
            }
            else
                ClearCoopCarryingServer();
        }

        if (!IsCarrying())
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