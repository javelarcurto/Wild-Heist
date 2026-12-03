using UnityEngine;

/// <summary>Grid of ground points (ray-major, one point per ring) shared by the main and confirm fans of a <see cref="DetectionViewMesh"/>.</summary>
public sealed class DetectionViewSurface
{
    private Vector3[] points = new Vector3[0];
    private float[] distances = new float[0];

    public Vector3 Origin { get; private set; }
    public int RayCount { get; private set; }
    public int RingCount { get; private set; }
    public bool CloseLoop { get; private set; }
    public bool IsValid => RayCount >= 2 && RingCount >= 1;

    public void Reset(Vector3 origin, int rayCount, int ringCount, bool closeLoop)
    {
        Origin = origin;
        RayCount = rayCount;
        RingCount = ringCount;
        CloseLoop = closeLoop;

        int required = rayCount * ringCount;
        if (points.Length < required)
        {
            points = new Vector3[required];
            distances = new float[required];
        }
    }

    public void SetPoint(int ray, int ring, Vector3 point, float distance)
    {
        int index = ray * RingCount + ring;
        points[index] = point;
        distances[index] = distance;
    }

    public void FillFrom(int ray, int firstRing, Vector3 point, float distance)
    {
        for (int ring = firstRing; ring < RingCount; ring++)
            SetPoint(ray, ring, point, distance);
    }

    public Vector3 GetPoint(int ray, int ring) => points[ray * RingCount + ring];

    public float GetDistance(int ray, int ring) => distances[ray * RingCount + ring];
}
