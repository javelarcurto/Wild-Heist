using System.Collections.Generic;
using UnityEngine;

public sealed class ConeDetectionViewShape : IDetectionViewShape
{
    public bool CloseLoop => false;

    public void BuildPerimeter(in DetectionViewContext context, List<Vector3> perimeter)
    {
        perimeter.Clear();

        int rayCount = Mathf.Max(2, context.RayCount);
        float halfAngle = context.ViewAngleDegrees * 0.5f;

        for (int i = 0; i < rayCount; i++)
        {
            float t = i / (float)(rayCount - 1);
            float angle = Mathf.Lerp(-halfAngle, halfAngle, t);
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * context.ForwardFlat;
            float reach = HorizontalViewRay.GetReach(
                context.RayOrigin,
                direction,
                context.DetectionRadius,
                context.ObstacleMask,
                context.Sensor,
                context.HitsBuffer);

            perimeter.Add(Flatten(context.RayOrigin + direction * reach, context.MeshHeight));
        }
    }

    private static Vector3 Flatten(Vector3 point, float height)
    {
        point.y = height;
        return point;
    }
}
