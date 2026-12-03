using UnityEngine;

public static class DetectionViewGroundSampler
{
    private const float ProbeHeight = 4f;
    private const float ProbeDepth = 6f;
    private const float OriginProbeHeight = 0.5f;
    private const float OriginProbeDepth = 2f;
    private const float StepMargin = 0.05f;
    private const float MinSlopeCheckStep = 0.05f;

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

    /// <summary>Floor right under the sensor: short probe first (characters), long probe as fallback (cameras mounted high).</summary>
    public static bool TryFindOriginGround(Vector3 worldPosition, LayerMask groundMask, out float groundY)
    {
        groundY = worldPosition.y;

        if (groundMask.value == 0)
            return false;

        Vector3 origin = worldPosition + Vector3.up * OriginProbeHeight;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, OriginProbeHeight + OriginProbeDepth, groundMask, QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
            return true;
        }

        return TrySampleGround(worldPosition, groundMask, out groundY);
    }

    /// <summary>Finds the ground at <paramref name="flatTarget"/> reachable from <paramref name="previous"/>: only the connected surface within slope and drop limits qualifies, so upper floors, ceilings and wall tops are never picked.</summary>
    public static bool TryStepGround(
        Vector3 previous,
        Vector3 flatTarget,
        float horizontalStep,
        in DetectionViewGroundSettings settings,
        out Vector3 point)
    {
        point = previous;

        float slopeRadians = settings.MaxSlopeDegrees * Mathf.Deg2Rad;
        float allowedDelta = Mathf.Max(horizontalStep, 0.1f) * Mathf.Tan(slopeRadians) + StepMargin;

        Vector3 origin = new Vector3(flatTarget.x, previous.y + allowedDelta, flatTarget.z);
        float length = allowedDelta + settings.MaxDropHeight;

        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, length, settings.GroundMask, QueryTriggerInteraction.Ignore))
            return false;

        if (hit.normal.y < Mathf.Cos(slopeRadians))
            return false;

        if (horizontalStep > MinSlopeCheckStep && Mathf.Abs(hit.point.y - previous.y) > allowedDelta)
            return false;

        point = hit.point;
        return true;
    }
}
