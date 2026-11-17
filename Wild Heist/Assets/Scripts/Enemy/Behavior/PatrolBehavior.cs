using UnityEngine;

public enum PatrolMode
{
    Position = 0,
    Rotation = 1
}

[AddComponentMenu("Wild Heist/NPC/Core/Patrol Behavior")]
public class PatrolBehavior : MonoBehaviour
{
    [SerializeField] private PatrolPath patrolPath;
    [SerializeField] private PatrolMode patrolMode = PatrolMode.Position;
    [SerializeField] private float waitTimeAtWaypoint = 1f;
    [SerializeField] private float lookAngularSpeed = 90f;
    [SerializeField] private float lookArriveAngle = 3f;

    private NavMeshMovement movement;
    private Enemy enemy;
    private NpcRoutine routine;
    private Transform[] waypoints;
    private int currentIndex;
    private int travelDirection = 1;
    private float waitTimer;
    private bool waiting;
    private bool isPatrolling;
    private bool hasStartedPatrol;
    private PatrolPath originalPath;
    private int originalIndex;
    private int originalDirection = 1;
    private bool hasTemporaryPath;
    private bool returningToPost;
    private WaypointActionEntry activeAction;

    public PatrolMode Mode => patrolMode;
    public bool HasTemporaryPath => hasTemporaryPath;
    public PatrolPath Path => patrolPath;
    public float LookAngularSpeed => lookAngularSpeed;
    public float WaitTimeAtWaypoint => waitTimeAtWaypoint;

    private void Awake()
    {
        movement = GetComponent<NavMeshMovement>();
        enemy = GetComponent<Enemy>();
        routine = GetComponent<NpcRoutine>();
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

        if (patrolMode == PatrolMode.Rotation)
        {
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (!TryGetLookDirectionFlat(waypoints[i].position, out _))
                {
                    errorMessage = $"[{nameof(PatrolBehavior)}] '{name}' Rotation mode: waypoint '{waypoints[i].name}' is at the same XZ as the NPC. Move look targets away from the camera origin.";
                    return false;
                }
            }
        }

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
        hasStartedPatrol = true;
        waiting = false;
        currentIndex = 0;
        travelDirection = 1;

        if (patrolMode == PatrolMode.Rotation)
        {
            movement?.StopMoving();
            // Já alinhado ao look 0: não espera confirmação de chegada — entra no wait e segue a rota.
            if (HasArrivedAtCurrentLookTarget())
                BeginWaitAtCurrentWaypoint();
            return;
        }

