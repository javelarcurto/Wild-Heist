using UnityEngine;

public readonly struct DetectionContext
{
    public readonly Transform Sensor;
    public readonly Transform PlayerRoot;
    public readonly Vector3 Origin;
    public readonly Vector3 ForwardFlat;
    public readonly Vector3 PlayerPosition;
    public readonly float DetectionRadius;
    public readonly float ViewAngleDegrees;
    public readonly LayerMask ObstacleMask;
    public readonly LayerMask SeeThroughMask;

    public DetectionContext(
        Transform sensor,
        Transform playerRoot,
        Vector3 origin,
        Vector3 forwardFlat,
        Vector3 playerPosition,
        float detectionRadius,
        float viewAngleDegrees,
        LayerMask obstacleMask,
        LayerMask seeThroughMask)
    {
        Sensor = sensor;
        PlayerRoot = playerRoot;
        Origin = origin;
        ForwardFlat = forwardFlat;
        PlayerPosition = playerPosition;
        DetectionRadius = detectionRadius;
        ViewAngleDegrees = viewAngleDegrees;
        ObstacleMask = obstacleMask;
        SeeThroughMask = seeThroughMask;
    }
}
