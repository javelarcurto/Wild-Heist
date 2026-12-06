using UnityEngine.Serialization;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(NetworkTransform))]
[RequireComponent(typeof(NetworkRigidbody))]
public class Carryable : NetworkBehaviour
{
    #region Settings & References

    [Header("Carry Offsets")]
    [SerializeField] private Vector3 carryPositionOffset = Vector3.zero;
    [SerializeField] private Vector3 carryRotationOffset = Vector3.zero;

    [Header("Physics Components")]
    [SerializeField] private Rigidbody objectRigidbody;
    [SerializeField] private Collider objectCollider;

    [Header("Object Properties")]
    [SerializeField] private bool canBePushed = true;
    [SerializeField] private bool canBeCarried = true;

    [Header("Drop Physics")]
    [SerializeField] private float safeDropIgnoreDuration = 0.35f;

    [Header("Noise")]
    [SerializeField] private NoiseProfile carryNoiseProfile;

    [Header("Suspicion")]
    [SerializeField] private bool isSuspiciousToCarry = true;

    [Header("Cooperative Transport")]
    [SerializeField] private float maxCoopSeparation = 4.5f;

    private const float GenericPropDefaultWeight = 1f;
    private readonly NetworkVariable<ulong> carrierNetworkObjectId = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isCoopWaiting = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isCoopCarrying = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<ulong> coopCarrierAId = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<ulong> coopCarrierBId = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public bool IsCarried => carrierNetworkObjectId.Value != 0;
    public ulong CarrierNetworkObjectId => carrierNetworkObjectId.Value;
    public Vector3 CarryPositionOffset => carryPositionOffset;
    public Vector3 CarryRotationOffset => carryRotationOffset;
    public bool CanBePushed => canBePushed;
    public bool CanBeCarried => canBeCarried;
    public float ObjectMass => objectRigidbody != null ? objectRigidbody.mass : (TryGetComponent<Rigidbody>(out var rb) ? rb.mass : 1f);
    public NoiseProfile CarryNoiseProfile => carryNoiseProfile;
    public bool IsSuspiciousToCarry => isSuspiciousToCarry;
    public float Weight => GetWeight();
    public int PickupWeightRequirement => Mathf.RoundToInt(GetWeight());
    public float MaxCoopSeparation => maxCoopSeparation;

    public bool IsCoopWaiting => isCoopWaiting.Value;
    public bool IsCoopCarrying => isCoopCarrying.Value;
    public ulong CoopCarrierAId => coopCarrierAId.Value;
    public ulong CoopCarrierBId => coopCarrierBId.Value;

    private PlayerCarry currentCarrier;
    private PlayerCarry coopCarrierA;
    private PlayerCarry coopCarrierB;
    private Coroutine safeDropCoroutine;
    private Renderer[] cachedRenderers;
    private Color[] originalColors;
    private bool hasCachedColors;

    #endregion
    #region Network Lifecycle

    private LootObject cachedTreasureItem;
    private StorableItem cachedStorableItem;

    private void Awake()
    {
        if (objectRigidbody == null)
            objectRigidbody = GetComponent<Rigidbody>();

        if (objectCollider == null)
            objectCollider = GetComponent<Collider>();

        cachedTreasureItem = GetComponent<LootObject>();
        cachedStorableItem = GetComponent<StorableItem>();
        RejectIfDraggableConfigured();
        CacheRenderers();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (GetComponent<DraggableProp>() != null)
            Debug.LogError($"[{nameof(Carryable)}] '{name}' also has {nameof(DraggableProp)}. Use one or the other, never both.", this);
    }
#endif

    private void RejectIfDraggableConfigured()
    {
        if (GetComponent<DraggableProp>() == null)
            return;

        enabled = false;
    }

    public float GetWeight()
    {
        if (cachedTreasureItem == null)
            cachedTreasureItem = GetComponent<LootObject>();

        if (cachedTreasureItem != null)
        {
            if (cachedTreasureItem.ItemData != null)
                return cachedTreasureItem.ItemData.Weight;

            return GenericPropDefaultWeight;
        }

        if (cachedStorableItem == null)
            cachedStorableItem = GetComponent<StorableItem>();

        if (cachedStorableItem != null)
        {
            if (cachedStorableItem.Definition != null)
                return cachedStorableItem.Definition.Weight;

            return GenericPropDefaultWeight;
        }

        return GenericPropDefaultWeight;
    }