        MoveToCurrentWaypoint();
        // Já no waypoint 0 (ex.: spawn no PathStart): inicia a patrulha sem depender do HasReachedDestination do agent.
        if (HasArrivedAtCurrentPositionTarget())
            BeginWaitAtCurrentWaypoint();
    }

    public void ResumePatrol()
    {
        if (!hasStartedPatrol)
        {
            StartPatrol();
            return;
        }

        if (!TryValidateConfiguration(out string errorMessage))
        {
            Debug.LogError(errorMessage);
            return;
        }

        isPatrolling = true;
        EndActiveAction();

        if (patrolMode == PatrolMode.Rotation)
        {
            if (ShouldReturnToPost())
            {
                returningToPost = true;
                waiting = false;
                movement?.Walk(enemy.PostPosition, movement.Speed);
                return;
            }

            returningToPost = false;
            return;
        }

        if (waiting && HasArrivedAtCurrentPositionTarget())
            return;

        waiting = false;
        MoveToCurrentWaypoint();
    }

    public void StopPatrol()
    {
        isPatrolling = false;
        returningToPost = false;
        EndActiveAction();
    }

    /// <summary>Server: troca a rota pela ronda temporária da jaula, preservando índice/direção da rota original.</summary>
    public void BeginTemporaryPatrol(PatrolPath temporaryPath)
    {
        if (temporaryPath == null)
        {
            Debug.LogError($"[{nameof(PatrolBehavior)}] '{name}' BeginTemporaryPatrol called with a null path.");
            return;
        }

        if (!hasTemporaryPath)
        {
            originalPath = patrolPath;
            originalIndex = currentIndex;
            originalDirection = travelDirection;
            hasTemporaryPath = true;
        }

        patrolPath = temporaryPath;
        temporaryPath.CollectChildWaypoints();
        CacheWaypointsFromPath();

        if (!temporaryPath.TryValidate(out string errorMessage))
        {
            Debug.LogError(errorMessage);
            return;
        }

        isPatrolling = true;
        hasStartedPatrol = true;
        waiting = false;
        currentIndex = 0;
        travelDirection = 1;
        MoveToCurrentWaypoint();

        if (HasArrivedAtCurrentPositionTarget())
            BeginWaitAtCurrentWaypoint();
    }

    /// <summary>Server: restaura a rota original salva em BeginTemporaryPatrol.</summary>
    public void EndTemporaryPatrol()
    {
        if (!hasTemporaryPath)
            return;

        patrolPath = originalPath;
        currentIndex = originalIndex;
        travelDirection = originalDirection;
        hasTemporaryPath = false;
        originalPath = null;
        CacheWaypointsFromPath();
        waiting = false;
        isPatrolling = false;
    }

    /// <summary>Server: troca entre rota de descanso e rota normal (não usar com rota temporária de jaula).</summary>
    public void SetPatrolPath(PatrolPath path, bool restartFromFirstWaypoint)
    {
        if (path == null)
        {
            Debug.LogError($"[{nameof(PatrolBehavior)}] '{name}' SetPatrolPath called with a null path.");
            return;
        }

        if (hasTemporaryPath)
        {
            Debug.LogError($"[{nameof(PatrolBehavior)}] '{name}' cannot swap patrol path while a prison temporary path is active.");
            return;
        }

        patrolPath = path;
        path.CollectChildWaypoints();
        CacheWaypointsFromPath();

        if (!path.TryValidate(out string errorMessage))
        {
            Debug.LogError(errorMessage);
            return;
        }

        if (!restartFromFirstWaypoint)
            return;

        currentIndex = 0;
        travelDirection = 1;
        waiting = false;

        if (!isPatrolling)
            return;

        if (patrolMode == PatrolMode.Rotation)
        {
            if (HasArrivedAtCurrentLookTarget())
                BeginWaitAtCurrentWaypoint();
            return;
        }

        MoveToCurrentWaypoint();
        if (HasArrivedAtCurrentPositionTarget())
            BeginWaitAtCurrentWaypoint();
    }

    public void TickPatrol(float deltaTime)
    {
        if (!isPatrolling)
            return;

        if (patrolMode == PatrolMode.Rotation)
        {
            TickRotationPatrol(deltaTime);
            return;
        }

        if (movement == null)
            return;

        if (waiting)
        {
            waitTimer -= deltaTime;
            if (waitTimer <= 0f)
            {
                waiting = false;
                EndActiveAction();
                AdvanceWaypoint();
                MoveToCurrentWaypoint();
            }

            return;
        }

        if (HasArrivedAtCurrentPositionTarget())
            BeginWaitAtCurrentWaypoint();
    }

    private void TickRotationPatrol(float deltaTime)
    {
        if (returningToPost)
        {
            TickReturnToPost(deltaTime);
            return;
        }

        if (waiting)
        {
            waitTimer -= deltaTime;
            if (waitTimer <= 0f)
            {
                waiting = false;
                EndActiveAction();
                AdvanceWaypoint();
            }

            return;
        }

        if (waypoints == null || currentIndex < 0 || currentIndex >= waypoints.Length)
            return;

        Transform waypoint = waypoints[currentIndex];
        if (waypoint == null)
            return;

        if (!TryGetLookDirectionFlat(waypoint.position, out Vector3 lookDir))
            return;

        Quaternion targetRotation = Quaternion.LookRotation(lookDir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            lookAngularSpeed * deltaTime);

        if (HasArrivedAtCurrentLookTarget())
            BeginWaitAtCurrentWaypoint();
    }

    private void TickReturnToPost(float deltaTime)
    {
        if (enemy == null || !enemy.HasPostPose)
        {
            returningToPost = false;
            return;
        }

        Vector3 delta = enemy.PostPosition - transform.position;
        delta.y = 0f;
        const float arriveThreshold = 0.4f;
        bool arrived = delta.sqrMagnitude <= arriveThreshold * arriveThreshold
            || (movement != null && movement.HasReachedDestination());

        if (!arrived)
        {
            FaceTowards(enemy.PostPosition, deltaTime);
            return;
        }

        movement?.StopMoving();
        FaceCurrentLookTargetOrPost();
        returningToPost = false;
    }

    private void FaceTowards(Vector3 worldTarget, float deltaTime)
    {
        if (!TryGetLookDirectionFlat(worldTarget, out Vector3 lookDir))
            return;

        Quaternion targetRotation = Quaternion.LookRotation(lookDir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            lookAngularSpeed * deltaTime);
    }

    private void FaceCurrentLookTargetOrPost()
    {
        if (waypoints != null
            && currentIndex >= 0
            && currentIndex < waypoints.Length
            && waypoints[currentIndex] != null
            && TryGetLookDirectionFlat(waypoints[currentIndex].position, out Vector3 lookDir))
        {
            transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
            return;
        }

        if (enemy != null && enemy.HasPostPose)
            transform.rotation = enemy.PostRotation;
    }

    private bool ShouldReturnToPost()
    {
        if (enemy == null || !enemy.HasPostPose || movement == null)
            return false;

        if (enemy.Agent == null || !enemy.Agent.enabled || !enemy.Agent.isOnNavMesh)
            return false;

        Vector3 delta = enemy.PostPosition - transform.position;
        delta.y = 0f;
        return delta.sqrMagnitude > 0.5f * 0.5f;
    }

    private void BeginWaitAtCurrentWaypoint()
    {
        waiting = true;
        waitTimer = waitTimeAtWaypoint;
        activeAction = null;

        Transform waypoint = waypoints != null && currentIndex >= 0 && currentIndex < waypoints.Length
            ? waypoints[currentIndex]
            : null;

        if (routine != null && routine.TryGetAction(patrolPath, currentIndex, out WaypointActionEntry entry))
        {
            activeAction = entry;
            waitTimer = Mathf.Max(0f, entry.duration);
            routine.BeginAction(entry, waypoint);
        }
    }

    private void EndActiveAction()
    {
        if (activeAction == null)
            return;

        routine?.EndAction();
        activeAction = null;
    }

    private bool HasArrivedAtCurrentPositionTarget()
    {
        if (waypoints == null || currentIndex < 0 || currentIndex >= waypoints.Length)
            return false;

        Transform waypoint = waypoints[currentIndex];
        if (waypoint == null)
            return false;

        Vector3 delta = waypoint.position - transform.position;
        delta.y = 0f;
        const float arriveThreshold = 0.35f;
        if (delta.sqrMagnitude <= arriveThreshold * arriveThreshold)
            return true;

        return movement != null && movement.HasReachedDestination();
    }

    private bool HasArrivedAtCurrentLookTarget()
    {
        if (waypoints == null || currentIndex < 0 || currentIndex >= waypoints.Length)
            return false;

        Transform waypoint = waypoints[currentIndex];
        if (waypoint == null)
            return false;

        if (!TryGetLookDirectionFlat(waypoint.position, out Vector3 lookDir))
            return false;

        return Vector3.Angle(GetForwardFlat(), lookDir) <= lookArriveAngle;
    }

    private bool TryGetLookDirectionFlat(Vector3 targetPosition, out Vector3 lookDirFlat)
    {
        lookDirFlat = targetPosition - transform.position;
        lookDirFlat.y = 0f;
        if (lookDirFlat.sqrMagnitude < 0.0001f)
            return false;

        lookDirFlat.Normalize();
        return true;
    }

    private Vector3 GetForwardFlat()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            return Vector3.forward;

        return forward.normalized;
    }

    private void CacheWaypointsFromPath()
    {
        waypoints = patrolPath != null ? patrolPath.Waypoints : null;
    }

    private void MoveToCurrentWaypoint()
    {
        if (movement == null || waypoints == null || currentIndex < 0 || currentIndex >= waypoints.Length)
            return;

        Transform waypoint = waypoints[currentIndex];
        if (waypoint == null)
            return;

        movement.Walk(waypoint.position, movement.Speed);
    }

    private void AdvanceWaypoint()
    {
        if (patrolPath == null || waypoints == null || waypoints.Length == 0)
            return;

        currentIndex = patrolPath.GetNextWaypointIndex(currentIndex, ref travelDirection);
    }

