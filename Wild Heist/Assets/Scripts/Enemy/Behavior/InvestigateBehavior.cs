using UnityEngine;
using UnityEngine.AI;

public enum InvestigateTickResult
{
    Continue,
    Finished
}

[AddComponentMenu("Wild Heist/NPC/Capabilities/Investigate")]
public class InvestigateBehavior : MonoBehaviour
{
    private enum InvestigatePhase
    {
        Idle,
        MovingToPoint,
        TurningToSource,
        Searching
    }

    [Header("Move")]
    [SerializeField, Min(0.1f)] private float investigateSpeed = 3.5f;
    [SerializeField, Min(0.1f)] private float navMeshSampleRadius = 3f;
    [SerializeField, Min(0.05f)] private float arriveDistance = 0.6f;
    [Tooltip("Segundos máximos andando até o ponto (caminho parcial ou bloqueado).")]
    [SerializeField, Min(0.5f)] private float moveTimeout = 15f;

    [Header("Search")]
    [SerializeField, Min(0f)] private float searchDuration = 4f;
    [SerializeField, Range(0f, 180f)] private float searchSweepAngle = 70f;
    [SerializeField, Min(1f)] private float searchAngularSpeed = 90f;
    [SerializeField, Min(0.1f)] private float lookArriveAngle = 3f;

    private NavMeshMovement movement;
    private NavMeshAgent agent;
    private Enemy enemy;

    private InvestigatePhase phase = InvestigatePhase.Idle;
    private Vector3 sourcePosition;
    private Vector3 targetPosition;
    private float phaseTimer;
    private float baseYaw;
    private float currentTargetYaw;
    private int sweepSign = 1;

    public float InvestigateSpeed => investigateSpeed;
    public bool IsActive => phase != InvestigatePhase.Idle;
    public Vector3 SourcePosition => sourcePosition;

    private void Awake()
    {
        movement = GetComponent<NavMeshMovement>();
        agent = GetComponent<NavMeshAgent>();
        enemy = GetComponent<Enemy>();
    }

    public bool Begin(Vector3 source)
    {
        Stop();
        sourcePosition = source;

        NpcNoiseResponse noiseResponse = enemy != null
            ? NpcArchetypeRules.NoiseResponse(enemy.Archetype)
            : NpcNoiseResponse.InvestigateWalk;

        bool walk = noiseResponse == NpcNoiseResponse.InvestigateWalk
            || (noiseResponse == NpcNoiseResponse.None && agent != null && agent.enabled);

        if (!walk || noiseResponse == NpcNoiseResponse.InvestigateTurn)
        {
            BeginTurnToSource();
            return true;
        }

        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
        {
            Debug.LogError($"[{nameof(InvestigateBehavior)}] '{name}' needs an active NavMeshAgent on the NavMesh to walk to a noise.");
            return false;
        }

        if (!NavMesh.SamplePosition(source, out NavMeshHit hit, navMeshSampleRadius, NavMesh.AllAreas))
            return false;

        targetPosition = hit.position;
        phase = InvestigatePhase.MovingToPoint;
        phaseTimer = moveTimeout;
        movement.Walk(targetPosition, investigateSpeed);
        return true;
    }

    public InvestigateTickResult Tick(float deltaTime)
    {
        switch (phase)
        {
            case InvestigatePhase.MovingToPoint:
                phaseTimer -= deltaTime;
                if (HasArrived() || phaseTimer <= 0f)
                {
                    movement.StopMoving();
                    BeginTurnToSource();
                }

                return InvestigateTickResult.Continue;

            case InvestigatePhase.TurningToSource:
                if (RotateTowardsYaw(baseYaw, deltaTime))
                    BeginSearch();

                return InvestigateTickResult.Continue;

            case InvestigatePhase.Searching:
                phaseTimer -= deltaTime;
                if (phaseTimer <= 0f)
                {
                    Stop();
                    return InvestigateTickResult.Finished;
                }

                if (RotateTowardsYaw(currentTargetYaw, deltaTime))
                {
                    sweepSign = -sweepSign;
                    currentTargetYaw = baseYaw + searchSweepAngle * sweepSign;
                }

                return InvestigateTickResult.Continue;

            default:
                return InvestigateTickResult.Finished;
        }
    }

    /// <summary>Apaga toda a memória do evento investigado. O PatrolPath nunca é alterado.</summary>
    public void Stop()
    {
        if (phase == InvestigatePhase.MovingToPoint)
            movement?.StopMoving();

        phase = InvestigatePhase.Idle;
        sourcePosition = Vector3.zero;
        targetPosition = Vector3.zero;
        phaseTimer = 0f;
        sweepSign = 1;
    }

    private void BeginTurnToSource()
    {
        Vector3 toSource = sourcePosition - transform.position;
        toSource.y = 0f;
        baseYaw = toSource.sqrMagnitude > 0.25f
            ? Quaternion.LookRotation(toSource.normalized, Vector3.up).eulerAngles.y
            : transform.eulerAngles.y;

        phase = InvestigatePhase.TurningToSource;
    }

    private void BeginSearch()
    {
        phase = InvestigatePhase.Searching;
        phaseTimer = searchDuration;
        sweepSign = 1;
        currentTargetYaw = baseYaw + searchSweepAngle;
    }

    private bool RotateTowardsYaw(float targetYaw, float deltaTime)
    {
        Quaternion target = Quaternion.Euler(0f, targetYaw, 0f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, searchAngularSpeed * deltaTime);
        return Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, targetYaw)) <= lookArriveAngle;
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

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (phase == InvestigatePhase.Idle)
            return;

        Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.9f);
        Gizmos.DrawWireSphere(sourcePosition, 0.4f);

        if (phase == InvestigatePhase.MovingToPoint)
            Gizmos.DrawLine(transform.position, targetPosition);
    }
#endif
}
