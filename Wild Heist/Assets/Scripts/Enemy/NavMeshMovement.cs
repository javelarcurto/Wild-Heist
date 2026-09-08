using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class NavMeshMovement : Movement
{
    private NavMeshAgent agent;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    public override void Walk(Vector3 destination)
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return;

        if (!agent.isOnNavMesh)
        {
            Debug.LogWarning($"[NavMeshMovement] Agent is not on NavMesh: {name}");
            return;
        }

        Vector3 target = destination;
        if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            target = hit.position;

        agent.speed = speed;
        agent.isStopped = false;
        agent.SetDestination(target);
    }

    public bool HasReachedDestination(float threshold = 0.25f)
    {
        if (agent == null || !agent.isActiveAndEnabled || agent.pathPending)
            return false;

        if (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete)
            return false;

        return agent.remainingDistance <= agent.stoppingDistance + threshold;
    }
}