    public bool GetCanBeCooperativelyCarried()
    {
        if (cachedTreasureItem == null)
            cachedTreasureItem = GetComponent<LootObject>();

        if (cachedTreasureItem != null && cachedTreasureItem.ItemData != null)
            return cachedTreasureItem.ItemData.CanBeCoopCarried;

        if (cachedStorableItem == null)
            cachedStorableItem = GetComponent<StorableItem>();

        if (cachedStorableItem != null && cachedStorableItem.Definition != null)
            return cachedStorableItem.Definition.CanBeCoopCarried;

        return false;
    }

    public float ResolveMass()
    {
        if (objectRigidbody != null)
            return objectRigidbody.mass;

        if (TryGetComponent<Rigidbody>(out var rb))
            return rb.mass;

        return 1f;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (objectRigidbody == null)
            objectRigidbody = GetComponent<Rigidbody>();

        if (objectCollider == null)
            objectCollider = GetComponent<Collider>();

        carrierNetworkObjectId.OnValueChanged += HandleCarrierChanged;
        isCoopWaiting.OnValueChanged += HandleCoopWaitingChanged;

        if (carrierNetworkObjectId.Value != 0)
            UpdateCarrierReference(carrierNetworkObjectId.Value);
        else
            ApplyCarriedPhysicsState(false);

        if (isCoopWaiting.Value)
            ApplyCoopWaitingVisual(true);
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            if (isCoopCarrying.Value || isCoopWaiting.Value)
                EndCoopCarry("Object despawned");

            if (currentCarrier != null)
                currentCarrier.ClearCarriedObjectServer();
        }

        carrierNetworkObjectId.OnValueChanged -= HandleCarrierChanged;
        isCoopWaiting.OnValueChanged -= HandleCoopWaitingChanged;
        ApplyCoopWaitingVisual(false);

