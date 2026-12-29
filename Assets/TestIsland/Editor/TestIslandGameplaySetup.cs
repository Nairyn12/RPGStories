using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.RPG;
using Game.TestIsland;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.TestIsland.EditorTools
{
    /// <summary>
    /// Создаёт и настраивает контент TestIsland по docs/TestIsland_Dialogues_and_Quests_Spec.md:
    /// предметы, квесты, InkDialogueSO, интерактивные объекты сцены, NPC-диалоги и компоненты мира.
    /// </summary>
    public static class TestIslandGameplaySetup
    {
        private const string ScenePath = "Assets/Scenes/TestIsland_Terrain.unity";
        private const string ResourcesItems = "Assets/Resources/Items";
        private const string QuestsFolder = "Assets/Scripts/RPG/Quests";
        private const string GameplayFolder = "Assets/TestIsland/Gameplay";
        private const string DialoguesFolder = GameplayFolder + "/Dialogues";
        private const string InkPath = GameplayFolder + "/Ink/test_island.ink";
        private const string MaterialsFolder = "Assets/TestIsland/Materials/Gameplay";
        private const string CatalogOldPath = QuestsFolder + "/QuestCatalog.asset";
        private const string CatalogTestIslandPath = QuestsFolder + "/QuestCatalog_TestIsland.asset";

        private static readonly StringBuilder Log = new();
        private static Terrain _terrain;
        private static readonly Dictionary<string, Material> Materials = new();

        [MenuItem("Tools/TestIsland/2. Setup TestIsland Gameplay Content")]
        public static void SetupAllMenu()
        {
            string summary = BuildAll();
            Debug.Log("[TestIslandGameplay] " + summary);
        }

        public static string BuildAll()
        {
            Log.Clear();
            Materials.Clear();
            EnsureFolderTree();

            var items = SetupItems();
            var quests = SetupQuests();
            var dialogues = SetupDialogueAssets();
            SetupScene(items, quests, dialogues);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Log.AppendLine("Готово: контент TestIsland создан и сохранён.");
            return Log.ToString();
        }

        private static void EnsureFolderTree()
        {
            EnsureFolder(GameplayFolder);
            EnsureFolder(DialoguesFolder);
            EnsureFolder(MaterialsFolder);
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = System.IO.Path.GetDirectoryName(assetFolder).Replace('\\', '/');
            string name = System.IO.Path.GetFileName(assetFolder);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        // ============================================================
        // Items
        // ============================================================

        private static Dictionary<string, ItemDataSO> SetupItems()
        {
            var result = new Dictionary<string, ItemDataSO>(StringComparer.OrdinalIgnoreCase);

            var scrollDeath = AssetDatabase.LoadAssetAtPath<ItemDataSO>(ResourcesItems + "/Scroll_Death.asset");
            if (scrollDeath != null)
            {
                scrollDeath.Description = "Дар Ушконга. Именной свиток: в нём вписано имя Гниды. Убьёт его — и только его";
                EditorUtility.SetDirty(scrollDeath);
            }

            result["gnida_note"] = EnsureMiscItem(
                "Misc_Item_GnidaNote", "gnida_note", "Записка Гниды",
                "«В день Разделения я увидел сон. Голос сказал мне: знахарь убил Паскуду. Я шёл через моря и острова, чтобы отомстить. Теперь я знаю, куда идти.\nПаскуда, я иду. Я не бросил тебя.\nЕсли я не вернусь — значит, голос не солгал»",
                ItemType.Quest, 1, 5, 1);
            result["gnida_axe"] = EnsureMiscItem(
                "Misc_Item_GnidaAxe", "gnida_axe", "Топорик Гниды",
                "Старый топорик Гниды. Пахнет дымом и дорогой.",
                ItemType.Misc, 1, 15, 1);
            result["gnida_jacket"] = EnsureMiscItem(
                "Armor_Item_GnidaJacket", "gnida_jacket", "Кожанка Гниды",
                "Запасная кожанка Гниды. Отдельная вещь, не кожанка Паскуды.",
                ItemType.Misc, 1, 15, 1);
            result["ancient_note"] = EnsureMiscItem(
                "Misc_Item_AncientNote", "ancient_note", "Древняя записка с болота",
                "«Здесь были тучные земли, пока Ушконг не пришёл и не высосал из них силу. Там, где он прошёл, осталась только трясина.\nОн даёт силу лекарям — но забирает жизнь у земли. Люди молятся Ушконгу о защите, но забыли, что это он превратил их сады в болото.\nСвященная Роща цветёт только потому, что рядом гниёт земля»",
                ItemType.Quest, 1, 0, 1);
            result["sheep_legs"] = EnsureMiscItem(
                "Quest_Item_SheepLegs", "sheep_legs", "Ноги овцы",
                "Отрезанные задние ноги овцы из мешка в лагере у врат. Улика, которую можно подбросить Охотнику 2.",
                ItemType.Quest, 1, 2, 1);

            var all = Resources.LoadAll<ItemDataSO>("Items");
            foreach (var item in all)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.ItemId)) continue;
                result[item.ItemId] = item;
            }
            return result;
        }

        private static MiscItemSO EnsureMiscItem(string fileName, string id, string displayName, string description,
            ItemType type, int maxStack, int basePrice, int pickpocketDifficulty)
        {
            string path = ResourcesItems + "/" + fileName + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<MiscItemSO>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<MiscItemSO>();
                AssetDatabase.CreateAsset(item, path);
            }
            item.ItemId = id;
            item.ItemName = displayName;
            item.Description = description;
            item.Type = type;
            item.MaxStack = Mathf.Max(1, maxStack);
            item.BasePrice = basePrice;
            item.IsUnique = false;
            item.CanBeInHotbar = false;
            item.EquipSlot = EquipmentType.None;
            item.PickpocketDifficulty = Mathf.Clamp(pickpocketDifficulty, 1, 5);
            EditorUtility.SetDirty(item);
            return item;
        }

        // ============================================================
        // Quests
        // ============================================================

        private static Dictionary<string, QuestDataSO> SetupQuests()
        {
            var result = new Dictionary<string, QuestDataSO>(StringComparer.OrdinalIgnoreCase);

            // main_help_child — новый квест, активен со старта сцены.
            var helpChild = EnsureQuest(QuestsFolder + "/Quest_Main_HelpChild.asset");
            helpChild.QuestId = "main_help_child";
            helpChild.Title = "Помочь больному ребёнку";
            helpChild.Description = "Служитель Ордена Темиоса прибыл на Тестовый остров. В деревне болен ребёнок — нужно найти способ его вылечить.";
            helpChild.Type = QuestType.Main;
            helpChild.QuestGiver = "Орден Темиоса";
            helpChild.DefaultOutcomeId = "child_healed";
            helpChild.AutoCompleteOnFinalStage = true;
            helpChild.Prerequisites = new List<QuestDataSO>();
            helpChild.Objectives = new List<QuestObjective>();
            helpChild.Stages = new List<QuestStage>
            {
                NewStage("find_cure", "Помочь больному ребёнку",
                    "Служитель Ордена Темиоса прибыл на Тестовый остров. В деревне болен ребёнок — нужно найти способ его вылечить.",
                    NewObjective(ObjectiveType.Custom, "child_healed", "", "Помочь больному ребёнку"))
            };
            helpChild.Rewards = new List<QuestReward>();
            helpChild.Outcomes = new List<QuestOutcomeDefinition>
            {
                NewOutcome("child_healed", "Ребёнок вылечен", "Знахарь вылечил мальчика.")
            };
            helpChild.RewardXp = 0;
            helpChild.RewardItem = null;
            helpChild.RewardItemAmount = 1;
            EditorUtility.SetDirty(helpChild);
            result["main_help_child"] = helpChild;

            // main_find_healer
            var findHealer = AssetDatabase.LoadAssetAtPath<QuestDataSO>(QuestsFolder + "/Quest_Main_FindHealer.asset");
            if (findHealer == null) findHealer = EnsureQuest(QuestsFolder + "/Quest_Main_FindHealer.asset");
            findHealer.QuestId = "main_find_healer";
            findHealer.Title = "Найти знахаря";
            findHealer.Description = "Староста рассказал, что Знахарь пропал. Нужно найти его в Священной Роще, вернуть в деревню и вылечить больного ребёнка.";
            findHealer.Type = QuestType.Main;
            findHealer.QuestGiver = "Староста";
            findHealer.DefaultOutcomeId = "healer_saved";
            findHealer.AutoCompleteOnFinalStage = false;
            findHealer.Prerequisites = new List<QuestDataSO>();
            findHealer.Objectives = new List<QuestObjective>();
            findHealer.Stages = new List<QuestStage>
            {
                NewStage("find_healer", "Найти знахаря",
                    "Староста рассказал, что Знахарь пропал пару дней назад. Нужно найти его: следы ведут в Священную Рощу, но пути перекрывают врата, скалы и болото.",
                    NewObjective(ObjectiveType.Custom, "healer_found", "", "Найти знахаря")),
                NewStage("return_healer", "Вернуть знахаря",
                    "Знахарь нашёлся у Идола. Его нужно убедить вернуться в деревню — или найти другой способ помочь ребёнку.",
                    NewObjective(ObjectiveType.Custom, "healer_returned", "", "Вернуть знахаря")),
                NewStage("heal_child", "Вылечить ребёнка",
                    "Знахарь вернулся. Осталось довести дело до конца и вылечить мальчика.",
                    NewObjective(ObjectiveType.Custom, "child_healed", "", "Вылечить ребёнка")),
                NewStage("report_elder", "Поговорить со старостой",
                    "Ребёнок поправляется. Староста ждёт отчёта и хочет отблагодарить служителя.",
                    NewObjective(ObjectiveType.Custom, "elder_final_talk", "", "Поговорить со старостой"))
            };
            findHealer.Rewards = new List<QuestReward>
            {
                NewReward(QuestRewardType.Xp, 100, "", "", "healer_killed")
            };
            findHealer.Outcomes = new List<QuestOutcomeDefinition>
            {
                NewOutcome("healer_saved", "Знахарь спасён", "Знахарь вернулся в деревню и вылечил ребёнка."),
                NewOutcome("gnida_side", "Путь Гниды", "Знахарь убит. Гнида пришёл в себя и раскаялся в содеянном.")
            };
            findHealer.RewardXp = 0;
            findHealer.RewardItem = null;
            findHealer.RewardItemAmount = 1;
            EditorUtility.SetDirty(findHealer);
            result["main_find_healer"] = findHealer;

            // side_hunting_knife
            var huntingKnife = AssetDatabase.LoadAssetAtPath<QuestDataSO>(QuestsFolder + "/Quest_Side_HuntingKnife.asset");
            if (huntingKnife == null) huntingKnife = EnsureQuest(QuestsFolder + "/Quest_Side_HuntingKnife.asset");
            huntingKnife.QuestId = "side_hunting_knife";
            huntingKnife.Title = "Охотничий нож";
            huntingKnife.Description = "Охотник 1 потерял хороший нож на болоте. Он просит найти его и обещает подсказать кое-что о скалах.";
            huntingKnife.Type = QuestType.Side;
            huntingKnife.QuestGiver = "Охотник 1";
            huntingKnife.DefaultOutcomeId = "completed";
            huntingKnife.AutoCompleteOnFinalStage = false;
            huntingKnife.Prerequisites = new List<QuestDataSO>();
            huntingKnife.Objectives = new List<QuestObjective>();
            huntingKnife.Stages = new List<QuestStage>
            {
                NewStage("find_knife", "Найти охотничий нож",
                    "Охотник 1 потерял хороший нож на болоте. Он просит найти его и обещает подсказать кое-что о скалах.",
                    NewObjective(ObjectiveType.CollectItem, "hunting_knife", "", "Найти охотничий нож"))
            };
            huntingKnife.Rewards = new List<QuestReward> { NewReward(QuestRewardType.Xp, 50) };
            huntingKnife.Outcomes = new List<QuestOutcomeDefinition>
            {
                NewOutcome("completed", "Нож возвращён", "Охотник 1 получил свой нож обратно."),
                NewOutcome("failed", "Нож не возвращён", "Охотник 1 не получил свой нож обратно.")
            };
            huntingKnife.RewardXp = 0;
            huntingKnife.RewardItem = null;
            huntingKnife.RewardItemAmount = 1;
            EditorUtility.SetDirty(huntingKnife);
            result["side_hunting_knife"] = huntingKnife;

            // side_herbs_trader
            var herbsTrader = AssetDatabase.LoadAssetAtPath<QuestDataSO>(QuestsFolder + "/Quest_Side_HerbsTrader.asset");
            if (herbsTrader == null) herbsTrader = EnsureQuest(QuestsFolder + "/Quest_Side_HerbsTrader.asset");
            herbsTrader.QuestId = "side_herbs_trader";
            herbsTrader.Title = "Трава для торговца";
            herbsTrader.Description = "Торговец просит принести редкую траву из Священной Рощи. За неё он предлагает на выбор лук, меч или свиток заморозки.";
            herbsTrader.Type = QuestType.Side;
            herbsTrader.QuestGiver = "Торговец";
            herbsTrader.DefaultOutcomeId = "completed";
            herbsTrader.AutoCompleteOnFinalStage = false;
            herbsTrader.Prerequisites = new List<QuestDataSO>();
            herbsTrader.Objectives = new List<QuestObjective>();
            herbsTrader.Stages = new List<QuestStage>
            {
                NewStage("find_herb", "Найти траву в Священной Роще",
                    "Торговец просит принести редкую траву из Священной Рощи. За неё он предлагает на выбор лук, меч или свиток заморозки.",
                    NewObjective(ObjectiveType.CollectItem, "grove_herb", "", "Найти траву в Священной Роще"))
            };
            herbsTrader.Rewards = new List<QuestReward> { NewReward(QuestRewardType.Xp, 50) };
            herbsTrader.Outcomes = new List<QuestOutcomeDefinition>
            {
                NewOutcome("completed", "Трава продана", "Торговец получил траву и выдал обещанную награду.")
            };
            herbsTrader.RewardXp = 0;
            herbsTrader.RewardItem = null;
            herbsTrader.RewardItemAmount = 1;
            EditorUtility.SetDirty(herbsTrader);
            result["side_herbs_trader"] = herbsTrader;

            // side_sheep_case
            var sheepCase = AssetDatabase.LoadAssetAtPath<QuestDataSO>(QuestsFolder + "/Quest_Side_SheepCase.asset");
            if (sheepCase == null) sheepCase = EnsureQuest(QuestsFolder + "/Quest_Side_SheepCase.asset");
            sheepCase.QuestId = "side_sheep_case";
            sheepCase.Title = "Дело об убитой овце";
            sheepCase.Description = "Крестьянин подозревает Охотника 2. Нужно осмотреть загон и найти следы, которые укажут на виновного.";
            sheepCase.Type = QuestType.Side;
            sheepCase.QuestGiver = "Крестьянин";
            sheepCase.DefaultOutcomeId = "completed";
            sheepCase.AutoCompleteOnFinalStage = false;
            sheepCase.Prerequisites = new List<QuestDataSO>();
            sheepCase.Objectives = new List<QuestObjective>();
            sheepCase.Stages = new List<QuestStage>
            {
                NewStage("investigate", "Разобраться, кто убил овцу",
                    "Крестьянин подозревает Охотника 2. Нужно осмотреть загон и найти следы, которые укажут на виновного.",
                    NewObjective(ObjectiveType.Interact, "sheep_carcass", "", "Осмотреть загон"),
                    NewObjective(ObjectiveType.Interact, "gnida_camp_bag", "", "Обыскать вещи в лагере"))
            };
            sheepCase.Rewards = new List<QuestReward>
            {
                NewReward(QuestRewardType.Xp, 50),
                NewReward(QuestRewardType.Reputation, 5, "village")
            };
            sheepCase.Outcomes = new List<QuestOutcomeDefinition>
            {
                NewOutcome("completed", "Подозрение снято", "Улики собраны. Дело об убитой овце закрыто.")
            };
            sheepCase.RewardXp = 0;
            sheepCase.RewardItem = null;
            sheepCase.RewardItemAmount = 1;
            EditorUtility.SetDirty(sheepCase);
            result["side_sheep_case"] = sheepCase;

            // side_wolf_hunt
            var wolfHunt = AssetDatabase.LoadAssetAtPath<QuestDataSO>(QuestsFolder + "/Quest_Side_WolfHunt.asset");
            if (wolfHunt == null) wolfHunt = EnsureQuest(QuestsFolder + "/Quest_Side_WolfHunt.asset");
            wolfHunt.QuestId = "side_wolf_hunt";
            wolfHunt.Title = "Охотники и волки";
            wolfHunt.Description = "Охотники согласились идти на волков. Исход охоты зависит от того, кто пошёл и как сражался.";
            wolfHunt.Type = QuestType.Side;
            wolfHunt.QuestGiver = "Охотники";
            wolfHunt.DefaultOutcomeId = "completed";
            wolfHunt.AutoCompleteOnFinalStage = true;
            wolfHunt.Prerequisites = new List<QuestDataSO> { huntingKnife, sheepCase };
            wolfHunt.Objectives = new List<QuestObjective>();
            wolfHunt.Stages = new List<QuestStage>
            {
                NewStage("resolve_hunt", "Разобраться с волками в Глухом лесу",
                    "Охотники согласились идти на волков. Исход охоты зависит от того, кто пошёл и как сражался.",
                    NewObjective(ObjectiveType.Custom, "wolf_hunt_resolved", "", "Разобраться с волками в Глухом лесу"))
            };
            wolfHunt.Rewards = new List<QuestReward>
            {
                NewReward(QuestRewardType.Xp, 75),
                NewReward(QuestRewardType.Reputation, 5, "village")
            };
            wolfHunt.Outcomes = new List<QuestOutcomeDefinition>
            {
                NewOutcome("completed", "Волки повержены", "Волки в Глухом лесу перебиты.")
            };
            wolfHunt.RewardXp = 0;
            wolfHunt.RewardItem = null;
            wolfHunt.RewardItemAmount = 1;
            EditorUtility.SetDirty(wolfHunt);
            result["side_wolf_hunt"] = wolfHunt;

            // Старый общий каталог (используется валидаторами) — гарантируем наличие main_help_child.
            var oldCatalog = AssetDatabase.LoadAssetAtPath<QuestCatalogSO>(CatalogOldPath);
            if (oldCatalog != null)
            {
                var oldList = oldCatalog.Quests.Where(q => q != null).ToList();
                if (!oldList.Contains(helpChild)) oldList.Insert(0, helpChild);
                SetCatalogQuests(oldCatalog, oldList);
                EditorUtility.SetDirty(oldCatalog);
            }

            // Отдельный каталог TestIsland: только шесть квестов спеки.
            var testCatalog = AssetDatabase.LoadAssetAtPath<QuestCatalogSO>(CatalogTestIslandPath);
            if (testCatalog == null)
            {
                testCatalog = ScriptableObject.CreateInstance<QuestCatalogSO>();
                testCatalog.name = "QuestCatalog_TestIsland";
                AssetDatabase.CreateAsset(testCatalog, CatalogTestIslandPath);
            }
            SetCatalogQuests(testCatalog, new List<QuestDataSO>
            {
                helpChild, findHealer, huntingKnife, herbsTrader, sheepCase, wolfHunt
            });
            EditorUtility.SetDirty(testCatalog);
            return result;
        }

        private static QuestDataSO EnsureQuest(string path)
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestDataSO>(path);
            if (quest == null)
            {
                quest = ScriptableObject.CreateInstance<QuestDataSO>();
                quest.name = System.IO.Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(quest, path);
            }
            return quest;
        }

        private static void SetCatalogQuests(QuestCatalogSO catalog, List<QuestDataSO> quests)
        {
            if (catalog == null) return;
            var so = new SerializedObject(catalog);
            var prop = so.FindProperty("quests");
            if (prop == null)
            {
                Debug.LogWarning("[TestIslandGameplay] QuestCatalogSO: не найдено поле quests.");
                return;
            }
            prop.arraySize = quests.Count;
            for (int i = 0; i < quests.Count; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = quests[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            catalog.RebuildCache();
        }

        private static QuestStage NewStage(string id, string title, string description, params QuestObjective[] objectives)
        {
            return new QuestStage
            {
                StageId = id,
                Title = title,
                Description = description,
                Objectives = new List<QuestObjective>(objectives ?? Array.Empty<QuestObjective>())
            };
        }

        private static QuestObjective NewObjective(ObjectiveType type, string targetId, string topicId, string displayText, int amount = 1)
        {
            return new QuestObjective
            {
                Type = type,
                TargetId = targetId ?? string.Empty,
                TopicId = topicId ?? string.Empty,
                DisplayText = displayText ?? string.Empty,
                RequiredAmount = Mathf.Max(1, amount)
            };
        }

        private static QuestReward NewReward(QuestRewardType type, int amount, string targetId = "", string requiredFlag = "", string forbiddenFlag = "")
        {
            return new QuestReward
            {
                Type = type,
                Item = null,
                TargetId = targetId ?? string.Empty,
                Amount = amount,
                RequiredFlag = requiredFlag ?? string.Empty,
                ForbiddenFlag = forbiddenFlag ?? string.Empty
            };
        }

        private static QuestOutcomeDefinition NewOutcome(string id, string title, string description)
        {
            return new QuestOutcomeDefinition
            {
                OutcomeId = id,
                Title = title,
                Description = description
            };
        }

        // ============================================================
        // InkDialogueSO assets
        // ============================================================

        private static Dictionary<string, InkDialogueSO> SetupDialogueAssets()
        {
            var result = new Dictionary<string, InkDialogueSO>(StringComparer.OrdinalIgnoreCase);
            var inkFile = AssetDatabase.LoadAssetAtPath<Ink.UnityIntegration.InkFile>(InkPath);
            if (inkFile == null || !inkFile.isCompiled)
            {
                Debug.LogError("[TestIslandGameplay] Ink-файл не скомпилирован: " + InkPath);
            }

            var definitions = new (string npcId, string npcName, string startKnot, string assetName)[]
            {
                ("elder", "Староста", "elder_start", "InkDialogue_TestIsland_Elder"),
                ("healer", "Знахарь", "healer_start", "InkDialogue_TestIsland_Healer"),
                ("gnida", "Гнида", "gnida_start", "InkDialogue_TestIsland_Gnida"),
                ("trader", "Торговец", "trader_start", "InkDialogue_TestIsland_Trader"),
                ("hunter1", "Охотник 1", "hunter1_start", "InkDialogue_TestIsland_Hunter1"),
                ("hunter2", "Охотник 2", "hunter2_start", "InkDialogue_TestIsland_Hunter2"),
                ("peasant", "Крестьянин", "peasant_start", "InkDialogue_TestIsland_Peasant"),
                ("hunterwife1", "Жена Охотника 1", "hunterwife1_start", "InkDialogue_TestIsland_HunterWife1"),
                ("hunterwife2", "Жена Охотника 2", "hunterwife2_start", "InkDialogue_TestIsland_HunterWife2"),
                ("elderwife", "Жена Старосты", "elderwife_start", "InkDialogue_TestIsland_ElderWife"),
                ("peasantwife", "Жена Крестьянина", "peasantwife_start", "InkDialogue_TestIsland_PeasantWife")
            };

            foreach (var def in definitions)
            {
                string path = DialoguesFolder + "/" + def.assetName + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<InkDialogueSO>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<InkDialogueSO>();
                    asset.name = def.assetName;
                    AssetDatabase.CreateAsset(asset, path);
                }
                asset.DialogueId = def.npcId;
                asset.NpcId = def.npcId;
                asset.NpcName = def.npcName;
                asset.StoryFile = inkFile;
                asset.StartKnot = def.startKnot;
                EditorUtility.SetDirty(asset);
                result[def.npcId] = asset;
            }

            return result;
        }

        // ============================================================
        // Scene
        // ============================================================

        private static void SetupScene(Dictionary<string, ItemDataSO> items, Dictionary<string, QuestDataSO> quests,
            Dictionary<string, InkDialogueSO> dialogues)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            SceneManager.SetActiveScene(scene);

            _terrain = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).FirstOrDefault(t => t.gameObject.scene == scene);
            if (_terrain == null)
            {
                Debug.LogError("[TestIslandGameplay] В сцене нет Terrain.");
                return;
            }

            var faction = AssetDatabase.LoadAssetAtPath<FactionDataSO>("Assets/Resources/Factions/Faction_Village.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<QuestCatalogSO>(CatalogTestIslandPath);
            var smokeItem = items.ContainsKey("heal_potion") ? items["heal_potion"]
                : AssetDatabase.LoadAssetAtPath<ItemDataSO>(ResourcesItems + "/Consumable_Item_HealPotion.asset");
            var goldItem = items.ContainsKey("gold") ? items["gold"]
                : AssetDatabase.LoadAssetAtPath<ItemDataSO>(ResourcesItems + "/Misc_gold.asset");

            // --- 11 NPC: диалоги, слой взаимодействия, контейнеры торговли/карманов ---
            string npcPath = "TestIsland_NPCs/NPCs/";
            var npcIds = new Dictionary<string, string>
            {
                { "NPC_Elder", "elder" }, { "NPC_Healer", "healer" }, { "NPC_Gnida", "gnida" },
                { "NPC_Trader", "trader" }, { "NPC_Hunter1", "hunter1" }, { "NPC_Hunter2", "hunter2" },
                { "NPC_Peasant", "peasant" }, { "NPC_HunterWife1", "hunterwife1" }, { "NPC_HunterWife2", "hunterwife2" },
                { "NPC_ElderWife", "elderwife" }, { "NPC_PeasantWife", "peasantwife" }
            };

            foreach (var pair in npcIds)
            {
                GameObject npc = GameObject.Find(npcPath + pair.Key);
                if (npc == null)
                {
                    Debug.LogWarning("[TestIslandGameplay] Не найден NPC: " + pair.Key);
                    continue;
                }
                string npcId = pair.Value;
                npc.layer = 9; // Interactable

                var interactable = npc.GetComponent<NPCInteractable>();
                if (interactable == null) interactable = npc.AddComponent<NPCInteractable>();
                var so = new SerializedObject(interactable);
                so.FindProperty("dialogue").objectReferenceValue = null;
                so.FindProperty("inkDialogue").objectReferenceValue = dialogues.TryGetValue(npcId, out var ink) ? ink : null;
                so.FindProperty("faction").objectReferenceValue = faction;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(interactable);

                if (npcId == "elder" || npcId == "gnida" || npcId == "healer")
                {
                    var gate = npc.GetComponent<TestIslandNpcDialogueGate>();
                    if (gate == null) gate = npc.AddComponent<TestIslandNpcDialogueGate>();
                    var gateSo = new SerializedObject(gate);
                    gateSo.FindProperty("npcId").stringValue = npcId;
                    gateSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(gate);
                }

                if (npcId == "elder")
                {
                    var imitator = npc.GetComponent<SimpleNpcImitator>();
                    if (imitator != null)
                    {
                        var soIm = new SerializedObject(imitator);
                        var autoProp = soIm.FindProperty("autoTriggerOnProximity");
                        if (autoProp != null) autoProp.boolValue = false;
                        soIm.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(imitator);
                    }
                }

                if (npcId == "trader")
                {
                    ConfigureTrader(npc, faction, smokeItem);
                }
                else if (npcId == "hunter2")
                {
                    ConfigureHunter2Container(npc, goldItem);
                }

                EditorUtility.SetDirty(npc);
            }

            ConfigurePlayerComponents();
            ConfigureQuestManager(catalog);
            SetupJournalScroll();

            // --- Пересоздаём наши генерируемые корни ---
            DestroyRoot("TestIsland_WorldInteractables");
            DestroyRoot("TestIsland_Gameplay");

            var gameplayRoot = NewRoot("TestIsland_Gameplay");
            var pointsRoot = NewChild(gameplayRoot.transform, "Points");

            Vector3 healerHome = OnGround(199.0f, 221.0f);
            Vector3 healerVillage = OnGround(470.2f, 248.2f);
            Vector3 gnidaVillage = OnGround(463.5f, 246.0f);
            Vector3 gateGroveSide = OnGround(187.8f, 338.0f);
            Vector3 groveSideSecret = OnGround(158.0f, 392.0f);
            Vector3 groveSideLedge = OnGround(118.0f, 388.0f);
            Vector3 forestSideLedge = OnGround(136.0f, 205.5f);

            var usedSwampSpots = new List<Vector3>();
            Vector3 swampSecret = FindSwampSpot(180f, 56f, 84f, usedSwampSpots);
            usedSwampSpots.Add(swampSecret);
            Vector3 swampAncient = FindSwampSpot(135f, 56f, 84f, usedSwampSpots);
            usedSwampSpots.Add(swampAncient);
            Vector3 swampKnife = FindSwampSpot(225f, 56f, 84f, usedSwampSpots);
            usedSwampSpots.Add(swampKnife);
            Log.AppendLine($"Болото: secret={swampSecret:F1}, ancient={swampAncient:F1}, knife={swampKnife:F1}");

            Transform pHealerHome = CreateMarker(pointsRoot, "Healer_HomePoint", healerHome);
            Transform pHealerVillage = CreateMarker(pointsRoot, "Healer_VillagePoint", healerVillage);
            Transform pGnidaVillage = CreateMarker(pointsRoot, "Gnida_VillagePoint", gnidaVillage);
            Transform pGateGrove = CreateMarker(pointsRoot, "Gate_GroveInsidePoint", gateGroveSide, 0f);
            Transform pSecretGrove = CreateMarker(pointsRoot, "Secret_GroveSide", groveSideSecret);
            Transform pSecretSwamp = CreateMarker(pointsRoot, "Secret_SwampSide", swampSecret);
            Transform pLedgeGrove = CreateMarker(pointsRoot, "Ledge_GroveSide", groveSideLedge);
            Transform pLedgeForest = CreateMarker(pointsRoot, "Ledge_ForestSide", forestSideLedge);

            var worldRoot = NewRoot("TestIsland_WorldInteractables");
            Transform world = worldRoot.transform;

            // --- Простой меч у старта ---
            if (items.TryGetValue("simple_sword", out var simpleSword) && simpleSword.WorldPrefab != null)
            {
                var swordPickup = (GameObject)PrefabUtility.InstantiatePrefab(simpleSword.WorldPrefab, world);
                swordPickup.name = "simple_sword_pickup";
                swordPickup.transform.position = OnGround(96.5f, 107.5f) + Vector3.up * 0.35f;
                swordPickup.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
                swordPickup.layer = 9;
                EditorUtility.SetDirty(swordPickup);
            }

            // --- Дом Знахаря ---
            var robeChest = CreateProp(world, "healer_house_robe_chest", PrimitiveType.Cube, 192.5f, 220.5f,
                new Vector3(0.9f, 0.6f, 0.7f), "Wood", 0.30f);
            SetupWorldAction(robeChest, "interactionText", "Открыть сундук");
            SetupWorldAction(robeChest, "labelText", "Сундук у стены");
            SetupWorldAction(robeChest, "labelHeight", 1.25f);
            SetupWorldAction(robeChest, "once", true);
            SetupWorldAction(robeChest, "longMessageTitle", "Сундук Знахаря");
            SetupWorldAction(robeChest, "longMessageBody",
                "В сундуке у стены — свёрнутый балахон, пахнет травами и дымом. На поясе вышит знак Ушконга.");
            SetupWorldAction(robeChest, "grantItemIds", new[] { "healer_robe" });
            SetupWorldAction(robeChest, "grantItemCounts", new[] { 1 });

            var houseNotes = CreateProp(world, "healer_house_notes", PrimitiveType.Cube, 195.8f, 220.5f,
                new Vector3(0.45f, 0.5f, 0.35f), "Paper", 0.25f);
            SetupWorldAction(houseNotes, "interactionText", "Прочитать записи");
            SetupWorldAction(houseNotes, "labelText", "Записи о травах");
            SetupWorldAction(houseNotes, "labelHeight", 1.15f);
            SetupWorldAction(houseNotes, "longMessageTitle", "Записи о травах и пациентах");
            SetupWorldAction(houseNotes, "longMessageBody",
                "«Роща даёт травы щедро, да не бесконечно. Коли рвать с умом — хватит на год; коли без ума — на три зимы.\n" +
                "От лихорадки — кора чёрного дуба с болотной мятой, варить на малом огне. От раны — сок подорожника да чистая вода.\n" +
                "Мальчик Охотника 1 слаб от рождения, такие зимы для него — что лёд для стекла. Пусть берегут.\n" +
                "Ушконг, дай мне сил не ошибиться в лечении. И прости, что беру у земли больше, чем она даёт сама».");

            // --- Глухой/тёмный лес: северный угол (поляна у пруда и ручья) ---
            var grave = CreateProp(world, "paskuda_grave", PrimitiveType.Cube, 132.6f, 328.0f,
                new Vector3(0.8f, 0.5f, 0.7f), "Stone", 0.25f);
            SetupWorldAction(grave, "interactionText", "Осмотреть могилу");
            SetupWorldAction(grave, "labelText", "Могила на склоне");
            SetupWorldAction(grave, "labelHeight", 1.25f);
            SetupWorldAction(grave, "once", true);
            SetupWorldAction(grave, "longMessageTitle", "Могила Паскуды");
            SetupWorldAction(grave, "longMessageBody",
                "Могила на склоне, обложена камнями. На камне — выцарапанные буквы, рядом лежит завёрнутая в тряпку кожанка.\n\n" +
                "«Здесь лежит Паскуда. Он ушёл к знахарю за лекарством — и не вернулся. Я отомщу».");
            SetupWorldAction(grave, "grantItemIds", new[] { "paskuda_jacket" });
            SetupWorldAction(grave, "grantItemCounts", new[] { 1 });

            var ruinedHouse = CreateProp(world, "ruined_house", PrimitiveType.Cube, 143.6f, 321.4f,
                new Vector3(1.2f, 0.8f, 0.8f), "DarkStone", 0.4f);
            SetupWorldAction(ruinedHouse, "interactionText", "Осмотреть разрушенный дом");
            SetupWorldAction(ruinedHouse, "labelText", "Разрушенный дом");
            SetupWorldAction(ruinedHouse, "labelHeight", 1.7f);
            SetupWorldAction(ruinedHouse, "setFlags", new[] { "ruined_house_examined" });
            SetupWorldAction(ruinedHouse, "longMessageTitle", "Разрушенный дом");
            SetupWorldAction(ruinedHouse, "longMessageBody",
                "Дом в тёмном лесу давно опустел: крыша провалилась, окна затянуты паутиной. На полу — сломанная мебель и чей-то забытый женский гребень. Местные обходят это место стороной.");

            // --- Болото (вне радиуса барьера) ---
            var ancientChest = CreateProp(world, "ancient_note_chest", PrimitiveType.Cube, swampAncient.x, swampAncient.z,
                new Vector3(0.9f, 0.6f, 0.7f), "DarkWood", 0.30f);
            SetupWorldAction(ancientChest, "interactionText", "Осмотреть тайник");
            SetupWorldAction(ancientChest, "labelText", "Старый сундук в тумане");
            SetupWorldAction(ancientChest, "labelHeight", 1.35f);
            SetupWorldAction(ancientChest, "once", true);
            SetupWorldAction(ancientChest, "statName", "Perception");
            SetupWorldAction(ancientChest, "statThreshold", 3);
            SetupWorldAction(ancientChest, "failMessage", "В тумане только кочки да вода…");
            SetupWorldAction(ancientChest, "setFlags", new[] { "ancient_note_found", "ancient_note_read" });
            SetupWorldAction(ancientChest, "grantItemIds", new[] { "ancient_note" });
            SetupWorldAction(ancientChest, "grantItemCounts", new[] { 1 });
            SetupWorldAction(ancientChest, "longMessageTitle", "Древняя записка с болота");
            SetupWorldAction(ancientChest, "longMessageBody",
                "«Здесь были тучные земли, пока Ушконг не пришёл и не высосал из них силу. Там, где он прошёл, осталась только трясина.\n" +
                "Он даёт силу лекарям — но забирает жизнь у земли. Люди молятся Ушконгу о защите, но забыли, что это он превратил их сады в болото.\n" +
                "Священная Роща цветёт только потому, что рядом гниёт земля».");

            var knifePickup = CreateProp(world, "hunting_knife_pickup", PrimitiveType.Capsule, swampKnife.x, swampKnife.z,
                new Vector3(0.18f, 0.30f, 0.18f), "Metal", 0.25f);
            SetupWorldAction(knifePickup, "interactionText", "Подобрать");
            SetupWorldAction(knifePickup, "labelText", "Что-то блестит в грязи");
            SetupWorldAction(knifePickup, "labelHeight", 1.0f);
            SetupWorldAction(knifePickup, "once", true);
            SetupWorldAction(knifePickup, "successMessage", "Ты вытаскиваешь из грязи охотничий нож.");
            SetupWorldAction(knifePickup, "grantItemIds", new[] { "hunting_knife" });
            SetupWorldAction(knifePickup, "grantItemCounts", new[] { 1 });

            // --- Священная Роща ---
            var herbPlant = CreateProp(world, "grove_herb_plant", PrimitiveType.Sphere, 143.2f, 404.0f,
                new Vector3(0.45f, 0.55f, 0.45f), "Herb", 0.35f);
            SetupWorldAction(herbPlant, "interactionText", "Сорвать траву");
            SetupWorldAction(herbPlant, "labelText", "Трава Священной Рощи");
            SetupWorldAction(herbPlant, "labelHeight", 1.0f);
            SetupWorldAction(herbPlant, "once", true);
            SetupWorldAction(herbPlant, "successMessage", "Ты осторожно срываешь редкую траву.");
            SetupWorldAction(herbPlant, "grantItemIds", new[] { "grove_herb" });
            SetupWorldAction(herbPlant, "grantItemCounts", new[] { 1 });

            var altarPrayer = CreateProp(world, "grove_altar", PrimitiveType.Cube, 139.9f, 404.7f,
                new Vector3(0.45f, 0.4f, 0.45f), "Stone", 0.25f);
            SetupWorldAction(altarPrayer, "interactionText", "Прочитать молитву");
            SetupWorldAction(altarPrayer, "labelText", "Молитва на алтаре");
            SetupWorldAction(altarPrayer, "labelHeight", 1.15f);
            SetupWorldAction(altarPrayer, "longMessageTitle", "Молитва на алтаре");
            SetupWorldAction(altarPrayer, "longMessageBody",
                "«Ушконг, владыка земли и гнили, прости меня.\n" +
                "Я не успел спасти её. Паскуда убил её в её же доме, а я пришёл слишком поздно.\n" +
                "Я лечил его и знал, что лечение убьёт. Я отомстил за неё — и с тех пор боюсь каждого шороха.\n" +
                "Ты дал мне силу лечить, но за силу эту рядом с Рощей гниёт земля. Я принимаю это как ношу.\n" +
                "Защити мальчика. И защити меня от Гниды, если ещё можешь».");

            var secretGroveProp = CreateProp(world, "secret_passage_grove", PrimitiveType.Cube, 158.0f, 392.0f,
                new Vector3(0.7f, 0.5f, 0.5f), "Fog", 0.25f);
            SetupPassage(secretGroveProp, "secret_passage_grove", "Поискать проход", "Неприметный лаз",
                pSecretSwamp, "secret_passage_found", pSecretGrove);
            var secretSwampProp = CreateProp(world, "secret_passage_swamp", PrimitiveType.Cube, swampSecret.x, swampSecret.z,
                new Vector3(0.7f, 0.5f, 0.5f), "Fog", 0.25f);
            SetupPassage(secretSwampProp, "secret_passage_swamp", "Поискать проход", "Неприметный лаз",
                pSecretGrove, "secret_passage_found", pSecretSwamp);

            var ledgeForestProp = CreateProp(world, "ledge_climb_point_forest", PrimitiveType.Cube, forestSideLedge.x, forestSideLedge.z,
                new Vector3(0.8f, 1.0f, 0.8f), "Stone", 0.5f);
            SetupLedge(ledgeForestProp, "ledge_climb_point_forest", pLedgeGrove);
            var ledgeGroveProp = CreateProp(world, "ledge_climb_point_grove", PrimitiveType.Cube, groveSideLedge.x, groveSideLedge.z,
                new Vector3(0.8f, 1.0f, 0.8f), "Stone", 0.5f);
            SetupLedge(ledgeGroveProp, "ledge_climb_point_grove", pLedgeForest);

            // --- Святилище/Идол (осмотры) ---
            var idolDesc = CreateProp(world, "idol_description", PrimitiveType.Cube, 288.6f, 381.4f,
                new Vector3(0.5f, 0.5f, 0.5f), "DarkStone", 0.25f);
            SetupWorldAction(idolDesc, "interactionText", "Осмотреть Идола");
            SetupWorldAction(idolDesc, "labelText", "Старый Идол");
            SetupWorldAction(idolDesc, "labelHeight", 1.2f);
            SetupWorldAction(idolDesc, "longMessageTitle", "Старый Идол Ушконга");
            SetupWorldAction(idolDesc, "longMessageBody",
                "Старый Идол Ушконга, покрытый мхом и тёмными подтёками. Вокруг него трава растёт гуще, а воздух пахнет сырой землёй и болотной водой.");
            var gateDesc = CreateProp(world, "gate_description", PrimitiveType.Cube, 191.8f, 331.8f,
                new Vector3(0.5f, 0.6f, 0.5f), "DarkStone", 0.3f);
            SetupWorldAction(gateDesc, "interactionText", "Осмотреть врата");
            SetupWorldAction(gateDesc, "labelText", "Врата Священной Рощи");
            SetupWorldAction(gateDesc, "labelHeight", 1.25f);
            SetupWorldAction(gateDesc, "longMessageTitle", "Врата Священной Рощи");
            SetupWorldAction(gateDesc, "longMessageBody",
                "Врата Священной Рощи врезаны в скалы. За ними — светлые стволы и запах трав, перед ними — лагерь: кострище, мешок, рюкзак.");

            // --- Деревня: овца, постель, торговля, Гнида ---
            var sheepCarcass = CreateProp(world, "sheep_carcass", PrimitiveType.Cube, 480.0f, 263.5f,
                new Vector3(1.25f, 0.4f, 0.65f), "Carcass", 0.22f);
            SetupWorldAction(sheepCarcass, "interactionText", "Осмотреть");
            SetupWorldAction(sheepCarcass, "labelText", "Туша овцы");
            SetupWorldAction(sheepCarcass, "labelHeight", 1.1f);
            SetupWorldAction(sheepCarcass, "reportInteractId", "sheep_carcass");
            SetupWorldAction(sheepCarcass, "setFlags", new[] { "sheep_carcass_examined" });
            SetupWorldAction(sheepCarcass, "successMessage",
                "Овца зарезана аккуратно, почти вся туша на месте. Отрезаны только задние ноги. Следов волчьих зубов нет.");

            var campBag = CreateProp(world, "gnida_camp_bag", PrimitiveType.Cube, 205.7f, 318.1f,
                new Vector3(0.65f, 0.5f, 0.55f), "DarkWood", 0.25f);
            SetupWorldAction(campBag, "interactionText", "Осмотреть мешок");
            SetupWorldAction(campBag, "labelText", "Мешок в лагере");
            SetupWorldAction(campBag, "labelHeight", 1.1f);
            SetupWorldAction(campBag, "once", true);
            SetupWorldAction(campBag, "reportInteractId", "gnida_camp_bag");
            SetupWorldAction(campBag, "setFlags", new[] { "gnida_camp_bag_examined" });
            SetupWorldAction(campBag, "successMessage",
                "В лагере у врат — мешок. Внутри… задние ноги овцы. И кострище ещё тёплое.");
            SetupWorldAction(campBag, "grantItemIds", new[] { "sheep_legs" });
            SetupWorldAction(campBag, "grantItemCounts", new[] { 1 });

            var childBed = CreateProp(world, "child_bed", PrimitiveType.Cube, 468.5f, 248.5f,
                new Vector3(1.7f, 0.4f, 0.9f), "Cloth", 0.25f);
            var bedComp = childBed.AddComponent<TestIslandChildBed>();
            var bedSo = new SerializedObject(bedComp);
            bedSo.FindProperty("interactionText").stringValue = "Осмотреть ребёнка";
            bedSo.FindProperty("labelText").stringValue = "Постель ребёнка";
            bedSo.FindProperty("labelHeight").floatValue = 1.35f;
            bedSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bedComp);

            // --- Кусты для подслушивания и тропа к вратам ---
            GameObject gnidaGo = GameObject.Find(npcPath + "NPC_Gnida");
            var bush = CreateProp(world, "gnida_eavesdrop_bush", PrimitiveType.Sphere, 197.8f, 319.0f,
                new Vector3(1.2f, 0.9f, 1.2f), "Bush", 0.55f);
            var bushComp = bush.AddComponent<TestIslandStealthPoint>();
            ConfigureStealthPoint(bushComp, TestIslandStealthPoint.PointMode.Eavesdrop, "Подслушать",
                "Кусты у лагеря", 1.4f, 3f, null, gnidaGo);

            var gateSneak = CreateProp(world, "gate_sneak_point", PrimitiveType.Cube, 192.0f, 324.5f,
                new Vector3(0.5f, 0.4f, 0.5f), "Fog", 0.2f);
            var gateComp = gateSneak.AddComponent<TestIslandStealthPoint>();
            ConfigureStealthPoint(gateComp, TestIslandStealthPoint.PointMode.GateSneak, "Пройти мимо Гниды",
                "Тропа к вратам", 1.2f, 3f, pGateGrove, gnidaGo);

            // --- Логово волков (в центре острова, рядом с новой территорией волков) ---
            var wolfDen = CreateProp(world, "wolf_den_encounter", PrimitiveType.Cube, 254.0f, 211.0f,
                new Vector3(2.4f, 1.2f, 2.0f), "DarkWood", 0.6f);
            var denComp = wolfDen.AddComponent<TestIslandWolfDen>();
            var denSo = new SerializedObject(denComp);
            denSo.FindProperty("interactionText").stringValue = "Осмотреть логово";
            denSo.FindProperty("labelText").stringValue = "Логово волков";
            denSo.FindProperty("labelHeight").floatValue = 1.6f;
            denSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(denComp);

            // --- Добыча Гниды (активируется после победы до просветления) ---
            GameObject lootBody = CreateProp(world, "gnida_loot_body", PrimitiveType.Cube, 200.6f, 318.4f,
                new Vector3(0.85f, 0.45f, 0.75f), "Carcass", 0.24f);
            var chest = lootBody.AddComponent<Chest>();
            var chestSo = new SerializedObject(chest);
            chestSo.FindProperty("interactionText").stringValue = "Осмотреть тело Гниды";
            chestSo.FindProperty("_containerId").stringValue = "gnida_loot_body_testisland";
            var lootProp = chestSo.FindProperty("_startLoot");
            var countsProp = chestSo.FindProperty("_startAmounts");
            lootProp.arraySize = 4;
            countsProp.arraySize = 4;
            string[] lootIds = { "gold", "gnida_axe", "gnida_jacket", "gnida_note" };
            int[] lootAmounts = { 12, 1, 1, 1 };
            for (int i = 0; i < lootIds.Length; i++)
            {
                lootProp.GetArrayElementAtIndex(i).objectReferenceValue =
                    items.TryGetValue(lootIds[i], out var it) ? it : null;
                countsProp.GetArrayElementAtIndex(i).intValue = lootAmounts[i];
            }
            chestSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chest);
            var lootOverhead = lootBody.AddComponent<TestIslandNpcOverhead>();
            var lootOverheadSo = new SerializedObject(lootOverhead);
            lootOverheadSo.FindProperty("offset").vector3Value = new Vector3(0f, 1.15f, 0f);
            lootOverheadSo.FindProperty("initialPersistentText").stringValue = "Тело Гниды";
            lootOverheadSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lootOverhead);
            lootBody.SetActive(false);

            // --- Bootstrap и ссылки ---
            if (gameplayRoot.GetComponent<TestIslandNpcScenes>() == null)
                gameplayRoot.AddComponent<TestIslandNpcScenes>();
            var bootstrap = gameplayRoot.AddComponent<TestIslandGameplayBootstrap>();
            var bSo = new SerializedObject(bootstrap);
            bSo.FindProperty("initialHelpChildQuest").objectReferenceValue = quests.TryGetValue("main_help_child", out var helpQuest) ? helpQuest : null;
            bSo.FindProperty("elderNpc").objectReferenceValue = GameObject.Find(npcPath + "NPC_Elder");
            bSo.FindProperty("healerNpc").objectReferenceValue = GameObject.Find(npcPath + "NPC_Healer");
            bSo.FindProperty("gnidaNpc").objectReferenceValue = gnidaGo;
            bSo.FindProperty("gnidaLootBody").objectReferenceValue = lootBody;
            bSo.FindProperty("hunter1Npc").objectReferenceValue = GameObject.Find(npcPath + "NPC_Hunter1");
            bSo.FindProperty("hunter2Npc").objectReferenceValue = GameObject.Find(npcPath + "NPC_Hunter2");
            bSo.FindProperty("healerHomePoint").objectReferenceValue = pHealerHome;
            bSo.FindProperty("healerVillagePoint").objectReferenceValue = pHealerVillage;
            bSo.FindProperty("gnidaVillagePoint").objectReferenceValue = pGnidaVillage;
            bSo.FindProperty("gnidaEnlightenmentDelaySeconds").floatValue = 60f;
            bSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Log.AppendLine("Сцена сохранена: " + ScenePath);
        }

        private static void ConfigureTrader(GameObject npc, FactionDataSO faction, ItemDataSO potion)
        {
            var container = npc.GetComponent<ContainerBase>();
            if (container == null) container = npc.AddComponent<ContainerBase>();
            var cSo = new SerializedObject(container);
            cSo.FindProperty("_containerId").stringValue = "trader_testisland";
            var slots = cSo.FindProperty("_slots");
            slots.arraySize = 1;
            var slot = slots.GetArrayElementAtIndex(0);
            slot.FindPropertyRelative("Item").objectReferenceValue = potion;
            slot.FindPropertyRelative("Amount").intValue = 2;
            slot.FindPropertyRelative("CanSteal").boolValue = false;
            slot.FindPropertyRelative("CanTrade").boolValue = true;
            slot.FindPropertyRelative("CanLoot").boolValue = false;
            slot.FindPropertyRelative("CanPlant").boolValue = false;
            slot.FindPropertyRelative("IsEquipped").boolValue = false;
            slot.FindPropertyRelative("WasPlanted").boolValue = false;
            slot.FindPropertyRelative("WasSoldByPlayer").boolValue = false;
            cSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(container);

            var merchant = npc.GetComponent<MerchantInfo>();
            if (merchant == null) merchant = npc.AddComponent<MerchantInfo>();
            merchant.Faction = faction;
            merchant.StartGold = 250;
            EditorUtility.SetDirty(merchant);
        }

        private static void ConfigureHunter2Container(GameObject npc, ItemDataSO gold)
        {
            var container = npc.GetComponent<ContainerBase>();
            if (container == null) container = npc.AddComponent<ContainerBase>();
            var cSo = new SerializedObject(container);
            cSo.FindProperty("_containerId").stringValue = "npc_hunter2_testisland";
            var slots = cSo.FindProperty("_slots");
            slots.arraySize = 1;
            var slot = slots.GetArrayElementAtIndex(0);
            slot.FindPropertyRelative("Item").objectReferenceValue = gold;
            slot.FindPropertyRelative("Amount").intValue = 5;
            slot.FindPropertyRelative("CanSteal").boolValue = true;
            slot.FindPropertyRelative("CanTrade").boolValue = false;
            slot.FindPropertyRelative("CanLoot").boolValue = true;
            slot.FindPropertyRelative("CanPlant").boolValue = false;
            slot.FindPropertyRelative("IsEquipped").boolValue = false;
            slot.FindPropertyRelative("WasPlanted").boolValue = false;
            slot.FindPropertyRelative("WasSoldByPlayer").boolValue = false;
            cSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(container);

            if (npc.GetComponent<PickpocketInfo>() == null)
                npc.AddComponent<PickpocketInfo>();
        }

        private static void ConfigurePlayerComponents()
        {
            GameObject player = GameObject.Find("Player");
            if (player == null) return;
            var interactor = UnityEngine.Object.FindFirstObjectByType<PlayerInteractor>();
            if (interactor != null)
            {
                var so = new SerializedObject(interactor);
                var layer = so.FindProperty("interactLayer");
                if (layer != null) layer.intValue = 1 << 9;
                var distance = so.FindProperty("interactDistance");
                if (distance != null) distance.floatValue = Mathf.Max(6f, distance.floatValue);
                var cam = so.FindProperty("cameraTransform");
                if (cam != null && cam.objectReferenceValue == null && Camera.main != null)
                    cam.objectReferenceValue = Camera.main.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(interactor);
            }
            var pickpocketer = player.GetComponent<PlayerPickpocketer>();
            if (pickpocketer != null)
            {
                var so = new SerializedObject(pickpocketer);
                var layer = so.FindProperty("npcLayer");
                if (layer != null) layer.intValue = 1 << 9;
                var radius = so.FindProperty("searchRadius");
                if (radius != null) radius.floatValue = Mathf.Max(2.5f, radius.floatValue);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pickpocketer);
            }
        }

        private static void ConfigureQuestManager(QuestCatalogSO catalog)
        {
            var qm = UnityEngine.Object.FindFirstObjectByType<QuestManager>();
            if (qm == null)
            {
                Debug.LogWarning("[TestIslandGameplay] QuestManager не найден в сцене.");
                return;
            }
            var so = new SerializedObject(qm);
            var prop = so.FindProperty("_questCatalog");
            if (prop != null && catalog != null)
            {
                prop.objectReferenceValue = catalog;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(qm);
            }
            else
            {
                Debug.LogWarning("[TestIslandGameplay] Не удалось назначить каталог квестов QuestManager.");
            }
        }

        private static void SetupPassage(GameObject go, string name, string interactionText, string labelText,
            Transform destination, string flag, Transform unused)
        {
            var action = go.AddComponent<TestIslandWorldAction>();
            var so = new SerializedObject(action);
            SetString(so, "interactionText", interactionText);
            SetString(so, "labelText", labelText);
            SetFloat(so, "labelHeight", 1.2f);
            SetBool(so, "once", false);
            SetString(so, "statName", "Perception");
            SetInt(so, "statThreshold", 3);
            SetString(so, "failMessage", "Туман… ничего не разглядеть");
            SetString(so, "skipCheckFlag", flag);
            SetStringArray(so, "setFlags", new[] { flag });
            SetString(so, "successMessage",
                "В тумане мелькает тропа. Если присмотреться — вот он, неприметный лаз между кочек.");
            SetObject(so, "teleportTarget", destination);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(action);
        }

        private static void SetupLedge(GameObject go, string name, Transform destination)
        {
            var action = go.AddComponent<TestIslandWorldAction>();
            var so = new SerializedObject(action);
            SetString(so, "interactionText", "Забраться на уступ");
            SetString(so, "labelText", "Каменный уступ");
            SetFloat(so, "labelHeight", 1.45f);
            SetBool(so, "once", false);
            SetString(so, "statName", "Acrobatics");
            SetInt(so, "statThreshold", 3);
            SetString(so, "failMessage", "Слишком круто. Нужно быть половчее — или поискать другой путь.");
            SetString(so, "skipCheckFlag", "ledge_climbed");
            SetStringArray(so, "setFlags", new[] { "ledge_climbed" });
            SetString(so, "successMessage",
                "Цепляясь за выступы, я перебираюсь через хребет. Внизу — светлая поляна Рощи.");
            SetObject(so, "teleportTarget", destination);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(action);
        }

        private static void ConfigureStealthPoint(TestIslandStealthPoint comp, TestIslandStealthPoint.PointMode mode,
            string interactionText, string labelText, float labelHeight, float threshold, Transform destination, GameObject gnida)
        {
            var so = new SerializedObject(comp);
            var modeProp = so.FindProperty("mode");
            if (modeProp != null) modeProp.enumValueIndex = (int)mode;
            SetString(so, "interactionText", interactionText);
            SetString(so, "labelText", labelText);
            SetFloat(so, "labelHeight", labelHeight);
            SetFloat(so, "statThreshold", threshold);
            if (destination != null) SetObject(so, "destination", destination);
            if (gnida != null) SetObject(so, "gnidaNpc", gnida);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(comp);
        }

        private static GameObject CreateProp(Transform parent, string name, PrimitiveType primitive,
            float x, float z, Vector3 scale, string materialKey, float liftY)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(x, z) + Vector3.up * liftY;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = scale;
            go.layer = 9;
            var col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = GetMaterial(materialKey);
            return go;
        }

        private static GameObject NewRoot(string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            go.transform.position = Vector3.zero;
            return go;
        }

        private static Transform NewChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            return go.transform;
        }

        private static Transform CreateMarker(Transform parent, string name, Vector3 position, float yaw = 0f)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go.transform;
        }

        private static void DestroyRoot(string name)
        {
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var root in roots)
            {
                if (root != null && root.name == name)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Material GetMaterial(string key)
        {
            if (Materials.TryGetValue(key, out var cached)) return cached;
            Color color;
            switch (key)
            {
                case "Wood": color = new Color(0.40f, 0.26f, 0.13f); break;
                case "DarkWood": color = new Color(0.22f, 0.15f, 0.09f); break;
                case "Paper": color = new Color(0.86f, 0.80f, 0.64f); break;
                case "Stone": color = new Color(0.48f, 0.50f, 0.47f); break;
                case "DarkStone": color = new Color(0.22f, 0.24f, 0.23f); break;
                case "Metal": color = new Color(0.62f, 0.66f, 0.70f); break;
                case "Herb": color = new Color(0.22f, 0.62f, 0.27f); break;
                case "Fog": color = new Color(0.55f, 0.68f, 0.70f); break;
                case "Bush": color = new Color(0.13f, 0.34f, 0.16f); break;
                case "Carcass": color = new Color(0.48f, 0.14f, 0.12f); break;
                case "Cloth": color = new Color(0.68f, 0.58f, 0.46f); break;
                default: color = new Color(0.5f, 0.5f, 0.5f); break;
            }

            string path = MaterialsFolder + "/M_TestIslandGameplay_" + key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader) { name = "M_TestIslandGameplay_" + key };
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(mat);
            Materials[key] = mat;
            return mat;
        }

        private static float GroundY(float x, float z)
        {
            if (_terrain == null) return 0f;
            return _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
        }

        private static Vector3 OnGround(float x, float z)
        {
            return new Vector3(x, GroundY(x, z), z);
        }

        private static Vector3 FindSwampSpot(float preferredAngleDeg, float minRadius, float maxRadius, List<Vector3> used)
        {
            Vector3 center = new Vector3(291.5f, 0f, 379.5f);
            for (float radius = minRadius; radius <= maxRadius; radius += 2f)
            {
                for (int step = 0; step < 144; step++)
                {
                    float delta = ((step + 1) / 2) * 5f * ((step % 2 == 0) ? 1f : -1f);
                    float ang = Mathf.Repeat(preferredAngleDeg + delta, 360f) * Mathf.Deg2Rad;
                    float x = center.x + Mathf.Cos(ang) * radius;
                    float z = center.z + Mathf.Sin(ang) * radius;
                    float nx = (x - center.x) / 105.3f;
                    float nz = (z - center.z) / 99f;
                    if (nx * nx + nz * nz > 0.90f) continue;
                    float y = GroundY(x, z);
                    if (y < 7.05f || y > 10.0f) continue;
                    const float d = 1.5f;
                    float gx = (GroundY(x + d, z) - GroundY(x - d, z)) / (2f * d);
                    float gz = (GroundY(x, z + d) - GroundY(x, z - d)) / (2f * d);
                    if (gx * gx + gz * gz > 0.55f * 0.55f) continue;
                    if (used != null && used.Any(u =>
                    {
                        float ux = u.x - x; float uz = u.z - z;
                        return ux * ux + uz * uz < 12f * 12f;
                    })) continue;
                    Vector3 pos = new Vector3(x, y, z);
                    var hits = Physics.OverlapSphere(pos + Vector3.up * 1.0f, 0.7f, ~0, QueryTriggerInteraction.Ignore);
                    if (hits.Any(c => c != null && !(c is TerrainCollider))) continue;
                    return pos;
                }
            }
            // Резервная точка на кромке болота.
            return OnGround(center.x - 58f, center.z + 6f);
        }

        // ============================================================
        // Journal scroll for long descriptions
        // ============================================================

        private static void SetupJournalScroll()
        {
            var journalUI = UnityEngine.Object.FindFirstObjectByType<QuestJournalUI>();
            if (journalUI == null) return;
            var so = new SerializedObject(journalUI);
            var panelProp = so.FindProperty("journalPanel");
            var panel = panelProp != null ? panelProp.objectReferenceValue as GameObject : null;
            var oldDesc = so.FindProperty("descText") != null ? so.FindProperty("descText").objectReferenceValue as TMPro.TextMeshProUGUI : null;
            var oldObj = so.FindProperty("objectivesText") != null ? so.FindProperty("objectivesText").objectReferenceValue as TMPro.TextMeshProUGUI : null;
            if (panel == null || oldDesc == null || oldObj == null) return;

            Transform details = panel.transform.Find("ContentSplit/QuestDetailsPanel");
            if (details == null) return;
            if (details.Find("DetailsScrollView") != null) return;

            var font = oldDesc.font != null ? oldDesc.font : TMPro.TMP_Settings.defaultFontAsset;
            if (font == null) font = Resources.Load<TMPro.TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            float fontSize = oldDesc.fontSize > 1f ? oldDesc.fontSize : 22f;
            Color textColor = oldDesc.color;

            var scrollGo = new GameObject("DetailsScrollView", typeof(RectTransform), typeof(UnityEngine.UI.ScrollRect), typeof(UnityEngine.UI.Image));
            scrollGo.layer = 5;
            scrollGo.transform.SetParent(details, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            SetRect(scrollRt, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(12f, 12f), new Vector2(-12f, -68f));
            var scrollImage = scrollGo.GetComponent<UnityEngine.UI.Image>();
            scrollImage.color = new Color(0f, 0f, 0f, 0f);
            scrollImage.raycastTarget = true;

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D));
            viewportGo.layer = 5;
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            SetRect(viewportRt, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup), typeof(UnityEngine.UI.ContentSizeFitter));
            contentGo.layer = 5;
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);
            var layout = contentGo.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 8, 4, 12);
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = contentGo.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            var newDesc = CreateJournalText(contentGo.transform, "ScrolledDescriptionText", oldDesc.text, font, fontSize, textColor);
            var newObj = CreateJournalText(contentGo.transform, "ScrolledObjectivesText", oldObj.text, font, fontSize, textColor);

            var scroll = scrollGo.GetComponent<UnityEngine.UI.ScrollRect>();
            scroll.viewport = viewportRt;
            scroll.content = contentRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;

            oldDesc.gameObject.SetActive(false);
            oldObj.gameObject.SetActive(false);

            so.FindProperty("descText").objectReferenceValue = newDesc;
            so.FindProperty("objectivesText").objectReferenceValue = newObj;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(journalUI);
            EditorUtility.SetDirty(scrollGo);
            EditorUtility.SetDirty(contentGo);
            Log.AppendLine("Журнал: добавлена прокрутка описания и целей.");
        }

        private static TMPro.TextMeshProUGUI CreateJournalText(Transform parent, string name, string initialText,
            TMPro.TMP_FontAsset font, float fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TMPro.TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TMPro.TextAlignmentOptions.TopLeft;
            tmp.richText = true;
            tmp.textWrappingMode = TMPro.TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            tmp.text = initialText ?? string.Empty;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, 100f);
            return tmp;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            rt.localScale = Vector3.one;
        }

        // ============================================================
        // SerializedObject helpers
        // ============================================================

        private static void SetupWorldAction(GameObject go, string field, object value)
        {
            var action = go.GetComponent<TestIslandWorldAction>();
            if (action == null) action = go.AddComponent<TestIslandWorldAction>();
            var so = new SerializedObject(action);
            switch (value)
            {
                case string s:
                    if (field == "grantItemIds" || field == "setFlags" || field == "clearFlags")
                        SetStringArray(so, field, new[] { s });
                    else
                        SetString(so, field, s);
                    break;
                case bool b: SetBool(so, field, b); break;
                case int i: SetInt(so, field, i); break;
                case float f: SetFloat(so, field, f); break;
                case string[] arr: SetStringArray(so, field, arr); break;
                case int[] intArr:
                {
                    var p = so.FindProperty(field);
                    if (p != null && p.isArray)
                    {
                        p.arraySize = intArr.Length;
                        for (int k = 0; k < intArr.Length; k++)
                            p.GetArrayElementAtIndex(k).intValue = intArr[k];
                    }
                    break;
                }
                case Transform tr:
                    SetObject(so, field, tr);
                    break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(action);
        }

        private static void SetString(SerializedObject so, string name, string value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.stringValue = value ?? string.Empty;
            else Debug.LogWarning("[TestIslandGameplay] Нет поля string: " + name);
        }

        private static void SetBool(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = value;
            else Debug.LogWarning("[TestIslandGameplay] Нет поля bool: " + name);
        }

        private static void SetInt(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = value;
            else Debug.LogWarning("[TestIslandGameplay] Нет поля int: " + name);
        }

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
            else Debug.LogWarning("[TestIslandGameplay] Нет поля float: " + name);
        }

        private static void SetObject(SerializedObject so, string name, UnityEngine.Object value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.objectReferenceValue = value;
            else Debug.LogWarning("[TestIslandGameplay] Нет поля object: " + name);
        }

        private static void SetStringArray(SerializedObject so, string name, string[] values)
        {
            var p = so.FindProperty(name);
            if (p == null || !p.isArray)
            {
                Debug.LogWarning("[TestIslandGameplay] Нет массива string: " + name);
                return;
            }
            if (values == null || values.Length == 0)
            {
                p.arraySize = 0;
                return;
            }
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                p.GetArrayElementAtIndex(i).stringValue = values[i] ?? string.Empty;
        }
    }
}
