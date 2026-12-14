using System.Collections;
using System.IO;
using Game.RPG;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class TestCoreSaveLoadPlayModeTests
    {
        private const string TestCoreSceneName = "TestCore";
        private string _tempSavePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tempSavePath = Path.Combine(
                Application.persistentDataPath,
                "rpg_tests_testcore_" + System.Guid.NewGuid().ToString("N") + ".json");

            yield return SceneManager.LoadSceneAsync(TestCoreSceneName);
            yield return null;

            Assert.IsNotNull(SaveManager.Instance, "В TestCore должен быть SaveManager.");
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
        public IEnumerator TestCore_SaveGame_ThenLoadGame_RestoresState()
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
            Assert.IsNotNull(quest, "В TestCore должен быть доступен тестовый квест.");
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

            var expectedPosition = new Vector3(4f, 1.5f, 4f);
            player.transform.SetPositionAndRotation(expectedPosition, Quaternion.identity);

            SaveManager.Instance.SaveGame();
            Assert.IsTrue(File.Exists(_tempSavePath), "SaveGame должен создать файл сохранения.");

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

            Assert.IsFalse(SaveManager.Instance.IsLoading, "Загрузка TestCore должна завершиться.");
            Assert.AreEqual(TestCoreSceneName, SceneManager.GetActiveScene().name, "Должна загрузиться сцена TestCore.");

            questManager = QuestManager.Instance;
            reputation = Object.FindFirstObjectByType<ReputationManager>();
            dialogueState = Object.FindFirstObjectByType<DialogueStateManager>();
            inventory = Object.FindFirstObjectByType<PlayerInventory>();
            leveling = Object.FindFirstObjectByType<PlayerLeveling>();
            stats = Object.FindFirstObjectByType<PlayerStats>();
            player = Object.FindFirstObjectByType<PlayerController>();

            Assert.IsTrue(questManager.IsQuestActive(quest), "Активный квест в TestCore должен восстановиться.");
            Assert.IsTrue(questManager.IsQuestReadyToTurnIn(quest), "Готовность к сдаче в TestCore должна восстановиться.");
            Assert.AreEqual(7, CountItem(inventory, "gold"), "Инвентарь в TestCore должен восстановиться.");
            Assert.AreEqual(10, reputation.GetReputation(village), "Репутация в TestCore должна восстановиться.");
            Assert.IsTrue(dialogueState.GetFlag("trader_greeted"), "Флаг диалога в TestCore должен восстановиться.");
            Assert.IsTrue(dialogueState.TryGetState("trader_pilot", out _), "Состояние диалога в TestCore должно восстановиться.");
            Assert.AreEqual(expectedXp, leveling.CurrentXp, "Опыт в TestCore должен восстановиться.");
            Assert.AreEqual(expectedLevel, stats.Level, "Уровень в TestCore должен восстановиться.");
            Assert.Less(Vector3.Distance(expectedPosition, player.transform.position), 0.25f,
                $"Позиция игрока в TestCore должна восстановиться: ожидалось {expectedPosition}, получено {player.transform.position}.");
        }
    }
}
