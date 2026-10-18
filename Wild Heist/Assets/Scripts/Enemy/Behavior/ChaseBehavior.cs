using Unity.Netcode;
using UnityEngine;

public enum ChaseTickResult
{
    Continue,
    LostTarget,
    Caught
}

public class ChaseBehavior : MonoBehaviour
{
    [SerializeField] private float chaseSpeed = 5.5f;
    [SerializeField] private float loseTargetDistanceMultiplier = 1.5f;
    [SerializeField] private float catchDistance = 1.25f;

    private NavMeshMovement movement;
    private PlayerDetection detection;
    private ulong targetClientId;
    private bool isChasing;
    private bool hasLoggedGameOver;
    private bool useLeash;
    private Vector3 leashAnchor;
    private float leashDistance;

    public ulong TargetClientId => targetClientId;

    private void Awake()
    {
        movement = GetComponent<NavMeshMovement>();
        detection = GetComponent<PlayerDetection>();
    }

    public void StartChase(ulong clientId)
    {
        StartChase(clientId, false, Vector3.zero, 0f);
    }

    public void StartChase(ulong clientId, Vector3 leashAnchorPosition, float leashRange)
    {
        StartChase(clientId, true, leashAnchorPosition, leashRange);
    }

    private void StartChase(ulong clientId, bool leashed, Vector3 leashAnchorPosition, float leashRange)
    {
        targetClientId = clientId;
        isChasing = true;
        hasLoggedGameOver = false;
        useLeash = leashed;
        leashAnchor = leashAnchorPosition;
        leashDistance = leashRange;
    }

    public void StopChase()
    {
        isChasing = false;
        useLeash = false;
        movement?.StopMoving();
    }

    public ChaseTickResult TickChase()
    {
        if (!isChasing || movement == null || detection == null)
            return ChaseTickResult.LostTarget;

        if (!TryGetTargetPosition(out Vector3 targetPosition))
            return ChaseTickResult.LostTarget;

        if (useLeash)
        {
            float distanceFromAnchor = HorizontalDistance(targetPosition, leashAnchor);
            if (distanceFromAnchor > leashDistance)
                return ChaseTickResult.LostTarget;
        }
        else
        {
            float distance = Vector3.Distance(transform.position, targetPosition);
            float loseDistance = detection.DetectionRadius * loseTargetDistanceMultiplier;

            if (distance > loseDistance)
                return ChaseTickResult.LostTarget;
        }

        float catchCheckDistance = useLeash
            ? HorizontalDistance(transform.position, targetPosition)
            : Vector3.Distance(transform.position, targetPosition);

        if (!hasLoggedGameOver && catchCheckDistance <= catchDistance)
        {
            hasLoggedGameOver = true;
            Debug.Log($"[{nameof(ChaseBehavior)}] Player caught by '{name}' (chase).");
            movement.StopMoving();
            return ChaseTickResult.Caught;
        }

        movement.Walk(targetPosition, chaseSpeed);
        return ChaseTickResult.Continue;
    }

    private bool TryGetTargetPosition(out Vector3 position)
    {
        position = Vector3.zero;

        if (NetworkManager.Singleton == null)
            return false;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(targetClientId, out NetworkClient client))
            return false;

        if (client.PlayerObject == null || !client.PlayerObject.IsSpawned)
            return false;

        if (client.PlayerObject.TryGetComponent(out PlayerController playerController) && playerController.IsImprisoned)
            return false;

        position = client.PlayerObject.transform.position;
        return true;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
