using Unity.Netcode;
using UnityEngine;

/// <summary>Server-authoritative grab/slide for scene props. Owner drives input and local movement override.</summary>
public class PlayerDrag : NetworkBehaviour, IPlayerMovementOverride
{
    [SerializeField] private float maxGrabDistance = 3.5f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float followLerp = 18f;

    private readonly NetworkVariable<ulong> draggedPropNetworkObjectId = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private PlayerController playerController;
    private Rigidbody playerRigidbody;
    private DraggableProp draggedProp;
    private sbyte lastSentInput;
    private Quaternion targetRotation = Quaternion.identity;

    public bool IsDragging => draggedPropNetworkObjectId.Value != 0;
    public DraggableProp DraggedProp => draggedProp;
    public bool IsOverridingMovement => IsDragging;
    public bool IsOverridingRotation => IsDragging;
    public bool CanJump => !IsDragging;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        playerRigidbody = GetComponent<Rigidbody>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        draggedPropNetworkObjectId.OnValueChanged += HandleDraggedChanged;

        if (draggedPropNetworkObjectId.Value != 0)
            UpdateDraggedReference(draggedPropNetworkObjectId.Value);
    }

    public override void OnNetworkDespawn()
    {
        draggedPropNetworkObjectId.OnValueChanged -= HandleDraggedChanged;
        base.OnNetworkDespawn();
    }

    private void Update()
    {
        if (playerController == null || !playerController.IsLocallyControlled || !IsDragging)
            return;

        if (playerController.IsInputBlocked || playerController.IsImprisoned)
        {
            RequestReleaseServerRpc();
            return;
        }

        if (draggedProp == null && draggedPropNetworkObjectId.Value != 0)
            UpdateDraggedReference(draggedPropNetworkObjectId.Value);

        if (draggedProp == null)
            return;

        Vector2 move = playerController.MoveInput;
        sbyte input = 0;
        if (move.y > 0.2f)
            input = 1;
        else if (move.y < -0.2f)
            input = -1;

        if (input != lastSentInput)
        {
            lastSentInput = input;
            SetDragInputServerRpc(input);
        }

        Vector3 facing = draggedProp.GetFacingDirection();
        if (facing.sqrMagnitude > 0.0001f)
            targetRotation = Quaternion.LookRotation(facing, Vector3.up);
    }

    public void TryToggle(DraggableProp prop)
    {
        if (playerController == null || !playerController.IsLocallyControlled)
            return;

        if (IsDragging)
        {
            if (draggedProp == prop || prop == null)
                RequestReleaseServerRpc();
            return;
        }

        if (prop == null || !prop.CanPlayerDrag(playerController, this))
            return;

        RequestGrabServerRpc(prop.NetworkObjectId);
    }

    public void Drop()
    {
        if (!IsDragging)
            return;

        if (playerController != null && playerController.IsLocallyControlled)
            RequestReleaseServerRpc();
    }

    public void ForceReleaseServer()
    {
        if (!IsServer || !IsDragging)
            return;

        if (draggedProp == null)
            UpdateDraggedReference(draggedPropNetworkObjectId.Value);

        if (draggedProp != null)
            draggedProp.ReleaseServer();

        ClearDraggedPropServer();
    }

    public void ClearDraggedPropServer()
    {
        if (!IsServer)
            return;

        draggedPropNetworkObjectId.Value = 0;
        draggedProp = null;
        lastSentInput = 0;
    }

    public Vector3 GetMovementVelocity()
    {
        if (draggedProp == null || playerRigidbody == null)
            return playerRigidbody != null
                ? new Vector3(0f, playerRigidbody.linearVelocity.y, 0f)
                : Vector3.zero;

        Vector3 holdPos = draggedProp.GetHoldWorldPosition();
        Vector3 current = transform.position;
        Vector3 flatDelta = holdPos - current;
        flatDelta.y = 0f;

        Vector3 velocity = flatDelta * followLerp;
        return new Vector3(velocity.x, playerRigidbody.linearVelocity.y, velocity.z);
    }

    public Quaternion GetTargetRotation() => targetRotation;

    public float GetRotationSpeed() => rotationSpeed;

    public void OnLocalControlLost()
    {
        lastSentInput = 0;
    }

    [ServerRpc]
    private void RequestGrabServerRpc(ulong propObjectId, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (IsDragging)
            return;

        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(propObjectId, out var netObj))
            return;

        if (!netObj.TryGetComponent<DraggableProp>(out var prop) || !prop.enabled)
            return;

        if (netObj.TryGetComponent<Carryable>(out _))
            return;

        if (prop.IsGrabbed)
            return;

        float distance = Vector3.Distance(transform.position, prop.transform.position);
        if (distance > maxGrabDistance + 1f)
            return;

        if (!prop.TryGrabServer(this))
            return;

        draggedProp = prop;
        draggedPropNetworkObjectId.Value = propObjectId;
    }

    [ServerRpc]
    private void RequestReleaseServerRpc(ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        ForceReleaseServer();
    }

    [ServerRpc]
    private void SetDragInputServerRpc(sbyte input, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (!IsDragging)
            return;

        if (draggedProp == null)
            UpdateDraggedReference(draggedPropNetworkObjectId.Value);

        if (draggedProp != null)
            draggedProp.SetDragInputServer(input);
    }

    private void HandleDraggedChanged(ulong previous, ulong current)
    {
        UpdateDraggedReference(current);
        if (current == 0)
            lastSentInput = 0;
    }

    private void UpdateDraggedReference(ulong propId)
    {
        if (propId != 0 &&
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(propId, out var netObj))
        {
            draggedProp = netObj.GetComponent<DraggableProp>();
            if (draggedProp != null)
            {
                Vector3 facing = draggedProp.GetFacingDirection();
                if (facing.sqrMagnitude > 0.0001f)
                    targetRotation = Quaternion.LookRotation(facing, Vector3.up);
            }
        }
        else
            draggedProp = null;
    }
}
