using UnityEngine;

public sealed class ConeDetectionShape : IDetectionShape
{
    public bool IsPlayerDetected(in DetectionContext context)
    {
        Vector3 toPlayer = context.PlayerPosition - context.Origin;
        toPlayer.y = 0f;

        float distance = toPlayer.magnitude;
        if (distance > context.DetectionRadius || distance < 0.01f)
            return false;

        float halfAngle = context.ViewAngleDegrees * 0.5f;
        float angle = Vector3.Angle(context.ForwardFlat, toPlayer / distance);
        if (angle > halfAngle)
            return false;

        return !HorizontalLineOfSight.IsBlocked(
            context.Sensor,
            context.PlayerRoot,
            context.Origin,
            context.PlayerPosition,
            context.ObstacleMask,
            context.SeeThroughMask);
    }
}
