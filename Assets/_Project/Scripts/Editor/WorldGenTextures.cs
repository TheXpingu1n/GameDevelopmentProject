using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Procedural textures for the sandbox world (grass, dirt, grass blades, bark, leaves, brick atlas).
/// Tiling textures use periodic value noise so they repeat without seams.
/// </summary>
internal static class WorldGenTextures
{
    public const int BrickAtlasCells = 4; // 4x4 cells
    public const int MortarCell = 15;     // last cell is mortar, the rest are brick variants

    // ---------- noise ----------

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    private static int Mod(int a, int m)
    {
        int r = a % m;
        return r < 0 ? r + m : r;
    }

    /// <summary>Value noise on [0,1)^2 that tiles with the given periods.</summary>
    private static float TileNoise(float u, float v, int periodX, int periodY, int seed)
    {
        float x = u * periodX, y = v * periodY;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);

        int ax = Mod(x0, periodX), bx = Mod(x0 + 1, periodX);
        int ay = Mod(y0, periodY), by = Mod(y0 + 1, periodY);

        float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed);
        float c = Hash(ax, by, seed), d = Hash(bx, by, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    private static float TileFbm(float u, float v, int periodX, int periodY, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += TileNoise(u, v, periodX, periodY, seed + i * 31) * amp;
            norm += amp;
            amp *= 0.5f;
            periodX *= 2;
            periodY *= 2;
        }
        return sum / norm;
    }

    private static float SmoothRange(float a, float b, float x)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
    }

    // ---------- textures ----------

    public static Texture2D Grass(int size, int seed)
    {
        var dark = new Color(0.17f, 0.30f, 0.09f);
        var light = new Color(0.34f, 0.50f, 0.17f);
        var dry = new Color(0.46f, 0.48f, 0.22f);
        return Fill(size, (u, v, px, py) =>
        {
            float n1 = TileFbm(u, v, 6, 6, 5, seed);
            float n2 = TileFbm(u, v, 16, 16, 3, seed + 7);
            float speck = Hash(px, py, seed + 3);
            Color c = Color.Lerp(dark, light, n1);
            c = Color.Lerp(c, dry, SmoothRange(0.55f, 0.8f, n2) * 0.55f);
            return c * (0.9f + 0.2f * speck);
        });
    }

    public static Texture2D Dirt(int size, int seed)
    {
        var dark = new Color(0.30f, 0.22f, 0.15f);
        var light = new Color(0.50f, 0.40f, 0.28f);
        var pebble = new Color(0.56f, 0.53f, 0.48f);
        return Fill(size, (u, v, px, py) =>
        {
            float n = TileFbm(u, v, 8, 8, 5, seed);
            float stones = TileNoise(u, v, 48, 48, seed + 11);
            float speck = Hash(px, py, seed + 5);
            Color c = Color.Lerp(dark, light, n);
            c = Color.Lerp(c, pebble, SmoothRange(0.78f, 0.86f, stones));
            return c * (0.88f + 0.24f * speck);
        });
    }

    public static Texture2D Bark(int size, int seed)
    {
        var dark = new Color(0.22f, 0.15f, 0.10f);
        var light = new Color(0.42f, 0.32f, 0.22f);
        return Fill(size, (u, v, px, py) =>
        {
            float streaks = TileFbm(u, v, 20, 2, 4, seed);
            float knots = TileNoise(u, v, 6, 6, seed + 9);
            Color c = Color.Lerp(dark, light, streaks);
            return c * (1f - 0.35f * SmoothRange(0.75f, 0.9f, knots));
        });
    }

    public static Texture2D Leaves(int size, int seed, Color dark, Color light)
    {
        return Fill(size, (u, v, px, py) =>
        {
            float blotch = TileFbm(u, v, 10, 10, 4, seed);
            float spots = TileNoise(u, v, 40, 40, seed + 4);
            Color c = Color.Lerp(dark, light, blotch);
            return c * (1f - 0.3f * SmoothRange(0.7f, 0.85f, spots));
        });
    }

    public static Texture2D BrickAtlas(int size, int seed)
    {
        Color[] palette =
        {
            new Color(0.56f, 0.25f, 0.17f),
            new Color(0.63f, 0.32f, 0.21f),
            new Color(0.47f, 0.20f, 0.15f),
            new Color(0.52f, 0.36f, 0.26f),
            new Color(0.46f, 0.39f, 0.34f),
            new Color(0.60f, 0.42f, 0.30f),
            new Color(0.40f, 0.22f, 0.17f),
        };
        var mortar = new Color(0.55f, 0.52f, 0.47f);

        int cellPx = size / BrickAtlasCells;
        return Fill(size, (u, v, px, py) =>
        {
            int cx = px / cellPx, cy = py / cellPx;
            int cell = cy * BrickAtlasCells + cx;
            int lx = px - cx * cellPx, ly = py - cy * cellPx;
            float lu = lx / (float)cellPx, lv = ly / (float)cellPx;

            if (cell == MortarCell)
            {
                float m = TileFbm(lu, lv, 8, 8, 3, seed + 99);
                return mortar * (0.85f + 0.3f * m);
            }

            Color baseColor = palette[cell % palette.Length] * (0.9f + 0.2f * Hash(cell, 1, seed));
            float n = TileFbm(lu, lv, 4, 4, 4, seed + cell * 13);
            float pits = TileNoise(lu, lv, 20, 20, seed + cell * 7 + 100);
            float speck = Hash(px, py, seed + 1);

            Color c = baseColor * (0.82f + 0.36f * n) * (0.92f + 0.16f * speck);
            c *= 1f - 0.3f * SmoothRange(0.8f, 0.9f, pits);

            // Worn, darker edges.
            int edge = Mathf.Min(Mathf.Min(lx, ly), Mathf.Min(cellPx - 1 - lx, cellPx - 1 - ly));
            c *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(edge / 6f));
            return c;
        });
    }

    /// <summary>A clump of grass blades with transparency, for terrain detail grass.</summary>
    public static Texture2D GrassBlades(int size, int seed)
    {
        var rng = new System.Random(seed);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var pixels = new Color[size * size];
        var bg = new Color(0.25f, 0.4f, 0.12f, 0f); // green RGB so filtering doesn't create dark fringes
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = bg;

        var root = new Color(0.16f, 0.30f, 0.08f);
        var tip = new Color(0.58f, 0.72f, 0.30f);

        int blades = 18;
        for (int b = 0; b < blades; b++)
        {
            float x0 = Range(rng, size * 0.08f, size * 0.92f);
            float height = Range(rng, size * 0.45f, size * 0.97f);
            float lean = Range(rng, -size * 0.16f, size * 0.16f);
            float width = Range(rng, size * 0.022f, size * 0.04f);
            float shade = Range(rng, 0.8f, 1.1f);

            for (int y = 0; y < (int)height; y++)
            {
                float t = y / height;
                float cx = x0 + lean * t * t;
                float half = width * (1f - t) * 0.5f + 0.35f;
                int xMin = Mathf.Max(0, Mathf.FloorToInt(cx - half - 1f));
                int xMax = Mathf.Min(size - 1, Mathf.CeilToInt(cx + half + 1f));
                for (int x = xMin; x <= xMax; x++)
                {
                    float coverage = Mathf.Clamp01(half + 0.5f - Mathf.Abs(x + 0.5f - cx));
                    if (coverage <= 0f)
                        continue;

                    int idx = y * size + x;
                    Color col = Color.Lerp(root, tip, t) * shade;
                    col.a = Mathf.Max(pixels[idx].a, coverage);
                    pixels[idx] = col;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    public static Rect AtlasCell(int cell)
    {
        const float inset = 0.006f;
        float s = 1f / BrickAtlasCells;
        int cx = cell % BrickAtlasCells, cy = cell / BrickAtlasCells;
        return new Rect(cx * s + inset, cy * s + inset, s - 2f * inset, s - 2f * inset);
    }

    // ---------- helpers ----------

    private delegate Color PixelFunc(float u, float v, int px, int py);

    private static Texture2D Fill(int size, PixelFunc func)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Color c = func(x / (float)size, y / (float)size, x, y);
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static float Range(System.Random rng, float a, float b)
    {
        return a + (float)rng.NextDouble() * (b - a);
    }

    /// <summary>Writes the texture as PNG, imports it and returns the imported asset.</summary>
    public static Texture2D Save(Texture2D tex, string path, bool hasAlpha, TextureWrapMode wrap)
    {
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.wrapMode = wrap;
        importer.alphaIsTransparency = hasAlpha;
        importer.alphaSource = hasAlpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Bilinear;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
