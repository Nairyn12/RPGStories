using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Game.TestIsland;

namespace Game.TestIsland.EditorTools
{
    /// <summary>
    /// Создаёт новые (не переиспользуя старую систему NPC_AI) префабы, Animator Controller,
    /// материалы и расставляет простых NPC-имитаций в сцене TestIsland_Terrain,
    /// а также локальный туман/мрак/мошкару вокруг Идола.
    /// </summary>
    public static class TestIslandNpcSetup
    {
        private const string Root = "Assets/TestIsland";
        private const string ScenePath = "Assets/Scenes/TestIsland_Terrain.unity";
        private const string ModelPath = Root + "/Art/Character/character.fbx";
        private const string AnimFolder = Root + "/Art/Animations";
        private const string PrefabsFolder = Root + "/Prefabs";
        private const string VariantsFolder = Root + "/Prefabs/Variants";
        private const string MaterialsFolder = Root + "/Materials";
        private const string VariantsMaterialsFolder = Root + "/Materials/Variants";
        private const string ControllerPath = Root + "/Animations/NPC_Imitator.controller";
        private const string AtmosphereFolder = Root + "/Atmosphere";
        // Дизайн-координаты сцены заданы в пространстве 700x700 и сжимаются в мир 550x550.
        private const float S = TestIslandTerrainBuilder.WorldScale;

        private static Vector2 W(float designX, float designZ)
        {
            return new Vector2(designX * S, designZ * S);
        }

        private class RoleDef
        {
            public string Id;
            public string Display;
            public Color Body;
            public Color Joints;
            public float Scale;
        }

        private static readonly RoleDef[] Roles =
        {
            new RoleDef { Id = "Elder", Display = "Староста", Body = new Color(0.42f, 0.26f, 0.22f), Joints = new Color(0.28f, 0.25f, 0.24f), Scale = 1.05f },
            new RoleDef { Id = "Gnida", Display = "Гнида", Body = new Color(0.19f, 0.31f, 0.21f), Joints = new Color(0.21f, 0.22f, 0.20f), Scale = 0.92f },
            new RoleDef { Id = "Hunter1", Display = "Охотник 1", Body = new Color(0.33f, 0.41f, 0.23f), Joints = new Color(0.24f, 0.23f, 0.19f), Scale = 1.0f },
            new RoleDef { Id = "Hunter2", Display = "Охотник 2", Body = new Color(0.44f, 0.35f, 0.22f), Joints = new Color(0.24f, 0.22f, 0.19f), Scale = 1.0f },
            new RoleDef { Id = "HunterWife1", Display = "Жена охотника 1", Body = new Color(0.41f, 0.51f, 0.33f), Joints = new Color(0.41f, 0.37f, 0.33f), Scale = 0.90f },
            new RoleDef { Id = "HunterWife2", Display = "Жена охотника 2", Body = new Color(0.56f, 0.47f, 0.27f), Joints = new Color(0.41f, 0.37f, 0.33f), Scale = 0.90f },
            new RoleDef { Id = "Peasant", Display = "Крестьянин", Body = new Color(0.49f, 0.41f, 0.29f), Joints = new Color(0.29f, 0.26f, 0.22f), Scale = 0.99f },
            new RoleDef { Id = "PeasantWife", Display = "Жена крестьянина", Body = new Color(0.60f, 0.39f, 0.34f), Joints = new Color(0.43f, 0.37f, 0.35f), Scale = 0.90f },
            new RoleDef { Id = "ElderWife", Display = "Жена старосты", Body = new Color(0.39f, 0.29f, 0.47f), Joints = new Color(0.39f, 0.35f, 0.39f), Scale = 0.91f },
            new RoleDef { Id = "Trader", Display = "Торговец", Body = new Color(0.21f, 0.49f, 0.51f), Joints = new Color(0.55f, 0.45f, 0.25f), Scale = 1.02f },
            new RoleDef { Id = "Healer", Display = "Знахарь", Body = new Color(0.26f, 0.34f, 0.26f), Joints = new Color(0.21f, 0.23f, 0.21f), Scale = 0.95f }
        };

        private class SeatInfo
        {
            public SimpleNpcSeat seat;
            public Transform approach;
            public Vector3 position;
        }

        private static readonly Dictionary<string, Material> BodyMaterials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> JointMaterials = new Dictionary<string, Material>();
        private static float _sitTransitionDuration = 2.25f;
        private static float _standTransitionDuration = 2.25f;

        [MenuItem("Tools/TestIsland/Build NPCs and Atmosphere")]
        public static void BuildAll()
        {
            EnsureFolderTree();
            Avatar avatar = ConfigureModelAndAnimations();
            if (avatar == null)
            {
                Debug.LogError("[TestIsland] Не удалось получить Humanoid Avatar у character.fbx");
                return;
            }
            AnimatorController controller = BuildAnimatorController();
            if (controller == null)
            {
                Debug.LogError("[TestIsland] Не удалось создать NPC_Imitator.controller");
                return;
            }
            BuildRoleMaterials();
            CreateBasePrefabAndVariants(avatar, controller);
            SetupScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TestIsland] NPC-префабы, сцена и атмосфера вокруг Идола готовы.");
        }

        private static void EnsureFolderTree()
        {
            string[] folders =
            {
                Root, Root + "/Art", Root + "/Art/Character", AnimFolder, Root + "/Animations",
                PrefabsFolder, VariantsFolder, MaterialsFolder, VariantsMaterialsFolder,
                AtmosphereFolder, Root + "/Editor", Root + "/Scripts"
            };
            foreach (string folder in folders) EnsureFolder(folder);
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = Path.GetDirectoryName(assetFolder).Replace('\\', '/');
            string name = Path.GetFileName(assetFolder);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static Avatar ConfigureModelAndAnimations()
        {
            AssetDatabase.Refresh();
            var modelImporter = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (modelImporter != null)
            {
                modelImporter.animationType = ModelImporterAnimationType.Human;
                modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                modelImporter.importAnimation = false;
                modelImporter.SaveAndReimport();
            }
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isHuman);
            if (avatar == null) return null;

            string[] files = Directory.GetFiles(AnimFolder, "*.fbx");
            foreach (string file in files)
            {
                string path = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
                string name = Path.GetFileNameWithoutExtension(path);
                bool loop = name.Contains("Walking") || name.Contains("Sitting Idle") || name.Contains("Thoughtful Head Nod");
                ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
                foreach (var clip in clips)
                {
                    clip.loopTime = loop;
                    if (string.IsNullOrEmpty(clip.name)) clip.name = name;
                }
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
            AssetDatabase.Refresh();
            return AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isHuman);
        }

