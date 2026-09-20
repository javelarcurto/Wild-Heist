using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(NavMeshMovement))]
[RequireComponent(typeof(PatrolBehavior))]
[RequireComponent(typeof(PlayerDetection))]
public class Enemy : NetworkBehaviour
{
    private NavMeshAgent agent;
    private NavMeshMovement movement;
    private PatrolBehavior patrol;
    private ChaseBehavior chase;
    private AlarmBehavior alarm;
    private PlayerDetection detection;
    private readonly Dictionary<EnemyState, IEnemyStateHandler> stateHandlers = new();
    private IEnemyStateHandler currentHandler;
    private readonly NetworkVariable<EnemyState> replicatedState = new(
        EnemyState.Patrol,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public PatrolBehavior Patrol => patrol;
    public ChaseBehavior Chase => chase;
    public AlarmBehavior Alarm => alarm;
    public PlayerDetection Detection => detection;
    public NavMeshMovement Movement => movement;
    public NavMeshAgent Agent => agent;
    public EnemyState CurrentState => replicatedState.Value;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        movement = GetComponent<NavMeshMovement>();
        patrol = GetComponent<PatrolBehavior>();
        chase = GetComponent<ChaseBehavior>();
        alarm = GetComponent<AlarmBehavior>();
        detection = GetComponent<PlayerDetection>();

        stateHandlers[EnemyState.Patrol] = new PatrolStateHandler();

        if (chase != null)
            stateHandlers[EnemyState.Chase] = new ChaseStateHandler();

        if (alarm != null)
            stateHandlers[EnemyState.RaiseAlarm] = new AlarmStateHandler();
    }

    private void Update()
    {
        if (!IsServer)
            return;

        currentHandler?.Tick(this);
    }

    public void ChangeState(EnemyState newState, object context = null)
    {
        if (!IsServer)
            return;

        if (currentHandler != null && replicatedState.Value == newState)
            return;

        if (!stateHandlers.TryGetValue(newState, out IEnemyStateHandler nextHandler))
        {
            Debug.LogError($"[{nameof(Enemy)}] '{name}' has no handler for state {newState}. Add the matching reaction component.");
            return;
        }

        currentHandler?.Exit(this);
        replicatedState.Value = newState;
        currentHandler = nextHandler;
        currentHandler.Enter(this, context);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            if (!detection.TryValidateConfiguration(out string detectionError))
            {
                Debug.LogError(detectionError);
                return;
            }

            if (!patrol.TryValidateConfiguration(out string configError))
            {
                Debug.LogError(configError);
                return;
            }

            if (patrol.Mode == PatrolMode.Rotation)
            {
                DisableAgentForRotationPatrol();
                ChangeState(EnemyState.Patrol);
                return;
            }

            agent.enabled = true;
            StartCoroutine(StartBehaviorWhenNavMeshReady());
        }
        else
        {
            agent.enabled = false;
            patrol.StopPatrol();
            chase?.StopChase();
        }
    }

    private void DisableAgentForRotationPatrol()
    {
        if (agent == null)
            return;

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        agent.enabled = false;
    }

    private IEnumerator StartBehaviorWhenNavMeshReady()
    {
        const float sampleRadius = 5f;
        const float timeoutSeconds = 5f;
        float elapsed = 0f;
        NavMeshHit hit;

        while (!NavMesh.SamplePosition(transform.position, out hit, sampleRadius, NavMesh.AllAreas))
        {
            elapsed += Time.deltaTime;
            if (elapsed >= timeoutSeconds)
            {
                Debug.LogError($"[{nameof(Enemy)}] NavMesh not found near '{name}' at {transform.position}. Check bake and agent placement.");
                yield break;
            }

            yield return null;
        }

        agent.Warp(hit.position);

        if (!agent.isOnNavMesh)
        {
            Debug.LogError($"[{nameof(Enemy)}] Failed to place '{name}' on NavMesh after warp.");
            yield break;
        }

        ChangeState(EnemyState.Patrol);
    }

    public override void OnNetworkDespawn()
    {
        currentHandler?.Exit(this);
        currentHandler = null;
        patrol.StopPatrol();
        chase?.StopChase();
        base.OnNetworkDespawn();
    }
}
