using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Game.TestIsland.EditorTools
{
    /// <summary>
    /// Создаёт оптимизированных деревенских/лесных животных из ассетов ithappy Animals_FREE:
    /// общие AnimatorController'ы (Idle/Walk/Run через параметр Speed), префабы с NavMeshAgent
    /// и расставляет 3 собак, 10 куриц и 10 оленей в ограниченных зонах NavMesh.
    /// </summary>
    public static class TestIslandAnimalSetup
    {
        private const string ScenePath = "Assets/Scenes/TestIsland_Terrain.unity";
        private const string AnimalsRoot = "Assets/TestIsland/Animals";
        private const string ControllersFolder = AnimalsRoot + "/Controllers";
        private const string PrefabsFolder = AnimalsRoot + "/Prefabs";
        private const string SceneRootName = "TestIsland_Animals";
        private const string AssetRoot = "Assets/ImportingAssets/ithappy/Animals_FREE";

        private const int VillageArea = 5;
        private const int ForestArea = 6;
        private const int HillsArea = 7;

        private static readonly Vector2 VillageAnchorXZ = new Vector2(472f, 247f);
        private static readonly Vector2 ForestAnchorXZ = new Vector2(120f, 225f);
        private static readonly Vector2 HillsAnchorXZ = new Vector2(110f, 400f);

        private sealed class SpeciesDef
        {
            public string Id;
            public string SourcePrefab;
            public string MeshFbx;
            public string IdleClip;
            public string WalkClip;
            public string RunClip;
            public string PrefabName;
            public string ControllerName;
            public float AgentRadius;
            public float AgentHeight;
            public float WalkSpeed;
            public float RunSpeed;
            public float RunChance;
            public float InnerRadius;
            public float RoamRadius;
            public float AngularSpeed;
            public float Acceleration;
            public float StoppingDistance;
            public float TargetSampleRadius;
            public Vector2 IdleDuration;
        }

        private static readonly SpeciesDef[] Species =
        {
            new SpeciesDef
            {
                Id = "Dog",
                SourcePrefab = AssetRoot + "/Prefabs/Dog_001.prefab",
                MeshFbx = AssetRoot + "/Meshes/Dog_001.fbx",
                IdleClip = "Dog_001_idle",
                WalkClip = "Dog_001_walk",
                RunClip = "Dog_001_run",
                PrefabName = "Animal_Dog",
                ControllerName = "Animal_Dog",
                AgentRadius = 0.3f,
                AgentHeight = 0.65f,
                WalkSpeed = 1.05f,
                RunSpeed = 3.2f,
                RunChance = 0.25f,
                InnerRadius = 2.0f,
                RoamRadius = 16f,
                AngularSpeed = 240f,
                Acceleration = 8f,
                StoppingDistance = 0.35f,
                TargetSampleRadius = 5f,
                IdleDuration = new Vector2(2.5f, 6.5f)
            },
            new SpeciesDef
            {
                Id = "Chicken",
                SourcePrefab = AssetRoot + "/Prefabs/Chicken_001.prefab",
                MeshFbx = AssetRoot + "/Meshes/Chicken_001.fbx",
                IdleClip = "Chicken_001_idle",
                WalkClip = "Chicken_003_walk",
                RunClip = "Chicken_002_run",
                PrefabName = "Animal_Chicken",
                ControllerName = "Animal_Chicken",
                AgentRadius = 0.2f,
                AgentHeight = 0.55f,
                WalkSpeed = 0.65f,
                RunSpeed = 1.8f,
                RunChance = 0.14f,
                InnerRadius = 1.2f,
                RoamRadius = 7.5f,
                AngularSpeed = 280f,
                Acceleration = 7f,
                StoppingDistance = 0.2f,
                TargetSampleRadius = 3.5f,
                IdleDuration = new Vector2(2f, 5.5f)
            },
            new SpeciesDef
            {
                Id = "Deer",
                SourcePrefab = AssetRoot + "/Prefabs/Deer_001.prefab",
                MeshFbx = AssetRoot + "/Meshes/Deer_001.fbx",
                IdleClip = "Deer_001_idle",
                WalkClip = "Deer_001_walk",
                RunClip = "Deer_001_run",
                PrefabName = "Animal_Deer",
                ControllerName = "Animal_Deer",
                AgentRadius = 0.34f,
                AgentHeight = 1.5f,
                WalkSpeed = 1.15f,
                RunSpeed = 3.4f,
                RunChance = 0.28f,
                InnerRadius = 3f,
                RoamRadius = 29f,
                AngularSpeed = 200f,
                Acceleration = 7f,
                StoppingDistance = 0.45f,
                TargetSampleRadius = 6f,
                IdleDuration = new Vector2(3f, 8f)
            }
        };

        private struct Placement
        {
            public string Name;
            public Vector2 Position;
            public Vector2 Center;
            public float Radius;
            public float Yaw;
            public int Area;
            public int Priority;
        }

        private static readonly Placement[] Placements = BuildPlacements();

        [MenuItem("Tools/TestIsland/Build Animals")]
        public static void BuildAnimals()
        {
            EnsureFolder(AnimalsRoot);
            EnsureFolder(ControllersFolder);
            EnsureFolder(PrefabsFolder);

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            var controllers = new Dictionary<string, AnimatorController>();
            var prefabs = new Dictionary<string, GameObject>();
            foreach (SpeciesDef def in Species)
            {
                AnimationClip idle = FindClip(def.MeshFbx, def.IdleClip);
                AnimationClip walk = FindClip(def.MeshFbx, def.WalkClip);
                AnimationClip run = FindClip(def.MeshFbx, def.RunClip);
                if (idle == null || walk == null || run == null)
                    throw new InvalidOperationException($"[TestIslandAnimals] Не найдены клипы для {def.Id}: idle={idle != null}, walk={walk != null}, run={run != null}");

                AnimatorController controller = BuildController(def, idle, walk, run);
                controllers[def.Id] = controller;
                prefabs[def.Id] = BuildPrefab(def, controller);
            }

            SetupScene(prefabs);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TestIslandAnimals] Созданы контроллеры ({controllers.Count}), префабы ({prefabs.Count}) и размещены {Placements.Length} животных.");
        }

        private static Placement[] BuildPlacements()
        {
            var list = new List<Placement>();

            // Деревня: 3 собаки в разных дворах.
            list.Add(new Placement { Name = "Dog_01", Position = new Vector2(464f, 273f), Center = new Vector2(466f, 272f), Radius = 17f, Yaw = 120f, Area = VillageArea, Priority = 35 });
            list.Add(new Placement { Name = "Dog_02", Position = new Vector2(433f, 251f), Center = new Vector2(438f, 248f), Radius = 15f, Yaw = 45f, Area = VillageArea, Priority = 42 });
            list.Add(new Placement { Name = "Dog_03", Position = new Vector2(496f, 269f), Center = new Vector2(492f, 270f), Radius = 15f, Yaw = 220f, Area = VillageArea, Priority = 49 });

            // Деревня: 10 куриц тремя небольшими группами по дворам.
            Vector2[] chickenPositions =
            {
                new Vector2(436f, 270f), new Vector2(440f, 266f), new Vector2(434f, 264f), new Vector2(442f, 272f),
                new Vector2(467f, 224f), new Vector2(471f, 220f), new Vector2(465f, 219f),
                new Vector2(500f, 255f), new Vector2(505f, 250f), new Vector2(499f, 259f)
            };
            Vector2[] chickenCenters =
            {
                new Vector2(438f, 268f), new Vector2(438f, 268f), new Vector2(438f, 268f), new Vector2(438f, 268f),
                new Vector2(469f, 222f), new Vector2(469f, 222f), new Vector2(469f, 222f),
                new Vector2(502f, 253f), new Vector2(502f, 253f), new Vector2(502f, 253f)
            };
            for (int i = 0; i < chickenPositions.Length; i++)
            {
                list.Add(new Placement
                {
                    Name = $"Chicken_{i + 1:00}",
                    Position = chickenPositions[i],
                    Center = chickenCenters[i],
                    Radius = 7.5f,
                    Yaw = i * 73f,
                    Area = VillageArea,
                    Priority = 55 + (i % 10)
                });
            }

            // Лес (заброшенная чаща): 5 оленей.
            Vector2 forestCenter = new Vector2(120f, 225f);
            Vector2[] forestPositions =
            {
                new Vector2(103f, 214f), new Vector2(119f, 205f), new Vector2(136f, 219f),
                new Vector2(141f, 233f), new Vector2(112f, 240f)
            };
            for (int i = 0; i < forestPositions.Length; i++)
            {
                list.Add(new Placement
                {
                    Name = $"Deer_Forest_{i + 1:00}",
                    Position = forestPositions[i],
                    Center = forestCenter,
                    Radius = 29f,
                    Yaw = i * 67f,
                    Area = ForestArea,
                    Priority = 30 + i * 3
                });
            }

            // Холмы к северу от леса: 5 оленей.
            Vector2 hillsCenter = new Vector2(108f, 400f);
            Vector2[] hillsPositions =
            {
                new Vector2(86f, 388f), new Vector2(103f, 375f), new Vector2(127f, 390f),
                new Vector2(96f, 413f), new Vector2(118f, 424f)
            };
            for (int i = 0; i < hillsPositions.Length; i++)
            {
                list.Add(new Placement
                {
                    Name = $"Deer_Hills_{i + 1:00}",
                    Position = hillsPositions[i],
                    Center = hillsCenter,
                    Radius = 30f,
                    Yaw = 25f + i * 61f,
                    Area = HillsArea,
                    Priority = 30 + (i + 5) * 3
                });
            }

            return list.ToArray();
        }

        private static AnimationClip FindClip(string fbxPath, string clipName)
        {
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is AnimationClip clip && clip.name == clipName)
                    return clip;
            }
            return null;
        }

        private static AnimatorController BuildController(SpeciesDef def, AnimationClip idle, AnimationClip walk, AnimationClip run)
        {
            string path = $"{ControllersFolder}/{def.ControllerName}.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            AnimatorState state = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree);
            state.speed = 1f;
            state.writeDefaultValues = true;

            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 0.5f);
            tree.AddChild(run, 1f);
            tree.minThreshold = 0f;
            tree.maxThreshold = 1f;

            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static GameObject BuildPrefab(SpeciesDef def, AnimatorController controller)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(def.SourcePrefab);
            if (source == null)
                throw new InvalidOperationException($"[TestIslandAnimals] Не найден исходный префаб {def.SourcePrefab}");

            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.name = def.PrefabName;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Убираем управление от игрока и CharacterController: двигать животное будет NavMeshAgent.
            // Удаляем в несколько проходов: MovePlayerInput требует CreatureMover, а тот — CharacterController.
            RemoveBehaviours(go, "ithappy.Animals_FREE.MovePlayerInput");
            RemoveBehaviours(go, "ithappy.Animals_FREE.CreatureMover");
            foreach (CharacterController cc in go.GetComponentsInChildren<CharacterController>(true))
                UnityEngine.Object.DestroyImmediate(cc);
            if (go.GetComponent<CharacterController>() != null ||
                go.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m != null && m.GetType().Namespace == "ithappy.Animals_FREE"))
                throw new InvalidOperationException($"[TestIslandAnimals] Не удалось очистить исходные компоненты {def.Id}");

            Animator animator = go.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.updateMode = AnimatorUpdateMode.Normal;

            SkinnedMeshRenderer smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null)
            {
                smr.updateWhenOffscreen = false;
                smr.skinnedMotionVectors = false;
                smr.allowOcclusionWhenDynamic = true;
            }

            NavMeshAgent agent = go.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.agentTypeID = 0;
            agent.radius = def.AgentRadius;
            agent.height = def.AgentHeight;
            agent.speed = def.WalkSpeed;
            agent.angularSpeed = def.AngularSpeed;
            agent.acceleration = def.Acceleration;
            agent.stoppingDistance = def.StoppingDistance;
            agent.autoBraking = true;
            agent.autoRepath = true;
            agent.updateRotation = true;
            agent.updateUpAxis = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.avoidancePriority = 50;
            agent.areaMask = 1 << VillageArea;

            AnimalWanderer wanderer = go.AddComponent<AnimalWanderer>();
            var so = new SerializedObject(wanderer);
            so.FindProperty("roamCenter").vector3Value = Vector3.zero;
            so.FindProperty("roamRadius").floatValue = def.RoamRadius;
            so.FindProperty("innerRadius").floatValue = def.InnerRadius;
            so.FindProperty("navAreaIndex").intValue = VillageArea;
            so.FindProperty("targetSampleRadius").floatValue = def.TargetSampleRadius;
            so.FindProperty("walkSpeed").floatValue = def.WalkSpeed;
            so.FindProperty("runSpeed").floatValue = def.RunSpeed;
            so.FindProperty("runChance").floatValue = def.RunChance;
            so.FindProperty("idleDuration").vector2Value = def.IdleDuration;
            so.ApplyModifiedPropertiesWithoutUndo();

            string prefabPath = $"{PrefabsFolder}/{def.PrefabName}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            if (prefab == null)
                throw new InvalidOperationException($"[TestIslandAnimals] Не удалось сохранить префаб {prefabPath}");
            return prefab;
        }

        private static void RemoveBehaviours(GameObject go, string fullTypeName)
        {
            foreach (MonoBehaviour behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour != null && behaviour.GetType().FullName == fullTypeName)
                    UnityEngine.Object.DestroyImmediate(behaviour);
            }
        }

        private static void SetupScene(Dictionary<string, GameObject> prefabs)
        {
            GameObject oldRoot = GameObject.Find(SceneRootName);
            if (oldRoot != null)
                UnityEngine.Object.DestroyImmediate(oldRoot);

            var root = new GameObject(SceneRootName);
            Transform anchorsRoot = CreateChild(root.transform, "Anchors").transform;
            Transform zoneRoot = CreateChild(root.transform, "Zones").transform;

            Transform villageAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_Village", VillageAnchorXZ);
            Transform forestAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_Forest", ForestAnchorXZ);
            Transform hillsAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_Hills", HillsAnchorXZ);

            CreateNavZone(zoneRoot, "NavMeshZone_AnimalVillage", villageAnchor, 110f, 2.5f, VillageArea);
            CreateNavZone(zoneRoot, "NavMeshZone_AnimalForest", forestAnchor, 120f, 2.5f, ForestArea);
            CreateNavZone(zoneRoot, "NavMeshZone_AnimalHills", hillsAnchor, 120f, 2.5f, HillsArea);

            Transform dogsRoot = CreateChild(root.transform, "Dogs").transform;
            Transform chickensRoot = CreateChild(root.transform, "Chickens").transform;
            Transform forestDeerRoot = CreateChild(root.transform, "Deer_Forest").transform;
            Transform hillsDeerRoot = CreateChild(root.transform, "Deer_Hills").transform;

            foreach (Placement p in Placements)
            {
                string speciesId;
                Transform parent;
                if (p.Name.StartsWith("Dog_"))
                {
                    speciesId = "Dog";
                    parent = dogsRoot;
                }
                else if (p.Name.StartsWith("Chicken_"))
                {
                    speciesId = "Chicken";
                    parent = chickensRoot;
                }
                else
                {
                    speciesId = "Deer";
                    parent = p.Area == ForestArea ? forestDeerRoot : hillsDeerRoot;
                }

                PlaceAnimal(prefabs[speciesId], parent, p);
            }

            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector2 xz)
        {
            GameObject go = CreateChild(parent, name);
            go.transform.position = OnGround(xz.x, xz.y);
            return go.transform;
        }

        private static void CreateNavZone(Transform parent, string name, Transform anchor, float zoneSize, float cellSize, int area)
        {
            GameObject go = CreateChild(parent, name);
            go.transform.position = Vector3.zero;
            var zone = go.AddComponent<LocalDynamicNavMesh>();
            var so = new SerializedObject(zone);
            SerializedProperty targets = so.FindProperty("targets");
            targets.arraySize = 1;
            targets.GetArrayElementAtIndex(0).objectReferenceValue = anchor;
            so.FindProperty("zoneSize").floatValue = zoneSize;
            so.FindProperty("cellSize").floatValue = cellSize;
            so.FindProperty("rebuildDistance").floatValue = 0f;
            so.FindProperty("navArea").intValue = area;
            so.FindProperty("includeBridge").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void PlaceAnimal(GameObject prefab, Transform parent, Placement p)
        {
            var animal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            animal.name = p.Name;
            animal.transform.position = OnGround(p.Position.x, p.Position.y);
            animal.transform.rotation = Quaternion.Euler(0f, p.Yaw, 0f);

            NavMeshAgent agent = animal.GetComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.avoidancePriority = p.Priority;

            AnimalWanderer wanderer = animal.GetComponent<AnimalWanderer>();
            var so = new SerializedObject(wanderer);
            so.FindProperty("roamCenter").vector3Value = OnGround(p.Center.x, p.Center.y);
            so.FindProperty("roamRadius").floatValue = p.Radius;
            so.FindProperty("navAreaIndex").intValue = p.Area;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Vector3 OnGround(float x, float z)
        {
            Terrain terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : UnityEngine.Object.FindFirstObjectByType<Terrain>();
            float y = terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;
            return new Vector3(x, y, z);
        }

        private static GameObject CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
