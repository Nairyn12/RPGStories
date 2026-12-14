using System.Collections;
using System.IO;
using System.Reflection;
using Game.RPG;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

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

        private static string GetDialogueText()
        {
            var field = typeof(DialogueUI).GetField("dialogueText", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "У DialogueUI должно быть поле dialogueText.");
            var text = field.GetValue(DialogueUI.Instance) as TextMeshProUGUI;
            return text != null ? text.text : null;
        }

        private static Button FindChoiceButton(string label)
        {
            var field = typeof(DialogueUI).GetField("choicesContainer", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "У DialogueUI должно быть поле choicesContainer.");
            var container = field.GetValue(DialogueUI.Instance) as Transform;
            Assert.IsNotNull(container, "Контейнер вариантов ответа должен существовать.");
            for (int i = 0; i < container.childCount; i++)
            {
                var button = container.GetChild(i).GetComponent<Button>();
                if (button == null) continue;
                var text = button.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null && text.text == label) return button;
            }
            return null;
        }

        [UnityTest]
        public IEnumerator TestCore_ElderDialogue_QuestSlice_CompletesWithRewards()
        {
            var elderObject = GameObject.Find("StarostaNPC");
            Assert.IsNotNull(elderObject, "В TestCore должен быть StarostaNPC.");
            var elder = elderObject.GetComponent<NPCInteractable>();
            Assert.IsNotNull(elder, "У StarostaNPC должен быть NPCInteractable.");

            var player = Object.FindFirstObjectByType<PlayerController>();
            var questManager = QuestManager.Instance;
            var reputation = Object.FindFirstObjectByType<ReputationManager>();
            var leveling = Object.FindFirstObjectByType<PlayerLeveling>();
            var stats = Object.FindFirstObjectByType<PlayerStats>();
            Assert.IsNotNull(player, "Нужен PlayerController.");
            Assert.IsNotNull(questManager, "Нужен QuestManager.");
            Assert.IsNotNull(reputation, "Нужен ReputationManager.");
            Assert.IsNotNull(leveling, "Нужен PlayerLeveling.");
            Assert.IsNotNull(stats, "Нужен PlayerStats.");

            var quest = questManager.QuestCatalog.GetById("test_quest");
            var village = DialogueAssetLookup.GetFaction("village");
            Assert.IsNotNull(quest, "Нужен квест test_quest.");
            Assert.IsNotNull(village, "Нужна фракция village.");

            elder.Interact(player.gameObject);
            yield return null;
            Assert.AreEqual("Приветствую, служитель Темиоса. У нас беда..", GetDialogueText(),
                "Староста должен предложить помощь с волком.");
            var acceptButton = FindChoiceButton("Я найду его!");
            Assert.IsNotNull(acceptButton, "Должен быть вариант согласиться взять квест.");

            acceptButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual("Спасибо тебе!", GetDialogueText(), "После согласия Староста должен поблагодарить.");
            Assert.IsTrue(questManager.IsQuestActive(quest), "Согласие должно взять квест.");
            Assert.AreEqual(10, reputation.GetReputation(village), "Согласие должно повысить репутацию деревни.");

            DialogueRunner.Instance.EndDialogue();
            yield return null;

            questManager.ReportKill("wolf");
            elder.Interact(player.gameObject);
            yield return null;
            Assert.AreEqual("Ты уже разобрался с волком?", GetDialogueText(),
                "После убийства волка Староста должен предложить сдать квест.");
            var turnInButton = FindChoiceButton("Да, волк мёртв.");
            Assert.IsNotNull(turnInButton, "Должен быть вариант сдать выполненный квест.");

            int xpBefore = leveling.CurrentXp;
            int levelBefore = stats.Level;
            turnInButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual("Спасибо!", GetDialogueText(), "После сдачи Староста должен поблагодарить.");
            Assert.IsTrue(questManager.IsQuestCompleted(quest), "Квест должен стать завершённым.");
            Assert.IsFalse(questManager.IsQuestActive(quest), "Завершённый квест не должен оставаться активным.");
            Assert.IsTrue(leveling.CurrentXp != xpBefore || stats.Level > levelBefore,
                "Сдача тестового квеста должна начислить награду XP.");

            DialogueRunner.Instance.EndDialogue();
            yield return null;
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
