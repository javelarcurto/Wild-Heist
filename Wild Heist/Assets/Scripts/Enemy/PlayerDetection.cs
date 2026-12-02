using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public enum DetectionShapeType
{
    Cone = 0,
    Circle = 1
}

public enum PlayerDetectionFilter
{
    Standard,
    Alerted
}

[AddComponentMenu("Wild Heist/NPC/Senses/Player Detection")]
public class PlayerDetection : NetworkBehaviour
{
    public const ulong NoExcludedClient = ulong.MaxValue;

    [Header("Detection")]
    [SerializeField] private DetectionShapeType detectionShape = DetectionShapeType.Cone;
    [SerializeField] private float detectionRadius = 8f;
    [SerializeField] [Range(1f, 360f)] private float viewAngleDegrees = 90f;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [Tooltip("Layers listed here never block sight, even when they are also in Obstacle Mask (glass, display windows).")]
    [SerializeField] private LayerMask seeThroughMask;
    [SerializeField] [Min(0.1f)] private float maxFloorSeparation = 2f;
    [SerializeField] private LayerMask floorMask;

    [Header("Dialogue Reach")]
    [SerializeField, Min(0.1f)] private float minimumDialogueRadius = 1f;
    [SerializeField, Min(0f)] private float dialogueReachMargin = 0.5f;
    [SerializeField, Min(0.05f)] private float radiusRestoreSeconds = 1.5f;

