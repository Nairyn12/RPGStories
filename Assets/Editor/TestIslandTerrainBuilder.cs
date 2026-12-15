using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.RPG;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Генератор тестовой сцены ландшафта «Тестовый остров» (1 км × 1 км).
/// Создаёт новую сцену и ассеты в Assets/Generated/TestIsland, не изменяя существующие сцены.
/// </summary>
public static class TestIslandTerrainBuilder
{
    public const string ScenePath = "Assets/Scenes/TestIsland_Terrain.unity";
    public const string OutputFolder = "Assets/Generated/TestIsland";
    public const string TestCoreScenePath = "Assets/Scenes/TestScene/TestCore.unity";

    private const float WorldSize = 1000f;
    private const float TerrainHeight = 120f;
    private const int HeightRes = 1025;
    private const int AlphaRes = 512;
    private const int DetailRes = 512;
    private const float RiverWaterY = 7.0f;
    private const float SwampWaterY = 7.1f;

    private static readonly Vector2 PStart = new Vector2(170f, 190f);
    private static readonly Vector2 PHealer = new Vector2(350f, 420f);
    private static readonly Vector2 PGrove = new Vector2(280f, 700f);
    private static readonly Vector2 PGates = new Vector2(342f, 602f);
    private static readonly Vector2 PAltar = new Vector2(256f, 738f);
    private static readonly Vector2 PSwamp = new Vector2(530f, 690f);
    private static readonly Vector2 PIdol = new Vector2(530f, 690f);
    private static readonly Vector2 PVillage = new Vector2(850f, 450f);
    private static readonly Vector2 PField = new Vector2(850f, 690f);
    private static Terrain _currentTerrain;

    private class RoadDef
    {
        public string Name;
        public Vector2[] Points;
        public float HalfWidth;
        public float Shoulder;
    }

    private static readonly RoadDef[] Roads =
    {
        new RoadDef
        {
            Name = "StartToHealer",
            Points = new[]
            {
                PStart, new Vector2(205f, 245f), new Vector2(242f, 300f),
                new Vector2(284f, 350f), new Vector2(320f, 392f), PHealer
            },
            HalfWidth = 3.2f, Shoulder = 7f
        },
        new RoadDef
        {
            Name = "HealerToBridge",
            Points = new[]
            {
                PHealer, new Vector2(420f, 430f), new Vector2(500f, 448f),
                new Vector2(575f, 465f), new Vector2(640f, 484f), new Vector2(RiverX(500f), 500f)
            },
            HalfWidth = 3.4f, Shoulder = 8f
        },
        new RoadDef
        {
            Name = "BridgeToVillage",
            Points = new[]
            {
                new Vector2(RiverX(500f), 500f), new Vector2(755f, 492f),
                new Vector2(805f, 478f), PVillage
            },
            HalfWidth = 3.4f, Shoulder = 8f
        },
        new RoadDef
        {
            Name = "HealerToGrove",
            Points = new[]
            {
                PHealer, new Vector2(330f, 465f), new Vector2(315f, 510f),
                new Vector2(312f, 550f), new Vector2(325f, 582f), PGates
            },
            HalfWidth = 2.2f, Shoulder = 5f
        },
        new RoadDef
        {
            Name = "GroveToAltar",
            Points = new[]
            {
                PGates, new Vector2(326f, 632f), new Vector2(305f, 664f),
                new Vector2(285f, 695f), PAltar
            },
            HalfWidth = 2.1f, Shoulder = 5f
        }
    };

    [MenuItem("Tools/RPG/Build Test Island Terrain Scene")]
    public static void BuildMenu()
    {
        string summary = Build();
        Debug.Log("[TestIslandTerrainBuilder] " + summary);
    }

    public static string Build()
    {
        EnsureFolder("Assets/Generated");
        if (AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.DeleteAsset(OutputFolder);
        EnsureFolder("Assets/Generated");
        EnsureFolder(OutputFolder);
        if (File.Exists(ScenePath))
            AssetDatabase.DeleteAsset(ScenePath);

        var sb = new System.Text.StringBuilder();
        Scene previousActive = SceneManager.GetActiveScene();
        Scene testCore = SceneManager.GetSceneByPath(TestCoreScenePath);
        bool openedTestCore = false;
        if (!testCore.IsValid() || !testCore.isLoaded)
        {
            testCore = EditorSceneManager.OpenScene(TestCoreScenePath, OpenSceneMode.Additive);
            openedTestCore = true;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);

        // ---------- Materials ----------
        Material matGrass = CreateLitMaterial("M_TerrainGrass", new Color(0.45f, 0.60f, 0.28f));
        Material matTrunk = CreateLitMaterial("M_TreeTrunk", new Color(0.30f, 0.20f, 0.12f));
        Material matPine = CreateLitMaterial("M_PineNeedles", new Color(0.11f, 0.28f, 0.15f));
        Material matOak = CreateLitMaterial("M_OakLeaves", new Color(0.22f, 0.40f, 0.16f));
        Material matOakLight = CreateLitMaterial("M_OakLeavesLight", new Color(0.29f, 0.47f, 0.18f));
        Material matRoof = CreateLitMaterial("M_RoofPlaceholder", new Color(0.34f, 0.16f, 0.12f));
        Material matPlaster = CreateLitMaterial("M_WallPlaceholder", new Color(0.72f, 0.65f, 0.55f));
        Material matWood = CreateLitMaterial("M_WoodPlaceholder", new Color(0.33f, 0.22f, 0.14f));
        Material matStone = CreateLitMaterial("M_StonePlaceholder", new Color(0.42f, 0.42f, 0.43f));
        Material matFire = CreateLitMaterial("M_CampfirePlaceholder", new Color(1f, 0.45f, 0.08f));
        matFire.EnableKeyword("_EMISSION");
        matFire.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.05f) * 2f);

