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
    [SerializeField] private float objectMass = 1f;
    [SerializeField] private bool canBePushed = true;
    [SerializeField] private bool canBeCarried = true;

    private readonly NetworkVariable<ulong> carrierNetworkObjectId = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public bool IsCarried => carrierNetworkObjectId.Value != 0;
    public ulong CarrierNetworkObjectId => carrierNetworkObjectId.Value;
    public Vector3 CarryPositionOffset => carryPositionOffset;
    public Vector3 CarryRotationOffset => carryRotationOffset;
    public bool CanBePushed => canBePushed;
    public bool CanBeCarried => canBeCarried;
    public float ObjectMass => objectMass;
    private PlayerCarry currentCarrier;

    #endregion
    #region Network Lifecycle

    private void Awake()
    {
        if (objectRigidbody == null)
            objectRigidbody = GetComponent<Rigidbody>();

        if (objectCollider == null)
            objectCollider = GetComponent<Collider>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer && objectRigidbody != null)
            objectRigidbody.mass = Mathf.Max(objectMass, 0.1f);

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

                if (IsServer)
                    objectRigidbody.mass = Mathf.Max(objectMass, 0.1f);
            }
        }

        if (objectCollider != null)
            objectCollider.isTrigger = isBeingCarried;
    }

    #endregion
    #region Pickup & Drop Logic

    public bool Pickup(PlayerCarry carrier)
    {
        if (!IsServer || IsCarried || carrier == null)
            return false;
            
        if (!canBeCarried)
            return false;

        currentCarrier = carrier;
        carrierNetworkObjectId.Value = carrier.NetworkObjectId;
        ApplyCarriedPhysicsState(true);

        return true;
    }

    public void Drop(Vector3 dropPosition, Quaternion dropRotation)
    {
        if (!IsServer || !IsCarried)
            return;

        currentCarrier = null;
        carrierNetworkObjectId.Value = 0;

        if (TryGetComponent<NetworkTransform>(out var netTransform) && netTransform.CanCommitToTransform)
            netTransform.Teleport(dropPosition, dropRotation, transform.localScale);
        
        else
            transform.SetPositionAndRotation(dropPosition, dropRotation);

        ApplyCarriedPhysicsState(false);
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