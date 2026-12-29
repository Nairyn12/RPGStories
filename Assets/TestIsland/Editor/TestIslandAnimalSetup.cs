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
using UnityEngine.SceneManagement;

namespace Game.TestIsland.EditorTools
{
    /// <summary>
    /// Создаёт/пересоздаёт всех животных TestIsland:
    /// - AnimatorController'ы со всеми анимациями видов;
    /// - оптимизированные префабы (обёртка Visual + NavMeshAgent/AnimalHealth/AnimalWanderer);
    /// - расстановку в сцене и статичные NavMesh-зоны.
    /// </summary>
    public static class TestIslandAnimalSetup
    {
        private const string ScenePath = "Assets/Scenes/TestIsland_Terrain.unity";
        private const string AnimalsRoot = "Assets/TestIsland/Animals";
        private const string ControllersFolder = AnimalsRoot + "/Controllers";
        private const string PrefabsFolder = AnimalsRoot + "/Prefabs";
        private const string MaterialsFolder = AnimalsRoot + "/Materials";
        private const string AnimationsFolder = AnimalsRoot + "/Animations";
        private const string SceneRootName = "TestIsland_Animals";
        private const string AssetRoot = "Assets/ImportingAssets";

        private const int VillageArea = 5;
        private const int ForestArea = 6;
        private const int HillsArea = 7;
        private const int StartDescentArea = 8;
        private const int SouthHillsArea = 9;
        private const int FieldsArea = 10;
        private const int CentralArea = 11;

        private const string IthappyAnim = AssetRoot + "/ithappy/Animals_FREE/Animations/Other_Animations/";
        private const string GoatAnim = AssetRoot + "/Goat/Animals/Goat/Animations/";
        private const string BoarAnim = AssetRoot + "/Wild Boar/Animals/Wild_Boar/Animations/";
        private const string BearAnim = AssetRoot + "/Blink 1/Art/Animals/Stylized/Bear/Bear_Animations/";
        private const string RabbitAnim = AssetRoot + "/Rabbits/Animations/";

        private static Material _bearUrpMat;
        private static Material _rabbitBodyUrpMat;
        private static Material _rabbitEyesUrpMat;
        private static Material[] _birdMaterials;

        private sealed class LocomotionClip
        {
            public string AssetPath;
            public string ClipName;
            public float Threshold;
        }

        private sealed class ExtraClip
        {
            public string AssetPath;
            public string ClipName;
            public string StateName;
            // Индекс клипа из Locomotion (0 idle, 1 walk, 2 run) для производных состояний.
            public int LocomotionIndex = -1;
            // Обратный проигрыш клипа (нужен для пячения назад без отдельных анимаций).
            public bool Reverse = false;
        }

        private sealed class ControllerDef
        {
            public string ControllerName;
            public bool BirdController;
            public List<LocomotionClip> Locomotion = new List<LocomotionClip>();
            public List<ExtraClip> Extras = new List<ExtraClip>();
        }

        private sealed class SpeciesDef
        {
            public string Id;
            public string DisplayName;
            public string PrefabName;
            public string SourcePrefab;
            public AnimalSpecies SpeciesEnum;
            public bool IsBird;
            public float VisualScale = 1f;

            public float AgentRadius = 0.3f;
            public float AgentHeight = 1f;
            public float AngularSpeed = 220f;
            public float Acceleration = 8f;
            public float StoppingDistance = 0.35f;

            public float WalkSpeed = 1.1f;
            public float RunSpeed = 3.5f;
            public float RunChance = 0.25f;
            public float RoamRadius = 20f;
            public float InnerRadius = 2f;
            public float TargetSampleRadius = 5f;
            public float SpeedBlendRate = 5f;
            public Vector2 IdleDuration = new Vector2(2.5f, 7f);

            public float MaxHealth = 10f;
            public float AttackDamage = 0f;
            public float AttackRange = 1.5f;
            public float AttackCooldown = 1.2f;
            public float AttackWindup = 0.4f;
            public float AttackRecover = 0.8f;
            public float SenseRange = 10f;
        }

        private sealed class Placement
        {
            public string Name;
            public string SpeciesId;
            public string Group;
            public Vector2 Position;
            public Vector2 Center;
            public float Radius;
            public float Yaw;
            public int Area;
            public int Priority;
            public bool IsBird;
            public int Variant;
            public float Scale = 1f;
        }

        private static readonly Dictionary<string, ControllerDef> ControllerDefs = BuildControllerDefs();

        private static readonly SpeciesDef[] SpeciesDefs = BuildSpeciesDefs();

        private static readonly Placement[] Placements = BuildPlacements();

        [MenuItem("Tools/TestIsland/Build Animals")]
        public static void BuildAnimals()
        {
            EnsureFolder(AnimalsRoot);
            EnsureFolder(ControllersFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(MaterialsFolder);
            // Пересоздаём производные зацикленные клипы, чтобы не оставались устаревшие ассеты.
            if (AssetDatabase.IsValidFolder(AnimationsFolder))
                AssetDatabase.DeleteAsset(AnimationsFolder);
            EnsureFolder(AnimationsFolder);

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            EnsureMaterials();

            var controllers = new Dictionary<string, AnimatorController>();
            var prefabs = new Dictionary<string, GameObject>();
            var controllerPaths = new List<string>();
            var prefabPaths = new List<string>();
            foreach (var def in SpeciesDefs)
            {
                if (!ControllerDefs.TryGetValue(def.Id, out var controllerDef))
                    throw new InvalidOperationException($"[TestIslandAnimals] Нет описания контроллера для {def.Id}");
                AnimatorController controller = BuildController(controllerDef);
                controllers[def.Id] = controller;
                controllerPaths.Add($"{ControllersFolder}/{controllerDef.ControllerName}.controller");
                prefabs[def.Id] = BuildPrefab(def, controller);
                prefabPaths.Add($"{PrefabsFolder}/{def.PrefabName}.prefab");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            // После пересоздания ассетов Unity может не разрешить ссылки на контроллеры
            // при первом импорте префабов. Импортируем контроллеры, затем префабы,
            // и перезагружаем префабы для расстановки в сцене.
            foreach (string path in controllerPaths)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            foreach (string path in prefabPaths)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            foreach (var def in SpeciesDefs)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/{def.PrefabName}.prefab");
                if (prefab == null)
                    throw new InvalidOperationException($"[TestIslandAnimals] Не найден префаб {def.PrefabName}");
                Animator prefabAnimator = prefab.GetComponentInChildren<Animator>(true);
                if (prefabAnimator == null || prefabAnimator.runtimeAnimatorController == null)
                    throw new InvalidOperationException($"[TestIslandAnimals] Префаб {def.PrefabName} не получил AnimatorController");
                prefabs[def.Id] = prefab;
            }

            SetupScene(prefabs);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TestIslandAnimals] Созданы контроллеры ({controllers.Count}), префабы ({prefabs.Count}) и размещены {Placements.Length} объектов.");
        }