        private static AnimationClip LoadClip(string fileName)
        {
            string path = AnimFolder + "/" + fileName;
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c != null && !c.name.StartsWith("__preview__"));
        }

        private static AnimatorController BuildAnimatorController()
        {
            AnimationClip idle = LoadClip("Thoughtful Head Nod.fbx");
            AnimationClip walk = LoadClip("Paladin J Nordstrom@Walking.fbx");
            AnimationClip standToSit = LoadClip("Stand To Sit.fbx");
            AnimationClip sittingIdle = LoadClip("Sitting Idle.fbx");
            AnimationClip sitToStand = LoadClip("Sit To Stand.fbx");
            if (walk == null || standToSit == null || sittingIdle == null || sitToStand == null || idle == null)
            {
                Debug.LogError("[TestIsland] Не хватает одного из скопированных Mixamo-клипов.");
                return null;
            }
            // Переходы контроллера заканчиваются на exitTime 0.92 + crossfade 0.12 c.
            // Синхронизируем с ними момент старта отсчёта сидения и момент вставания с лавки.
            _sitTransitionDuration = standToSit.length * 0.92f + 0.22f;
            _standTransitionDuration = sitToStand.length * 0.92f + 0.22f;

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Sit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Stand", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState locomotion = sm.AddState("Locomotion");
            AnimatorState sitDown = sm.AddState("SitDown");
            sitDown.motion = standToSit;
            AnimatorState sitting = sm.AddState("SittingIdle");
            sitting.motion = sittingIdle;
            AnimatorState standUp = sm.AddState("StandUp");
            standUp.motion = sitToStand;
            sm.defaultState = locomotion;

            BlendTree tree = new BlendTree
            {
                name = "LocomotionBlend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 1f);
            locomotion.motion = tree;

            AnimatorStateTransition toSit = locomotion.AddTransition(sitDown);
            toSit.hasExitTime = false;
            toSit.duration = 0.12f;
            toSit.AddCondition(AnimatorConditionMode.If, 0f, "Sit");

            AnimatorStateTransition sitDone = sitDown.AddTransition(sitting);
            sitDone.hasExitTime = true;
            sitDone.exitTime = 0.92f;
            sitDone.duration = 0.12f;

            AnimatorStateTransition toStand = sitting.AddTransition(standUp);
            toStand.hasExitTime = false;
            toStand.duration = 0.12f;
            toStand.AddCondition(AnimatorConditionMode.If, 0f, "Stand");

            AnimatorStateTransition standDone = standUp.AddTransition(locomotion);
            standDone.hasExitTime = true;
            standDone.exitTime = 0.92f;
            standDone.duration = 0.12f;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void BuildRoleMaterials()
        {
            BodyMaterials.Clear();
            JointMaterials.Clear();
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            Material srcBody = null, srcJoints = null;
            if (modelAsset != null)
            {
                var temp = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                foreach (var r in temp.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        if (m.name.Contains("Joints")) srcJoints = m;
                        if (m.name.Contains("Body") || m.name.Contains("Surface")) srcBody = m;
                    }
                }
                UnityEngine.Object.DestroyImmediate(temp);
            }
            Material baseBody = CreateTintedMaterial(MaterialsFolder + "/M_NPC_Base_Body.mat", srcBody, new Color(0.40f, 0.60f, 0.75f));
            Material baseJoints = CreateTintedMaterial(MaterialsFolder + "/M_NPC_Base_Joints.mat", srcJoints, new Color(0.38f, 0.40f, 0.40f));
            BodyMaterials["Base"] = baseBody;
            JointMaterials["Base"] = baseJoints;
            foreach (var role in Roles)
            {
                BodyMaterials[role.Id] = CreateTintedMaterial(VariantsMaterialsFolder + "/M_NPC_" + role.Id + "_Body.mat", srcBody, role.Body);
                JointMaterials[role.Id] = CreateTintedMaterial(VariantsMaterialsFolder + "/M_NPC_" + role.Id + "_Joints.mat", srcJoints, role.Joints);
            }
        }

        private static Material CreateTintedMaterial(string path, Material source, Color color)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                AssetDatabase.DeleteAsset(path);
            Material mat = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = Path.GetFileNameWithoutExtension(path);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.2f);
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void ApplyNpcMaterials(GameObject root, string roleId)
        {
            Material body = BodyMaterials.ContainsKey(roleId) ? BodyMaterials[roleId] : BodyMaterials["Base"];
            Material joints = JointMaterials.ContainsKey(roleId) ? JointMaterials[roleId] : JointMaterials["Base"];
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool isJoints = r.name.Contains("Joints");
                if (!isJoints && r.sharedMaterial != null && r.sharedMaterial.name.Contains("Joints")) isJoints = true;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = isJoints ? joints : body;
                r.sharedMaterials = mats;
            }
        }

        private static void SetSimpleField(UnityEngine.Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(fieldName);
            if (p == null)
            {
                Debug.LogWarning("[TestIsland] Поле не найдено: " + target.GetType().Name + "." + fieldName);
                return;
            }
            switch (value)
            {
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case UnityEngine.Object obj: p.objectReferenceValue = obj; break;
                case Enum e: p.enumValueIndex = Convert.ToInt32(e); break;
                default: Debug.LogWarning("[TestIsland] Неподдерживаемый тип значения поля " + fieldName); return;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateBasePrefabAndVariants(Avatar avatar, AnimatorController controller)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null) return;

            // Базовый префаб
            GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "NPC_Base";
            ApplyNpcMaterials(root, "Base");
            Animator animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.speed = 1.35f;
            agent.angularSpeed = 300f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 0.3f;
            agent.autoBraking = true;
            agent.updateRotation = true;
            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.center = new Vector3(0f, 1.0f, 0f);
            capsule.height = 1.85f;
            capsule.radius = 0.45f;
            capsule.direction = 1;
            SimpleNpcImitator imitator = root.AddComponent<SimpleNpcImitator>();
            SetSimpleField(imitator, "animator", animator);
            SetSimpleField(imitator, "agent", agent);
            SetSimpleField(imitator, "npcId", "npc");
            SetSimpleField(imitator, "displayName", "NPC");
            string basePath = PrefabsFolder + "/NPC_Base.prefab";
            // Перезаписываем префабы только через удаление: иначе AssetDatabase может сохранить
            // старый импорт-кэш без ссылки на только что пересозданный AnimatorController.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(basePath) != null)
                AssetDatabase.DeleteAsset(basePath);
            var basePrefab = PrefabUtility.SaveAsPrefabAsset(root, basePath);
            UnityEngine.Object.DestroyImmediate(root);
            if (basePrefab == null) return;

            // Варианты по ролям
            foreach (var role in Roles)
            {
                string path = VariantsFolder + "/NPC_" + role.Id + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                    AssetDatabase.DeleteAsset(path);
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.name = "NPC_" + role.Id;
                inst.transform.localScale = Vector3.one * role.Scale;
                ApplyNpcMaterials(inst, role.Id);
                var im = inst.GetComponent<SimpleNpcImitator>();
                if (im != null)
                {
                    SetSimpleField(im, "npcId", role.Id);
                    SetSimpleField(im, "displayName", role.Display);
                }
                PrefabUtility.SaveAsPrefabAsset(inst, path);
                UnityEngine.Object.DestroyImmediate(inst);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            AssetDatabase.Refresh();
        }

        private static GameObject LoadRolePrefab(string id)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(VariantsFolder + "/NPC_" + id + ".prefab");
        }

        // ============================================================
        // Scene setup
        // ============================================================

        private static Scene _scene;
        private static Terrain _terrain;
        private static Material _seatWood;
        private static Material _seatWoodDark;

        private static GameObject NewSceneObject(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, _scene);
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        private static float GroundY(float x, float z)
        {
            return _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
        }

        private static Vector3 OnGround(float x, float z)
        {
            return new Vector3(x, GroundY(x, z), z);
        }

        private static GameObject CreateCube(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, Quaternion? localRot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            SceneManager.MoveGameObjectToScene(go, _scene);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Transform CreateMarker(Transform parent, string name, Vector2 xz, float yaw, float yOverride = float.NaN)
        {
            var go = NewSceneObject(name, parent);
            float y = float.IsNaN(yOverride) ? GroundY(xz.x, xz.y) : yOverride;
            go.transform.position = new Vector3(xz.x, y, xz.y);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        private static SeatInfo CreateBench(string name, Vector2 pos, float yaw, Transform parent)
        {
            float y = GroundY(pos.x, pos.y);
            var root = NewSceneObject(name, parent);
            root.transform.position = new Vector3(pos.x, y, pos.y);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            CreateCube(root.transform, "Seat", new Vector3(0f, 0.46f, 0f), new Vector3(1.7f, 0.08f, 0.5f), _seatWood);
            CreateCube(root.transform, "Back", new Vector3(0f, 0.78f, -0.23f), new Vector3(1.7f, 0.55f, 0.08f), _seatWood);
            CreateCube(root.transform, "LegLeft", new Vector3(-0.68f, 0.21f, 0f), new Vector3(0.12f, 0.42f, 0.42f), _seatWoodDark);
            CreateCube(root.transform, "LegRight", new Vector3(0.68f, 0.21f, 0f), new Vector3(0.12f, 0.42f, 0.42f), _seatWoodDark);

            var sitPose = NewSceneObject("SitPose", root.transform);
            sitPose.transform.localPosition = new Vector3(0f, 0.02f, 0.16f);
            sitPose.transform.localRotation = Quaternion.identity;
            var approach = NewSceneObject("Approach", root.transform);
            approach.transform.localPosition = new Vector3(0f, 0f, 0.62f);
            approach.transform.localRotation = Quaternion.identity;
            var seat = root.AddComponent<SimpleNpcSeat>();
            SetSimpleField(seat, "sitPose", sitPose.transform);
            return new SeatInfo { seat = seat, approach = approach.transform, position = root.transform.position };
        }

        private static SeatInfo CreateStool(string name, Vector2 pos, float yaw, Transform parent)
        {
            float y = GroundY(pos.x, pos.y);
            var root = NewSceneObject(name, parent);
            root.transform.position = new Vector3(pos.x, y, pos.y);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            CreateCube(root.transform, "Seat", new Vector3(0f, 0.46f, 0f), new Vector3(0.56f, 0.08f, 0.56f), _seatWood);
            for (int i = 0; i < 4; i++)
            {
                float lx = (i % 2 == 0 ? -1f : 1f) * 0.21f;
                float lz = (i / 2 == 0 ? -1f : 1f) * 0.21f;
                CreateCube(root.transform, "Leg" + i, new Vector3(lx, 0.21f, lz), new Vector3(0.07f, 0.42f, 0.07f), _seatWoodDark);
            }
            var sitPose = NewSceneObject("SitPose", root.transform);
            sitPose.transform.localPosition = new Vector3(0f, 0.02f, 0.10f);
            sitPose.transform.localRotation = Quaternion.identity;
            var approach = NewSceneObject("Approach", root.transform);
            approach.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            approach.transform.localRotation = Quaternion.identity;
            var seat = root.AddComponent<SimpleNpcSeat>();
            SetSimpleField(seat, "sitPose", sitPose.transform);
            return new SeatInfo { seat = seat, approach = approach.transform, position = root.transform.position };
        }

        private static GameObject PlaceNpc(string roleId, Transform parent, Vector2 pos, float yaw, bool atFirstStop = false)
        {
            GameObject prefab = LoadRolePrefab(roleId);
            if (prefab == null)
            {
                Debug.LogWarning("[TestIsland] Нет префаба NPC_" + roleId);
                return null;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            SceneManager.MoveGameObjectToScene(go, _scene);
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(pos.x, pos.y);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static void ConfigureNpc(GameObject npc, NpcStartMode mode, float walkSpeed, float triggerDistance, bool startSitting, SimpleNpcSeat stationarySeat, (Transform point, SimpleNpcSeat seat, float stay)[] stops, Transform[] routeWaypoints, int navAreaIndex = -1)
        {
            if (npc == null) return;
            var im = npc.GetComponent<SimpleNpcImitator>();
            if (im == null) return;
            var so = new SerializedObject(im);
            so.FindProperty("startMode").enumValueIndex = (int)mode;
            so.FindProperty("walkSpeed").floatValue = walkSpeed;
            so.FindProperty("triggerDistance").floatValue = triggerDistance;
            so.FindProperty("startSitting").boolValue = startSitting;
            so.FindProperty("stationarySeat").objectReferenceValue = stationarySeat;
            so.FindProperty("sitTransitionDuration").floatValue = _sitTransitionDuration;
            so.FindProperty("standTransitionDuration").floatValue = _standTransitionDuration;
            so.FindProperty("navAreaIndex").intValue = navAreaIndex;

            SerializedProperty stopsProp = so.FindProperty("loopStops");
            if (stops != null && stops.Length > 0)
            {
                stopsProp.arraySize = stops.Length;
                for (int i = 0; i < stops.Length; i++)
                {
                    var el = stopsProp.GetArrayElementAtIndex(i);
                    el.FindPropertyRelative("point").objectReferenceValue = stops[i].point;
                    el.FindPropertyRelative("seat").objectReferenceValue = stops[i].seat;
                    el.FindPropertyRelative("stayDuration").floatValue = stops[i].stay;
                }
            }
            else stopsProp.arraySize = 0;

            SerializedProperty waypointsProp = so.FindProperty("routeWaypoints");
            if (routeWaypoints != null && routeWaypoints.Length > 0)
            {
                waypointsProp.arraySize = routeWaypoints.Length;
                for (int i = 0; i < routeWaypoints.Length; i++)
                    waypointsProp.GetArrayElementAtIndex(i).objectReferenceValue = routeWaypoints[i];
            }
            else waypointsProp.arraySize = 0;

            so.ApplyModifiedPropertiesWithoutUndo();
            if (navAreaIndex >= 0)
            {
                var agent = npc.GetComponent<NavMeshAgent>();
                if (agent != null)
                {
                    var agentSo = new SerializedObject(agent);
                    var maskProp = agentSo.FindProperty("m_WalkableMask");
                    if (maskProp != null)
                    {
                        maskProp.intValue = 1 << Mathf.Clamp(navAreaIndex, 0, 31);
                        agentSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
            EditorUtility.SetDirty(npc);
        }

        private static void SetupScene()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            if (!_scene.IsValid() || !_scene.isLoaded)
            {
                _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            }
            SceneManager.SetActiveScene(_scene);
            _terrain = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).FirstOrDefault(t => t.gameObject.scene == _scene);
            if (_terrain == null)
            {
                Debug.LogError("[TestIsland] В сцене не найден Terrain.");
                return;
            }

            // Чистим прежние корни TestIsland
            foreach (var rootGo in _scene.GetRootGameObjects())
            {
                if (rootGo.name == "TestIsland_NPCs" || rootGo.name == "TestIsland_Atmosphere" || rootGo.name == "TestIsland_Sky")
                    UnityEngine.Object.DestroyImmediate(rootGo);
            }

            _seatWood = CreateTintedMaterial(MaterialsFolder + "/M_TestIsland_SeatWood.mat", null, new Color(0.36f, 0.24f, 0.14f));
            _seatWoodDark = CreateTintedMaterial(MaterialsFolder + "/M_TestIsland_SeatWoodDark.mat", null, new Color(0.23f, 0.16f, 0.09f));

            var npcsRoot = NewSceneObject("TestIsland_NPCs");
            Transform npcs = NewSceneObject("NPCs", npcsRoot.transform).transform;
            Transform seatsRoot = NewSceneObject("Seats", npcsRoot.transform).transform;
            Transform pointsRoot = NewSceneObject("RoutePoints", npcsRoot.transform).transform;
            Transform zonesRoot = NewSceneObject("Zones", npcsRoot.transform).transform;

            // --- Места сидения ---
            // Координаты деревни заданы в мировом пространстве 550x550 (дома увеличены x1.3,
            // поэтому лавки и точки обхода вынесены на свободную площадь и восточную/западную/южную полосы).
            SeatInfo benchA = CreateBench("Bench_HunterWife1", new Vector2(489.8f, 237.0f), 90f, seatsRoot);
            SeatInfo benchB = CreateBench("Bench_HunterWife2", new Vector2(496.5f, 232.5f), 0f, seatsRoot);
            SeatInfo benchC = CreateBench("Bench_ElderWife", new Vector2(440.5f, 252.0f), 270f, seatsRoot);
            SeatInfo benchD = CreateBench("Bench_PeasantWife", new Vector2(463.0f, 221.5f), 180f, seatsRoot);
            SeatInfo stoolTrader = CreateStool("Stool_Trader", new Vector2(500.2f, 236.8f), 270f, seatsRoot);

            // --- Деревня: охотники (маршруты по точкам) ---
            Transform h1a = CreateMarker(pointsRoot, "Hunter1_A", new Vector2(442.5f, 272.0f), 90f);
            Transform h1b = CreateMarker(pointsRoot, "Hunter1_B", new Vector2(439.5f, 238.0f), 180f);
            Transform h1c = CreateMarker(pointsRoot, "Hunter1_C", new Vector2(471.0f, 272.0f), 0f);
            Transform h1d = CreateMarker(pointsRoot, "Hunter1_D", new Vector2(481.0f, 222.5f), 270f);
            GameObject hunter1 = PlaceNpc("Hunter1", npcs, new Vector2(442.5f, 272.0f), 90f);
            ConfigureNpc(hunter1, NpcStartMode.LoopStops, 1.4f, 2f, false, null,
                new[] { (h1a, (SimpleNpcSeat)null, 4.5f), (h1b, (SimpleNpcSeat)null, 5.5f), (h1c, (SimpleNpcSeat)null, 4f), (h1d, (SimpleNpcSeat)null, 5f) }, null, 2);

            Transform h2a = CreateMarker(pointsRoot, "Hunter2_A", new Vector2(461.5f, 272.5f), 180f);
            Transform h2b = CreateMarker(pointsRoot, "Hunter2_B", new Vector2(492.5f, 241.5f), 0f);
            Transform h2c = CreateMarker(pointsRoot, "Hunter2_C", new Vector2(447.0f, 222.0f), 200f);
            Transform h2d = CreateMarker(pointsRoot, "Hunter2_D", new Vector2(501.5f, 229.5f), 270f);
            GameObject hunter2 = PlaceNpc("Hunter2", npcs, new Vector2(461.5f, 272.5f), 180f);
            ConfigureNpc(hunter2, NpcStartMode.LoopStops, 1.35f, 2f, false, null,
                new[] { (h2a, (SimpleNpcSeat)null, 5f), (h2b, (SimpleNpcSeat)null, 4f), (h2c, (SimpleNpcSeat)null, 5.5f), (h2d, (SimpleNpcSeat)null, 4.5f) }, null, 2);

            // --- Крестьянин ---
            Transform pa = CreateMarker(pointsRoot, "Peasant_A", new Vector2(476.5f, 271.5f), 180f);
            Transform pb = CreateMarker(pointsRoot, "Peasant_B", new Vector2(438.5f, 244.5f), 80f);
            Transform pc = CreateMarker(pointsRoot, "Peasant_C", new Vector2(473.5f, 222.5f), 0f);
            Transform pd = CreateMarker(pointsRoot, "Peasant_D", new Vector2(483.5f, 271.0f), 270f);
            GameObject peasant = PlaceNpc("Peasant", npcs, new Vector2(476.5f, 271.5f), 180f);
            ConfigureNpc(peasant, NpcStartMode.LoopStops, 1.25f, 2f, false, null,
                new[] { (pa, (SimpleNpcSeat)null, 5f), (pb, (SimpleNpcSeat)null, 6f), (pc, (SimpleNpcSeat)null, 6f), (pd, (SimpleNpcSeat)null, 5f) }, null, 2);

            // --- Жёны: сидят на лавках, встают и переходят к точке рядом ---
            Transform wh1Stand = CreateMarker(pointsRoot, "HunterWife1_Stand", new Vector2(492.5f, 236.5f), 0f);
            GameObject wifeH1 = PlaceNpc("HunterWife1", npcs, new Vector2(benchA.approach.position.x, benchA.approach.position.z), 90f);
            ConfigureNpc(wifeH1, NpcStartMode.LoopStops, 1.15f, 2f, false, null,
                new[] { (benchA.approach, benchA.seat, 16f), (wh1Stand, (SimpleNpcSeat)null, 7f) }, null, 2);

            Transform wh2Stand = CreateMarker(pointsRoot, "HunterWife2_Stand", new Vector2(499.8f, 233.0f), 240f);
            GameObject wifeH2 = PlaceNpc("HunterWife2", npcs, new Vector2(benchB.approach.position.x, benchB.approach.position.z), 0f);
            ConfigureNpc(wifeH2, NpcStartMode.LoopStops, 1.15f, 2f, false, null,
                new[] { (benchB.approach, benchB.seat, 16f), (wh2Stand, (SimpleNpcSeat)null, 7f) }, null, 2);

            Transform ewStand = CreateMarker(pointsRoot, "ElderWife_Stand", new Vector2(438.5f, 256.0f), 45f);
            GameObject wifeElder = PlaceNpc("ElderWife", npcs, new Vector2(benchC.approach.position.x, benchC.approach.position.z), 270f);
            ConfigureNpc(wifeElder, NpcStartMode.LoopStops, 1.12f, 2f, false, null,
                new[] { (benchC.approach, benchC.seat, 18f), (ewStand, (SimpleNpcSeat)null, 8f) }, null, 2);

            Transform pwStand = CreateMarker(pointsRoot, "PeasantWife_Stand", new Vector2(466.0f, 220.5f), 20f);
            GameObject wifePeasant = PlaceNpc("PeasantWife", npcs, new Vector2(benchD.approach.position.x, benchD.approach.position.z), 180f);
            ConfigureNpc(wifePeasant, NpcStartMode.LoopStops, 1.12f, 2f, false, null,
                new[] { (benchD.approach, benchD.seat, 15f), (pwStand, (SimpleNpcSeat)null, 6f) }, null, 2);

            // --- Торговец: сидит на табурете / стоит у товара ---
            Transform traderStand = CreateMarker(pointsRoot, "Trader_Stand", new Vector2(497.8f, 239.8f), 250f);
            GameObject trader = PlaceNpc("Trader", npcs, new Vector2(stoolTrader.approach.position.x, stoolTrader.approach.position.z), 270f);
            ConfigureNpc(trader, NpcStartMode.LoopStops, 1.15f, 2f, false, null,
                new[] { (stoolTrader.approach, stoolTrader.seat, 12f), (traderStand, (SimpleNpcSeat)null, 10f) }, null, 2);

            // --- Гнида в лагере ---
            Vector2 gnidaPos = W(256.5f, 404f);
            Vector2 gnidaLook = W(258f, 403f);
            float gnidaYaw = Mathf.Atan2(gnidaLook.x - gnidaPos.x, gnidaLook.y - gnidaPos.y) * Mathf.Rad2Deg;
            GameObject gnida = PlaceNpc("Gnida", npcs, gnidaPos, gnidaYaw);
            ConfigureNpc(gnida, NpcStartMode.Stationary, 1.2f, 2f, false, null, null, null);

            // --- Знахарь на островке с Идолом ---
            Vector2 healerWorld = W(374.8f, 482.2f);
            Vector3 healerPos3 = OnGround(healerWorld.x, healerWorld.y);
            Vector2 healerPos = new Vector2(healerPos3.x, healerPos3.z);
            Vector2 idolWorld = W(371f, 483f);
            float healerYaw = Mathf.Atan2(idolWorld.x - healerPos.x, idolWorld.y - healerPos.y) * Mathf.Rad2Deg;
            GameObject healer = PlaceNpc("Healer", npcs, healerPos, healerYaw);
            ConfigureNpc(healer, NpcStartMode.Stationary, 1.0f, 2f, false, null, null, null, 4);

            // --- Староста: дорога от дома знахаря через мост в деревню ---
            Vector2 elderStart = W(262f, 296.43f);
            Vector2 elderLook = W(294f, 301f);
            float elderStartYaw = Mathf.Atan2(elderLook.x - elderStart.x, elderLook.y - elderStart.y) * Mathf.Rad2Deg;
            GameObject elder = PlaceNpc("Elder", npcs, elderStart, elderStartYaw);
            Transform waypointsRoot = NewSceneObject("Elder_Waypoints", pointsRoot).transform;
            Transform[] elderWaypoints = BuildElderWaypoints(waypointsRoot).ToArray();
            ConfigureNpc(elder, NpcStartMode.TriggeredRoute, 1.55f, 2f, false, null, null, elderWaypoints, 3);

            // --- Локальные динамические NavMesh-зоны ---
            // У каждой зоны своя область навмеша (2/3/4), чтобы перекрывающиеся тайлы
            // не мешали агентам соседних зон искажать маршруты и точки назначения.
            Transform[] villageTargets = CollectTransforms(hunter1, hunter2, peasant, wifeH1, wifeH2, wifeElder, wifePeasant, trader);
            CreateNavZone(zonesRoot, "NavMeshZone_Village", villageTargets, 80f, 2.5f, 10f, 2);
            CreateNavZone(zonesRoot, "NavMeshZone_Elder", new[] { elder != null ? elder.transform : null }, 70f, 2.5f, 10f, 3);
            CreateNavZone(zonesRoot, "NavMeshZone_Healer", new[] { healer != null ? healer.transform : null }, 55f, 2.5f, 15f, 4);

            // --- UI-подпись при наведении прицела ---
            GameObject hoverGo = NewSceneObject("HoverUI", npcsRoot.transform);
            hoverGo.AddComponent<SimpleNpcHoverUI>();

            // --- Атмосфера вокруг Идола: туман, мрак, мошкара ---
            CreateSwampAtmosphere(_scene);
            // --- Процедурное небо, погода/облака и день-ночь ---
            CreateSkyAndWeather(_scene);
            // --- Отражение неба в воде и тонировка воды под атмосферу ---
            CreateWaterAtmosphere(_scene);

            EditorSceneManager.MarkSceneDirty(_scene);
            EditorSceneManager.SaveScene(_scene, ScenePath);
        }

        private static Transform[] CollectTransforms(params GameObject[] gos)
        {
            var list = new List<Transform>();
            foreach (var g in gos) if (g != null) list.Add(g.transform);
            return list.ToArray();
        }

        private static void CreateNavZone(Transform parent, string name, Transform[] targets, float zoneSize, float cellSize, float rebuildDistance, int areaIndex)
        {
            var go = NewSceneObject(name, parent);
            go.transform.position = Vector3.zero;
            var zone = go.AddComponent<LocalDynamicNavMesh>();
            var so = new SerializedObject(zone);
            var arr = so.FindProperty("targets");
            var valid = targets == null ? new List<Transform>() : targets.Where(t => t != null).ToList();
            arr.arraySize = valid.Count;
            for (int i = 0; i < valid.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = valid[i];
            so.FindProperty("zoneSize").floatValue = zoneSize;
            so.FindProperty("cellSize").floatValue = cellSize;
            so.FindProperty("rebuildDistance").floatValue = rebuildDistance;
            so.FindProperty("navArea").intValue = areaIndex;
            so.FindProperty("includeBridge").boolValue = name.Contains("Elder");
            so.FindProperty("bridgeCenterXZ").vector2Value = W(488.15f, 350f);
            so.FindProperty("bridgeSizeXZ").vector2Value = new Vector2(51f * S, 4.6f * S);
            so.FindProperty("bridgeTopY").floatValue = 11.25f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static List<Transform> BuildElderWaypoints(Transform parent)
        {
            var path = new List<Vector2>();
            Vector2[] road =
            {
                new Vector2(262f, 296.43f), new Vector2(294f, 301f), new Vector2(350f, 314f),
                new Vector2(402f, 326f), new Vector2(448f, 340f), new Vector2(462f, 350f),
                new Vector2(488.15f, 350f), new Vector2(514f, 350f), new Vector2(530f, 354f),
                new Vector2(560f, 356f), new Vector2(590f, 355f), new Vector2(620f, 350f),
                new Vector2(637f, 337f), new Vector2(644f, 322f), new Vector2(640f, 311f)
            };
            float spacing = 14f;
            // Первая точка не нужна как цель — начинаем со следующей
            for (int s = 0; s < road.Length - 1; s++)
            {
                Vector2 a = road[s];
                Vector2 b = road[s + 1];
                float len = Vector2.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / spacing));
                int startStep = (s == 0) ? 1 : 0;
                for (int k = startStep; k <= steps; k++)
                {
                    if (s > 0 && k == 0) continue;
                    Vector2 p = Vector2.Lerp(a, b, k / (float)steps);
                    path.Add(p);
                }
            }
            // Убираем слишком близкие точки
            var cleaned = new List<Vector2>();
            foreach (var p in path)
            {
                if (cleaned.Count == 0 || Vector2.Distance(cleaned[cleaned.Count - 1], p) > 4f)
                    cleaned.Add(p);
            }
            var result = new List<Transform>();
            for (int i = 0; i < cleaned.Count; i++)
            {
                Vector2 pd = cleaned[i];
                Vector2 nextD = i + 1 < cleaned.Count ? cleaned[i + 1] : pd + (pd - (i > 0 ? cleaned[i - 1] : pd));
                Vector2 p = pd * S;
                float y = GroundY(p.x, p.y);
                if (pd.x >= 462.5f && pd.x <= 513.5f && Mathf.Abs(pd.y - 350f) < 3f)
                    y = 11.25f;
                float yaw = Mathf.Atan2(nextD.x - pd.x, nextD.y - pd.y) * Mathf.Rad2Deg;
                Transform wp = NewSceneObject("Elder_WP_" + i.ToString("00"), parent).transform;
                wp.position = new Vector3(p.x, y, p.y);
                wp.rotation = Quaternion.Euler(0f, yaw, 0f);
                result.Add(wp);
            }
            return result;
        }

        // ============================================================
        // Swamp atmosphere around Idol
        // ============================================================

        private static void CreateSwampAtmosphere(Scene scene)
        {
            var root = NewSceneObject("TestIsland_Atmosphere");
            root.transform.position = Vector3.zero;
            Vector2 center = W(371f, 483f);
            var swamp = NewSceneObject("Swamp_Center_Idol", root.transform);
            swamp.transform.position = new Vector3(center.x, 0f, center.y);

            // --- Тёмный Volume (мрак) ---
            string profilePath = AtmosphereFolder + "/SwampGloomProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath) != null)
                AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "SwampGloomProfile";
            AssetDatabase.CreateAsset(profile, profilePath);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.active = true;
            ca.postExposure.Override(-0.42f);
            ca.colorFilter.Override(new Color(0.64f, 0.77f, 0.70f, 1f));
            ca.saturation.Override(-14f);
            ca.contrast.Override(7f);
            EditorUtility.SetDirty(ca);
            AssetDatabase.AddObjectToAsset(ca, profile);
            var vig = profile.Add<Vignette>(true);
            vig.active = true;
            vig.intensity.Override(0.20f);
            vig.smoothness.Override(0.55f);
            EditorUtility.SetDirty(vig);
            AssetDatabase.AddObjectToAsset(vig, profile);
            EditorUtility.SetDirty(profile);

            var volumeGo = NewSceneObject("Swamp_GloomVolume", swamp.transform);
            volumeGo.transform.position = new Vector3(center.x, 35f, center.y);
            var box = volumeGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(170f * S, 100f, 170f * S);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = false;
            volume.priority = 10f;
            volume.blendDistance = 22f;
            volume.weight = 1f;
            volume.sharedProfile = profile;

            // --- Текстуры и материалы частиц ---
            Texture2D fogTex = CreateSoftTexture(AtmosphereFolder + "/T_FogPuff.asset", 128, true);
            Texture2D midgeTex = CreateSoftTexture(AtmosphereFolder + "/T_MidgeDot.asset", 16, false);
            Material fogMat = CreateFogMaterial(AtmosphereFolder + "/M_SwampFogPuff.mat", fogTex);
            Material midgeMat = CreateParticleMaterial(AtmosphereFolder + "/M_SwampMidge.mat", midgeTex);

            // --- Туман (облегчён для GPU: меньше и компактнее билборды, ощутимо меньше overdraw) ---
            var fogGo = NewSceneObject("Swamp_FogVolume", swamp.transform);
            fogGo.transform.position = new Vector3(center.x, 10.5f, center.y);
            var fog = fogGo.AddComponent<ParticleSystem>();
            var fogMain = fog.main;
            fogMain.loop = true;
            fogMain.prewarm = true;
            fogMain.playOnAwake = true;
            fogMain.simulationSpace = ParticleSystemSimulationSpace.World;
            fogMain.startLifetime = new ParticleSystem.MinMaxCurve(16f, 28f);
            fogMain.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.35f);
            fogMain.startSize = new ParticleSystem.MinMaxCurve(12f, 22f);
            fogMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            fogMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.96f, 0.95f, 0.18f),
                new Color(0.98f, 1.00f, 0.99f, 0.29f));
            fogMain.maxParticles = 40;
            var fogEm = fog.emission;
            fogEm.enabled = true;
            fogEm.rateOverTime = new ParticleSystem.MinMaxCurve(1.4f);
            var fogShape = fog.shape;
            fogShape.enabled = true;
            fogShape.shapeType = ParticleSystemShapeType.Box;
            fogShape.scale = new Vector3(160f * S, 4f, 160f * S);
            var fogCol = fog.colorOverLifetime;
            fogCol.enabled = true;
            fogCol.color = new ParticleSystem.MinMaxGradient(MakeFadeGradient());
            var fogSize = fog.sizeOverLifetime;
            fogSize.enabled = true;
            fogSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 1.35f)));
            var fogNoise = fog.noise;
            fogNoise.enabled = true;
            fogNoise.strength = 0.35f;
            fogNoise.frequency = 0.12f;
            fogNoise.scrollSpeed = 0.05f;
            var fogRot = fog.rotationOverLifetime;
            fogRot.enabled = true;
            fogRot.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            var fogRenderer = fog.GetComponent<ParticleSystemRenderer>();
            fogRenderer.sharedMaterial = fogMat;
            fogRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            fogRenderer.maxParticleSize = 32f;
            fogRenderer.shadowCastingMode = ShadowCastingMode.Off;
            fogRenderer.receiveShadows = false;

            // --- Плотное аномальное облако тумана в центре болота (непроглядная стена/купол, зона x3) ---
            var anomalyFogGo = NewSceneObject("Swamp_AnomalyFogCloud", swamp.transform);
            anomalyFogGo.transform.position = new Vector3(center.x, 12f, center.y);
            var anomalyFog = anomalyFogGo.AddComponent<ParticleSystem>();
            var aMain = anomalyFog.main;
            aMain.loop = true;
            aMain.prewarm = true;
            aMain.playOnAwake = true;
            aMain.simulationSpace = ParticleSystemSimulationSpace.World;
            aMain.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
            aMain.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.20f);
            aMain.startSize = new ParticleSystem.MinMaxCurve(16f, 24f);
            aMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            aMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.95f, 0.94f, 0.70f),
                new Color(0.97f, 1.00f, 0.98f, 0.94f));
            aMain.maxParticles = 60;
            var aEm = anomalyFog.emission;
            aEm.enabled = true;
            aEm.rateOverTime = new ParticleSystem.MinMaxCurve(4.0f);
            var aShape = anomalyFog.shape;
            aShape.enabled = true;
            aShape.shapeType = ParticleSystemShapeType.Box;
            aShape.scale = new Vector3(60f, 8f, 60f);
            var aCol = anomalyFog.colorOverLifetime;
            aCol.enabled = true;
            aCol.color = new ParticleSystem.MinMaxGradient(MakeFadeGradient());
            var aSize = anomalyFog.sizeOverLifetime;
            aSize.enabled = true;
            aSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.88f), new Keyframe(1f, 1.28f)));
            var aNoise = anomalyFog.noise;
            aNoise.enabled = true;
            aNoise.strength = 0.16f;
            aNoise.frequency = 0.06f;
            aNoise.scrollSpeed = 0.03f;
            var aRot = anomalyFog.rotationOverLifetime;
            aRot.enabled = true;
            aRot.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            var aRenderer = anomalyFogGo.GetComponent<ParticleSystemRenderer>();
            aRenderer.sharedMaterial = fogMat;
            aRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            aRenderer.maxParticleSize = 40f;
            aRenderer.shadowCastingMode = ShadowCastingMode.Off;
            aRenderer.receiveShadows = false;

            // --- Логика аномалии: белая мгла -> затемнение -> перенос в случайную точку болота ---
            var anomaly = swamp.AddComponent<SwampAnomalyFog>();
            var anomalySo = new SerializedObject(anomaly);
            anomalySo.FindProperty("fogCenter").vector3Value = new Vector3(center.x, 0f, center.y);
            anomalySo.FindProperty("swampRadii").vector2Value = new Vector2(134f * S, 126f * S);
            anomalySo.FindProperty("fogRadius").floatValue = 44.1f;
            anomalySo.FindProperty("minGroundY").floatValue = 7.05f;
            anomalySo.FindProperty("maxGroundY").floatValue = 10f;
            anomalySo.FindProperty("maxGroundSlope").floatValue = 0.55f;
            anomalySo.ApplyModifiedPropertiesWithoutUndo();

            // --- Мошкара: зона вокруг Идола (плотность снижена для GPU) ---
            CreateMidgeSystem(NewSceneObject("Swamp_MidgesZone", swamp.transform), new Vector3(center.x, 10.2f, center.y),
                new Vector3(150f * S, 3.2f, 150f * S), 28f, 4f, 7f, 0.06f, 0.115f, 220, midgeMat, 1.0f, 0.5f);
            // --- Мошкара: плотнее у Идола/Знахаря ---
            CreateMidgeSystem(NewSceneObject("Swamp_MidgesIdol", swamp.transform), new Vector3(center.x, 9.8f, center.y),
                new Vector3(26f * S, 2.4f, 26f * S), 36f, 2.8f, 5f, 0.06f, 0.105f, 160, midgeMat, 1.6f, 0.9f);
        }

        // ============================================================
        // Procedural sky, clouds, weather and day/night
        // ============================================================

        private static void CreateSkyAndWeather(Scene scene)
        {
            Shader skyShader = Shader.Find("TestIsland/ProceduralSkyClouds");
            if (skyShader == null)
            {
                Debug.LogError("[TestIsland] Не найден шейдер TestIsland/ProceduralSkyClouds — небо и погода не созданы.");
                return;
            }

            // Бесшовная шумовая текстура для облаков: R — крупный, G — средний, B — детальный, A — дополнительный.
            string noisePath = AtmosphereFolder + "/T_SkyCloudNoise.asset";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(noisePath) != null)
                AssetDatabase.DeleteAsset(noisePath);
            const int noiseSize = 256;
            var noiseTex = new Texture2D(noiseSize, noiseSize, TextureFormat.RGBA32, true, true);
            noiseTex.name = "T_SkyCloudNoise";
            var noisePixels = new Color[noiseSize * noiseSize];
            for (int y = 0; y < noiseSize; y++)
            {
                float fy = y / (float)noiseSize;
                for (int x = 0; x < noiseSize; x++)
                {
                    float fx = x / (float)noiseSize;
                    float r = CloudNoiseContrast(SeamlessFbm(fx, fy, 3f, 3));
                    float g = CloudNoiseContrast(SeamlessFbm(fx, fy, 6f, 3));
                    float b = CloudNoiseContrast(SeamlessFbm(fx, fy, 11f, 2));
                    float a = CloudNoiseContrast(SeamlessFbm(fx, fy, 5f, 2));
                    noisePixels[y * noiseSize + x] = new Color(r, g, b, a);
                }
            }
            noiseTex.SetPixels(noisePixels);
            noiseTex.wrapMode = TextureWrapMode.Repeat;
            noiseTex.filterMode = FilterMode.Bilinear;
            noiseTex.Apply(true, false);
            AssetDatabase.CreateAsset(noiseTex, noisePath);

            string matPath = AtmosphereFolder + "/M_TestIslandSky.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null)
                AssetDatabase.DeleteAsset(matPath);
            var skyMat = new Material(skyShader) { name = "M_TestIslandSky" };
            if (skyMat.HasProperty("_NoiseTex")) skyMat.SetTexture("_NoiseTex", noiseTex);
            AssetDatabase.CreateAsset(skyMat, matPath);

            var skyRoot = NewSceneObject("TestIsland_Sky");
            skyRoot.transform.position = Vector3.zero;
            var controller = skyRoot.AddComponent<TestIslandSkyWeather>();

            Light sun = null;
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name == "Directional Light") { sun = r.GetComponent<Light>(); break; }
            }
            if (sun == null) sun = UnityEngine.Object.FindFirstObjectByType<Light>();

            controller.skyboxMaterial = skyMat;
            controller.sunLight = sun;
            controller.timeOfDay = 12f;
            controller.autoAdvanceTime = true;
            controller.fullDayLengthSeconds = 1800f;
            controller.timeScale = 1f;
            controller.maxSunElevation = 62f;
            controller.sunAzimuthOffset = 0f;
            controller.weather = TestIslandWeatherPreset.SunnyCumulus;
            controller.weatherBlendSeconds = 24f;
            controller.cloudCoverageOffset = 0f;
            controller.cloudOpacityScale = 1f;
            controller.cloudDensityScale = 1f;
            controller.cloudSpeed = 1f;
            controller.cloudEvolution = 1f;
            controller.windDirection = 25f;
            controller.windStrengthMultiplier = 5f;
            controller.cloudScaleMultiplier = 1f;
            controller.skyExposure = 1f;
            controller.milkyWayIntensity = 0.24f;
            controller.lightningEnabled = true;
            controller.lightningPreview = 0f;
            controller.thunderstormAutoPlay = true;
            controller.thunderstormProgress = 0f;
            controller.thunderstormDuration = 160f;
            controller.thunderstormLoop = true;
            controller.updateEnvironmentReflections = true;
            controller.reflectionRefreshInterval = 4f;

            RenderSettings.skybox = skyMat;
            RenderSettings.sun = sun;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.reflectionBounces = 1;
            RenderSettings.ambientMode = AmbientMode.Flat;

            var camGo = Array.Find(scene.GetRootGameObjects(), g => g.name == "Main Camera");
            if (camGo != null)
            {
                var cam = camGo.GetComponent<Camera>();
                if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
            }

            controller.ApplyNow(true);
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(skyMat);

            CreateWeatherRainAndManager(skyRoot, controller);
        }

        private static void CreateWaterAtmosphere(Scene scene)
        {
            TestIslandSkyWeather controller = UnityEngine.Object.FindFirstObjectByType<TestIslandSkyWeather>();
            Transform atmoRoot = null;
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name == "TestIsland_Atmosphere") { atmoRoot = r.transform; break; }
            }
            if (atmoRoot == null)
                atmoRoot = NewSceneObject("TestIsland_Atmosphere").transform;

            GameObject oldProbe = GameObject.Find("Water_SkyReflectionProbe");
            if (oldProbe != null) UnityEngine.Object.DestroyImmediate(oldProbe);
            var probeGo = NewSceneObject("Water_SkyReflectionProbe", atmoRoot);
            probeGo.transform.position = new Vector3(0f, 20f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.cullingMask = 0; // только небо, без геометрии сцены
            probe.hdr = false;
            probe.boxProjection = false;
            probe.importance = 1;
            probe.intensity = 1f;
            probe.blendDistance = 0f;
            probe.resolution = 128;
            probe.size = new Vector3(4000f, 4000f, 4000f);
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = 1000f;

            GameObject oldWaterAtmo = GameObject.Find("Water_Atmosphere");
            if (oldWaterAtmo != null) UnityEngine.Object.DestroyImmediate(oldWaterAtmo);
            var waterGo = NewSceneObject("Water_Atmosphere", atmoRoot);
            waterGo.transform.position = Vector3.zero;
            var waterAtmosphere = waterGo.AddComponent<TestIslandWaterAtmosphere>();
            waterAtmosphere.skyWeather = controller;
            waterAtmosphere.skyProbe = probe;

            var waterRenderers = new List<Renderer>();
            GameObject riverGo = GameObject.Find("Water_River");
            GameObject swampGo = GameObject.Find("Water_Swamp");
            GameObject pondGo = GameObject.Find("Water_Pond");
            Renderer river = riverGo != null ? riverGo.GetComponent<Renderer>() : null;
            Renderer swamp = swampGo != null ? swampGo.GetComponent<Renderer>() : null;
            Renderer pond = pondGo != null ? pondGo.GetComponent<Renderer>() : null;
            if (river != null) waterRenderers.Add(river);
            if (swamp != null) waterRenderers.Add(swamp);
            if (pond != null) waterRenderers.Add(pond);
            waterAtmosphere.waterRenderers = waterRenderers.ToArray();

            Material riverOverlay = EnsureWaterInteractionMaterial("M_WaterInteraction_River",
                new Color(0.68f, 0.80f, 0.88f, 1f), new Color(0.86f, 0.92f, 0.96f, 1f),
                new Color(0.04f, 0.08f, 0.10f, 1f), 0.50f, 0.70f, 0.85f, 0.32f);
            Material swampOverlay = EnsureWaterInteractionMaterial("M_WaterInteraction_Swamp",
                new Color(0.46f, 0.53f, 0.50f, 1f), new Color(0.60f, 0.65f, 0.60f, 1f),
                new Color(0.03f, 0.045f, 0.035f, 1f), 0.38f, 0.50f, 0.70f, 0.26f);
            EnsureWaterInteractionMaterial("M_WaterInteraction_Pond",
                new Color(0.62f, 0.82f, 0.86f, 1f), new Color(0.86f, 0.94f, 0.96f, 1f),
                new Color(0.035f, 0.085f, 0.075f, 1f), 0.44f, 0.62f, 0.82f, 0.40f);
            EnsureWaterInteractionMaterial("M_WaterInteraction_Stream",
                new Color(0.72f, 0.86f, 0.92f, 1f), new Color(0.90f, 0.96f, 0.99f, 1f),
                new Color(0.04f, 0.09f, 0.11f, 1f), 0.34f, 0.48f, 0.55f, 0.32f);

            var interaction = waterGo.GetComponent<TestIslandWaterInteraction>();
            if (interaction == null) interaction = waterGo.AddComponent<TestIslandWaterInteraction>();
            var interactionSo = new SerializedObject(interaction);
            interactionSo.FindProperty("riverRenderer").objectReferenceValue = river;
            interactionSo.FindProperty("swampRenderer").objectReferenceValue = swamp;
            interactionSo.FindProperty("riverOverlayMaterial").objectReferenceValue = riverOverlay;
            interactionSo.FindProperty("swampOverlayMaterial").objectReferenceValue = swampOverlay;
            interactionSo.FindProperty("skyWeather").objectReferenceValue = controller;
            interactionSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(interaction);

            GameObject audioGo = GameObject.Find("TestIsland_Audio");
            if (audioGo == null) audioGo = NewSceneObject("TestIsland_Audio", atmoRoot);
            if (audioGo.GetComponent<TestIslandAudioManager>() == null)
                audioGo.AddComponent<TestIslandAudioManager>();

            EditorUtility.SetDirty(probe);
            EditorUtility.SetDirty(waterAtmosphere);
        }

        private static Material EnsureWaterInteractionMaterial(string name, Color wave, Color foam, Color dark,
            float waveIntensity, float foamIntensity, float rainIntensity, float troughIntensity)
        {
            Shader shader = Shader.Find("TestIsland/WaterInteractionOverlay");
            if (shader == null) return null;
            const string folder = "Assets/Generated/TestIsland";
            string path = folder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Generated"))
                    AssetDatabase.CreateFolder("Assets", "Generated");
                if (!AssetDatabase.IsValidFolder(folder))
                    AssetDatabase.CreateFolder("Assets/Generated", "TestIsland");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.shader != shader) mat.shader = shader;
            mat.SetColor("_WaveColor", wave);
            mat.SetColor("_FoamColor", foam);
            mat.SetColor("_DarkColor", dark);
            mat.SetFloat("_WaveIntensity", waveIntensity);
            mat.SetFloat("_FoamIntensity", foamIntensity);
            mat.SetFloat("_RainIntensityMul", rainIntensity);
            mat.SetFloat("_TroughIntensity", troughIntensity);
            mat.SetFloat("_RainCellScale", 1f);
            mat.renderQueue = 3005;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateWeatherRainAndManager(GameObject skyRoot, TestIslandSkyWeather controller)
        {
            // Текстура тонкой вертикальной дождевой черты для одного оптимизированного ParticleSystem.
            string rainTexPath = AtmosphereFolder + "/T_RainStreak.asset";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(rainTexPath) != null)
                AssetDatabase.DeleteAsset(rainTexPath);
            const int rw = 32, rh = 128;
            var rainTex = new Texture2D(rw, rh, TextureFormat.RGBA32, false, true);
            rainTex.name = "T_RainStreak";
            var rainPixels = new Color[rw * rh];
            for (int y = 0; y < rh; y++)
            {
                float fy = (y + 0.5f) / rh;
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fy / 0.22f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - fy) / 0.30f));
                for (int x = 0; x < rw; x++)
                {
                    float fx = ((x + 0.5f) / rw) * 2f - 1f;
                    float a = Mathf.Exp(-fx * fx * 22f) * fade;
                    rainPixels[y * rw + x] = new Color(0.78f, 0.79f, 0.81f, Mathf.Clamp01(a));
                }
            }
            rainTex.SetPixels(rainPixels);
            rainTex.Apply();
            rainTex.wrapMode = TextureWrapMode.Clamp;
            rainTex.filterMode = FilterMode.Bilinear;
            AssetDatabase.CreateAsset(rainTex, rainTexPath);

            Material rainMat = CreateParticleMaterial(AtmosphereFolder + "/M_RainStreak.mat", rainTex);
            if (rainMat.HasProperty("_BaseColor")) rainMat.SetColor("_BaseColor", new Color(0.82f, 0.83f, 0.85f, 1f));
            EditorUtility.SetDirty(rainMat);

            // --- Один ParticleSystem дождя, следующий за камерой (см. TestIslandWeatherManager) ---
            var rainGo = NewSceneObject("Rain_System", skyRoot.transform);
            rainGo.transform.localPosition = Vector3.zero;
            var ps = rainGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.78f, 0.80f, 0.22f),
                new Color(0.84f, 0.86f, 0.88f, 0.40f));
            main.maxParticles = 1100;
            main.gravityModifier = 0f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(0f);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 0.2f, 34f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f);
            velocity.y = new ParticleSystem.MinMaxCurve(-22f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);

            var rainRenderer = rainGo.GetComponent<ParticleSystemRenderer>();
            rainRenderer.sharedMaterial = rainMat;
            rainRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            rainRenderer.alignment = ParticleSystemRenderSpace.View;
            rainRenderer.maxParticleSize = 2f;
            rainRenderer.shadowCastingMode = ShadowCastingMode.Off;
            rainRenderer.receiveShadows = false;
            rainRenderer.enabled = false;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // --- Мягкая точка для маленьких брызг из-под ног ---
            string splashTexPath = AtmosphereFolder + "/T_SplashDot.asset";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(splashTexPath) != null)
                AssetDatabase.DeleteAsset(splashTexPath);
            const int sd = 16;
            var splashTex = new Texture2D(sd, sd, TextureFormat.RGBA32, false, true);
            splashTex.name = "T_SplashDot";
            var splashPixels = new Color[sd * sd];
            for (int y = 0; y < sd; y++)
            {
                for (int x = 0; x < sd; x++)
                {
                    float dx = ((x + 0.5f) / sd) * 2f - 1f;
                    float dy = ((y + 0.5f) / sd) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - r));
                    splashPixels[y * sd + x] = new Color(0.84f, 0.86f, 0.88f, a * a);
                }
            }
            splashTex.SetPixels(splashPixels);
            splashTex.Apply();
            splashTex.wrapMode = TextureWrapMode.Clamp;
            splashTex.filterMode = FilterMode.Bilinear;
            AssetDatabase.CreateAsset(splashTex, splashTexPath);

            Material splashMat = CreateParticleMaterial(AtmosphereFolder + "/M_FootstepSplash.mat", splashTex);
            if (splashMat.HasProperty("_BaseColor")) splashMat.SetColor("_BaseColor", new Color(0.84f, 0.86f, 0.88f, 1f));
            EditorUtility.SetDirty(splashMat);

            var splashGo = NewSceneObject("Footstep_Splash_System", skyRoot.transform);
            splashGo.transform.localPosition = Vector3.zero;
            var splashPs = splashGo.AddComponent<ParticleSystem>();
            var splashMain = splashPs.main;
            splashMain.loop = true;
            splashMain.prewarm = false;
            splashMain.playOnAwake = false;
            splashMain.simulationSpace = ParticleSystemSimulationSpace.World;
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.27f);
            splashMain.startSpeed = new ParticleSystem.MinMaxCurve(0f);
            splashMain.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.062f);
            splashMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.78f, 0.80f, 0.83f, 0.32f),
                new Color(0.86f, 0.88f, 0.90f, 0.48f));
            splashMain.maxParticles = 48;
            splashMain.gravityModifier = 0.9f;
            var splashEmission = splashPs.emission;
            splashEmission.enabled = false;
            var splashShape = splashPs.shape;
            splashShape.enabled = false;
            var splashSize = splashPs.sizeOverLifetime;
            splashSize.enabled = true;
            splashSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 1.6f)));
            var splashCol = splashPs.colorOverLifetime;
            splashCol.enabled = true;
            splashCol.color = new ParticleSystem.MinMaxGradient(MakeFadeGradient());
            var splashRenderer = splashGo.GetComponent<ParticleSystemRenderer>();
            splashRenderer.sharedMaterial = splashMat;
            splashRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            splashRenderer.maxParticleSize = 1f;
            splashRenderer.shadowCastingMode = ShadowCastingMode.Off;
            splashRenderer.receiveShadows = false;
            splashRenderer.enabled = false;
            splashPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // --- Менеджер погоды: автосмена пресетов, дождь/ливень, намокание поверхностей, брызги от шагов ---
            var manager = skyRoot.AddComponent<TestIslandWeatherManager>();
            manager.skyWeather = controller;
            manager.rainSystem = ps;
            manager.footstepSplashSystem = splashPs;
            manager.autoCycleWeather = true;
            manager.maxChangesDay = 3;
            manager.maxChangesNight = 3;
            manager.minWeatherSegmentSeconds = 60f;
            manager.thunderstormMinSeconds = 180f;
            manager.thunderstormMaxSeconds = 300f;
            manager.rainMinSeconds = 300f;
            manager.rainMaxSeconds = 540f;
            manager.randomSeed = 0;
            manager.weatherWeights = new[]
            {
                new TestIslandWeatherManager.WeatherWeightEntry { preset = TestIslandWeatherPreset.ClearWispy, weight = 34f },
                new TestIslandWeatherManager.WeatherWeightEntry { preset = TestIslandWeatherPreset.SunnyCumulus, weight = 40f },
                new TestIslandWeatherManager.WeatherWeightEntry { preset = TestIslandWeatherPreset.Overcast, weight = 9f },
                new TestIslandWeatherManager.WeatherWeightEntry { preset = TestIslandWeatherPreset.MushroomCloud, weight = 5f },
                new TestIslandWeatherManager.WeatherWeightEntry { preset = TestIslandWeatherPreset.RainClouds, weight = 8f },
                new TestIslandWeatherManager.WeatherWeightEntry { preset = TestIslandWeatherPreset.Thunderstorm, weight = 4f }
            };
            EditorUtility.SetDirty(manager);
        }

        private static float CloudNoiseContrast(float v)
        {
            return Mathf.Clamp01((v - 0.5f) * 1.55f + 0.5f);
        }

        private static float SeamlessPerlin(float fx, float fy, float freq)
        {
            float n00 = Mathf.PerlinNoise(fx * freq, fy * freq);
            float n10 = Mathf.PerlinNoise((fx - 1f) * freq, fy * freq);
            float n01 = Mathf.PerlinNoise(fx * freq, (fy - 1f) * freq);
            float n11 = Mathf.PerlinNoise((fx - 1f) * freq, (fy - 1f) * freq);
            float nx0 = Mathf.Lerp(n00, n10, fx);
            float nx1 = Mathf.Lerp(n01, n11, fx);
            return Mathf.Lerp(nx0, nx1, fy);
        }

        private static float SeamlessFbm(float fx, float fy, float freq, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f, f = freq;
            for (int i = 0; i < octaves; i++)
            {
                sum += SeamlessPerlin(fx, fy, f) * amp;
                norm += amp;
                f *= 2.03f;
                amp *= 0.5f;
            }
            return Mathf.Clamp01(sum / Mathf.Max(0.0001f, norm));
        }

        private static Gradient MakeFadeGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 0.5f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.18f),
                    new GradientAlphaKey(1f, 0.78f),
                    new GradientAlphaKey(0f, 1f)
                });
            return g;
        }

        private static Texture2D CreateSoftTexture(string assetPath, int size, bool cloudy)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = Path.GetFileNameWithoutExtension(assetPath);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fx = x / (float)(size - 1);
                    float fy = y / (float)(size - 1);
                    float dx = fx * 2f - 1f;
                    float dy = fy * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    if (cloudy)
                    {
                        float n = Mathf.PerlinNoise(fx * 4f + 1.7f, fy * 4f + 4.3f);
                        a *= Mathf.Clamp01(0.55f + 0.75f * n);
                    }
                    else if (r > 0.55f) a *= 0.0f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            AssetDatabase.CreateAsset(tex, assetPath);
            return tex;
        }

        private static Material CreateFogMaterial(string assetPath, Texture2D tex)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            Shader shader = Shader.Find("TestIsland/AtmosphericFogPuff");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = new Material(shader);
            mat.name = Path.GetFileNameWithoutExtension(assetPath);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Opacity")) mat.SetFloat("_Opacity", 1f);
            if (mat.HasProperty("_ScatterStrength")) mat.SetFloat("_ScatterStrength", 0.55f);
            if (mat.HasProperty("_EdgeScatter")) mat.SetFloat("_EdgeScatter", 0.45f);
            if (mat.HasProperty("_SoftFadeDistance")) mat.SetFloat("_SoftFadeDistance", 0.8f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        private static Material CreateParticleMaterial(string assetPath, Texture2D tex)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.name = Path.GetFileNameWithoutExtension(assetPath);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        private static void CreateMidgeSystem(GameObject go, Vector3 worldPos, Vector3 boxSize, float rate, float minLife, float maxLife,
            float minSize, float maxSize, int maxParticles, Material mat, float noiseStrength, float noiseFreq)
        {
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.06f, 0.05f, 0.04f, 0.85f), new Color(0.12f, 0.10f, 0.08f, 0.95f));
            main.maxParticles = maxParticles;
            main.gravityModifier = 0.02f;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = noiseStrength;
            noise.frequency = noiseFreq;
            noise.scrollSpeed = 0.35f;
            noise.damping = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.maxParticleSize = 2f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
