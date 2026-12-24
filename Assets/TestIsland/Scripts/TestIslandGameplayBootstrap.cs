using System.Collections;
using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Связывает диалоги/квесты TestIsland с миром: старт фонового квеста, маршрут Старосты,
    /// таймер просветления Гниды, перемещение Знахаря, сцена у дома и ambient-оверхеды.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class TestIslandGameplayBootstrap : MonoBehaviour
    {
        [Header("Initial Quest")]
        [SerializeField] private QuestDataSO initialHelpChildQuest;

        [Header("NPC References")]
        [SerializeField] private GameObject elderNpc;
        [SerializeField] private GameObject healerNpc;
        [SerializeField] private GameObject gnidaNpc;
        [SerializeField] private GameObject gnidaLootBody;
        [SerializeField] private GameObject hunter1Npc;
        [SerializeField] private GameObject hunter2Npc;

        [Header("Points")]
        [SerializeField] private Transform healerHomePoint;
        [SerializeField] private Transform healerVillagePoint;
        [SerializeField] private Transform gnidaVillagePoint;

        [Header("Timing")]
        [SerializeField] private float gnidaEnlightenmentDelaySeconds = 60f;
        [SerializeField] private float ambientBarkMinInterval = 24f;
        [SerializeField] private float ambientBarkMaxInterval = 34f;

        public static bool HouseTalkRunning { get; private set; }

        private bool _initialQuestStarted;
        private float _elderRouteStartAllowedAt;
        private bool _elderAtVillagePlaced;

        private bool _healerHomePlaced;
        private bool _healerAtVillagePlaced;
        private bool _healerHealedByArrival;
        private float _houseTalkReadyAt;
        private float _houseTalkAutoStartAt;
        private float _healerHealAt;

        private bool _gnidaDeathHideScheduled;
        private bool _gnidaDeathProcessed;
        private float _gnidaDeathHideAt;
        private bool _gnidaMovedToVillage;
        private float _gnidaEnlightenmentTimer;

        private bool _hunter1DeadProcessed;
        private bool _hunter2DeadProcessed;

        private Transform _player;
        private Transform[] _barkTargets;
        private string[] _barkIds;
        private float[] _barkNext;

        private void Start()
        {
            ResolveRefs();
            TryStartInitialQuest();
            InitializeBarks();
        }

        private void Update()
        {
            ResolveRefs();
            TryStartInitialQuest();

            bool dialogueActive = DialogueRunner.IsDialogueActive;
            HandleElder(dialogueActive);
            HandleHealer(dialogueActive);
            HandleGnida(dialogueActive);
            HandleHunters(dialogueActive);
            UpdateBarks(dialogueActive);
        }

        private void ResolveRefs()
        {
            if (elderNpc == null) elderNpc = GameObject.Find("TestIsland_NPCs/NPCs/NPC_Elder");
            if (healerNpc == null) healerNpc = GameObject.Find("TestIsland_NPCs/NPCs/NPC_Healer");
            if (gnidaNpc == null) gnidaNpc = GameObject.Find("TestIsland_NPCs/NPCs/NPC_Gnida");
            if (hunter1Npc == null) hunter1Npc = GameObject.Find("TestIsland_NPCs/NPCs/NPC_Hunter1");
            if (hunter2Npc == null) hunter2Npc = GameObject.Find("TestIsland_NPCs/NPCs/NPC_Hunter2");
            if (_player == null)
            {
                GameObject playerGo = GameObject.Find("Player");
                if (playerGo != null) _player = playerGo.transform;
            }
        }

        private void TryStartInitialQuest()
        {
            if (_initialQuestStarted || initialHelpChildQuest == null || QuestManager.Instance == null)
                return;

            var qm = QuestManager.Instance;
            if (!qm.IsQuestActive(initialHelpChildQuest) &&
                !qm.IsQuestCompleted(initialHelpChildQuest) &&
                !qm.IsQuestFailed(initialHelpChildQuest) &&
                !qm.IsQuestAbandoned(initialHelpChildQuest))
            {
                qm.StartQuest(initialHelpChildQuest);
            }
            _initialQuestStarted = true;
        }

        private void HandleElder(bool dialogueActive)
        {
            QuestManager qm = QuestManager.Instance;
            if (qm == null || elderNpc == null) return;

            if (qm.GetFlag("elder_at_village"))
            {
                if (qm.GetFlag("elder_on_way")) qm.ClearFlag("elder_on_way");
                if (!_elderAtVillagePlaced)
                {
                    var elderImitator = elderNpc.GetComponent<SimpleNpcImitator>();
                    if (elderImitator != null && elderImitator.SnapToTriggeredRouteEnd())
                        _elderAtVillagePlaced = true;
                }
                return;
            }

            if (!qm.GetFlag("elder_on_way"))
            {
                    return;
            }

            if (dialogueActive || HouseTalkRunning || Time.unscaledTime < _elderRouteStartAllowedAt)
                return;

            if (!elderNpc.activeInHierarchy) return;
            SimpleNpcImitator imitator = elderNpc.GetComponent<SimpleNpcImitator>();
            if (imitator == null) return;

            if (imitator.IsWaitingTrigger)
            {
                imitator.ForceStartTriggeredRoute();
                Overhead(elderNpc, "Я возвращаюсь в деревню", 4f);
            }

            if (imitator.IsFinished)
            {
                qm.SetFlag("elder_at_village");
                qm.ClearFlag("elder_on_way");
                }
        }

        private void HandleHealer(bool dialogueActive)
        {
            QuestManager qm = QuestManager.Instance;
            if (qm == null || healerNpc == null) return;

            if (qm.GetFlag("healer_killed"))
            {
                if (!dialogueActive && healerNpc.activeSelf)
                {
                    healerNpc.SetActive(false);
                }
                return;
            }

            if (!qm.GetFlag("healer_returned")) return;

            bool early = qm.GetFlag("healer_early_return");
            bool houseDone = qm.GetFlag("elder_healer_house_talk_done");
            bool childHealed = qm.GetFlag("child_healed");

            if (early && !houseDone)
            {
                if (!dialogueActive && !_healerHomePlaced && healerHomePoint != null)
                {
                    MoveNpc(healerNpc, healerHomePoint);
                    _healerHomePlaced = true;
                    _houseTalkReadyAt = Time.unscaledTime + 2.2f;
                    _houseTalkAutoStartAt = Time.unscaledTime + 24f;
                    Overhead(healerNpc, "Я вернулся домой… Староста, должно быть, ждёт.", 4f);
                }

                if (!dialogueActive && _healerHomePlaced && !HouseTalkRunning &&
                    Time.unscaledTime >= _houseTalkReadyAt)
                {
                    bool playerNear = _player != null && healerNpc.activeInHierarchy &&
                                      Vector3.Distance(_player.position, healerNpc.transform.position) <= 18f;
                    if (playerNear || Time.unscaledTime >= _houseTalkAutoStartAt)
                        StartCoroutine(RunHouseTalkScene(qm));
                }
                return;
            }

            if (!childHealed)
            {
                if (!dialogueActive && !_healerAtVillagePlaced && healerVillagePoint != null)
                {
                    MoveNpc(healerNpc, healerVillagePoint);
                    _healerAtVillagePlaced = true;
                    _healerHealAt = Time.unscaledTime + 1.6f;
                    Overhead(healerNpc, "Мальчик… Я сделаю всё, что смогу.", 4f);
                }

                if (!dialogueActive && _healerAtVillagePlaced && !_healerHealedByArrival &&
                    Time.unscaledTime >= _healerHealAt)
                {
                    _healerHealedByArrival = true;
                    qm.ReportEvent("child_healed");
                    Overhead(healerNpc, "Жар спадает. Он будет жить. Спасибо тебе, служитель.", 4f);
                }
            }
            else
            {
                _healerHealedByArrival = true;
                if (!dialogueActive && !_healerAtVillagePlaced && healerVillagePoint != null)
                {
                    MoveNpc(healerNpc, healerVillagePoint);
                    _healerAtVillagePlaced = true;
                }
            }
        }

        private IEnumerator RunHouseTalkScene(QuestManager qm)
        {
            HouseTalkRunning = true;
            while (DialogueRunner.IsDialogueActive) yield return null;
            yield return new WaitForSecondsRealtime(0.4f);

            string[] speakers =
            {
                "elder", "healer", "elder", "healer", "elder", "healer"
            };
            string[] lines =
            {
                "Старик! Вернулся-таки… А мы уж думали, сгинул ты в Роще.",
                "Не сгинул, старый. Служитель вывел. Говори, что с мальчиком?",
                "Сын Охотника 1 лежит, жар не спадает. Травы не берут. Ты уж вылечи его, старик, а мы в долгу не останемся.",
                "Мальчик Охотника 1… Я помню его. Слабый он. Я пойду к нему сейчас же.",
                "Идём вместе. Служитель, спасибо тебе. Мы с Знахарём идём в деревню — а ты, коли что, догоняй.",
                "Только… если Гнида узнает, что я вернулся, он не отстанет. Но мальчик важнее."
            };

            for (int i = 0; i < lines.Length; i++)
            {
                while (DialogueRunner.IsDialogueActive) yield return null;
                GameObject speaker = speakers[i] == "elder" ? elderNpc : healerNpc;
                Overhead(speaker, lines[i], 3f);
                yield return new WaitForSecondsRealtime(2.1f);
            }

            HouseTalkRunning = false;
            if (qm == null) yield break;

            qm.SetFlag("elder_healer_house_talk_done");
            if (qm.GetQuestStateCode("main_find_healer") == 0 && qm.QuestCatalog != null)
            {
                var quest = qm.QuestCatalog.GetById("main_find_healer");
                if (quest != null) qm.StartQuest(quest);
            }

            // Даём игроку несколько секунд поговорить со Старостой у дома, затем они уходят в деревню.
            float departAt = Time.unscaledTime + 4.5f;
            while (Time.unscaledTime < departAt) yield return null;
            if (qm != null && !qm.GetFlag("elder_at_village"))
                qm.SetFlag("elder_on_way");
        }

        private void HandleGnida(bool dialogueActive)
        {
            QuestManager qm = QuestManager.Instance;
            if (qm == null || gnidaNpc == null) return;

            bool deadBefore = qm.GetFlag("gnida_dead_before_enlightenment");
            bool deadAfter = qm.GetFlag("gnida_killed_after_enlightenment");
            if (deadBefore || deadAfter)
            {
                if (!_gnidaDeathHideScheduled)
                {
                    _gnidaDeathHideScheduled = true;
                    _gnidaDeathHideAt = Time.unscaledTime + 1.4f;
                }

                if (!dialogueActive && Time.unscaledTime >= _gnidaDeathHideAt && !_gnidaDeathProcessed)
                {
                    _gnidaDeathProcessed = true;
                    if (gnidaNpc.activeSelf) gnidaNpc.SetActive(false);
                    if (deadBefore && gnidaLootBody != null && !gnidaLootBody.activeSelf)
                    {
                        gnidaLootBody.SetActive(true);
                        Overhead(gnidaLootBody, "Тело Гниды", 6f);
                    }
                }
                return;
            }

            bool healerKilled = qm.GetFlag("healer_killed");
            if (healerKilled)
            {
                bool inVillage = qm.GetFlag("gnida_in_village");
                if (!inVillage && !dialogueActive)
                {
                    _gnidaEnlightenmentTimer += Time.deltaTime;
                    if (_gnidaEnlightenmentTimer >= Mathf.Max(5f, gnidaEnlightenmentDelaySeconds))
                    {
                        qm.SetFlag("gnida_in_village");
                        inVillage = true;
                        Overhead(gnidaNpc, "Пора в деревню…", 4f);
                    }
                }

                if (inVillage && !_gnidaMovedToVillage && !dialogueActive && gnidaVillagePoint != null)
                {
                    MoveNpc(gnidaNpc, gnidaVillagePoint);
                    _gnidaMovedToVillage = true;
                    Overhead(gnidaNpc, "Я пришёл в деревню. Буду помогать, чем смогу.", 4f);
                }
            }
            else
            {
                _gnidaEnlightenmentTimer = 0f;
                _gnidaMovedToVillage = false;
            }
        }

        private void HandleHunters(bool dialogueActive)
        {
            QuestManager qm = QuestManager.Instance;
            if (qm == null || dialogueActive) return;

            if (hunter1Npc != null && hunter1Npc.activeSelf && !_hunter1DeadProcessed && qm.GetFlag("hunter1_dead"))
            {
                _hunter1DeadProcessed = true;
                hunter1Npc.SetActive(false);
            }
            if (hunter2Npc != null && hunter2Npc.activeSelf && !_hunter2DeadProcessed && qm.GetFlag("hunter2_dead"))
            {
                _hunter2DeadProcessed = true;
                hunter2Npc.SetActive(false);
            }
        }

        private static void MoveNpc(GameObject npc, Transform target)
        {
            if (npc == null || target == null || !npc.activeSelf) return;
            var agent = npc.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            npc.transform.SetPositionAndRotation(target.position, target.rotation);
        }

        // ============================================================
        // Ambient-оверхеды (раздел 8.1 спеки)
        // ============================================================

        private void InitializeBarks()
        {
            const string basePath = "TestIsland_NPCs/NPCs/";
            _barkIds = new[]
            {
                "elder", "healer", "gnida", "trader", "hunter1", "hunter2",
                "hunterwife1", "hunterwife2", "elderwife", "peasantwife"
            };
            string[] objectNames =
            {
                "NPC_Elder", "NPC_Healer", "NPC_Gnida", "NPC_Trader", "NPC_Hunter1", "NPC_Hunter2",
                "NPC_HunterWife1", "NPC_HunterWife2", "NPC_ElderWife", "NPC_PeasantWife"
            };
            _barkTargets = new Transform[_barkIds.Length];
            _barkNext = new float[_barkIds.Length];
            for (int i = 0; i < _barkIds.Length; i++)
            {
                GameObject go = GameObject.Find(basePath + objectNames[i]);
                _barkTargets[i] = go != null ? go.transform : null;
                _barkNext[i] = Time.unscaledTime + Random.Range(12f, 24f);
            }
        }

        private void UpdateBarks(bool dialogueActive)
        {
            if (dialogueActive || HouseTalkRunning || WorldNoteOverlay.IsOpen) return;
            if (_barkTargets == null) return;
            if (_player == null) return;

            QuestManager qm = QuestManager.Instance;
            if (qm == null) return;

            int reputation = GetVillageReputation();
            float now = Time.unscaledTime;
            for (int i = 0; i < _barkTargets.Length; i++)
            {
                Transform target = _barkTargets[i];
                if (target == null || !target.gameObject.activeInHierarchy) continue;
                if (now < _barkNext[i]) continue;
                if (Vector3.Distance(_player.position, target.position) > 15f) continue;

                string id = _barkIds[i];
                if (reputation <= -30 && id != "gnida") continue;

                string line = PickBark(id, qm);
                if (string.IsNullOrWhiteSpace(line)) continue;

                Overhead(target.gameObject, line, 4f);
                _barkNext[i] = now + Random.Range(
                    Mathf.Max(5f, ambientBarkMinInterval),
                    Mathf.Max(6f, ambientBarkMaxInterval));
            }
        }

        private int GetVillageReputation()
        {
            var rep = FindFirstObjectByType<ReputationManager>();
            var faction = DialogueAssetLookup.GetFaction("village");
            if (rep == null || faction == null) return 0;
            return rep.GetReputation(faction);
        }

        private static string Pick(string[] lines)
        {
            if (lines == null || lines.Length == 0) return null;
            return lines[Random.Range(0, lines.Length)];
        }

        private static string PickBark(string id, QuestManager qm)
        {
            switch (id)
            {
                case "elder":
                    if (qm.GetFlag("healer_killed") || qm.GetFlag("elder_tragedy_done"))
                        return Pick(new[] { "Как же так…", "Не надо было тебе сюда приходить" });
                    if (qm.GetFlag("hunter_dead"))
                        return Pick(new[] { "Тяжело у нас теперь…", "Спасибо, что спас мальчика, но осадок остался" });
                    if (qm.GetFlag("healer_returned") && !qm.GetFlag("child_healed"))
                        return "Скорее бы знахарь мальчика поднял";
                    if (qm.GetFlag("child_healed") || qm.GetFlag("elder_rewarded"))
                        return Pick(new[] { "Деревня тебя не забудет", "Заходи, служитель, всегда рады" });
                    if (!qm.GetFlag("elder_intro_done"))
                        return Pick(new[] { "Где же ты, старик… Ушёл и пропал", "Мальчик совсем плох, а знахаря нет" });
                    if (qm.GetStateCodeSafe("main_find_healer") == 1)
                        return Pick(new[] { "Нашёл бы кто знахаря…", "Мальчик совсем плох", "Охотники говорят, волки в лесу лютуют" });
                    return null;

                case "healer":
                    if (qm.GetFlag("healer_killed")) return null;
                    if (qm.GetFlag("child_healed"))
                        return Pick(new[] { "Мальчику уже лучше. Спасибо тебе, служитель", "Жар спал. Будет жить" });
                    if (qm.GetFlag("healer_rewarded"))
                        return Pick(new[] { "Мальчику уже лучше", "Травы, молитва — а остальное как Ушконг положит" });
                    if (qm.GetFlag("healer_returned"))
                        return Pick(new[] { "Мальчик… Я сделаю всё, что смогу", "Держись, мальчик" });
                    if (qm.GetFlag("healer_confession_heard"))
                        return Pick(new[] { "Я не прошу прощения. Только дай мне вылечить мальчика", "Кто-то должен лечить… даже ценой другой жизни" });
                    return Pick(new[] { "Ушконг, дай мне сил…", "Не подходи к вратам без нужды", "Он не отступит, пока я жив…" });

                case "gnida":
                    if (qm.GetFlag("gnida_dead_before_enlightenment") ||
                        qm.GetFlag("gnida_killed_after_enlightenment")) return null;
                    if (qm.GetFlag("healer_killed"))
                    {
                        if (qm.GetFlag("gnida_in_village"))
                            return Pick(new[] { "Я больше не буду мстить. Прости, если можешь", "Паскуда не вернётся… А я попробую жить иначе", "Воды принёс. Не благодари", "Торговец сказал, такие травы могут помочь мальчику" });
                        return Pick(new[] { "Я больше не буду мстить. Уходи…", "Паскуда не вернётся…", "Как же я… что я наделал…" });
                    }
                    return Pick(new[] { "Паскуда… Отомщу… Подлость… Знахарь — лжец!", "Не подходи!", "Он говорил, что вылечит. Он говорил!", "Ты слышишь, Паскуда? Я пришёл. Я не бросил тебя" });

                case "trader":
                    if (qm.GetFlag("healer_killed"))
                        return Pick(new[] { "Написал в Гильдию. Может, кто из лекарей и откликнется", "Жди вестей, служитель. Торговля — дело не быстрое" });
                    if (qm.GetStateCodeSafe("side_herbs_trader") == 3)
                        return "Спасибо за траву! Если что ещё найдёшь — неси";
                    if (qm.GetStateCodeSafe("side_herbs_trader") == 1)
                        return Pick(new[] { "Вот это товар! Сразу видно — из Рощи", "Лук, меч или свиток? Выбирай, не стесняйся" });
                    return Pick(new[] { "Травы, зелья, амулеты? Если нет — просто поговорим", "Слухи покупаешь? Нет? А зря" });

                case "hunter1":
                    if (qm.GetFlag("hunter1_dead")) return null;
                    if (qm.GetFlag("child_healed"))
                        return "Сын поправляется. Спасибо тебе, служитель";
                    if (qm.GetFlag("healer_killed"))
                        return "Время уходит… Торговец, Гнида — хоть кто-нибудь…";
                    if (qm.GetFlag("hunter1_wounded"))
                        return "Рана заживает. Ничего, до свадьбы сына заживёт";
                    if (qm.GetFlag("wolf_hunt_resolved"))
                        return Pick(new[] { "Лес стал тише. Хоть вздохнуть можно", "Волков больше не слышно — и то ладно" });
                    if (!qm.GetFlag("knife_returned") && !qm.GetFlag("knife_kept"))
                        return Pick(new[] { "Нож бы найти… Без него как без рук", "Где ж ты, нож мой…" });
                    if (qm.GetFlag("knife_returned"))
                        return "Если что — я в долгу. Скажи слово — помогу с волками";
                    return null;

                case "hunter2":
                    if (qm.GetFlag("hunter2_dead")) return null;
                    if (qm.GetFlag("sheep_case_truth"))
                        return Pick(new[] { "Спасибо, что не поверил на слово", "А Крестьянин-то, гляди, извинился" });
                    if (qm.GetFlag("sheep_case_framed_hunter2"))
                        return Pick(new[] { "Не резал я её… А ты поверил", "Как теперь людям в глаза смотреть?" });
                    if (qm.GetFlag("hunter2_wounded"))
                        return Pick(new[] { "Зацепили, гады! Да ничего, жить буду", "Рана заживает, а баек — на весь год" });
                    if (qm.GetFlag("wolf_hunt_resolved"))
                        return Pick(new[] { "После той охоты в лесу стало спокойнее", "Эх, и задали мы им перцу!" });
                    return Pick(new[] { "Не резал я его овцу…", "Долг я отдал, а овцу — не я" });

                case "hunterwife1":
                    if (qm.GetFlag("hunter1_dead"))
                        return "Как же мы теперь без тебя…";
                    if (qm.GetFlag("child_healed"))
                        return Pick(new[] { "Сын уже бегает — не нарадуюсь", "Спасибо тебе, служитель" });
                    return Pick(new[] { "Сынок, потерпи… Знахарь вернётся", "Где же знахарь…" });

                case "hunterwife2":
                    if (qm.GetFlag("hunter2_dead")) return "Нет его больше…";
                    if (qm.GetFlag("sheep_case_truth")) return "Я всегда знала, что мой не виноват";
                    if (qm.GetFlag("sheep_case_framed_hunter2")) return "Не резал мой муж овцу… не резал";
                    return Pick(new[] { "Не виноват мой муж, не виноват", "Крестьянин зря на него волком смотрит" });

                case "elderwife":
                    if (qm.GetFlag("healer_killed") || qm.GetFlag("elder_tragedy_done"))
                        return Pick(new[] { "Ох, беда-то какая…", "Молчит мой старик, а я что скажу?" });
                    if (qm.GetFlag("child_healed"))
                        return "Мальчик-то поправился — слава богам";
                    return null;

                case "peasantwife":
                    if (qm.GetFlag("sheep_case_truth"))
                        return "Прости меня, господи, что на Охотника 2 думала";
                    if (qm.GetFlag("sheep_case_framed_hunter2"))
                        return "Неспокойно мне… Ох, неспокойно";
                    return "Овца моя… Кормилица…";
            }
            return null;
        }

        public static void Overhead(GameObject target, string text, float duration = 4f)
        {
            if (target == null || string.IsNullOrWhiteSpace(text)) return;
            TestIslandNpcOverhead overhead = target.GetComponent<TestIslandNpcOverhead>();
            if (overhead == null) overhead = target.AddComponent<TestIslandNpcOverhead>();
            overhead.Show(text, duration);
        }
    }

    internal static class QuestManagerTestIslandExtensions
    {
        public static int GetStateCodeSafe(this QuestManager qm, string questId)
        {
            if (qm == null || string.IsNullOrWhiteSpace(questId)) return 0;
            return qm.GetQuestStateCode(questId);
        }
    }
}
