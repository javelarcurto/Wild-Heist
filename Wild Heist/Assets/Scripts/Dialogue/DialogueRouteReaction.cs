using UnityEngine;

/// <summary>Server hook for dialogue UnityEvents: swap this guard's patrol path.</summary>
[RequireComponent(typeof(PatrolBehavior))]
public class DialogueRouteReaction : MonoBehaviour
{
    [SerializeField] private PatrolBehavior patrol;
    [SerializeField] private PatrolPath targetPath;
    [SerializeField] private bool restartFromFirstWaypoint = true;

    private void Awake()
    {
        if (patrol == null)
            patrol = GetComponent<PatrolBehavior>();

        if (patrol == null)
            Debug.LogError($"[{nameof(DialogueRouteReaction)}] '{name}' needs a {nameof(PatrolBehavior)}.");

        if (targetPath == null)
            Debug.LogError($"[{nameof(DialogueRouteReaction)}] '{name}' needs a target {nameof(PatrolPath)}.");
    }

    public void ApplyRoute()
    {
        if (patrol == null || targetPath == null)
            return;

        patrol.SetPatrolPath(targetPath, restartFromFirstWaypoint);
    }
}
