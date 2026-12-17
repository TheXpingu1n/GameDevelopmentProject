using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Combines primitive meshes into single meshes (brick walls, brick piles, trees, bushes).
/// </summary>
internal class MeshBuilder
{
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<List<int>> submeshes = new List<List<int>>();

    public MeshBuilder(int submeshCount = 1)
    {
        for (int i = 0; i < submeshCount; i++)
            submeshes.Add(new List<int>());
    }

    public bool IsEmpty => vertices.Count == 0;

    public void Add(Mesh src, Matrix4x4 matrix, int submesh = 0, Rect? uvRect = null, Vector2? uvScale = null)
    {
        int baseIndex = vertices.Count;
        Vector3[] sv = src.vertices;
        Vector3[] sn = src.normals;
        Vector2[] suv = src.uv;
        Matrix4x4 normalMatrix = matrix.inverse.transpose;

        for (int i = 0; i < sv.Length; i++)
        {
            vertices.Add(matrix.MultiplyPoint3x4(sv[i]));
            normals.Add(normalMatrix.MultiplyVector(sn[i]).normalized);

            Vector2 uv = i < suv.Length ? suv[i] : Vector2.zero;
            if (uvScale.HasValue)
                uv = Vector2.Scale(uv, uvScale.Value);
            if (uvRect.HasValue)
            {
                Rect r = uvRect.Value;
                uv = new Vector2(r.x + uv.x * r.width, r.y + uv.y * r.height);
            }
            uvs.Add(uv);
        }

        List<int> target = submeshes[submesh];
        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] tris = src.GetTriangles(s);
            for (int i = 0; i < tris.Length; i++)
                target.Add(baseIndex + tris[i]);
        }
    }

    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = submeshes.Count;
        for (int i = 0; i < submeshes.Count; i++)
            mesh.SetTriangles(submeshes[i], i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}

internal static class WorldGenMeshes
{
    // Brick dimensions (metres).
    private const float BrickLength = 0.44f;
    private const float BrickHeight = 0.22f;
    private const float PileBrickLength = 0.5f;
    private const float PileBrickHeight = 0.24f;
    private const float PileBrickWidth = 0.25f;

    private static Mesh cube, sphere, cylinder, cone;

    public static Mesh Cube => cube != null ? cube : cube = Primitive(PrimitiveType.Cube);
    public static Mesh Sphere => sphere != null ? sphere : sphere = Primitive(PrimitiveType.Sphere);
    public static Mesh Cylinder => cylinder != null ? cylinder : cylinder = Primitive(PrimitiveType.Cylinder);
    public static Mesh Cone => cone != null ? cone : cone = BuildCone(9);

    private static Mesh Primitive(PrimitiveType type)
    {
        var go = GameObject.CreatePrimitive(type);
        Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(go);
        return mesh;
    }

    private static float Range(System.Random rng, float a, float b)
    {
        return a + (float)rng.NextDouble() * (b - a);
    }

    private static Rect RandomBrickCell(System.Random rng)
    {
        return WorldGenTextures.AtlasCell(rng.Next(WorldGenTextures.MortarCell));
    }