        [MenuItem("Tools/TestIsland/Rebuild Birds Only")]
        public static void RebuildBirdsOnly()
        {
            EnsureFolder(AnimalsRoot);
            EnsureFolder(ControllersFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(AnimationsFolder);

            ControllerDef controllerDef = ControllerDefs["Bird"];
            SpeciesDef birdDef = null;
            foreach (SpeciesDef def in SpeciesDefs)
                if (def.Id == "Bird") birdDef = def;
            if (birdDef == null)
                throw new InvalidOperationException("[TestIslandAnimals] Не найдено описание вида Bird");

            AnimatorController controller = BuildController(controllerDef);
            BuildPrefab(birdDef, controller);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            string controllerPath = ControllersFolder + "/" + controllerDef.ControllerName + ".controller";
            string prefabPath = PrefabsFolder + "/" + birdDef.PrefabName + ".prefab";
            AssetDatabase.ImportAsset(controllerPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Debug.Log("[TestIslandAnimals] Птицы пересобраны: контроллер с Sit, префаб и клип сидения.");
        }

        /// <summary>
        /// Добавляет в текущую сцену группу птиц у моста (сидят на перилах моста).
        /// Не пересобирает остальных животных сцены.
        /// </summary>
        [MenuItem("Tools/TestIsland/Add Bridge Birds")]
        public static void AddBridgeBirdsOnly()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = GameObject.Find(SceneRootName);
            if (root == null)
                throw new InvalidOperationException($"[TestIslandAnimals] В сцене нет {SceneRootName}");
            if (root.transform.Find("Birds_Bridge") != null)
                throw new InvalidOperationException("[TestIslandAnimals] Группа Birds_Bridge уже существует");

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/Animal_Bird.prefab");
            if (prefab == null)
                throw new InvalidOperationException("[TestIslandAnimals] Не найден префаб Animal_Bird");

            EnsureMaterials();
            Transform group = CreateChild(root.transform, "Birds_Bridge").transform;
            var bridgeBirds = new List<Placement>();
            AddBirds(bridgeBirds, "Birds_Bridge", 383f, 272f, 4, 27f, 383f, 272f, 107);
            foreach (Placement p in bridgeBirds)
                PlaceAnimal(prefab, group, p);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[TestIslandAnimals] Добавлена группа Birds_Bridge ({bridgeBirds.Count} птиц).");
        }

        // =====================================================================
        // Controller definitions (all clips of each species)
        // =====================================================================

        private static LocomotionClip L(string assetPath, string clipName, float threshold)
        {
            return new LocomotionClip { AssetPath = assetPath, ClipName = clipName, Threshold = threshold };
        }

        private static ExtraClip X(string assetPath, string clipName, string stateName)
        {
            return new ExtraClip { AssetPath = assetPath, ClipName = clipName, StateName = stateName };
        }

        private static Dictionary<string, ControllerDef> BuildControllerDefs()
        {
            var map = new Dictionary<string, ControllerDef>();

            var dog = new ControllerDef { ControllerName = "Animal_Dog" };
            dog.Locomotion.Add(L(IthappyAnim + "Dog_001_idle.anim", "Dog_001_idle", 0f));
            dog.Locomotion.Add(L(IthappyAnim + "Dog_001_walk.anim", "Dog_001_walk", 0.5f));
            dog.Locomotion.Add(L(IthappyAnim + "Dog_001_run.anim", "Dog_001_run", 1f));
            map["Dog"] = dog;

            var chicken = new ControllerDef { ControllerName = "Animal_Chicken" };
            chicken.Locomotion.Add(L(IthappyAnim + "Chicken_001_idle.anim", "Chicken_001_idle", 0f));
            chicken.Locomotion.Add(L(IthappyAnim + "Chicken_003_walk.anim", "Chicken_003_walk", 0.5f));
            chicken.Locomotion.Add(L(IthappyAnim + "Chicken_002_run.anim", "Chicken_002_run", 1f));
            map["Chicken"] = chicken;

            var deer = new ControllerDef { ControllerName = "Animal_Deer" };
            deer.Locomotion.Add(L(IthappyAnim + "Deer_001_idle.anim", "Deer_001_idle", 0f));
            deer.Locomotion.Add(L(IthappyAnim + "Deer_001_walk.anim", "Deer_001_walk", 0.5f));
            deer.Locomotion.Add(L(IthappyAnim + "Deer_001_run.anim", "Deer_001_run", 1f));
            map["Deer"] = deer;

            var cat = new ControllerDef { ControllerName = "Animal_Cat" };
            cat.Locomotion.Add(L(IthappyAnim + "Kitty_001_idle.anim", "Kitty_001_idle", 0f));
            cat.Locomotion.Add(L(IthappyAnim + "Kitty_001_walk.anim", "Kitty_001_walk", 0.5f));
            cat.Locomotion.Add(L(IthappyAnim + "Kitty_001_run.anim", "Kitty_001_run", 1f));
            map["Cat"] = cat;

            var rabbit = new ControllerDef { ControllerName = "Animal_Rabbit" };
            rabbit.Locomotion.Add(L(RabbitAnim + "Rabbit@Idle.fbx", "Idle", 0f));
            rabbit.Locomotion.Add(L(RabbitAnim + "Rabbit@Run.fbx", "Run", 0.5f));
            rabbit.Extras.Add(X(RabbitAnim + "Rabbit@Dead.fbx", "Dead", "Dead"));
            map["Rabbit"] = rabbit;

            string wolfFbx = AssetRoot + "/Wolf/Models/Wolf.fbx";
            var wolf = new ControllerDef { ControllerName = "Animal_Wolf" };
            wolf.Locomotion.Add(L(wolfFbx, "Idle_New (1)", 0f));
            wolf.Locomotion.Add(L(wolfFbx, "Walking", 0.5f));
            wolf.Locomotion.Add(L(wolfFbx, "Running_New (1)", 1f));
            wolf.Extras.Add(X(wolfFbx, "AttackL (1)", "AttackL"));
            wolf.Extras.Add(X(wolfFbx, "AttackR (1)", "AttackR"));
            wolf.Extras.Add(X(wolfFbx, "dead (1)", "Dead"));
            wolf.Extras.Add(X(wolfFbx, "GetHit_1", "Hit1"));
            wolf.Extras.Add(X(wolfFbx, "GetHit_2 (1)", "Hit2"));
            wolf.Extras.Add(X(wolfFbx, "Jump_New (1)", "Jump"));
            wolf.Extras.Add(X(wolfFbx, "sits down._New (1)", "SitDown"));
            wolf.Extras.Add(X(wolfFbx, "sitingIdle._New (1)", "SitIdle"));
            wolf.Extras.Add(X(wolfFbx, "WolfHowl_New (1)", "Howl"));
            wolf.Extras.Add(new ExtraClip { StateName = "WalkForward", LocomotionIndex = 1 });
            wolf.Extras.Add(new ExtraClip { StateName = "RunForward", LocomotionIndex = 2 });
            wolf.Extras.Add(new ExtraClip { StateName = "BackWalk", LocomotionIndex = 1, Reverse = true });
            wolf.Extras.Add(new ExtraClip { StateName = "BackRun", LocomotionIndex = 2, Reverse = true });
            map["Wolf"] = wolf;

            var bear = new ControllerDef { ControllerName = "Animal_Bear" };
            bear.Locomotion.Add(L(BearAnim + "Bear_Idle.fbx", "Bear_Idle", 0f));
            bear.Locomotion.Add(L(BearAnim + "Bear_WalkForward.fbx", "Bear_WalkForward", 0.5f));
            bear.Locomotion.Add(L(BearAnim + "Bear_RunForward.fbx", "Bear_RunForward", 1f));
            bear.Extras.Add(X(BearAnim + "Bear_Attack1.fbx", "Bear_Attack1", "Attack1"));
            bear.Extras.Add(X(BearAnim + "Bear_Attack2.fbx", "Bear_Attack2", "Attack2"));
            bear.Extras.Add(X(BearAnim + "Bear_Attack3.fbx", "Bear_Attack3", "Attack3"));
            bear.Extras.Add(X(BearAnim + "Bear_Attack5.fbx", "Bear_Attack5", "Attack5"));
            bear.Extras.Add(X(BearAnim + "Bear_Buff.fbx", "Bear_Buff", "Buff"));
            bear.Extras.Add(X(BearAnim + "Bear_Death.fbx", "Bear_Death", "Death"));
            bear.Extras.Add(X(BearAnim + "Bear_Eat.fbx", "Bear_Eat", "Eat"));
            bear.Extras.Add(X(BearAnim + "Bear_GetHitFromFront.fbx", "Bear_GetHitFromFront", "GetHit"));
            bear.Extras.Add(X(BearAnim + "Bear_IdleCombat.fbx", "Bear_IdleCombat", "IdleCombat"));
            bear.Extras.Add(X(BearAnim + "Bear_Jump.fbx", "Bear_Jump", "Jump"));
            bear.Extras.Add(X(BearAnim + "Bear_Jump.fbx", "Bear_Jump_Notransform", "JumpNoTransform"));
            bear.Extras.Add(X(BearAnim + "Bear_RunBackward.fbx", "Bear_RunBackward", "RunBackward"));
            bear.Extras.Add(X(BearAnim + "Bear_Sit.fbx", "Bear_Sit", "Sit"));
            bear.Extras.Add(X(BearAnim + "Bear_Sleep.fbx", "Bear_Sleep", "Sleep"));
            bear.Extras.Add(X(BearAnim + "Bear_StunnedLoop.fbx", "Bear_StunnedLoop", "StunnedLoop"));
            bear.Extras.Add(X(BearAnim + "Bear_WalkBackward.fbx", "Bear_WalkBackward", "WalkBackward"));
            bear.Extras.Add(X(BearAnim + "Bear_WalkForward.fbx", "Bear_WalkForward", "WalkForward"));
            bear.Extras.Add(X(BearAnim + "Bear_RunForward.fbx", "Bear_RunForward", "RunForward"));
            map["Bear"] = bear;

            var boar = new ControllerDef { ControllerName = "Animal_Boar" };
            boar.Locomotion.Add(L(BoarAnim + "Idle.anim", "Idle", 0f));
            boar.Locomotion.Add(L(BoarAnim + "Walking.anim", "Walking", 0.5f));
            boar.Locomotion.Add(L(BoarAnim + "Run.anim", "Run", 1f));
            boar.Extras.Add(X(BoarAnim + "Attack_Bite_Forward_Lunge_Tear.anim", "Attack_Bite_Forward_Lunge_Tear", "AttackBite"));
            boar.Extras.Add(X(BoarAnim + "Attack_Charge_Gore.anim", "Attack_Charge_Gore", "AttackCharge"));
            boar.Extras.Add(X(BoarAnim + "Dying.anim", "Dying", "Dying"));
            boar.Extras.Add(X(BoarAnim + "Get_Hit.anim", "Get_Hit", "Hit"));
            boar.Extras.Add(X(BoarAnim + "Jump.anim", "Jump", "Jump"));
            boar.Extras.Add(new ExtraClip { StateName = "WalkForward", LocomotionIndex = 1 });
            boar.Extras.Add(new ExtraClip { StateName = "RunForward", LocomotionIndex = 2 });
            boar.Extras.Add(new ExtraClip { StateName = "BackWalk", LocomotionIndex = 1, Reverse = true });
            boar.Extras.Add(new ExtraClip { StateName = "BackRun", LocomotionIndex = 2, Reverse = true });
            map["Boar"] = boar;

            var goat = new ControllerDef { ControllerName = "Animal_Goat" };
            goat.Locomotion.Add(L(GoatAnim + "Idle.anim", "Idle", 0f));
            goat.Locomotion.Add(L(GoatAnim + "Walk.anim", "Walk", 0.5f));
            goat.Locomotion.Add(L(GoatAnim + "Run.anim", "Run", 1f));
            goat.Extras.Add(X(GoatAnim + "Idle_2.anim", "Idle_2", "Idle_2"));
            goat.Extras.Add(X(GoatAnim + "Walk_2.anim", "Walk_2", "Walk_2"));
            goat.Extras.Add(X(GoatAnim + "Walk_Back.anim", "Walk_Back", "Walk_Back"));
            goat.Extras.Add(X(GoatAnim + "Walk_L.anim", "Walk_L", "Walk_L"));
            goat.Extras.Add(X(GoatAnim + "Walk_R.anim", "Walk_R", "Walk_R"));
            goat.Extras.Add(X(GoatAnim + "Run_2.anim", "Run_2", "Run_2"));
            goat.Extras.Add(X(GoatAnim + "Run_L.anim", "Run_L", "Run_L"));
            goat.Extras.Add(X(GoatAnim + "Run_R.anim", "Run_R", "Run_R"));
            goat.Extras.Add(X(GoatAnim + "Attack.anim", "Attack", "Attack"));
            goat.Extras.Add(X(GoatAnim + "Attack_2.anim", "Attack_2", "Attack_2"));
            goat.Extras.Add(X(GoatAnim + "Dying.anim", "Dying", "Dying"));
            goat.Extras.Add(X(GoatAnim + "Get_hit_Back.anim", "Get_hit_Back", "Get_hit_Back"));
            goat.Extras.Add(X(GoatAnim + "Get_hit_Front.anim", "Get_hit_Front", "Get_hit_Front"));
            goat.Extras.Add(X(GoatAnim + "Get_hit_Left.anim", "Get_hit_Left", "Get_hit_Left"));
            goat.Extras.Add(X(GoatAnim + "Get_hit_Right.anim", "Get_hit_Right", "Get_hit_Right"));
            goat.Extras.Add(X(GoatAnim + "Jump.anim", "Jump", "Jump"));
            goat.Extras.Add(X(GoatAnim + "Blink.anim", "Blink", "Blink"));
            map["Goat"] = goat;

            var bird = new ControllerDef { ControllerName = "Animal_Bird", BirdController = true };
            string starlingFbx = AssetRoot + "/MaekoFlock/Starling/Starling.fbx";
            bird.Locomotion.Add(L(starlingFbx, "Starling Flock Bird_rig|Maeko_Fly", 0f));
            bird.Extras.Add(X(starlingFbx, "Starling Flock Bird_rig|Maeko_Glide", "Glide"));
            map["Bird"] = bird;

            return map;
        }

        private static SpeciesDef[] BuildSpeciesDefs()
        {
            return new[]
            {
                new SpeciesDef
                {
                    Id = "Dog", DisplayName = "Собака", PrefabName = "Animal_Dog", SpeciesEnum = AnimalSpecies.Dog,
                    SourcePrefab = AssetRoot + "/ithappy/Animals_FREE/Prefabs/Dog_001.prefab",
                    AgentRadius = 0.25f, AgentHeight = 0.6f, AngularSpeed = 240f, Acceleration = 8f, StoppingDistance = 0.35f,
                    WalkSpeed = 1.05f, RunSpeed = 3.2f, RunChance = 0.25f, RoamRadius = 16f, InnerRadius = 2f, TargetSampleRadius = 5f,
                    IdleDuration = new Vector2(2.5f, 6.5f), MaxHealth = 40f, AttackDamage = 10f, AttackRange = 1.35f,
                    AttackCooldown = 1.15f, AttackWindup = 0.3f, AttackRecover = 0.55f, SenseRange = 6f
                },
                new SpeciesDef
                {
                    Id = "Chicken", DisplayName = "Курица", PrefabName = "Animal_Chicken", SpeciesEnum = AnimalSpecies.Chicken,
                    SourcePrefab = AssetRoot + "/ithappy/Animals_FREE/Prefabs/Chicken_001.prefab",
                    AgentRadius = 0.18f, AgentHeight = 0.5f, AngularSpeed = 250f, Acceleration = 7f, StoppingDistance = 0.2f,
                    WalkSpeed = 0.65f, RunSpeed = 2.8f, RunChance = 0.14f, RoamRadius = 7.5f, InnerRadius = 1.2f, TargetSampleRadius = 3.5f,
                    IdleDuration = new Vector2(2f, 5.5f), MaxHealth = 10f
                },
                new SpeciesDef
                {
                    Id = "Deer", DisplayName = "Олень", PrefabName = "Animal_Deer", SpeciesEnum = AnimalSpecies.Deer,
                    SourcePrefab = AssetRoot + "/ithappy/Animals_FREE/Prefabs/Deer_001.prefab",
                    AgentRadius = 0.34f, AgentHeight = 1.45f, AngularSpeed = 220f, Acceleration = 7f, StoppingDistance = 0.45f,
                    WalkSpeed = 1.15f, RunSpeed = 4.1f, RunChance = 0.28f, RoamRadius = 29f, InnerRadius = 3f, TargetSampleRadius = 6f,
                    IdleDuration = new Vector2(3f, 8f), MaxHealth = 30f, SenseRange = 11f
                },
                new SpeciesDef
                {
                    Id = "Cat", DisplayName = "Кошка", PrefabName = "Animal_Cat", SpeciesEnum = AnimalSpecies.Cat,
                    SourcePrefab = AssetRoot + "/ithappy/Animals_FREE/Prefabs/Kitty_001.prefab",
                    AgentRadius = 0.16f, AgentHeight = 0.4f, AngularSpeed = 300f, Acceleration = 9f, StoppingDistance = 0.2f,
                    WalkSpeed = 0.9f, RunSpeed = 3.5f, RunChance = 0.18f, RoamRadius = 9f, InnerRadius = 1.2f, TargetSampleRadius = 3.5f,
                    IdleDuration = new Vector2(3f, 8f), MaxHealth = 20f, SenseRange = 13f
                },
                new SpeciesDef
                {
                    Id = "Wolf", DisplayName = "Волк", PrefabName = "Animal_Wolf", SpeciesEnum = AnimalSpecies.Wolf,
                    SourcePrefab = AssetRoot + "/Wolf/URP/Wolf/Prefab/Wolf_URP.prefab",
                    AgentRadius = 0.32f, AgentHeight = 1.05f, AngularSpeed = 230f, Acceleration = 9f, StoppingDistance = 0.35f,
                    WalkSpeed = 1.35f, RunSpeed = 4.55f, RunChance = 0.35f, RoamRadius = 55f, InnerRadius = 3f, TargetSampleRadius = 7f,
                    IdleDuration = new Vector2(2.5f, 6f), MaxHealth = 50f, AttackDamage = 10f, AttackRange = 1.75f,
                    AttackCooldown = 1.25f, AttackWindup = 0.45f, AttackRecover = 0.9f, SenseRange = 16f
                },
                new SpeciesDef
                {
                    Id = "Bear", DisplayName = "Медведь", PrefabName = "Animal_Bear", SpeciesEnum = AnimalSpecies.Bear,
                    SourcePrefab = AssetRoot + "/Blink 1/Art/Animals/Stylized/Bear/Bear_Prefabs/Bear_4.prefab",
                    AgentRadius = 0.42f, AgentHeight = 1.8f, AngularSpeed = 160f, Acceleration = 6f, StoppingDistance = 0.9f,
                    WalkSpeed = 1.35f, RunSpeed = 4.1f, RunChance = 0.25f, RoamRadius = 20f, InnerRadius = 3.5f, TargetSampleRadius = 7f,
                    IdleDuration = new Vector2(4f, 9f), MaxHealth = 150f, AttackDamage = 30f, AttackRange = 2.8f,
                    AttackCooldown = 1.6f, AttackWindup = 0.55f, AttackRecover = 1.1f, SenseRange = 5.6f
                },
                new SpeciesDef
                {
                    Id = "Boar", DisplayName = "Кабан", PrefabName = "Animal_Boar", SpeciesEnum = AnimalSpecies.Boar,
                    SourcePrefab = AssetRoot + "/Wild Boar/Prefabs/URP/Mobile/Wild_Boar.prefab",
                    AgentRadius = 0.38f, AgentHeight = 1.15f, AngularSpeed = 220f, Acceleration = 8f, StoppingDistance = 0.45f,
                    WalkSpeed = 1.1f, RunSpeed = 3.9f, RunChance = 0.28f, RoamRadius = 26f, InnerRadius = 2.5f, TargetSampleRadius = 6f,
                    IdleDuration = new Vector2(3f, 8f), MaxHealth = 70f, AttackDamage = 15f, AttackRange = 1.85f,
                    AttackCooldown = 1.45f, AttackWindup = 0.4f, AttackRecover = 0.95f, SenseRange = 0f
                },
                new SpeciesDef
                {
                    Id = "Goat", DisplayName = "Коза", PrefabName = "Animal_Goat", SpeciesEnum = AnimalSpecies.Goat,
                    SourcePrefab = AssetRoot + "/Goat/Prefabs/URP/Mobile/Goat_Black_White.prefab",
                    AgentRadius = 0.28f, AgentHeight = 1.0f, AngularSpeed = 240f, Acceleration = 8f, StoppingDistance = 0.35f,
                    WalkSpeed = 1.05f, RunSpeed = 3.9f, RunChance = 0.28f, RoamRadius = 27f, InnerRadius = 2f, TargetSampleRadius = 6f,
                    IdleDuration = new Vector2(2.5f, 7f), MaxHealth = 25f
                },
                new SpeciesDef
                {
                    Id = "Rabbit", DisplayName = "Заяц", PrefabName = "Animal_Rabbit", SpeciesEnum = AnimalSpecies.Rabbit,
                    SourcePrefab = AssetRoot + "/Rabbits/Prefabs/Rabbit 1.prefab",
                    AgentRadius = 0.1f, AgentHeight = 0.25f, AngularSpeed = 320f, Acceleration = 10f, StoppingDistance = 0.15f,
                    WalkSpeed = 1.8f, RunSpeed = 4.5f, RunChance = 0.65f, RoamRadius = 26f, InnerRadius = 1.5f, TargetSampleRadius = 4f,
                    IdleDuration = new Vector2(2f, 6f), MaxHealth = 10f, SenseRange = 9f
                },
                new SpeciesDef
                {
                    Id = "Bird", DisplayName = "Скворец", PrefabName = "Animal_Bird", SpeciesEnum = AnimalSpecies.Deer, IsBird = true,
                    SourcePrefab = AssetRoot + "/MaekoFlock/Starling/Starling.prefab",
                    RoamRadius = 40f
                }
            };
        }

        // =====================================================================
        // Scene placements
        // =====================================================================

        private static void AddAnimal(List<Placement> list, string speciesId, string name, string group,
            float px, float pz, float cx, float cz, float radius, int area, float yaw, int priority)
        {
            list.Add(new Placement
            {
                Name = name, SpeciesId = speciesId, Group = group,
                Position = new Vector2(px, pz), Center = new Vector2(cx, cz),
                Radius = radius, Area = area, Yaw = yaw, Priority = priority
            });
        }

        private static void AddBirds(List<Placement> list, string group, float cx, float cz, int count, float homeRadius, float x, float z, int seed)
        {
            var rng = new System.Random(seed);
            float[] scales = { 0.82f, 0.94f, 1.06f, 1.18f };
            float[] yaws = { 15f, 100f, 190f, 275f };
            for (int i = 0; i < count; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = Mathf.Sqrt((float)rng.NextDouble()) * homeRadius * 0.55f;
                float px = cx + Mathf.Cos(angle) * dist;
                float pz = cz + Mathf.Sin(angle) * dist;
                int variant = i % 4;
                list.Add(new Placement
                {
                    Name = $"{group.Replace("Birds_", "Bird_")}_{i + 1:00}",
                    SpeciesId = "Bird", Group = group, IsBird = true,
                    Position = new Vector2(px, pz), Center = new Vector2(cx, cz),
                    Radius = homeRadius, Yaw = yaws[variant], Area = 0, Priority = 80,
                    Variant = variant, Scale = scales[variant]
                });
            }
        }

        private static Placement[] BuildPlacements()
        {
            var list = new List<Placement>();

            // --- Деревня: собаки ---
            AddAnimal(list, "Dog", "Dog_01", "Dogs", 464f, 273f, 466f, 272f, 17f, VillageArea, 120f, 35);
            AddAnimal(list, "Dog", "Dog_02", "Dogs", 433f, 251f, 438f, 248f, 15f, VillageArea, 45f, 42);
            AddAnimal(list, "Dog", "Dog_03", "Dogs", 496f, 269f, 492f, 270f, 15f, VillageArea, 220f, 49);

            // --- Деревня: курицы ---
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
                AddAnimal(list, "Chicken", $"Chicken_{i + 1:00}", "Chickens",
                    chickenPositions[i].x, chickenPositions[i].y, chickenCenters[i].x, chickenCenters[i].y,
                    7.5f, VillageArea, i * 73f, 55 + (i % 10));
            }

            // --- Деревня: кошки ---
            AddAnimal(list, "Cat", "Cat_01", "Cats", 446f, 248f, 446f, 246f, 9f, VillageArea, 30f, 52);
            AddAnimal(list, "Cat", "Cat_02", "Cats", 479f, 222f, 478f, 224f, 9f, VillageArea, 150f, 59);
            AddAnimal(list, "Cat", "Cat_03", "Cats", 504f, 259f, 505f, 260f, 8f, VillageArea, 250f, 66);
            AddAnimal(list, "Cat", "Cat_04", "Cats", 467f, 269f, 466f, 270f, 9f, VillageArea, 315f, 73);

            // --- Лес (южная часть): олени (4) ---
            Vector2 forestDeerCenter = new Vector2(110f, 210f);
            Vector2[] forestDeer =
            {
                new Vector2(98f, 198f), new Vector2(118f, 202f),
                new Vector2(132f, 212f), new Vector2(108f, 224f)
            };
            for (int i = 0; i < forestDeer.Length; i++)
                AddAnimal(list, "Deer", $"Deer_Forest_{i + 1:00}", "Deer_Forest",
                    forestDeer[i].x, forestDeer[i].y, forestDeerCenter.x, forestDeerCenter.y, 29f, ForestArea, i * 67f, 30 + i * 2);

            // --- Северный угол леса (у пруда и ручья): олени (3) ---
            Vector2 forestNorthDeerCenter = new Vector2(108f, 324f);
            Vector2[] forestNorthDeer =
            {
                new Vector2(96f, 316f), new Vector2(108f, 334f), new Vector2(121f, 326f)
            };
            for (int i = 0; i < forestNorthDeer.Length; i++)
                AddAnimal(list, "Deer", $"Deer_ForestNorth_{i + 1:00}", "Deer_ForestNorth",
                    forestNorthDeer[i].x, forestNorthDeer[i].y, forestNorthDeerCenter.x, forestNorthDeerCenter.y, 20f, ForestArea, 45f + i * 67f, 33 + i * 2);

            // --- Северные холмы: олени (5) ---
            Vector2 northDeerCenter = new Vector2(108f, 400f);
            Vector2[] northDeer =
            {
                new Vector2(86f, 388f), new Vector2(103f, 375f), new Vector2(127f, 390f),
                new Vector2(96f, 413f), new Vector2(118f, 424f)
            };
            for (int i = 0; i < northDeer.Length; i++)
                AddAnimal(list, "Deer", $"Deer_Hills_{i + 1:00}", "Deer_Hills",
                    northDeer[i].x, northDeer[i].y, northDeerCenter.x, northDeerCenter.y, 30f, HillsArea, 25f + i * 61f, 40 + i * 2);

            // --- Юг у спуска стартовой площадки: олени (5) ---
            Vector2 southDeerCenter = new Vector2(102f, 140f);
            Vector2[] southDeer =
            {
                new Vector2(82f, 132f), new Vector2(100f, 128f), new Vector2(118f, 143f),
                new Vector2(90f, 150f), new Vector2(108f, 152f)
            };
            for (int i = 0; i < southDeer.Length; i++)
                AddAnimal(list, "Deer", $"Deer_South_{i + 1:00}", "Deer_South",
                    southDeer[i].x, southDeer[i].y, southDeerCenter.x, southDeerCenter.y, 26f, StartDescentArea, 15f + i * 52f, 25 + i * 2);

            // --- Волки (5): раскиданы по центру острова ---
            AddAnimal(list, "Wolf", "Wolf_01", "Wolves_Center", 232f, 204f, 236f, 202f, 24f, CentralArea, 20f, 15);
            AddAnimal(list, "Wolf", "Wolf_02", "Wolves_Center", 246f, 193f, 248f, 196f, 26f, CentralArea, 110f, 17);
            AddAnimal(list, "Wolf", "Wolf_03", "Wolves_Center", 260f, 207f, 258f, 206f, 25f, CentralArea, 200f, 19);
            AddAnimal(list, "Wolf", "Wolf_04", "Wolves_Center", 274f, 198f, 272f, 200f, 26f, CentralArea, 290f, 21);
            AddAnimal(list, "Wolf", "Wolf_05", "Wolves_Center", 287f, 214f, 282f, 212f, 24f, CentralArea, 60f, 23);

            // --- Медведь (1): в низине под стартовым плато ---
            AddAnimal(list, "Bear", "Bear_01", "Bear_Lowland", 96f, 166f, 96f, 166f, 18f, StartDescentArea, 180f, 10);

            // --- Кабаны: лес и северный угол леса ---
            Vector2 boarCenter = new Vector2(130f, 206f);
            Vector2[] boarPositions =
            {
                new Vector2(115f, 198f), new Vector2(132f, 204f), new Vector2(142f, 212f)
            };
            for (int i = 0; i < boarPositions.Length; i++)
                AddAnimal(list, "Boar", $"Boar_Forest_{i + 1:00}", "Boars_Forest",
                    boarPositions[i].x, boarPositions[i].y, boarCenter.x, boarCenter.y, 26f, ForestArea, i * 61f, 45 + i * 2);

            AddAnimal(list, "Boar", "Boar_North_01", "Boars_ForestNorth", 105f, 332f, 109f, 333f, 15f, ForestArea, 30f, 46);
            AddAnimal(list, "Boar", "Boar_North_02", "Boars_ForestNorth", 116f, 339f, 109f, 333f, 15f, ForestArea, 160f, 48);

            // --- Кабаны: холмы знахаря, северные холмы, южные холмы и поля ---
            AddAnimal(list, "Boar", "Boar_HealerHills_01", "Boars_HealerHills", 238f, 258f, 245f, 250f, 18f, ForestArea, 40f, 50);
            AddAnimal(list, "Boar", "Boar_HealerHills_02", "Boars_HealerHills", 250f, 244f, 245f, 250f, 18f, ForestArea, 210f, 52);
            AddAnimal(list, "Boar", "Boar_Hills_01", "Boars_Hills", 92f, 382f, 106f, 396f, 25f, HillsArea, 80f, 51);
            AddAnimal(list, "Boar", "Boar_Hills_02", "Boars_Hills", 120f, 410f, 106f, 396f, 25f, HillsArea, 260f, 53);
            AddAnimal(list, "Boar", "Boar_SouthHills_01", "Boars_SouthHills", 492f, 190f, 476f, 185f, 22f, SouthHillsArea, 150f, 54);
            AddAnimal(list, "Boar", "Boar_SouthHills_02", "Boars_SouthHills", 460f, 180f, 476f, 185f, 22f, SouthHillsArea, 330f, 56);
            AddAnimal(list, "Boar", "Boar_Fields_01", "Boars_Fields", 440f, 350f, 472f, 358f, 34f, FieldsArea, 70f, 55);
            AddAnimal(list, "Boar", "Boar_Fields_02", "Boars_Fields", 505f, 365f, 472f, 358f, 34f, FieldsArea, 230f, 57);
            AddAnimal(list, "Boar", "Boar_CentralEdge_01", "Boars_CentralEdge", 222f, 225f, 222f, 225f, 14f, ForestArea, 120f, 58);

            // --- Южные холмы у деревни: олени (4) и козы (8) ---
            Vector2 southHillsDeerCenter = new Vector2(475f, 165f);
            Vector2[] southHillsDeer =
            {
                new Vector2(455f, 150f), new Vector2(480f, 160f),
                new Vector2(500f, 178f), new Vector2(465f, 185f)
            };
            for (int i = 0; i < southHillsDeer.Length; i++)
                AddAnimal(list, "Deer", $"Deer_SouthHills_{i + 1:00}", "Deer_SouthHills",
                    southHillsDeer[i].x, southHillsDeer[i].y, southHillsDeerCenter.x, southHillsDeerCenter.y, 28f, SouthHillsArea, 30f + i * 65f, 38 + i * 2);

            Vector2 goatCenter = new Vector2(480f, 175f);
            Vector2[] goatPositions =
            {
                new Vector2(463f, 160f), new Vector2(480f, 155f), new Vector2(496f, 168f), new Vector2(470f, 180f),
                new Vector2(488f, 186f), new Vector2(460f, 193f), new Vector2(498f, 194f), new Vector2(480f, 171f)
            };
            for (int i = 0; i < goatPositions.Length; i++)
                AddAnimal(list, "Goat", $"Goat_{i + 1:00}", "Goats_SouthHills",
                    goatPositions[i].x, goatPositions[i].y, goatCenter.x, goatCenter.y, 28f, SouthHillsArea, i * 47f, 60 + i);

            // --- Поля и опушки: олени (3) ---
            Vector2 fieldsDeerCenter = new Vector2(462f, 368f);
            Vector2[] fieldsDeer =
            {
                new Vector2(430f, 355f), new Vector2(498f, 372f), new Vector2(470f, 400f)
            };
            for (int i = 0; i < fieldsDeer.Length; i++)
                AddAnimal(list, "Deer", $"Deer_Fields_{i + 1:00}", "Deer_Fields",
                    fieldsDeer[i].x, fieldsDeer[i].y, fieldsDeerCenter.x, fieldsDeerCenter.y, 35f, FieldsArea, 55f + i * 70f, 42 + i * 2);

            // --- Зайцы: лес, север леса, северные холмы, старт, южные холмы, поля, центр ---
            Vector2[] forestHares = { new Vector2(96f, 228f), new Vector2(138f, 238f), new Vector2(132f, 208f), new Vector2(112f, 252f) };
            for (int i = 0; i < forestHares.Length; i++)
                AddAnimal(list, "Rabbit", $"Hare_Forest_{i + 1:00}", "Hares_Forest",
                    forestHares[i].x, forestHares[i].y, forestDeerCenter.x, forestDeerCenter.y, 29f, ForestArea, i * 83f, 70 + i);

            Vector2 forestHareNorthCenter = new Vector2(108f, 324f);
            Vector2[] forestNorthHares = { new Vector2(100f, 312f), new Vector2(122f, 336f), new Vector2(96f, 328f) };
            for (int i = 0; i < forestNorthHares.Length; i++)
                AddAnimal(list, "Rabbit", $"Hare_ForestNorth_{i + 1:00}", "Hares_ForestNorth",
                    forestNorthHares[i].x, forestNorthHares[i].y, forestHareNorthCenter.x, forestHareNorthCenter.y, 20f, ForestArea, 40f + i * 83f, 70 + i);

            Vector2[] hillHares = { new Vector2(94f, 394f), new Vector2(120f, 386f), new Vector2(101f, 420f) };
            for (int i = 0; i < hillHares.Length; i++)
                AddAnimal(list, "Rabbit", $"Hare_Hills_{i + 1:00}", "Hares_Hills",
                    hillHares[i].x, hillHares[i].y, northDeerCenter.x, northDeerCenter.y, 30f, HillsArea, i * 97f, 70 + i);

            Vector2[] startHares = { new Vector2(109f, 143f), new Vector2(85f, 136f), new Vector2(110f, 160f) };
            for (int i = 0; i < startHares.Length; i++)
                AddAnimal(list, "Rabbit", $"Hare_Start_{i + 1:00}", "Hares_Start",
                    startHares[i].x, startHares[i].y, southDeerCenter.x, southDeerCenter.y, 26f, StartDescentArea, i * 109f, 70 + i);

            Vector2[] southHares = { new Vector2(485f, 170f), new Vector2(475f, 187f), new Vector2(460f, 155f) };
            for (int i = 0; i < southHares.Length; i++)
                AddAnimal(list, "Rabbit", $"Hare_South_{i + 1:00}", "Hares_SouthHills",
                    southHares[i].x, southHares[i].y, goatCenter.x, goatCenter.y, 28f, SouthHillsArea, i * 113f, 70 + i);

            Vector2 fieldsCenter = new Vector2(470f, 370f);
            Vector2[] fieldHares = { new Vector2(465f, 360f), new Vector2(480f, 375f), new Vector2(458f, 382f) };
            for (int i = 0; i < fieldHares.Length; i++)
                AddAnimal(list, "Rabbit", $"Hare_Fields_{i + 1:00}", "Hares_Fields",
                    fieldHares[i].x, fieldHares[i].y, fieldsCenter.x, fieldsCenter.y, 26f, FieldsArea, i * 101f, 70 + i);

            Vector2 centralHareCenter = new Vector2(260f, 208f);
            Vector2[] centralHares = { new Vector2(238f, 210f), new Vector2(262f, 190f), new Vector2(280f, 220f) };
            for (int i = 0; i < centralHares.Length; i++)
                AddAnimal(list, "Rabbit", $"Hare_Central_{i + 1:00}", "Hares_Central",
                    centralHares[i].x, centralHares[i].y, centralHareCenter.x, centralHareCenter.y, 26f, CentralArea, 50f + i * 101f, 70 + i);

            // --- Холмы за домом Знахаря: олени (4) ---
            Vector2 healerDeerCenter = new Vector2(232f, 242f);
            Vector2[] healerDeer =
            {
                new Vector2(230f, 228f), new Vector2(244f, 240f),
                new Vector2(242f, 256f), new Vector2(224f, 252f)
            };
            for (int i = 0; i < healerDeer.Length; i++)
                AddAnimal(list, "Deer", $"Deer_HealerHills_{i + 1:00}", "Deer_HealerHills",
                    healerDeer[i].x, healerDeer[i].y, healerDeerCenter.x, healerDeerCenter.y, 18f, ForestArea, i * 71f, 34 + i * 2);

            // --- Холмы за домом Знахаря: зайцы (5) ---
            Vector2 healerHareCenter = new Vector2(230f, 246f);
            Vector2[] healerHares =
            {
                new Vector2(212f, 246f), new Vector2(222f, 258f), new Vector2(248f, 246f),
                new Vector2(236f, 232f), new Vector2(240f, 256f)
            };
            for (int i = 0; i < healerHares.Length; i++)
                AddAnimal(list, "Rabbit", $"Hare_HealerHills_{i + 1:00}", "Hares_HealerHills",
                    healerHares[i].x, healerHares[i].y, healerHareCenter.x, healerHareCenter.y, 20f, ForestArea, i * 97f, 72 + i);

            // --- Птицы (44) по лесу и территории, кроме болота, плюс птицы у моста ---
            AddBirds(list, "Birds_Forest", 120f, 225f, 12, 55f, 120f, 225f, 101);
            AddBirds(list, "Birds_Hills", 110f, 400f, 7, 50f, 110f, 400f, 102);
            AddBirds(list, "Birds_Start", 100f, 140f, 6, 42f, 100f, 140f, 103);
            AddBirds(list, "Birds_Central", 255f, 195f, 5, 40f, 255f, 195f, 104);
            AddBirds(list, "Birds_Village", 470f, 250f, 5, 35f, 470f, 250f, 105);
            AddBirds(list, "Birds_Fields", 470f, 370f, 5, 35f, 470f, 370f, 106);
            AddBirds(list, "Birds_Bridge", 383f, 272f, 4, 27f, 383f, 272f, 107);
            AddBirds(list, "Birds_Pond", 122f, 301f, 4, 24f, 122f, 301f, 108);

            return list.ToArray();
        }

