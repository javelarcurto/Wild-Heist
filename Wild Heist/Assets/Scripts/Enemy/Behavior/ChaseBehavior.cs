using Unity.Netcode;
using UnityEngine;
using UnityEngine.Serialization;

public enum ChaseTickResult
{
    Continue,
    LostTarget,
    Caught
}

[AddComponentMenu("Wild Heist/NPC/Capabilities/Chase")]
public class ChaseBehavior : MonoBehaviour
{
    [SerializeField] private float chaseSpeed = 5.5f;
    [SerializeField, Min(0.1f)] private float chaseRadius = 12f;
    [FormerlySerializedAs("loseTargetDistanceMultiplier")]
    [SerializeField, HideInInspector] private float legacyLoseTargetDistanceMultiplier = 1.5f;
    [SerializeField, Min(0f)] private float loseSightGraceSeconds = 2f;
    [SerializeField, Min(0.1f)] private float postLeashRadius = 10f;
    [SerializeField] private float catchDistance = 1.25f;

    private NavMeshMovement movement;
    private PlayerDetection detection;
    private Enemy enemy;
    private ulong targetClientId;
    private bool isChasing;
    private bool hasLoggedGameOver;
    private bool useLeash;
    private bool usePostLeash;
    private Vector3 leashAnchor;
    private float leashDistance;
    private float lostSightTimer;
    private bool restoreUpdateRotation;
    private bool savedUpdateRotation;

    public float ChaseSpeed => chaseSpeed;
    public float ChaseRadius => chaseRadius;
    public float PostLeashRadius => postLeashRadius;
    public ulong TargetClientId => targetClientId;

    private void Awake()
    {
        movement = GetComponent<NavMeshMovement>();
        detection = GetComponent<PlayerDetection>();
        enemy = GetComponent<Enemy>();
    }

    public void StartChase(ulong clientId)
    {
        bool sentinelLeash = enemy != null && enemy.Archetype == NpcArchetype.Sentinel && enemy.HasPostPose;
        StartChase(
            clientId,
            false,
            Vector3.zero,
            0f,
            sentinelLeash,
            sentinelLeash ? enemy.PostPosition : Vector3.zero,
            sentinelLeash ? postLeashRadius : 0f);
    }

    public void StartChase(ulong clientId, Vector3 leashAnchorPosition, float leashRange)
    {
        StartChase(clientId, true, leashAnchorPosition, leashRange, false, Vector3.zero, 0f);
    }

    private void StartChase(
        ulong clientId,
        bool leashed,
        Vector3 leashAnchorPosition,
        float leashRange,
        bool postLeashed,
        Vector3 postAnchor,
        float postRange)
    {
        targetClientId = clientId;
        isChasing = true;
        hasLoggedGameOver = false;
        useLeash = leashed;
        leashAnchor = leashAnchorPosition;
        leashDistance = leashRange;
        usePostLeash = postLeashed;
        if (postLeashed)
        {
            leashAnchor = postAnchor;
            leashDistance = postRange;
        }

        lostSightTimer = 0f;
        SetAgentFacesMovement(true);
    }

    public void StopChase()
    {
        isChasing = false;
        useLeash = false;
        usePostLeash = false;
        lostSightTimer = 0f;
        movement?.StopMoving();
        SetAgentFacesMovement(false);
    }

    private void SetAgentFacesMovement(bool enabled)
    {
        if (enemy == null || enemy.Agent == null || !enemy.Agent.enabled)
            return;

        if (enabled)
        {
            if (!restoreUpdateRotation)
            {
                savedUpdateRotation = enemy.Agent.updateRotation;
                restoreUpdateRotation = true;
            }

            enemy.Agent.updateRotation = true;
            return;
        }

        if (!restoreUpdateRotation)
            return;

        enemy.Agent.updateRotation = savedUpdateRotation;
        restoreUpdateRotation = false;
    }

    public ChaseTickResult TickChase()
    {
        if (!isChasing || movement == null || detection == null)
            return ChaseTickResult.LostTarget;

        if (!TryGetTarget(out Vector3 targetPosition, out NetworkObject playerObject))
            return ChaseTickResult.LostTarget;

        if (useLeash || usePostLeash)
        {
            float distanceFromAnchor = HorizontalDistance(targetPosition, leashAnchor);
            if (distanceFromAnchor > leashDistance)
                return ChaseTickResult.LostTarget;
        }
        else
        {
            float distance = HorizontalDistance(transform.position, targetPosition);
            if (distance > chaseRadius)
                return ChaseTickResult.LostTarget;
        }

        if (!HasLineOfSight(playerObject, targetPosition))
        {
            lostSightTimer += Time.deltaTime;
            if (lostSightTimer >= loseSightGraceSeconds)
                return ChaseTickResult.LostTarget;
        }
        else
            lostSightTimer = 0f;

        float catchCheckDistance = HorizontalDistance(transform.position, targetPosition);
        if (!hasLoggedGameOver && catchCheckDistance <= catchDistance)
        {
            hasLoggedGameOver = true;
            Debug.Log($"[{nameof(ChaseBehavior)}] Player caught by '{name}' (chase).");
            movement.StopMoving();
            return ChaseTickResult.Caught;
        }

        movement.Walk(targetPosition, chaseSpeed);
        FaceTarget(targetPosition);
        return ChaseTickResult.Continue;
    }

    private void FaceTarget(Vector3 targetPosition)
    {
        if (enemy != null && enemy.Agent != null && enemy.Agent.enabled && enemy.Agent.updateRotation)
            return;

        Vector3 toTarget = targetPosition - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f)
            return;

        transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
    }

    private bool HasLineOfSight(NetworkObject playerObject, Vector3 targetPosition)
    {
        if (playerObject.TryGetComponent(out PlayerController playerController) && playerController.isHidde)
            return false;

        if (!detection.SharesFloor(transform.position, targetPosition))
            return false;

        return !HorizontalLineOfSight.IsBlocked(
            transform,
            playerObject.transform,
            transform.position,
            targetPosition,
            detection.ObstacleMask);
    }

    private bool TryGetTarget(out Vector3 position, out NetworkObject playerObject)
    {
        position = Vector3.zero;
        playerObject = null;

        if (NetworkManager.Singleton == null)
            return false;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(targetClientId, out NetworkClient client))
            return false;

        if (client.PlayerObject == null || !client.PlayerObject.IsSpawned)
            return false;

        if (client.PlayerObject.TryGetComponent(out PlayerController playerController) && playerController.IsImprisoned)
            return false;

        playerObject = client.PlayerObject;
        position = playerObject.transform.position;
        return true;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.35f);
        DrawWireCircle(transform.position, chaseRadius);

        if (enemy != null && enemy.Archetype == NpcArchetype.Sentinel)
        {
            Vector3 anchor = Application.isPlaying && enemy.HasPostPose ? enemy.PostPosition : transform.position;
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.35f);
            DrawWireCircle(anchor, postLeashRadius);
        }
    }

    private static void DrawWireCircle(Vector3 center, float radius, int segments = 32)
    {
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
#endif
}
