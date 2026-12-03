using UnityEngine;

public readonly struct DetectionViewContext
{
    public readonly Transform Sensor;
    public readonly Vector3 Origin;
    public readonly Vector3 ForwardFlat;
    public readonly float DetectionRadius;
    public readonly float ViewAngleDegrees;
    public readonly LayerMask ObstacleMask;
    public readonly LayerMask SeeThroughMask;
    public readonly DetectionViewGroundSettings Ground;
    public readonly int RayCount;
    public readonly RaycastHit[] HitsBuffer;

    public DetectionViewContext(
        Transform sensor,
        Vector3 origin,
        Vector3 forwardFlat,
        float detectionRadius,
        float viewAngleDegrees,
        LayerMask obstacleMask,
        LayerMask seeThroughMask,
        DetectionViewGroundSettings ground,
        int rayCount,
        RaycastHit[] hitsBuffer)
    {
        Sensor = sensor;
        Origin = origin;
        ForwardFlat = forwardFlat;
        DetectionRadius = detectionRadius;
        ViewAngleDegrees = viewAngleDegrees;
        ObstacleMask = obstacleMask;
        SeeThroughMask = seeThroughMask;
        Ground = ground;
        RayCount = rayCount;
        HitsBuffer = hitsBuffer;
    }
}
