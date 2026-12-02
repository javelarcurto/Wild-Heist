using System.Collections.Generic;
using UnityEngine;

public struct DetectionViewMeshTopology
{
    public int RayCount;
    public int RingCount;
    public bool CloseLoop;

    public bool Matches(DetectionViewSurface surface)
    {
        return RayCount == surface.RayCount
            && RingCount == surface.RingCount
            && CloseLoop == surface.CloseLoop;
    }
}

public static class DetectionViewMeshBuilder
{
    private static readonly List<Vector3> vertices = new List<Vector3>(512);
    private static readonly List<Vector3> normals = new List<Vector3>(512);
    private static readonly List<int> triangles = new List<int>(2048);

    /// <summary>Builds a fan (first ring) plus ring strips from <paramref name="surface"/>, clipped to <paramref name="maxDistance"/> along each ray. Updates only vertices and bounds when topology is unchanged.</summary>
    public static void BuildSurface(
        Mesh mesh,
        DetectionViewSurface surface,
        float maxDistance,
        float heightOffset,
        Transform meshSpace,
        ref DetectionViewMeshTopology topology)
    {
        if (mesh == null)
            return;

        if (surface == null || !surface.IsValid || maxDistance <= 0f)
        {
            mesh.Clear();
            topology = default;
            return;
        }

        vertices.Clear();

        Vector3 lift = Vector3.up * heightOffset;
        vertices.Add(ToLocal(surface.Origin + lift, meshSpace));

        int rayCount = surface.RayCount;
        int ringCount = surface.RingCount;

        for (int ray = 0; ray < rayCount; ray++)
            AddClampedRay(surface, ray, maxDistance, lift, meshSpace);

        bool topologyMatches = topology.Matches(surface) && mesh.vertexCount == vertices.Count;
        if (topologyMatches)
        {
            mesh.SetVertices(vertices);
            mesh.RecalculateBounds();
            return;
        }

        normals.Clear();
        triangles.Clear();

        for (int i = 0; i < vertices.Count; i++)
            normals.Add(Vector3.up);

        int lastRay = surface.CloseLoop ? rayCount : rayCount - 1;

        for (int ray = 0; ray < lastRay; ray++)
        {
            int nextRay = (ray + 1) % rayCount;
            triangles.Add(0);
            triangles.Add(VertexIndex(ray, 0, ringCount));
            triangles.Add(VertexIndex(nextRay, 0, ringCount));

            for (int ring = 0; ring < ringCount - 1; ring++)
            {
                int inner = VertexIndex(ray, ring, ringCount);
                int innerNext = VertexIndex(nextRay, ring, ringCount);
                int outer = VertexIndex(ray, ring + 1, ringCount);
                int outerNext = VertexIndex(nextRay, ring + 1, ringCount);

                triangles.Add(inner);
                triangles.Add(outer);
                triangles.Add(outerNext);

                triangles.Add(inner);
                triangles.Add(outerNext);
                triangles.Add(innerNext);
            }
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        topology = new DetectionViewMeshTopology
        {
            RayCount = rayCount,
            RingCount = ringCount,
            CloseLoop = surface.CloseLoop
        };
    }

    private static void AddClampedRay(DetectionViewSurface surface, int ray, float maxDistance, Vector3 lift, Transform meshSpace)
    {
        Vector3 previousPoint = surface.Origin;
        float previousDistance = 0f;
        Vector3 previousOutput = surface.Origin;

        for (int ring = 0; ring < surface.RingCount; ring++)
        {
            Vector3 point = surface.GetPoint(ray, ring);
            float distance = surface.GetDistance(ray, ring);
            Vector3 output;

            if (distance <= maxDistance)
                output = point;
            else if (previousDistance >= maxDistance)
                output = previousOutput;
            else
                output = Vector3.Lerp(previousPoint, point, (maxDistance - previousDistance) / (distance - previousDistance));

            vertices.Add(ToLocal(output + lift, meshSpace));

            previousPoint = point;
            previousDistance = distance;
            previousOutput = output;
        }
    }

    private static int VertexIndex(int ray, int ring, int ringCount)
    {
        return 1 + ray * ringCount + ring;
    }

    private static Vector3 ToLocal(Vector3 worldPoint, Transform meshSpace)
    {
        return meshSpace != null ? meshSpace.InverseTransformPoint(worldPoint) : worldPoint;
    }
}