        // =====================================================================
        // Materials / controllers / prefabs
        // =====================================================================

        private static void EnsureMaterials()
        {
            Material bearSource = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/Blink 1/Art/Animals/Stylized/Bear/Bear_Materials/Bear_4.mat");
            if (bearSource == null) throw new InvalidOperationException("[TestIslandAnimals] Не найден материал Bear_4");
            _bearUrpMat = CreateUrpMaterial(MaterialsFolder + "/Bear_URP.mat", bearSource, null);

            Material rabbitSource = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/Rabbits/Materials/Rabbit1.mat");
            if (rabbitSource == null) throw new InvalidOperationException("[TestIslandAnimals] Не найден материал Rabbit1");
            _rabbitBodyUrpMat = CreateUrpMaterial(MaterialsFolder + "/Rabbit_Body_URP.mat", rabbitSource, null);

            Material rabbitEyesSource = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/Rabbits/Materials/Rabbit_Eyes.mat");
            _rabbitEyesUrpMat = rabbitEyesSource != null
                ? CreateUrpMaterial(MaterialsFolder + "/Rabbit_Eyes_URP.mat", rabbitEyesSource, null)
                : _rabbitBodyUrpMat;

            Material starlingSource = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/MaekoFlock/Starling/Starling_Mat.mat");
            if (starlingSource == null) throw new InvalidOperationException("[TestIslandAnimals] Не найден материал Starling_Mat");
            Color[] tints =
            {
                Color.white,
                new Color(0.82f, 0.58f, 0.38f, 1f),
                new Color(0.58f, 0.68f, 0.88f, 1f),
                new Color(0.48f, 0.45f, 0.42f, 1f)
            };
            _birdMaterials = new Material[tints.Length];
            _birdMaterials[0] = starlingSource;
            for (int i = 1; i < tints.Length; i++)
                _birdMaterials[i] = CreateUrpMaterial(MaterialsFolder + $"/Bird_Variant{i}.mat", starlingSource, tints[i]);

            AssetDatabase.SaveAssets();
        }

