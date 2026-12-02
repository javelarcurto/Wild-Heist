using UnityEngine;

public sealed class CircleDetectionViewShape : IDetectionViewShape
{
    public bool CloseLoop => true;

    public void BuildSurface(in DetectionViewContext context, DetectionViewSurface surface)
    {
        int rayCount = Mathf.Max(3, context.RayCount);
        int ringCount = GroundFollowingRay.ResolveRingCount(context.DetectionRadius, context.Ground.StepLength);
        surface.Reset(context.Origin, rayCount, ringCount, CloseLoop);

        Vector3 start = context.ForwardFlat.sqrMagnitude >= 0.0001f
            ? context.ForwardFlat
            : Vector3.forward;

        for (int i = 0; i < rayCount; i++)
        {
            float angle = (i / (float)rayCount) * 360f;
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * start;
            GroundFollowingRay.March(in context, direction, false, surface, i);
        }
    }
}
