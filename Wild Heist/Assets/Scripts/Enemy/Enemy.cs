using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(NavMeshMovement))]
[RequireComponent(typeof(WaypointPatrol))]
public class Enemy : NetworkBehaviour
{
    private NavMeshAgent agent;
    private WaypointPatrol patrol;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        patrol = GetComponent<WaypointPatrol>();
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
            StartCoroutine(StartPatrolWhenNavMeshReady());
        }
        else
        {
            agent.enabled = false;
            patrol.StopPatrol();
            patrol.enabled = false;
        }
    }

    private IEnumerator StartPatrolWhenNavMeshReady()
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

        patrol.StartPatrol();
    }

    public override void OnNetworkDespawn()
    {
        patrol.StopPatrol();
        base.OnNetworkDespawn();
    }
}
