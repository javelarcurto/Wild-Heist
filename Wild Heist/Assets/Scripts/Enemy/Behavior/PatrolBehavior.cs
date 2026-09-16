using UnityEngine;

public class PatrolBehavior : MonoBehaviour
{
    [SerializeField] private PatrolPath patrolPath;
    [SerializeField] private float waitTimeAtWaypoint = 1f;

    private NavMeshMovement movement;
    private Transform[] waypoints;
    private int currentIndex;
    private int travelDirection = 1;
    private float waitTimer;
    private bool waiting;
    private bool isPatrolling;

    private void Awake()
    {
        movement = GetComponent<NavMeshMovement>();
        CacheWaypointsFromPath();
    }

    public bool TryValidateConfiguration(out string errorMessage)
    {
        if (patrolPath == null)
        {
            errorMessage = $"[{nameof(PatrolBehavior)}] '{name}' has no Patrol Path assigned. Assign a {nameof(PatrolPath)} in the Inspector.";
            return false;
        }

        patrolPath.CollectChildWaypoints();
        CacheWaypointsFromPath();

        if (!patrolPath.TryValidate(out errorMessage))
            return false;

        errorMessage = null;
        return true;
    }

    public void StartPatrol()
    {
        if (!TryValidateConfiguration(out string errorMessage))
        {
            Debug.LogError(errorMessage);
            return;
        }

        isPatrolling = true;
        waiting = false;
        currentIndex = 0;
        travelDirection = 1;
        MoveToCurrentWaypoint();
    }

    public void StopPatrol()
    {
        isPatrolling = false;
    }

    public void TickPatrol(float deltaTime)
    {
        if (!isPatrolling || movement == null)
            return;

        if (waiting)
        {
            waitTimer -= deltaTime;
            if (waitTimer <= 0f)
            {
                waiting = false;
                AdvanceWaypoint();
                MoveToCurrentWaypoint();
            }

            return;
        }

        if (movement.HasReachedDestination())
        {
            waiting = true;
            waitTimer = waitTimeAtWaypoint;
        }
    }

    private void CacheWaypointsFromPath()
    {
        waypoints = patrolPath != null ? patrolPath.Waypoints : null;
    }

    private void MoveToCurrentWaypoint()
    {
        Transform waypoint = waypoints[currentIndex];
        if (waypoint == null)
            return;

        movement.Walk(waypoint.position);
    }

    private void AdvanceWaypoint()
    {
        if (patrolPath == null || waypoints == null || waypoints.Length == 0)
            return;

        currentIndex = patrolPath.GetNextWaypointIndex(currentIndex, ref travelDirection);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (patrolPath == null)
            return;

        patrolPath.CollectChildWaypoints();
        CacheWaypointsFromPath();
    }

    private void OnDrawGizmosSelected()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;

        Gizmos.color = Color.yellow;
        for (int i = 0; i < waypoints.Length; i++)
        {
            Transform waypoint = waypoints[i];
            if (waypoint == null)
                continue;

            Gizmos.DrawSphere(waypoint.position, 0.35f);

            bool isLast = i == waypoints.Length - 1;
            bool closeLoop = patrolPath == null || patrolPath.PathMode == PatrolPathMode.Loop;
            if (!closeLoop && isLast)
                continue;

            Transform next = waypoints[isLast ? 0 : i + 1];
            if (next != null)
                Gizmos.DrawLine(waypoint.position, next.position);
        }
    }
#endif
}
