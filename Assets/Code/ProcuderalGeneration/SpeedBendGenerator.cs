using System.Collections.Generic;
using UnityEngine;

// Rebuilds the bending speed corridor with a new random layout every time the room is spawned.
public class SpeedBendGenerator : MonoBehaviour
{
    [Header("Layout")]
    [SerializeField] private float length = 60f;
    [SerializeField] private float corridorWidth = 10f;
    [SerializeField] private float entryLength = 6f;
    [SerializeField] private float exitLength = 6f;
    [SerializeField] private int minShifts = 2;
    [SerializeField] private int maxShifts = 4;
    [SerializeField] private float minShift = 4f;
    [SerializeField] private float maxShift = 9f;
    [SerializeField] private float maxOffset = 9f;
    [SerializeField] private float minAngle = 15f;
    [SerializeField] private float maxAngle = 35f;
    [SerializeField] private float minStraight = 5f;
    [SerializeField] private int maxAttempts = 50;

    [Header("Geometry")]
    [SerializeField] private float wallHeight = 12f;
    [SerializeField] private float wallThickness = 0.5f;
    [SerializeField] private float floorThickness = 4f;
    [SerializeField] private float ceilingThickness = 0.5f;
    [SerializeField] private float stripStart = 1f;
    [SerializeField] private float lightSpacing = 12f;

    [Header("Look")]
    [SerializeField] private Material wallMaterial;
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material ceilingMaterial;
    [SerializeField] private Material stripMaterial;
    [SerializeField] private GroundMaterialData wallGround;
    [SerializeField] private GroundMaterialData floorGround;
    [SerializeField] private int wallLayer = 7;
    [SerializeField] private int floorLayer = 6;
    [SerializeField] private int ceilingLayer = 0;

    [Header("Scene")]
    [SerializeField] private Transform endPoint;
    [SerializeField] private Transform mapRoot;
    [SerializeField] private Transform decorRoot;
    [SerializeField] private Transform lightsRoot;
    [SerializeField] private GameObject lightTemplate;
    [SerializeField] private GameObject[] authoredLayout;

    private readonly List<Mesh> generatedMeshes = new List<Mesh>();

    private void Awake()
    {
        // The corridor has to end exactly where the next room is attached.
        if (endPoint != null)
            length = transform.InverseTransformPoint(endPoint.position).z;

        List<Vector2> path = BuildPath();

        // Keep the layout from the scene if no valid random layout was found.
        if (path == null)
            return;

        foreach (GameObject part in authoredLayout)
        {
            if (part != null)
                Destroy(part);
        }

        float outer = corridorWidth / 2f + wallThickness;
        BuildWalls(path);
        BuildSlab("Floor (1)", path, outer, -floorThickness, floorThickness, floorMaterial, floorLayer, floorGround);
        BuildSlab("Ceiling", path, outer, wallHeight, ceilingThickness, ceilingMaterial, ceilingLayer, null);
        BuildStrips(path);
        BuildLights(path);
    }

    private void OnDestroy()
    {
        foreach (Mesh mesh in generatedMeshes)
        {
            if (mesh != null)
                Destroy(mesh);
        }

        generatedMeshes.Clear();
    }

    #region Layout

    // Centre line of the corridor in local XZ. Z only grows, so the corridor
    // never turns back on itself and can't have dead ends or side pockets.
    private List<Vector2> BuildPath()
    {
        float middle = length - entryLength - exitLength;
        int shiftsMin = Mathf.Max(2, minShifts);
        int shiftsMax = Mathf.Max(shiftsMin, maxShifts);

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int shifts = Random.Range(shiftsMin, shiftsMax + 1);
            float[] offsets = PickOffsets(shifts);
            if (offsets == null)
                continue;

            float totalShift = 0f;
            for (int i = 0; i < shifts; i++)
                totalShift += Mathf.Abs(offsets[i + 1] - offsets[i]);

            float budget = middle - (shifts - 1) * minStraight;
            if (budget <= 0f || totalShift / Mathf.Tan(maxAngle * Mathf.Deg2Rad) > budget)
                continue;

            // Raise the lowest allowed angle just enough for all bends to fit the length.
            float lowestAngle = Mathf.Max(minAngle, Mathf.Atan(totalShift / budget) * Mathf.Rad2Deg);

            float[] runs = new float[shifts];
            float needed = (shifts - 1) * minStraight;
            for (int i = 0; i < shifts; i++)
            {
                float angle = Random.Range(lowestAngle, maxAngle) * Mathf.Deg2Rad;
                runs[i] = Mathf.Abs(offsets[i + 1] - offsets[i]) / Mathf.Tan(angle);
                needed += runs[i];
            }

            // Spread the spare length over the entry, the straights and the exit.
            float[] extra = new float[shifts + 1];
            float weightSum = 0f;
            for (int i = 0; i < extra.Length; i++)
            {
                extra[i] = Random.value;
                weightSum += extra[i];
            }

            float spare = Mathf.Max(0f, middle - needed);
            for (int i = 0; i < extra.Length; i++)
                extra[i] = weightSum > 0f ? spare * extra[i] / weightSum : spare / extra.Length;

            var path = new List<Vector2> { Vector2.zero };
            float z = entryLength + extra[0];
            path.Add(new Vector2(0f, z));

            for (int i = 0; i < shifts; i++)
            {
                z += runs[i];
                path.Add(new Vector2(offsets[i + 1], z));

                if (i < shifts - 1)
                {
                    z += minStraight + extra[i + 1];
                    path.Add(new Vector2(offsets[i + 1], z));
                }
            }

            path.Add(new Vector2(0f, length));
            return path;
        }

