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
/// Генератор тестовой сцены ландшафта «Тестовый остров» (700 × 700 м).
/// Создаёт новую сцену и ассеты в Assets/Generated/TestIsland, не изменяя существующие сцены.
/// </summary>
public static class TestIslandTerrainBuilder
{
    public const string ScenePath = "Assets/Scenes/TestIsland_Terrain.unity";
    public const string OutputFolder = "Assets/Generated/TestIsland";
    private const string VegetationWindShaderName = "TestIsland/VegetationWind";
    public const string TestCoreScenePath = "Assets/Scenes/TestScene/TestCore.unity";

    public const float DesignSize = 700f;
    public const float TerrainWorldSize = 550f;
    public const float WorldScale = TerrainWorldSize / DesignSize;
    private const float WorldSize = DesignSize;
    private const float TerrainHeight = 120f;
    private const int HeightRes = 1025;
    private const int AlphaRes = 512;
    private const int DetailRes = 512;
    private const float RiverWaterY = 7.0f;
    private const float SwampWaterY = 7.15f;
    private const float BedHalf = 10f;
    private const float BankOuter = 30f;
    private const float BridgeZ = 350f;
    private const float PlateauHeight = 46.5f;
    private const float FieldRx = 88f;
    private const float FieldRz = 112f;
    private const float SwampRx = 134f;
    private const float SwampRz = 126f;

    private static readonly Vector2 PStart = new Vector2(119f, 133f);
    private static readonly Vector2 PHealer = new Vector2(245f, 294f);
    private static readonly Vector2 PGrove = new Vector2(196f, 490f);
    private static readonly Vector2 PGates = new Vector2(239f, 421f);
    private static readonly Vector2 PAltar = new Vector2(179f, 517f);
    private static readonly Vector2 PSwamp = new Vector2(371f, 483f);
    private static readonly Vector2 PIdol = new Vector2(371f, 483f);
    private static readonly Vector2 PVillage = new Vector2(595f, 315f);
    private static readonly Vector2 PField = new Vector2(595f, 483f);
    private static readonly Vector2 PCamp = new Vector2(258f, 403f);
    private static readonly Vector2 PTomb = new Vector2(120f, 232f);
    private static readonly Vector2 PForestPoi = new Vector2(161f, 252f);

    private class HummockDef
    {
        public Vector2 Pos;
        public float Radius;
        public float Height;
    }

    private class WalkwayDef
    {
        public Vector2 A;
        public Vector2 B;
        public float Width;
    }

    private static readonly HummockDef[] SwampHummocks =
    {
        new HummockDef { Pos = new Vector2(371f, 483f), Radius = 13f, Height = 9.25f }, // остров Идола
        new HummockDef { Pos = new Vector2(324f, 466f), Radius = 10f, Height = 9.6f },
        new HummockDef { Pos = new Vector2(407f, 452f), Radius = 10f, Height = 9.4f },
        new HummockDef { Pos = new Vector2(342f, 531f), Radius = 11f, Height = 9.8f },
        new HummockDef { Pos = new Vector2(414f, 519f), Radius = 10f, Height = 9.5f },
        new HummockDef { Pos = new Vector2(396f, 489f), Radius = 8f, Height = 9.0f },
        // кочки-площадки у деревянных настилов
        new HummockDef { Pos = new Vector2(333f, 486f), Radius = 7f, Height = 8.9f },
        new HummockDef { Pos = new Vector2(351f, 496f), Radius = 7f, Height = 8.9f },
        new HummockDef { Pos = new Vector2(398f, 461f), Radius = 7f, Height = 8.9f },
        new HummockDef { Pos = new Vector2(386f, 473f), Radius = 6f, Height = 8.8f },
        new HummockDef { Pos = new Vector2(372f, 527f), Radius = 7f, Height = 8.9f },
        new HummockDef { Pos = new Vector2(391f, 515f), Radius = 7f, Height = 8.9f },
        // дополнительные кочки
        new HummockDef { Pos = new Vector2(302f, 500f), Radius = 9f, Height = 9.2f },
        new HummockDef { Pos = new Vector2(430f, 505f), Radius = 9f, Height = 9.1f },
        new HummockDef { Pos = new Vector2(350f, 447f), Radius = 8f, Height = 9.0f },
        new HummockDef { Pos = new Vector2(446f, 470f), Radius = 8f, Height = 8.8f },
        new HummockDef { Pos = new Vector2(300f, 452f), Radius = 8f, Height = 9.0f }
    };

    private static readonly WalkwayDef[] SwampWalkways =
    {
        new WalkwayDef { A = new Vector2(333f, 486f), B = new Vector2(351f, 496f), Width = 1.7f },
        new WalkwayDef { A = new Vector2(398f, 461f), B = new Vector2(386f, 473f), Width = 1.7f },
        new WalkwayDef { A = new Vector2(372f, 527f), B = new Vector2(391f, 515f), Width = 1.7f }
    };

    private static float[] _serpCum;
    private static float _serpLen;

    private static readonly Vector2[] GroveLine =
    {
        PGates, new Vector2(224f, 447f), new Vector2(210f, 470f), PGrove,
        new Vector2(187f, 503f), PAltar, new Vector2(172f, 545f),
        new Vector2(165f, 580f), new Vector2(159f, 620f), new Vector2(153f, 668f)
    };

    private static readonly float[] GroveCum = BuildCumulativeLengths(GroveLine);
    private static readonly float GroveLength = GroveCum[GroveCum.Length - 1];

    private const string NatureFolder = "Assets/ImportingAssets/InnerverseInteractive/Ultimate Nature \u2013 Starter/Environment/";
    private const string PolytopeNature = "Assets/ImportingAssets/Polytope Studio/Lowpoly_Environments";
    private const string PolytopeVillage = "Assets/ImportingAssets/Polytope Studio/Lowpoly_Village";
    private const string SlavicFolder = "Assets/ImportingAssets/EmaceArt/Slavic World Free/Prefabs/";

    private class RoadDef
    {
        public string Name;
        public Vector2[] Points;
        public float[] Heights;
        public float HalfWidth;
        public float Shoulder;
        // Необязательное уширение только в правую сторону (для серпантина — в сторону горы, x1.5)
        public float HalfWidthRight = -1f;
        public float ShoulderRight = -1f;
        public bool FadeOutEnd;
        public float FadeStart = 0.72f;
        public float[] Cum;
        public float TotalLen;
    }

    private static RoadDef[] _roads;
    private static Terrain _currentTerrain;
    private static Scene _buildScene;
    private static float[] _heightsMeters;
    private static float _bridgeXLeft;
    private static float _bridgeXRight;
    private static float _bridgeDeckY;
    private static readonly Dictionary<int, Material> _urpMaterialCache = new Dictionary<int, Material>();
    private static readonly Dictionary<int, Material> _darkMaterialCache = new Dictionary<int, Material>();
    private static int _treeCount;
    private static int _bushCount;
    private static int _rockCount;
    private static int _propCount;
    private static int _treeThicket;
    private static int _treeForest;
    private static int _treeGrove;
    private static int _treeHill;
    private static int _treeVillage;
    private static int _grassInstances;
    private static int _wheatInstances;
    private static int _treeDarkPlateau;
    private static int _treeGateScreen;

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
        _urpMaterialCache.Clear();
        _darkMaterialCache.Clear();
        EnsureFolder(OutputFolder + "/Dark");
        EnsureFolder(OutputFolder + "/Grass");

        var sb = new System.Text.StringBuilder();
        Scene previousActive = SceneManager.GetActiveScene();
        Scene testCore = SceneManager.GetSceneByPath(TestCoreScenePath);
        bool openedTestCore = false;
        if (!testCore.IsValid() || !testCore.isLoaded)
        {
            testCore = EditorSceneManager.OpenScene(TestCoreScenePath, OpenSceneMode.Additive);
            openedTestCore = true;
        }

