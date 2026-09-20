using UnityEngine;

public readonly struct DetectionViewContext
{
    public readonly Transform Sensor;
    public readonly Vector3 RayOrigin;
    public readonly Vector3 ForwardFlat;
    public readonly float MeshHeight;
    public readonly float DetectionRadius;
    public readonly float ViewAngleDegrees;
    public readonly LayerMask ObstacleMask;
    public readonly int RayCount;
    public readonly RaycastHit[] HitsBuffer;

    public DetectionViewContext(
        Transform sensor,
        Vector3 rayOrigin,
        Vector3 forwardFlat,
        float meshHeight,
        float detectionRadius,
        float viewAngleDegrees,
        LayerMask obstacleMask,
        int rayCount,
        RaycastHit[] hitsBuffer)
    {
        Sensor = sensor;
        RayOrigin = rayOrigin;
        ForwardFlat = forwardFlat;
        MeshHeight = meshHeight;
        DetectionRadius = detectionRadius;
        ViewAngleDegrees = viewAngleDegrees;
        ObstacleMask = obstacleMask;
        RayCount = rayCount;
        HitsBuffer = hitsBuffer;
    }
}