    /// <summary>Unit cone: apex at (0,1,0), base radius 1 at y = 0, flat shaded.</summary>
    private static Mesh BuildCone(int segments)
    {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tris = new List<int>();

        void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outward) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            foreach (Vector3 p in new[] { a, b, c })
            {
                tris.Add(v.Count);
                v.Add(p);
                n.Add(normal);
                uv.Add(new Vector2(p.x * 0.5f + 0.5f, p.z * 0.5f + 0.5f + p.y * 0.3f));
            }
        }

        Vector3 apex = Vector3.up;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments;
            float a1 = (i + 1) * Mathf.PI * 2f / segments;
            var p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            var p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 side = (p0 + p1) * 0.5f + Vector3.up * 0.5f;
            AddTri(p0, p1, apex, side);
            AddTri(p1, p0, Vector3.zero, Vector3.down);
        }

        var mesh = new Mesh { name = "Cone" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// A mortared brick wall running along local +X from 0 to <paramref name="length"/>, bottom at y = 0,
    /// centred on z = 0. <paramref name="brokenness"/> (0..1) makes the top ragged; the optional breach
    /// (x range) knocks the wall down to one or two courses there.
    /// </summary>
    public static Mesh BrickWall(string name, System.Random rng, float length, float height, float thickness,
        float brokenness, Vector2? breach, out Bounds bounds)
    {
        var mb = new MeshBuilder();
        int courses = Mathf.Max(1, Mathf.RoundToInt(height / BrickHeight));
        float noiseSeed = Range(rng, 0f, 500f);
        bounds = new Bounds(new Vector3(length * 0.5f, 0f, 0f), Vector3.zero);
        Rect mortarCell = WorldGenTextures.AtlasCell(WorldGenTextures.MortarCell);

        for (int k = 0; k < courses; k++)
        {
            float offset = (k % 2 == 1) ? BrickLength * 0.5f : 0f;
            for (float x = -offset; x < length; x += BrickLength)
            {
                float x0 = Mathf.Max(0f, x), x1 = Mathf.Min(length, x + BrickLength);
                float w = x1 - x0;
                if (w < 0.06f)
                    continue;
                float cx = (x0 + x1) * 0.5f;

                float wear = Mathf.Pow(Mathf.PerlinNoise(cx * 0.35f + noiseSeed, noiseSeed * 0.5f), 1.5f);
                float top = courses * (1f - brokenness * wear) - (float)rng.NextDouble() * 0.8f * brokenness;
                if (breach.HasValue && cx > breach.Value.x && cx < breach.Value.y)
                    top = Mathf.Min(top, 1f + (float)rng.NextDouble() * 1.5f);
                if (k > 0 && k + 1 > top)
                    continue;

                float y = k * BrickHeight + BrickHeight * 0.5f;
                Quaternion rot = Quaternion.Euler(0f, Range(rng, -1.5f, 1.5f) * (0.3f + brokenness), 0f);
                var pos = new Vector3(cx, y, Range(rng, -0.015f, 0.015f));
                var size = new Vector3(w * 0.97f, BrickHeight * 0.92f, thickness * Range(rng, 0.96f, 1f));

                mb.Add(Cube, Matrix4x4.TRS(pos, rot, size), 0, RandomBrickCell(rng));
                // Mortar core, slightly thinner, fills the joints between bricks.
                mb.Add(Cube, Matrix4x4.TRS(new Vector3(cx, y, 0f), Quaternion.identity,
                    new Vector3(w, BrickHeight, thickness * 0.86f)), 0, mortarCell);

                bounds.Encapsulate(new Bounds(pos, size));
            }
        }

        return mb.ToMesh(name);
    }

    /// <summary>
    /// A loose stack of bricks (alternating rows per layer, ragged top) plus scattered bricks around it.
    /// Pivot at the ground centre. <paramref name="stackBounds"/> covers the stack only (for the collider).
    /// </summary>
    public static Mesh BrickPile(string name, System.Random rng, int layers, float halfX, float halfZ, int looseCount,
        out Bounds stackBounds)
    {
        var mb = new MeshBuilder();
        stackBounds = new Bounds(new Vector3(0f, PileBrickHeight * 0.5f, 0f), Vector3.zero);

        for (int k = 0; k < layers; k++)
        {
            float hx = halfX - k * Range(rng, 0.10f, 0.2f);
            float hz = halfZ - k * Range(rng, 0.08f, 0.16f);
            if (hx < PileBrickLength * 0.5f || hz < PileBrickWidth)
                break;

            bool alongX = k % 2 == 0;
            float stepX = alongX ? PileBrickLength + 0.02f : PileBrickWidth + 0.02f;
            float stepZ = alongX ? PileBrickWidth + 0.02f : PileBrickLength + 0.02f;
            float y = k * PileBrickHeight + PileBrickHeight * 0.5f;
            float skip = 0.06f + 0.22f * k / Mathf.Max(1, layers - 1);

            for (float x = -hx + stepX * 0.5f; x <= hx - stepX * 0.5f + 0.001f; x += stepX)
            {
                for (float z = -hz + stepZ * 0.5f; z <= hz - stepZ * 0.5f + 0.001f; z += stepZ)
                {
                    if (rng.NextDouble() < skip)
                        continue;

                    var pos = new Vector3(x + Range(rng, -0.03f, 0.03f), y, z + Range(rng, -0.03f, 0.03f));
                    float tilt = k == layers - 1 ? 4f : 1f;
                    Quaternion rot = Quaternion.Euler(Range(rng, -tilt, tilt), (alongX ? 0f : 90f) + Range(rng, -6f, 6f),
                        Range(rng, -tilt, tilt));
                    var size = new Vector3(PileBrickLength, PileBrickHeight, PileBrickWidth) * Range(rng, 0.96f, 1f);
                    mb.Add(Cube, Matrix4x4.TRS(pos, rot, size), 0, RandomBrickCell(rng));

                    stackBounds.Encapsulate(new Bounds(pos, new Vector3(PileBrickLength, PileBrickHeight, PileBrickLength)));
                }
            }
        }

        // Loose bricks lying or leaning around the base.
        for (int i = 0; i < looseCount; i++)
        {
            float angle = Range(rng, 0f, Mathf.PI * 2f);
            float radiusX = halfX + Range(rng, 0.2f, 0.9f), radiusZ = halfZ + Range(rng, 0.2f, 0.9f);
            var pos = new Vector3(Mathf.Cos(angle) * radiusX, 0f, Mathf.Sin(angle) * radiusZ);
            float yaw = Range(rng, 0f, 360f);
            float lean = rng.NextDouble() < 0.35 ? Range(rng, 15f, 40f) : 0f;
            pos.y = 0.5f * (PileBrickLength * Mathf.Sin(lean * Mathf.Deg2Rad) + PileBrickHeight * Mathf.Cos(lean * Mathf.Deg2Rad)) - 0.02f;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, lean);
            mb.Add(Cube, Matrix4x4.TRS(pos, rot, new Vector3(PileBrickLength, PileBrickHeight, PileBrickWidth)), 0,
                RandomBrickCell(rng));
        }

        return mb.ToMesh(name);
    }

    /// <summary>Round broadleaf tree. Submesh 0 = bark, 1 = leaves. Pivot at the trunk base.</summary>
    public static Mesh RoundTree(string name, System.Random rng, out float trunkHeight, out float trunkRadius)
    {
        var mb = new MeshBuilder(2);
        trunkHeight = Range(rng, 2.4f, 3.1f);
        trunkRadius = Range(rng, 0.16f, 0.22f);

        mb.Add(Cylinder, Matrix4x4.TRS(new Vector3(0f, trunkHeight * 0.5f, 0f),
            Quaternion.Euler(0f, Range(rng, 0f, 360f), Range(rng, -3f, 3f)),
            new Vector3(trunkRadius * 2f, trunkHeight * 0.5f, trunkRadius * 2f)), 0, null, new Vector2(1f, 2f));

        float crown = trunkHeight + 0.5f;
        float main = Range(rng, 2.4f, 2.9f);
        mb.Add(Sphere, Matrix4x4.TRS(new Vector3(0f, crown, 0f), Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f),
            new Vector3(main, main * Range(rng, 0.8f, 0.95f), main)), 1);

        int blobs = rng.Next(4, 7);
        for (int i = 0; i < blobs; i++)
        {
            float a = Range(rng, 0f, Mathf.PI * 2f);
            float r = Range(rng, 0.7f, 1.15f);
            float s = Range(rng, 1.3f, 1.9f);
            var pos = new Vector3(Mathf.Cos(a) * r, crown + Range(rng, -0.4f, 0.9f), Mathf.Sin(a) * r);
            mb.Add(Sphere, Matrix4x4.TRS(pos, Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f), new Vector3(s, s * 0.85f, s)), 1);
        }

        return mb.ToMesh(name);
    }

    /// <summary>Pine tree made of stacked cones. Submesh 0 = bark, 1 = needles.</summary>
    public static Mesh PineTree(string name, System.Random rng, out float trunkHeight, out float trunkRadius)
    {
        var mb = new MeshBuilder(2);
        trunkHeight = Range(rng, 3.6f, 4.4f);
        trunkRadius = Range(rng, 0.13f, 0.18f);

        mb.Add(Cylinder, Matrix4x4.TRS(new Vector3(0f, trunkHeight * 0.5f, 0f), Quaternion.identity,
            new Vector3(trunkRadius * 2f, trunkHeight * 0.5f, trunkRadius * 2f)), 0, null, new Vector2(1f, 3f));

        const int tiers = 4;
        float y = 1.1f;
        for (int i = 0; i < tiers; i++)
        {
            float t = i / (float)(tiers - 1);
            float radius = Mathf.Lerp(1.8f, 0.7f, t) * Range(rng, 0.9f, 1.1f);
            float height = Mathf.Lerp(1.9f, 1.5f, t);
            mb.Add(Cone, Matrix4x4.TRS(new Vector3(0f, y, 0f), Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f),
                new Vector3(radius, height, radius)), 1);
            y += Range(rng, 0.85f, 1.0f);
        }

        return mb.ToMesh(name);
    }

    /// <summary>Low bush made of a few squashed spheres.</summary>
    public static Mesh Bush(string name, System.Random rng)
    {
        var mb = new MeshBuilder();
        int blobs = rng.Next(3, 6);
        for (int i = 0; i < blobs; i++)
        {
            float s = Range(rng, 0.7f, 1.2f);
            var pos = new Vector3(Range(rng, -0.5f, 0.5f), Range(rng, 0.2f, 0.45f), Range(rng, -0.5f, 0.5f));
            mb.Add(Sphere, Matrix4x4.TRS(pos, Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f), new Vector3(s, s * 0.75f, s)));
        }
        return mb.ToMesh(name);
    }
}
