using UnityEngine;

/// <summary>Marches a view ray outward over the floor the sensor stands on, stopping at walls and at the edge of that floor.</summary>
public static class GroundFollowingRay
{
    private const int MaxRings = 16;
    private const int EdgeRefineIterations = 1;
    private const float MinProgress = 0.01f;
    private const float MinSegmentLength = 0.01f;

    public static int ResolveRingCount(float radius, float stepLength)
    {
        int count = Mathf.CeilToInt(radius / Mathf.Max(0.1f, stepLength));
        return Mathf.Clamp(count, 1, MaxRings);
    }

    public static void March(
        in DetectionViewContext context,
        Vector3 directionFlat,
        bool checkObstacles,
        DetectionViewSurface surface,
        int rayIndex)
    {
        int ringCount = surface.RingCount;
        float spacing = context.DetectionRadius / ringCount;
        Vector3 previous = context.Origin;
        float previousDistance = 0f;

        for (int ring = 0; ring < ringCount; ring++)
        {
            float targetDistance = spacing * (ring + 1);
            bool grounded = TryResolveGround(in context, previous, previousDistance, targetDistance, directionFlat, out Vector3 next);
            if (!grounded)
                next = RefineEdge(in context, previous, previousDistance, targetDistance, directionFlat);

            float nextDistance = DistanceAlong(context.Origin, next, directionFlat);

            if (checkObstacles
                && nextDistance - previousDistance > MinProgress
                && IsSegmentBlocked(in context, previous, next, out float fraction))
            {
                Vector3 cut = Vector3.Lerp(previous, next, fraction);
                surface.FillFrom(rayIndex, ring, cut, DistanceAlong(context.Origin, cut, directionFlat));
                return;
            }

            surface.SetPoint(rayIndex, ring, next, nextDistance);

            if (!grounded)
            {
                surface.FillFrom(rayIndex, ring + 1, next, nextDistance);
                return;
            }

            previous = next;
            previousDistance = nextDistance;
        }
    }

    private static bool TryResolveGround(
        in DetectionViewContext context,
        Vector3 from,
        float fromDistance,
        float toDistance,
        Vector3 directionFlat,
        out Vector3 point)
    {
        Vector3 flatTarget = context.Origin + directionFlat * toDistance;

        if (context.Ground.GroundMask.value == 0)
        {
            point = new Vector3(flatTarget.x, from.y, flatTarget.z);
            return true;
        }

        return DetectionViewGroundSampler.TryStepGround(from, flatTarget, toDistance - fromDistance, in context.Ground, out point);
    }

    private static Vector3 RefineEdge(
        in DetectionViewContext context,
        Vector3 lastValid,
        float lastValidDistance,
        float failedDistance,
        Vector3 directionFlat)
    {
        float low = lastValidDistance;
        float high = failedDistance;
        Vector3 best = lastValid;

        for (int i = 0; i < EdgeRefineIterations; i++)
        {
            float middle = (low + high) * 0.5f;
            if (TryResolveGround(in context, best, low, middle, directionFlat, out Vector3 point))
            {
                best = point;
                low = middle;
            }
            else
                high = middle;
        }

        return best;
    }

    private static bool IsSegmentBlocked(in DetectionViewContext context, Vector3 previous, Vector3 next, out float fraction)
    {
        fraction = 1f;

        float lift = context.Ground.ObstacleLift + Mathf.Abs(next.y - previous.y);
        Vector3 from = previous + Vector3.up * lift;
        Vector3 to = next + Vector3.up * lift;

        Vector3 delta = to - from;
        float length = delta.magnitude;
        if (length < MinSegmentLength)
            return false;

        if (!HorizontalViewRay.TryFindOpaqueHit(
                from,
                delta / length,
                length,
                context.ObstacleMask,
                context.SeeThroughMask,
                context.Sensor,
                context.HitsBuffer,
                out float hitDistance))
            return false;

        fraction = Mathf.Clamp01(hitDistance / length);
        return true;
    }

    private static float DistanceAlong(Vector3 origin, Vector3 point, Vector3 directionFlat)
    {
        Vector3 delta = point - origin;
        delta.y = 0f;
        return Mathf.Max(0f, Vector3.Dot(delta, directionFlat));
    }
}
