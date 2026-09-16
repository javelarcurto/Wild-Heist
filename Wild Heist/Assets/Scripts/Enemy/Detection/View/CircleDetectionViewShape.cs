using System.Collections.Generic;
using UnityEngine;

public sealed class CircleDetectionViewShape : IDetectionViewShape
{
    public bool CloseLoop => true;

    public void BuildPerimeter(in DetectionViewContext context, List<Vector3> perimeter)
    {
        perimeter.Clear();

        int rayCount = Mathf.Max(3, context.RayCount);
        Vector3 start = context.ForwardFlat.sqrMagnitude >= 0.0001f
            ? context.ForwardFlat
            : Vector3.forward;

        for (int i = 0; i < rayCount; i++)
        {
            float angle = (i / (float)rayCount) * 360f;
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * start;
            Vector3 point = context.RayOrigin + direction * context.DetectionRadius;
            point.y = context.MeshHeight;
            perimeter.Add(point);
        }
    }
}
