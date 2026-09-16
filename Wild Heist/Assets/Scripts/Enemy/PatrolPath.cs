using UnityEngine;

public enum PatrolPathMode
{
    Loop,
    PingPong
}

public class PatrolPath : MonoBehaviour
{
    [SerializeField] private Transform[] waypoints;
    [SerializeField] private PatrolPathMode pathMode = PatrolPathMode.Loop;

    public Transform[] Waypoints => waypoints;
    public PatrolPathMode PathMode => pathMode;

    public int GetNextWaypointIndex(int currentIndex, ref int direction)
    {
        int count = waypoints != null ? waypoints.Length : 0;
        if (count <= 1)
            return 0;

        if (pathMode == PatrolPathMode.Loop)
            return (currentIndex + 1) % count;

        int nextIndex = currentIndex + direction;
        if (nextIndex >= count || nextIndex < 0)
        {
            direction = -direction;
            nextIndex = currentIndex + direction;
        }

        return nextIndex;
    }

    private void Awake()
    {
        if (waypoints == null || waypoints.Length == 0)
            CollectChildWaypoints();
    }

    public void CollectChildWaypoints()
    {
        int childCount = transform.childCount;
        waypoints = new Transform[childCount];

        for (int i = 0; i < childCount; i++)
            waypoints[i] = transform.GetChild(i);
    }

    public bool TryValidate(out string errorMessage)
    {
        if (waypoints == null || waypoints.Length == 0)
        {
            errorMessage = $"[{nameof(PatrolPath)}] '{name}' has no waypoints. Add child transforms under this object.";
            return false;
        }

        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null)
            {
                errorMessage = $"[{nameof(PatrolPath)}] '{name}' has a null entry at index {i}.";
                return false;
            }
        }

        errorMessage = null;
        return true;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (waypoints == null || waypoints.Length == 0)
            CollectChildWaypoints();
    }

    private void OnDrawGizmos()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
        for (int i = 0; i < waypoints.Length; i++)
        {
            Transform waypoint = waypoints[i];
            if (waypoint == null)
                continue;

            Gizmos.DrawSphere(waypoint.position, 0.35f);

            bool isLast = i == waypoints.Length - 1;
            if (pathMode == PatrolPathMode.PingPong && isLast)
                continue;

            Transform next = waypoints[isLast ? 0 : i + 1];
            if (next != null)
                Gizmos.DrawLine(waypoint.position, next.position);
        }
    }
#endif
}