        private static Material CreateUrpMaterial(string assetPath, Material source, Color? tint)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) throw new InvalidOperationException("[TestIslandAnimals] Не найден URP Lit shader");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            Texture main = null;
            if (source.HasProperty("_MainTex")) main = source.GetTexture("_MainTex");
            if (main == null && source.HasProperty("_BaseMap")) main = source.GetTexture("_BaseMap");
            Texture bump = source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap") : null;
            Texture occ = source.HasProperty("_OcclusionMap") ? source.GetTexture("_OcclusionMap") : null;
            Color color = tint ?? (source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", main);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (main != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", main);

            if (bump != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", bump);
                if (mat.HasProperty("_BumpScale"))
                    mat.SetFloat("_BumpScale", source.HasProperty("_BumpScale") ? source.GetFloat("_BumpScale") : 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (occ != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", occ);
                if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 1f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }

            float metallic = source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f;
            float smoothness = source.HasProperty("_Smoothness")
                ? source.GetFloat("_Smoothness")
                : (source.HasProperty("_Glossiness") ? source.GetFloat("_Glossiness") : 0.2f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.02f, 0.9f));

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AnimationClip LoadClip(string assetPath, string clipName)
        {
            if (!File.Exists(assetPath) && !AssetDatabase.LoadAllAssetsAtPath(assetPath).Any())
                return null;
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (asset is AnimationClip clip && clip.name == clipName)
                    return clip;
            }
            return null;
        }

