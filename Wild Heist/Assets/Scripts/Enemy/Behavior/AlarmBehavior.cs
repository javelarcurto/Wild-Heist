using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public enum AlarmTickResult
{
    Continue,
    Completed,
    Aborted
}

[AddComponentMenu("Wild Heist/NPC/Capabilities/Alarm")]
public class AlarmBehavior : NetworkBehaviour
{
    private const float ApproachShareOfThreat = 0.8f;

    private static readonly List<AlarmBehavior> activeInstances = new();

    /// <summary>Every enabled alarm capability in the scene; the threat HUD reads it instead of searching the hierarchy.</summary>
    public static IReadOnlyList<AlarmBehavior> ActiveInstances => activeInstances;

    public float ApproachSpeed => approachSpeed;
    public float ArriveDistance => arriveDistance;
    public bool IsThreatening => replicatedThreatening.Value;
    public float ThreatProgress => threatProgress.Value;
    public float SecondsUntilRaise => secondsUntilRaise.Value;

    private enum AlarmPhase
    {
        Idle,
        Approaching,
        Interacting,
        CameraRaise
    }

    [Header("Character")]
    [SerializeField, Min(0.1f)] private float approachSpeed = 4.5f;
    [SerializeField, Min(0.05f)] private float arriveDistance = 0.6f;

    private readonly NetworkVariable<bool> replicatedThreatening = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<float> threatProgress = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<float> secondsUntilRaise = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NavMeshMovement movement;
    private NavMeshAgent agent;
    private Enemy enemy;
    private AlarmPhase phase = AlarmPhase.Idle;
    private AlarmPoint targetPoint;
    private Vector3 targetPosition;
    private float approachStartDistance;
    private float timer;

    private void Awake()
    {
        movement = GetComponent<NavMeshMovement>();
        agent = GetComponent<NavMeshAgent>();
        enemy = GetComponent<Enemy>();
    }

    private void OnEnable()
    {
        if (!activeInstances.Contains(this))
            activeInstances.Add(this);
    }

    private void OnDisable()
    {
        activeInstances.Remove(this);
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
            phase = AlarmPhase.CameraRaise;
            return true;
        }

        return BeginApproach();
    }

    public AlarmTickResult Tick(float deltaTime)
    {
        switch (phase)
        {
            case AlarmPhase.CameraRaise:
                return RaiseAndComplete(AlarmSystem.Instance != null && AlarmSystem.Instance.Raise(enemy));

            case AlarmPhase.Approaching:
                if (targetPoint == null)
                    return Abort($"'{name}' lost its target {nameof(AlarmPoint)}.");

                if (!HasArrived())
                {
                    PublishApproachThreat();
                    return AlarmTickResult.Continue;
                }

                movement.StopMoving();
                phase = AlarmPhase.Interacting;
                timer = targetPoint.InteractDuration;
                PublishInteractThreat();
                return AlarmTickResult.Continue;

            case AlarmPhase.Interacting:
                if (targetPoint == null)
                    return Abort($"'{name}' lost its target {nameof(AlarmPoint)}.");

                timer -= deltaTime;
                if (timer > 0f)
                {
                    PublishInteractThreat();
                    return AlarmTickResult.Continue;
                }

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
        ClearThreat();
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
        approachStartDistance = HorizontalDistanceToTarget();
        movement.Walk(targetPosition, approachSpeed);
        PublishApproachThreat();
        return true;
    }

    private bool HasArrived()
    {
        float threshold = Mathf.Max(arriveDistance, agent.stoppingDistance + 0.25f);
        if (HorizontalDistanceToTarget() <= threshold)
            return true;

        return movement.HasReachedDestination();
    }

    private float HorizontalDistanceToTarget()
    {
        Vector3 delta = targetPosition - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    private void PublishApproachThreat()
    {
        float remainingDistance = HorizontalDistanceToTarget();
        float travelled = approachStartDistance > 0.01f
            ? 1f - Mathf.Clamp01(remainingDistance / approachStartDistance)
            : 1f;
        float secondsLeft = remainingDistance / approachSpeed + targetPoint.InteractDuration;
        PublishThreat(travelled * ApproachShareOfThreat, secondsLeft);
    }

    private void PublishInteractThreat()
    {
        float duration = targetPoint.InteractDuration;
        float interacted = duration > 0f ? 1f - Mathf.Clamp01(timer / duration) : 1f;
        PublishThreat(ApproachShareOfThreat + interacted * (1f - ApproachShareOfThreat), Mathf.Max(0f, timer));
    }

    private void PublishThreat(float progress, float secondsLeft)
    {
        if (!IsServer)
            return;

        replicatedThreatening.Value = true;
        threatProgress.Value = Mathf.Clamp01(progress);
        secondsUntilRaise.Value = Mathf.Max(0f, secondsLeft);
    }

    private void ClearThreat()
    {
        if (!IsServer)
            return;

        replicatedThreatening.Value = false;
        threatProgress.Value = 0f;
        secondsUntilRaise.Value = 0f;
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
