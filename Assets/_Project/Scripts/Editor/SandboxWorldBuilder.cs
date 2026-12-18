using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class SandboxWorldBuilder
{
    private const string SandboxScenePath = "Assets/_Project/Scenes/Sandboxes/Sandbox_stele.unity";
    private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string GeneratedFolder = "Assets/_Project/Art/Generated";
    private const string PrefabFolder = "Assets/_Project/Prefabs/Props";
    private const string RootName = "Generated_World";

    // Change the seed for a different (but repeatable) layout
    private const int Seed = 1337;

    private const float TerrainSize = 120f;
    private const float TerrainHeight = 10f;
    private const float TerrainBaseDepth = 2f; // metres of terrain below ground level (for dips)
    private const int HeightRes = 257;
    private const int AlphaRes = 256;
    private const int DetailRes = 256;

    private const int BrickPileCount = 12;
    private const int TreeCount = 55;
    private const int BushCount = 35;

    private struct Zone
    {
        public Vector2 A, B;
        public float Radius, Falloff;
    }

    /// <summary>Everything the generation steps share</summary>
    private class World
    {
        public System.Random Rng;
        public float GroundY;
        public Vector2 Origin;     // stele centre (xz)
        public Vector2 Forward;    // camera -> stele, flattened
        public Vector2 Right;
        public Vector2 Camera;
        public float SteleHalfWidth;
        public float SteleHeight;
        public float CourtHalfWidth = 4.5f;
        public float CourtDepth = 8f;
        public float CourtGap = 0.9f;
        public readonly List<Zone> FlatZones = new List<Zone>();
        public readonly List<Vector2> PathPoints = new List<Vector2>();
        public Vector3 TerrainPos;
        public Vector2 NoiseOffsetA, NoiseOffsetB, NoiseOffsetC;

        public Vector3 Court(float lx, float lz)
        {
            Vector2 p = Origin + Right * lx + Forward * lz;
            return new Vector3(p.x, GroundY, p.y);
        }

        public Vector2 ToLocal(Vector2 p)
        {
            Vector2 d = p - Origin;
            return new Vector2(Vector2.Dot(d, Right), Vector2.Dot(d, Forward));
        }
    }

    // Menu items

    [MenuItem("Tools/Runic Strike/Build Sandbox World")]
    public static void BuildWorld()
    {
        if (SceneManager.GetActiveScene().path != SandboxScenePath)
        {
            if (!EditorUtility.DisplayDialog("Build Sandbox World",
                    "This builds into Sandbox_stele. Open it now?", "Open", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
        }

        Scene scene = SceneManager.GetActiveScene();

        //if (!File.Exists(MainMenuScenePath))
        //    CreateMainMenuScene();
        SceneManager.SetActiveScene(scene);
        EnsureInBuildSettings(SandboxScenePath, MainMenuScenePath);

        try
        {
            EditorUtility.DisplayProgressBar("Build Sandbox World", "Preparing", 0f);
            Build(scene);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    [MenuItem("Tools/Runic Strike/Create Main Menu Scene")]
    public static void CreateMainMenuSceneMenu()
    {
        if (File.Exists(MainMenuScenePath) &&
            !EditorUtility.DisplayDialog("Create Main Menu Scene", "MainMenu.unity already exists. Replace it?",
                "Replace", "Cancel"))
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene active = SceneManager.GetActiveScene();
        //CreateMainMenuScene();
        if (active.IsValid())
            SceneManager.SetActiveScene(active);
        EnsureInBuildSettings(SandboxScenePath, MainMenuScenePath);
        Debug.Log("Created " + MainMenuScenePath);
    }

    // Build

    private static void Build(Scene scene)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Sandbox World");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject[] roots = scene.GetRootGameObjects();
        foreach (GameObject old in roots.Where(r => r.name == RootName))
            Undo.DestroyObjectImmediate(old);
        roots = scene.GetRootGameObjects();

        GameObject testLand = roots.FirstOrDefault(r => r.name == "test_land");
        GameObject stele = roots.FirstOrDefault(r => r.name == "Stele_Main");
        Camera cam = roots.Select(r => r.GetComponentInChildren<Camera>(true)).FirstOrDefault(c => c != null);
        Light sun = roots.SelectMany(r => r.GetComponentsInChildren<Light>(true))
            .FirstOrDefault(l => l.type == LightType.Directional);

        World w = CreateWorld(roots, testLand, stele, cam);

        EnsureFolder(GeneratedFolder + "/Textures");
        EnsureFolder(GeneratedFolder + "/Materials");
        EnsureFolder(GeneratedFolder + "/Meshes");
        EnsureFolder(GeneratedFolder + "/Terrain");
        EnsureFolder(PrefabFolder);

        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);

        // Textures & materials
        EditorUtility.DisplayProgressBar("Build Sandbox World", "Textures", 0.05f);
        string tex = GeneratedFolder + "/Textures/";
        string matDir = GeneratedFolder + "/Materials/";
        Texture2D grassTex = WorldGenTextures.Save(WorldGenTextures.Grass(512, Seed), tex + "T_Grass.png", false, TextureWrapMode.Repeat);
        Texture2D dirtTex = WorldGenTextures.Save(WorldGenTextures.Dirt(512, Seed + 1), tex + "T_Dirt.png", false, TextureWrapMode.Repeat);
        Texture2D bladeTex = WorldGenTextures.Save(WorldGenTextures.GrassBlades(128, Seed + 2), tex + "T_GrassBlades.png", true, TextureWrapMode.Clamp);
        Texture2D barkTex = WorldGenTextures.Save(WorldGenTextures.Bark(256, Seed + 3), tex + "T_Bark.png", false, TextureWrapMode.Repeat);
        Texture2D leafTex = WorldGenTextures.Save(WorldGenTextures.Leaves(256, Seed + 4,
            new Color(0.12f, 0.30f, 0.08f), new Color(0.30f, 0.50f, 0.15f)), tex + "T_Leaves.png", false, TextureWrapMode.Repeat);
        Texture2D pineTex = WorldGenTextures.Save(WorldGenTextures.Leaves(256, Seed + 5,
            new Color(0.06f, 0.18f, 0.09f), new Color(0.14f, 0.31f, 0.14f)), tex + "T_PineNeedles.png", false, TextureWrapMode.Repeat);
        Texture2D brickTex = WorldGenTextures.Save(WorldGenTextures.BrickAtlas(512, Seed + 6), tex + "T_BrickAtlas.png", false, TextureWrapMode.Clamp);

        Material brickMat = LitMaterial(matDir + "M_Brick.mat", brickTex, 0.12f);
        Material barkMat = LitMaterial(matDir + "M_Bark.mat", barkTex, 0.05f);
        Material leafMat = LitMaterial(matDir + "M_Leaves.mat", leafTex, 0.15f);
        Material pineMat = LitMaterial(matDir + "M_PineNeedles.mat", pineTex, 0.1f);

        // Terrain
        EditorUtility.DisplayProgressBar("Build Sandbox World", "Terrain", 0.25f);
        Terrain terrain = CreateTerrain(w, root.transform, grassTex, dirtTex);
        if (testLand != null && testLand.activeSelf)
        {
            Undo.RecordObject(testLand, "Disable test_land");
            testLand.SetActive(false);
        }

        // Courtyard behind the stele
        EditorUtility.DisplayProgressBar("Build Sandbox World", "Courtyard", 0.45f);
        BuildCourtyard(w, root.transform, brickMat);

        // Prefabs
        EditorUtility.DisplayProgressBar("Build Sandbox World", "Prefabs", 0.55f);
        var pilePrefabs = new List<GameObject>();
        for (int i = 0; i < 3; i++)
            pilePrefabs.Add(CreateBrickPilePrefab(w, "BrickPile_" + (char)('A' + i), brickMat));

        var treePrefabs = new List<GameObject>
        {
            CreateTreePrefab(w, "Tree_Round_A", false, barkMat, leafMat),
            CreateTreePrefab(w, "Tree_Round_B", false, barkMat, leafMat),
            CreateTreePrefab(w, "Tree_Pine_A", true, barkMat, pineMat),
            CreateTreePrefab(w, "Tree_Pine_B", true, barkMat, pineMat),
        };
        var bushPrefabs = new List<GameObject>
        {
            CreateBushPrefab(w, "Bush_A", leafMat),
            CreateBushPrefab(w, "Bush_B", leafMat),
        };

        // ---- Scatter ----
        EditorUtility.DisplayProgressBar("Build Sandbox World", "Placing props", 0.7f);
        var grassClear = new List<Vector3>(); // xz + radius
        var placed = new List<Vector3>();     // xz + radius
        PlaceBrickPiles(w, terrain, root.transform, pilePrefabs, placed, grassClear);
        PlaceTrees(w, terrain, root.transform, treePrefabs, placed);
        PlaceBushes(w, terrain, root.transform, bushPrefabs, placed);

        EditorUtility.DisplayProgressBar("Build Sandbox World", "Grass", 0.85f);
        PaintGrass(w, terrain, bladeTex, grassClear);

        // ---- Lighting, fog, sun ----
        SetupLighting(sun);

        // ---- Pause menu ----
        var pause = new GameObject("PauseMenu", typeof(PauseMenu));
        pause.transform.SetParent(root.transform, false);

        Undo.RegisterCreatedObjectUndo(root, "Build Sandbox World");
        Undo.CollapseUndoOperations(undoGroup);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log("Sandbox world built. Save the scene (Ctrl+S) to keep it.");
    }

    // World layout

    private static World CreateWorld(GameObject[] roots, GameObject testLand, GameObject stele, Camera cam)
    {
        var w = new World { Rng = new System.Random(Seed) };

        Bounds steleBounds = stele != null && TryGetBounds(stele, out Bounds b)
            ? b
            : new Bounds(new Vector3(7.18f, 1f, 11.46f), new Vector3(1.5f, 2f, 0.5f));

        w.GroundY = testLand != null ? testLand.transform.position.y : steleBounds.min.y;
        w.Origin = new Vector2(steleBounds.center.x, steleBounds.center.z);
        w.SteleHeight = steleBounds.max.y - w.GroundY;

        w.Camera = cam != null
            ? new Vector2(cam.transform.position.x, cam.transform.position.z)
            : w.Origin - Vector2.up * 20f;
        w.Forward = (w.Origin - w.Camera).sqrMagnitude > 0.01f ? (w.Origin - w.Camera).normalized : Vector2.up;
        w.Right = new Vector2(w.Forward.y, -w.Forward.x);

        Vector3 ext = steleBounds.extents;
        w.SteleHalfWidth = Mathf.Abs(w.Right.x) * ext.x + Mathf.Abs(w.Right.y) * ext.z;
        w.CourtHalfWidth = Mathf.Max(4.5f, w.SteleHalfWidth + 3f);

        float ox = (float)w.Rng.NextDouble() * 1000f;
        w.NoiseOffsetA = new Vector2(ox, ox * 0.37f + 100f);
        w.NoiseOffsetB = new Vector2(ox * 0.61f + 300f, ox * 0.13f + 500f);
        w.NoiseOffsetC = new Vector2(ox * 0.29f + 700f, ox * 0.83f + 900f);

        w.TerrainPos = new Vector3(w.Origin.x - TerrainSize * 0.5f, w.GroundY - TerrainBaseDepth, w.Origin.y - TerrainSize * 0.5f);

        // Keep the ground flat (at the old ground level) under everything already in the scene
        foreach (GameObject r in roots)
        {
            if (r == testLand || r == stele || r.GetComponentInChildren<Camera>(true) != null)
                continue;
            if (!TryGetBounds(r, out Bounds rb) || rb.size.x > 60f || rb.size.z > 60f)
                continue;
            var c = new Vector2(rb.center.x, rb.center.z);
            AddCircle(w, c, Mathf.Max(rb.extents.x, rb.extents.z) + 1.5f, 6f);
        }

        AddCircle(w, w.Origin, w.SteleHalfWidth + 2f, 6f);
        AddCircle(w, (Vector2)Flat(w.Court(0f, w.CourtDepth * 0.5f)),
            new Vector2(w.CourtHalfWidth, w.CourtDepth * 0.5f).magnitude + 1.5f, 8f);
        AddCircle(w, w.Camera, 4f, 6f);

        // Footpath: camera -> front of the stele -> around the right side -> back entrance
        float side = w.CourtHalfWidth + 2.5f;
        w.PathPoints.Add(w.Camera);
        w.PathPoints.Add(Flat(w.Court(0f, -3f)));
        w.PathPoints.Add(Flat(w.Court(side, -3f)));
        w.PathPoints.Add(Flat(w.Court(side, w.CourtDepth + 2.5f)));
        w.PathPoints.Add(Flat(w.Court(0f, w.CourtDepth + 2.5f)));
        w.PathPoints.Add(Flat(w.Court(0f, w.CourtDepth - 2f)));
        for (int i = 0; i < w.PathPoints.Count - 1; i++)
            w.FlatZones.Add(new Zone { A = w.PathPoints[i], B = w.PathPoints[i + 1], Radius = 1.8f, Falloff = 5f });

        return w;
    }

    private static Vector2 Flat(Vector3 v)
    {
        return new Vector2(v.x, v.z);
    }

    private static void AddCircle(World w, Vector2 c, float radius, float falloff)
    {
        w.FlatZones.Add(new Zone { A = c, B = c, Radius = radius, Falloff = falloff });
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    private static float Clearance(World w, Vector2 p)
    {
        float best = float.MaxValue;
        foreach (Zone z in w.FlatZones)
            best = Mathf.Min(best, DistToSegment(p, z.A, z.B) - z.Radius);
        return best;
    }

    private static float FlatMask(World w, Vector2 p)
    {
        float flat = 0f;
        foreach (Zone z in w.FlatZones)
        {
            float d = DistToSegment(p, z.A, z.B) - z.Radius;
            flat = Mathf.Max(flat, 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / z.Falloff)));
        }
        return flat;
    }

    private static float PathDistance(World w, Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < w.PathPoints.Count - 1; i++)
            best = Mathf.Min(best, DistToSegment(p, w.PathPoints[i], w.PathPoints[i + 1]));
        return best;
    }

    // Terrain

    private static float Fbm(float x, float z, int octaves)
    {
        float sum = 0f, amp = 0.5f, norm = 0f, freq = 1f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Mathf.PerlinNoise(x * freq, z * freq) * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2.03f;
        }
        return sum / norm;
    }

    private static float HeightAt(World w, Vector2 p)
    {
        float n = Fbm(p.x * 0.022f + w.NoiseOffsetA.x, p.y * 0.022f + w.NoiseOffsetA.y, 4);
        float h = (n - 0.45f) * 9f;
        h += (Mathf.PerlinNoise(p.x * 0.15f + w.NoiseOffsetB.x, p.y * 0.15f + w.NoiseOffsetB.y) - 0.5f) * 0.4f;

        Vector2 d = p - w.Origin;
        float edge = Mathf.InverseLerp(0.55f, 1f, Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) / (TerrainSize * 0.5f));
        h += edge * edge * 5f;

        h = Mathf.Clamp(h, -TerrainBaseDepth + 0.2f, TerrainHeight - TerrainBaseDepth - 0.2f);
        return h * (1f - FlatMask(w, p));
    }

    private static float DirtAt(World w, Vector2 p)
    {
        float wobble = (Mathf.PerlinNoise(p.x * 0.2f + w.NoiseOffsetC.x, p.y * 0.2f + w.NoiseOffsetC.y) - 0.5f) * 1.2f;
        float path = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 1.9f, PathDistance(w, p) + wobble));

        Vector2 l = w.ToLocal(p);
        float court = 0f;
        if (Mathf.Abs(l.x) < w.CourtHalfWidth && l.y > 0f && l.y < w.CourtDepth)
            court = Mathf.Lerp(0.35f, 0.9f, Mathf.PerlinNoise(p.x * 0.4f + w.NoiseOffsetB.y, p.y * 0.4f));

        float steleRing = 1f - Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(w.SteleHalfWidth + 1f, w.SteleHalfWidth + 2.5f, Vector2.Distance(p, w.Origin)));

        float patches = Mathf.PerlinNoise(p.x * 0.06f + w.NoiseOffsetC.y, p.y * 0.06f + w.NoiseOffsetC.x);
        float patch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.66f, 0.78f, patches)) * 0.8f;

        return Mathf.Max(Mathf.Max(path, court), Mathf.Max(steleRing * 0.85f, patch));
    }

    private static Terrain CreateTerrain(World w, Transform parent, Texture2D grassTex, Texture2D dirtTex)
    {
        string dir = GeneratedFolder + "/Terrain/";

        var td = new TerrainData();
        td.heightmapResolution = HeightRes;
        td.alphamapResolution = AlphaRes;
        td.baseMapResolution = 512;
        td.SetDetailResolution(DetailRes, 16);
        td.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);

        var heights = new float[HeightRes, HeightRes];
        for (int zi = 0; zi < HeightRes; zi++)
        {
            for (int xi = 0; xi < HeightRes; xi++)
            {
                var p = new Vector2(w.TerrainPos.x + xi / (float)(HeightRes - 1) * TerrainSize,
                    w.TerrainPos.z + zi / (float)(HeightRes - 1) * TerrainSize);
                heights[zi, xi] = (TerrainBaseDepth + HeightAt(w, p)) / TerrainHeight;
            }
        }
        td.SetHeights(0, 0, heights);

        TerrainLayer grass = TerrainLayerAsset(dir + "TL_Grass.terrainlayer", grassTex, 6f);
        TerrainLayer dirt = TerrainLayerAsset(dir + "TL_Dirt.terrainlayer", dirtTex, 4f);
        td.terrainLayers = new[] { grass, dirt };

        var alphas = new float[AlphaRes, AlphaRes, 2];
        for (int zi = 0; zi < AlphaRes; zi++)
        {
            for (int xi = 0; xi < AlphaRes; xi++)
            {
                float u = (xi + 0.5f) / AlphaRes, v = (zi + 0.5f) / AlphaRes;
                var p = new Vector2(w.TerrainPos.x + u * TerrainSize, w.TerrainPos.z + v * TerrainSize);
                float steep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 32f, td.GetSteepness(u, v))) * 0.8f;
                float d = Mathf.Clamp01(Mathf.Max(DirtAt(w, p), steep));
                alphas[zi, xi, 0] = 1f - d;
                alphas[zi, xi, 1] = d;
            }
        }
        td.SetAlphamaps(0, 0, alphas);

        td.wavingGrassTint = new Color(0.75f, 0.85f, 0.6f);
        td.wavingGrassStrength = 0.35f;
        td.wavingGrassSpeed = 0.4f;
        td.wavingGrassAmount = 0.35f;

        string dataPath = dir + "SandboxTerrain.asset";
        AssetDatabase.DeleteAsset(dataPath);
        AssetDatabase.CreateAsset(td, dataPath);

        GameObject go = Terrain.CreateTerrainGameObject(td);
        go.name = "Terrain";
        go.transform.SetParent(parent, false);
        go.transform.position = w.TerrainPos;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

        Terrain terrain = go.GetComponent<Terrain>();
        Shader terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        if (terrainShader != null)
            terrain.materialTemplate = SaveOrReplace(new Material(terrainShader), dir + "M_Terrain.mat");
        terrain.heightmapPixelError = 4f;
        terrain.basemapDistance = 150f;
        terrain.detailObjectDistance = 80f;
        terrain.detailObjectDensity = 1f;
        terrain.drawInstanced = true;

        return terrain;
    }

    private static TerrainLayer TerrainLayerAsset(string path, Texture2D tex, float tile)
    {
        var layer = new TerrainLayer
        {
            diffuseTexture = tex,
            tileSize = new Vector2(tile, tile),
            smoothness = 0f,
            metallic = 0f,
        };
        return SaveOrReplace(layer, path);
    }

    private static void PaintGrass(World w, Terrain terrain, Texture2D bladeTex, List<Vector3> clear)
    {
        TerrainData td = terrain.terrainData;
        td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        td.detailPrototypes = new[]
        {
            new DetailPrototype
            {
                usePrototypeMesh = false,
                prototypeTexture = bladeTex,
                renderMode = DetailRenderMode.GrassBillboard,
                minWidth = 0.6f,
                maxWidth = 1.1f,
                minHeight = 0.35f,
                maxHeight = 0.75f,
                noiseSpread = 0.3f,
                healthyColor = new Color(0.78f, 0.92f, 0.62f),
                dryColor = new Color(0.86f, 0.80f, 0.50f),
            },
        };

        var rng = new System.Random(Seed + 50);
        var details = new int[DetailRes, DetailRes];
        float cell = TerrainSize / DetailRes;
        for (int zi = 0; zi < DetailRes; zi++)
        {
            for (int xi = 0; xi < DetailRes; xi++)
            {
                var p = new Vector2(w.TerrainPos.x + (xi + 0.5f) * cell, w.TerrainPos.z + (zi + 0.5f) * cell);

                bool blocked = false;
                foreach (Vector3 c in clear)
                {
                    if ((p - new Vector2(c.x, c.y)).sqrMagnitude < c.z * c.z)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked)
                    continue;

                float n = Mathf.PerlinNoise(p.x * 0.07f + w.NoiseOffsetA.y, p.y * 0.07f + w.NoiseOffsetB.x);
                float density = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.75f, n));
                float count = Mathf.Lerp(1f, 5f, density) * (1f - Mathf.Clamp01(DirtAt(w, p) * 1.4f));
                int whole = (int)count;
                details[zi, xi] = whole + (rng.NextDouble() < count - whole ? 1 : 0);
            }
        }
        td.SetDetailLayer(0, 0, 0, details);
        EditorUtility.SetDirty(td);
    }

    // Courtyard behind the stele

    private static void BuildCourtyard(World w, Transform parent, Material brickMat)
    {
        var court = new GameObject("Stele_Courtyard").transform;
        court.SetParent(parent, false);

        float hw = w.CourtHalfWidth, depth = w.CourtDepth, gap = w.CourtGap;
        float sideGap = w.SteleHalfWidth + 0.1f;
        float frontH = Mathf.Clamp(w.SteleHeight * 0.85f, 1.8f, 2.6f);
        const float thick = 0.3f;

        // Front walls flank the stele, so it becomes the centre piece of the wall;
        // the space behind it is enclosed by the side and back walls (entrance in the back).
        Wall(w, court, brickMat, "Wall_FrontLeft", w.Court(-hw, 0f), w.Court(-sideGap, 0f), frontH, thick, 0.2f, null);
        Wall(w, court, brickMat, "Wall_FrontRight", w.Court(sideGap, 0f), w.Court(hw, 0f), frontH, thick, 0.2f, null);
        Wall(w, court, brickMat, "Wall_SideLeft", w.Court(-hw, 0f), w.Court(-hw, depth), 1.9f, thick, 0.35f,
            new Vector2(depth * 0.55f, depth * 0.75f));
        Wall(w, court, brickMat, "Wall_SideRight", w.Court(hw, 0f), w.Court(hw, depth), 1.9f, thick, 0.4f, null);
        Wall(w, court, brickMat, "Wall_BackLeft", w.Court(-hw, depth), w.Court(-gap, depth), 1.8f, thick, 0.45f, null);
        Wall(w, court, brickMat, "Wall_BackRight", w.Court(gap, depth), w.Court(hw, depth), 1.8f, thick, 0.45f, null);

        // Corner pillars.
        int pillar = 0;
        foreach (Vector2 corner in new[] { new Vector2(-hw, 0f), new Vector2(hw, 0f), new Vector2(-hw, depth), new Vector2(hw, depth) })
        {
            Wall(w, court, brickMat, "Pillar_" + pillar++, w.Court(corner.x - 0.35f, corner.y), w.Court(corner.x + 0.35f, corner.y),
                frontH + 0.4f, 0.7f, 0.1f, null);
        }

        // Rubble from the collapsed sections.
        var rubbleSpots = new[]
        {
            new Vector2(-hw + 0.9f, depth * 0.65f),
            new Vector2(0.6f - hw * 0.5f, depth - 1.0f),
            new Vector2(hw - 1.2f, depth - 1.3f),
            new Vector2(-hw - 1.0f, depth * 0.62f),
        };
        for (int i = 0; i < rubbleSpots.Length; i++)
        {
            Mesh mesh = WorldGenMeshes.BrickPile("Courtyard_Rubble_" + i, w.Rng, 2, 0.7f, 0.5f, 6, out _);
            mesh = SaveOrReplace(mesh, GeneratedFolder + "/Meshes/Courtyard_Rubble_" + i + ".asset");
            GameObject go = MeshObject("Rubble_" + i, mesh, brickMat);
            go.transform.SetParent(court, false);
            go.transform.position = w.Court(rubbleSpots[i].x, rubbleSpots[i].y) + Vector3.down * 0.05f;
            go.transform.rotation = Quaternion.Euler(0f, (float)w.Rng.NextDouble() * 360f, 0f);
        }
    }

    private static void Wall(World w, Transform parent, Material mat, string name, Vector3 start, Vector3 end,
        float height, float thickness, float brokenness, Vector2? breach)
    {
        Vector3 dir = end - start;
        float length = dir.magnitude;
        if (length < 0.2f)
            return;

        Mesh mesh = WorldGenMeshes.BrickWall("Courtyard_" + name, w.Rng, length, height, thickness, brokenness, breach,
            out Bounds bounds);
        mesh = SaveOrReplace(mesh, GeneratedFolder + "/Meshes/Courtyard_" + name + ".asset");

        GameObject go = MeshObject(name, mesh, mat);
        go.transform.SetParent(parent, false);
        go.transform.position = start + Vector3.down * 0.03f;
        go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(dir / length, Vector3.up), Vector3.up);

        var col = go.AddComponent<BoxCollider>();
        col.center = bounds.center;
        col.size = bounds.size;
    }

    // Prefabs

    private static GameObject CreateBrickPilePrefab(World w, string name, Material brickMat)
    {
        int layers = 5 + w.Rng.Next(2);
        float hx = 1.1f + (float)w.Rng.NextDouble() * 0.4f;
        float hz = 0.7f + (float)w.Rng.NextDouble() * 0.25f;
        Mesh mesh = WorldGenMeshes.BrickPile(name, w.Rng, layers, hx, hz, 10 + w.Rng.Next(7), out Bounds stack);
        mesh = SaveOrReplace(mesh, GeneratedFolder + "/Meshes/" + name + ".asset");

        GameObject go = MeshObject(name, mesh, brickMat);
        var col = go.AddComponent<BoxCollider>();
        col.center = stack.center;
        col.size = stack.size;
        return SavePrefab(go, name);
    }

    private static GameObject CreateTreePrefab(World w, string name, bool pine, Material bark, Material leaves)
    {
        float trunkH, trunkR;
        Mesh mesh = pine
            ? WorldGenMeshes.PineTree(name, w.Rng, out trunkH, out trunkR)
            : WorldGenMeshes.RoundTree(name, w.Rng, out trunkH, out trunkR);
        mesh = SaveOrReplace(mesh, GeneratedFolder + "/Meshes/" + name + ".asset");

        GameObject go = MeshObject(name, mesh, bark, leaves);
        var col = go.AddComponent<CapsuleCollider>();
        col.radius = trunkR;
        col.height = trunkH;
        col.center = new Vector3(0f, trunkH * 0.5f, 0f);
        return SavePrefab(go, name);
    }

    private static GameObject CreateBushPrefab(World w, string name, Material leaves)
    {
        Mesh mesh = WorldGenMeshes.Bush(name, w.Rng);
        mesh = SaveOrReplace(mesh, GeneratedFolder + "/Meshes/" + name + ".asset");
        GameObject go = MeshObject(name, mesh, leaves);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        return SavePrefab(go, name);
    }

    private static GameObject MeshObject(string name, Mesh mesh, params Material[] materials)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterials = materials;
        GameObjectUtility.SetStaticEditorFlags(go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    private static GameObject SavePrefab(GameObject go, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + "/" + name + ".prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    // Scattering

    private static Vector2 RandomPoint(World w, float margin)
    {
        return new Vector2(
            w.TerrainPos.x + margin + (float)w.Rng.NextDouble() * (TerrainSize - 2f * margin),
            w.TerrainPos.z + margin + (float)w.Rng.NextDouble() * (TerrainSize - 2f * margin));
    }

    private static bool FarFrom(List<Vector3> placed, Vector2 p, float radius)
    {
        foreach (Vector3 o in placed)
        {
            float min = o.z + radius;
            if ((p - new Vector2(o.x, o.y)).sqrMagnitude < min * min)
                return false;
        }
        return true;
    }

    private static bool InCameraView(World w, Vector2 p, float maxDistance, float halfAngle)
    {
        Vector2 v = p - w.Camera;
        float d = v.magnitude;
        return d < maxDistance && (d < 3f || Vector2.Angle(v, w.Forward) < halfAngle);
    }

    private static Vector3 GroundPoint(Terrain terrain, Vector2 p)
    {
        var world = new Vector3(p.x, 0f, p.y);
        world.y = terrain.SampleHeight(world) + terrain.transform.position.y;
        return world;
    }

    private static Vector2 TerrainUV(Terrain terrain, Vector2 p)
    {
        Vector3 pos = terrain.transform.position;
        return new Vector2((p.x - pos.x) / TerrainSize, (p.y - pos.z) / TerrainSize);
    }

    private static GameObject Spawn(GameObject prefab, Transform parent)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void PlaceBrickPiles(World w, Terrain terrain, Transform root, List<GameObject> prefabs,
        List<Vector3> placed, List<Vector3> grassClear)
    {
        var parent = new GameObject("BrickPiles").transform;
        parent.SetParent(root, false);

        int count = 0;
        for (int attempt = 0; attempt < 4000 && count < BrickPileCount; attempt++)
        {
            Vector2 p = RandomPoint(w, 8f);
            float dist = Vector2.Distance(p, w.Origin);
            if (dist < 9f || dist > 45f)
                continue;
            // Favour spots closer to the stele, where patrols would pass.
            if (w.Rng.NextDouble() > 1f - (dist - 9f) / 50f)
                continue;
            if (Clearance(w, p) < 2.5f || !FarFrom(placed, p, 6f) || InCameraView(w, p, 9f, 25f))
                continue;
            Vector2 uv = TerrainUV(terrain, p);
            if (terrain.terrainData.GetSteepness(uv.x, uv.y) > 20f)
                continue;

            GameObject go = Spawn(prefabs[count % prefabs.Count], parent);
            Vector3 normal = terrain.terrainData.GetInterpolatedNormal(uv.x, uv.y);
            Vector3 up = Vector3.Slerp(Vector3.up, normal, 0.6f);
            go.transform.position = GroundPoint(terrain, p) + Vector3.down * 0.08f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, up) *
                                    Quaternion.Euler(0f, (float)w.Rng.NextDouble() * 360f, 0f);
            float s = 0.9f + (float)w.Rng.NextDouble() * 0.25f;
            go.transform.localScale = new Vector3(s, s, s);

            placed.Add(new Vector3(p.x, p.y, 2f));
            grassClear.Add(new Vector3(p.x, p.y, 1.7f * s));
            count++;
        }
    }

    private static void PlaceTrees(World w, Terrain terrain, Transform root, List<GameObject> prefabs, List<Vector3> placed)
    {
        var parent = new GameObject("Trees").transform;
        parent.SetParent(root, false);
        float viewDistance = Vector2.Distance(w.Camera, w.Origin) + w.CourtDepth + 6f;

        int count = 0;
        for (int attempt = 0; attempt < 6000 && count < TreeCount; attempt++)
        {
            Vector2 p = RandomPoint(w, 3f);
            float dist = Vector2.Distance(p, w.Origin);
            // Denser towards the edges of the map.
            if (w.Rng.NextDouble() > Mathf.Lerp(0.2f, 1f, Mathf.InverseLerp(12f, 55f, dist)))
                continue;
            if (Clearance(w, p) < 4f || !FarFrom(placed, p, 3.5f) || InCameraView(w, p, viewDistance, 32f))
                continue;

            GameObject go = Spawn(prefabs[w.Rng.Next(prefabs.Count)], parent);
            go.transform.position = GroundPoint(terrain, p) + Vector3.down * 0.15f;
            go.transform.rotation = Quaternion.Euler(0f, (float)w.Rng.NextDouble() * 360f, 0f);
            float s = 0.8f + (float)w.Rng.NextDouble() * 0.6f;
            go.transform.localScale = new Vector3(s, s * (0.9f + (float)w.Rng.NextDouble() * 0.2f), s);

            placed.Add(new Vector3(p.x, p.y, 2f));
            count++;
        }
    }

    private static void PlaceBushes(World w, Terrain terrain, Transform root, List<GameObject> prefabs, List<Vector3> placed)
    {
        var parent = new GameObject("Bushes").transform;
        parent.SetParent(root, false);

        int count = 0;
        for (int attempt = 0; attempt < 4000 && count < BushCount; attempt++)
        {
            Vector2 p = RandomPoint(w, 3f);
            if (Clearance(w, p) < 1.5f || !FarFrom(placed, p, 1f) || InCameraView(w, p, 12f, 30f))
                continue;

            GameObject go = Spawn(prefabs[w.Rng.Next(prefabs.Count)], parent);
            go.transform.position = GroundPoint(terrain, p) + Vector3.down * 0.1f;
            go.transform.rotation = Quaternion.Euler(0f, (float)w.Rng.NextDouble() * 360f, 0f);
            float s = 0.7f + (float)w.Rng.NextDouble() * 0.7f;
            go.transform.localScale = new Vector3(s, s, s);

            placed.Add(new Vector3(p.x, p.y, 0.8f));
            count++;
        }
    }

    // Lighting

    private static void SetupLighting(Light sun)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 35f;
        RenderSettings.fogEndDistance = 140f;
        RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.85f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.65f, 0.80f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.50f, 0.45f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.18f);

        if (sun == null)
        {
            Debug.LogWarning("No directional light found: DayNightCycle was not added.");
            return;
        }

        Undo.RecordObject(sun, "Sun setup");
        Undo.RecordObject(sun.transform, "Sun setup");
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(85f, 30f, 0f);
        RenderSettings.sun = sun;

        if (sun.GetComponent<DayNightCycle>() == null)
            Undo.AddComponent<DayNightCycle>(sun.gameObject);
    }

    // Main menu scene & build settings

    //private static void CreateMainMenuScene()
    //{
    //    EnsureFolder(Path.GetDirectoryName(MainMenuScenePath).Replace('\\', '/'));
    //    Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

    //    var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
    //    Camera cam = camGo.GetComponent<Camera>();
    //    cam.clearFlags = CameraClearFlags.SolidColor;
    //    cam.backgroundColor = new Color(0.06f, 0.05f, 0.045f);
    //    SceneManager.MoveGameObjectToScene(camGo, scene);

    //    var menu = new GameObject("MainMenu", typeof(MainMenu));
    //    SceneManager.MoveGameObjectToScene(menu, scene);

    //    EditorSceneManager.SaveScene(scene, MainMenuScenePath);
    //    EditorSceneManager.CloseScene(scene, true);
    //}

    private static void EnsureInBuildSettings(params string[] paths)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        bool changed = false;
        foreach (string path in paths)
        {
            int i = scenes.FindIndex(s => s.path == path);
            if (i < 0)
            {
                scenes.Add(new EditorBuildSettingsScene(path, true));
                changed = true;
            }
            else if (!scenes[i].enabled)
            {
                scenes[i].enabled = true;
                changed = true;
            }
        }
        if (changed)
            EditorBuildSettings.scenes = scenes.ToArray();
    }

    // Asset helpers

    private static bool TryGetBounds(GameObject go, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!any)
            {
                bounds = r.bounds;
                any = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }
        return any;
    }

    private static Material LitMaterial(string path, Texture2D tex, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        var mat = new Material(shader) { enableInstancing = true };
        if (mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", Color.white);
        mat.mainTexture = tex;
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness"))
            mat.SetFloat("_Glossiness", smoothness);
        return SaveOrReplace(mat, path);
    }

    private static T SaveOrReplace<T>(T obj, string path) where T : Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(obj, existing);
            existing.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(obj);
            return existing;
        }

        if (File.Exists(path))
            AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