        base.OnNetworkDespawn();
    }

    #endregion
    #region Synchronization & Physics

    private void HandleCarrierChanged(ulong previousCarrierId, ulong newCarrierId)
    {
        UpdateCarrierReference(newCarrierId);
    }

    private void HandleCoopWaitingChanged(bool previousState, bool newState)
    {
        ApplyCoopWaitingVisual(newState);
    }

    private void UpdateCarrierReference(ulong carrierId)
    {
        if (carrierId != 0 && NetworkManager.Singleton != null && NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carrierId, out var netObj))
        {
            currentCarrier = netObj.GetComponent<PlayerCarry>();
            ApplyCarriedPhysicsState(true);
        }
        else
        {
            currentCarrier = null;
            ApplyCarriedPhysicsState(false);
        }
    }

    private void ApplyCarriedPhysicsState(bool isBeingCarried)
    {
        if (objectRigidbody != null)
        {
            if (isBeingCarried)
            {
                if (!objectRigidbody.isKinematic)
                {
                    objectRigidbody.linearVelocity = Vector3.zero;
                    objectRigidbody.angularVelocity = Vector3.zero;
                }

                objectRigidbody.isKinematic = true;
                objectRigidbody.useGravity = false;
            }
            else
            {
                if (!objectRigidbody.isKinematic)
                {
                    objectRigidbody.linearVelocity = Vector3.zero;
                    objectRigidbody.angularVelocity = Vector3.zero;
                }

                objectRigidbody.isKinematic = !IsServer;
                objectRigidbody.useGravity = IsServer;
            }
        }

        if (objectCollider != null)
            objectCollider.isTrigger = isBeingCarried;
    }

    #endregion
    #region Pickup & Drop Logic

    public bool Pickup(PlayerCarry carrier)
    {
        if (!IsServer || !enabled || IsCarried || carrier == null)
            return false;

        if (TryGetComponent<DraggableProp>(out _))
            return false;
            
        if (!canBeCarried)
            return false;

        if (carrier.TryGetComponent<PlayerController>(out var playerController))
        {
            float weight = GetWeight();
            bool canCarry = playerController.CanCarry(weight);
            if (!canCarry)
                return false; 
        }

        currentCarrier = carrier;
        carrierNetworkObjectId.Value = carrier.NetworkObjectId;
        ApplyCarriedPhysicsState(true);

        return true;
    }

    public virtual void Drop(Vector3 dropPosition, Quaternion dropRotation)
    {
        ReleaseFromCarrier(dropPosition, dropRotation, Vector3.zero, Vector3.zero);
    }

    public virtual void Throw(Vector3 releasePosition, Quaternion releaseRotation, Vector3 linearVelocity, Vector3 angularVelocity)
    {
        ReleaseFromCarrier(releasePosition, releaseRotation, linearVelocity, angularVelocity);
    }

    protected void ReleaseFromCarrier(Vector3 releasePosition, Quaternion releaseRotation, Vector3 linearVelocity, Vector3 angularVelocity)
    {
        if (!IsServer || !IsCarried)
            return;

        ulong prevCarrierId = carrierNetworkObjectId.Value;
        Collider carrierCollider = (currentCarrier != null) ? currentCarrier.GetComponent<Collider>() : null;

        currentCarrier = null;
        carrierNetworkObjectId.Value = 0;

        if (TryGetComponent<NetworkTransform>(out var netTransform) && netTransform.CanCommitToTransform)
            netTransform.Teleport(releasePosition, releaseRotation, transform.localScale);
        else
            transform.SetPositionAndRotation(releasePosition, releaseRotation);

        ApplyCarriedPhysicsState(false);

        if (objectRigidbody != null && IsServer)
        {
            objectRigidbody.linearVelocity = linearVelocity;
            objectRigidbody.angularVelocity = angularVelocity;
        }

        if (carrierCollider != null)
            StartSafeDropWindow(carrierCollider);

        if (prevCarrierId != 0)
            NotifyDroppedClientRpc(prevCarrierId);
    }

    [ClientRpc]
    protected virtual void NotifyDroppedClientRpc(ulong carrierNetObjectId)
    {
        if (IsServer) return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carrierNetObjectId, out var carrierObj))
        {
            if (carrierObj.TryGetComponent<Collider>(out var playerCol))
                StartSafeDropWindow(playerCol);
        }
    }

    public void StartSafeDropWindow(Collider playerCollider)
    {
        if (playerCollider == null)
            return;

        if (objectCollider == null)
            objectCollider = GetComponent<Collider>();

        if (objectCollider == null)
            return;

        if (safeDropCoroutine != null)
            StopCoroutine(safeDropCoroutine);

        safeDropCoroutine = StartCoroutine(SafeDropIgnoreRoutine(playerCollider));
    }

    private System.Collections.IEnumerator SafeDropIgnoreRoutine(Collider playerCollider)
    {
        if (playerCollider != null && objectCollider != null)
            Physics.IgnoreCollision(playerCollider, objectCollider, true);

        yield return new WaitForSeconds(safeDropIgnoreDuration);

        if (playerCollider != null && objectCollider != null)
            Physics.IgnoreCollision(playerCollider, objectCollider, false);

        safeDropCoroutine = null;
    }

    #endregion
    #region Cooperative Carry Logic

    public bool TryStartCoopCarry(PlayerCarry carrier)
    {
        if (!IsServer || !enabled || carrier == null)
            return false;

        if (IsCarried || isCoopWaiting.Value || isCoopCarrying.Value)
            return false;

        if (!GetCanBeCooperativelyCarried())
            return false;

        if (!canBeCarried)
            return false;

        if (TryGetComponent<DraggableProp>(out _))
            return false;

        if (carrier.TryGetComponent<PlayerController>(out var pc) && pc.CarryCapacity <= 0)
            return false;

        int cap = carrier.TryGetComponent<PlayerController>(out var cpc) ? cpc.CarryCapacity : 0;
        coopCarrierA = carrier;
        coopCarrierAId.Value = carrier.NetworkObjectId;
        isCoopWaiting.Value = true;
        carrier.SetCoopCarryingServer(NetworkObjectId);

        return true;
    }

    public bool TryJoinCoopCarry(PlayerCarry carrier)
    {
        if (!IsServer || carrier == null)
            return false;

        if (!isCoopWaiting.Value || isCoopCarrying.Value)
            return false;

        if (carrier.NetworkObjectId == coopCarrierAId.Value)
            return false;

        if (coopCarrierA == null || !ResolveCarrier(coopCarrierAId.Value, out coopCarrierA))
        {
            EndCoopCarry("Carrier A disconnected");
            return false;
        }

        float distance = Vector3.Distance(coopCarrierA.transform.position, carrier.transform.position);
        if (distance > maxCoopSeparation)
            return false;

        float itemWeight = GetWeight();
        float combinedCapacity = 0f;
        int capA = 0, capB = 0;

        if (coopCarrierA.TryGetComponent<PlayerController>(out var pcA))
        {
            capA = pcA.CarryCapacity;
            combinedCapacity += capA;
        }

        if (carrier.TryGetComponent<PlayerController>(out var pcB))
        {
            capB = pcB.CarryCapacity;
            combinedCapacity += capB;
        }

        if (itemWeight > combinedCapacity + 0.001f)
            return false;

        coopCarrierB = carrier;
        coopCarrierBId.Value = carrier.NetworkObjectId;
        isCoopWaiting.Value = false;
        isCoopCarrying.Value = true;

        currentCarrier = coopCarrierA;
        carrierNetworkObjectId.Value = coopCarrierAId.Value;
        ApplyCarriedPhysicsState(true);

        carrier.SetCoopCarryingServer(NetworkObjectId);
        coopCarrierA.SetCoopCarryingServer(NetworkObjectId);

        return true;
    }

    public void EndCoopCarry(string reason)
    {
        if (!IsServer)
            return;

        PlayerCarry carrierACopy = coopCarrierA;
        PlayerCarry carrierBCopy = coopCarrierB;

        coopCarrierA = null;
        coopCarrierB = null;
        coopCarrierAId.Value = 0;
        coopCarrierBId.Value = 0;
        isCoopWaiting.Value = false;
        isCoopCarrying.Value = false;

        if (carrierACopy != null)
            carrierACopy.ClearCoopCarryingServer();

        if (carrierBCopy != null)
            carrierBCopy.ClearCoopCarryingServer();

        if (IsCarried)
        {
            currentCarrier = null;
            carrierNetworkObjectId.Value = 0;
            ApplyCarriedPhysicsState(false);

            if (objectRigidbody != null)
            {
                objectRigidbody.linearVelocity = Vector3.zero;
                objectRigidbody.angularVelocity = Vector3.zero;
            }

            if (carrierACopy != null)
            {
                Collider colA = carrierACopy.GetComponent<Collider>();
                if (colA != null)
                    StartSafeDropWindow(colA);
            }

            if (carrierBCopy != null)
            {
                Collider colB = carrierBCopy.GetComponent<Collider>();
                if (colB != null)
                    StartSafeDropWindow(colB);
            }
        }

        if (TryGetComponent<SoundEmitter>(out var emitter))
            emitter.EmitServer(emitter.DefaultNoise, transform.position);
        else if (carrierACopy != null && carrierACopy.TryGetComponent<SoundEmitter>(out var playerEmitter))
            playerEmitter.EmitServer(35f, transform.position);
    }

    public void CancelCoopWaiting()
    {
        if (!IsServer || !isCoopWaiting.Value)
            return;

        if (coopCarrierA != null)
            coopCarrierA.ClearCoopCarryingServer();

        coopCarrierA = null;
        coopCarrierAId.Value = 0;
        isCoopWaiting.Value = false;
    }

    public void OnCoopCarrierRemoved(ulong removedCarrierNetObjectId)
    {
        if (!IsServer)
            return;

        if (isCoopWaiting.Value && coopCarrierAId.Value == removedCarrierNetObjectId)
        {
            CancelCoopWaiting();
            return;
        }

        if (isCoopCarrying.Value)
        {
            if (coopCarrierAId.Value == removedCarrierNetObjectId || coopCarrierBId.Value == removedCarrierNetObjectId)
                EndCoopCarry("Carrier disconnected or removed");
        }
    }

    private bool ResolveCarrier(ulong networkObjectId, out PlayerCarry carrier)
    {
        carrier = null;
        if (NetworkManager.Singleton == null)
            return false;

        if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var netObj))
            return false;

        carrier = netObj.GetComponent<PlayerCarry>();
        return carrier != null;
    }

    #endregion
    #region Visual Feedback

    private void CacheRenderers()
    {
        if (hasCachedColors) return;
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        if (cachedRenderers != null && cachedRenderers.Length > 0)
        {
            originalColors = new Color[cachedRenderers.Length];
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null && cachedRenderers[i].material != null && cachedRenderers[i].material.HasProperty("_Color"))
                    originalColors[i] = cachedRenderers[i].material.color;
                else
                    originalColors[i] = Color.white;
            }
            hasCachedColors = true;
        }
    }

    private void ApplyCoopWaitingVisual(bool isWaiting)
    {
        CacheRenderers();
        if (cachedRenderers == null || !hasCachedColors) return;

        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            if (cachedRenderers[i] != null && cachedRenderers[i].material != null && cachedRenderers[i].material.HasProperty("_Color"))
            {
                if (isWaiting)
                {
                    Color waitingColor = Color.Lerp(originalColors[i], Color.yellow, 0.4f);
                    cachedRenderers[i].material.color = waitingColor;
                }
                else
                    cachedRenderers[i].material.color = originalColors[i];
            }
        }
    }

    #endregion
    #region Follow Carrier Transform

    private void LateUpdate()
    {
        if (isCoopCarrying.Value)
        {
            UpdateCoopPosition();
            return;
        }

        if (IsCarried)
        {
            if (currentCarrier == null && carrierNetworkObjectId.Value != 0)
                UpdateCarrierReference(carrierNetworkObjectId.Value);

            if (currentCarrier != null && currentCarrier.CarryHoldPoint != null)
            {
                Transform holdPoint = currentCarrier.CarryHoldPoint;
                transform.position = holdPoint.position + holdPoint.rotation * carryPositionOffset;
                transform.rotation = holdPoint.rotation * Quaternion.Euler(carryRotationOffset);
            }
        }
    }

    private void UpdateCoopPosition()
    {
        if (coopCarrierA == null)
            ResolveCarrier(coopCarrierAId.Value, out coopCarrierA);

        if (coopCarrierB == null)
            ResolveCarrier(coopCarrierBId.Value, out coopCarrierB);

        if (coopCarrierA == null || coopCarrierB == null)
            return;

        Vector3 posA = coopCarrierA.CarryHoldPoint != null ? coopCarrierA.CarryHoldPoint.position : coopCarrierA.transform.position;
        Vector3 posB = coopCarrierB.CarryHoldPoint != null ? coopCarrierB.CarryHoldPoint.position : coopCarrierB.transform.position;

        Vector3 midpoint = (posA + posB) * 0.5f;
        transform.position = midpoint + carryPositionOffset;

        Vector3 direction = (posB - posA);
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(carryRotationOffset);
    }

    #endregion
    #region Distance Monitor

    private void FixedUpdate()
    {
        if (!IsServer)
            return;

        if (isCoopCarrying.Value)
            MonitorCoopCarrierDistance();
        else if (isCoopWaiting.Value)
            MonitorCoopWaitingDistance();
    }

    private void MonitorCoopWaitingDistance()
    {
        if (coopCarrierA == null && !ResolveCarrier(coopCarrierAId.Value, out coopCarrierA))
        {
            CancelCoopWaiting();
            return;
        }

        float distance = Vector3.Distance(transform.position, coopCarrierA.transform.position);
        if (distance > maxCoopSeparation)
            CancelCoopWaiting();
    }

    private void MonitorCoopCarrierDistance()
    {
        if (coopCarrierA == null && !ResolveCarrier(coopCarrierAId.Value, out coopCarrierA))
        {
            EndCoopCarry("Carrier A no longer exists");
            return;
        }

        if (coopCarrierB == null && !ResolveCarrier(coopCarrierBId.Value, out coopCarrierB))
        {
            EndCoopCarry("Carrier B no longer exists");
            return;
        }

        float distance = Vector3.Distance(coopCarrierA.transform.position, coopCarrierB.transform.position);
        if (distance > maxCoopSeparation)
            EndCoopCarry("Distance exceeded");
    }

    #endregion
}