        return null;
    }

    // Side offsets of the straights. Starts and ends at the centre so the room
    // still lines up with its neighbours.
    private float[] PickOffsets(int shifts)
    {
        float[] offsets = new float[shifts + 1];
        float lastDirection = Random.value < 0.5f ? -1f : 1f;

        for (int i = 1; i < shifts; i++)
        {
            bool found = false;
            for (int tries = 0; tries < 20 && !found; tries++)
            {
                // Mostly switch sides so the corridor snakes instead of drifting away.
                float direction = Random.value < 0.7f ? -lastDirection : lastDirection;
                float x = offsets[i - 1] + direction * Random.Range(minShift, maxShift);

                if (Mathf.Abs(x) > maxOffset)
                    continue;

                // The last straight has to be able to bend back to the centre.
                if (i == shifts - 1 && (Mathf.Abs(x) < minShift || Mathf.Abs(x) > maxShift))
                    continue;

                offsets[i] = x;
                lastDirection = direction;
                found = true;
            }

            if (!found)
                return null;
        }

        return offsets;
    }

    // A line parallel to the path. Positive distance is on the right side.
    private static List<Vector2> OffsetPath(List<Vector2> path, float distance)
    {
        var result = new List<Vector2>(path.Count);
        result.Add(path[0] + distance * Normal(path[0], path[1]));

        for (int i = 1; i < path.Count - 1; i++)
        {
            Vector2 dir0 = (path[i] - path[i - 1]).normalized;
            Vector2 dir1 = (path[i + 1] - path[i]).normalized;
            Vector2 a0 = path[i - 1] + distance * Normal(path[i - 1], path[i]);
            Vector2 a1 = path[i] + distance * Normal(path[i], path[i + 1]);
            float cross = dir0.x * dir1.y - dir0.y * dir1.x;

            if (Mathf.Abs(cross) < 0.0001f)
            {
                result.Add(a1);
                continue;
            }

            Vector2 diff = a1 - a0;
            float t = (diff.x * dir1.y - diff.y * dir1.x) / cross;
            result.Add(a0 + dir0 * t);
        }

        int last = path.Count - 1;
        result.Add(path[last] + distance * Normal(path[last - 1], path[last]));
        return result;
    }

    private static Vector2 Normal(Vector2 from, Vector2 to)
    {
        Vector2 dir = (to - from).normalized;
        return new Vector2(dir.y, -dir.x);
    }

    private static float CenterX(List<Vector2> path, float z)
    {
        for (int i = 0; i < path.Count - 1; i++)
        {
            if (z <= path[i + 1].y)
                return Mathf.Lerp(path[i].x, path[i + 1].x, Mathf.InverseLerp(path[i].y, path[i + 1].y, z));
        }

        return path[path.Count - 1].x;
    }

    #endregion

    #region Building

    private void BuildWalls(List<Vector2> path)
    {
        float centre = corridorWidth / 2f + wallThickness / 2f;
        BuildWallSide(OffsetPath(path, -centre), "WallLeft");
        BuildWallSide(OffsetPath(path, centre), "WallRight");
    }

    private void BuildWallSide(List<Vector2> line, string baseName)
    {
        float overlap = wallThickness / 2f;

        for (int i = 0; i < line.Count - 1; i++)
        {
            Vector2 dir = (line[i + 1] - line[i]).normalized;

            // Overlap only at inner joints, so the room keeps its exact length.
            Vector2 a = i > 0 ? line[i] - dir * overlap : line[i];
            Vector2 b = i < line.Count - 2 ? line[i + 1] + dir * overlap : line[i + 1];

            var size = new Vector3(wallThickness, wallHeight, Vector2.Distance(a, b));
            GameObject wall = CreatePart(baseName + " (" + (i + 1) + ")", mapRoot, CreateBox(size), wallMaterial, wallLayer);
            PlaceAlong(wall.transform, a, b, wallHeight / 2f);
            wall.AddComponent<BoxCollider>().size = size;
            AddSurface(wall, wallGround);
        }
    }

    private void BuildStrips(List<Vector2> path)
    {
        // Thin light line just in front of the inner wall face.
        float distance = corridorWidth / 2f - 0.03f;
        foreach (float side in new[] { -1f, 1f })
        {
            List<Vector2> line = OffsetPath(path, side * distance);
            string baseName = side < 0f ? "FloorStripLeft" : "FloorStripRight";

            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector2 dir = (line[i + 1] - line[i]).normalized;

                // Small gaps at the joints so neighbouring strips never overlap.
                Vector2 a = i > 0 ? line[i] + dir * 0.03f : new Vector2(line[i].x, Mathf.Max(line[i].y, stripStart));
                Vector2 b = i < line.Count - 2 ? line[i + 1] - dir * 0.03f : line[i + 1];

                var size = new Vector3(0.05f, 0.2f, Vector2.Distance(a, b));
                GameObject strip = CreatePart(baseName + " (" + (i + 1) + ")", decorRoot, CreateBox(size), stripMaterial, 0);
                PlaceAlong(strip.transform, a, b, 0.15f);
            }
        }
    }

    private void BuildLights(List<Vector2> path)
    {
        if (lightTemplate == null)
            return;

        Vector3 origin = lightTemplate.transform.localPosition;
        int number = 2;
        for (float z = origin.z + lightSpacing; z < length; z += lightSpacing)
        {
            GameObject lamp = Instantiate(lightTemplate, lightsRoot);
            lamp.name = "Point Light (" + number++ + ")";
            lamp.transform.localPosition = new Vector3(CenterX(path, z), origin.y, z);
        }
    }

    // Floor or ceiling slab that follows the corridor outline.
    private void BuildSlab(string objectName, List<Vector2> path, float halfWidth, float bottom, float thickness, Material material, int layer, GroundMaterialData ground)
    {
        List<Vector2> left = OffsetPath(path, -halfWidth);
        List<Vector2> right = OffsetPath(path, halfWidth);
        float top = bottom + thickness;

        var builder = new MeshBuilder();
        float leftRun = 0f, rightRun = 0f;

        for (int i = 0; i < left.Count - 1; i++)
        {
            Vector3 l0 = new Vector3(left[i].x, 0f, left[i].y), l1 = new Vector3(left[i + 1].x, 0f, left[i + 1].y);
            Vector3 r0 = new Vector3(right[i].x, 0f, right[i].y), r1 = new Vector3(right[i + 1].x, 0f, right[i + 1].y);
            Vector3 up = Vector3.up * top, down = Vector3.up * bottom;

            builder.AddQuad(l0 + up, l1 + up, r1 + up, r0 + up, Vector3.up, TopUv);
            builder.AddQuad(l0 + down, l1 + down, r1 + down, r0 + down, Vector3.down, TopUv);

            Vector2 outLeft = -Normal(left[i], left[i + 1]);
            float leftLength = Vector2.Distance(left[i], left[i + 1]);
            float runL = leftRun;
            builder.AddQuad(l0 + down, l0 + up, l1 + up, l1 + down, new Vector3(outLeft.x, 0f, outLeft.y),
                p => new Vector2(runL + Vector3.Distance(new Vector3(p.x, 0f, p.z), l0), p.y));
            leftRun += leftLength;

            Vector2 outRight = Normal(right[i], right[i + 1]);
            float rightLength = Vector2.Distance(right[i], right[i + 1]);
            float runR = rightRun;
            builder.AddQuad(r0 + down, r0 + up, r1 + up, r1 + down, new Vector3(outRight.x, 0f, outRight.y),
                p => new Vector2(runR + Vector3.Distance(new Vector3(p.x, 0f, p.z), r0), p.y));
            rightRun += rightLength;
        }

        int last = left.Count - 1;
        Vector3 ls = new Vector3(left[0].x, 0f, left[0].y), rs = new Vector3(right[0].x, 0f, right[0].y);
        Vector3 le = new Vector3(left[last].x, 0f, left[last].y), re = new Vector3(right[last].x, 0f, right[last].y);
        builder.AddQuad(ls + Vector3.up * bottom, ls + Vector3.up * top, rs + Vector3.up * top, rs + Vector3.up * bottom, Vector3.back, FrontUv);
        builder.AddQuad(le + Vector3.up * bottom, le + Vector3.up * top, re + Vector3.up * top, re + Vector3.up * bottom, Vector3.forward, FrontUv);

        Mesh mesh = builder.ToMesh(objectName);
        generatedMeshes.Add(mesh);

        GameObject slab = CreatePart(objectName, mapRoot, mesh, material, layer);
        // One box over the whole corridor is enough, the walls keep the player inside.
        var box = slab.AddComponent<BoxCollider>();
        box.center = mesh.bounds.center;
        box.size = mesh.bounds.size;
        AddSurface(slab, ground);
    }

    private static Vector2 TopUv(Vector3 p) => new Vector2(p.x, p.z);

    private static Vector2 FrontUv(Vector3 p) => new Vector2(p.x, p.y);

    // Box centred on its pivot, each face mapped 1 unit = 1 tile.
    private Mesh CreateBox(Vector3 size)
    {
        Vector3 h = size / 2f;
        var builder = new MeshBuilder();
        AddBoxFace(builder, new Vector3(h.x, 0f, 0f), new Vector3(0f, 0f, h.z), new Vector3(0f, h.y, 0f));
        AddBoxFace(builder, new Vector3(-h.x, 0f, 0f), new Vector3(0f, 0f, -h.z), new Vector3(0f, h.y, 0f));
        AddBoxFace(builder, new Vector3(0f, h.y, 0f), new Vector3(h.x, 0f, 0f), new Vector3(0f, 0f, h.z));
        AddBoxFace(builder, new Vector3(0f, -h.y, 0f), new Vector3(-h.x, 0f, 0f), new Vector3(0f, 0f, h.z));
        AddBoxFace(builder, new Vector3(0f, 0f, h.z), new Vector3(-h.x, 0f, 0f), new Vector3(0f, h.y, 0f));
        AddBoxFace(builder, new Vector3(0f, 0f, -h.z), new Vector3(h.x, 0f, 0f), new Vector3(0f, h.y, 0f));

        Mesh mesh = builder.ToMesh("GeneratedBox");
        generatedMeshes.Add(mesh);
        return mesh;
    }

    private static void AddBoxFace(MeshBuilder builder, Vector3 centre, Vector3 right, Vector3 up)
    {
        Vector3 r = right.normalized, u = up.normalized;
        builder.AddQuad(centre - right - up, centre - right + up, centre + right + up, centre + right - up,
            centre.normalized, p => new Vector2(Vector3.Dot(p, r), Vector3.Dot(p, u)));
    }

    private static void PlaceAlong(Transform target, Vector2 a, Vector2 b, float y)
    {
        Vector2 dir = b - a;
        Vector2 mid = (a + b) / 2f;
        target.localPosition = new Vector3(mid.x, y, mid.y);
        target.localRotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 0f);
    }

    private static GameObject CreatePart(string objectName, Transform parent, Mesh mesh, Material material, int layer)
    {
        var part = new GameObject(objectName);
        part.layer = layer;
        part.transform.SetParent(parent, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
        return part;
    }

    private static void AddSurface(GameObject target, GroundMaterialData ground)
    {
        if (ground != null)
            target.AddComponent<Surface>().SetGroundData(ground);
    }

    #endregion

    // Collects quads with flat normals and planar UVs.
    private class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, System.Func<Vector3, Vector2> uv)
        {
            // Unity shows the clockwise side, flip the order if it faces the wrong way.
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f)
            {
                Vector3 swap = p1;
                p1 = p3;
                p3 = swap;
            }

            int start = vertices.Count;
            vertices.Add(p0);
            vertices.Add(p1);
            vertices.Add(p2);
            vertices.Add(p3);
            uvs.Add(uv(p0));
            uvs.Add(uv(p1));
            uvs.Add(uv(p2));
            uvs.Add(uv(p3));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        public Mesh ToMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
