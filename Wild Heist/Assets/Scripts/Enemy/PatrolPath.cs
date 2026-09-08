using UnityEngine;

public class PatrolPath : MonoBehaviour
{
    [SerializeField] private Transform[] waypoints;

    public Transform[] Waypoints => waypoints;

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

            Transform next = waypoints[(i + 1) % waypoints.Length];
            if (next != null)
                Gizmos.DrawLine(waypoint.position, next.position);
        }
    }
#endif
}
