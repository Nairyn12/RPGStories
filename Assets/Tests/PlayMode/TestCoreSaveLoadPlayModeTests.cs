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

        private static string GetChoiceLabels()
        {
            var field = typeof(DialogueUI).GetField("choicesContainer", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) return "no-field";
            var container = field.GetValue(DialogueUI.Instance) as Transform;
            if (container == null) return "no-container";
            var labels = new System.Collections.Generic.List<string>();
            for (int i = 0; i < container.childCount; i++)
            {
                var text = container.GetChild(i).GetComponentInChildren<TextMeshProUGUI>();
                if (text != null) labels.Add(text.text);
            }
            return string.Join(" | ", labels);
        }

        private static void EquipItem(PlayerInventory inventory, ItemDataSO item)
        {
            inventory.AddItem(item, 1);
            for (int i = inventory.Slots.Count - 1; i >= 0; i--)
            {
                var slot = inventory.Slots[i];
                if (slot != null && slot.Item == item)
                {
                    inventory.EquipItem(slot);
                    return;
                }
            }
        }

        [UnityTest]
        public IEnumerator TestCore_MainQuest_HealerSavedBranch_CompletesWithRewards()
        {
            var elder = GameObject.Find("StarostaNPC").GetComponent<NPCInteractable>();
            var healerObject = GameObject.Find("HealerNPC");
            Assert.IsNotNull(elder, "Нужен StarostaNPC.");
            Assert.IsNotNull(healerObject, "Нужен HealerNPC.");
            var healer = healerObject.GetComponent<NPCInteractable>();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var questManager = QuestManager.Instance;
            var dialogueState = Object.FindFirstObjectByType<DialogueStateManager>();
            var inventory = Object.FindFirstObjectByType<PlayerInventory>();
            Assert.IsNotNull(healer, "У HealerNPC должен быть NPCInteractable.");
            Assert.IsNotNull(player, "Нужен PlayerController.");
            Assert.IsNotNull(questManager, "Нужен QuestManager.");
            Assert.IsNotNull(dialogueState, "Нужен DialogueStateManager.");
            Assert.IsNotNull(inventory, "Нужен PlayerInventory.");

            var mainQuest = questManager.QuestCatalog.GetById("main_find_healer");
            Assert.IsNotNull(mainQuest, "Должен существовать квест main_find_healer.");

            elder.Interact(player.gameObject);
            yield return null;
            Assert.IsTrue(questManager.IsQuestActive(mainQuest), "Разговор со старостой должен начать главный квест.");
            Assert.AreEqual(2, questManager.GetQuestStageNumber(mainQuest),
                "После разговора со старостой должен открыться этап поиска знахаря.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            questManager.ReportLocation("sacred_grove");
            healer.Interact(player.gameObject);
            yield return null;
            StringAssert.Contains("служитель Темиоса", GetDialogueText());
            Assert.AreEqual(3, questManager.GetQuestStageNumber(mainQuest),
                "Разговор со знахарем должен перевести квест к возвращению.");
            var returnButton = FindChoiceButton("Пойдём в деревню, там болен ребёнок");
            Assert.IsNotNull(returnButton, "Должен быть выбор вернуть знахаря в деревню.");
            returnButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(dialogueState.GetFlag("healer_returned"), "Выбор должен установить флаг возвращения знахаря.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            healer.Interact(player.gameObject);
            yield return null;
            Assert.IsTrue(questManager.IsQuestCompleted(mainQuest), "После лечения ребёнка главный квест должен завершиться.");
            Assert.AreEqual("healer_saved", questManager.GetQuestOutcome(mainQuest), "Исход должен быть healer_saved.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            healer.Interact(player.gameObject);
            yield return null;
            Assert.AreEqual(1, CountItem(inventory, "ring_health_2"), "Знахарь должен дать кольцо здоровья.");
            var continueButton = FindChoiceButton("[Продолжить]");
            if (continueButton != null)
            {
                continueButton.onClick.Invoke();
                yield return null;
            }
            Assert.AreEqual(1, CountItem(inventory, "scroll_death"), "Знахарь должен дать свиток смерти, пока Гнида жив.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            int goldBefore = CountItem(inventory, "gold");
            elder.Interact(player.gameObject);
            yield return null;
            var thankButton = FindChoiceButton("Выслушать благодарность");
            Assert.IsNotNull(thankButton, "У старосты должен быть выбор получить благодарность.");
            thankButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(dialogueState.GetFlag("elder_rewarded"), "Староста должен выдать финальную награду.");
            Assert.AreEqual(1, CountItem(inventory, "wooden_shield"),
                "Староста должен выдать щит, если охотники не погибли.");
            Assert.AreEqual(goldBefore + 15, CountItem(inventory, "gold"), "Староста должен выдать монеты.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;
        }

        [UnityTest]
        public IEnumerator TestCore_MainQuest_HealerKilled_GnidaSideOutcome()
        {
            var elder = GameObject.Find("StarostaNPC").GetComponent<NPCInteractable>();
            var healerObject = GameObject.Find("HealerNPC");
            var gnidaObject = GameObject.Find("GnidaNPC");
            Assert.IsNotNull(healerObject, "Нужен HealerNPC.");
            Assert.IsNotNull(gnidaObject, "Нужен GnidaNPC.");
            var player = Object.FindFirstObjectByType<PlayerController>();
            var questManager = QuestManager.Instance;
            var dialogueState = Object.FindFirstObjectByType<DialogueStateManager>();
            var mainQuest = questManager.QuestCatalog.GetById("main_find_healer");
            Assert.IsNotNull(mainQuest, "Должен существовать квест main_find_healer.");

            elder.Interact(player.gameObject);
            yield return null;
            Assert.IsTrue(questManager.IsQuestActive(mainQuest), "Главный квест должен быть активен.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            var killable = healerObject.GetComponent<KillableNpc>();
            Assert.IsNotNull(killable, "У HealerNPC должен быть KillableNpc.");
            killable.TakeDamage(999f, player.gameObject);
            yield return null;
            Assert.IsTrue(dialogueState.GetFlag("healer_killed"), "Смерть знахаря должна установить флаг healer_killed.");

            var gnida = gnidaObject.GetComponent<NPCInteractable>();
            gnida.Interact(player.gameObject);
            yield return null;
            StringAssert.Contains("Прости", GetDialogueText());
            Assert.IsTrue(questManager.IsQuestCompleted(mainQuest),
                "Разговор с Гнидой после убийства знахаря должен завершить главный квест.");
            Assert.AreEqual("gnida_side", questManager.GetQuestOutcome(mainQuest), "Исход должен быть gnida_side.");
            Assert.IsTrue(dialogueState.GetFlag("gnida_side_completed"), "Ветка Гниды должна быть отмечена флагом.");
            Assert.IsTrue(dialogueState.GetFlag("gnida_regret"), "Гнида должен прийти в себя и сожалеть (флаг gnida_regret).");
            DialogueRunner.Instance.EndDialogue();
            yield return null;
        }

        [UnityTest]
        public IEnumerator TestCore_Gnida_EquippedOutfits_ChangeReaction()
        {
            var gnidaObject = GameObject.Find("GnidaNPC");
            Assert.IsNotNull(gnidaObject, "Нужен GnidaNPC.");
            var gnida = gnidaObject.GetComponent<NPCInteractable>();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var inventory = Object.FindFirstObjectByType<PlayerInventory>();
            var dialogueState = Object.FindFirstObjectByType<DialogueStateManager>();
            var jacket = DialogueAssetLookup.GetItem("paskuda_jacket");
            Assert.IsNotNull(jacket, "Должен существовать предмет paskuda_jacket.");

            EquipItem(inventory, jacket);
            yield return null;

            gnida.Interact(player.gameObject);
            yield return null;
            StringAssert.Contains("этого не может быть", GetDialogueText());
            var attackButton = FindChoiceButton("Напасть, пока он растерян");
            Assert.IsNotNull(attackButton, "В кожанке Паскуды должен быть выбор напасть на растерявшегося Гниду.");
            attackButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(dialogueState.GetFlag("gnida_deceived"), "Кожанка Паскуды должна открыть ветку обмана.");
            Assert.IsTrue(dialogueState.GetFlag("gnida_defeated"), "Нападение должно отметить победу над Гнидой.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;
        }

        [UnityTest]
        public IEnumerator TestCore_SideQuests_KnifeSheepWolvesHerbs_WorkThroughDialoguesAndWorldHooks()
        {
            var player = Object.FindFirstObjectByType<PlayerController>();
            var questManager = QuestManager.Instance;
            var dialogueState = Object.FindFirstObjectByType<DialogueStateManager>();
            var inventory = Object.FindFirstObjectByType<PlayerInventory>();
            var stats = Object.FindFirstObjectByType<PlayerStats>();
            var peasant = GameObject.Find("PeasantNPC").GetComponent<NPCInteractable>();
            var hunter = GameObject.Find("HunterNPC").GetComponent<NPCInteractable>();
            var trader = GameObject.Find("TraiderNPC").GetComponent<NPCInteractable>();
            Assert.IsNotNull(peasant, "Нужен PeasantNPC.");
            Assert.IsNotNull(hunter, "Нужен HunterNPC.");
            Assert.IsNotNull(trader, "Нужен TraiderNPC.");

            var sheepQuest = questManager.QuestCatalog.GetById("side_sheep_case");
            var knifeQuest = questManager.QuestCatalog.GetById("side_hunting_knife");
            var wolfQuest = questManager.QuestCatalog.GetById("side_wolf_hunt");
            var herbQuest = questManager.QuestCatalog.GetById("side_herbs_trader");
            Assert.IsNotNull(sheepQuest, "Нужен квест side_sheep_case.");
            Assert.IsNotNull(knifeQuest, "Нужен квест side_hunting_knife.");
            Assert.IsNotNull(wolfQuest, "Нужен квест side_wolf_hunt.");
            Assert.IsNotNull(herbQuest, "Нужен квест side_herbs_trader.");

            // --- Дело об овце ---
            peasant.Interact(player.gameObject);
            yield return null;
            Assert.IsTrue(questManager.IsQuestActive(sheepQuest), "Крестьянин должен выдать квест про овцу.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            var carcass = GameObject.Find("SheepCarcass");
            var campBag = GameObject.Find("GnidaCampBag");
            Assert.IsNotNull(carcass, "Нужен объект SheepCarcass.");
            Assert.IsNotNull(campBag, "Нужен объект GnidaCampBag.");
            carcass.GetComponent<IInteractable>().Interact(player.gameObject);
            campBag.GetComponent<IInteractable>().Interact(player.gameObject);
            yield return null;
            Assert.IsTrue(questManager.IsQuestReadyToTurnIn(sheepQuest), "Осмотр улик должен сделать квест готовым к сдаче.");

            peasant.Interact(player.gameObject);
            yield return null;
            var closeCaseButton = FindChoiceButton("Да, это не охотник. Следы ведут к лагерю Гниды.");
            Assert.IsNotNull(closeCaseButton, "Должен быть выбор сообщить крестьянину о невиновности охотника.");
            closeCaseButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(questManager.IsQuestCompleted(sheepQuest), "Квест про овцу должен завершиться.");
            Assert.IsTrue(dialogueState.GetFlag("sheep_case_solved"), "Дело об овце должно быть раскрыто.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            // --- Охотничий нож ---
            var knifePickup = GameObject.Find("HuntingKnifePickup");
            Assert.IsNotNull(knifePickup, "Нужен объект HuntingKnifePickup.");
            knifePickup.GetComponent<WorldItem>().Interact(player.gameObject);
            yield return null;
            Assert.AreEqual(1, CountItem(inventory, "hunting_knife"), "Подбор ножа должен добавить его в инвентарь.");

            hunter.Interact(player.gameObject);
            yield return null;
            var knifeOfferButton = FindChoiceButton("Ты потерял что-то на болоте?");
            Assert.IsNotNull(knifeOfferButton, "Охотник должен предложить квест про нож.");
            knifeOfferButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(questManager.IsQuestActive(knifeQuest), "Квест про нож должен стать активным.");
            Assert.IsTrue(questManager.IsQuestReadyToTurnIn(knifeQuest),
                "Найденный заранее нож должен засчитаться при взятии квеста.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            hunter.Interact(player.gameObject);
            yield return null;
            var returnKnifeButton = FindChoiceButton("Вернуть охотничий нож");
            Assert.IsNotNull(returnKnifeButton, "Охотник должен принимать нож обратно.");
            returnKnifeButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(questManager.IsQuestCompleted(knifeQuest), "Квест про нож должен завершиться.");
            Assert.IsTrue(dialogueState.GetFlag("climb_path_known"), "Охотник должен рассказать про путь через скалы.");
            Assert.AreEqual(0, CountItem(inventory, "hunting_knife"), "Нож должен быть передан охотнику.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            // --- Волки и охотники ---
            stats.AddModifier(new StatModifier(StatType.Charisma, ModifierType.Flat, 3f, "test_charisma", ModifierSource.Other));
            hunter.Interact(player.gameObject);
            yield return null;
            var wolfButton = FindChoiceButton("Пойти с ними, но прикрывать друг друга");
            if (wolfButton == null)
            {
                var continueHunter = FindChoiceButton("[Продолжить]");
                if (continueHunter != null)
                {
                    continueHunter.onClick.Invoke();
                    yield return null;
                    wolfButton = FindChoiceButton("Пойти с ними, но прикрывать друг друга");
                }
            }
            Assert.IsNotNull(wolfButton,
                $"При достаточной харизме должен появиться выбор пойти с охотниками. text='{GetDialogueText()}' choices=[{GetChoiceLabels()}] charisma={stats.GetStat(StatType.Charisma)}");
            wolfButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(questManager.IsQuestCompleted(wolfQuest), "Квест на волков должен завершиться после решения охотников.");
            Assert.IsTrue(dialogueState.GetFlag("hunter_wounded"), "Выбор должен установить исход с раненым охотником.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            // --- Трава для торговца ---
            var herbPickup = GameObject.Find("GroveHerbPickup");
            Assert.IsNotNull(herbPickup, "Нужен объект GroveHerbPickup.");
            herbPickup.GetComponent<WorldItem>().Interact(player.gameObject);
            yield return null;

            trader.Interact(player.gameObject);
            yield return null;
            var herbOfferButton = FindChoiceButton("Спросить о редких травах");
            Assert.IsNotNull(herbOfferButton, "Торговец должен предложить квест на траву.");
            herbOfferButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(questManager.IsQuestActive(herbQuest), "Квест на траву должен стать активным.");
            Assert.IsTrue(questManager.IsQuestReadyToTurnIn(herbQuest),
                "Найденная заранее трава должна сразу сделать квест готовым.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;

            trader.Interact(player.gameObject);
            yield return null;
            var giveHerbButton = FindChoiceButton("Отдать траву из Священной Рощи");
            Assert.IsNotNull(giveHerbButton, "Торговец должен принимать траву.");
            giveHerbButton.onClick.Invoke();
            yield return null;
            var bowButton = FindChoiceButton("Лук");
            Assert.IsNotNull(bowButton, "Торговец должен предложить выбор награды.");
            bowButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(questManager.IsQuestCompleted(herbQuest), "Квест на траву должен завершиться.");
            Assert.AreEqual(1, CountItem(inventory, "hunting_bow"), "Выбор награды должен выдать лук.");
            Assert.AreEqual(0, CountItem(inventory, "grove_herb"), "Трава должна быть передана торговцу.");
            DialogueRunner.Instance.EndDialogue();
            yield return null;
        }

        [UnityTest]
        public IEnumerator TestCore_JournalUI_ShowsCompletedAndFailedTabs()
        {
            var questManager = QuestManager.Instance;
            var testQuest = questManager.QuestCatalog.GetById("test_quest");
            var knifeQuest = questManager.QuestCatalog.GetById("side_hunting_knife");
            Assert.IsNotNull(testQuest, "Нужен test_quest.");
            Assert.IsNotNull(knifeQuest, "Нужен side_hunting_knife.");

            questManager.StartQuest(testQuest);
            questManager.ReportKill("wolf");
            questManager.TurnInQuest(testQuest);
            questManager.StartQuest(knifeQuest);
            questManager.FailQuest(knifeQuest);

            var journal = QuestJournalUI.Instance;
            Assert.IsNotNull(journal, "Нужен QuestJournalUI.");
            var listField = typeof(QuestJournalUI).GetField("questListParent", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(listField, "У QuestJournalUI должно быть поле questListParent.");
            var list = listField.GetValue(journal) as Transform;
            Assert.IsNotNull(list, "Список квестов должен существовать.");

            journal.OnModalShow();
            yield return null;
            journal.SelectTab(QuestJournalUI.JournalTab.Completed);
            yield return null;
            Assert.AreEqual(QuestJournalUI.JournalTab.Completed, journal.CurrentTab, "Должна открыться вкладка завершённых.");
            Assert.IsTrue(HasEntry(list, "test_quest"), "Завершённый квест должен отображаться на вкладке завершённых.");

            journal.SelectTab(QuestJournalUI.JournalTab.Failed);
            yield return null;
            Assert.AreEqual(QuestJournalUI.JournalTab.Failed, journal.CurrentTab, "Должна открыться вкладка проваленных.");
            Assert.IsTrue(HasEntry(list, "side_hunting_knife"), "Проваленный квест должен отображаться на вкладке проваленных.");

            journal.OnModalHide();
            yield return null;
        }

        private static bool HasEntry(Transform list, string questId)
        {
            for (int i = 0; i < list.childCount; i++)
            {
                var entry = list.GetChild(i).GetComponent<QuestJournalEntryUI>();
                if (entry != null && entry.QuestId == questId) return true;
            }
            return false;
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