        private static string MakeSafeAssetName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Clip";
            var sb = new System.Text.StringBuilder(raw.Length);
            foreach (char c in raw)
                sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.ToString().Trim('_');
        }

        /// <summary>
        /// Создаёт производный AnimationClip с включённым loopTime.
        /// Исходные .anim/встроенные клипы часто имеют loopTime=false, из-за чего
        /// Animator доигрывал Idle/Walk/Run до конца и замирал на последнем кадре.
        /// </summary>
        private static AnimationClip CreateLoopingClip(string controllerName, int index, string stateName, string assetPath, string clipName)
        {
            AnimationClip original = LoadClip(assetPath, clipName);
            if (original == null) return null;
            if (original.isLooping) return original;

            string path = $"{AnimationsFolder}/{controllerName}_{index}_{MakeSafeAssetName(stateName)}_Loop.anim";
            var copy = new AnimationClip();
            copy.name = MakeSafeAssetName(controllerName + "_" + stateName + "_Loop");
            copy.frameRate = original.frameRate > 0f ? original.frameRate : 30f;
            copy.legacy = false;
            copy.wrapMode = WrapMode.Loop;

            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(original))
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(original, binding);
                if (curve != null)
                    AnimationUtility.SetEditorCurve(copy, binding, curve);
            }
            foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(original))
            {
                ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(original, binding);
                if (keys != null)
                    AnimationUtility.SetObjectReferenceCurve(copy, binding, keys);
            }

            AnimationEvent[] events = original.events;
            if (events != null && events.Length > 0)
                AnimationUtility.SetAnimationEvents(copy, events);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(original);
            settings.loopTime = true;
            settings.loopBlend = false;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            copy.wrapMode = WrapMode.Loop;

            AssetDatabase.CreateAsset(copy, path);
            EditorUtility.SetDirty(copy);
            return copy;
        }

        /// <summary>
        /// Создаёт зацикленный клип, проигранный в обратную сторону: используется
        /// для пячения/рывка назад у волка и кабана, у которых нет отдельных back-анимаций.
        /// </summary>
        private static AnimationClip CreateReversedLoopClip(string controllerName, string stateName, AnimationClip source)
        {
            if (source == null) return null;
            string path = $"{AnimationsFolder}/{controllerName}_{MakeSafeAssetName(stateName)}_Rev.anim";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            float length = Mathf.Max(0.01f, source.length);
            var copy = new AnimationClip();
            copy.name = MakeSafeAssetName(controllerName + "_" + stateName + "_Rev");
            copy.frameRate = source.frameRate > 0f ? source.frameRate : 30f;
            copy.legacy = false;
            copy.wrapMode = WrapMode.Loop;

            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(source))
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(source, binding);
                if (curve == null) continue;
                Keyframe[] keys = curve.keys;
                var reversed = new Keyframe[keys.Length];
                for (int i = 0; i < keys.Length; i++)
                {
                    Keyframe k = keys[keys.Length - 1 - i];
                    var nk = new Keyframe(
                        Mathf.Clamp(length - k.time, 0f, length),
                        k.value,
                        -k.outTangent,
                        -k.inTangent);
                    nk.inWeight = k.outWeight;
                    nk.outWeight = k.inWeight;
                    reversed[i] = nk;
                }
                AnimationUtility.SetEditorCurve(copy, binding, new AnimationCurve(reversed));
            }
            foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(source))
            {
                ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(source, binding);
                if (keys == null) continue;
                var reversed = new ObjectReferenceKeyframe[keys.Length];
                for (int i = 0; i < keys.Length; i++)
                {
                    ObjectReferenceKeyframe k = keys[keys.Length - 1 - i];
                    reversed[i] = new ObjectReferenceKeyframe
                    {
                        time = Mathf.Clamp(length - k.time, 0f, length),
                        value = k.value
                    };
                }
                AnimationUtility.SetObjectReferenceCurve(copy, binding, reversed);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(source);
            settings.loopTime = true;
            settings.loopBlend = false;
            settings.startTime = 0f;
            settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            copy.wrapMode = WrapMode.Loop;

            AssetDatabase.CreateAsset(copy, path);
            EditorUtility.SetDirty(copy);
            return copy;
        }

        [MenuItem("Tools/TestIsland/Ensure Evasion Animations")]
        public static void EnsureEvasionAnimations()
        {
            EnsureFolder(AnimalsRoot);
            EnsureFolder(ControllersFolder);
            EnsureFolder(AnimationsFolder);

            foreach (string id in new[] { "Wolf", "Boar" })
            {
                string controllerPath = $"{ControllersFolder}/Animal_{id}.controller";
                AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                if (controller == null) throw new InvalidOperationException($"[TestIslandAnimals] Не найден контроллер {controllerPath}");
                AnimatorStateMachine sm = controller.layers[0].stateMachine;
                BlendTree tree = sm.defaultState != null ? sm.defaultState.motion as BlendTree : null;
                if (tree == null || tree.children.Length < 3)
                    throw new InvalidOperationException($"[TestIslandAnimals] Нет Locomotion-дерева у {id}");
                AnimationClip walk = tree.children[1].motion as AnimationClip;
                AnimationClip run = tree.children[2].motion as AnimationClip;
                EnsureExtraState(sm, "WalkForward", walk);
                EnsureExtraState(sm, "RunForward", run);
                EnsureExtraState(sm, "BackWalk", CreateReversedLoopClip("Animal_" + id, "BackWalk", walk));
                EnsureExtraState(sm, "BackRun", CreateReversedLoopClip("Animal_" + id, "BackRun", run));
                EditorUtility.SetDirty(controller);
            }

            string bearPath = $"{ControllersFolder}/Animal_Bear.controller";
            AnimatorController bear = AssetDatabase.LoadAssetAtPath<AnimatorController>(bearPath);
            if (bear == null) throw new InvalidOperationException($"[TestIslandAnimals] Не найден контроллер {bearPath}");
            AnimatorStateMachine bearSm = bear.layers[0].stateMachine;
            EnsureExtraState(bearSm, "WalkForward", LoadClip(BearAnim + "Bear_WalkForward.fbx", "Bear_WalkForward"));
            EnsureExtraState(bearSm, "RunForward", LoadClip(BearAnim + "Bear_RunForward.fbx", "Bear_RunForward"));
            EnsureExtraState(bearSm, "WalkBackward", LoadClip(BearAnim + "Bear_WalkBackward.fbx", "Bear_WalkBackward"));
            EnsureExtraState(bearSm, "RunBackward", LoadClip(BearAnim + "Bear_RunBackward.fbx", "Bear_RunBackward"));
            EditorUtility.SetDirty(bear);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TestIslandAnimals] Состояния уклонений и бокового движения обновлены.");
        }

        private static void EnsureExtraState(AnimatorStateMachine sm, string stateName, AnimationClip clip)
        {
            if (clip == null) throw new InvalidOperationException($"[TestIslandAnimals] Нет клипа для состояния {stateName}");
            AnimatorState state = null;
            foreach (ChildAnimatorState cs in sm.states)
            {
                if (cs.state.name == stateName)
                {
                    state = cs.state;
                    break;
                }
            }
            if (state == null)
            {
                state = sm.AddState(stateName, new Vector3(1600f, 80f + sm.states.Length * 40f, 0f));
            }
            state.motion = clip;
            state.speed = 1f;
            state.writeDefaultValues = true;
            EditorUtility.SetDirty(state);
        }

        // Поза сложенных крыльев для сидения: крыло убрано назад вдоль бока и прижато к телу.
        private static readonly Vector3 BirdFoldWingDir = new Vector3(-0.15f, -0.25f, -0.95f);
        private static readonly Vector3 BirdFoldTipDir = new Vector3(-0.05f, -0.35f, -0.93f);
        private const float BirdFoldTwist = -60f;

        /// <summary>
        /// Создаёт зацикленный клип сидения птицы (сложенные крылья + лёгкие повороты
        /// головы, покачивание хвоста и редкая чистка крыла). В исходном FBX клипа
        /// сидения нет, поэтому поза собирается из кадра сложенного полёта.
        /// </summary>
        private static AnimationClip CreateBirdSitClip(ControllerDef def)
        {
            string fbxPath = AssetRoot + "/MaekoFlock/Starling/Starling.fbx";
            string sourcePrefabPath = AssetRoot + "/MaekoFlock/Starling/Starling.prefab";
            AnimationClip flyClip = LoadClip(fbxPath, "Starling Flock Bird_rig|Maeko_Fly");
            GameObject sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePrefabPath);
            if (flyClip == null || sourcePrefab == null)
                throw new InvalidOperationException("[TestIslandAnimals] Не удалось собрать клип сидения птицы");

            string path = AnimationsFolder + "/" + def.ControllerName + "_Sit_Loop.anim";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            GameObject temp = UnityEngine.Object.Instantiate(sourcePrefab);
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;
            Transform root = temp.transform;
            try
            {
                flyClip.SampleAnimation(temp, flyClip.length * 0.999f);

                Transform rig = null, wingL = null, wingR = null, tipL = null, tipR = null;
                foreach (Transform t in temp.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Starling Flock Bird_rig") rig = t;
                    else if (t.name == "Wing.L") wingL = t;
                    else if (t.name == "Wing.R") wingR = t;
                    else if (t.name == "WingTip.L") tipL = t;
                    else if (t.name == "WingTip.R") tipR = t;
                }
                if (rig == null || wingL == null || wingR == null || tipL == null || tipR == null)
                    throw new InvalidOperationException("[TestIslandAnimals] Не найдены кости крыльев птицы");

                Quaternion rootRot = root.rotation;
                Vector3 wl = BirdFoldWingDir.normalized;
                Vector3 tl = BirdFoldTipDir.normalized;
                Vector3 wr = new Vector3(-wl.x, wl.y, wl.z);
                Vector3 tr = new Vector3(-tl.x, tl.y, tl.z);

                wingL.rotation = Quaternion.FromToRotation(wingL.up, rootRot * wl) * wingL.rotation;
                wingL.rotation = Quaternion.AngleAxis(BirdFoldTwist, rootRot * wl) * wingL.rotation;
                tipL.rotation = Quaternion.FromToRotation(tipL.up, rootRot * tl) * tipL.rotation;
                wingR.rotation = Quaternion.FromToRotation(wingR.up, rootRot * wr) * wingR.rotation;
                wingR.rotation = Quaternion.AngleAxis(-BirdFoldTwist, rootRot * wr) * wingR.rotation;
                tipR.rotation = Quaternion.FromToRotation(tipR.up, rootRot * tr) * tipR.rotation;

                var bones = new List<Transform>();
                CollectBoneTransforms(rig, bones);
                string[] paths = new string[bones.Count];
                Quaternion[] baseRot = new Quaternion[bones.Count];
                for (int i = 0; i < bones.Count; i++)
                {
                    paths[i] = AnimationUtility.CalculateTransformPath(bones[i], root);
                    baseRot[i] = bones[i].localRotation;
                }

                const float duration = 4f;
                const int fps = 30;
                int keyCount = Mathf.RoundToInt(duration * fps) + 1;
                float w = 2f * Mathf.PI / duration;

                var clip = new AnimationClip();
                clip.name = def.ControllerName + "_Sit_Loop";
                clip.frameRate = fps;
                clip.legacy = false;
                clip.wrapMode = WrapMode.Loop;

                for (int bi = 0; bi < bones.Count; bi++)
                {
                    string boneName = bones[bi].name;
                    var cx = new AnimationCurve();
                    var cy = new AnimationCurve();
                    var cz = new AnimationCurve();
                    var cw = new AnimationCurve();
                    for (int k = 0; k < keyCount; k++)
                    {
                        float t = k / (float)fps;
                        Quaternion rot = baseRot[bi];
                        Quaternion delta = Quaternion.identity;
                        switch (boneName)
                        {
                            case "Body":
                                delta = Quaternion.Euler(
                                    1.2f * Mathf.Sin(2f * w * t + 0.5f),
                                    3.2f * Mathf.Sin(w * t + 0.9f),
                                    1.4f * Mathf.Sin(2f * w * t + 0.2f));
                                break;
                            case "Neck":
                                delta = Quaternion.Euler(
                                    2.5f * Mathf.Sin(2f * w * t + 0.3f) + 1.2f * Mathf.Sin(3f * w * t),
                                    6.0f * Mathf.Sin(w * t + 0.4f) + 1.5f * Mathf.Sin(3f * w * t + 1.1f),
                                    1.5f * Mathf.Sin(w * t + 0.8f));
                                break;
                            case "Head":
                                delta = Quaternion.Euler(
                                    4.5f * Mathf.Sin(2f * w * t + 0.9f) + 2.0f * Mathf.Sin(4f * w * t + 0.2f)
                                        + 3f * PeriodicBump(t, 3.1f, 0.18f, duration),
                                    11f * Mathf.Sin(w * t + 0.6f) + 4f * Mathf.Sin(3f * w * t + 0.4f),
                                    2.0f * Mathf.Sin(2f * w * t + 1.3f));
                                break;
                            case "Tail":
                                delta = Quaternion.Euler(
                                    4.5f * Mathf.Sin(w * t + 1.4f) + 2.5f * Mathf.Sin(3f * w * t + 0.3f)
                                        + 6f * PeriodicBump(t, 2.65f, 0.16f, duration),
                                    3f * Mathf.Sin(2f * w * t + 0.7f),
                                    1.5f * Mathf.Sin(2f * w * t));
                                break;
                            case "Wing.L":
                                delta = Quaternion.Euler(
                                    1.0f * Mathf.Sin(w * t + 0.4f),
                                    1.0f * Mathf.Sin(2f * w * t),
                                    1.8f * Mathf.Sin(w * t + 0.8f) + 4f * PeriodicBump(t, 2.2f, 0.3f, duration));
                                break;
                            case "Wing.R":
                                delta = Quaternion.Euler(
                                    1.0f * Mathf.Sin(w * t + 0.4f),
                                    -1.0f * Mathf.Sin(2f * w * t),
                                    -1.8f * Mathf.Sin(w * t + 0.8f) - 4f * PeriodicBump(t, 2.2f, 0.3f, duration));
                                break;
                            case "WingTip.L":
                                delta = Quaternion.Euler(
                                    1.2f * Mathf.Sin(w * t + 1.1f),
                                    1.5f * Mathf.Sin(2f * w * t + 0.5f) + 4f * PeriodicBump(t, 2.2f, 0.3f, duration),
                                    1.2f * Mathf.Sin(w * t + 0.3f));
                                break;
                            case "WingTip.R":
                                delta = Quaternion.Euler(
                                    1.2f * Mathf.Sin(w * t + 1.1f),
                                    -1.5f * Mathf.Sin(2f * w * t + 0.5f) - 4f * PeriodicBump(t, 2.2f, 0.3f, duration),
                                    -1.2f * Mathf.Sin(w * t + 0.3f));
                                break;
                        }
                        rot = rot * delta;
                        cx.AddKey(t, rot.x);
                        cy.AddKey(t, rot.y);
                        cz.AddKey(t, rot.z);
                        cw.AddKey(t, rot.w);
                    }
                    SmoothCurve(cx);
                    SmoothCurve(cy);
                    SmoothCurve(cz);
                    SmoothCurve(cw);
                    AnimationUtility.SetEditorCurve(clip,
                        new EditorCurveBinding { path = paths[bi], propertyName = "m_LocalRotation.x", type = typeof(Transform) }, cx);
                    AnimationUtility.SetEditorCurve(clip,
                        new EditorCurveBinding { path = paths[bi], propertyName = "m_LocalRotation.y", type = typeof(Transform) }, cy);
                    AnimationUtility.SetEditorCurve(clip,
                        new EditorCurveBinding { path = paths[bi], propertyName = "m_LocalRotation.z", type = typeof(Transform) }, cz);
                    AnimationUtility.SetEditorCurve(clip,
                        new EditorCurveBinding { path = paths[bi], propertyName = "m_LocalRotation.w", type = typeof(Transform) }, cw);
                }

                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                settings.loopBlend = false;
                settings.startTime = 0f;
                settings.stopTime = duration;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                clip.wrapMode = WrapMode.Loop;

                AssetDatabase.CreateAsset(clip, path);
                EditorUtility.SetDirty(clip);
                return clip;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        private static void CollectBoneTransforms(Transform t, List<Transform> list)
        {
            list.Add(t);
            for (int i = 0; i < t.childCount; i++)
                CollectBoneTransforms(t.GetChild(i), list);
        }

        private static float PeriodicBump(float t, float center, float halfWidth, float period)
        {
            float dt = Mathf.Repeat(t - center + period * 0.5f, period) - period * 0.5f;
            if (Mathf.Abs(dt) >= halfWidth) return 0f;
            return 0.5f + 0.5f * Mathf.Cos(Mathf.PI * dt / halfWidth);
        }

        private static void SmoothCurve(AnimationCurve curve)
        {
            for (int i = 0; i < curve.length; i++)
                curve.SmoothTangents(i, 0f);
        }

        private static AnimatorController BuildController(ControllerDef def)
        {
            string path = $"{ControllersFolder}/{def.ControllerName}.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);

            if (def.BirdController)
            {
                AnimatorStateMachine sm = controller.layers[0].stateMachine;
                var flyClip = CreateLoopingClip(def.ControllerName, 0, "Fly", def.Locomotion[0].AssetPath, def.Locomotion[0].ClipName);
                var glideClip = CreateLoopingClip(def.ControllerName, 1, "Glide", def.Extras[0].AssetPath, def.Extras[0].ClipName);
                var sitClip = CreateBirdSitClip(def);
                if (flyClip == null || glideClip == null || sitClip == null)
                    throw new InvalidOperationException($"[TestIslandAnimals] Не найдены клипы птицы {def.ControllerName}");

                AnimatorState fly = sm.AddState("Fly", new Vector3(300f, 100f, 0f));
                fly.motion = flyClip;
                fly.speed = 1f;
                AnimatorState glide = sm.AddState("Glide", new Vector3(300f, 230f, 0f));
                glide.motion = glideClip;
                glide.speed = 1f;
                AnimatorState sit = sm.AddState("Sit", new Vector3(300f, 360f, 0f));
                sit.motion = sitClip;
                sit.speed = 1f;
                sm.defaultState = fly;
                EditorUtility.SetDirty(fly);
                EditorUtility.SetDirty(glide);
                EditorUtility.SetDirty(sit);
            }
            else
            {
                controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
                AnimatorState locoState = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree);
                tree.blendType = BlendTreeType.Simple1D;
                tree.blendParameter = "Speed";
                tree.useAutomaticThresholds = false;
                var locomotionClips = new List<AnimationClip>();

                for (int i = 0; i < def.Locomotion.Count; i++)
                {
                    LocomotionClip lc = def.Locomotion[i];
                    string stateName = i == 0 ? "Idle" : (i == 1 ? (def.Locomotion.Count == 2 ? "Run" : "Walk") : "Run");
                    AnimationClip clip = CreateLoopingClip(def.ControllerName, i, stateName, lc.AssetPath, lc.ClipName);
                    if (clip == null)
                        throw new InvalidOperationException($"[TestIslandAnimals] Не найден клип {lc.ClipName} в {lc.AssetPath}");
                    locomotionClips.Add(clip);
                    tree.AddChild(clip, lc.Threshold);
                }
                tree.minThreshold = 0f;
                tree.maxThreshold = def.Locomotion.Count > 1
                    ? def.Locomotion[def.Locomotion.Count - 1].Threshold
                    : 1f;
                locoState.speed = 1f;
                locoState.writeDefaultValues = true;

                AnimatorStateMachine sm = controller.layers[0].stateMachine;
                for (int i = 0; i < def.Extras.Count; i++)
                {
                    ExtraClip ec = def.Extras[i];
                    AnimationClip clip;
                    if (ec.LocomotionIndex >= 0 && ec.LocomotionIndex < locomotionClips.Count)
                    {
                        clip = locomotionClips[ec.LocomotionIndex];
                        if (ec.Reverse)
                            clip = CreateReversedLoopClip(def.ControllerName, ec.StateName, clip);
                    }
                    else
                    {
                        clip = LoadClip(ec.AssetPath, ec.ClipName);
                    }
                    if (clip == null)
                        throw new InvalidOperationException($"[TestIslandAnimals] Не найден клип {ec.ClipName} в {ec.AssetPath}");
                    AnimatorState state = sm.AddState(ec.StateName, new Vector3(300f + (i % 4) * 220f, 80f + (i / 4) * 70f, 0f));
                    state.motion = clip;
                    state.speed = 1f;
                    state.writeDefaultValues = true;
                    EditorUtility.SetDirty(state);
                }
                sm.defaultState = locoState;
                EditorUtility.SetDirty(tree);
                EditorUtility.SetDirty(locoState);
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void RemoveBehaviours(GameObject go, string fullTypeName)
        {
            foreach (MonoBehaviour behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour != null && behaviour.GetType().FullName == fullTypeName)
                    UnityEngine.Object.DestroyImmediate(behaviour);
            }
        }

        private static GameObject BuildPrefab(SpeciesDef def, AnimatorController controller)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(def.SourcePrefab);
            if (source == null)
                throw new InvalidOperationException($"[TestIslandAnimals] Не найден исходный префаб {def.SourcePrefab}");

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(source);
            if (visual == null) throw new InvalidOperationException($"[TestIslandAnimals] Не удалось создать {def.SourcePrefab}");
            Vector3 sourceScale = source.transform.localScale;
            PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            visual.name = "Visual";
            visual.transform.position = Vector3.zero;
            visual.transform.rotation = Quaternion.identity;

            RemoveBehaviours(visual, "ithappy.Animals_FREE.MovePlayerInput");
            RemoveBehaviours(visual, "ithappy.Animals_FREE.CreatureMover");
            foreach (CharacterController cc in visual.GetComponentsInChildren<CharacterController>(true))
                UnityEngine.Object.DestroyImmediate(cc);
            foreach (Collider col in visual.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
            foreach (Rigidbody rb in visual.GetComponentsInChildren<Rigidbody>(true))
                UnityEngine.Object.DestroyImmediate(rb);

            Animator animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null) throw new InvalidOperationException($"[TestIslandAnimals] Нет Animator в {def.SourcePrefab}");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.updateMode = AnimatorUpdateMode.Normal;

            foreach (SkinnedMeshRenderer smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = false;
                smr.skinnedMotionVectors = false;
                smr.allowOcclusionWhenDynamic = true;
                if (def.Id == "Bear")
                {
                    var mats = smr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = _bearUrpMat;
                    smr.sharedMaterials = mats;
                }
                else if (def.Id == "Rabbit")
                {
                    var mats = smr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = smr.name.IndexOf("Eyes", StringComparison.OrdinalIgnoreCase) >= 0 ? _rabbitEyesUrpMat : _rabbitBodyUrpMat;
                    smr.sharedMaterials = mats;
                }
                else if (def.IsBird)
                {
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            var root = new GameObject(def.PrefabName);
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = sourceScale * def.VisualScale;

            if (def.IsBird)
            {
                root.layer = 0;
                var birdCollider = root.AddComponent<SphereCollider>();
                birdCollider.isTrigger = false;
                birdCollider.center = new Vector3(0f, 0.43f, 0f);
                birdCollider.radius = 0.27f;
                var bird = root.AddComponent<BirdFlight>();
                var so = new SerializedObject(bird);
                so.FindProperty("homeCenter").vector3Value = Vector3.zero;
                so.FindProperty("homeRadius").floatValue = def.RoamRadius;
                so.FindProperty("flySpeed").floatValue = 5.2f;
                so.FindProperty("perchWait").vector2Value = new Vector2(3f, 9f);
                so.FindProperty("minFlightDistance").floatValue = 5f;
                so.FindProperty("soarChance").floatValue = 0.65f;
                so.FindProperty("soarSpeed").floatValue = 7.5f;
                so.FindProperty("soarDuration").vector2Value = new Vector2(7f, 18f);
                so.FindProperty("soarAltitude").vector2Value = new Vector2(14f, 30f);
                so.FindProperty("turnRate").floatValue = 85f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                root.layer = 7;
                Bounds bounds = ComputeRendererBounds(visual);
                AddAnimalBodyCollider(root, def, bounds);

                var health = root.AddComponent<AnimalHealth>();
                var hso = new SerializedObject(health);
                hso.FindProperty("maxHealth").floatValue = def.MaxHealth;
                hso.FindProperty("corpseDespawnDelay").floatValue = 2f;
                hso.FindProperty("corpseDespawnDistance").floatValue = 35f;
                hso.ApplyModifiedPropertiesWithoutUndo();

                var agent = root.AddComponent<NavMeshAgent>();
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

                var wanderer = root.AddComponent<AnimalWanderer>();
                var wso = new SerializedObject(wanderer);
                wso.FindProperty("species").enumValueIndex = (int)def.SpeciesEnum;
                wso.FindProperty("displayName").stringValue = def.DisplayName;
                wso.FindProperty("roamCenter").vector3Value = Vector3.zero;
                wso.FindProperty("roamRadius").floatValue = def.RoamRadius;
                wso.FindProperty("innerRadius").floatValue = def.InnerRadius;
                wso.FindProperty("navAreaIndex").intValue = VillageArea;
                wso.FindProperty("targetSampleRadius").floatValue = def.TargetSampleRadius;
                wso.FindProperty("walkSpeed").floatValue = def.WalkSpeed;
                wso.FindProperty("runSpeed").floatValue = def.RunSpeed;
                wso.FindProperty("runChance").floatValue = def.RunChance;
                wso.FindProperty("idleDuration").vector2Value = def.IdleDuration;
                wso.FindProperty("retryIdleDuration").vector2Value = new Vector2(0.4f, 1f);
                wso.FindProperty("speedBlendRate").floatValue = def.SpeedBlendRate;
                wso.FindProperty("attackDamage").floatValue = def.AttackDamage;
                wso.FindProperty("attackRange").floatValue = def.AttackRange;
                wso.FindProperty("attackCooldown").floatValue = def.AttackCooldown;
                wso.FindProperty("attackWindup").floatValue = def.AttackWindup;
                wso.FindProperty("attackRecover").floatValue = def.AttackRecover;
                wso.FindProperty("senseRange").floatValue = def.SenseRange;
                wso.FindProperty("corpseLift").floatValue = def.MaxHealth > 0f ? bounds.extents.x * 0.88f + 0.02f : 0.15f;
                wso.ApplyModifiedPropertiesWithoutUndo();
            }

            string prefabPath = $"{PrefabsFolder}/{def.PrefabName}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null)
                throw new InvalidOperationException($"[TestIslandAnimals] Не удалось сохранить префаб {prefabPath}");
            return prefab;
        }

        /// <summary>
        /// Подбирает коллайдер по силуэту животного: вытянутая горизонтальная капсула вдоль корпуса
        /// для четвероногих и сфера для компактной курицы.
        /// </summary>
        private static void AddAnimalBodyCollider(GameObject root, SpeciesDef def, Bounds bounds)
        {
            if (def.SpeciesEnum == AnimalSpecies.Chicken)
            {
                var sphere = root.AddComponent<SphereCollider>();
                sphere.isTrigger = false;
                sphere.center = bounds.center;
                sphere.radius = Mathf.Max(0.08f, Mathf.Max(bounds.size.x, bounds.size.z) * 0.42f);
                return;
            }

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.isTrigger = false;
            capsule.direction = 2; // вдоль продольной оси тела (Z)
            float radius = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.y * 0.7f) * 0.5f, 0.05f, 1.2f);
            capsule.radius = radius;
            capsule.height = Mathf.Max(bounds.size.z, radius * 2f + 0.01f);
            capsule.center = bounds.center;
        }

        private static Bounds ComputeRendererBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = default;
            bool has = false;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                if (!has)
                {
                    bounds = r.bounds;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            if (!has) bounds = new Bounds(Vector3.zero, new Vector3(0.4f, 0.5f, 0.6f));
            return bounds;
        }

        // =====================================================================
        // Scene
        // =====================================================================

        private static void SetupScene(Dictionary<string, GameObject> prefabs)
        {
            GameObject oldRoot = GameObject.Find(SceneRootName);
            if (oldRoot != null)
                UnityEngine.Object.DestroyImmediate(oldRoot);

            var root = new GameObject(SceneRootName);
            var world = root.AddComponent<AnimalWorld>();
            var wso = new SerializedObject(world);
            wso.FindProperty("simulationRadius").floatValue = 90f;
            wso.FindProperty("birdSimulationRadius").floatValue = 115f;
            wso.FindProperty("lodCheckInterval").floatValue = 0.45f;
            wso.FindProperty("packThinkInterval").floatValue = 0.5f;
            wso.ApplyModifiedPropertiesWithoutUndo();

            Transform anchorsRoot = CreateChild(root.transform, "Anchors").transform;
            Transform zonesRoot = CreateChild(root.transform, "Zones").transform;

            Transform villageAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_Village", 472f, 247f);
            Transform forestAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_Forest", 120f, 225f);
            Transform healerHillsAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_HealerHills", 232f, 246f);
            Transform hillsAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_Hills", 110f, 400f);
            Transform startAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_StartDescent", 100f, 140f);
            Transform southAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_SouthHills", 480f, 175f);
            Transform fieldsAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_Fields", 470f, 370f);
            Transform forestNorthAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_ForestNorth", 130f, 305f);
            Transform centralAnchor = CreateAnchor(anchorsRoot, "ZoneAnchor_Center", 258f, 202f);

            CreateNavZone(zonesRoot, "NavMeshZone_AnimalVillage", villageAnchor, 110f, 2.5f, VillageArea);
            CreateNavZone(zonesRoot, "NavMeshZone_AnimalForest", forestAnchor, 120f, 2.5f, ForestArea);
            CreateNavZone(zonesRoot, "NavMeshZone_AnimalHealerHills", healerHillsAnchor, 120f, 2.5f, ForestArea);
            CreateNavZone(zonesRoot, "NavMeshZone_AnimalHills", hillsAnchor, 120f, 2.5f, HillsArea);
            CreateNavZone(zonesRoot, "NavMeshZone_AnimalStartDescent", startAnchor, 120f, 2.5f, StartDescentArea);
            CreateNavZone(zonesRoot, "NavMeshZone_AnimalSouthHills", southAnchor, 120f, 2.5f, SouthHillsArea);
            CreateNavZone(zonesRoot, "NavMeshZone_AnimalFields", fieldsAnchor, 120f, 2.5f, FieldsArea);
            CreateNavZone(zonesRoot, "NavMeshZone_AnimalForestNorth", forestNorthAnchor, 120f, 2.5f, ForestArea);
            CreateNavZone(zonesRoot, "NavMeshZone_AnimalCenter", centralAnchor, 120f, 2.5f, CentralArea);

            var groups = new Dictionary<string, Transform>();
            foreach (Placement p in Placements)
            {
                if (!groups.ContainsKey(p.Group))
                    groups[p.Group] = CreateChild(root.transform, p.Group).transform;
            }

            int placed = 0;
            foreach (Placement p in Placements)
            {
                if (!prefabs.TryGetValue(p.SpeciesId, out GameObject prefab))
                    throw new InvalidOperationException($"[TestIslandAnimals] Нет префаба для {p.SpeciesId}");
                PlaceAnimal(prefab, groups[p.Group], p);
                placed++;
            }

            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[TestIslandAnimals] Расставлено объектов: {placed}");
        }

        private static Transform CreateAnchor(Transform parent, string name, float x, float z)
        {
            GameObject go = CreateChild(parent, name);
            go.transform.position = OnGround(x, z);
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

            if (p.IsBird)
            {
                Transform visual = animal.transform.Find("Visual");
                if (visual != null) visual.localScale = Vector3.one * p.Scale;
                var smr = animal.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null && _birdMaterials != null && _birdMaterials.Length > 0)
                    smr.sharedMaterial = _birdMaterials[p.Variant % _birdMaterials.Length];

                animal.transform.position = OnGround(p.Position.x, p.Position.y);
                animal.transform.rotation = Quaternion.Euler(0f, p.Yaw, 0f);
                var bird = animal.GetComponent<BirdFlight>();
                var so = new SerializedObject(bird);
                so.FindProperty("homeCenter").vector3Value = OnGround(p.Center.x, p.Center.y);
                so.FindProperty("homeRadius").floatValue = p.Radius;
                so.ApplyModifiedPropertiesWithoutUndo();
                return;
            }

            animal.transform.position = OnGround(p.Position.x, p.Position.y);
            animal.transform.rotation = Quaternion.Euler(0f, p.Yaw, 0f);

            NavMeshAgent agent = animal.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                agent.enabled = false;
                agent.avoidancePriority = Mathf.Clamp(p.Priority, 0, 99);
            }

            AnimalWanderer wanderer = animal.GetComponent<AnimalWanderer>();
            var wso = new SerializedObject(wanderer);
            wso.FindProperty("roamCenter").vector3Value = OnGround(p.Center.x, p.Center.y);
            wso.FindProperty("roamRadius").floatValue = p.Radius;
            wso.FindProperty("navAreaIndex").intValue = p.Area;
            wso.ApplyModifiedPropertiesWithoutUndo();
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
