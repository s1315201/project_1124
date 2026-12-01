using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class LukangMaze
{
    private const float MillimetresPerMetre = 1000f;
    private readonly List<RectInt> squareWallFootprints = new();
    private readonly List<Mesh> squareWallMeshes = new();
    private Material squareBrickMaterial;

    private void AddSquareWall(Vector3 center, float length, float yaw = 0, float depth = .28f)
    {
        bool runsNorth = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > .5f;
        Vector2 size = runsNorth ? new Vector2(depth, length) : new Vector2(length, depth);
        Vector2Int min = Vector2Int.RoundToInt((new Vector2(center.x, center.z) - size / 2) * MillimetresPerMetre);
        Vector2Int max = Vector2Int.RoundToInt((new Vector2(center.x, center.z) + size / 2) * MillimetresPerMetre);
        squareWallFootprints.Add(new RectInt(min, max - min));
    }

    private void BuildSquareMasonry()
    {
        squareBrickMaterial = Paint("紅磚牆", Color.white, bricks, Vector2.one);
        BuildMasonryLayer("連續石牆腳", 16, -.01f, .25f, plaster, true);
        BuildMasonryLayer("連續紅磚牆面", 0, .25f, 2.79f, squareBrickMaterial, true);
        BuildMasonryLayer("連續灰瓦壓頂", 64, 2.79f, 2.96f, dark, false);
    }

    private void BuildMasonryLayer(string label, int outset, float bottom, float top, Material material, bool solid)
    {
        var xLines = new SortedSet<int>();
        var zLines = new SortedSet<int>();
        foreach (RectInt wall in squareWallFootprints)
        {
            xLines.Add(wall.xMin - outset);
            xLines.Add(wall.xMax + outset);
            zLines.Add(wall.yMin - outset);
            zLines.Add(wall.yMax + outset);
        }
        var xs = new List<int>(xLines);
        var zs = new List<int>(zLines);

        // Subdivide at each wall edge and fill the union of the footprints.
        // Only the outer boundary is rendered, so joined walls have no buried end faces.
        int columns = xs.Count - 1;
        int rows = zs.Count - 1;
        var filled = new bool[columns, rows];
        foreach (RectInt wall in squareWallFootprints)
        {
            int minX = xs.BinarySearch(wall.xMin - outset);
            int maxX = xs.BinarySearch(wall.xMax + outset);
            int minZ = zs.BinarySearch(wall.yMin - outset);
            int maxZ = zs.BinarySearch(wall.yMax + outset);
            for (int x = minX; x < maxX; x++)
            for (int z = minZ; z < maxZ; z++)
                filled[x, z] = true;
        }

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int x = 0; x < columns; x++)
        for (int z = 0; z < rows; z++)
        {
            if (!filled[x, z]) continue;
            float x0 = xs[x] / MillimetresPerMetre;
            float x1 = xs[x + 1] / MillimetresPerMetre;
            float z0 = zs[z] / MillimetresPerMetre;
            float z1 = zs[z + 1] / MillimetresPerMetre;
            Vector3 a = new(x0, bottom, z0);
            Vector3 b = new(x1, bottom, z0);
            Vector3 c = new(x1, bottom, z1);
            Vector3 d = new(x0, bottom, z1);
            Vector3 shift = (top - bottom) * Vector3.up;

            AddFace(a + shift, d + shift, c + shift, b + shift, Vector3.up);
            AddFace(a, b, c, d, Vector3.down);
            if (x == 0 || !filled[x - 1, z]) AddFace(a, d, d + shift, a + shift, Vector3.left);
            if (x + 1 == columns || !filled[x + 1, z]) AddFace(c, b, b + shift, c + shift, Vector3.right);
            if (z == 0 || !filled[x, z - 1]) AddFace(b, a, a + shift, b + shift, Vector3.back);
            if (z + 1 == rows || !filled[x, z + 1]) AddFace(d, c, c + shift, d + shift, Vector3.forward);
        }

        var mesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        squareWallMeshes.Add(mesh);
        Transform layer = Group(label, world);
        layer.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        layer.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (solid) layer.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;

        void AddFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int index = first; index < first + 4; index++)
            {
                normals.Add(normal);
                Vector3 point = vertices[index];
                // Use the same brick coordinates on all aligned wall faces.
                float u = normal.x == 0 ? point.x : point.z;
                float v = normal.y == 0 ? point.y : point.z;
                uv.Add(new Vector2(u / 1.92f, v / 1.4f));
            }
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }
    }
}