        // Если старая сцена острова осталась открытой — закрываем её без сохранения,
        // иначе SaveScene не сможет записать файл по тому же пути.
        Scene staleScene = SceneManager.GetSceneByPath(ScenePath);
        if (staleScene.IsValid() && staleScene.isLoaded)
        {
            Scene fallback = testCore;
            if (!fallback.IsValid() || !fallback.isLoaded)
            {
                foreach (var loaded in SceneManager.GetAllScenes())
                {
                    if (loaded.IsValid() && loaded.isLoaded && loaded.handle != staleScene.handle)
                    {
                        fallback = loaded;
                        break;
                    }
                }
            }
            if (fallback.IsValid() && fallback.isLoaded) SceneManager.SetActiveScene(fallback);
            EditorSceneManager.CloseScene(staleScene, true);
            previousActive = SceneManager.GetActiveScene();
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        _buildScene = scene;

        _roads = CreateRoads();
        PrepareRoadData();

        // ---------- Materials ----------
        Material matTrunk = CreateLitMaterial("M_TreeTrunk", new Color(0.30f, 0.20f, 0.12f));
        Material matRoof = CreateLitMaterial("M_RoofPlaceholder", new Color(0.34f, 0.16f, 0.12f));
        Material matPlaster = CreateLitMaterial("M_WallPlaceholder", new Color(0.72f, 0.65f, 0.55f));
        Material matWood = CreateLitMaterial("M_WoodPlaceholder", new Color(0.36f, 0.24f, 0.14f));
        Material matWoodLight = CreateLitMaterial("M_WoodPlaceholderLight", new Color(0.50f, 0.35f, 0.21f));
        Material matStone = CreateLitMaterial("M_StonePlaceholder", new Color(0.42f, 0.42f, 0.43f));
        Material matStoneDark = CreateLitMaterial("M_StoneDark", new Color(0.30f, 0.30f, 0.32f));
        Material matFire = CreateLitMaterial("M_CampfirePlaceholder", new Color(1f, 0.45f, 0.08f));
        matFire.EnableKeyword("_EMISSION");
        matFire.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.05f) * 2f);

        // ---------- Terrain Layers ----------
        TerrainLayer layerGrass = CreateTerrainLayer("TL_Grass", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Grass_AlbedoTransparency.png", new Vector2(7f, 7f), new Color(0.78f, 0.86f, 0.70f, 1f));
        TerrainLayer layerField = CreateTerrainLayer("TL_FieldFlowers", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Grass_Flower_AlbedoTransparency.png", new Vector2(7f, 7f), new Color(0.88f, 0.90f, 0.72f, 1f));
        TerrainLayer layerForest = CreateTerrainLayer("TL_ForestFloor", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Grass_Leaves_1_AlbedoTransparency.png", new Vector2(8f, 8f), new Color(0.48f, 0.62f, 0.40f, 1f));
        TerrainLayer layerSwamp = CreateTerrainLayer("TL_SwampMud", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Mud_Leaves_1_AlbedoTransparency.png", new Vector2(7f, 7f), new Color(0.42f, 0.40f, 0.30f, 1f));
        TerrainLayer layerRoad = CreateTerrainLayer("TL_Road", "Assets/ImportingAssets/YughuesFreeGroundMaterials/Textures/T_YFGM_SoilGravel01_d.tga", new Vector2(4.5f, 4.5f));
        TerrainLayer layerRock = CreateTerrainLayer("TL_Rock", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Rockwall_AlbedoTransparency.png", new Vector2(9f, 9f));
        TerrainLayer layerSand = CreateTerrainLayer("TL_SandBank", "Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Terrain_Textures/Sand_AlbedoTransparency.png", new Vector2(5f, 5f));
        Texture2D cropTex = CreateCropTexture();
        var layerCrop = new TerrainLayer { name = "TL_CropField", diffuseTexture = cropTex, tileSize = new Vector2(7f, 7f), tileOffset = Vector2.zero };
        AssetDatabase.CreateAsset(layerCrop, OutputFolder + "/TL_CropField.terrainlayer");
        TerrainLayer[] layers = { layerGrass, layerField, layerForest, layerSwamp, layerRoad, layerRock, layerSand, layerCrop };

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
        ApplyOrganicSlopeTerracing(heightsMeters);
        AttachSerpentineRightSide(heightsMeters);
        ApplyRoadFlattening(heightsMeters);
        ApplyRiverCarve(heightsMeters);
        ApplyBridgePads(heightsMeters);
        // Финальная ровная площадка под увеличенный дом знахаря: перекрывает и дорожное сглаживание,
        // чтобы весь пятно дома (радиус ~11,5 м в мире) стояло на ровных ~14 м, а склон плавно уходил от дома.
        FlattenCircle(heightsMeters, PHealer.x, PHealer.y, 15.5f, 31f, 14.0f);
        for (int i = 0; i < heightsMeters.Length; i++)
            heightsMeters[i] = Mathf.Clamp(heightsMeters[i], 1.5f, 105f);
        _heightsMeters = heightsMeters;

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
        terrain.basemapDistance = 260f;
        terrain.drawInstanced = true;
        terrain.detailObjectDistance = 100f;
        terrain.detailObjectDensity = 0.85f;
        terrain.Flush();

        // ---------- Water ----------
        Material waterSource = AssetDatabase.LoadAssetAtPath<Material>("Assets/ImportingAssets/Terrain&GrassPack/Art/Materials/Water/WaterBasic.mat");
        Material riverWaterMat = CreateWaterVariant("M_Water_River", waterSource,
            new Color(0.20f, 0.40f, 0.44f, 0.35f), new Color(0.10f, 0.25f, 0.29f, 0.96f), 0.8f, 0.75f, new Color(0.78f, 0.86f, 0.88f, 0.14f));
        Material swampWaterMat = CreateWaterVariant("M_Water_Swamp", waterSource,
            new Color(0.15f, 0.17f, 0.06f, 0.86f), new Color(0.10f, 0.11f, 0.03f, 1.0f), 0.25f, 0.05f, new Color(0.40f, 0.42f, 0.22f, 0f));
        Mesh riverMesh = CreateRiverWaterMesh(heightsMeters);
        AssetDatabase.CreateAsset(riverMesh, OutputFolder + "/RiverWater.asset");
        CreateWaterObject("Water_River", riverMesh, riverWaterMat != null ? riverWaterMat : waterSource, scene);

        Mesh swampMesh = CreateSwampWaterMesh(heightsMeters);
        AssetDatabase.CreateAsset(swampMesh, OutputFolder + "/SwampWater.asset");
        CreateWaterObject("Water_Swamp", swampMesh, swampWaterMat != null ? swampWaterMat : waterSource, scene);

        // ---------- Environment ----------
        GameObject envRoot = new GameObject("Environment");
        SceneManager.MoveGameObjectToScene(envRoot, scene);
        GameObject treesRoot = CreateChild(envRoot.transform, "Trees");
        GameObject bushesRoot = CreateChild(envRoot.transform, "Bushes");
        GameObject rocksRoot = CreateChild(envRoot.transform, "Rocks");
        GameObject propsRoot = CreateChild(envRoot.transform, "ForestProps");
        GameObject reedsRoot = CreateChild(envRoot.transform, "Reeds");
        GameObject flowersRoot = CreateChild(envRoot.transform, "Flowers_Start");
        GameObject structuresRoot = new GameObject("Structures");
        SceneManager.MoveGameObjectToScene(structuresRoot, scene);
        GameObject housesRoot = CreateChild(structuresRoot.transform, "Houses");
        GameObject poiRoot = new GameObject("POI");
        SceneManager.MoveGameObjectToScene(poiRoot, scene);

        _treeCount = 0;
        _bushCount = 0;
        _rockCount = 0;
        _propCount = 0;
        _treeThicket = 0;
        _treeForest = 0;
        _treeGrove = 0;
        _treeHill = 0;
        _treeVillage = 0;
        _grassInstances = 0;
        _wheatInstances = 0;
        _treeDarkPlateau = 0;
        _treeGateScreen = 0;

        ScatterStartFlowerCircle(heightsMeters, flowersRoot.transform);
        ScatterTrees(heightsMeters, treesRoot.transform);
        ScatterBushes(heightsMeters, bushesRoot.transform);
        ScatterRocks(heightsMeters, rocksRoot.transform);
        ScatterForestProps(heightsMeters, propsRoot.transform);
        ScatterReeds(heightsMeters, reedsRoot.transform);
        int darkShadowOff = ApplyDarkPlateauShadowPolicy(envRoot.transform);
        BuildGrassChunks(heightsMeters, envRoot.transform, scene);

        // ---------- Structures ----------
        BuildStructures(terrain, structuresRoot.transform, housesRoot.transform, matWood, matWoodLight, matStone, matStoneDark, matPlaster, matRoof, matFire, heightsMeters);

        // ---------- POI markers ----------
        CreatePoi(poiRoot.transform, "POI_Start", PStart, terrain);
        CreatePoi(poiRoot.transform, "POI_HealerHouse", PHealer, terrain);
        CreatePoi(poiRoot.transform, "POI_SacredGrove_Gates", PGates, terrain);
        CreatePoi(poiRoot.transform, "POI_GnidaCamp", PCamp, terrain);
        CreatePoi(poiRoot.transform, "POI_SacredGrove_Altar", PAltar, terrain);
        CreatePoi(poiRoot.transform, "POI_Swamp_Idol", PIdol, terrain);
        CreatePoi(poiRoot.transform, "POI_RiverBridge", new Vector2(RiverX(BridgeZ), BridgeZ), terrain);
        CreatePoi(poiRoot.transform, "POI_Village", PVillage, terrain);
        CreatePoi(poiRoot.transform, "POI_Field", PField, terrain);
        CreatePoi(poiRoot.transform, "POI_Forest", PForestPoi, terrain);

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

        CreateDarkPlateauAtmosphere(scene);

        // Ограничение сцены до 60 FPS (компонент на корне сцены, снимается при выходе из неё)
        GameObject sceneSettings = new GameObject("SceneSettings");
        SceneManager.MoveGameObjectToScene(sceneSettings, scene);
        Type frameCapType = FindRuntimeType("Game.TestIsland.TestIslandFrameRateCap");
        if (frameCapType != null) sceneSettings.AddComponent(frameCapType);
        else Debug.LogWarning("[TestIslandTerrainBuilder] Не найден компонент ограничения FPS Game.TestIsland.TestIslandFrameRateCap");

        // ---------- Player + Camera ----------
        GameObject playerGo = BuildPlayer(terrain, scene);
        CloneCameraRig(terrain, testCore, scene, playerGo);
        ApplyWorldCompression(scene, terrainData, terrain, playerGo);
        RefitSerpentineFence(scene, terrain);
        EnsurePropLodDistances(scene, 140f);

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
        sb.AppendLine("Terrain: " + TerrainWorldSize + "x" + TerrainWorldSize + " m, height " + TerrainHeight + " m, res " + HeightRes);
        sb.AppendLine("Layers: " + layers.Length + ", detail prototypes: " + terrainData.detailPrototypes.Length);
        sb.AppendLine("Trees: " + _treeCount + " (thicket " + _treeThicket + ", dark plateau " + _treeDarkPlateau + ", forest " + _treeForest + ", grove " + _treeGrove + ", hills " + _treeHill + ", village " + _treeVillage + ", gate screen " + _treeGateScreen + "), bushes: " + _bushCount + ", rocks: " + _rockCount + ", props: " + _propCount);
        sb.AppendLine("Dark plateau: shadow casters disabled on " + darkShadowOff + " renderers; gates screen trees: " + _treeGateScreen);
        sb.AppendLine("Grass billboards: " + _grassInstances + ", wheat billboards: " + _wheatInstances);
        sb.AppendLine("Bridge: x " + _bridgeXLeft.ToString("F1") + ".." + _bridgeXRight.ToString("F1") + " at z=" + BridgeZ + " y=" + _bridgeDeckY.ToString("F2"));
        sb.AppendLine("Player spawned at " + playerPos);
        return sb.ToString();
    }

    /// <summary>
    /// Сжимает готовую сцену по X/Z с коэффициентом WorldScale (550/700):
    /// рельеф и пропорции сохраняются, высоты остаются прежними, а размеры домов,
    /// NPC, игрока, деревьев по высоте и гор не уменьшаются.
    /// </summary>
    private static void ApplyWorldCompression(Scene scene, TerrainData terrainData, Terrain terrain, GameObject player)
    {
        float s = WorldScale;
        Vector3 oldPlayerPos = player.transform.position;

        // Мировые меши воды (вершины в design-space координатах, корень в нуле)
        foreach (string waterName in new[] { "Water_River", "Water_Swamp" })
        {
            var water = FindSceneRoot(scene, waterName);
            if (water != null)
            {
                Vector3 sc = water.transform.localScale;
                water.transform.localScale = new Vector3(sc.x * s, sc.y, sc.z * s);
            }
        }

        // Растительность и пропсы: сдвигаем экземпляры префабов, размеры сохраняем.
        var env = FindSceneRoot(scene, "Environment");
        if (env != null)
        {
            string[] prefabGroups = { "Trees", "Bushes", "Rocks", "ForestProps", "Reeds", "Flowers_Start" };
            foreach (string groupName in prefabGroups)
            {
                Transform group = env.transform.Find(groupName);
                if (group == null) continue;
                foreach (Transform child in group) RemapXZ(child, s);
            }
            string[] chunkGroups = { "GrassChunks", "DarkGrassChunks", "WheatChunks" };
            foreach (string groupName in chunkGroups)
            {
                Transform group = env.transform.Find(groupName);
                if (group == null) continue;
                foreach (Transform chunk in group)
                {
                    Vector3 sc = chunk.localScale;
                    chunk.localScale = new Vector3(sc.x * s, sc.y, sc.z * s);
                }
            }
        }

        // Дома, декор и составные постройки
        var structures = FindSceneRoot(scene, "Structures");
        if (structures != null)
        {
            foreach (Transform child in structures.transform)
            {
                if (child.name == "Houses")
                {
                    foreach (Transform house in child) RemapXZ(house, s);
                }
                else if (child.name == "Serpentine_Fence")
                {
                    // секции ограды вдоль серпантина расставлены в дизайн-координатах
                    foreach (Transform fence in child) RemapXZ(fence, s);
                }
                else if (child.name == "Bridge_River" || child.name == "Swamp_WoodenWalkways")
                {
                    // Мост и настилы сжаты по горизонтали целиком (высоты и толщина досок сохраняются)
                    Vector3 sc = child.localScale;
                    child.localScale = new Vector3(sc.x * s, sc.y, sc.z * s);
                    RemapXZ(child, s);
                }
                else
                {
                    RemapXZ(child, s);
                }
            }
        }

        var poi = FindSceneRoot(scene, "POI");
        if (poi != null)
        {
            foreach (Transform marker in poi.transform) RemapXZ(marker, s);
        }

        // Локальный Volume тёмного плато остаётся локальным Volume с BoxCollider-триггером
        var darkVolume = FindSceneRoot(scene, "DarkPlateau_TwilightVolume");
        if (darkVolume != null)
        {
            RemapXZ(darkVolume.transform, s);
            var box = darkVolume.GetComponent<BoxCollider>();
            if (box != null) box.size = new Vector3(box.size.x * s, box.size.y, box.size.z * s);
        }

        var light = FindSceneRoot(scene, "Directional Light");
        if (light != null) RemapXZ(light.transform, s);

        // Собственно террейн: сетка высот та же, горизонтальный размер 550x550, высоты не меняются
        terrainData.size = new Vector3(TerrainWorldSize, TerrainHeight, TerrainWorldSize);
        EditorUtility.SetDirty(terrainData);
        terrain.Flush();

        // Игрок сохраняет размер; камеры сохраняют прежнее относительное смещение от игрока
        RemapXZ(player.transform, s);
        Vector3 newPlayerPos = player.transform.position;
        foreach (string camName in new[] { "Main Camera", "CinemachineCamera" })
        {
            var camGo = FindSceneRoot(scene, camName);
            if (camGo == null) continue;
            Vector3 oldOffset = camGo.transform.position - oldPlayerPos;
            camGo.transform.position = new Vector3(newPlayerPos.x + oldOffset.x, camGo.transform.position.y, newPlayerPos.z + oldOffset.z);
        }
    }

    private static GameObject FindSceneRoot(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            if (root != null && root.name == name) return root;
        return null;
    }

    private static void RefitSerpentineFence(Scene scene, Terrain terrain)
    {
        if (terrain == null) return;
        var structures = FindSceneRoot(scene, "Structures");
        if (structures == null) return;
        Transform fence = structures.transform.Find("Serpentine_Fence");
        if (fence == null) return;
        terrain.Flush();
        foreach (Transform seg in fence)
        {
            Vector3 p = seg.position;
            float groundY = terrain.SampleHeight(new Vector3(p.x, 0f, p.z)) + terrain.transform.position.y;
            seg.position = new Vector3(p.x, groundY + 0.04f, p.z);
        }
    }

    /// <summary>
    /// У мелких префабов (бочки, скамейки, ящики, заборы, камни и т.п.) стандартный LODGroup
    /// обрывает отрисовку уже в нескольких метрах от камеры. Понижаем порог отсечения последнего
    /// LOD, чтобы объекты заранее рисовались самым лёгким LOD далеко впереди, не нагружая GPU.
    /// </summary>
    private static int EnsurePropLodDistances(Scene scene, float minCullDistance)
    {
        int changed = 0;
        float halfFovTan = Mathf.Tan(0.5f * 60f * Mathf.Deg2Rad);
        foreach (string rootName in new[] { "Environment", "Structures" })
        {
            var root = FindSceneRoot(scene, rootName);
            if (root == null) continue;
            foreach (var lg in root.GetComponentsInChildren<LODGroup>(true))
            {
                if (lg == null) continue;
                var renderers = lg.GetComponentsInChildren<Renderer>(true);
                if (renderers == null || renderers.Length == 0) continue;
                Bounds bounds = new Bounds();
                bool hasBounds = false;
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                    else bounds.Encapsulate(r.bounds);
                }
                if (!hasBounds) continue;
                float objectSize = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                if (objectSize < 0.05f) continue;
                var lods = lg.GetLODs();
                if (lods == null || lods.Length == 0) continue;
                float lastRel = lods[lods.Length - 1].screenRelativeTransitionHeight;
                if (lastRel <= 0.0001f) continue;
                float cullDistance = objectSize / (2f * halfFovTan * lastRel);
                if (cullDistance >= minCullDistance) continue;
                float desiredRel = Mathf.Clamp(objectSize / (2f * halfFovTan * minCullDistance), 0.0004f, lastRel);
                // Если предыдущий LOD переключается ниже нового порога, опускаем и его границу.
                if (lods.Length > 1)
                {
                    int prev = lods.Length - 2;
                    if (lods[prev].screenRelativeTransitionHeight <= desiredRel)
                    {
                        float prevRel = lods[prev].screenRelativeTransitionHeight;
                        lods[prev].screenRelativeTransitionHeight = Mathf.Max(desiredRel * 2.2f, prevRel);
                        if (lods[prev].screenRelativeTransitionHeight > 0.85f)
                            lods[prev].screenRelativeTransitionHeight = 0.85f;
                    }
                }
                lods[lods.Length - 1].screenRelativeTransitionHeight = desiredRel;
                lg.SetLODs(lods);
                lg.RecalculateBounds();
                changed++;
            }
        }
        return changed;
    }

    private static void RemapXZ(Transform t, float s)
    {
        Vector3 p = t.position;
        t.position = new Vector3(p.x * s, p.y, p.z * s);
    }

    private static RoadDef[] CreateRoads()
    {
        float bx = RiverX(BridgeZ);
        return new[]
        {
            new RoadDef
            {
                Name = "Serpentine",
                Points = new[]
                {
                    PStart, new Vector2(134f, 146f), new Vector2(151f, 159f), new Vector2(162f, 181f),
                    new Vector2(153f, 201f), new Vector2(165f, 221f), new Vector2(189f, 234f),
                    new Vector2(203f, 255f), new Vector2(205f, 276f), new Vector2(224f, 288f), PHealer
                },
                Heights = new[] { 46.5f, 45.8f, 43.4f, 39.2f, 35.5f, 31.6f, 27.8f, 23.8f, 19.6f, 16.6f, 14.2f },
                // Правая (горная) сторона ещё в 1.5 раза шире левой: 2.4 -> 3.6
                HalfWidth = 2.4f, Shoulder = 0.825f,
                HalfWidthRight = 3.6f, ShoulderRight = 1.2375f
            },
            new RoadDef
            {
                Name = "HealerToBridge",
                Points = new[]
                {
                    PHealer, new Vector2(294f, 301f), new Vector2(350f, 314f), new Vector2(402f, 326f),
                    new Vector2(448f, 340f), new Vector2(bx - 26f, BridgeZ)
                },
                HalfWidth = 2.2f, Shoulder = 5.5f
            },
            new RoadDef
            {
                Name = "BridgeToVillage",
                // Дорога обходит увеличенные дома с севера и выходит на восточную площадь.
                Points = new[]
                {
                    new Vector2(bx + 26f, BridgeZ), new Vector2(530f, 354f), new Vector2(560f, 356f),
                    new Vector2(590f, 355f), new Vector2(620f, 350f), new Vector2(637f, 337f),
                    new Vector2(644f, 322f), new Vector2(640f, 311f)
                },
                HalfWidth = 2.2f, Shoulder = 5.5f
            },
            new RoadDef
            {
                Name = "HealerToGrove",
                Points = new[]
                {
                    PHealer, new Vector2(254f, 330f), new Vector2(252f, 360f), new Vector2(246f, 390f), PGates
                },
                HalfWidth = 1.8f, Shoulder = 4.5f
            },
            new RoadDef
            {
                Name = "GroveToAltar",
                Points = new[]
                {
                    PGates, new Vector2(224f, 447f), new Vector2(210f, 470f), PGrove,
                    new Vector2(187f, 503f), PAltar
                },
                HalfWidth = 1.7f, Shoulder = 4f
            },
            new RoadDef
            {
                Name = "HealerToDarkPlateau",
                Points = new[]
                {
                    new Vector2(252f, 360f), new Vector2(230f, 372f), new Vector2(205f, 385f),
                    new Vector2(180f, 398f), new Vector2(155f, 412f), new Vector2(132f, 430f),
                    new Vector2(112f, 452f), new Vector2(96f, 478f), new Vector2(84f, 505f),
                    new Vector2(78f, 532f)
                },
                HalfWidth = 1.7f, Shoulder = 3.8f,
                FadeOutEnd = true, FadeStart = 0.68f
            }
        };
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
                height += (Fbm(x * 0.005f + 11.3f, z * 0.005f + 7.1f, 4) - 0.5f) * 4f;

                // Поле к северу от деревни
                float field = EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz);
                float fieldH = 13.5f + (Fbm(x * 0.014f + 5f, z * 0.014f + 3f, 2) - 0.5f) * 1.2f;
                height = Mathf.Lerp(height, fieldH, field * 0.9f);

                // Холмы на юге и юго-востоке (8–15 м, округлые, проходимые)
                float hillMask;
                float hillAdd = HillsAdd(x, z, out hillMask);
                height += hillAdd * (1f - field * 0.9f);
                height += hillMask * (Fbm(x * 0.045f + 31f, z * 0.045f + 17f, 3) - 0.5f) * 2.4f;

                // Поляна дома знахаря
                float dHealer = Dist(x, z, PHealer.x, PHealer.y);
                float healerMask = 1f - Smooth(28f, 56f, dHealer);
                float healerH = 14.2f + (Fbm(x * 0.035f + 1f, z * 0.035f + 8f, 2) - 0.5f) * 0.8f;
                height = Mathf.Lerp(height, healerH, healerMask * 0.95f);

                // Единое большое болото на всю область: вода, кочки и илистые островки
                float sx = (x - PSwamp.x) / SwampRx;
                float sz = (z - PSwamp.y) / SwampRz;
                float sr = Mathf.Sqrt(sx * sx + sz * sz);
                float swampPerturb = (Fbm(x * 0.0114f + 51f, z * 0.0114f + 23f, 3) - 0.5f) * 0.26f;
                float swampMask = 1f - Smooth(0.86f, 1.06f, sr + swampPerturb);
                if (swampMask > 0.001f)
                {
                    float swampH = SwampFloorHeight(x, z);
                    height = Mathf.Lerp(height, swampH, swampMask * 0.97f);
                    float dIdol = Dist(x, z, PIdol.x, PIdol.y);
                    float idolMask = 1f - Smooth(4f, 16f, dIdol);
                    height = Mathf.Lerp(height, 8.12f, idolMask);
                }

                // Горные гряды по краям карты (50–75 м)
                float edgeBase = Mathf.Min(Mathf.Min(x, WorldSize - x), Mathf.Min(z, WorldSize - z));
                float edgeNoise = (Fbm(x * 0.005f + 77f, z * 0.005f + 31f, 4) - 0.5f) * 105f;
                float edge = Mathf.Max(0f, edgeBase + edgeNoise);
                float mountMask = 1f - Smooth(25f, 125f, edge);
                mountMask *= 1f - 0.92f * EllipseMask(x, z, PField.x, PField.y, 108f, 132f);
                if (mountMask > 0.001f)
                {
                    float ridge = Ridged(x * 0.017f + 4f, z * 0.017f + 8f);
                    float mountNoise = (Fbm(x * 0.043f + 14f, z * 0.043f + 19f, 3) - 0.5f) * 11f;
                    float mountainH = 13f + mountMask * (34f + ridge * 26f + mountNoise);
                    height = Mathf.Lerp(height, mountainH, mountMask);
                }

                // Тёмное лесное плато к западу от Рощи (красная область): перепады ±2 м
                height = ApplyDarkPlateau(x, z, height);

                // Священная Роща между двумя скалистыми грядами
                height = ApplyGrove(x, z, height);

                // Поляна лагеря Гниды перед вратами
                float dCamp = Dist(x, z, PCamp.x, PCamp.y);
                float campMask = 1f - Smooth(7f, 18f, dCamp);
                if (campMask > 0.001f)
                {
                    float campH = 15.4f + (Fbm(x * 0.06f + 4f, z * 0.06f + 1f, 2) - 0.5f) * 0.6f;
                    height = Mathf.Lerp(height, campH, campMask * 0.92f);
                }

                // Стартовое плато в горах: справа горы, слева обрыв с видом, серпантин
                height = ApplyStartMassif(x, z, height);

                // Небольшая поляна у могилы Паскуды под скалой
                float dTomb = Dist(x, z, PTomb.x, PTomb.y);
                float tombMask = 1f - Smooth(4.5f, 13f, dTomb);
                if (tombMask > 0.001f)
                {
                    float tombH = 16.0f + (Fbm(x * 0.07f + 7f, z * 0.07f + 2f, 2) - 0.5f) * 0.8f;
                    height = Mathf.Lerp(height, tombH, tombMask * 0.95f);
                }

                // Выровненная площадка деревни
                float dVillage = Dist(x, z, PVillage.x, PVillage.y);
                float villagePad = 1f - Smooth(56f, 80f, dVillage);
                if (villagePad > 0.001f)
                {
                    float villageH = 13.4f + (Fbm(x * 0.05f + 2f, z * 0.05f + 5f, 2) - 0.5f) * 0.5f;
                    height = Mathf.Lerp(height, villageH, villagePad * 0.95f);
                }

                // Финальная ровная площадка под увеличенный дом знахаря (после серпантина и гор)
                float finalHealerPad = 1f - Smooth(18f, 34f, dHealer);
                if (finalHealerPad > 0.001f)
                {
                    float finalHealerH = 14.0f + (Fbm(x * 0.05f + 7f, z * 0.05f + 3f, 2) - 0.5f) * 0.35f;
                    height = Mathf.Lerp(height, finalHealerH, finalHealerPad);
                }

                // Плавное скалистое нарастание горы к востоку от деревни (вместо серпантина вдоль горы)
                float eastRampMask = EastMountainRampMask(x, z);
                if (eastRampMask > 0.001f)
                {
                    height = Mathf.Lerp(height, EastMountainRampHeight(x, z), eastRampMask);
                }

                h[iz * n + ix] = height;
            }
        }
        return h;
    }

    private static float SwampFloorHeight(float x, float z)
    {
        // Плоское, легко проходимое болото: общий перепад дна ~0,6 м на больших плавных волнах.
        float n1 = Fbm(x * 0.03f + 13f, z * 0.03f + 5f, 3);
        float n2 = Fbm(x * 0.065f + 7f, z * 0.065f + 9f, 2);
        float field = Mathf.Clamp01(n1 * 0.75f + n2 * 0.25f);
        float h = Mathf.Lerp(6.72f, 7.34f, Smooth(0.24f, 0.76f, field));
        for (int i = 0; i < SwampHummocks.Length; i++)
        {
            var hm = SwampHummocks[i];
            float d = Dist(x, z, hm.Pos.x, hm.Pos.y);
            float outer = hm.Radius * 1.9f;
            if (d > outer) continue;
            // Широкие пологие кочки-островки, а не крутые бугры
            float w = 1f - Smooth(hm.Radius * 0.18f, outer, d);
            if (w > 0.001f)
            {
                float top = SwampWaterY + (hm.Height - SwampWaterY) / 2.35f;
                top += (Fbm(x * 0.11f + i * 3.1f, z * 0.11f + i * 1.7f, 2) - 0.5f) * 0.12f;
                h = Mathf.Max(h, Mathf.Lerp(h, top, w));
            }
        }
        return h;
    }

    private static float NearSwampWalkway(float x, float z, float margin)
    {
        for (int i = 0; i < SwampWalkways.Length; i++)
        {
            var w = SwampWalkways[i];
            float d = DistToSegment(x, z, w.A.x, w.A.y, w.B.x, w.B.y);
            if (d < w.Width * 0.5f + margin) return d;
        }
        return float.MaxValue;
    }

    private static bool IsNearSwampWalkway(float x, float z, float margin)
    {
        return NearSwampWalkway(x, z, margin) < float.MaxValue;
    }

    private static float DarkPlateauMask(float x, float z)
    {
        float dx = (x - 100f) / 86f;
        float dz = (z - 475f) / 166f;
        float r = Mathf.Sqrt(dx * dx + dz * dz);
        float warp = (Fbm(x * 0.018f + 13f, z * 0.018f + 7f, 3) - 0.5f) * 0.28f;
        return 1f - Smooth(0.72f, 1.02f, r + warp);
    }

    private static float ApplyDarkPlateau(float x, float z, float h)
    {
        // Красная область: тёмное лесное плато с небольшими перепадами высот (±2 м), не ровное.
        float mask = DarkPlateauMask(x, z);
        if (mask <= 0.001f) return h;
        float relief = (Fbm(x * 0.022f + 3f, z * 0.022f + 8f, 3) - 0.5f) * 3.2f
                     + (Fbm(x * 0.075f + 1f, z * 0.075f + 4f, 2) - 0.5f) * 1.1f;
        relief = Mathf.Clamp(relief, -2f, 2f);
        float plateauH = 19.5f + relief;
        return Mathf.Lerp(h, plateauH, mask * 0.97f);
    }

    // Маска и высота плавного скалистого подъёма горы к востоку от деревни
    private static float EastMountainRampMask(float x, float z)
    {
        return Smooth(630f, 642f, x) * Smooth(105f, 255f, z) * (1f - Smooth(425f, 478f, z));
    }

    private static float EastMountainRampHeight(float x, float z)
    {
        float u = Mathf.Clamp01((x - 640f) / 58f);
        float ridge = Ridged(x * 0.045f + 4f, z * 0.045f + 9f);
        float n = Fbm(x * 0.05f + 8f, z * 0.05f + 2f, 3) - 0.5f;
        return 13.9f + Mathf.Pow(u, 1.35f) * 48f + (ridge - 0.5f) * 9f * u + n * 5f * u;
    }

    private static float HillsAdd(float x, float z, out float mask)
    {
        float total = 0f;
        total += HillBump(x, z, 330f, 170f, 16f, 58f, 1f);
        total += HillBump(x, z, 405f, 110f, 19f, 66f, 2f);
        total += HillBump(x, z, 360f, 68f, 12f, 48f, 3f);
        total += HillBump(x, z, 320f, 262f, 11f, 42f, 4f);
        total += HillBump(x, z, 420f, 252f, 13f, 43f, 5f);
        total += HillBump(x, z, 470f, 158f, 14f, 49f, 6f);
        total += HillBump(x, z, 555f, 120f, 18f, 62f, 7f);
        total += HillBump(x, z, 628f, 192f, 16f, 55f, 8f);
        total += HillBump(x, z, 648f, 80f, 17f, 53f, 9f);
        total += HillBump(x, z, 540f, 222f, 12f, 40f, 10f);
        total += HillBump(x, z, 300f, 300f, 7f, 33f, 11f);
        mask = Mathf.Clamp01(total / 12f);
        return total;
    }

    private static float HillBump(float x, float z, float cx, float cz, float amp, float r, float seed)
    {
        float dx = x - cx;
        float dz = z - cz;
        float d2 = dx * dx + dz * dz;
        if (d2 > r * r * 4.5f) return 0f;
        float warp = 0.8f + 0.42f * Fbm(x * 0.022f + seed * 7.3f, z * 0.022f + seed * 3.1f, 2);
        float core = Mathf.Exp(-(d2 / (r * r)) * 1.75f);
        float ridges = 0.68f + 0.52f * Ridged(x * 0.045f + seed * 5.3f, z * 0.045f + seed * 2.7f);
        float sx = dx - Mathf.Sin(seed * 1.7f) * r * 0.26f;
        float sz = dz - Mathf.Cos(seed * 2.3f) * r * 0.26f;
        float spur = Mathf.Exp(-((sx * sx + sz * sz) / (r * r)) * 2.4f);
        return amp * (core * ridges * warp + spur * 0.55f);
    }

    private static float ApplyGrove(float x, float z, float h)
    {
        float t, d;
        GroveProject(x, z, out t, out d);
        if (d > 120f) return h;
        float floorH = 17.2f + 2.2f * Mathf.Clamp01(t) + (Fbm(x * 0.035f + 13f, z * 0.035f + 7f, 2) - 0.5f) * 1.3f;
        floorH += 1.5f * (1f - Smooth(3f, 14f, Dist(x, z, PAltar.x, PAltar.y)));
        // За алтарём дно коридора плавно поднимается к северным горам — вместо отвесной стены в торце
        float tBeyond = Mathf.Clamp01((t - 0.45f) / 0.55f);
        floorH += tBeyond * tBeyond * 30f;

        if (t < 0f)
        {
            // Небольшая ровная площадка-преддверие перед вратами, без скальных гряд
            float apron = 1f - Smooth(4.5f, 13f, d);
            if (apron > 0.001f) h = Mathf.Lerp(h, floorH, apron * 0.93f);
            return h;
        }
        float w = GroveHalfWidth(t);

        // Скалистые гряды по бокам коридора (широкие склоны, ниже у врат)
        float ridgeMask = Smooth(w - 2f, w + 20f, d) * (1f - Smooth(w + 24f, w + 46f, d));
        if (ridgeMask > 0.001f)
        {
            float ridge = Ridged(x * 0.05f + 3f, z * 0.05f + 9f);
            float gateFactor = Mathf.Lerp(0.72f, 1f, Smooth(0.02f, 0.2f, t));
            float ridgeH = (41f + 12f * ridge + (Fbm(x * 0.035f + 11f, z * 0.035f + 5f, 3) - 0.5f) * 11f) * gateFactor;
            h = Mathf.Lerp(h, Mathf.Max(h, ridgeH), ridgeMask);
        }

        // Дно вытянутой Рощи (гряды сходятся у врат и уходят в северные горы)
        float endFade = 1f - Smooth(0.93f, 1.0f, t);
        float inside = (1f - Smooth(w - 1f, w + 4.5f, d)) * endFade;
        if (inside > 0.001f)
        {
            h = Mathf.Lerp(h, floorH, inside * 0.97f);
        }
        return h;
    }

    private static void PrepareRoadData()
    {
        foreach (var road in _roads)
        {
            var pts = road.Points;
            road.Cum = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++)
                road.Cum[i] = road.Cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            road.TotalLen = road.Cum[road.Cum.Length - 1];
        }
        _serpCum = _roads[0].Cum;
        _serpLen = _roads[0].TotalLen;
    }

    private static float RoadProgress(RoadDef road, int seg, float tLocal)
    {
        if (road.Cum == null || road.TotalLen <= 0.0001f) return 1f;
        float arc = Mathf.Lerp(road.Cum[seg], road.Cum[seg + 1], Mathf.Clamp01(tLocal));
        return Mathf.Clamp01(arc / road.TotalLen);
    }

    private static float RoadFade(RoadDef road, int seg, float tLocal)
    {
        if (!road.FadeOutEnd) return 1f;
        float prog = RoadProgress(road, seg, tLocal);
        return 1f - Smooth(road.FadeStart, 1f, prog);
    }

    private static void SerpentineProject(float x, float z, out float t, out float lateral, out float dist)
    {
        var pts = _roads[0].Points;
        float bestSq = float.MaxValue;
        float bestArc = 0f;
        float bestSign = 1f;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[i + 1];
            float abx = b.x - a.x;
            float abz = b.y - a.y;
            float lenSq = abx * abx + abz * abz;
            float dot = (x - a.x) * abx + (z - a.y) * abz;
            float u = lenSq > 0.0001f ? Mathf.Clamp01(dot / lenSq) : 0f;
            float px = a.x + abx * u;
            float pz = a.y + abz * u;
            float ddx = x - px;
            float ddz = z - pz;
            float dsq = ddx * ddx + ddz * ddz;
            if (dsq < bestSq)
            {
                bestSq = dsq;
                float len = Mathf.Sqrt(Mathf.Max(0.0001f, lenSq));
                bestArc = _serpCum[i] + len * u;
                // знак стороны: правая сторона при движении от старта к знахарю
                float rx = abz / len;
                float rz = -abx / len;
                bestSign = (ddx * rx + ddz * rz) >= 0f ? 1f : -1f;
            }
        }
        dist = Mathf.Sqrt(bestSq);
        t = _serpLen > 0.0001f ? bestArc / _serpLen : 0f;
        // знаковое расстояние до осевой линии (непрерывное на изгибах, в отличие от проекции на нормаль)
        lateral = bestSign * dist;
    }

    private static Vector2 SerpentinePointAtArc(float arc, out Vector2 tangent)
    {
        var road = _roads[0];
        arc = Mathf.Clamp(arc, 0f, road.TotalLen);
        for (int i = 0; i < road.Points.Length - 1; i++)
        {
            if (road.Cum[i + 1] >= arc || i == road.Points.Length - 2)
            {
                Vector2 a = road.Points[i];
                Vector2 b = road.Points[i + 1];
                float segLen = Mathf.Max(0.0001f, road.Cum[i + 1] - road.Cum[i]);
                float u = Mathf.Clamp01((arc - road.Cum[i]) / segLen);
                tangent = (b - a) / segLen;
                return a + (b - a) * u;
            }
        }
        tangent = Vector2.up;
        return road.Points[road.Points.Length - 1];
    }

    private static float SerpentineHeightAt(float t)
    {
        var hs = _roads[0].Heights;
        float target = Mathf.Clamp01(t) * _serpLen;
        for (int i = 0; i < hs.Length - 1; i++)
        {
            if (_serpCum[i + 1] >= target || i == hs.Length - 2)
            {
                float segLen = Mathf.Max(0.0001f, _serpCum[i + 1] - _serpCum[i]);
                float u = Mathf.Clamp01((target - _serpCum[i]) / segLen);
                return Mathf.Lerp(hs[i], hs[i + 1], u);
            }
        }
        return hs[hs.Length - 1];
    }

    // Параметры стартового массива и общего органического террасирования склонов
    private const float StartPlateauTopEdge = 29f;    // кромка верхней площадки плато (dPlat)
    private const float StartPlateauBoundary = 30.5f; // нижняя кромка крутого обрыва плато (dPlat)
    private const float StartRimDrop = 9f;            // высота обрыва по краю плато, м (выше прыжка игрока)
    private const float StartRimProtectBand = 31f;    // защищённая полоса плато + обрыв (dPlat), без полок-ступеней
    private const float StartNoTerraceNear = 40f;     // у стартового обрыва террасы не делаем (плавный склон)
    private const float StartNoTerraceFar = 62f;      // дальше этой границы dPlat террасы снова разрешены
    private const float StartMountainCrest = 8f;      // ширина верхней полки-гребня, дизайн-ед.
    private const float StartMountainDescSlope = 1.0f;   // средний уклон внешнего спуска стартовой горы (до террасинга)
    private const float StartMountainRiseSlope = 0.74f;  // средний уклон подъёма стартовой горы (до террасинга)
    private const float StartFallSlope = 0.78f;       // средний уклон спуска от кромки стартового плато (до террасинга)
    private const float SerpentineRightEdge = 4.05f;  // кромка дороги справа (3.6 полуширина + 0.45 полка)
    private const float GlobalTerraceStep = 4.2f;     // высота ступени органических террас на крутых склонах
    private const float OrganicDiffusionOmega = 1.55f; // релаксация SOR при смягчении склонов
    private const int OrganicDiffusionIterations = 320;

    private static float StartPlateauDPlat(float x, float z)
    {
        float dx = x - PStart.x;
        float dz = z - PStart.y;
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        float ang = Mathf.Atan2(dz, dx);
        float angNoise = Mathf.Sin(ang * 2f + 0.55f) * 5.4f
                       + Mathf.Sin(ang * 3f - 1.1f) * 3.8f
                       + Mathf.Sin(ang * 5f + 2.1f) * 2.2f
                       + Mathf.Sin(ang * 7f - 0.4f) * 1.4f
                       + Mathf.Sin(ang * 9f + 1.3f) * 0.8f
                       + (Fbm(x * 0.055f + 9f, z * 0.055f + 3f, 2) - 0.5f) * 5.2f;
        // Ближе к точке старта контур почти круглый (чистая зона), дальше — сильно изрезанный
        angNoise = Mathf.Clamp(angNoise, -8.5f, 12f) * Smooth(7.5f, 17f, d);
        return d + angNoise;
    }

    /// <summary>
    /// Непрерывное ступенчатое квантование высоты: в каждом диапазоне step — крутой уступ
    /// (доля riserFrac) и плоская полка. Непрерывно по высоте, поэтому не даёт скачков рельефа.
    /// </summary>
    private static float TerraceQuantize(float rawOffset, float step, float riserFrac)
    {
        float u = rawOffset / step;
        float k = Mathf.Floor(u);
        float f = u - k;
        float r = Mathf.Clamp01(f / Mathf.Max(0.05f, riserFrac));
        float q = r * r * (3f - 2f * r);
        return (k + q) * step;
    }

    private static float StartPlateauSurfaceH(float x, float z)
    {
        float dx = x - PStart.x;
        float dz = z - PStart.y;
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        // Маленькая ровная площадка у точки старта, дальше к краям плато — сильные холмы и низины
        float hillWeight = Smooth(5.5f, 13.5f, d);
        float rolling = (Fbm(x * 0.05f + 4f, z * 0.05f + 8f, 3) - 0.5f) * 7.0f
                      + (Fbm(x * 0.14f + 21f, z * 0.14f + 13f, 2) - 0.5f) * 2.2f;
        if (hillWeight > 0.001f)
        {
            float m1 = Dist(x, z, PStart.x - 15f, PStart.y + 4f);
            float m2 = Dist(x, z, PStart.x - 4f, PStart.y - 17f);
            float m3 = Dist(x, z, PStart.x + 11f, PStart.y - 16f);
            float m4 = Dist(x, z, PStart.x + 19f, PStart.y + 9f);
            float m5 = Dist(x, z, PStart.x - 20f, PStart.y - 10f);
            float h1 = Dist(x, z, PStart.x - 12f, PStart.y - 7f);
            float h2 = Dist(x, z, PStart.x + 5f, PStart.y + 18f);
            float h3 = Dist(x, z, PStart.x - 6f, PStart.y + 10f);
            rolling += 4.0f * Mathf.Exp(-(m1 * m1) / 48f);
            rolling += 3.4f * Mathf.Exp(-(m2 * m2) / 38f);
            rolling += 3.6f * Mathf.Exp(-(m3 * m3) / 42f);
            rolling += 2.8f * Mathf.Exp(-(m4 * m4) / 34f);
            rolling += 3.0f * Mathf.Exp(-(m5 * m5) / 32f);
            rolling -= 2.8f * Mathf.Exp(-(h1 * h1) / 30f);
            rolling -= 2.4f * Mathf.Exp(-(h2 * h2) / 36f);
            rolling -= 1.8f * Mathf.Exp(-(h3 * h3) / 26f);
        }
        return PlateauHeight + rolling * hillWeight
             + (Fbm(x * 0.09f + 2f, z * 0.09f + 4f, 2) - 0.5f) * 0.6f * (0.25f + 0.75f * hillWeight);
    }

    private static float ApplyStartMassif(float x, float z, float h)
    {
        float dx = x - PStart.x;
        float dz = z - PStart.y;
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        float dPlat = StartPlateauDPlat(x, z);
        float plateauMask = 1f - Smooth(StartPlateauTopEdge, StartPlateauBoundary, dPlat);
        float plateauH = StartPlateauSurfaceH(x, z);

        // Лесная низина у подножия массива
        float floorH = 15.2f + (Fbm(x * 0.03f + 3f, z * 0.03f + 7f, 2) - 0.5f) * 4f;
        // Верхняя площадка плато, затем резкий обрыв 9 м (без промежуточных ступеней-полок).
        float plateauBenchH = plateauH - StartRimDrop;

        // Лёгкое искривление базовых линий склона (основное органическое террасирование — общим проходом)
        float bWobble = (Fbm(x * 0.05f + 21f, z * 0.05f + 5f, 2) - 0.5f) * 3.0f;

        // Внешний край плато: пологий (до общего террасирования) спуск к низине
        float b1 = Mathf.Max(0f, dPlat - StartPlateauBoundary);
        float b1Eff = Mathf.Max(0f, b1 + bWobble * Mathf.Clamp01(b1 / 5f));
        float fallRaw = Mathf.Max(floorH - plateauBenchH, -StartFallSlope * b1Eff);
        float fallH = plateauBenchH + fallRaw;
        float fallEnd = Mathf.Max(0.01f, plateauBenchH - floorH) / StartFallSlope;
        float fallMask = 1f - Smooth(fallEnd - 2f, fallEnd + 12f, b1Eff);

        float cand = fallH;
        float mask = fallMask;

        // Гора справа от серпантина и вокруг юго-восточной стороны плато: гладкий пологий профиль
        // (подъём от кромки дороги/плато к гребню и спуск к низине); террасы накладываются общим проходом.
        if (x > 5f && x < 345f && z > 15f && z < 405f)
        {
            float t, lateral, dist;
            SerpentineProject(x, z, out t, out lateral, out dist);
            if (lateral > SerpentineRightEdge)
            {
                float fade = 1f - Smooth(0.66f, 0.86f, t);
                if (fade > 0.001f)
                {
                    float peakRaw = 65f + Ridged(x * 0.038f + 11f, z * 0.038f + 5f) * 13f
                                  + (Fbm(x * 0.05f + 3f, z * 0.05f + 8f, 3) - 0.5f) * 7f;
                    float b2 = lateral - SerpentineRightEdge;
                    float b = Mathf.Min(b1, b2);
                    float bEff = Mathf.Max(0f, b + bWobble * Mathf.Clamp01(b / 5f));
                    float wPlat = Smooth(-5f, 5f, b2 - b1);
                    float roadBase = Mathf.Max(SerpentineHeightAt(t), floorH);
                    float baseH = Mathf.Lerp(roadBase, plateauBenchH, wPlat);
                    float baseF = Mathf.Lerp(floorH, baseH, fade);
                    float peakF = Mathf.Lerp(floorH, peakRaw, fade);
                    float peakOff = Mathf.Max(0f, peakF - baseF);
                    if (peakOff > 0.001f)
                    {
                        float bCrestStart = peakOff / StartMountainRiseSlope;
                        float bCrestEnd = bCrestStart + StartMountainCrest;
                        float rawOff;
                        if (bEff <= bCrestStart) rawOff = StartMountainRiseSlope * bEff;
                        else if (bEff <= bCrestEnd) rawOff = peakOff;
                        else rawOff = peakOff - StartMountainDescSlope * (bEff - bCrestEnd);
                        rawOff = Mathf.Max(floorH - baseF, rawOff);
                        float hM = baseF + rawOff;
                        float mEnd = bCrestEnd + Mathf.Max(0f, peakF - floorH) / StartMountainDescSlope;
                        float mMask = 1f - Smooth(mEnd - 2f, mEnd + 12f, bEff);
                        if (hM > cand) cand = hM;
                        if (mMask > mask) mask = mMask;
                    }
                }
            }
        }

        if (mask > 0.001f && plateauMask < 0.999f)
            cand += (Fbm(x * 0.07f + 31f, z * 0.07f + 17f, 3) - 0.5f) * 1.4f;

        float outsideH = Mathf.Lerp(h, cand, Mathf.Clamp01(mask));
        return Mathf.Lerp(outsideH, plateauH, plateauMask);
    }

    private static bool IsOrganicPassProtected(float x, float z, float origH)
    {
        // Верх плато, чистая стартовая зона и крутой обрыв по его краю
        if (StartPlateauDPlat(x, z) <= StartRimProtectBand) return true;
        // Поляна могилы Паскуды в лесу — ровная защищённая площадка
        if (Dist(x, z, PTomb.x, PTomb.y) < 12f) return true;
        // Пол коридора Священной Рощи, площадка перед вратами и поляна алтаря
        float gT, gD;
        GroveProject(x, z, out gT, out gD);
        if (gT >= 0f && gD <= GroveHalfWidth(gT) + 1f) return true;
        if (gT < 0f && gD <= 14f) return true;
        if (Dist(x, z, PGates.x, PGates.y) < 14f) return true;
        if (Dist(x, z, PAltar.x, PAltar.y) < 16f) return true;
        // Болото: только вода, кочки и остров Идола (не закрепляем высокие гряды, попавшие в эллипс)
        float sx = (x - PSwamp.x) / SwampRx;
        float sz = (z - PSwamp.y) / SwampRz;
        float sr = Mathf.Sqrt(sx * sx + sz * sz);
        float pert = (Fbm(x * 0.0114f + 51f, z * 0.0114f + 23f, 3) - 0.5f) * 0.26f;
        if (sr + pert < 1.04f && origH < 10.8f) return true;
        // Поле, деревня с домами/пропсами/площадью, поляна знахаря, лагерь
        if (EllipseMask(x, z, PField.x, PField.y, FieldRx * 1.06f, FieldRz * 1.06f) > 0.03f) return true;
        if (EllipseMask(x, z, PVillage.x, PVillage.y, 80f, 62f) > 0.04f) return true;
        if (Dist(x, z, PHealer.x, PHealer.y) < 27f) return true;
        if (Dist(x, z, PCamp.x, PCamp.y) < 12f) return true;
        return false;
    }

    /// <summary>
    /// Поле «складчатых пластов»: наклонные и извилистые слои породы. Ступени террас
    /// привязываются к высоте с этим смещением, поэтому идут не ровными горизонталями,
    /// а косо, дугами и изломами, как естественные скальные уступы.
    /// </summary>
    private static float StrataFold(float x, float z)
    {
        float t = (x - 350f) * 0.13f + (z - 350f) * 0.075f; // региональный наклон пластов
        t += (Fbm(x * 0.0048f + 17.3f, z * 0.0048f + 29.1f, 3) - 0.5f) * 20f;   // крупные складки
        t += (Ridged(x * 0.0085f + 33.7f, z * 0.0085f + 14.2f) - 0.5f) * 11f;  // рваные складки-зигзаги
        t += (Fbm(x * 0.0155f + 5.7f, z * 0.0155f + 11.9f, 2) - 0.5f) * 5.2f;   // средние изгибы
        t += (Fbm(x * 0.034f + 43.1f, z * 0.034f + 9.4f, 2) - 0.5f) * 1.6f;     // мелкие неровности
        return t;
    }

    /// <summary>
    /// Общий проход по рельефу: смягчает крутые склоны (SOR-диффузия с закреплёнными
    /// функциональными зонами), затем превращает их в органические террасы: слои наклонены
    /// и изогнуты (складки, зигзаги), ступени собраны в разрозненные пятна, уступы —
    /// умеренной крутизны (не вертикальные стены), а полки имеют разную ширину
    /// и небольшой природный микрорельеф.
    /// </summary>
    private static void ApplyOrganicSlopeTerracing(float[] heights)
    {
        int n = HeightRes;
        float cell = WorldSize / (n - 1);
        float cellWorld = cell * WorldScale;
        int total = n * n;
        bool[] pinned = new bool[total];
        for (int iz = 0; iz < n; iz++)
        {
            float z = iz * cell;
            for (int ix = 0; ix < n; ix++)
            {
                float x = ix * cell;
                bool edge = ix == 0 || iz == 0 || ix == n - 1 || iz == n - 1;
                pinned[iz * n + ix] = edge || IsOrganicPassProtected(x, z, heights[iz * n + ix]);
            }
        }

        // 1) Диффузия высот со смягчением крутых склонов, функциональные зоны закреплены
        float[] cur = new float[total];
        System.Array.Copy(heights, cur, total);
        for (int it = 0; it < OrganicDiffusionIterations; it++)
        {
            for (int parity = 0; parity < 2; parity++)
            {
                for (int iz = 1; iz < n - 1; iz++)
                {
                    int ixStart = ((iz & 1) == parity) ? 1 : 2;
                    for (int ix = ixStart; ix < n - 1; ix += 2)
                    {
                        int idx = iz * n + ix;
                        if (pinned[idx]) continue;
                        float avg = 0.25f * (cur[idx - 1] + cur[idx + 1] + cur[idx - n] + cur[idx + n]);
                        cur[idx] += OrganicDiffusionOmega * (avg - cur[idx]);
                    }
                }
            }
        }

        // 2) Вес защиты: 1 внутри закреплённых зон, плавно спадает за ~4,5 дизайн-ед. наружу
        float[] dist = new float[total];
        for (int i = 0; i < total; i++) dist[i] = pinned[i] ? 0f : 9999f;
        float diag = 1.41421356f;
        for (int iz = 1; iz < n; iz++)
        {
            for (int ix = 1; ix < n; ix++)
            {
                int idx = iz * n + ix;
                float best = dist[idx];
                if (dist[idx - 1] + 1f < best) best = dist[idx - 1] + 1f;
                if (dist[idx - n] + 1f < best) best = dist[idx - n] + 1f;
                if (dist[idx - n - 1] + diag < best) best = dist[idx - n - 1] + diag;
                if (ix < n - 1 && dist[idx - n + 1] + diag < best) best = dist[idx - n + 1] + diag;
                dist[idx] = best;
            }
        }
        for (int iz = n - 2; iz >= 0; iz--)
        {
            for (int ix = n - 2; ix >= 0; ix--)
            {
                int idx = iz * n + ix;
                float best = dist[idx];
                if (dist[idx + 1] + 1f < best) best = dist[idx + 1] + 1f;
                if (dist[idx + n] + 1f < best) best = dist[idx + n] + 1f;
                if (dist[idx + n + 1] + diag < best) best = dist[idx + n + 1] + diag;
                if (ix > 0 && dist[idx + n - 1] + diag < best) best = dist[idx + n - 1] + diag;
                dist[idx] = best;
            }
        }

        // Предрасчёт поля складчатых пластов и высотно-складчатого поля для оценки уклона
        float[] strata = new float[total];
        float[] uField = new float[total];
        for (int iz = 0; iz < n; iz++)
        {
            float z = iz * cell;
            for (int ix = 0; ix < n; ix++)
            {
                int idx = iz * n + ix;
                float fold = StrataFold(ix * cell, z);
                strata[idx] = fold;
                uField[idx] = cur[idx] + fold;
            }
        }

        // 3) Органические террасы на склонах круче ~25-35 градусов
        float[] outH = new float[total];
        float step = GlobalTerraceStep;
        for (int iz = 0; iz < n; iz++)
        {
            float z = iz * cell;
            int zd = iz > 0 ? iz - 1 : 0;
            int zu = iz < n - 1 ? iz + 1 : n - 1;
            for (int ix = 0; ix < n; ix++)
            {
                float x = ix * cell;
                int idx = iz * n + ix;
                float hd = cur[idx];
                // Защита функциональных зон: 1 внутри, плавный спад наружу
                float protect = 1f - Smooth(0.5f, 4.5f, dist[idx] * cell);
                if (protect >= 0.999f) { outH[idx] = hd; continue; }

                int xl = ix > 0 ? ix - 1 : 0;
                int xr = ix < n - 1 ? ix + 1 : n - 1;
                float gx = (cur[iz * n + xr] - cur[iz * n + xl]) / ((xr - xl) * cellWorld);
                float gz = (cur[zu * n + ix] - cur[zd * n + ix]) / ((zu - zd) * cellWorld);
                float slope = Mathf.Sqrt(gx * gx + gz * gz);
                // Крутые склоны — ступенчатые, но без сплошных колец: пятна террас чередуются
                // с округлыми гладкими склонами. Хаос рисунку придают наклонные складки пластов
                // и извилистое искривление координат.
                float wTer = Smooth(0.38f, 0.68f, slope);
                if (wTer <= 0.0005f) { outH[idx] = hd; continue; }

                float patchVal = Fbm(x * 0.0095f + 53.3f, z * 0.0095f + 41.7f, 3) * 0.72f
                               + Fbm(x * 0.026f + 11.2f, z * 0.026f + 27.8f, 2) * 0.28f;
                float patch = Smooth(0.40f, 0.58f, patchVal);
                float weight = wTer * Mathf.Lerp(0.10f, 1f, patch) * (1f - protect);
                // У стартового плато и его обрыва не делаем ступеней — только мягкий/резкий гладкий склон
                float dStartCell = Mathf.Sqrt((x - PStart.x) * (x - PStart.x) + (z - PStart.y) * (z - PStart.y));
                if (dStartCell < 110f)
                {
                    float dPlatCell = StartPlateauDPlat(x, z);
                    weight *= Smooth(StartNoTerraceNear, StartNoTerraceFar, dPlatCell);
                }
                if (weight <= 0.0005f) { outH[idx] = hd; continue; }

                // Горизонтальное искривление координат: извилистые, не концентрические линии террас
                float wx = (Fbm(x * 0.0062f + 13.1f, z * 0.0062f + 7.7f, 2) - 0.5f) * 11f
                         + (Fbm(x * 0.019f + 3.3f, z * 0.019f + 9.1f, 2) - 0.5f) * 3.6f;
                float wz = (Fbm(x * 0.0062f + 41.7f, z * 0.0062f + 19.4f, 2) - 0.5f) * 11f
                         + (Fbm(x * 0.019f + 27.9f, z * 0.019f + 5.2f, 2) - 0.5f) * 3.6f;
                float sx = Mathf.Clamp(x + wx, 0f, WorldSize - 0.5f);
                float sz = Mathf.Clamp(z + wz, 0f, WorldSize - 0.5f);
                float hw = SampleHeight(cur, sx, sz);
                float fold = SampleHeight(strata, sx, sz);

                // Уклон слоистого поля u = h + fold определяет ширину уступа:
                // целимся в умеренную крутизну уступа (50–57 градусов), а не в отвесную стену.
                float e = 2f;
                float sxp = Mathf.Min(WorldSize - 0.5f, sx + e);
                float sxm = Mathf.Max(0f, sx - e);
                float szp = Mathf.Min(WorldSize - 0.5f, sz + e);
                float szm = Mathf.Max(0f, sz - e);
                float gxd = (SampleHeight(uField, sxp, sz) - SampleHeight(uField, sxm, sz)) / (2f * e);
                float gzd = (SampleHeight(uField, sx, szp) - SampleHeight(uField, sx, szm)) / (2f * e);
                float gUWorld = Mathf.Max(0.05f, Mathf.Sqrt(gxd * gxd + gzd * gzd) / WorldScale);
                float riserSlope = Mathf.Lerp(1.08f, 1.46f, Fbm(x * 0.016f + 23.1f, z * 0.016f + 47.3f, 2));
                float fR = Mathf.Clamp(gUWorld / riserSlope, 0.06f, 0.88f);
                float q = TerraceQuantize(hw + fold, step, fR) - fold - (1f - fR) * step * 0.5f;
                // Лёгкая неровность полок и уступов, чтобы они не выглядели «стрижеными» лентами
                q += (Fbm(x * 0.105f + 61f, z * 0.105f + 43f, 3) - 0.5f) * 0.5f;
                outH[idx] = Mathf.Lerp(hd, q, Mathf.Clamp01(weight));
            }
        }
        System.Array.Copy(outH, heights, total);
    }

    /// <summary>
    /// Примыкание правой (горной) стороны серпантина к склону: после органической диффузии
    /// у дороги местами появлялись провалы-щели. Здесь правая сторона плавно продолжается
    /// от кромки дороги вверх/в сторону склона и бесшовно сливается с рельефом горы.
    /// </summary>
    private static void AttachSerpentineRightSide(float[] heights)
    {
        if (_roads == null || _roads.Length == 0) return;
        int n = HeightRes;
        float cell = WorldSize / (n - 1);
        float[] src = (float[])heights.Clone();
        float[] outH = (float[])heights.Clone();

        // Начало участка примыкания — там, где серпантин уже сошёл с верхней площадки плато
        float startArc = 0f;
        Vector2 tmpTan;
        for (float arc = 0f; arc <= _serpLen; arc += 0.75f)
        {
            Vector2 c = SerpentinePointAtArc(arc, out tmpTan);
            if (StartPlateauDPlat(c.x, c.y) > StartRimProtectBand + 1.5f)
            {
                startArc = arc;
                break;
            }
        }

        const float maxLateral = 30f; // дизайн-ед. (~23,6 м мира)
        float edge = SerpentineRightEdge;
        float span = maxLateral - edge;
        // Ограничивающий прямоугольник вокруг серпантина (с запасом на правую сторону)
        int minX = Mathf.Max(0, Mathf.FloorToInt(55f / cell));
        int maxX = Mathf.Min(n - 1, Mathf.CeilToInt(305f / cell));
        int minZ = Mathf.Max(0, Mathf.FloorToInt(75f / cell));
        int maxZ = Mathf.Min(n - 1, Mathf.CeilToInt(345f / cell));

        for (int iz = minZ; iz <= maxZ; iz++)
        {
            float z = iz * cell;
            for (int ix = minX; ix <= maxX; ix++)
            {
                float x = ix * cell;
                float t, lateral, dist;
                SerpentineProject(x, z, out t, out lateral, out dist);
                if (lateral <= edge || lateral >= maxLateral) continue;
                float arc = t * _serpLen;
                if (arc < startArc) continue;
                float dPlatCell = StartPlateauDPlat(x, z);
                if (dPlatCell <= StartRimProtectBand + 0.6f) continue;

                Vector2 tangent;
                Vector2 center = SerpentinePointAtArc(arc, out tangent);
                Vector2 rn = new Vector2(tangent.y, -tangent.x);
                float ox = Mathf.Clamp(center.x + rn.x * maxLateral, 0f, WorldSize - 0.5f);
                float oz = Mathf.Clamp(center.y + rn.y * maxLateral, 0f, WorldSize - 0.5f);
                float hOut = SampleHeight(src, ox, oz);
                float roadH = SerpentineHeightAt(t);
                float slope = Mathf.Clamp((hOut - roadH) / span, -0.22f, StartMountainRiseSlope);
                float ramp = roadH + slope * (lateral - edge);

                float u = (lateral - edge) / span;
                float w = 1f - Smooth(0.12f, 1f, u);
                if (w <= 0.0005f) continue;
                int idx = iz * n + ix;
                float finalH = Mathf.Lerp(src[idx], ramp, w);

                // Рядом с плато не поднимаем внешний рельеф выше безопасной отметки под обрывом
                // (запас считается по минимальной высоте кромки плато поблизости — прыжок не достанет).
                if (dPlatCell < 52f)
                {
                    float capBlend = 1f - Smooth(44f, 52f, dPlatCell);
                    float minSurf = StartPlateauSurfaceH(x, z);
                    for (int soz = -1; soz <= 1; soz++)
                    {
                        for (int sox = -1; sox <= 1; sox++)
                        {
                            if (sox == 0 && soz == 0) continue;
                            float s = StartPlateauSurfaceH(x + sox * 12f, z + soz * 12f);
                            if (s < minSurf) minSurf = s;
                        }
                    }
                    float cap = minSurf - 3.4f;
                    float capped = Mathf.Min(finalH, cap);
                    finalH = Mathf.Lerp(finalH, capped, capBlend);
                }
                outH[idx] = finalH;
            }
        }
        System.Array.Copy(outH, heights, n * n);
    }

    private static void ApplyRoadFlattening(float[] heights)
    {
        int n = HeightRes;
        float step = WorldSize / (n - 1);
        float[] original = (float[])heights.Clone();

        foreach (var road in _roads)
        {
            float halfR = road.HalfWidthRight > 0f ? road.HalfWidthRight : road.HalfWidth;
            float shoulderR = road.ShoulderRight >= 0f ? road.ShoulderRight : road.Shoulder;
            // запас под шаг сетки террейна: плоская полка справа доходит до кромки скалы без «зализа» внутрь дороги
            float shelfR = road.HalfWidthRight > 0f ? 0.45f : 0f;
            float maxDist = Mathf.Max(road.HalfWidth + road.Shoulder, halfR + shelfR + shoulderR);
            float[] vertexHeights = new float[road.Points.Length];
            for (int i = 0; i < road.Points.Length; i++)
            {
                if (road.Heights != null && i < road.Heights.Length)
                    vertexHeights[i] = road.Heights[i];
                else
                    vertexHeights[i] = SampleHeight(original, road.Points[i].x, road.Points[i].y);
            }

            for (int s = 0; s < road.Points.Length - 1; s++)
            {
                Vector2 a = road.Points[s];
                Vector2 b = road.Points[s + 1];
                float ha = vertexHeights[s];
                float hb = vertexHeights[s + 1];

                int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - maxDist) / step));
                int maxX = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + maxDist) / step));
                int minZ = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - maxDist) / step));
                int maxZ = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + maxDist) / step));

                Vector2 ab = b - a;
                float lenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);
                // правая нормаль к сегменту (в сторону горы для серпантина)
                float rnx = ab.y;
                float rnz = -ab.x;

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

                        float sideDot = (x - px) * rnx + (z - pz) * rnz;
                        float half = sideDot >= 0f ? halfR + shelfR : road.HalfWidth;
                        float shoulder = sideDot >= 0f ? shoulderR : road.Shoulder;
                        if (dist > half + shoulder) continue;

                        float targetH = Mathf.Lerp(ha, hb, t);
                        float weight = 1f - Smooth(half, half + shoulder, dist);
                        weight *= RoadFade(road, s, t);
                        // У серпантина с уширением к горе плоская полоса дороги должна быть строго ровной до кромки скалы
                        float blend = road.HalfWidthRight > 0f ? 1f : 0.96f;
                        int idx = iz * n + ix;
                        heights[idx] = Mathf.Lerp(heights[idx], targetH, weight * blend);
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
                if (dist > BankOuter) continue;

                float bed = 3.2f + (Fbm(x * 0.043f + 9f, z * 0.043f + 1f, 2) - 0.5f) * 0.8f;
                float carve = 1f - Smooth(BedHalf, BankOuter, dist);
                if (carve <= 0f) continue;
                int idx = iz * n + ix;
                float target = Mathf.Min(heights[idx], bed);
                heights[idx] = Mathf.Lerp(heights[idx], target, carve);
            }
        }
    }

    private static void ApplyBridgePads(float[] heights)
    {
        float cx = RiverX(BridgeZ);
        float lx = cx - 9f;
        while (lx > cx - 45f && SampleHeight(heights, lx, BridgeZ) < 11.0f) lx -= 0.25f;
        lx -= 0.6f;
        float rx = cx + 9f;
        while (rx < cx + 45f && SampleHeight(heights, rx, BridgeZ) < 11.0f) rx += 0.25f;
        rx += 0.6f;
        _bridgeXLeft = lx;
        _bridgeXRight = rx;
        _bridgeDeckY = 11.25f;
        FlattenCircle(heights, lx, BridgeZ, 3f, 8f, _bridgeDeckY - 0.07f);
        FlattenCircle(heights, rx, BridgeZ, 3f, 8f, _bridgeDeckY - 0.07f);
    }

    private static void FlattenCircle(float[] heights, float cx, float cz, float inner, float outer, float targetH)
    {
        int n = HeightRes;
        float step = WorldSize / (n - 1);
        int minX = Mathf.Max(0, Mathf.FloorToInt((cx - outer) / step));
        int maxX = Mathf.Min(n - 1, Mathf.CeilToInt((cx + outer) / step));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((cz - outer) / step));
        int maxZ = Mathf.Min(n - 1, Mathf.CeilToInt((cz + outer) / step));
        for (int iz = minZ; iz <= maxZ; iz++)
        {
            float z = iz * step;
            for (int ix = minX; ix <= maxX; ix++)
            {
                float x = ix * step;
                float d = Dist(x, z, cx, cz);
                if (d > outer) continue;
                float w = 1f - Smooth(inner, outer, d);
                int idx = iz * n + ix;
                heights[idx] = Mathf.Lerp(heights[idx], targetH, w * 0.95f);
            }
        }
    }

    // ============================================================
    // Alphamaps / details
    // ============================================================

    private static float CropFieldMask(float x, float z)
    {
        // Хаотичный, неровный посев: рваные края, проплешины и полосы, а не ровный овал
        float dx = (x - PField.x) / FieldRx;
        float dz = (z - PField.y) / FieldRz;
        float baseR = Mathf.Sqrt(dx * dx + dz * dz);
        if (baseR > 1.3f) return 0f;
        float warp = (Fbm(x * 0.028f + 11f, z * 0.028f + 7f, 3) - 0.5f) * 0.42f
                   + (Fbm(x * 0.08f + 3f, z * 0.08f + 5f, 2) - 0.5f) * 0.14f;
        float fieldMask = 1f - Smooth(0.72f, 0.95f, baseR + warp);
        if (fieldMask <= 0.001f) return 0f;
        float patches = Fbm(x * 0.055f + 21f, z * 0.055f + 14f, 3);
        float streak = 0.5f + 0.5f * Mathf.Sin(x * 0.55f + z * 0.18f + Mathf.PerlinNoise(x * 0.03f + 5f, z * 0.03f + 2f) * 3f);
        float grow = patches * 0.9f + streak * 0.1f;
        float crop = fieldMask * Smooth(0.34f, 0.5f, grow);
        float gap = Fbm(x * 0.115f + 41f, z * 0.115f + 23f, 2);
        crop *= 1f - Smooth(0.60f, 0.76f, gap) * 0.85f;
        return Mathf.Clamp01(crop);
    }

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
                float sandWeight = 1f - Smooth(BedHalf + 1f, BedHalf + 17f, riverDist);

                float dStart = Dist(x, z, PStart.x, PStart.y);
                float startWeight = Mathf.Clamp01(1f - Smooth(26f, 42f, dStart));
                float dHealer = Dist(x, z, PHealer.x, PHealer.y);
                float healerClearing = 1f - Smooth(26f, 54f, dHealer);
                float dTomb = Dist(x, z, PTomb.x, PTomb.y);
                float tombClearing = 1f - Smooth(5f, 14f, dTomb);
                float dVillage = Dist(x, z, PVillage.x, PVillage.y);
                float villageClearing = 1f - Smooth(26f, 46f, dVillage);

                float gT, gD;
                GroveProject(x, z, out gT, out gD);
                float gW = GroveHalfWidth(gT);
                float gEnd = 1f - Smooth(0.93f, 1f, gT);
                float groveInside = gT >= 0f ? (1f - Smooth(gW - 1.5f, gW + 3.5f, gD)) * gEnd : 0f;
                float groveRidge = gT >= 0f ? Smooth(gW - 2.5f, gW + 7f, gD) * (1f - Smooth(gW + 16f, gW + 32f, gD)) : 0f;

                float sx = (x - PSwamp.x) / SwampRx;
                float sz = (z - PSwamp.y) / SwampRz;
                float sr = Mathf.Sqrt(sx * sx + sz * sz);
                float swampPerturb = (Fbm(x * 0.0114f + 51f, z * 0.0114f + 23f, 3) - 0.5f) * 0.26f;
                float swampBaseMask = 1f - Smooth(0.86f, 1.06f, sr + swampPerturb);
                float swampWeight = swampBaseMask * 0.95f;

                float hCenter = SampleHeight(heights, x, z);
                float hummockGrass = swampBaseMask > 0.05f ? Smooth(7.65f, 8.9f, hCenter) : 0f;
                swampWeight *= (1f - hummockGrass * 0.30f);

                float forestWeight = (1f - Smooth(295f, 350f, x)) * (1f - Smooth(392f, 452f, z));
                forestWeight *= (1f - startWeight) * (1f - healerClearing) * (1f - tombClearing);
                forestWeight *= (1f - groveInside) * (1f - swampBaseMask) * (1f - villageClearing);
                forestWeight = Mathf.Clamp01(forestWeight * 0.9f);
                float darkMask = DarkPlateauMask(x, z);
                forestWeight = Mathf.Max(forestWeight, Mathf.Clamp01(darkMask * 0.94f));

                float fieldWeight = Mathf.Clamp01(Mathf.Max(startWeight * 0.85f, groveInside * 0.62f));
                float cropWeight = CropFieldMask(x, z);

                float hillMask;
                HillsAdd(x, z, out hillMask);
                float hillGrass = Mathf.Clamp01(hillMask * 0.8f);

                float hL = SampleHeight(heights, x - 2f, z);
                float hR = SampleHeight(heights, x + 2f, z);
                float hD = SampleHeight(heights, x, z - 2f);
                float hU = SampleHeight(heights, x, z + 2f);
                float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 4f;
                // Камень — на скальных уступах и осыпях, с растительными «проплешинами»,
                // чтобы гряды не превращались в сплошные серые полосы.
                float rockWeight = Smooth(0.62f, 1.15f, slope);
                rockWeight *= 0.70f + 0.30f * Fbm(x * 0.045f + 31f, z * 0.045f + 17f, 2);
                rockWeight = Mathf.Max(rockWeight, Smooth(68f, 82f, hCenter));
                rockWeight = Mathf.Max(rockWeight, groveRidge * 0.45f);
                float startDx = x - PStart.x;
                float startDz = z - PStart.y;
                float startSide = startDx * 0.79f + startDz * (-0.62f);
                if (startSide > 2f && dStart > 28f && dStart < 100f)
                    rockWeight = Mathf.Max(rockWeight, 0.35f * (1f - Smooth(70f, 100f, dStart)));
                // Скалистый склон горы к востоку от деревни
                float eastRampRock = EastMountainRampMask(x, z) * Smooth(646f, 676f, x) * 0.85f;
                rockWeight = Mathf.Max(rockWeight, eastRampRock);
                rockWeight = Mathf.Clamp01(rockWeight);

                sandWeight = Mathf.Max(sandWeight, startWeight * 0.07f);
                sandWeight = Mathf.Max(sandWeight, healerClearing * 0.12f);
                sandWeight = Mathf.Max(sandWeight, villageClearing * 0.22f);
                sandWeight = Mathf.Max(sandWeight, tombClearing * 0.45f);
                sandWeight = Mathf.Max(sandWeight, (1f - Smooth(BedHalf + 5f, BedHalf + 24f, riverDist)) * 0.45f);
                sandWeight = Mathf.Clamp01(sandWeight);

                float[] w = new float[layerCount];
                float remaining = 1f;

                // 5. Камень — приоритетно на крутых склонах, скалах и горах
                float take = Mathf.Clamp01(rockWeight * remaining);
                w[5] += take; remaining -= take;
                // 7. Спелое злаковое поле (большая часть поля)
                take = Mathf.Clamp01(cropWeight * remaining);
                w[7] += take; remaining -= take;
                // 1. Полевые цветы / лёгкая трава
                take = Mathf.Clamp01(fieldWeight * remaining);
                w[1] += take; remaining -= take;
                // 2. Лесная подстилка
                take = Mathf.Clamp01(forestWeight * remaining);
                w[2] += take; remaining -= take;
                // 3. Болотная жижа
                take = Mathf.Clamp01(swampWeight * remaining);
                w[3] += take; remaining -= take;
                // 6. Песок/берег
                take = Mathf.Clamp01(sandWeight * remaining);
                w[6] += take; remaining -= take;
                // 0. Трава (в т.ч. холмы)
                take = Mathf.Clamp01(Mathf.Max(hillGrass * 0.35f, 0f) * remaining);
                if (take > 0f) { w[0] += take; remaining -= take; }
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
        Texture2D grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/Grass_1_Billboard.png");
        Texture2D fern = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/Brake_Ferns_Bilboard.png");
        Texture2D daisy = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/White_Daisies_Bilboard.png");
        Texture2D lupine = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/Wild_Lupine_Bilboard.png");
        Texture2D cattail = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/Cattail_Bilboard.png");

        var prototypes = new List<DetailPrototype>();
        if (grassTex != null) prototypes.Add(MakeBillboardPrototype(grassTex, 0.65f, 1.15f, 0.45f, 0.85f, new Color(0.50f, 0.80f, 0.32f), new Color(0.72f, 0.76f, 0.36f)));
        if (grassTex != null) prototypes.Add(MakeBillboardPrototype(grassTex, 0.95f, 1.65f, 0.85f, 1.45f, new Color(0.42f, 0.72f, 0.28f), new Color(0.64f, 0.70f, 0.34f)));
        if (fern != null) prototypes.Add(MakeBillboardPrototype(fern, 0.8f, 1.6f, 0.6f, 1.2f));
        if (daisy != null) prototypes.Add(MakeBillboardPrototype(daisy, 0.55f, 1.1f, 0.45f, 0.95f));
        if (lupine != null) prototypes.Add(MakeBillboardPrototype(lupine, 0.55f, 1.1f, 0.55f, 1.05f));
        if (cattail != null) prototypes.Add(MakeBillboardPrototype(cattail, 0.8f, 1.5f, 0.9f, 1.8f));
        if (grassTex != null) prototypes.Add(MakeBillboardPrototype(grassTex, 1.0f, 1.8f, 1.05f, 1.95f, new Color(0.98f, 0.80f, 0.30f), new Color(0.86f, 0.62f, 0.20f)));
        data.detailPrototypes = prototypes.ToArray();

        int res = DetailRes;
        float cell = WorldSize / res;
        int[][,] layers = new int[prototypes.Count][,];
        for (int p = 0; p < prototypes.Count; p++) layers[p] = new int[res, res];
        System.Random rng = new System.Random(771);

        for (int dz = 0; dz < res; dz++)
        {
            float z = (dz + 0.5f) * cell;
            for (int dx = 0; dx < res; dx++)
            {
                float x = (dx + 0.5f) * cell;
                if (RoadWeight(x, z) > 0.12f) continue;
                float riverDist = Mathf.Abs(x - RiverX(z));
                float cellH = SampleHeight(heights, x, z);
                // Рогоз/камыш по кромке реки
                if (prototypes.Count > 5 && riverDist >= BedHalf - 2f && riverDist < BedHalf + 18f && cellH > 6.4f && cellH < 8.9f
                    && Fbm(x * 0.07f + 12f, z * 0.07f + 4f, 2) > 0.42f)
                    layers[5][dz, dx] = 1;
                if (riverDist < BedHalf + 4f) continue;

                float sx = (x - PSwamp.x) / SwampRx;
                float sz = (z - PSwamp.y) / SwampRz;
                float sr = Mathf.Sqrt(sx * sx + sz * sz);
                float swampPerturb = (Fbm(x * 0.0114f + 51f, z * 0.0114f + 23f, 3) - 0.5f) * 0.26f;
                float swampMask = 1f - Smooth(0.86f, 1.06f, sr + swampPerturb);
                // Рогоз по берегам болота, вокруг кочек и на илистых островках
                if (prototypes.Count > 5 && swampMask > 0.03f && cellH > 6.45f && cellH < 8.65f
                    && Fbm(x * 0.06f + 3f, z * 0.06f + 9f, 2) > 0.44f)
                    layers[5][dz, dx] = 2;
                bool inSwamp = swampMask > 0.3f;
                if (inSwamp && cellH < 7.45f) continue;

                float dStart = Dist(x, z, PStart.x, PStart.y);
                float startMeadow = 1f - Smooth(25f, 41f, dStart);
                float dTomb = Dist(x, z, PTomb.x, PTomb.y);
                if (dTomb < 6f) continue;
                float dHealer = Dist(x, z, PHealer.x, PHealer.y);
                float healerClearing = 1f - Smooth(26f, 54f, dHealer);
                float dVillage = Dist(x, z, PVillage.x, PVillage.y);
                float villageClearing = 1f - Smooth(26f, 46f, dVillage);

                float gT, gD;
                GroveProject(x, z, out gT, out gD);
                float gW = GroveHalfWidth(gT);
                float gEnd = 1f - Smooth(0.93f, 1f, gT);
                float groveInside = gT >= 0f ? (1f - Smooth(gW - 1.5f, gW + 3.5f, gD)) * gEnd : 0f;
                if (gT >= 0f && groveInside < 0.05f && gD > gW - 1.5f && gD < gW + 24f) continue;

                float hL = SampleHeight(heights, x - 2f, z);
                float hR = SampleHeight(heights, x + 2f, z);
                float hD = SampleHeight(heights, x, z - 2f);
                float hU = SampleHeight(heights, x, z + 2f);
                float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 4f;
                if (slope > 0.55f) continue;
                if (cellH > 58f) continue;

                // Спелое злаковое поле: густые золотые злаки вместо луговой травы и цветов
                float cropW = CropFieldMask(x, z);
                if (prototypes.Count > 6 && !inSwamp && cropW > 0.34f)
                {
                    float row = 0.80f + 0.22f * Mathf.Sin(x * 0.85f + z * 0.32f);
                    float cropPatch = 0.72f + 0.5f * Fbm(x * 0.026f + 31f, z * 0.026f + 17f, 2);
                    int wd = Mathf.Clamp(Mathf.RoundToInt(4.3f * row * cropPatch), 2, 4);
                    layers[6][dz, dx] = wd;
                    continue;
                }

                float fieldWeight = EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz);
                float forestWeight = (1f - Smooth(295f, 350f, x)) * (1f - Smooth(392f, 452f, z));
                forestWeight *= (1f - startMeadow) * (1f - healerClearing) * (1f - groveInside) * (1f - swampMask);
                forestWeight = Mathf.Clamp01(forestWeight);

                float hillMask;
                HillsAdd(x, z, out hillMask);
                float hillGrass = Mathf.Clamp01(hillMask * 1.1f);

                float hummockMeadow = inSwamp ? Smooth(7.45f, 8.55f, cellH) * 0.7f : 0f;
                float meadow = Mathf.Max(fieldWeight, startMeadow * 0.95f);
                meadow = Mathf.Max(meadow, groveInside * 0.85f);
                meadow = Mathf.Max(meadow, healerClearing * 0.55f);
                meadow = Mathf.Max(meadow, villageClearing * 0.35f);
                meadow = Mathf.Max(meadow, hillGrass * 0.55f);
                meadow = Mathf.Max(meadow, hummockMeadow);

                float patch = 0.72f + 0.65f * Fbm(x * 0.023f + 5f, z * 0.023f + 11f, 2);
                float densityBase;
                if (inSwamp) densityBase = 0.65f + 1.15f * hummockMeadow;
                else if (meadow > 0.3f) densityBase = 2f + 2f * meadow;
                else if (hillGrass > 0.1f) densityBase = 1.25f + 1.65f * hillGrass;
                else if (forestWeight > 0.35f) densityBase = 0.45f;
                else densityBase = 1.15f;
                int density = Mathf.Clamp(Mathf.RoundToInt(densityBase * patch), 0, 4);
                if (prototypes.Count > 0) layers[0][dz, dx] = density;

                float r = (float)rng.NextDouble();
                // Высокая трава-билборд
                if (prototypes.Count > 1 && !inSwamp && (meadow > 0.32f || hillGrass > 0.22f) && Fbm(x * 0.03f + 2f, z * 0.03f + 8f, 2) > 0.42f)
                    layers[1][dz, dx] = 1;
                // Папоротник — лес и опушки, немного на болотных кочках
                if (prototypes.Count > 2 && ((forestWeight > 0.32f && Fbm(x * 0.04f + 4f, z * 0.04f + 9f, 2) > 0.48f) || (inSwamp && cellH > 8.0f && Fbm(x * 0.05f + 1f, z * 0.05f + 6f, 2) > 0.58f)))
                    layers[2][dz, dx] = 1;
                // Ромашки — луга, Роща, старт, редкие пятна на холмах (но не на болоте)
                if (prototypes.Count > 3 && ((!inSwamp && meadow > 0.38f && Fbm(x * 0.045f + 2f, z * 0.045f + 7f, 2) > 0.42f) || (!inSwamp && hillGrass > 0.3f && Fbm(x * 0.05f + 6f, z * 0.05f + 3f, 2) > 0.58f)))
                    layers[3][dz, dx] = 1;
                // Люпины — луга, Роща, старт (не на болоте и не на вспаханном поле)
                if (prototypes.Count > 4 && !inSwamp && ((meadow > 0.5f && Fbm(x * 0.05f + 8f, z * 0.05f + 1f, 2) > 0.46f) || (startMeadow > 0.5f && r > 0.62f)))
                    layers[4][dz, dx] = 1;
            }
        }

        for (int p = 0; p < prototypes.Count; p++)
            data.SetDetailLayer(0, 0, p, layers[p]);
    }

    private static DetailPrototype MakeBillboardPrototype(Texture2D tex, float minW, float maxW, float minH, float maxH, Color? healthy = null, Color? dry = null)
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
            healthyColor = healthy ?? Color.white,
            dryColor = dry ?? new Color(0.82f, 0.82f, 0.55f),
            holeEdgePadding = 0.1f
        };
    }

    private static DetailPrototype MakeMeshDetailPrototype(GameObject prefab, float minW, float maxW, float minH, float maxH)
    {
        return new DetailPrototype
        {
            prototype = prefab,
            usePrototypeMesh = true,
            renderMode = DetailRenderMode.Grass,
            minWidth = minW,
            maxWidth = maxW,
            minHeight = minH,
            maxHeight = maxH,
            noiseSpread = 0.15f,
            healthyColor = Color.white,
            dryColor = new Color(0.88f, 0.88f, 0.68f),
            holeEdgePadding = 0.1f
        };
    }

    private static GameObject CreateGrassDetailPrefab()
    {
        string srcPath = PolytopeNature + "/Prefabs/Plants/PT_Grass_02.prefab";
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
        if (src == null) return null;
        GameObject temp = PrefabUtility.InstantiatePrefab(src) as GameObject;
        Mesh srcMesh = null;
        foreach (Transform t in temp.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.EndsWith("LOD0"))
            {
                var mf = t.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) { srcMesh = mf.sharedMesh; break; }
            }
        }
        if (srcMesh == null)
        {
            var mf = temp.GetComponentInChildren<MeshFilter>(true);
            if (mf != null) srcMesh = mf.sharedMesh;
        }
        if (srcMesh == null)
        {
            UnityEngine.Object.DestroyImmediate(temp);
            return null;
        }
        var mesh = UnityEngine.Object.Instantiate(srcMesh);
        mesh.name = "DetailGrassMesh";
        AssetDatabase.CreateAsset(mesh, OutputFolder + "/DetailGrassMesh.asset");

        var srcMat = AssetDatabase.LoadAssetAtPath<Material>(PolytopeNature + "/Sources/Materials/PT_Grass_Mat.mat");
        var urpMat = GetUrpConvertedMaterial(srcMat);

        var root = new GameObject("DetailGrass");
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = root.AddComponent<MeshRenderer>();
        mr.sharedMaterial = urpMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, OutputFolder + "/DetailGrass.prefab");
        UnityEngine.Object.DestroyImmediate(temp);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    // ============================================================
    // Water mesh
    // ============================================================

    private static Mesh CreateRiverWaterMesh(float[] heights)
    {
        int steps = 240;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float threshold = RiverWaterY + 1.0f;
        for (int i = 0; i <= steps; i++)
        {
            float z = (WorldSize * i) / steps;
            float cx = RiverX(z);
            float leftCross = FindWaterEdge(heights, cx, z, -1f, BedHalf - 2f, 38f, threshold);
            float rightCross = FindWaterEdge(heights, cx, z, 1f, BedHalf - 2f, 38f, threshold);
            float left = Mathf.Clamp(leftCross + 4.5f, 10f, 42f);
            float right = Mathf.Clamp(rightCross + 4.5f, 10f, 42f);
            verts.Add(new Vector3(cx - left, RiverWaterY, z));
            verts.Add(new Vector3(cx + right, RiverWaterY, z));
            uvs.Add(new Vector2(0f, z / 15f));
            uvs.Add(new Vector2(1f, z / 15f));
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

    private static float FindWaterEdge(float[] heights, float cx, float z, float sign, float startD, float maxD, float threshold)
    {
        float d = startD;
        while (d < maxD)
        {
            if (SampleHeight(heights, cx + sign * d, z) >= threshold) return d;
            d += 0.4f;
        }
        return maxD;
    }

    private static Mesh CreateSwampWaterMesh(float[] heights)
    {
        int segs = 96;
        float threshold = SwampWaterY + 0.8f;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        verts.Add(new Vector3(PSwamp.x, SwampWaterY, PSwamp.y));
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i <= segs; i++)
        {
            float a = (Mathf.PI * 2f * i) / segs;
            // Ищем внешний берег, двигаясь снаружи внутрь (внутренние островки игнорируем)
            float found = 1.38f;
            bool crossed = false;
            for (float rn = 1.4f; rn >= 0.18f; rn -= 0.02f)
            {
                float px = PSwamp.x + Mathf.Cos(a) * rn * SwampRx;
                float pz = PSwamp.y + Mathf.Sin(a) * rn * SwampRz;
                if (SampleHeight(heights, px, pz) < threshold)
                {
                    found = rn + 0.05f;
                    crossed = true;
                    break;
                }
            }
            if (!crossed) found = 1.38f;
            found = Mathf.Clamp(found, 0.3f, 1.38f);
            float x = PSwamp.x + Mathf.Cos(a) * found * SwampRx;
            float z = PSwamp.y + Mathf.Sin(a) * found * SwampRz;
            verts.Add(new Vector3(x, SwampWaterY, z));
            uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * found * 0.5f, 0.5f + Mathf.Sin(a) * found * 0.5f));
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
    // Vegetation, rocks, props
    // ============================================================

    private static GameObject LoadPrefab(string path)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (pf == null) Debug.LogWarning("[TestIslandTerrainBuilder] Префаб не найден: " + path);
        return pf;
    }

    private static Material GetUrpConvertedMaterial(Material src)
    {
        if (src == null) return null;
        string sh = src.shader != null ? src.shader.name : "";
        if (!sh.StartsWith("Polytope Studio")) return src;
        int id = src.GetInstanceID();
        Material cached;
        if (_urpMaterialCache.TryGetValue(id, out cached) && cached != null) return cached;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        bool vegetationWind = IsVegetationWindMaterialName(src.name);
        if (vegetationWind)
        {
            Shader wind = Shader.Find(VegetationWindShaderName);
            if (wind != null) lit = wind;
        }
        if (lit == null) lit = Shader.Find("Standard");
        var mat = new Material(lit);
        mat.name = "URP_" + src.name;

        Texture tex = null;
        if (src.HasProperty("_BaseTexture")) tex = src.GetTexture("_BaseTexture");
        if (tex == null && src.HasProperty("_BASETEXTURE")) tex = src.GetTexture("_BASETEXTURE");
        if (tex == null && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }

        bool cutout = sh.Contains("Foliage") || sh.Contains("Plants") || sh.Contains("Flowers")
                      || src.name.Contains("Leaves") || src.name.Contains("Poppy") || src.name.Contains("Grass");
        Color col = Color.white;
        if (src.name == "PT_Poppy_mat") col = new Color(1f, 0.22f, 0.16f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);

        if (cutout)
        {
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else
        {
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
        }
        mat.enableInstancing = true;
        if (vegetationWind && lit != null && lit.name == VegetationWindShaderName)
            ConfigureWindSettingsForMaterialName(mat, src.name);

        string safeName = src.name.Replace(" ", "_").Replace("/", "_");
        string path = OutputFolder + "/M_URP_" + safeName + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mat, path);
        _urpMaterialCache[id] = mat;
        return mat;
    }

    private static bool IsVegetationWindMaterialName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string lower = name.ToLowerInvariant();
        if (lower.Contains("mushroom")) return false;
        return lower.Contains("tree") || lower.Contains("pine") || lower.Contains("fruit")
            || lower.Contains("leaves") || lower.Contains("foliage") || lower.Contains("shrub")
            || lower.Contains("grass") || lower.Contains("flower") || lower.Contains("poppy")
            || lower.Contains("reed") || lower.Contains("plant") || lower.Contains("bush");
    }

    private static void ApplyVegetationWindSettings(Material m, float height, float amplitude, float flutter, float frequency, bool vertexWeight)
    {
        if (m == null) return;
        if (m.HasProperty("_WindHeight")) m.SetFloat("_WindHeight", height);
        if (m.HasProperty("_WindAmplitude")) m.SetFloat("_WindAmplitude", amplitude);
        if (m.HasProperty("_WindFlutter")) m.SetFloat("_WindFlutter", flutter);
        if (m.HasProperty("_WindFrequency")) m.SetFloat("_WindFrequency", frequency);
        if (m.HasProperty("_WindVertexWeight")) m.SetFloat("_WindVertexWeight", vertexWeight ? 1f : 0f);
    }

    private static bool ApplyGrassMeshWindData(Mesh mesh)
    {
        if (mesh == null) return false;
        int vertexCount = mesh.vertexCount;
        if (vertexCount == 0 || vertexCount % 4 != 0) return false;
        Vector3[] verts = mesh.vertices;
        Vector4[] wind = new Vector4[vertexCount];
        for (int i = 0; i < vertexCount; i += 4)
        {
            Vector3 v0 = verts[i];
            Vector3 v1 = verts[i + 1];
            Vector3 v2 = verts[i + 2];
            Vector3 v3 = verts[i + 3];
            float baseY = Mathf.Min(Mathf.Min(v0.y, v1.y), Mathf.Min(v2.y, v3.y));
            float topY = Mathf.Max(Mathf.Max(v0.y, v1.y), Mathf.Max(v2.y, v3.y));
            float invSpan = 1f / Mathf.Max(0.0001f, topY - baseY);
            float h = Mathf.Sin(v0.x * 12.9898f + v0.z * 78.233f) * 43758.5453f;
            float phase = h - Mathf.Floor(h);
            wind[i] = new Vector4(Mathf.Clamp01((v0.y - baseY) * invSpan), phase, 0f, 0f);
            wind[i + 1] = new Vector4(Mathf.Clamp01((v1.y - baseY) * invSpan), phase, 0f, 0f);
            wind[i + 2] = new Vector4(Mathf.Clamp01((v2.y - baseY) * invSpan), phase, 0f, 0f);
            wind[i + 3] = new Vector4(Mathf.Clamp01((v3.y - baseY) * invSpan), phase, 0f, 0f);
        }
        mesh.SetUVs(3, wind);
        return true;
    }

    private static void ConfigureWindSettingsForMaterialName(Material mat, string name)
    {
        string lower = name != null ? name.ToLowerInvariant() : "";
        if (lower.Contains("poppy") || lower.Contains("flower"))
        {
            ApplyVegetationWindSettings(mat, 1.1f, 0.24f, 0.72f, 1.3f, false);
        }
        else if (lower.Contains("shrub") || lower.Contains("generic_tree"))
        {
            ApplyVegetationWindSettings(mat, 4.0f, 0.34f, 0.58f, 1.05f, false);
        }
        else if (lower.Contains("pine"))
        {
            ApplyVegetationWindSettings(mat, 10.5f, 0.52f, 0.34f, 0.85f, false);
        }
        else if (lower.Contains("fruit"))
        {
            ApplyVegetationWindSettings(mat, 6.5f, 0.46f, 0.44f, 0.95f, false);
        }
        else
        {
            ApplyVegetationWindSettings(mat, 8.5f, 0.50f, 0.40f, 0.90f, false);
        }
    }

    private static void ConvertInstanceMaterials(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        foreach (var r in rs)
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m != null && m.shader != null && m.shader.name.StartsWith("Polytope Studio"))
                {
                    mats[i] = GetUrpConvertedMaterial(m);
                    changed = true;
                }
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private static void ApplyDarkMaterials(GameObject go, float mult = 0.68f)
    {
        if (go == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || m.shader == null) continue;
                int id = m.GetInstanceID();
                Material dm;
                if (!_darkMaterialCache.TryGetValue(id, out dm) || dm == null)
                {
                    dm = new Material(m);
                    dm.name = "M_Dark_" + m.name;
                    Color tint = new Color(mult, mult * 1.06f, mult * 1.01f, 1f);
                    if (dm.HasProperty("_BaseColor"))
                    {
                        Color c = dm.GetColor("_BaseColor");
                        dm.SetColor("_BaseColor", new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a));
                    }
                    else if (dm.HasProperty("_Color"))
                    {
                        Color c = dm.GetColor("_Color");
                        dm.SetColor("_Color", new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a));
                    }
                    dm.enableInstancing = true;
                    string safe = m.name.Replace(" ", "_").Replace("/", "_");
                    string path = OutputFolder + "/Dark/M_Dark_" + id + "_" + safe + ".mat";
                    var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (existing != null) AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(dm, path);
                    _darkMaterialCache[id] = dm;
                }
                mats[i] = dm;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private static void PlaceTreeDark(TreeSpec spec, float x, float z, System.Random rng, Transform parent, float scaleMultiplier = 1.5f)
    {
        var prefab = LoadPrefab(spec.Path);
        if (prefab == null) return;
        float scale = Mathf.Lerp(spec.MinScale, spec.MaxScale, (float)rng.NextDouble()) * scaleMultiplier;
        float yaw = (float)rng.NextDouble() * 360f;
        var go = PlacePrefab(prefab, new Vector2(x, z), yaw, scale, parent, true, !spec.Dead, 0.14f);
        if (go != null) ApplyDarkMaterials(go, 0.68f);
        _treeCount++;
    }

    private static GameObject PlacePrefab(GameObject prefab, Vector2 pos, float yaw, float scale, Transform parent, bool alignBottom, bool addTreeCollider = false, float sink = 0.05f, bool convertMaterials = true)
    {
        if (prefab == null) return null;
        var go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (go == null) return null;
        SceneManager.MoveGameObjectToScene(go, _buildScene);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, 0f, pos.y);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        if (convertMaterials) ConvertInstanceMaterials(go);

        float groundY = SampleHeight(_heightsMeters, pos.x, pos.y);
        if (alignBottom)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds();
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (has)
            {
                go.transform.position = new Vector3(pos.x, groundY - b.min.y - sink * scale, pos.y);
            }
            else
            {
                go.transform.position = new Vector3(pos.x, groundY, pos.y);
            }
        }
        else
        {
            go.transform.position = new Vector3(pos.x, groundY, pos.y);
        }

        if (addTreeCollider && go.GetComponentInChildren<Collider>() == null)
        {
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 2.0f, 0f);
            col.height = 4.0f;
            col.radius = 0.48f;
        }
        return go;
    }

    // ---------- Trees ----------

    private class TreeSpec
    {
        public string Path;
        public float MinScale;
        public float MaxScale;
        public float Weight;
        public bool Fruit;
        public bool Deciduous;
        public bool Dead;
        public bool Tall;
    }

    private static List<TreeSpec> BuildTreePool(string kind)
    {
        var list = new List<TreeSpec>();
        if (kind == "conifer")
        {
            list.Add(new TreeSpec { Path = NatureFolder + "Trees/Fir/Prefabs/UNS_Spruce_01.prefab", MinScale = 0.95f, MaxScale = 1.45f, Weight = 3.5f, Tall = true });
            list.Add(new TreeSpec { Path = PolytopeNature + "/Prefabs/Trees/PT_Pine_Tree_03_green.prefab", MinScale = 1.25f, MaxScale = 1.95f, Weight = 6.0f, Tall = true });
            list.Add(new TreeSpec { Path = NatureFolder + "Trees/Fir/Prefabs/UNS_Spruce_02.prefab", MinScale = 1.45f, MaxScale = 2.25f, Weight = 1.2f });
        }
        else if (kind == "deciduous")
        {
            list.Add(new TreeSpec { Path = SlavicFolder + "Nature/Tree/EA03_Nature_Tree_01b_PRE.prefab", MinScale = 0.9f, MaxScale = 1.25f, Weight = 2.8f, Deciduous = true });
            list.Add(new TreeSpec { Path = SlavicFolder + "Nature/Tree/EA03_Nature_Tree_02b_PRE.prefab", MinScale = 0.85f, MaxScale = 1.15f, Weight = 2.0f, Deciduous = true });
            list.Add(new TreeSpec { Path = SlavicFolder + "Nature/Tree/EA03_Nature_Tree_05a_PRE.prefab", MinScale = 0.9f, MaxScale = 1.25f, Weight = 2.4f, Deciduous = true });
        }
        else if (kind == "dead")
        {
            list.Add(new TreeSpec { Path = PolytopeNature + "/Prefabs/Trees/PT_Pine_Tree_03_dead.prefab", MinScale = 1.15f, MaxScale = 1.75f, Weight = 3.0f, Dead = true });
            list.Add(new TreeSpec { Path = PolytopeNature + "/Prefabs/Trees/PT_Fruit_Tree_01_dead.prefab", MinScale = 1.0f, MaxScale = 1.5f, Weight = 2.0f, Dead = true });
        }
        else if (kind == "fruit")
        {
            list.Add(new TreeSpec { Path = PolytopeNature + "/Prefabs/Trees/PT_Fruit_Tree_01_green.prefab", MinScale = 1.0f, MaxScale = 1.5f, Weight = 3.0f, Fruit = true, Deciduous = true });
            list.Add(new TreeSpec { Path = PolytopeNature + "/Prefabs/Trees/PT_Fruit_Tree_01_apples.prefab", MinScale = 1.0f, MaxScale = 1.5f, Weight = 2.0f, Fruit = true, Deciduous = true });
            list.Add(new TreeSpec { Path = PolytopeNature + "/Prefabs/Trees/PT_Fruit_Tree_01_pears.prefab", MinScale = 1.0f, MaxScale = 1.5f, Weight = 1.5f, Fruit = true, Deciduous = true });
            list.Add(new TreeSpec { Path = PolytopeNature + "/Prefabs/Trees/PT_Fruit_Tree_01_plums.prefab", MinScale = 1.0f, MaxScale = 1.5f, Weight = 1.5f, Fruit = true, Deciduous = true });
        }
        return list;
    }

    private static TreeSpec PickWeighted(List<TreeSpec> pool, System.Random rng)
    {
        float total = 0f;
        foreach (var t in pool) total += t.Weight;
        float r = (float)rng.NextDouble() * total;
        float acc = 0f;
        foreach (var t in pool)
        {
            acc += t.Weight;
            if (r <= acc) return t;
        }
        return pool[pool.Count - 1];
    }

    private static readonly List<Vector2> _treePositions = new List<Vector2>();

    private static bool TreeSpotFree(float x, float z, float minDist)
    {
        float minSq = minDist * minDist;
        for (int i = 0; i < _treePositions.Count; i++)
        {
            float dx = _treePositions[i].x - x;
            float dz = _treePositions[i].y - z;
            if (dx * dx + dz * dz < minSq) return false;
        }
        return true;
    }

    private static float ForestZoneWeight(float x, float z)
    {
        return (1f - Smooth(295f, 350f, x)) * (1f - Smooth(392f, 452f, z));
    }

    private static float ThicketWeight(float x, float z)
    {
        if (x > 305f || z > 415f) return 0f;
        float f = ForestZoneWeight(x, z);
        float n = Fbm(x * 0.025f + 41f, z * 0.025f + 17f, 3);
        return f * Smooth(0.18f, 0.58f, n);
    }

    private static bool CanPlaceTree(float x, float z, float[] heights, bool allowGrove, bool allowHills, bool allowFieldEdge)
    {
        if (x < 14f || x > WorldSize - 14f || z < 14f || z > WorldSize - 14f) return false;
        if (RoadDistance(new Vector2(x, z)) < 4.6f) return false;
        if (Dist(x, z, PStart.x, PStart.y) < 74f) return false;
        if (Dist(x, z, PTomb.x, PTomb.y) < 13f) return false;
        if (Dist(x, z, PHealer.x, PHealer.y) < 35f) return false;
        if (Dist(x, z, PVillage.x, PVillage.y) < 44f) return false;
        if (Dist(x, z, PGates.x, PGates.y) < 14f) return false;
        if (Dist(x, z, PCamp.x, PCamp.y) < 11f) return false;
        if (Dist(x, z, PAltar.x, PAltar.y) < 16f) return false;
        if (Mathf.Abs(x - RiverX(z)) < 26f) return false;
        if (Mathf.Abs(z - BridgeZ) < 16f && Mathf.Abs(x - RiverX(BridgeZ)) < 42f) return false;

        float sx = (x - PSwamp.x) / SwampRx;
        float sz = (z - PSwamp.y) / SwampRz;
        float sr = Mathf.Sqrt(sx * sx + sz * sz);
        if (sr < 1.1f) return false;

        float gT, gD;
        GroveProject(x, z, out gT, out gD);
        float gW = GroveHalfWidth(gT);
        bool insideGrove = gT >= 0f && gD < gW + 6f && gT < 0.95f;
        if (insideGrove && !allowGrove) return false;
        if (gT >= 0f && gD > gW + 4f && gD < gW + 30f && !allowGrove) return false;

        float field = EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz);
        if (field > 0.35f && !allowFieldEdge) return false;

        float h = SampleHeight(heights, x, z);
        if (h < 8.6f || h > 54f) return false;

        float hL = SampleHeight(heights, x - 3f, z);
        float hR = SampleHeight(heights, x + 3f, z);
        float hD = SampleHeight(heights, x, z - 3f);
        float hU = SampleHeight(heights, x, z + 3f);
        float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 6f;
        if (slope > 0.62f) return false;

        if (!allowHills && !allowGrove)
        {
            float hm;
            HillsAdd(x, z, out hm);
            if (hm > 0.22f) return false;
        }
        return true;
    }

    private static void ScatterTrees(float[] heights, Transform parent)
    {
        _treePositions.Clear();
        var conifers = BuildTreePool("conifer");
        var deciduous = BuildTreePool("deciduous");
        var dead = BuildTreePool("dead");
        var fruit = BuildTreePool("fruit");
        System.Random rng = new System.Random(1337);

        // 1. Дремучая чаща Глухого леса (запад и юго-запад)
        int thicketTarget = 500;
        int placed = 0;
        int attempts = 0;
        while (placed < thicketTarget && attempts < 90000)
        {
            attempts++;
            float x = 22f + (float)rng.NextDouble() * 290f;
            float z = 25f + (float)rng.NextDouble() * 400f;
            float tw = ThicketWeight(x, z);
            if (tw < 0.12f) continue;
            if (DarkPlateauMask(x, z) > 0.2f) continue;
            if (!TreeSpotFree(x, z, 3.0f)) continue;
            if (!CanPlaceTree(x, z, heights, false, false, false)) continue;
            // допускаем редкие поляны в чаще
            float patch = Fbm(x * 0.04f + 7f, z * 0.04f + 3f, 2);
            if (patch < 0.22f && rng.NextDouble() < 0.55) continue;

            double r = rng.NextDouble();
            TreeSpec spec;
            if (r < 0.72) spec = PickWeighted(conifers, rng);
            else if (r < 0.86) spec = PickWeighted(deciduous, rng);
            else if (r < 0.96) spec = PickWeighted(dead, rng);
            else spec = PickWeighted(conifers, rng);

            PlaceTree(spec, x, z, rng, parent);
            _treePositions.Add(new Vector2(x, z));
            placed++;
            _treeThicket++;
        }

        // 2. Общий лес по опушкам
        int forestTarget = 110;
        placed = 0;
        attempts = 0;
        while (placed < forestTarget && attempts < 18000)
        {
            attempts++;
            float x = 30f + (float)rng.NextDouble() * 305f;
            float z = 55f + (float)rng.NextDouble() * 395f;
            if (ThicketWeight(x, z) > 0.35f) continue;
            if (DarkPlateauMask(x, z) > 0.2f) continue;
            if (!TreeSpotFree(x, z, 5.2f)) continue;
            if (!CanPlaceTree(x, z, heights, false, false, true)) continue;
            double r = rng.NextDouble();
            TreeSpec spec;
            if (r < 0.48) spec = PickWeighted(conifers, rng);
            else if (r < 0.8) spec = PickWeighted(deciduous, rng);
            else if (r < 0.93) spec = PickWeighted(dead, rng);
            else spec = PickWeighted(fruit, rng);
            PlaceTree(spec, x, z, rng, parent);
            _treePositions.Add(new Vector2(x, z));
            placed++;
            _treeForest++;
        }

        // 2b. Тёмное лесное плато (красная область): густой лес, деревья в 1.5 раза выше
        int darkTarget = 280;
        placed = 0;
        attempts = 0;
        while (placed < darkTarget && attempts < 70000)
        {
            attempts++;
            float x = 14f + (float)rng.NextDouble() * 178f;
            float z = 296f + (float)rng.NextDouble() * 352f;
            if (DarkPlateauMask(x, z) < 0.32f) continue;
            if (RoadDistance(new Vector2(x, z)) < 3.5f) continue;
            if (!TreeSpotFree(x, z, 2.85f)) continue;
            if (!CanPlaceTree(x, z, heights, false, false, false)) continue;
            double r = rng.NextDouble();
            TreeSpec spec;
            if (r < 0.72) spec = PickWeighted(conifers, rng);
            else if (r < 0.85) spec = PickWeighted(deciduous, rng);
            else spec = PickWeighted(dead, rng);
            PlaceTreeDark(spec, x, z, rng, parent, 1.5f);
            _treePositions.Add(new Vector2(x, z));
            placed++;
            _treeDarkPlateau++;
        }

        // 3. Редкие деревья внутри Священной Рощи (по краям коридора)
        int groveTarget = 30;
        placed = 0;
        attempts = 0;
        while (placed < groveTarget && attempts < 4000)
        {
            attempts++;
            float t = 0.05f + (float)rng.NextDouble() * 0.86f;
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float tx, tz;
            GrovePointAt(t, out tx, out tz);
            float w = GroveHalfWidth(t);
            float off = w - 8f + (float)rng.NextDouble() * 5f;
            float nx = Mathf.Cos(0f), nz = 0f;
            GroveTangentAt(t, out nx, out nz);
            float px = tx + (-nz) * off * side;
            float pz = tz + (nx) * off * side;
            if (Dist(px, pz, PAltar.x, PAltar.y) < 16f) continue;
            if (Dist(px, pz, PGates.x, PGates.y) < 13f) continue;
            if (RoadDistance(new Vector2(px, pz)) < 4f) continue;
            if (!TreeSpotFree(px, pz, 4.5f)) continue;
            if (!CanPlaceTree(px, pz, heights, true, false, false)) continue;
            double r = rng.NextDouble();
            TreeSpec spec = r < 0.45 ? PickWeighted(deciduous, rng) : (r < 0.78 ? PickWeighted(conifers, rng) : PickWeighted(fruit, rng));
            PlaceTree(spec, px, pz, rng, parent);
            _treePositions.Add(new Vector2(px, pz));
            placed++;
            _treeGrove++;
        }

        // 4. Редкие деревья на холмах
        int hillTarget = 22;
        placed = 0;
        attempts = 0;
        while (placed < hillTarget && attempts < 5000)
        {
            attempts++;
            float x = 280f + (float)rng.NextDouble() * 390f;
            float z = 35f + (float)rng.NextDouble() * 290f;
            float hm;
            HillsAdd(x, z, out hm);
            if (hm < 0.22f) continue;
            if (!TreeSpotFree(x, z, 9f)) continue;
            if (RoadDistance(new Vector2(x, z)) < 6f) continue;
            if (Dist(x, z, PVillage.x, PVillage.y) < 50f) continue;
            if (!CanPlaceTree(x, z, heights, false, true, false)) continue;
            double r = rng.NextDouble();
            TreeSpec spec = r < 0.5 ? PickWeighted(deciduous, rng) : (r < 0.72 ? PickWeighted(conifers, rng) : PickWeighted(fruit, rng));
            PlaceTree(spec, x, z, rng, parent);
            _treePositions.Add(new Vector2(x, z));
            placed++;
            _treeHill++;
        }

        // 5. Деревья у деревни, поля и фруктовые
        int villageTarget = 20;
        placed = 0;
        attempts = 0;
        while (placed < villageTarget && attempts < 6000)
        {
            attempts++;
            float x = 480f + (float)rng.NextDouble() * 175f;
            float z = 300f + (float)rng.NextDouble() * 300f;
            if (Dist(x, z, PVillage.x, PVillage.y) < 55f) continue;
            if (Mathf.Abs(x - RiverX(z)) < 34f) continue;
            float field = EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz);
            if (field > 0.78f) continue;
            if (!TreeSpotFree(x, z, 7.5f)) continue;
            if (!CanPlaceTree(x, z, heights, false, false, true)) continue;
            double r = rng.NextDouble();
            TreeSpec spec = r < 0.62 ? PickWeighted(fruit, rng) : (r < 0.85 ? PickWeighted(deciduous, rng) : PickWeighted(conifers, rng));
            PlaceTree(spec, x, z, rng, parent);
            _treePositions.Add(new Vector2(x, z));
            placed++;
            _treeVillage++;
        }

        // 6. Редкие безлистые деревья на кочках и островках болота
        var deadForest = new List<GameObject>();
        foreach (var spec in dead)
        {
            var pf = LoadPrefab(spec.Path);
            if (pf != null) deadForest.Add(pf);
        }
        if (deadForest.Count > 0)
        {
            for (int hi = 1; hi < SwampHummocks.Length; hi++)
            {
                var hm = SwampHummocks[hi];
                if (IsNearSwampWalkway(hm.Pos.x, hm.Pos.y, 4.2f)) continue;
                if (rng.NextDouble() < 0.35) continue;
                var prefab = deadForest[rng.Next(0, deadForest.Count)];
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = hm.Radius * (0.25f + (float)rng.NextDouble() * 0.35f);
                float x = hm.Pos.x + Mathf.Sin(a) * rr;
                float z = hm.Pos.y + Mathf.Cos(a) * rr;
                if (IsNearSwampWalkway(x, z, 3.5f)) continue;
                float scale = 0.85f + (float)rng.NextDouble() * 0.48f;
                PlacePrefab(prefab, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.1f);
                _treeCount++;
            }
            // ещё несколько сухих стволов на случайных кочках внутри болота
            int extra = 0, tries = 0;
            while (extra < 8 && tries < 500)
            {
                tries++;
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = (float)rng.NextDouble() * 0.85f;
                float x = PSwamp.x + Mathf.Sin(a) * rr * SwampRx;
                float z = PSwamp.y + Mathf.Cos(a) * rr * SwampRz;
                if (Dist(x, z, PIdol.x, PIdol.y) < 15f) continue;
                if (IsNearSwampWalkway(x, z, 4f)) continue;
                if (SampleHeight(heights, x, z) < 7.75f) continue;
                var prefab = deadForest[rng.Next(0, deadForest.Count)];
                float scale = 0.8f + (float)rng.NextDouble() * 0.5f;
                PlacePrefab(prefab, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.1f);
                _treeCount++;
                extra++;
            }
        }

        // 7. Плотная лесная завеса вокруг врат Священной Рощи: скрывает врата с любой дальней точки,
        // оставляя открытым только проход по дороге, чтобы врата открывались при приближении.
        var gateScreenPool = new List<TreeSpec>
        {
            new TreeSpec { Path = NatureFolder + "Trees/Fir/Prefabs/UNS_Spruce_01.prefab", MinScale = 1.2f, MaxScale = 1.45f, Weight = 4.0f, Tall = true },
            new TreeSpec { Path = NatureFolder + "Trees/Fir/Prefabs/UNS_Spruce_02.prefab", MinScale = 1.8f, MaxScale = 2.25f, Weight = 3.0f, Tall = true },
            new TreeSpec { Path = PolytopeNature + "/Prefabs/Trees/PT_Pine_Tree_03_green.prefab", MinScale = 1.55f, MaxScale = 1.95f, Weight = 2.0f, Tall = true },
            new TreeSpec { Path = SlavicFolder + "Nature/Tree/EA03_Nature_Tree_02b_PRE.prefab", MinScale = 1.0f, MaxScale = 1.25f, Weight = 0.8f, Deciduous = true }
        };
        int gateScreenTarget = 94;
        int gatePlaced = 0;
        int gateAttempts = 0;
        while (gatePlaced < gateScreenTarget && gateAttempts < 12000)
        {
            gateAttempts++;
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float rr = 11.5f + (float)rng.NextDouble() * 21.5f; // design-радиус 11.5..33 (в мире ~9..26 м)
            float x = PGates.x + Mathf.Cos(ang) * rr;
            float z = PGates.y + Mathf.Sin(ang) * rr;
            if (RoadDistance(new Vector2(x, z)) < 4.6f) continue; // проход по дороге к вратам свободен
            if (Dist(x, z, PGates.x, PGates.y) < 11.5f) continue;
            if (!TreeSpotFree(x, z, 2.3f)) continue;
            float sx = (x - PSwamp.x) / SwampRx;
            float sz = (z - PSwamp.y) / SwampRz;
            // восточная дуга заходит на твёрдую кромку болота — это нужно, чтобы закрыть вид с востока
            if (Mathf.Sqrt(sx * sx + sz * sz) < 0.82f) continue;
            float groundH = SampleHeight(heights, x, z);
            if (groundH < 9.3f || groundH > 54f) continue;
            float hL = SampleHeight(heights, x - 3f, z);
            float hR = SampleHeight(heights, x + 3f, z);
            float hD = SampleHeight(heights, x, z - 3f);
            float hU = SampleHeight(heights, x, z + 3f);
            float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 6f;
            if (slope > 0.95f) continue;
            TreeSpec spec = PickWeighted(gateScreenPool, rng);
            PlaceTree(spec, x, z, rng, parent);
            _treePositions.Add(new Vector2(x, z));
            gatePlaced++;
            _treeGateScreen++;
        }
    }

    /// <summary>
    /// В тёмном лесу (локальный Volume на плато) убираем тени: объекты региона не отбрасывают
    /// и не получают тени, чтобы пол был мрачным и ровным, без световых пятен.
    /// </summary>
    private static int ApplyDarkPlateauShadowPolicy(Transform envRoot)
    {
        int changed = 0;
        if (envRoot == null) return 0;
        string[] groups = { "Trees", "Bushes", "Rocks", "ForestProps", "Reeds", "Flowers_Start" };
        foreach (string groupName in groups)
        {
            Transform group = envRoot.Find(groupName);
            if (group == null) continue;
            foreach (Transform item in group)
            {
                if (DarkPlateauMask(item.position.x, item.position.z) <= 0.1f) continue;
                foreach (var r in item.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    changed++;
                }
            }
        }
        return changed;
    }

    private static void PlaceTree(TreeSpec spec, float x, float z, System.Random rng, Transform parent)
    {
        var prefab = LoadPrefab(spec.Path);
        if (prefab == null) return;
        float scale = Mathf.Lerp(spec.MinScale, spec.MaxScale, (float)rng.NextDouble());
        float yaw = (float)rng.NextDouble() * 360f;
        PlacePrefab(prefab, new Vector2(x, z), yaw, scale, parent, true, !spec.Dead, 0.12f);
        _treeCount++;
    }

    // ---------- Bushes ----------

    private static void ScatterBushes(float[] heights, Transform parent)
    {
        var pool = new List<GameObject>();
        string[] paths =
        {
            SlavicFolder + "Nature/Bushes/EA03_Nature_Bush_01a_PRE.prefab",
            SlavicFolder + "Nature/Bushes/EA03_Nature_Bush_01b_PRE.prefab",
            SlavicFolder + "Nature/Bushes/EA03_Nature_Bush_02a_PRE.prefab",
            SlavicFolder + "Nature/Bushes/EA03_Nature_Bush_03a_PRE.prefab",
            SlavicFolder + "Nature/Bushes/EA03_Nature_Bush_03b_PRE.prefab",
            SlavicFolder + "Nature/Bushes/EA03_Nature_Bush_04a_PRE.prefab",
            NatureFolder + "Vegetation/Bushes/Prefabs/UNS_Bush.prefab",
            PolytopeNature + "/Prefabs/Shrubs/PT_Generic_Shrub_01_green.prefab",
            PolytopeNature + "/Prefabs/Shrubs/PT_Generic_Shrub_01_dead.prefab"
        };
        foreach (var p in paths) { var pf = LoadPrefab(p); if (pf != null) pool.Add(pf); }
        if (pool.Count == 0) return;

        System.Random rng = new System.Random(4242);
        int target = 220;
        int placed = 0;
        int attempts = 0;
        while (placed < target && attempts < 15000)
        {
            attempts++;
            float x = 18f + (float)rng.NextDouble() * (WorldSize - 36f);
            float z = 18f + (float)rng.NextDouble() * (WorldSize - 36f);
            if (RoadDistance(new Vector2(x, z)) < 3.8f) continue;
            if (Dist(x, z, PStart.x, PStart.y) < 25f) continue;
            if (Dist(x, z, PHealer.x, PHealer.y) < 26f) continue;
            if (Dist(x, z, PVillage.x, PVillage.y) < 34f) continue;
            if (Dist(x, z, PGates.x, PGates.y) < 9f) continue;
            if (Dist(x, z, PCamp.x, PCamp.y) < 7f) continue;
            if (Dist(x, z, PAltar.x, PAltar.y) < 9f) continue;
            if (Dist(x, z, PTomb.x, PTomb.y) < 9f) continue;
            if (Mathf.Abs(x - RiverX(z)) < 22f) continue;
            if (Mathf.Abs(z - BridgeZ) < 14f && Mathf.Abs(x - RiverX(BridgeZ)) < 40f) continue;
            float sx = (x - PSwamp.x) / SwampRx;
            float sz = (z - PSwamp.y) / SwampRz;
            float sr = Mathf.Sqrt(sx * sx + sz * sz);
            if (sr < 0.94f) continue;

            float gT, gD;
            GroveProject(x, z, out gT, out gD);
            float gW = GroveHalfWidth(gT);
            if (gT >= 0f && gD > gW - 6f && gD < gW + 8f) continue;
            if (gT >= 0f && gD < gW - 6f && gD < 8f) continue;

            float field = EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz);
            float forest = ForestZoneWeight(x, z);
            float darkArea = DarkPlateauMask(x, z);
            if (field > 0.35f && rng.NextDouble() > 0.16) continue;
            if (darkArea > 0.3f)
            {
                if (rng.NextDouble() > 0.5) continue;
            }
            else if (forest < 0.25f && field < 0.3f && rng.NextDouble() > 0.28) continue;

            float h = SampleHeight(heights, x, z);
            if (h < 8.4f || h > 52f) continue;
            float hL = SampleHeight(heights, x - 3f, z);
            float hR = SampleHeight(heights, x + 3f, z);
            float hD = SampleHeight(heights, x, z - 3f);
            float hU = SampleHeight(heights, x, z + 3f);
            float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 6f;
            if (slope > 0.6f) continue;

            GameObject pf = pool[rng.Next(0, pool.Count)];
            float scale = 0.75f + (float)rng.NextDouble() * 0.8f;
            var bushGo = PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.08f);
            if (bushGo != null && darkArea > 0.3f) ApplyDarkMaterials(bushGo, 0.62f);
            placed++;
            _bushCount++;
        }

        // Кусты на холмистых краях стартового плато (вне чистой стартовой зоны и вне дороги)
        int plateauBushes = 0, plateauAttempts = 0;
        while (plateauBushes < 11 && plateauAttempts < 2000)
        {
            plateauAttempts++;
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float radius = 14f + (float)rng.NextDouble() * 17f;
            float x = PStart.x + Mathf.Cos(a) * radius;
            float z = PStart.y + Mathf.Sin(a) * radius;
            if (RoadDistance(new Vector2(x, z)) < 4.8f) continue;
            float dPlatBush = StartPlateauDPlat(x, z);
            if (dPlatBush > StartPlateauTopEdge - 2f) continue;
            float h = SampleHeight(heights, x, z);
            if (h < 41f || h > 54f) continue;
            float hL = SampleHeight(heights, x - 2f, z);
            float hR = SampleHeight(heights, x + 2f, z);
            float hD = SampleHeight(heights, x, z - 2f);
            float hU = SampleHeight(heights, x, z + 2f);
            float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 4f;
            if (slope > 0.62f) continue;
            GameObject pf = pool[rng.Next(0, pool.Count)];
            float scale = 0.5f + (float)rng.NextDouble() * 0.45f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.1f);
            plateauBushes++;
            _bushCount++;
        }
    }

    // ---------- Rocks ----------

    private static void ScatterRocks(float[] heights, Transform parent)
    {
        var cliffPool = new List<GameObject>();
        var standardPool = new List<GameObject>();
        var tinyPool = new List<GameObject>();

        string[] cliffPaths =
        {
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_01.prefab",
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_02.prefab",
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_03.prefab",
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_04.prefab",
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_05.prefab"
        };
        string[] standardPaths =
        {
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_01.prefab",
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_02.prefab",
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_03.prefab",
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_04.prefab",
            NatureFolder + "Rocks/Forest/Prefabs/UNS_Standard_Rock_05.prefab"
        };
        string[] tinyPaths =
        {
            NatureFolder + "Rocks/River/Prefabs/UNS_Tiny_Rock_01.prefab",
            NatureFolder + "Rocks/River/Prefabs/UNS_Tiny_Rock_02.prefab",
            NatureFolder + "Rocks/River/Prefabs/UNS_Tiny_Rock_03.prefab",
            NatureFolder + "Rocks/River/Prefabs/UNS_Tiny_Rock_04.prefab",
            NatureFolder + "Rocks/River/Prefabs/UNS_Tiny_Rock_05.prefab"
        };
        foreach (var p in cliffPaths) { var pf = LoadPrefab(p); if (pf != null) cliffPool.Add(pf); }
        foreach (var p in standardPaths) { var pf = LoadPrefab(p); if (pf != null) standardPool.Add(pf); }
        foreach (var p in tinyPaths) { var pf = LoadPrefab(p); if (pf != null) tinyPool.Add(pf); }
        if (cliffPool.Count == 0) return;

        System.Random rng = new System.Random(9001);

        // 1. Скалы у обрыва стартового плато (только на обращённой к лесу стороне)
        int startCliffRocks = 0, startAttempts = 0;
        while (startCliffRocks < 20 && startAttempts < 300)
        {
            startAttempts++;
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dx = Mathf.Sin(a), dz = Mathf.Cos(a);
            float side = dx * 0.79f + dz * (-0.62f);
            if (side > -0.12f) continue;
            float radius = 38f + (float)rng.NextDouble() * 10f;
            float x = PStart.x + dx * radius;
            float z = PStart.y + dz * radius;
            if (RoadDistance(new Vector2(x, z)) < 4.6f) continue;
            if (Dist(x, z, PTomb.x, PTomb.y) < 12f) continue;
            var pf = cliffPool[rng.Next(0, cliffPool.Count)];
            float scale = 0.8f + (float)rng.NextDouble() * 0.95f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.75f);
            _rockCount++;
            startCliffRocks++;
        }
        for (int i = 0; i < 14; i++)
        {
            float a = (float)Mathf.PI * 2f * (i + (float)rng.NextDouble() * 0.6f) / 14f;
            float radius = 22f + (float)rng.NextDouble() * 9f;
            float x = PStart.x + Mathf.Sin(a) * radius;
            float z = PStart.y + Mathf.Cos(a) * radius;
            if (Dist(x, z, PStart.x, PStart.y) < 9f) continue;
            if (RoadDistance(new Vector2(x, z)) < 3.8f) continue;
            var pf = standardPool[rng.Next(0, standardPool.Count)];
            float scale = 0.45f + (float)rng.NextDouble() * 0.65f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.25f);
            _rockCount++;
        }

        // 2. Скалы вдоль серпантина
        var serpentine = _roads[0];
        for (int i = 1; i < serpentine.Points.Length - 1; i++)
        {
            Vector2 a = serpentine.Points[i - 1];
            Vector2 b = serpentine.Points[i + 1];
            Vector2 tang = (b - a).normalized;
            Vector2 perp = new Vector2(tang.y, -tang.x);
            Vector2 p = serpentine.Points[i];
            for (int sideSign = -1; sideSign <= 1; sideSign += 2)
            {
                if (rng.NextDouble() > 0.8) continue;
                float offset = sideSign > 0 ? 5.0f + (float)rng.NextDouble() * 3.4f : 5.3f + (float)rng.NextDouble() * 4.5f;
                float x = p.x + perp.x * offset * sideSign;
                float z = p.y + perp.y * offset * sideSign;
                if (RoadDistance(new Vector2(x, z)) < (sideSign > 0 ? 3.6f : 4.5f)) continue;
                var pf = sideSign < 0 ? cliffPool[rng.Next(0, cliffPool.Count)] : standardPool[rng.Next(0, standardPool.Count)];
                float scale = sideSign > 0 ? 0.65f + (float)rng.NextDouble() * 0.75f : 0.5f + (float)rng.NextDouble() * 0.6f;
                PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.75f);
                _rockCount++;
            }
        }

        // 3. Скалы по краям гряд Рощи
        int groveRocks = 0, attempts = 0;
        while (groveRocks < 40 && attempts < 900)
        {
            attempts++;
            float t = 0.03f + (float)rng.NextDouble() * 0.94f;
            float tx, tz;
            GrovePointAt(t, out tx, out tz);
            float nx, nz;
            GroveTangentAt(t, out nx, out nz);
            float w = GroveHalfWidth(t);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float off = w + (float)rng.NextDouble() * 14f;
            float x = tx + (-nz) * off * side;
            float z = tz + nx * off * side;
            if (RoadDistance(new Vector2(x, z)) < 3.2f) continue;
            var pf = cliffPool[rng.Next(0, cliffPool.Count)];
            float scale = 0.65f + (float)rng.NextDouble() * 0.85f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.9f);
            _rockCount++;
            groveRocks++;
        }

        // 4b. Пара крупных камней у могилы Паскуды
        Vector2[] tombRockOffsets = { new Vector2(-2.6f, 1.6f), new Vector2(2.8f, 1.9f), new Vector2(-2.2f, -1.4f), new Vector2(2.4f, -1.8f) };
        for (int i = 0; i < tombRockOffsets.Length; i++)
        {
            var pf = standardPool[rng.Next(0, standardPool.Count)];
            float scale = 0.55f + (float)rng.NextDouble() * 0.35f;
            PlacePrefab(pf, new Vector2(PTomb.x + tombRockOffsets[i].x, PTomb.y + tombRockOffsets[i].y), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.35f);
            _rockCount++;
        }

        // 4. Валуны и скальные выходы на холмах
        int hillRocks = 0;
        attempts = 0;
        while (hillRocks < 52 && attempts < 1800)
        {
            attempts++;
            float x = 280f + (float)rng.NextDouble() * 390f;
            float z = 35f + (float)rng.NextDouble() * 300f;
            float hm;
            HillsAdd(x, z, out hm);
            if (hm < 0.2f) continue;
            if (RoadDistance(new Vector2(x, z)) < 4f) continue;
            if (Dist(x, z, PVillage.x, PVillage.y) < 38f) continue;
            if (Mathf.Abs(x - RiverX(z)) < 26f) continue;
            var pf = standardPool[rng.Next(0, standardPool.Count)];
            float scale = 0.9f + (float)rng.NextDouble() * 1.5f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.22f);
            _rockCount++;
            hillRocks++;
        }
        // Кластеры скальных образований на вершинах холмов
        Vector2[] hillPeaks =
        {
            new Vector2(330f, 170f), new Vector2(405f, 110f), new Vector2(360f, 68f),
            new Vector2(320f, 262f), new Vector2(420f, 252f), new Vector2(470f, 158f),
            new Vector2(555f, 120f), new Vector2(628f, 192f), new Vector2(648f, 80f),
            new Vector2(540f, 222f), new Vector2(300f, 300f)
        };
        for (int hi = 0; hi < hillPeaks.Length; hi++)
        {
            Vector2 peak = hillPeaks[hi];
            int count = 4 + rng.Next(0, 2);
            for (int i = 0; i < count; i++)
            {
                float a = ((float)rng.NextDouble() - 0.5f) * Mathf.PI * 2f;
                float rr = 4f + (float)rng.NextDouble() * 24f;
                float x = peak.x + Mathf.Sin(a) * rr;
                float z = peak.y + Mathf.Cos(a) * rr * 0.85f;
                if (RoadDistance(new Vector2(x, z)) < 4f) continue;
                if (Dist(x, z, PVillage.x, PVillage.y) < 36f) continue;
                if (Mathf.Abs(x - RiverX(z)) < 26f) continue;
                if (Dist(x, z, PField.x, PField.y) < 90f) continue;
                var pf = standardPool[rng.Next(0, standardPool.Count)];
                float scale = 1.1f + (float)rng.NextDouble() * 1.5f;
                PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.32f);
                _rockCount++;
            }
        }
        // Валуны на общем горном основании к западу от Рощи
        int baseRocks = 0;
        attempts = 0;
        while (baseRocks < 24 && attempts < 400)
        {
            attempts++;
            float x = 25f + (float)rng.NextDouble() * 190f;
            float z = 280f + (float)rng.NextDouble() * 330f;
            float h = SampleHeight(heights, x, z);
            if (h < 34f || h > 76f) continue;
            if (RoadDistance(new Vector2(x, z)) < 4f) continue;
            if (Dist(x, z, PHealer.x, PHealer.y) < 38f) continue;
            var pf = standardPool[rng.Next(0, standardPool.Count)];
            float scale = 0.8f + (float)rng.NextDouble() * 1.4f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.45f);
            _rockCount++;
            baseRocks++;
        }
        int fieldRocks = 0;
        attempts = 0;
        while (fieldRocks < 12 && attempts < 500)
        {
            attempts++;
            float x = PField.x + ((float)rng.NextDouble() * 2f - 1f) * FieldRx * 0.9f;
            float z = PField.y + ((float)rng.NextDouble() * 2f - 1f) * FieldRz * 0.9f;
            if (EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz) < 0.3f) continue;
            if (RoadDistance(new Vector2(x, z)) < 4f) continue;
            var pf = standardPool[rng.Next(0, standardPool.Count)];
            float scale = 0.5f + (float)rng.NextDouble() * 0.8f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.15f);
            _rockCount++;
            fieldRocks++;
        }

        // 5. Камни вдоль реки и болота
        int riverRocks = 0;
        attempts = 0;
        while (riverRocks < 58 && attempts < 1200)
        {
            attempts++;
            float z = 25f + (float)rng.NextDouble() * 650f;
            float cx = RiverX(z);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float offset = (float)rng.NextDouble() * 22f;
            float x = cx + side * (6f + offset);
            if (Mathf.Abs(z - BridgeZ) < 6f && offset < 10f) continue;
            float h = SampleHeight(heights, x, z);
            if (h > 11.5f) continue;
            bool tiny = rng.NextDouble() < 0.55;
            var pf = tiny ? tinyPool[rng.Next(0, tinyPool.Count)] : standardPool[rng.Next(0, standardPool.Count)];
            float scale = tiny ? 2.0f + (float)rng.NextDouble() * 3.0f : 0.45f + (float)rng.NextDouble() * 0.75f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, tiny ? 0.1f : 0.25f);
            _rockCount++;
            riverRocks++;
        }

        int swampRocks = 0;
        attempts = 0;
        while (swampRocks < 26 && attempts < 700)
        {
            attempts++;
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float rn = 0.55f + (float)rng.NextDouble() * 0.5f;
            float x = PSwamp.x + Mathf.Cos(a) * rn * SwampRx;
            float z = PSwamp.y + Mathf.Sin(a) * rn * SwampRz;
            float h = SampleHeight(heights, x, z);
            if (h < 6.4f || h > 9.8f) continue;
            if (Dist(x, z, PIdol.x, PIdol.y) < 16f) continue;
            if (IsNearSwampWalkway(x, z, 1.5f)) continue;
            var pf = standardPool[rng.Next(0, standardPool.Count)];
            float scale = 0.4f + (float)rng.NextDouble() * 0.7f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.2f);
            _rockCount++;
            swampRocks++;
        }

        // 6. Валуны на холмистых краях стартового плато (вне чистой стартовой зоны)
        int plateauBoulders = 0;
        attempts = 0;
        while (plateauBoulders < 12 && attempts < 500)
        {
            attempts++;
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float radius = 16.5f + (float)rng.NextDouble() * 14.5f;
            float x = PStart.x + Mathf.Cos(a) * radius;
            float z = PStart.y + Mathf.Sin(a) * radius;
            if (Dist(x, z, PStart.x, PStart.y) < 16f) continue;
            if (RoadDistance(new Vector2(x, z)) < 5.2f) continue;
            float h = SampleHeight(heights, x, z);
            if (h < 44f || h > 51f) continue;
            float hL = SampleHeight(heights, x - 2f, z);
            float hR = SampleHeight(heights, x + 2f, z);
            float hD = SampleHeight(heights, x, z - 2f);
            float hU = SampleHeight(heights, x, z + 2f);
            float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 4f;
            if (slope > 0.55f) continue;
            var pf = standardPool[rng.Next(0, standardPool.Count)];
            float scale = 0.55f + (float)rng.NextDouble() * 0.85f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.3f);
            _rockCount++;
            plateauBoulders++;
        }

        // 7. Камни и валуны на скалистом склоне горы к востоку от деревни
        int eastRocks = 0;
        attempts = 0;
        while (eastRocks < 30 && attempts < 1400)
        {
            attempts++;
            float x = 648f + (float)rng.NextDouble() * 44f;
            float z = 230f + (float)rng.NextDouble() * 210f;
            if (EastMountainRampMask(x, z) < 0.6f) continue;
            float h = SampleHeight(heights, x, z);
            if (h < 16f || h > 60f) continue;
            if (RoadDistance(new Vector2(x, z)) < 4.6f) continue;
            if (Dist(x, z, PVillage.x, PVillage.y) < 42f) continue;
            var pf = standardPool[rng.Next(0, standardPool.Count)];
            float scale = 0.9f + (float)rng.NextDouble() * 1.35f;
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.4f);
            _rockCount++;
            eastRocks++;
        }
    }

    // ---------- Forest / field props ----------

    private static void ScatterForestProps(float[] heights, Transform parent)
    {
        var stumpPool = new List<GameObject>();
        var logPool = new List<GameObject>();
        var branchPool = new List<GameObject>();
        var mushroomPool = new List<GameObject>();

        string[] stumpPaths =
        {
            NatureFolder + "Props/Logs/Prefabs/UNS_Stump.prefab",
            PolytopeNature + "/Prefabs/Trees/PT_Pine_Tree_03_stump.prefab",
            PolytopeNature + "/Prefabs/Trees/PT_Fruit_Tree_01_stump.prefab",
            SlavicFolder + "Prop/Carpentry/EA03_Prop_Tool_Stump_02a_PRE.prefab"
        };
        string[] logPaths =
        {
            NatureFolder + "Props/Logs/Prefabs/UNS_Log.prefab",
            PolytopeNature + "/Prefabs/Trees/PT_Pine_Tree_03_logs.prefab",
            PolytopeNature + "/Prefabs/Trees/PT_Fruit_Tree_01_logs.prefab"
        };
        string[] branchPaths =
        {
            NatureFolder + "Props/Branches/Prefabs/UNS_Branch.prefab",
            SlavicFolder + "Prop/Carpentry/EA03_Prop_Brushwood_03a_PRE.prefab"
        };
        string[] mushroomPaths =
        {
            NatureFolder + "Vegetation/Mushrooms/Prefabs/UNS_Mushroom_Patch.prefab",
            PolytopeNature + "/Prefabs/Mushrooms/PT_Caesars_Mushroom_01.prefab"
        };
        foreach (var p in stumpPaths) { var pf = LoadPrefab(p); if (pf != null) stumpPool.Add(pf); }
        foreach (var p in logPaths) { var pf = LoadPrefab(p); if (pf != null) logPool.Add(pf); }
        foreach (var p in branchPaths) { var pf = LoadPrefab(p); if (pf != null) branchPool.Add(pf); }
        foreach (var p in mushroomPaths) { var pf = LoadPrefab(p); if (pf != null) mushroomPool.Add(pf); }

        System.Random rng = new System.Random(5511);

        ScatterPropGroup(stumpPool, 54, rng, parent, (x, z) => true, 0.75f, 1.45f, 0.05f);
        ScatterPropGroup(logPool, 32, rng, parent, (x, z) => true, 0.85f, 1.5f, 0.12f);
        ScatterPropGroup(branchPool, 42, rng, parent, (x, z) => true, 0.9f, 1.8f, 0.02f);
        ScatterPropGroup(mushroomPool, 58, rng, parent, (x, z) => true, 0.9f, 1.8f, 0.02f);

        // Отдельно: немного пней/брёвен/веток на полях и холмах
        ScatterPropGroup(stumpPool, 18, rng, parent, (x, z) =>
        {
            return EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz) > 0.35f || IsOnHill(x, z);
        }, 0.7f, 1.25f, 0.05f);
        ScatterPropGroup(logPool, 9, rng, parent, (x, z) =>
        {
            return EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz) > 0.35f || IsOnHill(x, z);
        }, 0.8f, 1.3f, 0.12f);
        ScatterPropGroup(branchPool, 14, rng, parent, (x, z) =>
        {
            return EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz) > 0.35f || IsOnHill(x, z);
        }, 0.9f, 1.6f, 0.02f);
        ScatterPropGroup(mushroomPool, 12, rng, parent, (x, z) =>
        {
            return EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz) > 0.35f || IsOnHill(x, z);
        }, 0.9f, 1.6f, 0.02f);

        // Дополнительный валежник/грибы/пни в тёмном лесу на плато
        ScatterPropGroup(stumpPool, 16, rng, parent, (x, z) => DarkPlateauMask(x, z) > 0.35f, 0.8f, 1.5f, 0.05f);
        ScatterPropGroup(logPool, 13, rng, parent, (x, z) => DarkPlateauMask(x, z) > 0.35f, 0.9f, 1.6f, 0.12f);
        ScatterPropGroup(branchPool, 18, rng, parent, (x, z) => DarkPlateauMask(x, z) > 0.35f, 0.9f, 1.8f, 0.02f);
        ScatterPropGroup(mushroomPool, 17, rng, parent, (x, z) => DarkPlateauMask(x, z) > 0.35f, 0.9f, 1.8f, 0.02f);
    }

    private static bool IsOnHill(float x, float z)
    {
        float hm;
        HillsAdd(x, z, out hm);
        return hm > 0.22f;
    }

    private static void ScatterPropGroup(List<GameObject> pool, int target, System.Random rng, Transform parent, Func<float, float, bool> zoneFilter, float minScale, float maxScale, float sink)
    {
        if (pool.Count == 0) return;
        int placed = 0;
        int attempts = 0;
        while (placed < target && attempts < target * 40)
        {
            attempts++;
            float x = 25f + (float)rng.NextDouble() * (WorldSize - 50f);
            float z = 25f + (float)rng.NextDouble() * (WorldSize - 50f);
            if (RoadDistance(new Vector2(x, z)) < 3.2f) continue;
            if (Dist(x, z, PStart.x, PStart.y) < 24f) continue;
            if (Dist(x, z, PHealer.x, PHealer.y) < 24f) continue;
            if (Dist(x, z, PVillage.x, PVillage.y) < 28f) continue;
            if (Dist(x, z, PGates.x, PGates.y) < 8f) continue;
            if (Dist(x, z, PCamp.x, PCamp.y) < 7f) continue;
            if (Dist(x, z, PAltar.x, PAltar.y) < 9f) continue;
            if (Dist(x, z, PTomb.x, PTomb.y) < 8f) continue;
            if (Mathf.Abs(x - RiverX(z)) < 26f) continue;
            if (Mathf.Abs(z - BridgeZ) < 14f && Mathf.Abs(x - RiverX(BridgeZ)) < 40f) continue;
            if (IsNearSwampWalkway(x, z, 1.5f)) continue;
            float sx = (x - PSwamp.x) / SwampRx;
            float sz = (z - PSwamp.y) / SwampRz;
            if (Mathf.Sqrt(sx * sx + sz * sz) < 1.02f) continue;
            if (!zoneFilter(x, z)) continue;

            float field = EllipseMask(x, z, PField.x, PField.y, FieldRx, FieldRz);
            float forest = ForestZoneWeight(x, z);
            bool darkSpot = DarkPlateauMask(x, z) > 0.3f;
            bool forestSpot = forest > 0.3f || darkSpot;
            bool fieldSpot = field > 0.35f || IsOnHill(x, z);
            if (!forestSpot && !fieldSpot) continue;
            if (forestSpot && fieldSpot && rng.NextDouble() < 0.5) continue;

            float h = SampleHeight(_heightsMeters, x, z);
            if (h < 8.5f || h > 50f) continue;
            float hL = SampleHeight(_heightsMeters, x - 3f, z);
            float hR = SampleHeight(_heightsMeters, x + 3f, z);
            float hD = SampleHeight(_heightsMeters, x, z - 3f);
            float hU = SampleHeight(_heightsMeters, x, z + 3f);
            float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 6f;
            if (slope > 0.6f) continue;

            GameObject pf = pool[rng.Next(0, pool.Count)];
            float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
            PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, sink);
            placed++;
            _propCount++;
        }
    }

    // ---------- Reeds ----------

    private static void ScatterReeds(float[] heights, Transform parent)
    {
        var pool = new List<GameObject>();
        for (int i = 0; i < 5; i++)
        {
            char c = (char)('a' + i);
            string p = SlavicFolder + "Nature/Plant/EA03_Nature_SweetFlag_01" + c + "_PRE.prefab";
            var pf = LoadPrefab(p);
            if (pf != null) pool.Add(pf);
        }
        if (pool.Count == 0) return;
        System.Random rng = new System.Random(6622);
        int placed = 0;
        int attempts = 0;

        // Камыш по берегам болота (полоса у внешнего берега)
        while (placed < 135 && attempts < 8000)
        {
            attempts++;
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float rn = 0.62f + (float)rng.NextDouble() * 0.44f;
            float x = PSwamp.x + Mathf.Cos(a) * rn * SwampRx;
            float z = PSwamp.y + Mathf.Sin(a) * rn * SwampRz;
            float h = SampleHeight(heights, x, z);
            if (h < 6.4f || h > 9.2f) continue;
            if (Dist(x, z, PIdol.x, PIdol.y) < 16f) continue;
            if (IsNearSwampWalkway(x, z, 1.2f)) continue;
            PlacePrefab(pool[rng.Next(0, pool.Count)], new Vector2(x, z), (float)rng.NextDouble() * 360f, 0.7f + (float)rng.NextDouble() * 0.6f, parent, true, false, 0.05f);
            placed++;
            _propCount++;
        }

        // Камыш вокруг кочек и илистых островков
        for (int hi = 1; hi < SwampHummocks.Length; hi++)
        {
            var hm = SwampHummocks[hi];
            for (int i = 0; i < 8; i++)
            {
                float a = ((float)rng.NextDouble() - 0.5f) * Mathf.PI * 2f;
                float rr = hm.Radius * (0.45f + (float)rng.NextDouble() * 0.85f);
                float x = hm.Pos.x + Mathf.Sin(a) * rr;
                float z = hm.Pos.y + Mathf.Cos(a) * rr;
                float h = SampleHeight(heights, x, z);
                if (h < 6.4f || h > 8.9f) continue;
                if (IsNearSwampWalkway(x, z, 1.2f)) continue;
                PlacePrefab(pool[rng.Next(0, pool.Count)], new Vector2(x, z), (float)rng.NextDouble() * 360f, 0.65f + (float)rng.NextDouble() * 0.6f, parent, true, false, 0.05f);
                _propCount++;
            }
        }

        // Камыш вдоль реки
        int riverPlaced = 0;
        attempts = 0;
        while (riverPlaced < 55 && attempts < 2000)
        {
            attempts++;
            float z = 20f + (float)rng.NextDouble() * 660f;
            if (Mathf.Abs(z - BridgeZ) < 7f) continue;
            float cx = RiverX(z);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float offset = 11f + (float)rng.NextDouble() * 12f;
            float x = cx + side * offset;
            float h = SampleHeight(heights, x, z);
            if (h < 6.7f || h > 9.3f) continue;
            if (RoadDistance(new Vector2(x, z)) < 3f) continue;
            PlacePrefab(pool[rng.Next(0, pool.Count)], new Vector2(x, z), (float)rng.NextDouble() * 360f, 0.6f + (float)rng.NextDouble() * 0.5f, parent, true, false, 0.05f);
            riverPlaced++;
            _propCount++;
        }
    }

    // ---------- Grass / wheat billboard chunks ----------

    private static Material CreateFoliageBillboardMaterial(string name, Texture2D tex, Color color)
    {
        Shader lit = Shader.Find(VegetationWindShaderName);
        if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        var mat = new Material(lit) { name = name };
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.32f);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "TransparentCutout");
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        mat.renderQueue = (int)RenderQueue.AlphaTest;
        mat.enableInstancing = true;
        if (lit != null && lit.name == VegetationWindShaderName)
        {
            float amplitude = name.IndexOf("Wheat", StringComparison.OrdinalIgnoreCase) >= 0 ? 0.27f
                : (name.IndexOf("Dark", StringComparison.OrdinalIgnoreCase) >= 0 ? 0.15f : 0.20f);
            float flutter = name.IndexOf("Wheat", StringComparison.OrdinalIgnoreCase) >= 0 ? 0.65f : 0.55f;
            float freq = name.IndexOf("Wheat", StringComparison.OrdinalIgnoreCase) >= 0 ? 1.20f : 1.15f;
            ApplyVegetationWindSettings(mat, 1f, amplitude, flutter, freq, true);
        }
        AssetDatabase.CreateAsset(mat, OutputFolder + "/" + name + ".mat");
        return mat;
    }

    private static void AddBillboardQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, List<Vector3> norms,
        float x, float z, float groundH, float width, float height, float yawDeg)
    {
        float baseY = groundH - 0.06f;
        Vector3 pos = new Vector3(x, baseY, z);
        for (int q = 0; q < 2; q++)
        {
            float ang = (yawDeg + q * 90f) * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(ang), 0f, -Mathf.Sin(ang)) * (width * 0.5f);
            int i0 = verts.Count;
            verts.Add(pos - right);
            verts.Add(pos + right);
            verts.Add(pos + right + Vector3.up * height);
            verts.Add(pos - right + Vector3.up * height);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(0f, 1f));
            norms.Add(Vector3.up); norms.Add(Vector3.up); norms.Add(Vector3.up); norms.Add(Vector3.up);
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
            tris.Add(i0); tris.Add(i0 + 3); tris.Add(i0 + 2);
        }
    }

    private static void CreateChunkObject(Transform parent, string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris, List<Vector3> norms, Material mat)
    {
        if (verts.Count == 0) return;
        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetNormals(norms);
        mesh.SetTriangles(tris, 0);
        ApplyGrassMeshWindData(mesh);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, OutputFolder + "/Grass/" + name + ".asset");
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, _buildScene);
        go.transform.SetParent(parent, false);
        go.transform.position = Vector3.zero;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private static void BuildGrassChunks(float[] heights, Transform envParent, Scene scene)
    {
        Texture2D grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ImportingAssets/Terrain&GrassPack/Art/Textures/Grass_Billboard/Grass_1_Billboard.png");
        if (grassTex == null) return;
        EnsureFolder(OutputFolder + "/Grass");
        Material matGrass = CreateFoliageBillboardMaterial("M_GrassChunk", grassTex, new Color(0.50f, 0.82f, 0.34f, 1f));
        Material matWheat = CreateFoliageBillboardMaterial("M_WheatChunk", grassTex, new Color(0.94f, 0.78f, 0.32f, 1f));
        Material matGrassDark = CreateFoliageBillboardMaterial("M_GrassChunkDark", grassTex, new Color(0.20f, 0.35f, 0.23f, 1f));

        Transform grassRoot = CreateChild(envParent, "GrassChunks").transform;
        Transform darkGrassRoot = CreateChild(envParent, "DarkGrassChunks").transform;
        Transform wheatRoot = CreateChild(envParent, "WheatChunks").transform;

        const float chunkSize = 70f;
        const float step = 1.35f;
        int chunkCount = Mathf.CeilToInt(WorldSize / chunkSize);
        System.Random rng = new System.Random(424242);

        for (int cz = 0; cz < chunkCount; cz++)
        {
            for (int cx = 0; cx < chunkCount; cx++)
            {
                float x0 = cx * chunkSize;
                float z0 = cz * chunkSize;
                float x1 = Mathf.Min(WorldSize, x0 + chunkSize);
                float z1 = Mathf.Min(WorldSize, z0 + chunkSize);
                var gVerts = new List<Vector3>();
                var gUvs = new List<Vector2>();
                var gTris = new List<int>();
                var gNorms = new List<Vector3>();
                var wVerts = new List<Vector3>();
                var wUvs = new List<Vector2>();
                var wTris = new List<int>();
                var wNorms = new List<Vector3>();
                var dVerts = new List<Vector3>();
                var dUvs = new List<Vector2>();
                var dTris = new List<int>();
                var dNorms = new List<Vector3>();

                for (float z = z0 + step * 0.5f; z < z1; z += step)
                {
                    for (float x = x0 + step * 0.5f; x < x1; x += step)
                    {
                        float px = x + ((float)rng.NextDouble() - 0.5f) * step * 0.9f;
                        float pz = z + ((float)rng.NextDouble() - 0.5f) * step * 0.9f;
                        if (px < 1f || px > WorldSize - 1f || pz < 1f || pz > WorldSize - 1f) continue;
                        if (RoadWeight(px, pz) > 0.12f) continue;
                        float riverDist = Mathf.Abs(px - RiverX(pz));
                        if (riverDist < BedHalf + 3.5f) continue;

                        float h = SampleHeight(heights, px, pz);
                        if (h > 58f) continue;
                        float sx = (px - PSwamp.x) / SwampRx;
                        float sz = (pz - PSwamp.y) / SwampRz;
                        float sr = Mathf.Sqrt(sx * sx + sz * sz);
                        float swampPerturb = (Fbm(px * 0.0114f + 51f, pz * 0.0114f + 23f, 3) - 0.5f) * 0.26f;
                        float swampMask = 1f - Smooth(0.86f, 1.06f, sr + swampPerturb);
                        if (swampMask > 0.3f && h < 7.55f) continue;

                        float hL = SampleHeight(heights, px - 2f, pz);
                        float hR = SampleHeight(heights, px + 2f, pz);
                        float hD = SampleHeight(heights, px, pz - 2f);
                        float hU = SampleHeight(heights, px, pz + 2f);
                        float slope = Mathf.Sqrt((hR - hL) * (hR - hL) + (hU - hD) * (hU - hD)) / 4f;
                        if (slope > 0.58f) continue;

                        float r = (float)rng.NextDouble();

                        // Тёмное лесное плато: редкая приглушённая трава
                        float darkMask = DarkPlateauMask(px, pz);
                        if (darkMask > 0.3f)
                        {
                            if (r < 0.15f * (0.7f + 0.3f * darkMask))
                            {
                                float dw = 0.45f + (float)rng.NextDouble() * 0.4f;
                                float dh = 0.35f + (float)rng.NextDouble() * 0.5f;
                                AddBillboardQuad(dVerts, dUvs, dTris, dNorms, px, pz, h, dw, dh, (float)rng.NextDouble() * 180f);
                                _grassInstances++;
                            }
                            continue;
                        }

                        // Спелое злаковое поле
                        float cropW = CropFieldMask(px, pz);
                        if (cropW > 0.34f && swampMask < 0.3f)
                        {
                            if (r < 0.80f)
                            {
                                float row = 0.82f + 0.2f * Mathf.Sin(px * 0.85f + pz * 0.32f);
                                int count = rng.NextDouble() < 0.32 ? 2 : 1;
                                for (int k = 0; k < count; k++)
                                {
                                    float jx = px + ((float)rng.NextDouble() - 0.5f) * 0.75f;
                                    float jz = pz + ((float)rng.NextDouble() - 0.5f) * 0.75f;
                                    float jh = SampleHeight(heights, jx, jz);
                                    float w = 0.42f + (float)rng.NextDouble() * 0.22f;
                                    float hgt = (1.05f + (float)rng.NextDouble() * 0.55f) * row;
                                    AddBillboardQuad(wVerts, wUvs, wTris, wNorms, jx, jz, jh, w, hgt, (float)rng.NextDouble() * 180f);
                                    _wheatInstances++;
                                }
                            }
                            continue;
                        }

                        // Зелёная трава по биомам
                        float dStart = Dist(px, pz, PStart.x, PStart.y);
                        float startMeadow = 1f - Smooth(25f, 41f, dStart);
                        float healerClearing = 1f - Smooth(26f, 54f, Dist(px, pz, PHealer.x, PHealer.y));
                        float villageClearing = 1f - Smooth(26f, 46f, Dist(px, pz, PVillage.x, PVillage.y));

                        float gT, gD;
                        GroveProject(px, pz, out gT, out gD);
                        float gW = GroveHalfWidth(gT);
                        float gEnd = 1f - Smooth(0.93f, 1f, gT);
                        float groveInside = gT >= 0f ? (1f - Smooth(gW - 1.5f, gW + 3.5f, gD)) * gEnd : 0f;
                        if (gT >= 0f && groveInside < 0.05f && gD > gW - 1.5f && gD < gW + 24f) continue;

                        float fieldE = EllipseMask(px, pz, PField.x, PField.y, FieldRx, FieldRz);
                        float forestWeight = (1f - Smooth(295f, 350f, px)) * (1f - Smooth(392f, 452f, pz));
                        forestWeight *= (1f - startMeadow) * (1f - healerClearing) * (1f - groveInside) * (1f - swampMask);
                        forestWeight = Mathf.Clamp01(forestWeight);
                        float hillMask;
                        HillsAdd(px, pz, out hillMask);
                        float hillGrass = Mathf.Clamp01(hillMask * 1.1f);

                        float prob;
                        if (swampMask > 0.3f)
                        {
                            prob = 0.30f * Smooth(7.45f, 8.4f, h);
                        }
                        else
                        {
                            float lush = Mathf.Max(startMeadow, groveInside);
                            lush = Mathf.Max(lush, healerClearing * 0.8f);
                            lush = Mathf.Max(lush, villageClearing * 0.65f);
                            lush = Mathf.Max(lush, fieldE * 0.65f);
                            if (lush > 0.25f) prob = 0.78f * (0.55f + 0.45f * lush);
                            else if (hillGrass > 0.18f) prob = 0.62f * (0.55f + 0.45f * hillGrass);
                            else if (forestWeight > 0.3f) prob = 0.17f;
                            else prob = 0.42f;
                        }
                        if (h > 40f) prob *= 0.5f;
                        prob *= 0.68f;
                        if (r < prob)
                        {
                            float w = 0.55f + (float)rng.NextDouble() * 0.5f;
                            float hgt = 0.42f + (float)rng.NextDouble() * 0.72f;
                            AddBillboardQuad(gVerts, gUvs, gTris, gNorms, px, pz, h, w, hgt, (float)rng.NextDouble() * 180f);
                            _grassInstances++;
                        }
                    }
                }

                string suffix = cx + "_" + cz;
                CreateChunkObject(grassRoot, "GrassChunk_" + suffix, gVerts, gUvs, gTris, gNorms, matGrass);
                CreateChunkObject(darkGrassRoot, "DarkGrassChunk_" + suffix, dVerts, dUvs, dTris, dNorms, matGrassDark);
                CreateChunkObject(wheatRoot, "WheatChunk_" + suffix, wVerts, wUvs, wTris, wNorms, matWheat);
            }
        }
    }

    // ---------- Start flower circle ----------

    private static void ScatterStartFlowerCircle(float[] heights, Transform parent)
    {
        var flowerPrefab = LoadPrefab(NatureFolder + "Vegetation/Flowers/Prefabs/UNS_Flower.prefab");
        var poppyPrefab = LoadPrefab(PolytopeNature + "/Prefabs/Flowers/PT_Poppy_02.prefab");
        Material flowerSrc = AssetDatabase.LoadAssetAtPath<Material>("Assets/ImportingAssets/InnerverseInteractive/Ultimate Nature \u2013 Starter/Environment/Vegetation/Flowers/Materials/UNS_Flower.mat");
        if (flowerSrc == null)
        {
            string[] guids = AssetDatabase.FindAssets("UNS_Flower t:Material");
            foreach (var g in guids)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m != null && m.name == "UNS_Flower") { flowerSrc = m; break; }
            }
        }
        Material[] flowerMats = null;
        if (flowerSrc != null)
        {
            Color[] tints =
            {
                new Color(1.0f, 0.42f, 0.55f, 1f), // розовые
                new Color(0.72f, 0.55f, 1.0f, 1f), // фиолетовые
                new Color(1.0f, 0.88f, 0.35f, 1f), // жёлтые
                new Color(0.98f, 0.98f, 1.0f, 1f), // белые
                new Color(0.45f, 0.65f, 1.0f, 1f)  // голубые
            };
            string[] names = { "Pink", "Violet", "Yellow", "White", "Blue" };
            flowerMats = new Material[tints.Length];
            for (int i = 0; i < tints.Length; i++)
            {
                var m = new Material(flowerSrc);
                m.name = "M_Flower_" + names[i];
                Shader flowerWind = Shader.Find(VegetationWindShaderName);
                if (flowerWind != null)
                {
                    bool wasAlpha = m.IsKeywordEnabled("_ALPHATEST_ON");
                    m.shader = flowerWind;
                    if (wasAlpha)
                    {
                        m.EnableKeyword("_ALPHATEST_ON");
                        m.SetFloat("_AlphaClip", 1f);
                    }
                    ApplyVegetationWindSettings(m, 1.1f, 0.24f, 0.72f, 1.3f, false);
                }
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tints[i]);
                string path = OutputFolder + "/M_Flower_" + names[i] + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(m, path);
                flowerMats[i] = m;
            }
        }

        System.Random rng = new System.Random(2025);
        int ringCount = 30;
        for (int i = 0; i < ringCount; i++)
        {
            float a = (i / (float)ringCount) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.1f;
            float radius = 3.1f + (float)rng.NextDouble() * 0.7f;
            float x = PStart.x + Mathf.Cos(a) * radius;
            float z = PStart.y + Mathf.Sin(a) * radius;
            bool useUns = rng.NextDouble() < 0.42;
            GameObject pf = useUns ? flowerPrefab : poppyPrefab;
            if (pf == null) pf = flowerPrefab != null ? flowerPrefab : poppyPrefab;
            if (pf == null) continue;
            float scale = useUns ? 0.55f + (float)rng.NextDouble() * 0.3f : 0.95f + (float)rng.NextDouble() * 0.35f;
            GameObject go = PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.03f);
            if (go != null && flowerMats != null && pf == flowerPrefab)
            {
                var mat = flowerMats[rng.Next(0, flowerMats.Length)];
                foreach (var rend in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = rend.sharedMaterials;
                    for (int mi = 0; mi < mats.Length; mi++)
                    {
                        if (mats[mi] != null && mats[mi].name == "UNS_Flower")
                            mats[mi] = mat;
                    }
                    rend.sharedMaterials = mats;
                }
            }
            _propCount++;
        }

        // Цветочные пятна по стартовой поляне
        int meadowClusters = 8;
        for (int c = 0; c < meadowClusters; c++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 7f + (float)rng.NextDouble() * 19f;
            float cx = PStart.x + Mathf.Cos(a) * r;
            float cz = PStart.y + Mathf.Sin(a) * r;
            if (RoadDistance(new Vector2(cx, cz)) < 3.2f) continue;
            int count = 4 + rng.Next(0, 4);
            for (int i = 0; i < count; i++)
            {
                float x = cx + ((float)rng.NextDouble() - 0.5f) * 4.5f;
                float z = cz + ((float)rng.NextDouble() - 0.5f) * 4.5f;
                if (RoadDistance(new Vector2(x, z)) < 3f) continue;
                bool useUns = rng.NextDouble() < 0.4;
                GameObject pf = useUns ? flowerPrefab : poppyPrefab;
                if (pf == null) continue;
                float scale = useUns ? 0.5f + (float)rng.NextDouble() * 0.3f : 0.9f + (float)rng.NextDouble() * 0.35f;
                GameObject go = PlacePrefab(pf, new Vector2(x, z), (float)rng.NextDouble() * 360f, scale, parent, true, false, 0.03f);
                if (go != null && flowerMats != null && pf == flowerPrefab)
                {
                    var mat = flowerMats[rng.Next(0, flowerMats.Length)];
                    foreach (var rend in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = rend.sharedMaterials;
                        for (int mi = 0; mi < mats.Length; mi++)
                            if (mats[mi] != null && mats[mi].name == "UNS_Flower") mats[mi] = mat;
                        rend.sharedMaterials = mats;
                    }
                }
                _propCount++;
            }
        }
    }

    // ============================================================
    // Structures
    // ============================================================

    private static void BuildStructures(Terrain terrain, Transform structuresRoot, Transform housesRoot, Material woodMat, Material woodLightMat, Material stoneMat, Material stoneDarkMat, Material plasterMat, Material roofMat, Material fireMat, float[] heights)
    {
        // Дом знахаря и деревня из ассетов EmaceArt
        PlaceHouse(SlavicFolder + "Town/Building/EA03_Town_House_Comp_01a_PRE.prefab", "House_Healer", PHealer, 28f, 0.92f, housesRoot);
        PlaceHouse(SlavicFolder + "Town/Building/EA03_Town_House_Comp_03c_PRE.prefab", "House_Village_1", new Vector2(582f, 327f), 22f, 0.82f, housesRoot);
        PlaceHouse(SlavicFolder + "Village/OutBuilding/EA03_Village_OutBuilding_PentHouse_01a_PRE.prefab", "House_Village_2", new Vector2(611f, 326f), 200f, 0.95f, housesRoot);
        PlaceHouse(SlavicFolder + "Village/OutBuilding/EA03_Village_OutBuilding_Shed_01a_PRE.prefab", "House_Village_3", new Vector2(584f, 301f), 110f, 0.9f, housesRoot);
        PlaceHouse(SlavicFolder + "Town/Building/EA03_Town_House_Comp_01a_PRE.prefab", "House_Village_4", new Vector2(610f, 300f), 185f, 0.85f, housesRoot);
        PlaceHouse(SlavicFolder + "Village/OutBuilding/EA03_Village_OutBuilding_WoodRoof_01b_PRE.prefab", "House_Village_Shed", new Vector2(627.5f, 282f), 300f, 1.1f, housesRoot);

        // Декор у домов (позиции разведены от увеличенных на 1.3 дома)
        PlaceHouseProp(SlavicFolder + "Prop/Container/EA03_Prop_Container_Barrel_01d_PRE.prefab", new Vector2(628.1f, 311.6f), 0f, 1.0f, structuresRoot);
        PlaceHouseProp(SlavicFolder + "Prop/Container/EA03_Prop_Container_Crate_01a_PRE.prefab", new Vector2(631.0f, 310.3f), 25f, 1.0f, structuresRoot);
        PlaceHouseProp(SlavicFolder + "Prop/Container/EA03_Prop_Container_Basket_01a_PRE.prefab", new Vector2(637.0f, 306.7f), 0f, 1.0f, structuresRoot);
        PlaceHouseProp(SlavicFolder + "Prop/Furniture/EA03_Prop_Town_Bench_01a_PRE.prefab", new Vector2(562.6f, 332.2f), 35f, 1.0f, structuresRoot);
        PlaceHouseProp(SlavicFolder + "Prop/Container/EA03_Prop_Container_Barrel_01d_PRE.prefab", new Vector2(260.3f, 290.2f), 0f, 1.0f, structuresRoot);

        // Заборы у деревни и поля
        string fencePath = SlavicFolder + "Fence/Plank2/EA03_Village_Fence_01a_PRE.prefab";
        PlaceHouseProp(fencePath, new Vector2(665f, 334f), 0f, 0.8f, structuresRoot);
        PlaceHouseProp(fencePath, new Vector2(665f, 329f), 0f, 0.8f, structuresRoot);
        PlaceHouseProp(fencePath, new Vector2(665f, 324f), 0f, 0.8f, structuresRoot);
        PlaceHouseProp(fencePath, new Vector2(584f, 427f), 90f, 0.8f, structuresRoot);
        PlaceHouseProp(fencePath, new Vector2(589f, 427f), 90f, 0.8f, structuresRoot);
        PlaceHouseProp(fencePath, new Vector2(601f, 427f), 90f, 0.8f, structuresRoot);
        PlaceHouseProp(fencePath, new Vector2(606f, 427f), 90f, 0.8f, structuresRoot);
        PlaceHouseProp(fencePath, new Vector2(611f, 427f), 90f, 0.8f, structuresRoot);

        // Снопы/токи у злакового поля
        string balePath = SlavicFolder + "Prop/Container/EA03_Prop_Container_Bale_01a_PRE.prefab";
        PlaceHouseProp(balePath, new Vector2(565f, 425f), 15f, 1.0f, structuresRoot);
        PlaceHouseProp(balePath, new Vector2(571f, 431f), 75f, 1.0f, structuresRoot);
        PlaceHouseProp(balePath, new Vector2(560f, 432f), 40f, 1.0f, structuresRoot);
        PlaceHouseProp(balePath, new Vector2(576f, 424f), 120f, 1.0f, structuresRoot);

        // Мост через реку
        BuildBridge(terrain, structuresRoot, woodMat, woodLightMat, stoneMat, stoneDarkMat);

        // Три деревянных настила через болото
        BuildSwampWalkways(terrain, structuresRoot, woodMat, woodLightMat, heights);

        // Врата, Идол, Алтарь, лагерь Гниды
        BuildGates(terrain, structuresRoot, stoneMat, stoneDarkMat);
        BuildIdol(terrain, structuresRoot, stoneMat, stoneDarkMat);
        BuildAltar(terrain, structuresRoot, stoneMat, stoneDarkMat);
        BuildCamp(terrain, structuresRoot, woodMat, stoneMat, fireMat);

        // Могила Паскуды под скалой
        BuildTomb(terrain, structuresRoot, woodMat, stoneMat, stoneDarkMat);

        // Ограда вдоль обрывистого края серпантина
        BuildSerpentineFence(structuresRoot, heights);
    }

    private static void BuildSerpentineFence(Transform parent, float[] heights)
    {
        // Используется существующая в проекте деревянная ограда (та же, что у деревни)
        var prefab = LoadPrefab(SlavicFolder + "Fence/Plank2/EA03_Village_Fence_01a_PRE.prefab");
        if (prefab == null) return;
        Transform root = CreateChild(parent, "Serpentine_Fence").transform;
        var road = _roads[0];
        const float fenceScale = 0.62f;       // ширина/толщина и длина секции
        const float fenceHeightScale = 1.25f; // выше по вертикали (~2,2 м), чтобы не утопать в траве
        const float fenceLift = 0.03f;        // приподнята над землёй, не впечатана в склон
        const float prefabLen = 5.19f; // длина секции забора в локальных метрах
        float prefabLenDesign = prefabLen * fenceScale / WorldScale;
        float maxPieceDesign = prefabLenDesign * 0.93f;
        float offset = road.HalfWidth + 0.04f; // сразу за левой кромкой дороги, на обрыве
        float arcStart = 30f;
        float arcEnd = 198f;

        // Смещённая влево ломаная с митрами на вершинах дороги (без разрывов на изломах)
        int pc = road.Points.Length;
        Vector2[] offPts = new Vector2[pc];
        for (int i = 0; i < pc; i++)
        {
            Vector2 nPrev = Vector2.zero, nNext = Vector2.zero;
            bool hasPrev = false, hasNext = false;
            if (i > 0)
            {
                Vector2 dv = (road.Points[i] - road.Points[i - 1]).normalized;
                nPrev = new Vector2(-dv.y, dv.x);
                hasPrev = true;
            }
            if (i < pc - 1)
            {
                Vector2 dv = (road.Points[i + 1] - road.Points[i]).normalized;
                nNext = new Vector2(-dv.y, dv.x);
                hasNext = true;
            }
            if (hasPrev && hasNext)
            {
                Vector2 bis = nPrev + nNext;
                if (bis.sqrMagnitude < 0.0001f)
                {
                    offPts[i] = road.Points[i] + nNext * offset;
                }
                else
                {
                    bis.Normalize();
                    float cosHalf = Mathf.Max(0.35f, Vector2.Dot(bis, nPrev));
                    offPts[i] = road.Points[i] + bis * (offset / cosHalf);
                }
            }
            else
            {
                offPts[i] = road.Points[i] + (hasNext ? nNext : nPrev) * offset;
            }
        }

        int segCounter = 0;
        for (int i = 0; i < pc - 1; i++)
        {
            float sa = road.Cum[i];
            float sb = road.Cum[i + 1];
            float a0 = Mathf.Max(arcStart, sa);
            float a1 = Mathf.Min(arcEnd, sb);
            if (a1 - a0 < 0.2f) continue;
            float segLen = Mathf.Max(0.0001f, sb - sa);
            float u0 = (a0 - sa) / segLen;
            float u1 = (a1 - sa) / segLen;
            Vector2 A = Vector2.Lerp(offPts[i], offPts[i + 1], u0);
            Vector2 B = Vector2.Lerp(offPts[i], offPts[i + 1], u1);
            float len = (B - A).magnitude;
            if (len < 0.05f) continue;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(len / maxPieceDesign));
            Vector2 dir = (B - A) / len;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            for (int k = 0; k < pieces; k++)
            {
                Vector2 mid = Vector2.Lerp(A, B, (k + 0.5f) / pieces);
                GameObject go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                if (go != null)
                {
                    SceneManager.MoveGameObjectToScene(go, _buildScene);
                    go.transform.SetParent(root, false);
                    go.transform.position = new Vector3(mid.x, 0f, mid.y);
                    go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    go.transform.localScale = new Vector3(fenceScale, fenceHeightScale, fenceScale);
                    ConvertInstanceMaterials(go);
                    // Ставим по нижней кромке меша на землю (без утопления), с небольшим подъёмом
                    var renderers = go.GetComponentsInChildren<Renderer>(true);
                    bool hasBounds = false;
                    Bounds bounds = new Bounds();
                    foreach (var r in renderers)
                    {
                        if (r == null) continue;
                        if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                        else bounds.Encapsulate(r.bounds);
                    }
                    float groundY = SampleHeight(_heightsMeters, mid.x, mid.y);
                    go.transform.position = new Vector3(mid.x, hasBounds ? groundY - bounds.min.y + fenceLift : groundY + fenceLift, mid.y);
                    go.name = "SerpentineFence_" + segCounter.ToString("00");
                }
                segCounter++;
            }
        }
    }

    private static GameObject PlaceHouse(string prefabPath, string name, Vector2 pos, float yaw, float scale, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[TestIslandTerrainBuilder] Дом не найден: " + prefabPath);
            return null;
        }
        var go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (go == null) return null;
        SceneManager.MoveGameObjectToScene(go, _buildScene);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, 0f, pos.y);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * (scale * 1.3f);
        ConvertInstanceMaterials(go);

        var rs = go.GetComponentsInChildren<Renderer>(true);
        bool has = false;
        Bounds b = new Bounds();
        foreach (var r in rs)
        {
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        float groundY = SampleHeight(_heightsMeters, pos.x, pos.y);
        float minY = has ? b.min.y : 0f;
        // Префабы EmaceArt имеют pivot на уровне земли (minY ≈ 0)
        go.transform.position = new Vector3(pos.x, groundY - Mathf.Min(0f, minY), pos.y);

        // Простой коллайдер по габаритам дома, если у префаба нет коллайдеров
        if (go.GetComponentInChildren<Collider>() == null && has)
        {
            var col = go.AddComponent<BoxCollider>();
            Vector3 centerWorld = b.center;
            col.center = go.transform.InverseTransformPoint(centerWorld);
            Vector3 ls = go.transform.lossyScale;
            col.size = new Vector3(b.size.x / Mathf.Max(0.001f, ls.x), b.size.y / Mathf.Max(0.001f, ls.y), b.size.z / Mathf.Max(0.001f, ls.z));
        }
        return go;
    }

    private static void PlaceHouseProp(string prefabPath, Vector2 pos, float yaw, float scale, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return;
        var go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (go == null) return;
        SceneManager.MoveGameObjectToScene(go, _buildScene);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, 0f, pos.y);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        ConvertInstanceMaterials(go);
        var rs = go.GetComponentsInChildren<Renderer>(true);
        bool has = false;
        Bounds b = new Bounds();
        foreach (var r in rs)
        {
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        float groundY = SampleHeight(_heightsMeters, pos.x, pos.y);
        if (has) go.transform.position = new Vector3(pos.x, groundY - b.min.y, pos.y);
        else go.transform.position = new Vector3(pos.x, groundY, pos.y);
    }

    private static void BuildBridge(Terrain terrain, Transform parent, Material woodMat, Material woodLightMat, Material stoneMat, Material stoneDarkMat)
    {
        float left = _bridgeXLeft;
        float right = _bridgeXRight;
        float z = BridgeZ;
        float deckY = _bridgeDeckY;
        float span = right - left;
        float width = 4.6f;
        GameObject root = new GameObject("Bridge_River");
        SceneManager.MoveGameObjectToScene(root, _buildScene);
        root.transform.SetParent(parent, false);
        root.transform.position = Vector3.zero;

        // Настил из досок
        int planks = Mathf.Max(8, Mathf.RoundToInt(span / 0.62f));
        float stepX = span / planks;
        float plankLen = stepX - 0.045f;
        for (int i = 0; i < planks; i++)
        {
            float x = left + (i + 0.5f) * stepX;
            CreateBox(root.transform, "Plank_" + i, new Vector3(x, deckY - 0.07f, z), new Vector3(plankLen, 0.14f, width), i % 2 == 0 ? woodMat : woodLightMat, null, true);
        }
        // Продольные балки
        for (int i = -1; i <= 1; i++)
            CreateBox(root.transform, "Stringer_" + (i + 1), new Vector3((left + right) * 0.5f, deckY - 0.26f, z + i * 1.75f), new Vector3(span, 0.28f, 0.24f), woodMat, null, true);
        // Перила
        for (int s = -1; s <= 1; s += 2)
        {
            float pz = z + s * (width * 0.5f - 0.12f);
            CreateBox(root.transform, "RailTop_" + s, new Vector3((left + right) * 0.5f, deckY + 0.98f, pz), new Vector3(span, 0.14f, 0.16f), woodMat, null, true);
            CreateBox(root.transform, "RailMid_" + s, new Vector3((left + right) * 0.5f, deckY + 0.52f, pz), new Vector3(span, 0.10f, 0.12f), woodMat, null, true);
            int posts = Mathf.Max(2, Mathf.RoundToInt(span / 3.4f));
            for (int i = 0; i <= posts; i++)
            {
                float x = left + 0.25f + (span - 0.5f) * i / posts;
                CreateBox(root.transform, "Post_" + s + "_" + i, new Vector3(x, deckY + 0.52f, pz), new Vector3(0.18f, 1.22f, 0.18f), woodMat, null, true);
            }
        }
        // Каменные быки и береговые упоры
        CreateBox(root.transform, "AbutmentLeft", new Vector3(left - 0.3f, deckY - 2.4f, z), new Vector3(2.0f, 4.8f, width + 0.9f), stoneMat, null, true);
        CreateBox(root.transform, "AbutmentRight", new Vector3(right + 0.3f, deckY - 2.4f, z), new Vector3(2.0f, 4.8f, width + 0.9f), stoneMat, null, true);
        float pierOff = span * 0.2f;
        for (int i = -1; i <= 1; i += 2)
        {
            float px = (left + right) * 0.5f + i * pierOff;
            CreateBox(root.transform, "Pier_" + i, new Vector3(px, 4.3f, z), new Vector3(1.1f, 5.8f, width * 0.72f), stoneDarkMat, null, true);
            CreateBox(root.transform, "PierCap_" + i, new Vector3(px, deckY - 0.38f, z), new Vector3(1.5f, 0.3f, width + 0.4f), stoneMat, null, true);
        }
        // Небольшие заезды-пандусы
        CreateBox(root.transform, "RampLeft", new Vector3(left - 1.4f, deckY - 0.2f, z), new Vector3(2.8f, 0.12f, width), woodMat, Quaternion.Euler(0f, 0f, -3.5f), true);
        CreateBox(root.transform, "RampRight", new Vector3(right + 1.4f, deckY - 0.2f, z), new Vector3(2.8f, 0.12f, width), woodMat, Quaternion.Euler(0f, 0f, 3.5f), true);
    }

    private static void BuildSwampWalkways(Terrain terrain, Transform parent, Material woodMat, Material woodLightMat, float[] heights)
    {
        GameObject rootAll = new GameObject("Swamp_WoodenWalkways");
        SceneManager.MoveGameObjectToScene(rootAll, _buildScene);
        rootAll.transform.SetParent(parent, false);
        rootAll.transform.position = Vector3.zero;

        for (int wi = 0; wi < SwampWalkways.Length; wi++)
        {
            var wd = SwampWalkways[wi];
            Vector2 ab = wd.B - wd.A;
            float len = ab.magnitude;
            if (len < 1f) continue;
            Vector2 dir = ab / len;
            Vector2 mid = (wd.A + wd.B) * 0.5f;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

            // высота настила: чуть выше самой высокой точки по линии (с запасом над кочками)
            float maxH = 0f;
            int steps = Mathf.Max(4, Mathf.CeilToInt(len / 1.0f));
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                Vector2 p = Vector2.Lerp(wd.A, wd.B, u);
                float h = SampleHeight(heights, p.x, p.y);
                if (h > maxH) maxH = h;
            }
            float deckY = maxH + 0.14f;

            var root = new GameObject("SwampWalkway_" + (wi + 1));
            SceneManager.MoveGameObjectToScene(root, _buildScene);
            root.transform.SetParent(rootAll.transform, false);
            root.transform.position = new Vector3(mid.x, 0f, mid.y);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float width = wd.Width;
            int planks = Mathf.Max(6, Mathf.RoundToInt(len / 0.5f));
            float step = len / planks;
            float plankLen = step - 0.045f;
            for (int i = 0; i < planks; i++)
            {
                float localZ = -len * 0.5f + (i + 0.5f) * step;
                CreateBox(root.transform, "Plank_" + i, new Vector3(0f, deckY - 0.06f, localZ), new Vector3(width, 0.12f, plankLen), i % 2 == 0 ? woodMat : woodLightMat, null, false);
            }
            // продольные лаги
            for (int s = -1; s <= 1; s += 2)
            {
                CreateBox(root.transform, "Stringer_" + s, new Vector3(s * (width * 0.5f - 0.22f), deckY - 0.22f, 0f), new Vector3(0.16f, 0.2f, len), woodMat, null, false);
            }
            // опоры-сваи до дна/воды
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 3.2f));
            for (int i = 0; i <= posts; i++)
            {
                float localZ = -len * 0.5f + 0.35f + (len - 0.7f) * i / posts;
                for (int s = -1; s <= 1; s += 2)
                {
                    float px = s * (width * 0.5f - 0.16f);
                    float worldZ = mid.y + dir.y * localZ + (-dir.x) * px;
                    float worldX = mid.x + dir.x * localZ + dir.y * px;
                    float groundH = SampleHeight(heights, worldX, worldZ);
                    float bottom = Mathf.Min(groundH, 5.6f) - 0.3f;
                    float top = deckY - 0.12f;
                    if (top - bottom < 0.4f) continue;
                    float hgt = top - bottom;
                    CreateBox(root.transform, "Post_" + i + "_" + s, new Vector3(px, bottom + hgt * 0.5f, localZ), new Vector3(0.16f, hgt, 0.16f), woodMat, null, false);
                }
            }
            // небольшие бортики-перила по краям (низкие, чтобы не закрывали вид)
            for (int s = -1; s <= 1; s += 2)
            {
                float px = s * (width * 0.5f - 0.06f);
                CreateBox(root.transform, "EdgeRail_" + s, new Vector3(px, deckY + 0.32f, 0f), new Vector3(0.1f, 0.1f, len), woodMat, null, false);
                int postsR = Mathf.Max(2, Mathf.RoundToInt(len / 3.0f));
                for (int i = 0; i <= postsR; i++)
                {
                    float localZ = -len * 0.5f + 0.2f + (len - 0.4f) * i / postsR;
                    CreateBox(root.transform, "RailPost_" + s + "_" + i, new Vector3(px, deckY + 0.16f, localZ), new Vector3(0.11f, 0.48f, 0.11f), woodMat, null, false);
                }
            }
        }
    }

    private static void BuildGates(Terrain terrain, Transform parent, Material stoneMat, Material stoneDarkMat)
    {
        float y = SampleHeight(_heightsMeters, PGates.x, PGates.y);
        Vector2 dir = (PAltar - PGates).normalized;
        float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        GameObject root = new GameObject("SacredGrove_Gates");
        SceneManager.MoveGameObjectToScene(root, _buildScene);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(PGates.x, y, PGates.y);
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        CreateBox(root.transform, "PillarLeft", new Vector3(-3.2f, 3.2f, 0f), new Vector3(2.0f, 6.4f, 2.0f), stoneMat);
        CreateBox(root.transform, "PillarRight", new Vector3(3.2f, 3.2f, 0f), new Vector3(2.0f, 6.4f, 2.0f), stoneMat);
        CreateBox(root.transform, "Lintel", new Vector3(0f, 6.8f, 0f), new Vector3(8.8f, 1.2f, 2.0f), stoneMat);
        CreateBox(root.transform, "GateLeafLeft", new Vector3(-1.5f, 2.2f, 0f), new Vector3(2.6f, 4.2f, 0.25f), stoneDarkMat);
        CreateBox(root.transform, "GateLeafRight", new Vector3(1.5f, 2.2f, 0f), new Vector3(2.6f, 4.2f, 0.25f), stoneDarkMat);
    }

    private static void BuildIdol(Terrain terrain, Transform parent, Material stoneMat, Material stoneDarkMat)
    {
        float y = SampleHeight(_heightsMeters, PIdol.x, PIdol.y);
        GameObject root = new GameObject("Idol_Ushkong");
        SceneManager.MoveGameObjectToScene(root, _buildScene);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(PIdol.x, y, PIdol.y);
        root.transform.localScale = Vector3.one * 1.35f;
        CreatePrimitive(root.transform, PrimitiveType.Cylinder, "Pedestal", new Vector3(0f, 0.8f, 0f), new Vector3(2.2f, 0.8f, 2.2f), stoneDarkMat);
        CreateBox(root.transform, "Torso", new Vector3(0f, 2.9f, 0f), new Vector3(1.7f, 3.4f, 1.5f), stoneMat);
        CreatePrimitive(root.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 5.25f, 0f), new Vector3(1.4f, 1.6f, 1.4f), stoneMat);
        CreateBox(root.transform, "HornLeft", new Vector3(-0.85f, 6.15f, 0f), new Vector3(0.28f, 1.4f, 0.28f), stoneMat, Quaternion.Euler(0f, 0f, 25f));
        CreateBox(root.transform, "HornRight", new Vector3(0.85f, 6.15f, 0f), new Vector3(0.28f, 1.4f, 0.28f), stoneMat, Quaternion.Euler(0f, 0f, -25f));
    }

    private static void BuildAltar(Terrain terrain, Transform parent, Material stoneMat, Material stoneDarkMat)
    {
        float y = SampleHeight(_heightsMeters, PAltar.x, PAltar.y);
        GameObject root = new GameObject("SacredGrove_Altar");
        SceneManager.MoveGameObjectToScene(root, _buildScene);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(PAltar.x, y, PAltar.y);
        CreateBox(root.transform, "Base", new Vector3(0f, 0.45f, 0f), new Vector3(2.6f, 0.9f, 1.5f), stoneMat);
        CreateBox(root.transform, "Top", new Vector3(0f, 1.05f, 0f), new Vector3(2.1f, 0.3f, 1.15f), stoneDarkMat);
        CreateBox(root.transform, "PillarLeft", new Vector3(-1.5f, 1.5f, 0f), new Vector3(0.45f, 3.0f, 0.45f), stoneMat);
        CreateBox(root.transform, "PillarRight", new Vector3(1.5f, 1.5f, 0f), new Vector3(0.45f, 3.0f, 0.45f), stoneMat);
    }

    private static void BuildCamp(Terrain terrain, Transform parent, Material woodMat, Material stoneMat, Material fireMat)
    {
        float y = SampleHeight(_heightsMeters, PCamp.x, PCamp.y);
        GameObject root = new GameObject("GnidaCamp");
        SceneManager.MoveGameObjectToScene(root, _buildScene);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(PCamp.x, y, PCamp.y);
        CreatePrimitive(root.transform, PrimitiveType.Cylinder, "FireRing", new Vector3(0f, 0.15f, 0f), new Vector3(1.3f, 0.1f, 1.3f), stoneMat);
        CreateBox(root.transform, "Log1", new Vector3(0f, 0.35f, 0f), new Vector3(1.2f, 0.18f, 0.18f), woodMat, Quaternion.Euler(0f, 20f, 15f));
        CreateBox(root.transform, "Log2", new Vector3(0f, 0.42f, 0f), new Vector3(1.2f, 0.18f, 0.18f), woodMat, Quaternion.Euler(0f, 70f, -15f));
        CreatePrimitive(root.transform, PrimitiveType.Sphere, "FireGlow", new Vector3(0f, 0.65f, 0f), new Vector3(0.45f, 0.7f, 0.45f), fireMat);
        CreateBox(root.transform, "Tent", new Vector3(2.6f, 1.2f, 0f), new Vector3(2.6f, 2.4f, 2.8f), woodMat);
    }

    private static void BuildTomb(Terrain terrain, Transform parent, Material woodMat, Material stoneMat, Material stoneDarkMat)
    {
        float y = SampleHeight(_heightsMeters, PTomb.x, PTomb.y);
        GameObject root = new GameObject("Tomb_Paskuda");
        SceneManager.MoveGameObjectToScene(root, _buildScene);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(PTomb.x, y, PTomb.y);
        root.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

        // Надгробная плита и крест
        CreateBox(root.transform, "GraveSlab", new Vector3(0f, 0.22f, 0f), new Vector3(1.15f, 0.44f, 2.4f), stoneDarkMat);
        CreateBox(root.transform, "CrossVertical", new Vector3(0f, 1.75f, -0.95f), new Vector3(0.20f, 2.6f, 0.20f), woodMat);
        CreateBox(root.transform, "CrossBeam", new Vector3(0f, 2.35f, -0.95f), new Vector3(1.15f, 0.20f, 0.20f), woodMat);
        CreateBox(root.transform, "CrossBase", new Vector3(0f, 0.55f, -0.95f), new Vector3(0.65f, 0.55f, 0.65f), stoneMat);
        // Каменная оградка-валуны
        CreateBox(root.transform, "StoneLeft", new Vector3(-1.25f, 0.35f, 0.1f), new Vector3(0.55f, 0.7f, 1.1f), stoneMat, Quaternion.Euler(0f, 18f, 0f));
        CreateBox(root.transform, "StoneRight", new Vector3(1.25f, 0.3f, 0.15f), new Vector3(0.55f, 0.6f, 1.2f), stoneMat, Quaternion.Euler(0f, -22f, 0f));
        CreateBox(root.transform, "SmallStone", new Vector3(0.9f, 0.15f, -1.15f), new Vector3(0.5f, 0.3f, 0.45f), stoneDarkMat, Quaternion.Euler(0f, 25f, 0f));
    }

    private static void CreateBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, Quaternion? localRot = null, bool worldSpacePos = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        SceneManager.MoveGameObjectToScene(go, _buildScene);
        go.transform.SetParent(parent, false);
        if (worldSpacePos)
        {
            go.transform.position = localPos;
        }
        else
        {
            go.transform.localPosition = localPos;
        }
        go.transform.localRotation = localRot ?? Quaternion.identity;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static GameObject CreatePrimitive(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        SceneManager.MoveGameObjectToScene(go, _buildScene);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static void CreatePoi(Transform parent, string name, Vector2 pos, Terrain terrain)
    {
        float y = SampleHeight(_heightsMeters, pos.x, pos.y);
        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, _buildScene);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, y + 0.5f, pos.y);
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
        player.transform.rotation = Quaternion.Euler(0f, 49f, 0f);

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
        Vector3 forward = player.transform.forward;
        GameObject camClone = UnityEngine.Object.Instantiate(srcCamera);
        camClone.name = "Main Camera";
        SceneManager.MoveGameObjectToScene(camClone, scene);
        camClone.transform.position = new Vector3(startPos.x, startPos.y + 3f, startPos.z) - forward * 5f;
        camClone.transform.rotation = Quaternion.Euler(15f, 49f, 0f);
        var cam = camClone.GetComponent<Camera>();
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.55f, 0.72f, 0.86f);
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 2500f;
            Type camDataType = FindRuntimeType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
            if (camDataType != null)
            {
                var camData = camClone.GetComponent(camDataType);
                if (camData == null) camData = camClone.AddComponent(camDataType);
                var ppProp = camDataType.GetProperty("renderPostProcessing");
                if (ppProp != null && ppProp.CanWrite) ppProp.SetValue(camData, true, null);
            }
        }

        GameObject cineClone = UnityEngine.Object.Instantiate(srcCine);
        cineClone.name = "CinemachineCamera";
        SceneManager.MoveGameObjectToScene(cineClone, scene);
        Transform target = player.transform.Find("CameraTarget");
        if (target != null)
        {
            SetCinemachineTarget(cineClone, target);
        }
        cineClone.transform.position = new Vector3(startPos.x, startPos.y + 3f, startPos.z) - forward * 5f;

        var controller = player.GetComponent<PlayerController>();
        if (controller != null && camClone != null)
        {
            var so = new SerializedObject(controller);
            so.FindProperty("cameraTransform").objectReferenceValue = camClone.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void CreateDarkPlateauAtmosphere(Scene scene)
    {
        Type profileType = FindRuntimeType("UnityEngine.Rendering.VolumeProfile");
        Type volumeType = FindRuntimeType("UnityEngine.Rendering.Volume");
        Type colorAdjType = FindRuntimeType("UnityEngine.Rendering.Universal.ColorAdjustments");
        if (profileType == null || volumeType == null)
        {
            Debug.LogWarning("[TestIslandTerrainBuilder] Volume/VolumeProfile не найдены — локальные сумерки не созданы");
            return;
        }
        string profilePath = OutputFolder + "/DarkPlateau_TwilightProfile.asset";
        var existingProfile = AssetDatabase.LoadAssetAtPath(profilePath, profileType);
        if (existingProfile != null) AssetDatabase.DeleteAsset(profilePath);
        var profile = ScriptableObject.CreateInstance(profileType);
        profile.name = "DarkPlateau_TwilightProfile";
        AssetDatabase.CreateAsset(profile, profilePath);

        if (colorAdjType != null)
        {
            var addMethod = profileType.GetMethod("Add", new[] { typeof(Type), typeof(bool) });
            object ca = addMethod != null ? addMethod.Invoke(profile, new object[] { colorAdjType, true }) : null;
            if (ca != null)
            {
                var caObj = ca as UnityEngine.Object;
                if (caObj != null) AssetDatabase.AddObjectToAsset(caObj, profile);
                var activeProp = colorAdjType.GetProperty("active");
                if (activeProp != null && activeProp.CanWrite) activeProp.SetValue(ca, true, null);
                // Чуть светлее прежнего «сумерек», но лес остаётся мрачным и тёмным
                SetVolumeParamReflect(ca, "postExposure", -0.85f);
                SetVolumeParamReflect(ca, "colorFilter", new Color(0.58f, 0.69f, 0.86f, 1f));
                SetVolumeParamReflect(ca, "saturation", -22f);
                SetVolumeParamReflect(ca, "contrast", 7f);
                if (caObj != null) EditorUtility.SetDirty(caObj);
            }
        }
        EditorUtility.SetDirty(profile);

        var go = new GameObject("DarkPlateau_TwilightVolume");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = new Vector3(100f, 45f, 475f);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(190f, 130f, 345f);
        var vol = go.AddComponent(volumeType);
        SetMemberReflect(vol, "isGlobal", false);
        SetMemberReflect(vol, "priority", 10f);
        SetMemberReflect(vol, "blendDistance", 22f);
        SetMemberReflect(vol, "weight", 1f);
        SetMemberReflect(vol, "sharedProfile", profile);
    }

    private static void SetMemberReflect(object obj, string name, object value)
    {
        if (obj == null) return;
        var t = obj.GetType();
        var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        if (p != null && p.CanWrite) { p.SetValue(obj, value, null); return; }
        var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f != null) f.SetValue(obj, value);
    }

    private static void SetVolumeParamReflect(object comp, string name, object value)
    {
        if (comp == null) return;
        var f = comp.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) return;
        var param = f.GetValue(comp);
        if (param == null) return;
        try
        {
            var m = param.GetType().GetMethod("Override", BindingFlags.Public | BindingFlags.Instance);
            if (m != null) m.Invoke(param, new[] { value });
        }
        catch { }
        try
        {
            var vp = param.GetType().GetProperty("value", BindingFlags.Public | BindingFlags.Instance);
            if (vp != null && vp.CanWrite) vp.SetValue(param, value, null);
        }
        catch { }
    }

    private static Type FindRuntimeType(string fullName)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = asm.GetType(fullName);
            if (t != null) return t;
        }
        return null;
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
        SceneManager.MoveGameObjectToScene(go, _buildScene);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static float RiverX(float z)
    {
        return 490f + 24.5f * Mathf.Sin((z - 70f) * 0.0114286f) + 8.4f * Mathf.Sin(z * 0.0357143f);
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
        if (_roads == null) return min;
        foreach (var road in _roads)
        {
            float extraR = road.HalfWidthRight > 0f ? road.HalfWidthRight - road.HalfWidth : 0f;
            for (int s = 0; s < road.Points.Length - 1; s++)
            {
                Vector2 a = road.Points[s];
                Vector2 b = road.Points[s + 1];
                float abx = b.x - a.x;
                float abz = b.y - a.y;
                float lenSq = Mathf.Max(0.0001f, abx * abx + abz * abz);
                float tLoc = Mathf.Clamp01(((p.x - a.x) * abx + (p.y - a.y) * abz) / lenSq);
                if (road.FadeOutEnd && RoadProgress(road, s, tLoc) > 0.84f) continue;
                float px = a.x + abx * tLoc;
                float pz = a.y + abz * tLoc;
                float dx = p.x - px;
                float dz = p.y - pz;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (extraR > 0f)
                {
                    // на правой (горной) стороне дорога шире — учитываем это как уменьшение зазора
                    float sideDot = dx * abz - dz * abx;
                    if (sideDot >= 0f) d -= extraR;
                }
                if (d < 0f) d = 0f;
                if (d < min) min = d;
            }
        }
        return min;
    }

    private static float RoadWeight(float x, float z)
    {
        float best = 0f;
        if (_roads == null) return 0f;
        foreach (var road in _roads)
        {
            float halfR = road.HalfWidthRight > 0f ? road.HalfWidthRight : road.HalfWidth;
            float shoulderR = road.ShoulderRight >= 0f ? road.ShoulderRight : road.Shoulder;
            float maxDist = Mathf.Max(Mathf.Max(road.HalfWidth, halfR) * 1.45f, Mathf.Max(road.HalfWidth + road.Shoulder, halfR + shoulderR));
            for (int s = 0; s < road.Points.Length - 1; s++)
            {
                Vector2 a = road.Points[s];
                Vector2 b = road.Points[s + 1];
                float abx = b.x - a.x;
                float abz = b.y - a.y;
                float lenSq = Mathf.Max(0.0001f, abx * abx + abz * abz);
                float tLoc = Mathf.Clamp01(((x - a.x) * abx + (z - a.y) * abz) / lenSq);
                float fade = RoadFade(road, s, tLoc);
                if (fade <= 0.001f) continue;
                float d = DistToSegment(x, z, a.x, a.y, b.x, b.y);
                if (d > maxDist) continue;
                float px = a.x + abx * tLoc;
                float pz = a.y + abz * tLoc;
                float sideDot = (x - px) * abz - (z - pz) * abx;
                float half = sideDot >= 0f ? halfR : road.HalfWidth;
                float w = (1f - Smooth(half * 0.8f, half * 1.45f, d)) * fade;
                if (w > best) best = w;
            }
        }
        return Mathf.Clamp01(best);
    }

    private static float[] BuildCumulativeLengths(Vector2[] pts)
    {
        float[] cum = new float[pts.Length];
        for (int i = 1; i < pts.Length; i++)
            cum[i] = cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
        return cum;
    }

    private static void GroveProject(float x, float z, out float t, out float dist)
    {
        float bestDistSq = float.MaxValue;
        float bestArc = 0f;
        bool behindStart = false;
        for (int i = 0; i < GroveLine.Length - 1; i++)
        {
            Vector2 a = GroveLine[i];
            Vector2 b = GroveLine[i + 1];
            float abx = b.x - a.x;
            float abz = b.y - a.y;
            float lenSq = abx * abx + abz * abz;
            float dot = (x - a.x) * abx + (z - a.y) * abz;
            float u = lenSq > 0.0001f ? Mathf.Clamp01(dot / lenSq) : 0f;
            float px = a.x + abx * u;
            float pz = a.y + abz * u;
            float dx = x - px;
            float dz = z - pz;
            float dsq = dx * dx + dz * dz;
            if (dsq < bestDistSq)
            {
                bestDistSq = dsq;
                bestArc = GroveCum[i] + Mathf.Sqrt(lenSq) * u;
                behindStart = (i == 0 && dot < 0f);
            }
        }
        dist = Mathf.Sqrt(bestDistSq);
        if (behindStart) bestArc = -dist;
        t = GroveLength > 0.0001f ? bestArc / GroveLength : 0f;
    }

    private static void GrovePointAt(float t, out float x, out float z)
    {
        float target = Mathf.Clamp01(t) * GroveLength;
        for (int i = 0; i < GroveLine.Length - 1; i++)
        {
            if (GroveCum[i + 1] >= target || i == GroveLine.Length - 2)
            {
                float segLen = GroveCum[i + 1] - GroveCum[i];
                float u = segLen > 0.0001f ? Mathf.Clamp01((target - GroveCum[i]) / segLen) : 0f;
                Vector2 p = Vector2.Lerp(GroveLine[i], GroveLine[i + 1], u);
                x = p.x; z = p.y;
                return;
            }
        }
        x = GroveLine[GroveLine.Length - 1].x;
        z = GroveLine[GroveLine.Length - 1].y;
    }

    private static void GroveTangentAt(float t, out float tx, out float tz)
    {
        float target = Mathf.Clamp01(t) * GroveLength;
        for (int i = 0; i < GroveLine.Length - 1; i++)
        {
            if (GroveCum[i + 1] >= target || i == GroveLine.Length - 2)
            {
                Vector2 dir = (GroveLine[i + 1] - GroveLine[i]).normalized;
                tx = dir.x; tz = dir.y;
                return;
            }
        }
        tx = 0f; tz = 1f;
    }

    private static float GroveHalfWidth(float t)
    {
        float open = Smooth(0.015f, 0.14f, t);
        float close = Smooth(0.90f, 1.0f, t);
        return 5.5f + 32.5f * open - 10f * close;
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

    private static Texture2D CreateCropTexture()
    {
        int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.name = "T_CropField";
        var px = new Color[size * size];
        Color dark = new Color(0.32f, 0.22f, 0.07f, 1f);
        Color mid = new Color(0.58f, 0.42f, 0.14f, 1f);
        Color light = new Color(0.86f, 0.72f, 0.34f, 1f);
        for (int y = 0; y < size; y++)
        {
            float fy = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                float fx = x / (float)size;
                // Полосы-ряды злаков (периодические по обеим осям для бесшовной тайлинг-текстуры)
                float row = 0.5f + 0.5f * Mathf.Sin((fy * Mathf.PI * 2f) * 9f + Mathf.Sin(fx * Mathf.PI * 2f) * 1.2f);
                float n = Fbm(fx * 7f + 3f, fy * 7f + 7f, 3);
                float n2 = Mathf.PerlinNoise(fx * 38f + 11f, fy * 38f + 2f);
                float t = Mathf.Clamp01(n * 0.64f + row * 0.36f);
                Color c = Color.Lerp(dark, mid, t);
                c = Color.Lerp(c, light, Mathf.Clamp01((n2 - 0.4f) * 1.3f + (row - 0.5f) * 0.35f));
                if (n2 > 0.73f) c *= 0.82f;
                c.a = 1f;
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply(true, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        AssetDatabase.CreateAsset(tex, OutputFolder + "/T_CropField.asset");
        return tex;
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

    private static Material CreateWaterVariant(string name, Material source, Color color, Color fadeColor, float depthFade, float normalStrength, Color foamColor)
    {
        if (source == null) return null;
        var mat = new Material(source) { name = name };
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_FadeColor")) mat.SetColor("_FadeColor", fadeColor);
        if (mat.HasProperty("_DepthFadeDistance")) mat.SetFloat("_DepthFadeDistance", depthFade);
        if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", normalStrength);
        if (mat.HasProperty("_FoamColor")) mat.SetColor("_FoamColor", foamColor);
        string path = OutputFolder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mat, path);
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
