using UnityEngine;

public static class DetectionViewGroundSampler
{
    private const float ProbeHeight = 4f;
    private const float ProbeDepth = 6f;

    public static bool TrySampleGround(Vector3 worldPosition, LayerMask groundMask, out float groundY)
    {
        groundY = worldPosition.y;

        if (groundMask.value == 0)
            return false;

        Vector3 origin = worldPosition + Vector3.up * ProbeHeight;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, ProbeHeight + ProbeDepth, groundMask, QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
            return true;
        }

        return false;
    }
}
