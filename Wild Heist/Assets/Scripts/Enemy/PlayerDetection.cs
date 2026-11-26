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
public class PlayerDetection : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private DetectionShapeType detectionShape = DetectionShapeType.Cone;
    [SerializeField] private float detectionRadius = 8f;
    [SerializeField] [Range(1f, 360f)] private float viewAngleDegrees = 90f;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField] [Min(0.1f)] private float maxFloorSeparation = 2f;
    [SerializeField] private LayerMask floorMask;

    public DetectionShapeType DetectionShape => detectionShape;
    public float DetectionRadius => detectionRadius;
    public float ViewAngleDegrees => viewAngleDegrees;
    public LayerMask ObstacleMask => obstacleMask;

    private readonly ConeDetectionShape coneShape = new ConeDetectionShape();
    private readonly CircleDetectionShape circleShape = new CircleDetectionShape();
    private readonly HashSet<ulong> visibleThisTick = new();
    private bool loggedMissingFloorMask;
    private bool loggedMissingFloorProbe;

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

    public bool TryDetectPlayer(out ulong clientId, out Vector3 position, PlayerDetectionFilter filter = PlayerDetectionFilter.Standard)
    {
        clientId = 0;
        position = Vector3.zero;

        if (NetworkManager.Singleton == null || !TryGetForwardFlat(out Vector3 forwardFlat))
            return false;

        foreach (ulong connectedClientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (!TryGetVisiblePlayer(connectedClientId, forwardFlat, out NetworkObject player))
                continue;

            bool isDisguisedInfiltrator = player.TryGetComponent(out PlayerInfiltrator infiltrator) && infiltrator.HasActiveDisguise;
            if (isDisguisedInfiltrator)
            {
                if (!DetectionRules.ShouldReact(player.gameObject))
                    continue;
            }
            else if (filter == PlayerDetectionFilter.Standard && !DetectionRules.ShouldReact(player.gameObject))
                continue;

            clientId = connectedClientId;
            position = player.transform.position;
            return true;
        }

        return false;
    }

    public void RefreshInvestigateSpotters(Enemy enemy, HashSet<ulong> trackedClientIds)
    {
        visibleThisTick.Clear();

        if (NetworkManager.Singleton != null && TryGetForwardFlat(out Vector3 forwardFlat))
        {
            foreach (ulong connectedClientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                if (!TryGetVisiblePlayer(connectedClientId, forwardFlat, out NetworkObject player))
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

    private bool TryGetVisiblePlayer(ulong clientId, Vector3 forwardFlat, out NetworkObject player)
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
            detectionRadius,
            viewAngleDegrees,
            obstacleMask);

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
        DrawWireCircle(origin, detectionRadius);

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
        Gizmos.DrawLine(origin, origin + leftDir * detectionRadius);
        Gizmos.DrawLine(origin, origin + rightDir * detectionRadius);
        Gizmos.DrawLine(origin + leftDir * detectionRadius, origin + rightDir * detectionRadius);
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