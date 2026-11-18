using UnityEngine;
using UnityEngine.AI;

public enum AlarmTickResult
{
    Continue,
    Completed,
    Aborted
}

[AddComponentMenu("Wild Heist/NPC/Capabilities/Alarm")]
public class AlarmBehavior : MonoBehaviour
{
    public float ApproachSpeed => approachSpeed;
    public float CameraActivationDelay => cameraActivationDelay;
    public float ArriveDistance => arriveDistance;

    private enum AlarmPhase
    {
        Idle,
        Approaching,
        Interacting,
        CameraDelay
    }

    [Header("Camera")]
    [SerializeField, Min(0f)] private float cameraActivationDelay = 2f;

    [Header("Character")]
    [SerializeField, Min(0.1f)] private float approachSpeed = 4.5f;
    [SerializeField, Min(0.05f)] private float arriveDistance = 0.6f;

    private NavMeshMovement movement;
    private NavMeshAgent agent;
    private Enemy enemy;
    private AlarmPhase phase = AlarmPhase.Idle;
    private AlarmPoint targetPoint;
    private Vector3 targetPosition;
    private float timer;

    private void Awake()
    {
        movement = GetComponent<NavMeshMovement>();
        agent = GetComponent<NavMeshAgent>();
        enemy = GetComponent<Enemy>();
    }

    public bool Begin()
    {
        targetPoint = null;

        if (AlarmSystem.Instance == null)
        {
            Debug.LogError($"[{nameof(AlarmBehavior)}] '{name}' detected a player but no {nameof(AlarmSystem)} is in the scene.");
            return false;
        }

        if (enemy.Kind == EnemyKind.Camera)
        {
            phase = AlarmPhase.CameraDelay;
            timer = cameraActivationDelay;
            return true;
        }

        return BeginApproach();
    }

    public AlarmTickResult Tick(float deltaTime)
    {
        switch (phase)
        {
            case AlarmPhase.CameraDelay:
                timer -= deltaTime;
                if (timer > 0f)
                    return AlarmTickResult.Continue;

                return RaiseAndComplete(AlarmSystem.Instance != null && AlarmSystem.Instance.Raise(enemy));

            case AlarmPhase.Approaching:
                if (targetPoint == null)
                    return Abort($"'{name}' lost its target {nameof(AlarmPoint)}.");

                if (!HasArrived())
                    return AlarmTickResult.Continue;

                movement.StopMoving();
                phase = AlarmPhase.Interacting;
                timer = targetPoint.InteractDuration;
                return AlarmTickResult.Continue;

            case AlarmPhase.Interacting:
                if (targetPoint == null)
                    return Abort($"'{name}' lost its target {nameof(AlarmPoint)}.");

                timer -= deltaTime;
                if (timer > 0f)
                    return AlarmTickResult.Continue;

                return RaiseAndComplete(targetPoint.Activate(enemy));

            default:
                return AlarmTickResult.Aborted;
        }
    }

    public void Stop()
    {
        if (phase == AlarmPhase.Approaching || phase == AlarmPhase.Interacting)
            movement?.StopMoving();

        phase = AlarmPhase.Idle;
        targetPoint = null;
    }

    private bool BeginApproach()
    {
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
        {
            Debug.LogError($"[{nameof(AlarmBehavior)}] '{name}' is a Character but its NavMeshAgent is not active on the NavMesh. Use Patrol Mode Position or set Kind to Camera.");
            return false;
        }

        if (!AlarmSystem.Instance.TryGetNearest(transform.position, out targetPoint))
        {
            Debug.LogError($"[{nameof(AlarmBehavior)}] '{name}' found no {nameof(AlarmPoint)} in the scene. Place at least one on the NavMesh.");
            return false;
        }

        if (!targetPoint.TryGetNavMeshPosition(out targetPosition))
        {
            Debug.LogError($"[{nameof(AlarmBehavior)}] {nameof(AlarmPoint)} '{targetPoint.name}' is not on the NavMesh. Move it closer to walkable ground.");
            targetPoint = null;
            return false;
        }

        phase = AlarmPhase.Approaching;
        movement.Walk(targetPosition, approachSpeed);
        return true;
    }

    private bool HasArrived()
    {
        Vector3 delta = targetPosition - transform.position;
        delta.y = 0f;
        float threshold = Mathf.Max(arriveDistance, agent.stoppingDistance + 0.25f);
        if (delta.sqrMagnitude <= threshold * threshold)
            return true;

        return movement.HasReachedDestination();
    }

    private AlarmTickResult RaiseAndComplete(bool raised)
    {
        phase = AlarmPhase.Idle;
        targetPoint = null;
        return raised ? AlarmTickResult.Completed : AlarmTickResult.Aborted;
    }

    private AlarmTickResult Abort(string message)
    {
        Debug.LogError($"[{nameof(AlarmBehavior)}] {message}");
        Stop();
        return AlarmTickResult.Aborted;
    }
}