#if UNITY_EDITOR
    [ContextMenu("MoveTransform to PathStart")]
    private void MoveTransformToPathStart()
    {
        if (patrolPath == null)
        {
            Debug.LogError($"[{nameof(PatrolBehavior)}] '{name}' has no Patrol Path assigned.");
            return;
        }

        patrolPath.CollectChildWaypoints();
        CacheWaypointsFromPath();

        if (waypoints == null || waypoints.Length == 0 || waypoints[0] == null)
        {
            Debug.LogError($"[{nameof(PatrolBehavior)}] '{name}' path '{patrolPath.name}' has no waypoint at index 0.");
            return;
        }

        if (patrolMode == PatrolMode.Rotation)
        {
            if (!TryGetLookDirectionFlat(waypoints[0].position, out Vector3 lookDir))
            {
                Debug.LogError($"[{nameof(PatrolBehavior)}] '{name}' Rotation mode: cannot align yaw — waypoint 0 is at the same XZ as the NPC.");
                return;
            }

            UnityEditor.Undo.RecordObject(transform, "Align yaw to PathStart look");
            transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
            UnityEditor.EditorUtility.SetDirty(transform);
            return;
        }

        UnityEditor.Undo.RecordObject(transform, "MoveTransform to PathStart");
        transform.position = waypoints[0].position;
        UnityEditor.EditorUtility.SetDirty(transform);
    }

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
        Vector3 origin = transform.position;

        for (int i = 0; i < waypoints.Length; i++)
        {
            Transform waypoint = waypoints[i];
            if (waypoint == null)
                continue;

            Gizmos.DrawSphere(waypoint.position, 0.35f);

            if (patrolMode == PatrolMode.Rotation)
            {
                Gizmos.DrawLine(origin, waypoint.position);
                continue;
            }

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
