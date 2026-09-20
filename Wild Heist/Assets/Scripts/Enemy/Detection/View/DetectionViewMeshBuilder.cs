using System.Collections.Generic;
using UnityEngine;

public static class DetectionViewMeshBuilder
{
    private static readonly List<Vector3> vertices = new List<Vector3>(65);
    private static readonly List<int> triangles = new List<int>(192);
    private static readonly List<Vector3> normals = new List<Vector3>(65);

    public static void BuildFan(Mesh mesh, Vector3 origin, List<Vector3> perimeter, bool closeLoop, Transform meshSpace)
    {
        mesh.Clear();
        vertices.Clear();
        triangles.Clear();
        normals.Clear();

        if (mesh == null || perimeter == null || perimeter.Count < 2)
            return;

        vertices.Add(ToLocal(origin, meshSpace));
        normals.Add(Vector3.up);

        for (int i = 0; i < perimeter.Count; i++)
        {
            vertices.Add(ToLocal(perimeter[i], meshSpace));
            normals.Add(Vector3.up);
        }

        int perimeterCount = perimeter.Count;
        int lastTriangle = closeLoop ? perimeterCount : perimeterCount - 1;

        for (int i = 0; i < lastTriangle; i++)
        {
            int next = (i + 1) % perimeterCount;
            triangles.Add(0);
            triangles.Add(i + 1);
            triangles.Add(next + 1);
        }

        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    private static Vector3 ToLocal(Vector3 worldPoint, Transform meshSpace)
    {
        return meshSpace != null ? meshSpace.InverseTransformPoint(worldPoint) : worldPoint;
    }
}
