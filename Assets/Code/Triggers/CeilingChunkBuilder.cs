using System.Collections.Generic;
using UnityEngine;

public static class CeilingChunkBuilder
{
    private static readonly List<Vector3> vertices = new List<Vector3>();
    private static readonly List<Vector3> normals = new List<Vector3>();
    private static readonly List<Vector2> uvs = new List<Vector2>();
    private static readonly List<int> triangles = new List<int>();

    // Ragged outline around the origin. Every point is visible from the
    // origin, so the shape can be cut into wedges and filled as a fan.
    public static Vector2[] CreateOutline(float radius)
    {
        int count = Random.Range(7, 11);
        float step = Mathf.PI * 2f / count;
        Vector2[] outline = new Vector2[count];

        for (int i = 0; i < count; i++)
        {
            float angle = (i + Random.Range(-0.35f, 0.35f)) * step;
            float distance = radius * Random.Range(0.55f, 1f);
            outline[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
        }

        return outline;
    }

    // Solid piece from a counter-clockwise polygon, the first point is the fan hub.
    // The bottom sits at y = 0, vertices are stored relative to the pivot.
    public static Mesh CreatePrism(List<Vector2> polygon, Vector2 pivot, float thickness, Vector2 uvOrigin, float uvScale)
    {
        Clear();

        int count = polygon.Count;

        for (int i = 0; i < count; i++)
        {
            Vector2 point = polygon[i];
            vertices.Add(new Vector3(point.x - pivot.x, 0f, point.y - pivot.y));
            normals.Add(Vector3.down);
            uvs.Add((point + uvOrigin) * uvScale);
        }

        for (int i = 1; i < count - 1; i++)
        {
            triangles.Add(0);
            triangles.Add(i);
            triangles.Add(i + 1);
        }

        for (int i = 0; i < count; i++)
        {
            Vector2 point = polygon[i];
            vertices.Add(new Vector3(point.x - pivot.x, thickness, point.y - pivot.y));
            normals.Add(Vector3.up);
            uvs.Add((point + uvOrigin) * uvScale);
        }

        for (int i = 1; i < count - 1; i++)
        {
            triangles.Add(count);
            triangles.Add(count + i + 1);
            triangles.Add(count + i);
        }

        float along = 0f;

        for (int i = 0; i < count; i++)
        {
            Vector2 from = polygon[i];
            Vector2 to = polygon[(i + 1) % count];
            Vector2 edge = to - from;
            float length = edge.magnitude;

            if (length < 0.0001f)
                continue;

            Vector3 normal = new Vector3(edge.y, 0f, -edge.x) / length;
            int start = vertices.Count;

            vertices.Add(new Vector3(from.x - pivot.x, 0f, from.y - pivot.y));
            vertices.Add(new Vector3(from.x - pivot.x, thickness, from.y - pivot.y));
            vertices.Add(new Vector3(to.x - pivot.x, thickness, to.y - pivot.y));
            vertices.Add(new Vector3(to.x - pivot.x, 0f, to.y - pivot.y));

            uvs.Add(new Vector2(along, 0f) * uvScale);
            uvs.Add(new Vector2(along, thickness) * uvScale);
            uvs.Add(new Vector2(along + length, thickness) * uvScale);
            uvs.Add(new Vector2(along + length, 0f) * uvScale);

            for (int j = 0; j < 4; j++)
                normals.Add(normal);

            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);

            along += length;
        }

        return CreateMesh();
    }

    // One flat mesh with a patch under every chunk, facing down.
    // The margin makes a patch a bit wider than its chunk.
    public static Mesh CreateHoles(List<Vector2[]> outlines, List<Vector3> centers, float margin, float uvScale)
    {
        Clear();

        for (int i = 0; i < outlines.Count; i++)
        {
            Vector2[] outline = outlines[i];
            Vector3 center = centers[i];
            int start = vertices.Count;

            vertices.Add(center);
            normals.Add(Vector3.down);
            uvs.Add(new Vector2(center.x, center.z) * uvScale);

            for (int j = 0; j < outline.Length; j++)
            {
                Vector2 point = outline[j];
                point += point.normalized * margin;

                Vector3 vertex = center + new Vector3(point.x, 0f, point.y);
                vertices.Add(vertex);
                normals.Add(Vector3.down);
                uvs.Add(new Vector2(vertex.x, vertex.z) * uvScale);
            }

            for (int j = 0; j < outline.Length; j++)
            {
                triangles.Add(start);
                triangles.Add(start + 1 + j);
                triangles.Add(start + 1 + (j + 1) % outline.Length);
            }
        }

        return CreateMesh();
    }

    private static void Clear()
    {
        vertices.Clear();
        normals.Clear();
        uvs.Clear();
        triangles.Clear();
    }

    private static Mesh CreateMesh()
    {
        Mesh mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateTangents();
        return mesh;
    }
}
