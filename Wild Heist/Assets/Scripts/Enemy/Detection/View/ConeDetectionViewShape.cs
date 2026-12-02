using UnityEngine;

public sealed class ConeDetectionViewShape : IDetectionViewShape
{
    public bool CloseLoop => false;

    public void BuildSurface(in DetectionViewContext context, DetectionViewSurface surface)
    {
        int rayCount = Mathf.Max(2, context.RayCount);
        int ringCount = GroundFollowingRay.ResolveRingCount(context.DetectionRadius, context.Ground.StepLength);
        surface.Reset(context.Origin, rayCount, ringCount, CloseLoop);

        float halfAngle = context.ViewAngleDegrees * 0.5f;

        for (int i = 0; i < rayCount; i++)
        {
            float t = i / (float)(rayCount - 1);
            float angle = Mathf.Lerp(-halfAngle, halfAngle, t);
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * context.ForwardFlat;
            GroundFollowingRay.March(in context, direction, true, surface, i);
        }
    }
}
