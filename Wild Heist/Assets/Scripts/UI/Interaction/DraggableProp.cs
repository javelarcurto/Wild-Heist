using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(NetworkTransform))]
public class DraggableProp : NetworkBehaviour
{
    public enum DragAxis : byte
    {
        None = 0,
        Forward = 1,
        Side = 2
    }

    [Header("Capacity")]
    [SerializeField, Range(0, 5)] private int requiredCapacity = 5;

    [Header("Slide Limits")]
    [SerializeField] private float forwardMin = -1.5f;
    [SerializeField] private float forwardMax = 1.5f;
    [SerializeField] private float sideMin = -1.5f;
    [SerializeField] private float sideMax = 1.5f;
    [SerializeField] private float dragSpeed = 2.5f;

    [Header("Grab")]
    [SerializeField] private float maxGrabDistance = 3.5f;
    [SerializeField] private float faceDotThreshold = 0.45f;
    [SerializeField] private float holdPadding = 0.35f;

    [Header("Obstacle Check")]
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField] private float boxcastSkin = 0.05f;

    private readonly NetworkVariable<ulong> grabberNetworkObjectId = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<Vector2> slideOffsets = new(
        Vector2.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<byte> lockedAxis = new(
        (byte)DragAxis.None,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<sbyte> pushAxisSign = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private Rigidbody objectRigidbody;
    private Collider objectCollider;
    private Vector3 originPosition;
    private Vector3 axisForward;
    private Vector3 axisRight;
    private Quaternion originRotation;
    private sbyte serverDragInput;
    private PlayerDrag currentGrabber;
    private Collider ignoredGrabberCollider;
    private float resolvedHoldDistance = 1f;

    public int RequiredCapacity => requiredCapacity;
    public bool IsGrabbed => grabberNetworkObjectId.Value != 0;
    public ulong GrabberNetworkObjectId => grabberNetworkObjectId.Value;
    public DragAxis LockedAxis => (DragAxis)lockedAxis.Value;
    public sbyte PushAxisSign => pushAxisSign.Value;
    public Vector2 SlideOffsets => slideOffsets.Value;
    public float HoldDistance => resolvedHoldDistance;
    public Vector3 AxisForward => axisForward;
    public Vector3 AxisRight => axisRight;
    public Vector3 OriginPosition => originPosition;

    private void Awake()
    {
        objectRigidbody = GetComponent<Rigidbody>();
        objectCollider = GetComponent<Collider>();
        RejectIfCarryableConfigured();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (GetComponent<Carryable>() != null)
            Debug.LogError($"[{nameof(DraggableProp)}] '{name}' also has {nameof(Carryable)}. Use one or the other, never both.", this);
    }
#endif

    private void RejectIfCarryableConfigured()
    {
        if (GetComponent<Carryable>() == null)
            return;

        Debug.LogError($"[{nameof(DraggableProp)}] '{name}' also has {nameof(Carryable)}. Carry and drag are mutually exclusive. Disabling {nameof(DraggableProp)}.", this);
        enabled = false;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!enabled)
            return;

        if (objectRigidbody == null)
            objectRigidbody = GetComponent<Rigidbody>();

        if (objectCollider == null)
            objectCollider = GetComponent<Collider>();

        CacheOriginPose();
        ApplyKinematicState();

        grabberNetworkObjectId.OnValueChanged += HandleGrabberChanged;
        slideOffsets.OnValueChanged += HandleOffsetsChanged;

        if (grabberNetworkObjectId.Value != 0)
            UpdateGrabberReference(grabberNetworkObjectId.Value);

        ApplySlidePosition(slideOffsets.Value);
    }

    public override void OnNetworkDespawn()
    {
        ClearGrabberCollisionIgnore();

        if (IsServer && currentGrabber != null)
            currentGrabber.ClearDraggedPropServer();

        grabberNetworkObjectId.OnValueChanged -= HandleGrabberChanged;
        slideOffsets.OnValueChanged -= HandleOffsetsChanged;
        base.OnNetworkDespawn();
    }

    private void FixedUpdate()
    {
        if (!IsServer || !IsGrabbed || serverDragInput == 0)
            return;

        StepSlide(serverDragInput);
    }

    public bool CanPlayerDrag(PlayerController playerController, PlayerDrag playerDrag)
    {
        if (!enabled || playerController == null || playerDrag == null)
            return false;

        if (TryGetComponent<Carryable>(out _))
            return false;

        return playerController.weightCarried >= requiredCapacity;
    }

    public bool TryResolveGrabFace(Vector3 grabberPosition, out DragAxis axis, out sbyte pushSign, out Vector3 faceNormal)
    {
        axis = DragAxis.None;
        pushSign = 0;
        faceNormal = Vector3.zero;

        Vector3 toGrabber = grabberPosition - transform.position;
        toGrabber.y = 0f;
        if (toGrabber.sqrMagnitude < 0.0001f)
            return false;

        float distance = toGrabber.magnitude;
        if (distance > maxGrabDistance + 1f)
            return false;

        Vector3 direction = toGrabber / distance;
        float forwardDot = Vector3.Dot(direction, axisForward);
        float sideDot = Vector3.Dot(direction, axisRight);

        if (Mathf.Abs(forwardDot) >= Mathf.Abs(sideDot))
        {
            if (Mathf.Abs(forwardDot) < faceDotThreshold)
                return false;

            axis = DragAxis.Forward;
            pushSign = (sbyte)(forwardDot >= 0f ? 1 : -1);
            faceNormal = axisForward * pushSign;
            return true;
        }

        if (Mathf.Abs(sideDot) < faceDotThreshold)
            return false;

        axis = DragAxis.Side;
        pushSign = (sbyte)(sideDot >= 0f ? 1 : -1);
        faceNormal = axisRight * pushSign;
        return true;
    }

    public bool TryGrabServer(PlayerDrag grabber)
    {
        if (!IsServer || !enabled || IsGrabbed || grabber == null)
            return false;

        if (TryGetComponent<Carryable>(out _))
            return false;

        if (!grabber.TryGetComponent<PlayerController>(out var playerController))
            return false;

        if (!CanPlayerDrag(playerController, grabber))
            return false;

        if (!TryResolveGrabFace(grabber.transform.position, out DragAxis axis, out sbyte pushSign, out _))
            return false;

        lockedAxis.Value = (byte)axis;
        pushAxisSign.Value = pushSign;
        resolvedHoldDistance = ResolveHoldDistance(grabber, axis);
        currentGrabber = grabber;
        grabberNetworkObjectId.Value = grabber.NetworkObjectId;
        serverDragInput = 0;
        SetGrabberCollisionIgnore(grabber, true);
        return true;
    }

    public void ReleaseServer()
    {
        if (!IsServer || !IsGrabbed)
            return;

        ClearGrabberCollisionIgnore();
        currentGrabber = null;
        grabberNetworkObjectId.Value = 0;
        lockedAxis.Value = (byte)DragAxis.None;
        pushAxisSign.Value = 0;
        serverDragInput = 0;
        resolvedHoldDistance = 1f;
    }

    public void SetDragInputServer(sbyte input)
    {
        if (!IsServer || !IsGrabbed)
            return;

        serverDragInput = (sbyte)Mathf.Clamp(input, -1, 1);
    }

    public Vector3 GetWorldPosition(Vector2 offsets)
    {
        float forward = Mathf.Clamp(offsets.x, forwardMin, forwardMax);
        float side = Mathf.Clamp(offsets.y, sideMin, sideMax);
        return originPosition + axisForward * forward + axisRight * side;
    }

    public Vector3 GetHoldWorldPosition()
    {
        if (currentGrabber != null)
            resolvedHoldDistance = ResolveHoldDistance(currentGrabber, LockedAxis);

        Vector3 faceNormal = GetLockedAxisDirection() * pushAxisSign.Value;
        return GetWorldPosition(slideOffsets.Value) + faceNormal * resolvedHoldDistance;
    }

    public Vector3 GetFacingDirection()
    {
        Vector3 faceNormal = GetLockedAxisDirection() * pushAxisSign.Value;
        return -faceNormal;
    }

    public Vector3 GetLockedAxisDirection()
    {
        return LockedAxis == DragAxis.Side ? axisRight : axisForward;
    }

    private float ResolveHoldDistance(PlayerDrag grabber, DragAxis axis)
    {
        Vector3 faceAxis = axis == DragAxis.Side ? axisRight : axisForward;
        float halfExtent = GetHalfExtentAlongAxis(faceAxis);
        float playerRadius = ResolvePlayerRadius(grabber);
        return halfExtent + playerRadius + Mathf.Max(0f, holdPadding);
    }

    private float GetHalfExtentAlongAxis(Vector3 axis)
    {
        if (objectCollider == null)
            objectCollider = GetComponent<Collider>();

        if (objectCollider == null)
            return 1f;

        if (objectCollider is BoxCollider box)
        {
            Vector3 localAxis = transform.InverseTransformDirection(axis);
            Vector3 absLocal = new Vector3(Mathf.Abs(localAxis.x), Mathf.Abs(localAxis.y), Mathf.Abs(localAxis.z));
            Vector3 halfSize = Vector3.Scale(box.size * 0.5f, AbsVector(transform.lossyScale));
            return Vector3.Dot(absLocal, halfSize);
        }

        Vector3 extents = objectCollider.bounds.extents;
        Vector3 n = axis.normalized;
        return Mathf.Abs(n.x) * extents.x + Mathf.Abs(n.y) * extents.y + Mathf.Abs(n.z) * extents.z;
    }

    private static float ResolvePlayerRadius(PlayerDrag grabber)
    {
        if (grabber == null)
            return 0.6f;

        if (grabber.TryGetComponent<CapsuleCollider>(out var capsule))
            return Mathf.Max(0.1f, capsule.radius * MaxAbsHorizontalScale(grabber.transform));

        if (grabber.TryGetComponent<Collider>(out var col))
        {
            Vector3 extents = col.bounds.extents;
            return Mathf.Max(0.1f, Mathf.Max(extents.x, extents.z));
        }

        return 0.6f;
    }

    private static float MaxAbsHorizontalScale(Transform t)
    {
        return Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.z));
    }

    private static Vector3 AbsVector(Vector3 value)
    {
        return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }

    private void StepSlide(sbyte input)
    {
        float signedStep = -input * pushAxisSign.Value * dragSpeed * Time.fixedDeltaTime;
        Vector2 next = slideOffsets.Value;

        if (LockedAxis == DragAxis.Forward)
            next.x = Mathf.Clamp(next.x + signedStep, forwardMin, forwardMax);
        else if (LockedAxis == DragAxis.Side)
            next.y = Mathf.Clamp(next.y + signedStep, sideMin, sideMax);
        else
            return;

        next = LimitApproachToMinHoldDistance(next);

        if ((next - slideOffsets.Value).sqrMagnitude < 0.0000001f)
            return;

        Vector3 currentPos = GetWorldPosition(slideOffsets.Value);
        Vector3 targetPos = GetWorldPosition(next);
        Vector3 delta = targetPos - currentPos;
        float distance = delta.magnitude;
        if (distance < 0.0001f)
            return;

        Vector3 direction = delta / distance;
        if (!CanSlide(currentPos, direction, distance))
            return;

        slideOffsets.Value = next;
        ApplySlidePosition(next);
    }

    private Vector2 LimitApproachToMinHoldDistance(Vector2 proposed)
    {
        if (currentGrabber == null || LockedAxis == DragAxis.None || pushAxisSign.Value == 0)
            return proposed;

        resolvedHoldDistance = ResolveHoldDistance(currentGrabber, LockedAxis);
        Vector3 faceNormal = GetLockedAxisDirection() * pushAxisSign.Value;
        Vector3 currentPos = GetWorldPosition(slideOffsets.Value);
        Vector3 targetPos = GetWorldPosition(proposed);
        Vector3 delta = targetPos - currentPos;

        float approach = Vector3.Dot(delta, faceNormal);
        if (approach <= 0f)
            return proposed;

        Vector3 playerPos = currentGrabber.transform.position;
        float separation = Vector3.Dot(playerPos - currentPos, faceNormal);
        float maxApproach = Mathf.Max(0f, separation - resolvedHoldDistance);

        Vector3 nextHold = targetPos + faceNormal * resolvedHoldDistance;
        Vector3 followDelta = nextHold - playerPos;
        followDelta.y = 0f;
        float followDistance = followDelta.magnitude;
        if (followDistance > 0.0001f && CanGrabberFollow(followDelta / followDistance, followDistance))
            maxApproach = Mathf.Max(maxApproach, approach);

        if (approach <= maxApproach + 0.0001f)
            return proposed;

        Vector3 limitedPos = currentPos + faceNormal * maxApproach;
        Vector2 limited = ProjectToOffsets(limitedPos);

        if (LockedAxis == DragAxis.Forward)
            limited.y = slideOffsets.Value.y;
        else
            limited.x = slideOffsets.Value.x;

        limited.x = Mathf.Clamp(limited.x, forwardMin, forwardMax);
        limited.y = Mathf.Clamp(limited.y, sideMin, sideMax);
        return limited;
    }

    private bool CanGrabberFollow(Vector3 direction, float distance)
    {
        if (currentGrabber == null || !currentGrabber.TryGetComponent<CapsuleCollider>(out var capsule))
            return true;

        float radius = Mathf.Max(0.1f, capsule.radius * MaxAbsHorizontalScale(currentGrabber.transform) * 0.85f);
        float height = Mathf.Max(radius * 2f, capsule.height * Mathf.Abs(currentGrabber.transform.lossyScale.y));
        float halfHeight = Mathf.Max(0f, height * 0.5f - radius);

        Vector3 center = currentGrabber.transform.TransformPoint(capsule.center);
        Vector3 up = currentGrabber.transform.up;
        Vector3 point1 = center + up * halfHeight;
        Vector3 point2 = center - up * halfHeight;
        float footY = center.y - halfHeight - radius;

        float castDistance = distance + boxcastSkin;
        if (Physics.CapsuleCast(
                point1,
                point2,
                radius,
                direction,
                out RaycastHit hit,
                castDistance,
                obstacleMask,
                QueryTriggerInteraction.Ignore))
        {
            if (!IsIgnorableGrabberObstacle(hit.collider, hit.normal, footY))
                return false;
        }

        Vector3 destination = center + direction * distance;
        Collider[] overlaps = Physics.OverlapSphere(
            destination,
            radius,
            obstacleMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < overlaps.Length; i++)
        {
            if (!IsIgnorableGrabberObstacle(overlaps[i], Vector3.zero, footY))
                return false;
        }

        return true;
    }

    private bool IsIgnorableGrabberObstacle(Collider hit, Vector3 hitNormal, float footY)
    {
        if (hit == null)
            return true;

        if (hit.transform == transform || hit.transform.IsChildOf(transform))
            return true;

        if (currentGrabber != null && hit.transform.IsChildOf(currentGrabber.transform))
            return true;

        if (hitNormal.y > 0.7f)
            return true;

        if (hit.bounds.max.y <= footY + 0.2f)
            return true;

        return false;
    }

    private bool CanSlide(Vector3 currentPos, Vector3 direction, float distance)
    {
        if (objectCollider == null)
            return true;

        Bounds bounds = objectCollider.bounds;
        Vector3 halfExtents = bounds.extents * 0.95f;
        halfExtents.y = Mathf.Max(0.05f, halfExtents.y - 0.05f);

        Vector3 castOrigin = bounds.center;
        float castDistance = distance + boxcastSkin;

        if (!Physics.BoxCast(
                castOrigin,
                halfExtents,
                direction,
                out RaycastHit hit,
                originRotation,
                castDistance,
                obstacleMask,
                QueryTriggerInteraction.Ignore))
            return true;

        if (currentGrabber != null && hit.collider.transform.IsChildOf(currentGrabber.transform))
            return true;

        if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform))
            return true;

        return false;
    }

    private void CacheOriginPose()
    {
        originPosition = transform.position;
        originRotation = transform.rotation;

        axisForward = transform.forward;
        axisForward.y = 0f;
        if (axisForward.sqrMagnitude < 0.0001f)
            axisForward = Vector3.forward;
        axisForward.Normalize();

        axisRight = transform.right;
        axisRight.y = 0f;
        if (axisRight.sqrMagnitude < 0.0001f)
            axisRight = Vector3.Cross(Vector3.up, axisForward).normalized;
        else
            axisRight.Normalize();

        Vector2 current = ProjectToOffsets(transform.position);
        if (IsServer)
            slideOffsets.Value = current;
    }

    private Vector2 ProjectToOffsets(Vector3 worldPosition)
    {
        Vector3 delta = worldPosition - originPosition;
        float forward = Mathf.Clamp(Vector3.Dot(delta, axisForward), forwardMin, forwardMax);
        float side = Mathf.Clamp(Vector3.Dot(delta, axisRight), sideMin, sideMax);
        return new Vector2(forward, side);
    }

    private void ApplySlidePosition(Vector2 offsets)
    {
        Vector3 target = GetWorldPosition(offsets);
        if (TryGetComponent<NetworkTransform>(out var netTransform) && netTransform.CanCommitToTransform)
            netTransform.Teleport(target, originRotation, transform.localScale);
        else
            transform.SetPositionAndRotation(target, originRotation);
    }

    private void ApplyKinematicState()
    {
        if (objectRigidbody == null)
            return;

        objectRigidbody.isKinematic = true;
        objectRigidbody.useGravity = false;
        objectRigidbody.constraints = RigidbodyConstraints.FreezeAll;
    }

    private void HandleGrabberChanged(ulong previous, ulong current)
    {
        UpdateGrabberReference(current);
    }

    private void HandleOffsetsChanged(Vector2 previous, Vector2 current)
    {
        if (!IsServer)
            ApplySlidePosition(current);
    }

    private void UpdateGrabberReference(ulong grabberId)
    {
        ClearGrabberCollisionIgnore();

        if (grabberId != 0 &&
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(grabberId, out var netObj))
        {
            currentGrabber = netObj.GetComponent<PlayerDrag>();
            if (currentGrabber != null)
            {
                resolvedHoldDistance = ResolveHoldDistance(currentGrabber, LockedAxis);
                SetGrabberCollisionIgnore(currentGrabber, true);
            }
        }
        else
        {
            currentGrabber = null;
            resolvedHoldDistance = 1f;
        }
    }

    private void SetGrabberCollisionIgnore(PlayerDrag grabber, bool ignore)
    {
        if (objectCollider == null)
            objectCollider = GetComponent<Collider>();

        if (objectCollider == null || grabber == null)
            return;

        if (!grabber.TryGetComponent<Collider>(out var grabberCollider))
            return;

        Physics.IgnoreCollision(objectCollider, grabberCollider, ignore);
        ignoredGrabberCollider = ignore ? grabberCollider : null;
    }

    private void ClearGrabberCollisionIgnore()
    {
        if (objectCollider != null && ignoredGrabberCollider != null)
            Physics.IgnoreCollision(objectCollider, ignoredGrabberCollider, false);

        ignoredGrabberCollider = null;
    }
}
