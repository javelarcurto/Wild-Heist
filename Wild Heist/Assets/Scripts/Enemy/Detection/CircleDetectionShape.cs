using UnityEngine;

public sealed class CircleDetectionShape : IDetectionShape
{
    public bool IsPlayerDetected(in DetectionContext context)
    {
        Vector3 toPlayer = context.PlayerPosition - context.Origin;
        toPlayer.y = 0f;

        float distance = toPlayer.magnitude;
        return distance <= context.DetectionRadius && distance >= 0.01f;
    }
}
