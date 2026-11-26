using UnityEngine;

public static class DetectionFloorProbe
{
    private const float OriginLift = 0.25f;
    private const float MaxProbeDistance = 12f;

    public static bool TrySampleFloor(Vector3 worldPosition, LayerMask floorMask, out float floorY)
    {
        floorY = worldPosition.y;

        if (floorMask.value == 0)
            return false;

        Vector3 origin = worldPosition + Vector3.up * OriginLift;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, MaxProbeDistance, floorMask, QueryTriggerInteraction.Ignore))
            return false;

        floorY = hit.point.y;
        return true;
    }
}
