using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(NavMeshMovement))]
[RequireComponent(typeof(PatrolBehavior))]
public class Enemy : NetworkBehaviour
{
    private NavMeshAgent agent;
    private PatrolBehavior patrol;
    private readonly Dictionary<EnemyState, IEnemyStateHandler> stateHandlers = new();
    private IEnemyStateHandler currentHandler;
    private EnemyState currentState;

    public PatrolBehavior Patrol => patrol;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        patrol = GetComponent<PatrolBehavior>();

        stateHandlers[EnemyState.Patrol] = new PatrolStateHandler();
        stateHandlers[EnemyState.Chase] = new ChaseStateHandler();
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

        if (currentHandler != null && currentState == newState)
            return;

        currentHandler?.Exit(this);
        currentState = newState;
        currentHandler = stateHandlers[newState];
        currentHandler.Enter(this, context);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            if (!patrol.TryValidateConfiguration(out string configError))
            {
                Debug.LogError(configError);
                return;
            }

            agent.enabled = true;
            StartCoroutine(StartBehaviorWhenNavMeshReady());
        }
        else
        {
            agent.enabled = false;
            patrol.StopPatrol();
        }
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
        base.OnNetworkDespawn();
    }
}
