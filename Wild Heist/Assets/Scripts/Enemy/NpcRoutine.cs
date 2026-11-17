using System;
using System.Collections.Generic;
using UnityEngine;

public enum WaypointFacing
{
    None = 0,
    WaypointForward = 1,
    LookAtTransform = 2
}

[Serializable]
public class WaypointActionEntry
{
    [Tooltip("Null = main PatrolBehavior path.")]
    public PatrolPath route;
    public int waypointIndex;
    [Min(0f)] public float duration = 1f;
    public WaypointFacing facing = WaypointFacing.None;
    public Transform lookAt;
    public string animationTrigger = "";
    public string animationBool = "";
}

[AddComponentMenu("Wild Heist/NPC/Patrol/Npc Routine")]
public class NpcRoutine : MonoBehaviour
{
    [SerializeField] private List<WaypointActionEntry> actions = new();

    private Enemy enemy;
    private PatrolBehavior patrol;
    private EnemyRestController rest;
    private string activeBool;
    private bool actionRunning;

    public IReadOnlyList<WaypointActionEntry> Actions => actions;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        patrol = GetComponent<PatrolBehavior>();
        rest = GetComponent<EnemyRestController>();
    }

    public bool TryGetAction(PatrolPath activeRoute, int waypointIndex, out WaypointActionEntry entry)
    {
        entry = null;
        if (actions == null || actions.Count == 0)
            return false;

        for (int i = 0; i < actions.Count; i++)
        {
            WaypointActionEntry candidate = actions[i];
            if (candidate == null)
                continue;

            if (candidate.waypointIndex != waypointIndex)
                continue;

            PatrolPath resolvedRoute = candidate.route != null ? candidate.route : patrol != null ? patrol.Path : null;
            if (resolvedRoute != activeRoute)
                continue;

            entry = candidate;
            return true;
        }

        return false;
    }

    public void BeginAction(WaypointActionEntry entry, Transform waypoint)
    {
        EndAction();
        if (entry == null)
            return;

        actionRunning = true;

        if (entry.facing == WaypointFacing.WaypointForward && waypoint != null)
        {
            Vector3 forward = waypoint.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        }
        else if (entry.facing == WaypointFacing.LookAtTransform && entry.lookAt != null)
        {
            Vector3 to = entry.lookAt.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
        }

        EnemyAnimationDriver driver = enemy != null ? enemy.AnimationDriver : GetComponent<EnemyAnimationDriver>();
        if (driver == null)
            return;

        if (!string.IsNullOrEmpty(entry.animationTrigger))
            driver.PlayTrigger(entry.animationTrigger);

        if (!string.IsNullOrEmpty(entry.animationBool))
        {
            activeBool = entry.animationBool;
            driver.SetBool(activeBool, true);
        }
    }

    public void EndAction()
    {
        if (!actionRunning)
            return;

        actionRunning = false;

        if (!string.IsNullOrEmpty(activeBool))
        {
            EnemyAnimationDriver driver = enemy != null ? enemy.AnimationDriver : GetComponent<EnemyAnimationDriver>();
            driver?.SetBool(activeBool, false);
            activeBool = null;
        }
    }

    public bool TryValidate(out List<string> errors)
    {
        errors = new List<string>();
        if (actions == null || actions.Count == 0)
            return true;

        PatrolPath mainPath = patrol != null ? patrol.Path : null;
        PatrolPath restPath = rest != null ? rest.RestPatrolPath : null;
        var seen = new HashSet<string>();

        for (int i = 0; i < actions.Count; i++)
        {
            WaypointActionEntry entry = actions[i];
            if (entry == null)
                continue;

            PatrolPath route = entry.route != null ? entry.route : mainPath;
            if (route == null)
            {
                errors.Add($"[{nameof(NpcRoutine)}] '{name}' action {i} has no route.");
                continue;
            }

            if (route != mainPath && route != restPath)
                errors.Add($"[{nameof(NpcRoutine)}] '{name}' action {i} route '{route.name}' is neither main nor rest path.");

            route.CollectChildWaypoints();
            Transform[] waypoints = route.Waypoints;
            if (waypoints == null || entry.waypointIndex < 0 || entry.waypointIndex >= waypoints.Length)
                errors.Add($"[{nameof(NpcRoutine)}] '{name}' action {i} waypoint index {entry.waypointIndex} is out of range for '{route.name}'.");

            if (entry.facing == WaypointFacing.LookAtTransform && entry.lookAt == null)
                errors.Add($"[{nameof(NpcRoutine)}] '{name}' action {i} uses LookAtTransform without a target.");

            string key = $"{route.GetInstanceID()}:{entry.waypointIndex}";
            if (!seen.Add(key))
                errors.Add($"[{nameof(NpcRoutine)}] '{name}' has duplicate action for '{route.name}' index {entry.waypointIndex}.");
        }

        return errors.Count == 0;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (actions == null)
            return;

        PatrolPath mainPath = patrol != null ? patrol.Path : GetComponent<PatrolBehavior>()?.Path;
        for (int i = 0; i < actions.Count; i++)
        {
            WaypointActionEntry entry = actions[i];
            if (entry == null)
                continue;

            PatrolPath route = entry.route != null ? entry.route : mainPath;
            if (route == null)
                continue;

            route.CollectChildWaypoints();
            Transform[] waypoints = route.Waypoints;
            if (waypoints == null || entry.waypointIndex < 0 || entry.waypointIndex >= waypoints.Length)
                continue;

            Transform waypoint = waypoints[entry.waypointIndex];
            if (waypoint == null)
                continue;

            UnityEditor.Handles.Label(waypoint.position + Vector3.up * 0.6f, $"Action {entry.waypointIndex}: {entry.duration:0.#}s");
        }
    }
#endif
}