        // ---------- Terrain Layers ----------
        TerrainLayer layerGrass = CreateTerrainLayer("TL_Grass", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Grass_AlbedoTransparency.png", new Vector2(8f, 8f), new Color(0.88f, 0.92f, 0.82f, 1f));
        TerrainLayer layerField = CreateTerrainLayer("TL_FieldFlowers", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Grass_Flower_AlbedoTransparency.png", new Vector2(8f, 8f), new Color(0.95f, 0.95f, 0.86f, 1f));
        TerrainLayer layerForest = CreateTerrainLayer("TL_ForestFloor", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Grass_Leaves_1_AlbedoTransparency.png", new Vector2(9f, 9f), new Color(0.48f, 0.62f, 0.40f, 1f));
        TerrainLayer layerSwamp = CreateTerrainLayer("TL_SwampMud", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Mud_Leaves_1_AlbedoTransparency.png", new Vector2(8f, 8f), new Color(0.42f, 0.40f, 0.30f, 1f));
        TerrainLayer layerRoad = CreateTerrainLayer("TL_Road", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Road_AlbedoTransparency.png", new Vector2(4f, 4f));
        TerrainLayer layerRock = CreateTerrainLayer("TL_Rock", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Rockwall_AlbedoTransparency.png", new Vector2(6f, 6f));
        TerrainLayer layerSand = CreateTerrainLayer("TL_SandBank", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Sand_AlbedoTransparency.png", new Vector2(6f, 6f));
        TerrainLayer layerPebbles = CreateTerrainLayer("TL_RockyPebbles", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Grass_Pebbles_AlbedoTransparency.png", new Vector2(7f, 7f));
        TerrainLayer[] layers = { layerGrass, layerField, layerForest, layerSwamp, layerRoad, layerRock, layerSand, layerPebbles };

        // ---------- Terrain Data ----------
        var terrainData = new TerrainData();
        terrainData.name = "TestIsland_TerrainData";
        terrainData.heightmapResolution = HeightRes;
        terrainData.size = new Vector3(WorldSize, TerrainHeight, WorldSize);
        terrainData.alphamapResolution = AlphaRes;
        terrainData.baseMapResolution = 1024;
        terrainData.SetDetailResolution(DetailRes, 16);
        AssetDatabase.CreateAsset(terrainData, OutputFolder + "/TestIsland_TerrainData.asset");

        float[] heightsMeters = BuildHeightsMeters();
        ApplyRoadFlattening(heightsMeters);
        ApplyRiverCarve(heightsMeters);
        for (int i = 0; i < heightsMeters.Length; i++)
            heightsMeters[i] = Mathf.Clamp(heightsMeters[i], 1.5f, 72f);

        float[,] heights = new float[HeightRes, HeightRes];
        for (int z = 0; z < HeightRes; z++)
            for (int x = 0; x < HeightRes; x++)
                heights[z, x] = heightsMeters[z * HeightRes + x] / TerrainHeight;
        terrainData.SetHeights(0, 0, heights);

        terrainData.alphamapResolution = AlphaRes;
        terrainData.terrainLayers = layers;
        float[,,] alpha = BuildAlphamaps(heightsMeters, layers.Length);
        terrainData.SetAlphamaps(0, 0, alpha);
        SetupDetailPrototypes(terrainData, heightsMeters);
        EditorUtility.SetDirty(terrainData);

        GameObject terrainGo = Terrain.CreateTerrainGameObject(terrainData);
        terrainGo.name = "Terrain_TestIsland";
        terrainGo.transform.position = Vector3.zero;
        SceneManager.MoveGameObjectToScene(terrainGo, scene);
        Terrain terrain = terrainGo.GetComponent<Terrain>();
        _currentTerrain = terrain;
        terrain.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/ImportingAssets/Terrain&GrassPack/Art/Materials/Terrain/TerrainLit.mat");
        terrain.heightmapPixelError = 5f;
        terrain.basemapDistance = 400f;
        terrain.drawInstanced = true;
        terrain.Flush();

        // ---------- Water ----------
        Material waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ImportingAssets/Terrain&GrassPack/Art/Materials/Water/WaterBasic.mat");
        Mesh riverMesh = CreateRiverWaterMesh();
        AssetDatabase.CreateAsset(riverMesh, OutputFolder + "/RiverWater.asset");
        CreateWaterObject("Water_River", riverMesh, waterMat, scene);

        Mesh swampMesh = CreateSwampWaterMesh();
        AssetDatabase.CreateAsset(swampMesh, OutputFolder + "/SwampWater.asset");
        CreateWaterObject("Water_Swamp", swampMesh, waterMat, scene);

        // ---------- Environment ----------
        GameObject envRoot = new GameObject("Environment");
        SceneManager.MoveGameObjectToScene(envRoot, scene);
        GameObject treesRoot = CreateChild(envRoot.transform, "Trees");
        GameObject bushesRoot = CreateChild(envRoot.transform, "Bushes");
        GameObject rocksRoot = CreateChild(envRoot.transform, "Rocks");
        GameObject structuresRoot = new GameObject("Structures");
        SceneManager.MoveGameObjectToScene(structuresRoot, scene);
        GameObject housesRoot = CreateChild(structuresRoot.transform, "Houses");
        GameObject poiRoot = new GameObject("POI");
        SceneManager.MoveGameObjectToScene(poiRoot, scene);

        GameObject treePine = CreateTreePrefab("Tree_Pine", true, matTrunk, matPine);
        GameObject treeOak = CreateTreePrefab("Tree_Oak", false, matTrunk, matOak, matOakLight);
        GameObject bushPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ImportingAssets/Terrain&GrassPack/Prefabs/MeshBillboard/Bush_Mesh.prefab");
        GameObject[] rockPrefabs = LoadRockPrefabs();

        ScatterTrees(terrain, treePine, treeOak, treesRoot.transform, heightsMeters);
        ScatterBushes(terrain, bushPrefab, bushesRoot.transform);
        ScatterRocks(terrain, rockPrefabs, rocksRoot.transform);

        // ---------- Structures ----------
        BuildHouse(housesRoot.transform, "House_Healer", PHealer, 14.5f, 1.12f, matPlaster, matWood, matRoof, matStone);
        BuildHouse(housesRoot.transform, "House_Village_1", new Vector2(826f, 438f), 0f, 0.95f, matPlaster, matWood, matRoof, matStone);
        BuildHouse(housesRoot.transform, "House_Village_2", new Vector2(886f, 458f), 90f, 0.95f, matPlaster, matWood, matRoof, matStone);
        BuildHouse(housesRoot.transform, "House_Village_3", new Vector2(838f, 398f), 180f, 1.0f, matPlaster, matWood, matRoof, matStone);
        BuildHouse(housesRoot.transform, "House_Village_4", new Vector2(898f, 405f), 270f, 0.9f, matPlaster, matWood, matRoof, matStone);
        BuildBridge(terrain, structuresRoot.transform, matWood);
        BuildGates(terrain, structuresRoot.transform, matStone);
        BuildIdol(terrain, structuresRoot.transform, matStone);
        BuildAltar(terrain, structuresRoot.transform, matStone);
        BuildCamp(terrain, structuresRoot.transform, matWood, matStone, matFire);

        // ---------- POI markers ----------
        CreatePoi(poiRoot.transform, "POI_Start", PStart, terrain);
        CreatePoi(poiRoot.transform, "POI_HealerHouse", PHealer, terrain);
        CreatePoi(poiRoot.transform, "POI_SacredGrove_Gates", PGates, terrain);
        CreatePoi(poiRoot.transform, "POI_GnidaCamp", new Vector2(368f, 576f), terrain);
        CreatePoi(poiRoot.transform, "POI_SacredGrove_Altar", PAltar, terrain);
        CreatePoi(poiRoot.transform, "POI_Swamp_Idol", PIdol, terrain);
        CreatePoi(poiRoot.transform, "POI_RiverBridge", new Vector2(RiverX(500f), 500f), terrain);
        CreatePoi(poiRoot.transform, "POI_Village", PVillage, terrain);
        CreatePoi(poiRoot.transform, "POI_Field", PField, terrain);
        CreatePoi(poiRoot.transform, "POI_Forest", new Vector2(230f, 360f), terrain);

        // ---------- Lighting / atmosphere ----------
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.60f, 0.68f);
        RenderSettings.fog = false;

        GameObject lightGo = new GameObject("Directional Light");
        lightGo.transform.position = new Vector3(0f, 80f, 0f);
        lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        SceneManager.MoveGameObjectToScene(lightGo, scene);
        Light sun = lightGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.shadows = LightShadows.Soft;

        // ---------- Player + Camera ----------
        GameObject playerGo = BuildPlayer(terrain, scene);
        CloneCameraRig(terrain, testCore, scene, playerGo);

        Vector3 playerPos = playerGo.transform.position;
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        SceneManager.SetActiveScene(previousActive);
        EditorSceneManager.CloseScene(scene, true);
        if (openedTestCore && testCore.IsValid())
            EditorSceneManager.CloseScene(testCore, true);

        sb.AppendLine("Scene saved: " + saved + " -> " + ScenePath);
        sb.AppendLine("Terrain: " + WorldSize + "x" + WorldSize + " m, height " + TerrainHeight + " m, res " + HeightRes);
        sb.AppendLine("Layers: " + layers.Length + ", detail prototypes: " + terrainData.detailPrototypes.Length);
        sb.AppendLine("Player spawned at " + playerPos + " (objects cleaned after save)");
        return sb.ToString();
    }

    // ============================================================
    // Height generation
    // ============================================================

    private static float[] BuildHeightsMeters()
    {
        int n = HeightRes;
        float[] h = new float[n * n];
        float step = WorldSize / (n - 1);

        for (int iz = 0; iz < n; iz++)
        {
            float z = iz * step;
            for (int ix = 0; ix < n; ix++)
            {
                float x = ix * step;
                float height = 13f;

                // Мягкий общий рельеф долины
                height += (Fbm(x * 0.0035f + 11.3f, z * 0.0035f + 7.1f, 4) - 0.5f) * 4f;

                // Поле к северу от деревни (восточнее реки)
                float field = EllipseMask(x, z, PField.x, PField.y, 125f, 160f);
                float fieldH = 13.5f + (Fbm(x * 0.01f + 5f, z * 0.01f + 3f, 2) - 0.5f) * 1.2f;
                height = Mathf.Lerp(height, fieldH, field * 0.9f);

                // Холмы на юге и юго-востоке (3–4 м, проходимые)
                float southHill = 1f - Smooth(260f, 430f, z);
                float eastHill = Smooth(890f, 970f, x) * (1f - Smooth(500f, 620f, z));
                float hillMask = Mathf.Clamp01(Mathf.Max(southHill, eastHill));
                float hillNoise = (Fbm(x * 0.008f + 31f, z * 0.008f + 17f, 3) - 0.5f) * 2f;
                height += hillMask * (2.2f + hillNoise * 2.2f);

                // Стартовая каменистая поляна на возвышенности (юго-запад)
                float dStart = Dist(x, z, PStart.x, PStart.y);
                float startMask = 1f - Smooth(30f, 75f, dStart);
                float startH = 27.5f + (Fbm(x * 0.03f + 2f, z * 0.03f + 4f, 2) - 0.5f) * 1.4f;
                height = Mathf.Lerp(height, startH, startMask);

                // Поляна дома знахаря
                float dHealer = Dist(x, z, PHealer.x, PHealer.y);
                float healerMask = 1f - Smooth(28f, 56f, dHealer);
                float healerH = 14.2f + (Fbm(x * 0.025f + 1f, z * 0.025f + 8f, 2) - 0.5f) * 0.8f;
                height = Mathf.Lerp(height, healerH, healerMask * 0.95f);

                // Священная Роща: поляна внутри скального кольца
                float dGrove = Dist(x, z, PGrove.x, PGrove.y);
                float grovePerturb = (Fbm(x * 0.015f + 13f, z * 0.015f + 29f, 3) - 0.5f) * 24f;
                float dGroveRing = dGrove + grovePerturb;
                float insideGrove = 1f - Smooth(62f, 88f, dGrove + grovePerturb * 0.5f);
                float groveH = 19f + (Fbm(x * 0.02f + 12f, z * 0.02f + 6f, 3) - 0.5f) * 1.5f;
                float dAltar = Dist(x, z, PAltar.x, PAltar.y);
                groveH += 1.5f * (1f - Smooth(2f, 14f, dAltar));
                height = Mathf.Lerp(height, groveH, insideGrove);

                float ringBand = Mathf.Exp(-Mathf.Pow((dGroveRing - 105f) / 18f, 2f));
                float ringRidge = 0.75f + 0.5f * Ridged(x * 0.02f + 7f, z * 0.02f + 3f);
                height += 28f * ringBand * ringRidge;

                // Ущелье с вратами: прорезь в скальном кольце
                float dGorge = DistToSegment(x, z, PGrove.x, PGrove.y, PGates.x, PGates.y);
                float gorgeMask = 1f - Smooth(7f, 22f, dGorge);
                float gorgeH = Mathf.Lerp(17f, 14.5f, Mathf.Clamp01((z - PGates.y) / 100f));
                height = Mathf.Lerp(height, gorgeH, gorgeMask * 0.96f);

                // Единое большое болото, соединённое с рекой
                float sx = (x - PSwamp.x) / 185f;
                float sz = (z - PSwamp.y) / 175f;
                float sr = Mathf.Sqrt(sx * sx + sz * sz);
                float swampPerturb = (Fbm(x * 0.008f + 51f, z * 0.008f + 23f, 3) - 0.5f) * 0.35f;
                float swampMask = 1f - Smooth(0.70f, 1.0f, sr + swampPerturb);
                float swampH = 6.9f + (Fbm(x * 0.02f + 3f, z * 0.02f + 9f, 2) - 0.5f) * 0.9f;
                height = Mathf.Lerp(height, swampH, swampMask * 0.95f);

                // Островок Идола в центре болота
                float dIdol = Dist(x, z, PIdol.x, PIdol.y);
                float idolMask = 1f - Smooth(4f, 18f, dIdol);
                height = Mathf.Lerp(height, 8.8f, idolMask);

                // Горные гряды по краям (50–70 м), с неровной границей
                float edgeBase = Mathf.Min(Mathf.Min(x, WorldSize - x), Mathf.Min(z, WorldSize - z));
                float edgeNoise = (Fbm(x * 0.0035f + 77f, z * 0.0035f + 31f, 4) - 0.5f) * 150f;
                float edge = Mathf.Max(0f, edgeBase + edgeNoise);
                float mountMask = 1f - Smooth(35f, 175f, edge);
                if (mountMask > 0.001f)
                {
                    float ridge = Ridged(x * 0.012f + 4f, z * 0.012f + 8f);
                    float mountNoise = (Fbm(x * 0.03f + 14f, z * 0.03f + 19f, 3) - 0.5f) * 8f;
                    float mountainH = 13f + mountMask * (34f + ridge * 26f + mountNoise);
                    height = Mathf.Lerp(height, mountainH, mountMask);
                }

                h[iz * n + ix] = height;
            }
        }
        return h;
    }

    private static void ApplyRoadFlattening(float[] heights)
    {
        int n = HeightRes;
        float step = WorldSize / (n - 1);
        float[] original = (float[])heights.Clone();

        foreach (var road in Roads)
        {
            float maxDist = road.HalfWidth + road.Shoulder;
            for (int s = 0; s < road.Points.Length - 1; s++)
            {
                Vector2 a = road.Points[s];
                Vector2 b = road.Points[s + 1];
                float ha = SampleHeight(original, a.x, a.y);
                float hb = SampleHeight(original, b.x, b.y);

                int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - maxDist) / step));
                int maxX = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + maxDist) / step));
                int minZ = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - maxDist) / step));
                int maxZ = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + maxDist) / step));

                Vector2 ab = b - a;
                float lenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);

                for (int iz = minZ; iz <= maxZ; iz++)
                {
                    float z = iz * step;
                    for (int ix = minX; ix <= maxX; ix++)
                    {
                        float x = ix * step;
                        float t = Mathf.Clamp01(((x - a.x) * ab.x + (z - a.y) * ab.y) / lenSq);
                        float px = a.x + ab.x * t;
                        float pz = a.y + ab.y * t;
                        float dist = Dist(x, z, px, pz);
                        if (dist > maxDist) continue;

                        float targetH = Mathf.Lerp(ha, hb, t);
                        float weight = 1f - Smooth(road.HalfWidth, maxDist, dist);
                        int idx = iz * n + ix;
                        heights[idx] = Mathf.Lerp(heights[idx], targetH, weight * 0.95f);
                    }
                }
            }
        }
    }

    private static void ApplyRiverCarve(float[] heights)
    {
        int n = HeightRes;
        float step = WorldSize / (n - 1);
        for (int iz = 0; iz < n; iz++)
        {
            float z = iz * step;
            float centerX = RiverX(z);
            for (int ix = 0; ix < n; ix++)
            {
                float x = ix * step;
                float dist = Mathf.Abs(x - centerX);
                if (dist > 40f) continue;

                float bed = 3.2f + (Fbm(x * 0.03f + 9f, z * 0.03f + 1f, 2) - 0.5f) * 0.8f;
                float carve = 1f - Smooth(14f, 40f, dist);
                if (carve <= 0f) continue;
                int idx = iz * n + ix;
                float target = Mathf.Min(heights[idx], bed);
                heights[idx] = Mathf.Lerp(heights[idx], target, carve);
            }
        }
    }

    // ============================================================
    // Alphamaps / details
    // ============================================================

    private static float[,,] BuildAlphamaps(float[] heights, int layerCount)
    {
        int n = AlphaRes;
        float[,,] map = new float[n, n, layerCount];
        float cell = WorldSize / n;

        for (int az = 0; az < n; az++)
        {
            float z = (az + 0.5f) * cell;
            for (int ax = 0; ax < n; ax++)
            {
                float x = (ax + 0.5f) * cell;

                float roadWeight = RoadWeight(x, z);
                float riverDist = Mathf.Abs(x - RiverX(z));
                float sandWeight = 1f - Smooth(16f, 32f, riverDist);

                float dGrove = Dist(x, z, PGrove.x, PGrove.y);
                float groveInside = 1f - Smooth(65f, 88f, dGrove);
                float sx = (x - PSwamp.x) / 185f;
                float sz = (z - PSwamp.y) / 175f;
                float sr = Mathf.Sqrt(sx * sx + sz * sz);
                float swampPerturb = (Fbm(x * 0.008f + 51f, z * 0.008f + 23f, 3) - 0.5f) * 0.35f;
                float swampWeight = (1f - Smooth(0.70f, 1.0f, sr + swampPerturb)) * 0.95f;

                float dStart = Dist(x, z, PStart.x, PStart.y);
                float startWeight = Mathf.Clamp01(1f - Smooth(28f, 58f, dStart));
                float dHealer = Dist(x, z, PHealer.x, PHealer.y);
                float healerClearing = 1f - Smooth(28f, 58f, dHealer);

                float forestWeight = (1f - Smooth(390f, 480f, x)) * (1f - Smooth(540f, 650f, z));
                forestWeight *= (1f - startWeight) * (1f - healerClearing) * (1f - groveInside);
                forestWeight = Mathf.Clamp01(forestWeight * 0.85f);

                float fieldWeight = EllipseMask(x, z, PField.x, PField.y, 125f, 160f);
                fieldWeight = Mathf.Clamp01(Mathf.Max(fieldWeight, groveInside * 0.45f));

                float edge = Mathf.Min(Mathf.Min(x, WorldSize - x), Mathf.Min(z, WorldSize - z));
                float mountMask = 1f - Smooth(55f, 165f, edge);

                float hL = SampleHeight(heights, x - 2f, z);
                float hR = SampleHeight(heights, x + 2f, z);
                float hD = SampleHeight(heights, x, z - 2f);
                float hU = SampleHeight(heights, x, z + 2f);
                float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 4f;
                float rockWeight = Smooth(0.34f, 0.72f, slope);
                rockWeight = Mathf.Max(rockWeight, mountMask * 0.9f);
                if (dGrove > 80f && dGrove < 132f) rockWeight = Mathf.Max(rockWeight, 0.55f);
                rockWeight = Mathf.Clamp01(rockWeight);

                float pebblesWeight = startWeight * 0.85f;
                pebblesWeight = Mathf.Max(pebblesWeight, healerClearing * 0.22f);
                pebblesWeight = Mathf.Clamp01(pebblesWeight);

                float[] w = new float[layerCount];
                float remaining = 1f;

                // 1. Полевые цветы / лёгкая трава
                float take = Mathf.Clamp01(fieldWeight * remaining);
                w[1] += take; remaining -= take;
                // 2. Лесная подстилка
                take = Mathf.Clamp01(forestWeight * remaining);
                w[2] += take; remaining -= take;
                // 3. Болотная грязь
                take = Mathf.Clamp01(swampWeight * remaining);
                w[3] += take; remaining -= take;
                // 5. Камень
                take = Mathf.Clamp01(rockWeight * remaining);
                w[5] += take; remaining -= take;
                // 6. Песок/берег
                take = Mathf.Clamp01(sandWeight * remaining);
                w[6] += take; remaining -= take;
                // 7. Каменистая крошка
                take = Mathf.Clamp01(pebblesWeight * remaining);
                w[7] += take; remaining -= take;
                // 4. Дорога поверх всего
                take = Mathf.Clamp01(roadWeight);
                if (take > 0f)
                {
                    float scaleDown = 1f - take;
                    for (int l = 0; l < layerCount; l++) w[l] *= scaleDown;
                    w[4] += take;
                    remaining *= scaleDown;
                }
                w[0] += remaining;

                float total = 0f;
                for (int l = 0; l < layerCount; l++) total += w[l];
                if (total <= 0f) { w[0] = 1f; total = 1f; }
                for (int l = 0; l < layerCount; l++) map[az, ax, l] = w[l] / total;
            }
        }
        return map;
    }

    private static void SetupDetailPrototypes(TerrainData data, float[] heights)
    {
        Texture2D grass = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/Grass_1_Billboard.png");
        Texture2D fern = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/Brake_Ferns_Bilboard.png");
        Texture2D daisy = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/White_Daisies_Bilboard.png");
        Texture2D lupine = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/Wild_Lupine_Bilboard.png");

        var prototypes = new List<DetailPrototype>();
        if (grass != null) prototypes.Add(MakeDetailPrototype(grass, 0.8f, 1.6f, 0.6f, 1.2f));
        if (fern != null) prototypes.Add(MakeDetailPrototype(fern, 0.8f, 1.7f, 0.5f, 1.1f));
        if (daisy != null) prototypes.Add(MakeDetailPrototype(daisy, 0.6f, 1.2f, 0.4f, 0.9f));
        if (lupine != null) prototypes.Add(MakeDetailPrototype(lupine, 0.6f, 1.2f, 0.5f, 1.0f));
        data.detailPrototypes = prototypes.ToArray();

        int res = DetailRes;
        float cell = WorldSize / res;
        int[][,] layers = new int[prototypes.Count][,];
        for (int p = 0; p < prototypes.Count; p++) layers[p] = new int[res, res];

        for (int dz = 0; dz < res; dz++)
        {
            float z = (dz + 0.5f) * cell;
            for (int dx = 0; dx < res; dx++)
            {
                float x = (dx + 0.5f) * cell;
                if (RoadWeight(x, z) > 0.15f) continue;
                float riverDist = Mathf.Abs(x - RiverX(z));
                if (riverDist < 30f) continue;

                float sx = (x - PSwamp.x) / 185f;
                float sz = (z - PSwamp.y) / 175f;
                float sr = Mathf.Sqrt(sx * sx + sz * sz);
                if (sr < 0.95f) continue;

                float dGrove = Dist(x, z, PGrove.x, PGrove.y);
                if (dGrove > 78f && dGrove < 128f) continue;
                float dStart = Dist(x, z, PStart.x, PStart.y);
                if (dStart < 34f) continue;

                float hL = SampleHeight(heights, x - 2f, z);
                float hR = SampleHeight(heights, x + 2f, z);
                float hD = SampleHeight(heights, x, z - 2f);
                float hU = SampleHeight(heights, x, z + 2f);
                float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 4f;
                if (slope > 0.55f) continue;

                float cellH = SampleHeight(heights, x, z);
                if (cellH > 40f) continue;

                float fieldWeight = EllipseMask(x, z, PField.x, PField.y, 125f, 160f);
                float groveInside = 1f - Smooth(65f, 88f, dGrove);
                float forestWeight = (1f - Smooth(390f, 480f, x)) * (1f - Smooth(540f, 650f, z));
                forestWeight *= (1f - startWeight(x, z)) * (1f - (1f - Smooth(28f, 58f, Dist(x, z, PHealer.x, PHealer.y))));

                // трава
                if (prototypes.Count > 0)
                {
                    int density = 1;
                    if (fieldWeight > 0.25f) density = 3;
                    else if (groveInside > 0.3f) density = 3;
                    else if (forestWeight > 0.35f) density = 1;
                    layers[0][dz, dx] = density;
                }
                // папоротник — лес и края Рощи
                if (prototypes.Count > 1 && (forestWeight > 0.35f && Fbm(x * 0.03f + 4f, z * 0.03f + 9f, 2) > 0.52f))
                    layers[1][dz, dx] = 1;
                // ромашки — поле и Роща
                if (prototypes.Count > 2 && ((fieldWeight > 0.35f) || groveInside > 0.4f) && Fbm(x * 0.04f + 2f, z * 0.04f + 7f, 2) > 0.45f)
                    layers[2][dz, dx] = 1;
                // люпины — поле и Роща
                if (prototypes.Count > 3 && ((fieldWeight > 0.55f && Fbm(x * 0.045f + 8f, z * 0.045f + 1f, 2) > 0.5f) || (groveInside > 0.5f && Fbm(x * 0.05f + 3f, z * 0.05f + 2f, 2) > 0.48f)))
                    layers[3][dz, dx] = 1;
            }
        }

        for (int p = 0; p < prototypes.Count; p++)
            data.SetDetailLayer(0, 0, p, layers[p]);
    }

    private static float startWeight(float x, float z)
    {
        float d = Dist(x, z, PStart.x, PStart.y);
        return Mathf.Clamp01(1f - Smooth(28f, 58f, d));
    }

    private static DetailPrototype MakeDetailPrototype(Texture2D tex, float minW, float maxW, float minH, float maxH)
    {
        return new DetailPrototype
        {
            prototypeTexture = tex,
            usePrototypeMesh = false,
            renderMode = DetailRenderMode.GrassBillboard,
            minWidth = minW,
            maxWidth = maxW,
            minHeight = minH,
            maxHeight = maxH,
            noiseSpread = 0.18f,
            healthyColor = Color.white,
            dryColor = new Color(0.82f, 0.82f, 0.55f),
            holeEdgePadding = 0.1f
        };
    }

    // ============================================================
    // Water mesh
    // ============================================================

    private static Mesh CreateRiverWaterMesh()
    {
        int steps = 100;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i <= steps; i++)
        {
            float z = (WorldSize * i) / steps;
            float cx = RiverX(z);
            float half = 23f;
            verts.Add(new Vector3(cx - half, RiverWaterY, z));
            verts.Add(new Vector3(cx + half, RiverWaterY, z));
            uvs.Add(new Vector2(0f, z / 20f));
            uvs.Add(new Vector2(1f, z / 20f));
            if (i < steps)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
            }
        }
        var mesh = new Mesh { name = "RiverWater" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh CreateSwampWaterMesh()
    {
        int segs = 64;
        float rx = 168f, rz = 160f;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        verts.Add(new Vector3(PSwamp.x, SwampWaterY, PSwamp.y));
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i <= segs; i++)
        {
            float a = (Mathf.PI * 2f * i) / segs;
            float x = PSwamp.x + Mathf.Cos(a) * rx;
            float z = PSwamp.y + Mathf.Sin(a) * rz;
            verts.Add(new Vector3(x, SwampWaterY, z));
            uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            if (i < segs)
            {
                int a1 = 1 + i;
                int a2 = 2 + i;
                tris.Add(0); tris.Add(a2); tris.Add(a1);
            }
        }
        var mesh = new Mesh { name = "SwampWater" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void CreateWaterObject(string name, Mesh mesh, Material mat, Scene scene)
    {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    // ============================================================
    // Vegetation and rocks
    // ============================================================

    private static GameObject CreateTreePrefab(string name, bool pine, Material trunkMat, Material leafMat, Material leafMat2 = null)
    {
        GameObject root = new GameObject(name);
        SceneManager.MoveGameObjectToScene(root, SceneManager.GetActiveScene());

        GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.name = "Trunk";
        trunk.transform.SetParent(root.transform, false);
        trunk.transform.localScale = pine ? new Vector3(0.38f, 1.45f, 0.38f) : new Vector3(0.44f, 1.2f, 0.44f);
        trunk.transform.localPosition = pine ? new Vector3(0f, 1.45f, 0f) : new Vector3(0f, 1.2f, 0f);
        trunk.GetComponent<MeshRenderer>().sharedMaterial = trunkMat;
        UnityEngine.Object.DestroyImmediate(trunk.GetComponent<Collider>());

        if (pine)
        {
            Mesh coneMesh = CreateConeMesh("PineCanopy", 1f, 1f, 10);
            AssetDatabase.CreateAsset(coneMesh, OutputFolder + "/" + name + "_Cone.asset");
            CreateConeTier(root.transform, "Canopy1", coneMesh, leafMat, new Vector3(0f, 2.2f, 0f), new Vector3(1.55f, 2.1f, 1.55f));
            CreateConeTier(root.transform, "Canopy2", coneMesh, leafMat, new Vector3(0f, 3.55f, 0f), new Vector3(1.25f, 1.9f, 1.25f));
            CreateConeTier(root.transform, "Canopy3", coneMesh, leafMat, new Vector3(0f, 4.75f, 0f), new Vector3(0.95f, 1.6f, 0.95f));
        }
        else
        {
            CreateSphereCanopy(root.transform, "Canopy1", leafMat, new Vector3(0f, 3.6f, 0f), new Vector3(2.6f, 2.2f, 2.6f));
            CreateSphereCanopy(root.transform, "Canopy2", leafMat2 ?? leafMat, new Vector3(1.2f, 3.2f, 0.4f), new Vector3(1.8f, 1.6f, 1.8f));
            CreateSphereCanopy(root.transform, "Canopy3", leafMat2 ?? leafMat, new Vector3(-1.1f, 3.3f, -0.5f), new Vector3(1.9f, 1.7f, 1.9f));
            CreateSphereCanopy(root.transform, "Canopy4", leafMat, new Vector3(0f, 4.5f, -0.2f), new Vector3(1.7f, 1.5f, 1.7f));
        }

        var col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.6f, 0f);
        col.height = 3.2f;
        col.radius = 0.38f;

        string path = OutputFolder + "/" + name + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static void CreateConeTier(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static void CreateSphereCanopy(Transform parent, string name, Material mat, Vector3 pos, Vector3 scale)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = name;
        sphere.transform.SetParent(parent, false);
        sphere.transform.localPosition = pos;
        sphere.transform.localScale = scale;
        sphere.GetComponent<MeshRenderer>().sharedMaterial = mat;
        UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
    }

    private static Mesh CreateConeMesh(string name, float radius, float height, int segments)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        verts.Add(new Vector3(0f, height, 0f)); // apex
        uvs.Add(new Vector2(0.5f, 1f));
        for (int i = 0; i <= segments; i++)
        {
            float a = (Mathf.PI * 2f * i) / segments;
            float x = Mathf.Cos(a) * radius;
            float z = Mathf.Sin(a) * radius;
            verts.Add(new Vector3(x, 0f, z));
            uvs.Add(new Vector2((float)i / segments, 0f));
            if (i < segments)
            {
                tris.Add(0); tris.Add(i + 2); tris.Add(i + 1);
            }
        }
        // base cap
        int baseCenter = verts.Count;
        verts.Add(Vector3.zero);
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < segments; i++)
        {
            int a1 = 1 + i;
            int a2 = 2 + i;
            tris.Add(baseCenter); tris.Add(a1); tris.Add(a2);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static GameObject[] LoadRockPrefabs()
    {
        var list = new List<GameObject>();
        for (int i = 1; i <= 12; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ImportingAssets/Terrain&GrassPack/Prefabs/Rocks/Rock_{i}.prefab");
            if (prefab != null) list.Add(prefab);
        }
        for (int i = 1; i <= 5; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ImportingAssets/Terrain&GrassPack/Prefabs/Rocks_Small/Rock_Small_{i}.prefab");
            if (prefab != null) list.Add(prefab);
        }
        return list.ToArray();
    }

    private static void ScatterTrees(Terrain terrain, GameObject pinePrefab, GameObject oakPrefab, Transform parent, float[] heights)
    {
        System.Random rng = new System.Random(1337);
        int placed = 0;
        int failures = 0;
        while (placed < 600 && failures < 12000)
        {
            failures++;
            float x = 65f + (float)rng.NextDouble() * 410f;
            float z = 80f + (float)rng.NextDouble() * 560f;
            if (!CanPlaceTree(x, z, heights)) continue;

            bool pine = rng.NextDouble() < 0.62;
            GameObject prefab = pine ? pinePrefab : oakPrefab;
            if (prefab == null) continue;
            float scale = 0.78f + (float)rng.NextDouble() * 0.55f;
            PlacePrefab(prefab, new Vector3(x, 0f, z), scale, (float)rng.NextDouble() * 360f, parent, terrain);
            placed++;
        }

        // Редкие деревья внутри Священной Рощи (по краям поляны)
        int grovePlaced = 0;
        failures = 0;
        while (grovePlaced < 26 && failures < 2000)
        {
            failures++;
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float radius = 48f + (float)rng.NextDouble() * 30f;
            float x = PGrove.x + Mathf.Cos(angle) * radius;
            float z = PGrove.y + Mathf.Sin(angle) * radius;
            if (DistToSegment(x, z, PGrove.x, PGrove.y, PGates.x, PGates.y) < 10f) continue;
            if (Dist(x, z, PAltar.x, PAltar.y) < 16f) continue;
            if (Dist(x, z, PGates.x, PGates.y) < 18f) continue;
            bool pine = rng.NextDouble() < 0.45;
            PlacePrefab(pine ? pinePrefab : oakPrefab, new Vector3(x, 0f, z), 0.7f + (float)rng.NextDouble() * 0.45f, (float)rng.NextDouble() * 360f, parent, terrain);
            grovePlaced++;
        }

        // Немного деревьев у полей/деревни
        int sparePlaced = 0;
        failures = 0;
        while (sparePlaced < 22 && failures < 2000)
        {
            failures++;
            float x = 700f + (float)rng.NextDouble() * 260f;
            float z = 330f + (float)rng.NextDouble() * 500f;
            if (Dist(x, z, PVillage.x, PVillage.y) < 65f) continue;
            if (EllipseMask(x, z, PField.x, PField.y, 105f, 140f) > 0.25f) continue;
            if (Mathf.Abs(x - RiverX(z)) < 48f) continue;
            if (terrain.SampleHeight(new Vector3(x, 0f, z)) > 35f) continue;
            PlacePrefab(rng.NextDouble() < 0.5 ? pinePrefab : oakPrefab, new Vector3(x, 0f, z), 0.75f + (float)rng.NextDouble() * 0.4f, (float)rng.NextDouble() * 360f, parent, terrain);
            sparePlaced++;
        }
    }

    private static bool CanPlaceTree(float x, float z, float[] heights)
    {
        if (Dist(x, z, PStart.x, PStart.y) < 56f) return false;
        if (Dist(x, z, PHealer.x, PHealer.y) < 54f) return false;
        if (Dist(x, z, PGrove.x, PGrove.y) < 130f) return false;
        if (RoadDistance(new Vector2(x, z)) < 11f) return false;
        float sx = (x - PSwamp.x) / 185f;
        float sz = (z - PSwamp.y) / 175f;
        if (Mathf.Sqrt(sx * sx + sz * sz) < 1.12f) return false;
        if (Mathf.Abs(x - RiverX(z)) < 55f) return false;
        if (Dist(x, z, PAltar.x, PAltar.y) < 40f) return false;
        float h = SampleHeight(heights, x, z);
        if (h > 42f) return false;
        float hL = SampleHeight(heights, x - 4f, z);
        float hR = SampleHeight(heights, x + 4f, z);
        float hD = SampleHeight(heights, x, z - 4f);
        float hU = SampleHeight(heights, x, z + 4f);
        float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 8f;
        return slope < 0.65f;
    }

    private static void ScatterBushes(Terrain terrain, GameObject bushPrefab, Transform parent)
    {
        if (bushPrefab == null) return;
        System.Random rng = new System.Random(4242);
        int placed = 0;
        int failures = 0;
        while (placed < 220 && failures < 6000)
        {
            failures++;
            float x = 55f + (float)rng.NextDouble() * 530f;
            float z = 70f + (float)rng.NextDouble() * 760f;
            if (Dist(x, z, PStart.x, PStart.y) < 34f) continue;
            if (Dist(x, z, PHealer.x, PHealer.y) < 28f) continue;
            if (DistToSegment(x, z, PGrove.x, PGrove.y, PGates.x, PGates.y) < 8f) continue;
            if (Dist(x, z, PGates.x, PGates.y) < 18f) continue;
            if (RoadDistance(new Vector2(x, z)) < 7f) continue;
            if (Mathf.Abs(x - RiverX(z)) < 30f) continue;
            float sx = (x - PSwamp.x) / 185f;
            float sz = (z - PSwamp.y) / 175f;
            if (Mathf.Sqrt(sx * sx + sz * sz) < 1.05f) continue;
            if (terrain.SampleHeight(new Vector3(x, 0f, z)) > 38f) continue;
            PlacePrefab(bushPrefab, new Vector3(x, 0f, z), 0.7f + (float)rng.NextDouble() * 0.8f, (float)rng.NextDouble() * 360f, parent, terrain);
            placed++;
        }
    }

    private static void ScatterRocks(Terrain terrain, GameObject[] rockPrefabs, Transform parent)
    {
        if (rockPrefabs == null || rockPrefabs.Length == 0) return;
        System.Random rng = new System.Random(9001);
        int placed = 0;
        int failures = 0;
        while (placed < 120 && failures < 4000)
        {
            failures++;
            int zone = rng.Next(5);
            float x, z;
            if (zone == 0)
            {
                // Скальное кольцо Рощи
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 84f + (float)rng.NextDouble() * 40f;
                x = PGrove.x + Mathf.Cos(angle) * radius;
                z = PGrove.y + Mathf.Sin(angle) * radius;
                if (DistToSegment(x, z, PGrove.x, PGrove.y, PGates.x, PGates.y) < 13f) continue;
            }
            else if (zone == 1)
            {
                // Горные склоны по краям
                float side = (float)rng.NextDouble() * 4f;
                if (side < 1f) { x = 25f + (float)rng.NextDouble() * 120f; z = (float)rng.NextDouble() * 1000f; }
                else if (side < 2f) { x = 855f + (float)rng.NextDouble() * 125f; z = (float)rng.NextDouble() * 1000f; }
                else if (side < 3f) { x = (float)rng.NextDouble() * 1000f; z = 855f + (float)rng.NextDouble() * 125f; }
                else { x = (float)rng.NextDouble() * 1000f; z = 25f + (float)rng.NextDouble() * 120f; }
            }
            else if (zone == 2)
            {
                // Холмы на юге
                x = 380f + (float)rng.NextDouble() * 280f;
                z = 40f + (float)rng.NextDouble() * 300f;
            }
            else if (zone == 3)
            {
                // Каменистая стартовая поляна
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 12f + (float)rng.NextDouble() * 45f;
                x = PStart.x + Mathf.Cos(angle) * radius;
                z = PStart.y + Mathf.Sin(angle) * radius;
            }
            else
            {
                // Берег реки / опушки
                z = 120f + (float)rng.NextDouble() * 760f;
                x = RiverX(z) + ((rng.NextDouble() < 0.5) ? -1f : 1f) * (34f + (float)rng.NextDouble() * 15f);
            }
            if (x < 8f || x > 992f || z < 8f || z > 992f) continue;
            if (RoadDistance(new Vector2(x, z)) < 4.5f) continue;
            if (Dist(x, z, PStart.x, PStart.y) < 12f) continue;
            if (Dist(x, z, PHealer.x, PHealer.y) < 14f) continue;
            if (Dist(x, z, PVillage.x, PVillage.y) < 55f) continue;

            bool startZone = zone == 3;
            if (startZone && Dist(x, z, PStart.x, PStart.y) < 24f) continue;
            bool small = startZone || rng.NextDouble() < 0.45;
            GameObject prefab = small && rockPrefabs.Length > 12
                ? rockPrefabs[12 + rng.Next(0, rockPrefabs.Length - 12)]
                : rockPrefabs[rng.Next(0, 12)];
            float scale = startZone
                ? 0.45f + (float)rng.NextDouble() * 0.65f
                : (small ? 0.8f + (float)rng.NextDouble() * 1.2f : 0.45f + (float)rng.NextDouble() * 0.85f);
            PlacePrefab(prefab, new Vector3(x, 0f, z), scale, (float)rng.NextDouble() * 360f, parent, terrain, true);
            placed++;
        }
    }

    private static void PlacePrefab(GameObject prefab, Vector3 pos, float scale, float yaw, Transform parent, Terrain terrain, bool alignBottom = false)
    {
        if (prefab == null) return;
        GameObject go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (go == null) return;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        float terrainY = terrain.SampleHeight(pos) + terrain.transform.position.y;
        if (alignBottom)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers != null && renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                go.transform.position = new Vector3(pos.x, pos.y + terrainY - b.min.y - 0.15f, pos.z);
                return;
            }
        }
        go.transform.position = new Vector3(pos.x, terrainY, pos.z);
    }

    // ============================================================
    // Structures
    // ============================================================

    private static void BuildHouse(Transform parent, string name, Vector2 pos, float yaw, float scale, Material wallMat, Material woodMat, Material roofMat, Material stoneMat, Terrain terrain = null)
    {
        float y = 0f;
        if (terrain == null) terrain = _currentTerrain ?? FindTerrainInScene();
        if (terrain != null) y = terrain.SampleHeight(new Vector3(pos.x, 0f, pos.y)) + terrain.transform.position.y;
        GameObject root = new GameObject(name);
        SceneManager.MoveGameObjectToScene(root, SceneManager.GetActiveScene());
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(pos.x, y, pos.y);
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        root.transform.localScale = Vector3.one * scale;

        CreateBox(root.transform, "Foundation", new Vector3(0f, 0.15f, 0f), new Vector3(4.9f, 0.3f, 4.6f), stoneMat);
        CreateBox(root.transform, "Walls", new Vector3(0f, 1.55f, 0f), new Vector3(4.4f, 2.8f, 4.0f), wallMat);
        CreateBox(root.transform, "Door", new Vector3(0f, 1.0f, 2.02f), new Vector3(0.95f, 1.85f, 0.14f), woodMat);
        CreateBox(root.transform, "BeamFront", new Vector3(0f, 2.92f, 2.02f), new Vector3(4.7f, 0.25f, 0.28f), woodMat);
        CreateBox(root.transform, "BeamBack", new Vector3(0f, 2.92f, -2.02f), new Vector3(4.7f, 0.25f, 0.28f), woodMat);
        // Двускатная крыша из двух наклонных плит
        CreateBox(root.transform, "RoofLeft", new Vector3(0f, 3.85f, -1.17f), new Vector3(5.1f, 0.2f, 2.65f), roofMat, Quaternion.Euler(34f, 0f, 0f));
        CreateBox(root.transform, "RoofRight", new Vector3(0f, 3.85f, 1.17f), new Vector3(5.1f, 0.2f, 2.65f), roofMat, Quaternion.Euler(-34f, 0f, 0f));
        CreateBox(root.transform, "Chimney", new Vector3(1.35f, 4.55f, -0.8f), new Vector3(0.55f, 1.4f, 0.55f), stoneMat);
    }

    private static void BuildBridge(Terrain terrain, Transform parent, Material woodMat)
    {
        float bridgeX = RiverX(500f);
        float z = 500f;
        float westY = terrain.SampleHeight(new Vector3(bridgeX - 42f, 0f, z)) + terrain.transform.position.y;
        float eastY = terrain.SampleHeight(new Vector3(bridgeX + 42f, 0f, z)) + terrain.transform.position.y;
        float deckY = Mathf.Max(westY, eastY) + 0.25f;
        GameObject root = new GameObject("Bridge_River");
        SceneManager.MoveGameObjectToScene(root, SceneManager.GetActiveScene());
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(bridgeX, deckY, z);

        CreateBox(root.transform, "Deck", new Vector3(0f, 0f, 0f), new Vector3(86f, 0.35f, 7.4f), woodMat);
        CreateBox(root.transform, "RailNorth", new Vector3(0f, 1.05f, 3.55f), new Vector3(86f, 0.16f, 0.16f), woodMat);
        CreateBox(root.transform, "RailSouth", new Vector3(0f, 1.05f, -3.55f), new Vector3(86f, 0.16f, 0.16f), woodMat);
        for (int i = -5; i <= 5; i++)
        {
            float x = i * 8f;
            CreateBox(root.transform, "PostN_" + i, new Vector3(x, 0.55f, 3.55f), new Vector3(0.2f, 1.2f, 0.2f), woodMat);
            CreateBox(root.transform, "PostS_" + i, new Vector3(x, 0.55f, -3.55f), new Vector3(0.2f, 1.2f, 0.2f), woodMat);
        }
        // Пара заездов-пандусов к берегам
        CreateBox(root.transform, "RampWest", new Vector3(-44f, -0.25f, 0f), new Vector3(5f, 0.3f, 7.4f), woodMat);
        CreateBox(root.transform, "RampEast", new Vector3(44f, -0.25f, 0f), new Vector3(5f, 0.3f, 7.4f), woodMat);
    }

    private static void BuildGates(Terrain terrain, Transform parent, Material stoneMat)
    {
        float y = terrain.SampleHeight(new Vector3(PGates.x, 0f, PGates.y)) + terrain.transform.position.y;
        Vector2 dir = (PGates - PGrove).normalized;
        float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        GameObject root = new GameObject("SacredGrove_Gates");
        SceneManager.MoveGameObjectToScene(root, SceneManager.GetActiveScene());
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(PGates.x, y, PGates.y);
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        // Врата поперёк ущелья: локальная X — поперёк прохода
        CreateBox(root.transform, "PillarLeft", new Vector3(-3.2f, 3.2f, 0f), new Vector3(2.0f, 6.4f, 2.0f), stoneMat);
        CreateBox(root.transform, "PillarRight", new Vector3(3.2f, 3.2f, 0f), new Vector3(2.0f, 6.4f, 2.0f), stoneMat);
        CreateBox(root.transform, "Lintel", new Vector3(0f, 6.8f, 0f), new Vector3(8.8f, 1.2f, 2.0f), stoneMat);
        CreateBox(root.transform, "GateLeafLeft", new Vector3(-1.5f, 2.2f, 0f), new Vector3(2.6f, 4.2f, 0.25f), stoneMat);
        CreateBox(root.transform, "GateLeafRight", new Vector3(1.5f, 2.2f, 0f), new Vector3(2.6f, 4.2f, 0.25f), stoneMat);
    }

    private static void BuildIdol(Terrain terrain, Transform parent, Material stoneMat)
    {
        float y = terrain.SampleHeight(new Vector3(PIdol.x, 0f, PIdol.y)) + terrain.transform.position.y;
        GameObject root = new GameObject("Idol_Ushkong");
        SceneManager.MoveGameObjectToScene(root, SceneManager.GetActiveScene());
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(PIdol.x, y, PIdol.y);
        CreatePrimitive(root.transform, PrimitiveType.Cylinder, "Pedestal", new Vector3(0f, 0.8f, 0f), new Vector3(2.2f, 0.8f, 2.2f), stoneMat);
        CreateBox(root.transform, "Torso", new Vector3(0f, 2.9f, 0f), new Vector3(1.7f, 3.4f, 1.5f), stoneMat);
        CreatePrimitive(root.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 5.25f, 0f), new Vector3(1.4f, 1.6f, 1.4f), stoneMat);
        CreateBox(root.transform, "HornLeft", new Vector3(-0.85f, 6.15f, 0f), new Vector3(0.28f, 1.4f, 0.28f), stoneMat, Quaternion.Euler(0f, 0f, 25f));
        CreateBox(root.transform, "HornRight", new Vector3(0.85f, 6.15f, 0f), new Vector3(0.28f, 1.4f, 0.28f), stoneMat, Quaternion.Euler(0f, 0f, -25f));
    }

    private static void BuildAltar(Terrain terrain, Transform parent, Material stoneMat)
    {
        float y = terrain.SampleHeight(new Vector3(PAltar.x, 0f, PAltar.y)) + terrain.transform.position.y;
        GameObject root = new GameObject("SacredGrove_Altar");
        SceneManager.MoveGameObjectToScene(root, SceneManager.GetActiveScene());
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(PAltar.x, y, PAltar.y);
        CreateBox(root.transform, "Base", new Vector3(0f, 0.45f, 0f), new Vector3(2.6f, 0.9f, 1.5f), stoneMat);
        CreateBox(root.transform, "Top", new Vector3(0f, 1.05f, 0f), new Vector3(2.1f, 0.3f, 1.15f), stoneMat);
        CreateBox(root.transform, "PillarLeft", new Vector3(-1.5f, 1.5f, 0f), new Vector3(0.45f, 3.0f, 0.45f), stoneMat);
        CreateBox(root.transform, "PillarRight", new Vector3(1.5f, 1.5f, 0f), new Vector3(0.45f, 3.0f, 0.45f), stoneMat);
    }

    private static void BuildCamp(Terrain terrain, Transform parent, Material woodMat, Material stoneMat, Material fireMat)
    {
        Vector2 p = new Vector2(368f, 576f);
        float y = terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
        GameObject root = new GameObject("GnidaCamp");
        SceneManager.MoveGameObjectToScene(root, SceneManager.GetActiveScene());
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(p.x, y, p.y);
        CreatePrimitive(root.transform, PrimitiveType.Cylinder, "FireRing", new Vector3(0f, 0.15f, 0f), new Vector3(1.3f, 0.1f, 1.3f), stoneMat);
        CreateBox(root.transform, "Log1", new Vector3(0f, 0.35f, 0f), new Vector3(1.2f, 0.18f, 0.18f), woodMat, Quaternion.Euler(0f, 20f, 15f));
        CreateBox(root.transform, "Log2", new Vector3(0f, 0.42f, 0f), new Vector3(1.2f, 0.18f, 0.18f), woodMat, Quaternion.Euler(0f, 70f, -15f));
        CreatePrimitive(root.transform, PrimitiveType.Sphere, "FireGlow", new Vector3(0f, 0.65f, 0f), new Vector3(0.45f, 0.7f, 0.45f), fireMat);
        CreateBox(root.transform, "Tent", new Vector3(2.6f, 1.2f, 0f), new Vector3(2.6f, 2.4f, 2.8f), woodMat, Quaternion.Euler(0f, 0f, 0f));
    }

    private static void CreatePoi(Transform parent, string name, Vector2 pos, Terrain terrain)
    {
        float y = terrain.SampleHeight(new Vector3(pos.x, 0f, pos.y)) + terrain.transform.position.y;
        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, y + 0.5f, pos.y);
    }

    private static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, Quaternion? localRot = null)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot ?? Quaternion.identity;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject CreatePrimitive(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // ============================================================
    // Player + camera
    // ============================================================

    private static GameObject BuildPlayer(Terrain terrain, Scene scene)
    {
        var player = new GameObject("Player");
        SceneManager.MoveGameObjectToScene(player, scene);
        player.layer = 8;
        float startY = terrain.SampleHeight(new Vector3(PStart.x, 0f, PStart.y)) + terrain.transform.position.y;
        player.transform.position = new Vector3(PStart.x, startY + 0.5f, PStart.y);
        player.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

        var stats = player.AddComponent<PlayerStats>();
        var stamina = player.AddComponent<PlayerStamina>();
        var health = player.AddComponent<PlayerHealth>();
        var rb = player.AddComponent<Rigidbody>();
        rb.mass = 1f;
        rb.linearDamping = 0f;
        rb.angularDamping = 0.05f;
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        var capsule = player.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 1f, 0f);
        capsule.height = 1.8f;
        capsule.radius = 0.35f;
        capsule.direction = 1;

        GameObject groundCheck = new GameObject("GroundCheck");
        groundCheck.transform.SetParent(player.transform, false);
        groundCheck.transform.localPosition = new Vector3(0f, 0.12f, 0f);

        GameObject cameraTarget = new GameObject("CameraTarget");
        cameraTarget.transform.SetParent(player.transform, false);
        cameraTarget.transform.localPosition = new Vector3(0f, 1.66f, 0f);

        GameObject humanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ImportingAssets/Blink/Art/Characters/Stylized/Humans/Prefabs_Humans/HumanMale_Character_Free.prefab");
        GameObject model = null;
        if (humanPrefab != null)
        {
            model = PrefabUtility.InstantiatePrefab(humanPrefab) as GameObject;
            if (model != null)
            {
                SceneManager.MoveGameObjectToScene(model, scene);
                model.name = "HumanMale_Character_Free";
                model.transform.SetParent(player.transform, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
            }
        }

        var animator = model != null ? model.AddComponent<PlayerAnimator>() : null;
        var controller = player.AddComponent<PlayerController>();

        foreach (var col in player.GetComponents<Collider>())
            col.gameObject.layer = 8;

        var controllerSo = new SerializedObject(controller);
        controllerSo.FindProperty("stats").objectReferenceValue = stats;
        controllerSo.FindProperty("stamina").objectReferenceValue = stamina;
        controllerSo.FindProperty("health").objectReferenceValue = health;
        controllerSo.FindProperty("groundLayer").intValue = 1;
        controllerSo.FindProperty("groundCheckPoint").objectReferenceValue = groundCheck.transform;
        if (animator != null) controllerSo.FindProperty("playerAnimator").objectReferenceValue = animator;
        controllerSo.ApplyModifiedPropertiesWithoutUndo();

        if (animator != null)
        {
            var animSo = new SerializedObject(animator);
            animSo.FindProperty("rb").objectReferenceValue = rb;
            animSo.FindProperty("controller").objectReferenceValue = controller;
            animSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(player);
        return player;
    }

    private static void CloneCameraRig(Terrain terrain, Scene testCore, Scene scene, GameObject player)
    {
        GameObject srcCamera = null;
        GameObject srcCine = null;
        foreach (var root in testCore.GetRootGameObjects())
        {
            if (root.name == "Main Camera") srcCamera = root;
            if (root.name == "CinemachineCamera") srcCine = root;
        }
        if (srcCamera == null || srcCine == null)
            return;

        Vector3 startPos = player.transform.position;
        GameObject camClone = UnityEngine.Object.Instantiate(srcCamera);
        camClone.name = "Main Camera";
        SceneManager.MoveGameObjectToScene(camClone, scene);
        camClone.transform.position = new Vector3(startPos.x, startPos.y + 3f, startPos.z - 5f);
        var cam = camClone.GetComponent<Camera>();
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.72f, 0.86f);
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 2500f;
        }

        GameObject cineClone = UnityEngine.Object.Instantiate(srcCine);
        cineClone.name = "CinemachineCamera";
        SceneManager.MoveGameObjectToScene(cineClone, scene);
        Transform target = player.transform.Find("CameraTarget");
        if (target != null)
        {
            SetCinemachineTarget(cineClone, target);
        }
        cineClone.transform.position = new Vector3(startPos.x, startPos.y + 3f, startPos.z - 5f);

        var controller = player.GetComponent<PlayerController>();
        if (controller != null && camClone != null)
        {
            var so = new SerializedObject(controller);
            so.FindProperty("cameraTransform").objectReferenceValue = camClone.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void SetCinemachineTarget(GameObject cineObject, Transform target)
    {
        Type ccType = Type.GetType("Unity.Cinemachine.CinemachineCamera, Unity.Cinemachine");
        if (ccType == null) return;
        Component cc = cineObject.GetComponent(ccType);
        if (cc == null) return;

        foreach (string propName in new[] { "Follow", "LookAt" })
        {
            PropertyInfo pi = ccType.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
            if (pi != null && pi.CanWrite)
            {
                pi.SetValue(cc, target, null);
            }
            else
            {
                var so = new SerializedObject(cc);
                SerializedProperty sp = so.FindProperty(propName) ?? so.FindProperty("m_" + propName);
                if (sp != null)
                {
                    sp.objectReferenceValue = target;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }
    }

    // ============================================================
    // Helpers
    // ============================================================

    private static Terrain FindTerrainInScene()
    {
        Terrain t = Terrain.activeTerrain;
        if (t != null) return t;
        foreach (var terrain in UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
            return terrain;
        return null;
    }

    private static GameObject CreateChild(Transform parent, string name)
    {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
        go.transform.SetParent(parent, false);
        return go;
    }

    private static float RiverX(float z)
    {
        return 700f + 35f * Mathf.Sin((z - 100f) * 0.008f) + 12f * Mathf.Sin(z * 0.025f);
    }

    private static float Dist(float x, float z, float ax, float az)
    {
        float dx = x - ax;
        float dz = z - az;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static float DistToSegment(float x, float z, float ax, float az, float bx, float bz)
    {
        float abx = bx - ax;
        float abz = bz - az;
        float lenSq = abx * abx + abz * abz;
        if (lenSq <= 0.0001f) return Dist(x, z, ax, az);
        float t = Mathf.Clamp01(((x - ax) * abx + (z - az) * abz) / lenSq);
        return Dist(x, z, ax + abx * t, az + abz * t);
    }

    private static float RoadDistance(Vector2 p)
    {
        float min = float.MaxValue;
        foreach (var road in Roads)
        {
            for (int s = 0; s < road.Points.Length - 1; s++)
            {
                Vector2 a = road.Points[s];
                Vector2 b = road.Points[s + 1];
                float d = DistToSegment(p.x, p.y, a.x, a.y, b.x, b.y);
                if (d < min) min = d;
            }
        }
        return min;
    }

    private static float RoadWeight(float x, float z)
    {
        float best = 0f;
        foreach (var road in Roads)
        {
            float maxDist = road.HalfWidth + road.Shoulder;
            for (int s = 0; s < road.Points.Length - 1; s++)
            {
                Vector2 a = road.Points[s];
                Vector2 b = road.Points[s + 1];
                float d = DistToSegment(x, z, a.x, a.y, b.x, b.y);
                if (d > maxDist) continue;
                float w = 1f - Smooth(road.HalfWidth * 0.8f, road.HalfWidth * 1.45f, d);
                if (w > best) best = w;
            }
        }
        return Mathf.Clamp01(best);
    }

    private static float EllipseMask(float x, float z, float cx, float cz, float rx, float rz)
    {
        float dx = (x - cx) / rx;
        float dz = (z - cz) / rz;
        float r = Mathf.Sqrt(dx * dx + dz * dz);
        return 1f - Smooth(0.72f, 1.05f, r);
    }

    private static float Smooth(float edge0, float edge1, float x)
    {
        if (Mathf.Approximately(edge0, edge1)) return x < edge0 ? 0f : 1f;
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static float Fbm(float x, float z, int octaves)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Mathf.PerlinNoise(x, z) * amp;
            norm += amp;
            x *= 2.03f;
            z *= 2.03f;
            amp *= 0.5f;
        }
        return sum / Mathf.Max(0.0001f, norm);
    }

    private static float Ridged(float x, float z)
    {
        float n = Mathf.PerlinNoise(x, z);
        return 1f - Mathf.Abs(n * 2f - 1f);
    }

    private static float SampleHeight(float[] heights, float x, float z)
    {
        int n = HeightRes;
        float fx = Mathf.Clamp((x / WorldSize) * (n - 1), 0f, n - 1.001f);
        float fz = Mathf.Clamp((z / WorldSize) * (n - 1), 0f, n - 1.001f);
        int ix = Mathf.FloorToInt(fx);
        int iz = Mathf.FloorToInt(fz);
        float tx = fx - ix;
        float tz = fz - iz;
        float h00 = heights[iz * n + ix];
        float h10 = heights[iz * n + ix + 1];
        float h01 = heights[(iz + 1) * n + ix];
        float h11 = heights[(iz + 1) * n + ix + 1];
        float a = Mathf.Lerp(h00, h10, tx);
        float b = Mathf.Lerp(h01, h11, tx);
        return Mathf.Lerp(a, b, tz);
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        string name = Path.GetFileName(folder);
        if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static Material CreateLitMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader) { name = name };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        AssetDatabase.CreateAsset(mat, OutputFolder + "/" + name + ".mat");
        return mat;
    }

    private static TerrainLayer CreateTerrainLayer(string name, string texturePath, Vector2 tileSize, Color? remapMax = null)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (tex == null) Debug.LogWarning("[TestIslandTerrainBuilder] Текстура не найдена: " + texturePath);
        var layer = new TerrainLayer { name = name, diffuseTexture = tex, tileSize = tileSize, tileOffset = Vector2.zero };
        if (remapMax.HasValue)
        {
            Color c = remapMax.Value;
            layer.diffuseRemapMax = new Vector4(c.r, c.g, c.b, c.a);
        }
        AssetDatabase.CreateAsset(layer, OutputFolder + "/" + name + ".terrainlayer");
        return layer;
    }
}