    private readonly NetworkVariable<float> radiusMultiplier = new(
        1f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private bool isRestoringRadius;
    private bool loggedMissingFloorMask;
    private bool loggedMissingFloorProbe;

    public DetectionShapeType DetectionShape => detectionShape;
    public float BaseDetectionRadius => detectionRadius;
    public float DetectionRadius => detectionRadius * radiusMultiplier.Value;
    public float ViewAngleDegrees => viewAngleDegrees;
    public LayerMask ObstacleMask => obstacleMask;
    public LayerMask SeeThroughMask => seeThroughMask;

    private readonly ConeDetectionShape coneShape = new ConeDetectionShape();
    private readonly CircleDetectionShape circleShape = new CircleDetectionShape();
    private readonly HashSet<ulong> visibleThisTick = new();

    public bool TryValidateConfiguration(out string errorMessage)
    {
        if (detectionRadius <= 0f)
        {
            errorMessage = $"[{nameof(PlayerDetection)}] '{name}' has detectionRadius <= 0. Set a positive radius in the Inspector.";
            return false;
        }

        errorMessage = null;
        return true;
    }

    public bool SharesFloor(Vector3 sensorPosition, Vector3 playerPosition)
    {
        LayerMask resolvedFloorMask = ResolveFloorMask();
        if (resolvedFloorMask.value == 0)
            return true;

        bool sensorHit = DetectionFloorProbe.TrySampleFloor(sensorPosition, resolvedFloorMask, out float sensorFloorY);
        bool playerHit = DetectionFloorProbe.TrySampleFloor(playerPosition, resolvedFloorMask, out float playerFloorY);
        if (!sensorHit || !playerHit)
        {
            if (!loggedMissingFloorProbe)
            {
                Debug.LogError($"[{nameof(PlayerDetection)}] '{name}' could not sample floor under sensor or player. Assign floor colliders on {nameof(floorMask)} layers.");
                loggedMissingFloorProbe = true;
            }

            float fallbackSensorY = sensorHit ? sensorFloorY : sensorPosition.y;
            float fallbackPlayerY = playerHit ? playerFloorY : playerPosition.y;
            return Mathf.Abs(fallbackSensorY - fallbackPlayerY) <= maxFloorSeparation;
        }

        return Mathf.Abs(sensorFloorY - playerFloorY) <= maxFloorSeparation;
    }

    /// <summary>Server: aproxima o raio do cone ao jogador que conversa; o alcance mínimo impede cone zero.</summary>
    public void SetDialogueReach(float distanceToTalker)
    {
        if (!IsServer)
            return;

        isRestoringRadius = false;
        float targetRadius = Mathf.Clamp(distanceToTalker + dialogueReachMargin, minimumDialogueRadius, detectionRadius);
        radiusMultiplier.Value = targetRadius / detectionRadius;
    }

    /// <summary>Server: congela a restauração do raio (usado enquanto um Spotting herda o cone reduzido).</summary>
    public void HoldRadiusRestore()
    {
        if (IsServer)
            isRestoringRadius = false;
    }

    /// <summary>Server: volta o raio ao valor do Inspector em <c>radiusRestoreSeconds</c>.</summary>
    public void ReleaseRadiusRestore()
    {
        if (IsServer && radiusMultiplier.Value < 1f)
            isRestoringRadius = true;
    }

    private void Update()
    {
        if (!IsServer || !isRestoringRadius)
            return;

        float next = Mathf.MoveTowards(radiusMultiplier.Value, 1f, Time.deltaTime / radiusRestoreSeconds);
        radiusMultiplier.Value = next;
        if (next >= 1f)
            isRestoringRadius = false;
    }

    private LayerMask ResolveFloorMask()
    {
        if (floorMask.value != 0)
            return floorMask;

        int ground = LayerMask.GetMask("Ground");
        if (ground != 0)
            return ground;

        if (!loggedMissingFloorMask)
        {
            Debug.LogError($"[{nameof(PlayerDetection)}] '{name}' has no {nameof(floorMask)} and layer Ground was not found. Floor separation will be skipped.");
            loggedMissingFloorMask = true;
        }

        return 0;
    }

    public bool TryDetectPlayer(
        out ulong clientId,
        out Vector3 position,
        PlayerDetectionFilter filter = PlayerDetectionFilter.Standard,
        ulong excludedClientId = NoExcludedClient)
    {
        clientId = 0;
        position = Vector3.zero;

        if (NetworkManager.Singleton == null || !TryGetForwardFlat(out Vector3 forwardFlat))
            return false;

        foreach (ulong connectedClientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (connectedClientId == excludedClientId)
                continue;

            if (!TryGetVisiblePlayer(connectedClientId, forwardFlat, DetectionRadius, out NetworkObject player))
                continue;

            if (!PassesReactionFilter(player, filter))
                continue;

            clientId = connectedClientId;
            position = player.transform.position;
            return true;
        }

        return false;
    }

    /// <summary>Server: o cliente está dentro do cone de raio <paramref name="radius"/> e passa pelo filtro de reação?</summary>
    public bool TryFindVisibleClient(ulong clientId, float radius, PlayerDetectionFilter filter, out Vector3 position)
    {
        position = Vector3.zero;

        if (NetworkManager.Singleton == null || !TryGetForwardFlat(out Vector3 forwardFlat))
            return false;

        if (!TryGetVisiblePlayer(clientId, forwardFlat, radius, out NetworkObject player))
            return false;

        if (!PassesReactionFilter(player, filter))
            return false;

        position = player.transform.position;
        return true;
    }

    public void RefreshInvestigateSpotters(Enemy enemy, HashSet<ulong> trackedClientIds)
    {
        visibleThisTick.Clear();

        if (NetworkManager.Singleton != null && TryGetForwardFlat(out Vector3 forwardFlat))
        {
            foreach (ulong connectedClientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                if (!TryGetVisiblePlayer(connectedClientId, forwardFlat, DetectionRadius, out NetworkObject player))
                    continue;

                if (player.TryGetComponent(out PlayerInfiltrator infiltrator) && infiltrator.HasActiveDisguise && !DetectionRules.ShouldReact(player.gameObject))
                    continue;

                visibleThisTick.Add(connectedClientId);
                if (player.TryGetComponent(out PlayerSuspicion suspicion))
                    suspicion.SetInvestigateSpotterServer(enemy, true);
            }
        }

        foreach (ulong trackedClientId in trackedClientIds)
        {
            if (!visibleThisTick.Contains(trackedClientId))
                SetInvestigateSpotter(enemy, trackedClientId, false);
        }

        trackedClientIds.Clear();
        trackedClientIds.UnionWith(visibleThisTick);
    }

    public void ClearInvestigateSpotters(Enemy enemy, HashSet<ulong> trackedClientIds)
    {
        foreach (ulong trackedClientId in trackedClientIds)
            SetInvestigateSpotter(enemy, trackedClientId, false);

        trackedClientIds.Clear();
    }

    private static bool PassesReactionFilter(NetworkObject player, PlayerDetectionFilter filter)
    {
        bool isDisguisedInfiltrator = player.TryGetComponent(out PlayerInfiltrator infiltrator) && infiltrator.HasActiveDisguise;
        if (isDisguisedInfiltrator)
            return DetectionRules.ShouldReact(player.gameObject);

        if (filter == PlayerDetectionFilter.Standard)
            return DetectionRules.ShouldReact(player.gameObject);

        return true;
    }

    private static void SetInvestigateSpotter(Enemy enemy, ulong clientId, bool spotting)
    {
        if (NetworkManager.Singleton == null
            || !NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client)
            || client.PlayerObject == null)
            return;

        if (client.PlayerObject.TryGetComponent(out PlayerSuspicion suspicion))
            suspicion.SetInvestigateSpotterServer(enemy, spotting);
    }

