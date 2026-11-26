using UnityEngine;

public static class DetectionFloorProbe
{
    private const float OriginLift = 0.25f;
    private const float MaxProbeDistance = 100f;
    private const float FallbackSphereRadius = 0.35f;

    public static bool TrySampleFloor(Vector3 worldPosition, LayerMask floorMask, out float floorY)
    {
        floorY = worldPosition.y;

        if (floorMask.value == 0)
            return false;

        Vector3 origin = worldPosition + Vector3.up * OriginLift;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, MaxProbeDistance, floorMask, QueryTriggerInteraction.Ignore))
        {
            floorY = hit.point.y;
            return true;
        }

        Vector3 sphereOrigin = worldPosition + Vector3.up * (OriginLift + FallbackSphereRadius);
        if (Physics.SphereCast(sphereOrigin, FallbackSphereRadius, Vector3.down, out hit, MaxProbeDistance, floorMask, QueryTriggerInteraction.Ignore))
        {
            floorY = hit.point.y;
            return true;
        }

        return false;
    }
}
