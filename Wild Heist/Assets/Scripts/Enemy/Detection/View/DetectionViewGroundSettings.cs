using UnityEngine;

public readonly struct DetectionViewGroundSettings
{
    public readonly LayerMask GroundMask;
    public readonly float StepLength;
    public readonly float MaxSlopeDegrees;
    public readonly float MaxDropHeight;
    public readonly float ObstacleLift;

    public DetectionViewGroundSettings(
        LayerMask groundMask,
        float stepLength,
        float maxSlopeDegrees,
        float maxDropHeight,
        float obstacleLift)
    {
        GroundMask = groundMask;
        StepLength = stepLength;
        MaxSlopeDegrees = maxSlopeDegrees;
        MaxDropHeight = maxDropHeight;
        ObstacleLift = obstacleLift;
    }
}
