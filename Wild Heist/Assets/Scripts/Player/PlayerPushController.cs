using Unity.Netcode;
using UnityEngine;

public class PlayerPushController : NetworkBehaviour
{
    #region Settings

    [Header("Push Settings")]
    [SerializeField] private float pushForceMultiplier = 8f;
    [SerializeField] private float pushInterval = 0.15f;
    [SerializeField] private float maxObjectPushVelocity = 6f;

    #endregion
    #region State

    private PlayerController playerController;
    private Collider playerCollider;

    private float lastPushTime;
    private NetworkObject sustainedPushTarget;
    private Vector3 sustainedPushDirection;
    private Vector3 sustainedPushPoint;
    private float sustainedPushExpireTime;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        playerCollider = GetComponent<Collider>();
    }

    private void FixedUpdate()
    {
        if (!IsServer || sustainedPushTarget == null)
            return;

        if (Time.time < sustainedPushExpireTime)
            ApplyContinuousPush(sustainedPushTarget, sustainedPushDirection, sustainedPushPoint);
        else
            ResetSustainedPush();
    }

    #endregion
    #region Collision

    private void OnCollisionStay(Collision collision)
    {
        if (playerController == null || !playerController.IsLocallyControlled) return;
        if (playerController.MoveInput == Vector2.zero) return;

        NetworkObject targetNetObj = collision.gameObject.GetComponentInParent<NetworkObject>()
                                  ?? collision.gameObject.GetComponent<NetworkObject>();
        if (targetNetObj == null || targetNetObj == NetworkObject) return;

        if (targetNetObj.TryGetComponent<DraggableProp>(out _))
            return;

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable))
        {
            if (carryable.IsCarried) return;
            if (!carryable.CanBePushed) return;
        }

        Vector3 pushDirection = transform.forward;
        Vector3 contactPoint = collision.contacts.Length > 0
            ? collision.contacts[0].point
            : targetNetObj.transform.position;

        if (collision.contacts.Length > 0)
        {
            Vector3 contactNormal = -collision.contacts[0].normal;
            contactNormal.y = 0f;
            if (contactNormal.sqrMagnitude > 0.01f)
                pushDirection = contactNormal.normalized;
        }

        bool hasDoor = targetNetObj.TryGetComponent<DoorController>(out var door);
        bool hasHinge = targetNetObj.TryGetComponent<HingeJoint>(out _);
        if (hasDoor && door.IsLocked) return;

        RequestPush(targetNetObj, pushDirection, contactPoint, hasDoor || hasHinge);
    }

    #endregion
    #region Push Request

    public void TryPush(NetworkObject targetNetObj, Vector3 pushDirection, Vector3 contactPoint, bool isDoorOrHinge)
    {
        RequestPush(targetNetObj, pushDirection, contactPoint, isDoorOrHinge);
    }

    private void RequestPush(NetworkObject targetNetObj, Vector3 pushDirection, Vector3 contactPoint, bool isDoorOrHinge)
    {
        if (targetNetObj == null || targetNetObj == NetworkObject) return;
        if (Time.time < lastPushTime + pushInterval) return;

        lastPushTime = Time.time;

        if (IsServer)
        {
            if (isDoorOrHinge)
            {
                sustainedPushTarget = targetNetObj;
                sustainedPushDirection = pushDirection;
                sustainedPushPoint = contactPoint;
                sustainedPushExpireTime = Time.time + pushInterval * 3f;
            }
            else
                ApplyPush(targetNetObj, pushDirection, contactPoint);
        }
        else
        {
            if (isDoorOrHinge)
                UpdateSustainedPushServerRpc(targetNetObj.NetworkObjectId, pushDirection, contactPoint);
            else
                PushObjectServerRpc(targetNetObj.NetworkObjectId, pushDirection, contactPoint);
        }
    }

    #endregion
    #region ServerRpcs

    [ServerRpc]
    private void UpdateSustainedPushServerRpc(ulong targetObjectId, Vector3 pushDirection, Vector3 contactPoint, ServerRpcParams rpcParams = default)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetObjectId, out var targetNetObj))
            return;

        float distance = Vector3.Distance(transform.position, targetNetObj.transform.position);
        if (distance > 6f)
        {
            ResetSustainedPush();
            return;
        }

        sustainedPushTarget = targetNetObj;
        sustainedPushDirection = pushDirection;
        sustainedPushPoint = contactPoint;
        sustainedPushExpireTime = Time.time + pushInterval * 3f;
    }

    [ServerRpc]
    private void PushObjectServerRpc(ulong targetObjectId, Vector3 pushDirection, Vector3 contactPoint, ServerRpcParams rpcParams = default)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetObjectId, out var targetNetObj))
            return;

        float distance = Vector3.Distance(transform.position, targetNetObj.transform.position);
        if (distance > 6f) return;

        if (targetNetObj.TryGetComponent<DraggableProp>(out _))
            return;

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable))
        {
            if (carryable.IsCarried || !carryable.CanBePushed) return;
        }

        ApplyPush(targetNetObj, pushDirection, contactPoint);
    }

    #endregion
    #region Force Application

    private void ApplyContinuousPush(NetworkObject targetNetObj, Vector3 pushDirection, Vector3 contactPoint)
    {
        if (targetNetObj == null)
        {
            ResetSustainedPush();
            return;
        }

        if (!targetNetObj.TryGetComponent<Rigidbody>(out var targetRb) || targetRb.isKinematic)
        {
            ResetSustainedPush();
            return;
        }

        float effectiveMass = Mathf.Clamp(targetRb.mass, 1f, 50f);
        Vector3 force = pushDirection * (pushForceMultiplier * effectiveMass * 30f);

        if (targetRb.TryGetComponent<HingeJoint>(out var hinge))
        {
            Vector3 anchorWorld = hinge.connectedBody != null ? hinge.connectedBody.transform.TransformPoint(hinge.anchor) : targetRb.transform.TransformPoint(hinge.anchor);
            Vector3 lever = (contactPoint != Vector3.zero ? contactPoint : targetRb.worldCenterOfMass) - anchorWorld;
            Vector3 torque = Vector3.Cross(lever, force);
            Vector3 hingeAxisWorld = targetRb.transform.TransformDirection(hinge.axis);

            float torqueMagnitude = Vector3.Dot(torque, hingeAxisWorld);
            float minTorque = 160f;
            if (Mathf.Abs(torqueMagnitude) < minTorque)
                torqueMagnitude = Mathf.Sign(torqueMagnitude != 0 ? torqueMagnitude : 1f) * minTorque;

            targetRb.AddTorque(hingeAxisWorld * torqueMagnitude, ForceMode.Force);

            if (contactPoint != Vector3.zero)
                targetRb.AddForceAtPosition(force * 0.5f, contactPoint, ForceMode.Force);
        }
        else
        {
            if (contactPoint != Vector3.zero)
                targetRb.AddForceAtPosition(force, contactPoint, ForceMode.Force);
            else
                targetRb.AddForce(force, ForceMode.Force);
        }

        if (targetRb.angularVelocity.sqrMagnitude > 64f)
            targetRb.angularVelocity = targetRb.angularVelocity.normalized * 8f;
    }

    private void ApplyPush(NetworkObject targetNetObj, Vector3 pushDirection, Vector3 contactPoint)
    {
        if (targetNetObj == null) return;
        if (!targetNetObj.TryGetComponent<Rigidbody>(out var targetRb) || targetRb.isKinematic) return;

        float effectiveMass = Mathf.Clamp(targetRb.mass, 1f, 50f);
        Vector3 force = pushDirection * (pushForceMultiplier * effectiveMass * 2.5f);

        if (contactPoint != Vector3.zero)
            targetRb.AddForceAtPosition(force, contactPoint, ForceMode.Impulse);
        else
            targetRb.AddForce(force, ForceMode.Impulse);

        if (targetRb.TryGetComponent<HingeJoint>(out var hinge))
        {
            Vector3 anchorWorld = hinge.connectedBody != null ? hinge.connectedBody.transform.TransformPoint(hinge.anchor) : targetRb.transform.TransformPoint(hinge.anchor);
            Vector3 lever = (contactPoint != Vector3.zero ? contactPoint : targetRb.worldCenterOfMass) - anchorWorld;
            Vector3 torque = Vector3.Cross(lever, force);

            targetRb.AddTorque(torque * 3f, ForceMode.Impulse);
        }

        Vector3 horizontalVel = new Vector3(targetRb.linearVelocity.x, 0f, targetRb.linearVelocity.z);
        if (horizontalVel.sqrMagnitude > maxObjectPushVelocity * maxObjectPushVelocity)
        {
            horizontalVel = horizontalVel.normalized * maxObjectPushVelocity;
            targetRb.linearVelocity = new Vector3(horizontalVel.x, targetRb.linearVelocity.y, horizontalVel.z);
        }

        if (targetRb.linearVelocity.y > 1.5f)
            targetRb.linearVelocity = new Vector3(targetRb.linearVelocity.x, 1.5f, targetRb.linearVelocity.z);

        if (targetRb.angularVelocity.sqrMagnitude > 36f)
            targetRb.angularVelocity = targetRb.angularVelocity.normalized * 6f;
    }

    private void ResetSustainedPush() => sustainedPushTarget = null;

    #endregion
}