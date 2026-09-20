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

    private void Awake()
    {
        movement = GetComponent<NavMeshMovement>();
        detection = GetComponent<PlayerDetection>();
    }

    public void StartChase(ulong clientId)
    {
        targetClientId = clientId;
        isChasing = true;
        hasLoggedGameOver = false;
    }

    public void StopChase()
    {
        isChasing = false;
        movement?.StopMoving();
    }

    public ChaseTickResult TickChase()
    {
        if (!isChasing || movement == null || detection == null)
            return ChaseTickResult.LostTarget;

        if (!TryGetTargetPosition(out Vector3 targetPosition))
            return ChaseTickResult.LostTarget;

        float distance = Vector3.Distance(transform.position, targetPosition);
        float loseDistance = detection.DetectionRadius * loseTargetDistanceMultiplier;

        if (distance > loseDistance)
            return ChaseTickResult.LostTarget;

        if (!hasLoggedGameOver && distance <= catchDistance)
        {
            hasLoggedGameOver = true;
            Debug.Log($"[{nameof(ChaseBehavior)}] Game over: player caught by '{name}' (chase).");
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

        position = client.PlayerObject.transform.position;
        return true;
    }
}
