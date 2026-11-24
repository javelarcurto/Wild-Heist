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

    private const float GenericPropDefaultWeight = 1f;
    private readonly NetworkVariable<ulong> carrierNetworkObjectId = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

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

    private PlayerCarry currentCarrier;
    private Coroutine safeDropCoroutine;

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

        if (carrierNetworkObjectId.Value != 0)
            UpdateCarrierReference(carrierNetworkObjectId.Value);
        else
            ApplyCarriedPhysicsState(false);
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && currentCarrier != null)
            currentCarrier.ClearCarriedObjectServer();

        carrierNetworkObjectId.OnValueChanged -= HandleCarrierChanged;
        base.OnNetworkDespawn();
    }

    #endregion
    #region Synchronization & Physics

    private void HandleCarrierChanged(ulong previousCarrierId, ulong newCarrierId)
    {
        UpdateCarrierReference(newCarrierId);
    }

    private void UpdateCarrierReference(ulong carrierId)
    {
        if (carrierId != 0 && NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carrierId, out var netObj))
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

    public void Drop(Vector3 dropPosition, Quaternion dropRotation)
    {
        if (!IsServer || !IsCarried)
            return;

        ulong prevCarrierId = carrierNetworkObjectId.Value;
        Collider carrierCollider = (currentCarrier != null) ? currentCarrier.GetComponent<Collider>() : null;

        currentCarrier = null;
        carrierNetworkObjectId.Value = 0;

        if (TryGetComponent<NetworkTransform>(out var netTransform) && netTransform.CanCommitToTransform)
            netTransform.Teleport(dropPosition, dropRotation, transform.localScale);
        else
            transform.SetPositionAndRotation(dropPosition, dropRotation);

        ApplyCarriedPhysicsState(false);

        if (objectRigidbody != null && IsServer)
        {
            objectRigidbody.linearVelocity = Vector3.zero;
            objectRigidbody.angularVelocity = Vector3.zero;
        }

        if (carrierCollider != null)
            StartSafeDropWindow(carrierCollider);

        if (prevCarrierId != 0)
            NotifyDroppedClientRpc(prevCarrierId);
    }

    [ClientRpc]
    private void NotifyDroppedClientRpc(ulong carrierNetObjectId)
    {
        if (IsServer) return;

        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carrierNetObjectId, out var carrierObj))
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
    #region Follow Carrier Transform

    private void LateUpdate()
    {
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

    #endregion
}