using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using Game.RPG;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class SaveLoadCyclePlayModeTests
    {
        private const string TestSceneName = "TestScene";
        private string _tempSavePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tempSavePath = Path.Combine(
                Application.persistentDataPath,
                "rpg_tests_save_" + System.Guid.NewGuid().ToString("N") + ".json");

            yield return SceneManager.LoadSceneAsync(TestSceneName);
            yield return null;

            Assert.IsNotNull(SaveManager.Instance, "В тестовой сцене должен быть SaveManager.");
            SaveManager.Instance.SavePathOverride = _tempSavePath;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (SaveManager.Instance != null)
                Object.Destroy(SaveManager.Instance.gameObject);
            yield return null;

            if (!string.IsNullOrEmpty(_tempSavePath) && File.Exists(_tempSavePath))
                File.Delete(_tempSavePath);
        }

        private static int CountItem(PlayerInventory inventory, string itemId)
        {
            int count = 0;
            foreach (var slot in inventory.Slots)
            {
                if (slot != null && slot.Item != null && slot.Item.ItemId == itemId)
                    count += slot.Amount;
            }
            return count;
        }

        [UnityTest]
        public IEnumerator SaveGame_ThenLoadGame_RestoresFullProgression()
        {
            var questManager = QuestManager.Instance;
            var reputation = Object.FindFirstObjectByType<ReputationManager>();
            var dialogueState = Object.FindFirstObjectByType<DialogueStateManager>();
            var inventory = Object.FindFirstObjectByType<PlayerInventory>();
            var leveling = Object.FindFirstObjectByType<PlayerLeveling>();
            var stats = Object.FindFirstObjectByType<PlayerStats>();
            var player = Object.FindFirstObjectByType<PlayerController>();

            Assert.IsNotNull(questManager, "Нужен QuestManager.");
            Assert.IsNotNull(reputation, "Нужен ReputationManager.");
            Assert.IsNotNull(dialogueState, "Нужен DialogueStateManager.");
            Assert.IsNotNull(inventory, "Нужен PlayerInventory.");
            Assert.IsNotNull(leveling, "Нужен PlayerLeveling.");
            Assert.IsNotNull(stats, "Нужен PlayerStats.");
            Assert.IsNotNull(player, "Нужен PlayerController.");

            var quest = questManager.QuestCatalog.GetById("test_quest");
            var gold = DialogueAssetLookup.GetItem("gold");
            var village = DialogueAssetLookup.GetFaction("village");
            Assert.IsNotNull(quest, "В каталоге должен быть тестовый квест.");
            Assert.IsNotNull(gold, "Должен существовать предмет gold.");
            Assert.IsNotNull(village, "Должна существовать фракция village.");

            questManager.StartQuest(quest);
            questManager.ReportKill("wolf");
            inventory.AddItem(gold, 7);
            reputation.ModifyReputation(village, 10);
            dialogueState.SetFlag("trader_greeted", true);
            dialogueState.SaveState("trader_pilot", "{\"Format\":\"variables\",\"Variables\":[]}");
            leveling.AddXp(30);
            int expectedXp = leveling.CurrentXp;
            int expectedLevel = stats.Level;

            var expectedPosition = new Vector3(11f, 2f, -3f);
            var expectedRotation = Quaternion.Euler(0f, 45f, 0f);
            player.transform.SetPositionAndRotation(expectedPosition, expectedRotation);

            SaveManager.Instance.SaveGame();

            Assert.IsTrue(File.Exists(_tempSavePath), "SaveGame должен создать файл сохранения.");
            var saveData = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(_tempSavePath));
            Assert.IsNotNull(saveData, "Сохранение должно читаться как GameSaveData.");
            Assert.AreEqual(1, saveData.Version, "Сохранение должно иметь версию формата.");
            Assert.AreEqual(TestSceneName, saveData.SceneName, "В сейве должно быть имя сцены.");
            Assert.Less(Vector3.Distance(expectedPosition, saveData.PlayerPosition), 0.001f,
                $"В сейве должна быть позиция игрока {expectedPosition}, а записано {saveData.PlayerPosition}.");
            Assert.IsTrue(saveData.Entries.Exists(e => e.Key == "QuestManager"), "В сейве должен быть QuestManager.");
            Assert.IsTrue(saveData.Entries.Exists(e => e.Key == "DialogueStateManager"), "В сейве должен быть DialogueStateManager.");
            Assert.IsTrue(saveData.Entries.Exists(e => e.Key == "ReputationManager"), "В сейве должен быть ReputationManager.");

            // Портим состояние перед загрузкой, чтобы проверить, что оно реально восстановится из файла.
            questManager.RestoreState("{\"Version\":1,\"ActiveQuests\":[],\"CompletedQuestIds\":[]}");
            inventory.RemoveItem(inventory.Slots[0], 7);
            reputation.ModifyReputation(village, -10);
            dialogueState.ClearFlag("trader_greeted");
            dialogueState.ClearState("trader_pilot");
            leveling.RestoreState("{\"Xp\":0}");
            player.transform.position = Vector3.zero;

            SaveManager.Instance.LoadGame();
            int guard = 0;
            while (SaveManager.Instance.IsLoading && guard < 600)
            {
                guard++;
                yield return null;
            }
            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.IsFalse(SaveManager.Instance.IsLoading, "Загрузка должна завершиться.");
            Assert.IsNotNull(SaveManager.Instance, "SaveManager должен пережить загрузку сцены.");

            questManager = QuestManager.Instance;
            reputation = Object.FindFirstObjectByType<ReputationManager>();
            dialogueState = Object.FindFirstObjectByType<DialogueStateManager>();
            inventory = Object.FindFirstObjectByType<PlayerInventory>();
            leveling = Object.FindFirstObjectByType<PlayerLeveling>();
            stats = Object.FindFirstObjectByType<PlayerStats>();
            player = Object.FindFirstObjectByType<PlayerController>();

            Assert.IsTrue(questManager.IsQuestActive(quest), "Активный квест должен восстановиться.");
            Assert.IsTrue(questManager.IsQuestReadyToTurnIn(quest), "Готовность к сдаче должна восстановиться.");
            Assert.AreEqual(1, questManager.ActiveQuests[0].Progress[0], "Прогресс квеста должен восстановиться.");
            Assert.AreEqual(7, CountItem(inventory, "gold"), "Предметы инвентаря должны восстановиться.");
            Assert.AreEqual(10, reputation.GetReputation(village), "Репутация должна восстановиться.");
            Assert.IsTrue(dialogueState.GetFlag("trader_greeted"), "Флаг диалога должен восстановиться.");
            Assert.IsTrue(dialogueState.TryGetState("trader_pilot", out _), "Состояние диалога должно восстановиться.");
            Assert.AreEqual(expectedXp, leveling.CurrentXp, "Опыт должен восстановиться.");
            Assert.AreEqual(expectedLevel, stats.Level, "Уровень персонажа должен восстановиться.");
            Assert.Less(Vector3.Distance(expectedPosition, player.transform.position), 0.25f,
                $"Позиция игрока должна восстановиться: ожидалось {expectedPosition}, получено {player.transform.position}.");
            Assert.Less(Quaternion.Angle(expectedRotation, player.transform.rotation), 1f,
                "Поворот игрока должен восстановиться.");

            questManager.TurnInQuest(quest);
            Assert.IsTrue(questManager.IsQuestCompleted(quest), "После загрузки готовый квест должен сдаваться.");
            Assert.IsFalse(questManager.IsQuestActive(quest), "Сданный квест не должен оставаться активным.");
        }

        [UnityTest]
        public IEnumerator LoadGame_CorruptSaveFile_LogsWarningAndDoesNotLoad()
        {
            File.WriteAllText(_tempSavePath, "{ not valid json");
            LogAssert.Expect(LogType.Warning, new Regex("Не удалось прочитать сейв"));

            SaveManager.Instance.LoadGame();
            yield return null;

            Assert.IsFalse(SaveManager.Instance.IsLoading, "Битый сейв не должен запускать загрузку сцены.");
            Assert.IsNotNull(QuestManager.Instance, "Сцена не должна выгружаться при битом сейве.");
        }
    }
}