    private bool TryGetForwardFlat(out Vector3 forwardFlat)
    {
        forwardFlat = transform.forward;
        forwardFlat.y = 0f;
        if (forwardFlat.sqrMagnitude >= 0.0001f)
        {
            forwardFlat.Normalize();
            return true;
        }

        if (detectionShape == DetectionShapeType.Cone)
            return false;

        forwardFlat = Vector3.forward;
        return true;
    }

    private bool TryGetVisiblePlayer(ulong clientId, Vector3 forwardFlat, float radius, out NetworkObject player)
    {
        player = null;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
            return false;

        if (client.PlayerObject == null || !client.PlayerObject.IsSpawned)
            return false;

        if (client.PlayerObject.TryGetComponent<PlayerController>(out var playerController))
        {
            if (playerController.isHidde || playerController.IsImprisoned)
                return false;
        }

        Transform playerTransform = client.PlayerObject.transform;
        if (!SharesFloor(transform.position, playerTransform.position))
            return false;

        DetectionContext context = new DetectionContext(
            transform,
            playerTransform,
            transform.position,
            forwardFlat,
            playerTransform.position,
            radius,
            viewAngleDegrees,
            obstacleMask,
            seeThroughMask);

        if (!ResolveShape(detectionShape).IsPlayerDetected(in context))
            return false;

        player = client.PlayerObject;
        return true;
    }

    private IDetectionShape ResolveShape(DetectionShapeType shapeType)
    {
        return shapeType == DetectionShapeType.Circle ? circleShape : coneShape;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position;
        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.35f);
        DrawWireCircle(origin, DetectionRadius);

        if (detectionShape == DetectionShapeType.Circle)
            return;

        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            return;
        forward.Normalize();

        Quaternion left = Quaternion.AngleAxis(-viewAngleDegrees * 0.5f, Vector3.up);
        Quaternion right = Quaternion.AngleAxis(viewAngleDegrees * 0.5f, Vector3.up);
        Vector3 leftDir = left * forward;
        Vector3 rightDir = right * forward;

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
        Gizmos.DrawLine(origin, origin + leftDir * DetectionRadius);
        Gizmos.DrawLine(origin, origin + rightDir * DetectionRadius);
        Gizmos.DrawLine(origin + leftDir * DetectionRadius, origin + rightDir * DetectionRadius);
    }

    private static void DrawWireCircle(Vector3 center, float radius, int segments = 32)
    {
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
#endif
}
