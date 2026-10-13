using Unity.Netcode;
using UnityEngine;

public enum DetectionShapeType
{
    Cone = 0,
    Circle = 1
}

public class PlayerDetection : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private DetectionShapeType detectionShape = DetectionShapeType.Cone;
    [SerializeField] private float detectionRadius = 8f;
    [SerializeField] [Range(1f, 360f)] private float viewAngleDegrees = 90f;
    [SerializeField] private LayerMask obstacleMask = ~0;

    public DetectionShapeType DetectionShape => detectionShape;
    public float DetectionRadius => detectionRadius;
    public float ViewAngleDegrees => viewAngleDegrees;
    public LayerMask ObstacleMask => obstacleMask;

    private readonly ConeDetectionShape coneShape = new ConeDetectionShape();
    private readonly CircleDetectionShape circleShape = new CircleDetectionShape();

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

    public bool TryDetectPlayer(out ulong clientId, out Vector3 position)
    {
        clientId = 0;
        position = Vector3.zero;

        if (NetworkManager.Singleton == null)
            return false;

        Vector3 forwardFlat = transform.forward;
        forwardFlat.y = 0f;
        if (forwardFlat.sqrMagnitude >= 0.0001f)
            forwardFlat.Normalize();
        else if (detectionShape == DetectionShapeType.Cone)
            return false;
        else
            forwardFlat = Vector3.forward;

        IDetectionShape shape = ResolveShape(detectionShape);
        Vector3 origin = transform.position;

        foreach (ulong connectedClientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(connectedClientId, out NetworkClient client))
                continue;

            if (client.PlayerObject == null || !client.PlayerObject.IsSpawned)
                continue;

            Transform playerTransform = client.PlayerObject.transform;
            Vector3 playerPosition = playerTransform.position;

            DetectionContext context = new DetectionContext(
                transform,
                playerTransform,
                origin,
                forwardFlat,
                playerPosition,
                detectionRadius,
                viewAngleDegrees,
                obstacleMask);

            if (!shape.IsPlayerDetected(in context))
                continue;

            if (IsAllowedInArea(client.PlayerObject.gameObject, playerPosition))
                continue;

            clientId = connectedClientId;
            position = playerPosition;
            return true;
        }

        return false;
    }

    private static bool IsAllowedInArea(GameObject player, Vector3 playerPosition)
    {
        return PlayerInfiltrator.IsInfiltrator(player) && !GameArea.IsRestricted(playerPosition);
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
