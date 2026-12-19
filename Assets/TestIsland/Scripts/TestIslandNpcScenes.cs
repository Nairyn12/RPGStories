using System.Collections;
using System.Collections.Generic;
using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Короткие фоновые сцены NPC–NPC (раздел 9 спеки): реплики показываются оверхедом над головами,
    /// не открывают окно диалога и не перебивают разговор игрока.
    /// </summary>
    public sealed class TestIslandNpcScenes : MonoBehaviour
    {
        private sealed class SceneLine
        {
            public string SpeakerId;
            public string Text;
            public SceneLine(string speakerId, string text) { SpeakerId = speakerId; Text = text; }
        }

        private sealed class NpcSceneDef
        {
            public string Id;
            public System.Func<QuestManager, bool> Condition;
            public SceneLine[] Lines;
        }

        private readonly Dictionary<string, Transform> _npcs = new();
        private readonly Dictionary<string, float> _lastPlayed = new();
        private NpcSceneDef[] _scenes;
        private float _nextCheckAt;
        private bool _playing;
        private Transform _player;
        private int _cursor;

        private void Start()
        {
            BuildScenes();
            CacheNpcs();
            _nextCheckAt = Time.unscaledTime + 10f;
        }

        private void CacheNpcs()
        {
            if (_npcs.Count > 0) return;
            string basePath = "TestIsland_NPCs/NPCs/";
            var map = new Dictionary<string, string>
            {
                { "elder", "NPC_Elder" }, { "healer", "NPC_Healer" }, { "gnida", "NPC_Gnida" },
                { "trader", "NPC_Trader" }, { "hunter1", "NPC_Hunter1" }, { "hunter2", "NPC_Hunter2" },
                { "peasant", "NPC_Peasant" }, { "hunterwife1", "NPC_HunterWife1" },
                { "hunterwife2", "NPC_HunterWife2" }, { "elderwife", "NPC_ElderWife" },
                { "peasantwife", "NPC_PeasantWife" }
            };
            foreach (var pair in map)
            {
                var go = GameObject.Find(basePath + pair.Value);
                if (go != null) _npcs[pair.Key] = go.transform;
            }
        }

        private void Update()
        {
            if (_playing) return;
            if (Time.unscaledTime < _nextCheckAt) return;
            if (DialogueRunner.IsDialogueActive || TestIslandGameplayBootstrap.HouseTalkRunning || WorldNoteOverlay.IsOpen)
                return;

            QuestManager qm = QuestManager.Instance;
            if (qm == null) return;
            if (_player == null)
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) _player = pc.transform;
            }
            if (_player == null) return;
            if (_npcs.Count == 0) CacheNpcs();
            if (_scenes == null) BuildScenes();

            _nextCheckAt = Time.unscaledTime + 3f;

            for (int attempt = 0; attempt < _scenes.Length; attempt++)
            {
                int index = (_cursor + attempt) % _scenes.Length;
                var scene = _scenes[index];
                if (scene == null || !scene.Condition(qm)) continue;
                if (_lastPlayed.TryGetValue(scene.Id, out float last) && Time.unscaledTime - last < 150f) continue;
                if (!CanPlayScene(scene)) continue;

                _cursor = (index + 1) % _scenes.Length;
                StartCoroutine(PlayScene(scene));
                return;
            }
            _nextCheckAt = Time.unscaledTime + 8f;
        }

        private bool CanPlayScene(NpcSceneDef scene)
        {
            if (_player == null || scene.Lines == null || scene.Lines.Length == 0) return false;
            var seen = new HashSet<string>();
            foreach (var line in scene.Lines)
            {
                if (line == null || string.IsNullOrEmpty(line.SpeakerId) || seen.Contains(line.SpeakerId)) continue;
                seen.Add(line.SpeakerId);
                if (!_npcs.TryGetValue(line.SpeakerId, out var tr) || tr == null || !tr.gameObject.activeInHierarchy)
                    return false;
                if (Vector3.Distance(_player.position, tr.position) > 46f) return false;
            }
            return seen.Count > 0;
        }

        private IEnumerator PlayScene(NpcSceneDef scene)
        {
            _playing = true;
            _lastPlayed[scene.Id] = Time.unscaledTime;
            foreach (var line in scene.Lines)
            {
                while (DialogueRunner.IsDialogueActive || TestIslandGameplayBootstrap.HouseTalkRunning || WorldNoteOverlay.IsOpen)
                    yield return null;
                if (_npcs.TryGetValue(line.SpeakerId, out var speaker) && speaker != null && speaker.gameObject.activeInHierarchy)
                {
                    TestIslandGameplayBootstrap.Overhead(speaker.gameObject, line.Text, 2.9f);
                }
                yield return new WaitForSecondsRealtime(1.95f);
                if (_npcs.TryGetValue(line.SpeakerId, out var speaker2) && speaker2 != null && !speaker2.gameObject.activeInHierarchy)
                    break;
            }
            _playing = false;
            _nextCheckAt = Time.unscaledTime + 45f;
        }

        private void BuildScenes()
        {
            _scenes = new[]
            {
                new NpcSceneDef
                {
                    Id = "hunter1_hunter2_knife_before",
                    Condition = qm => !qm.GetFlag("knife_returned") && !qm.GetFlag("sheep_case_truth") &&
                                      !qm.GetFlag("sheep_case_framed_hunter2") &&
                                      !qm.GetFlag("hunter1_dead") && !qm.GetFlag("hunter2_dead"),
                    Lines = new[]
                    {
                        new SceneLine("hunter2", "Слышал, Крестьянин на весь двор орёт, будто я его овцу зарезал. Я ему долг отдал, всё до монетки!"),
                        new SceneLine("hunter1", "Долг-то отдал, а осадочек у него остался. Ты бы с ним поговорил по-людски."),
                        new SceneLine("hunter2", "Поговорил? Он на меня волком смотрит, а я, выходит, ещё и виноват! Вот ведь дела… А у тебя-то что? Сам не свой ходишь."),
                        new SceneLine("hunter1", "Нож я потерял. На болоте, когда к Роще ходил. Без ножа как без рук. Да ещё сын захворал…"),
                        new SceneLine("hunter2", "Эх… И у тебя беда, и у меня. А тут ещё волки в лесу. Вот бы служитель пришёл да порядок навёл — хоть какой-никакой.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "hunter1_hunter2_sheep_truth",
                    Condition = qm => qm.GetFlag("sheep_case_truth") && !qm.GetFlag("hunter1_dead") && !qm.GetFlag("hunter2_dead"),
                    Lines = new[]
                    {
                        new SceneLine("hunter2", "Ну, Охотник 1, слышал? Гнида, выходит, овцу-то порешил! А Крестьянин на меня бочку катил."),
                        new SceneLine("hunter1", "Слышал. Крестьянин уже извинялся перед тобой?"),
                        new SceneLine("hunter2", "Извинялся… Да я на него зла не держу. Скажи спасибо служителю — это он разобрался, а то быть бы мне ворами на всю деревню."),
                        new SceneLine("hunter1", "Служитель, значит… А я-то думал, ты за правду пришёл, а ты и впрямь за правду. Ну, коли что — я в долгу."),
                        new SceneLine("hunter2", "И я! Ты только скажи: за овцу — спасибо, а за волков, коли позовёшь, — мы с тобой.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "hunter1_hunter2_sheep_framed",
                    Condition = qm => qm.GetFlag("sheep_case_framed_hunter2") && !qm.GetFlag("hunter1_dead") && !qm.GetFlag("hunter2_dead"),
                    Lines = new[]
                    {
                        new SceneLine("hunter2", "Слышал, что служитель-то удумал? Будто я овцу Крестьянина зарезал! Я ему долг отдал, а он мне — такое."),
                        new SceneLine("hunter1", "Может, он разобрался так. Не с пустого же места."),
                        new SceneLine("hunter2", "Не с пустого?! Да Крестьянин на меня зубами скрипит с той ссоры — вот и всё «следствие»! А служитель поверил, не стал разбираться."),
                        new SceneLine("hunter1", "Тихо ты. Служитель, может, и ошибся, да зла не желал. Однако ж вышло не по-людски."),
                        new SceneLine("hunter2", "Не по-людски… Ну да. С волками коли пойдёт — я с ним не пойду. И ты не ходи, Охотник 1."),
                        new SceneLine("hunter1", "Ты не горячись. Я сам решу. Но доверия у него теперь мало — это верно.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "hunter1_hunter2_wolf_plan",
                    Condition = qm => qm.GetFlag("knife_returned") && qm.GetFlag("sheep_case_truth") &&
                                      !qm.GetFlag("sheep_case_framed_hunter2") && !qm.GetFlag("wolf_hunt_resolved") &&
                                      !qm.GetFlag("hunter1_dead") && !qm.GetFlag("hunter2_dead"),
                    Lines = new[]
                    {
                        new SceneLine("hunter2", "Нож-то у тебя теперь есть, а овца — не наша работа. Может, и волков навестим? А то они в Глухом лесу совсем осмелели."),
                        new SceneLine("hunter1", "Их там штук пять, не меньше. Против стаи не попрёшь. Но если служитель поможет — отчего ж не попробовать."),
                        new SceneLine("hunter2", "Служитель-то? Он вон какой — в балахоне или кожанке разгуливает, стало быть, не робкого десятка. Может, и поможет."),
                        new SceneLine("hunter1", "Ты не шути. Волки — не овцы. Коли идти, так с уговором: в лесу не расходиться, друг друга прикрывать."),
                        new SceneLine("hunter2", "Да я разве против? Только сыну твоему от этого легче не станет. Ты бы дома сидел, коли что."),
                        new SceneLine("hunter1", "Дома сидеть — сына не вылечить. А волков прикончим — хоть одним горем меньше. Поговорим со служителем, коли позовёт.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "hunter2_elder_after_hunter1_dead",
                    Condition = qm => qm.GetFlag("wolf_hunt_resolved") && qm.GetFlag("hunter1_dead") && !qm.GetFlag("hunter2_dead"),
                    Lines = new[]
                    {
                        new SceneLine("elder", "Говори, как всё было. Только без прикрас."),
                        new SceneLine("hunter2", "Волков перебили… а Охотника 1 мы не досчитались. Он вперёд полез, а стая его и подмяла."),
                        new SceneLine("elder", "Не надо было его отпускать… У него сын болен, жена. Что я им скажу?"),
                        new SceneLine("hunter2", "Я сам скажу. Я с ним был, я и виноват. Не уберёг."),
                        new SceneLine("elder", "Ты не виноват, что волки — звери. А вот что не уберегли — это наша общая беда. Иди. Я сам схожу к жене его.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "hunter1_elder_after_hunter2_dead",
                    Condition = qm => qm.GetFlag("wolf_hunt_resolved") && qm.GetFlag("hunter2_dead") && !qm.GetFlag("hunter1_dead"),
                    Lines = new[]
                    {
                        new SceneLine("elder", "Ну, рассказывай, охотник. Как всё было?"),
                        new SceneLine("hunter1", "Волков перебили… а Охотника 2 мы не досчитались. Не надо было его отпускать. Он горячий был, вперёд полез — я не успел."),
                        new SceneLine("elder", "Горячий… Вот и доигрался. А я-то думал, авось обойдётся. Что ж теперь жене его скажем?"),
                        new SceneLine("hunter1", "Скажем, что он не струсил. Скажем, что волков больше в Глухом лесу нет. А больше и сказать нечего."),
                        new SceneLine("elder", "Правда твоя. Иди, Охотник 1. Я сам схожу к его жене — не тебе первому.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "hunterwife1_hunterwife2",
                    Condition = qm => !qm.GetFlag("child_healed") && !qm.GetFlag("sheep_case_truth") && !qm.GetFlag("sheep_case_framed_hunter2") &&
                                      !qm.GetFlag("hunter1_dead") && !qm.GetFlag("hunter2_dead"),
                    Lines = new[]
                    {
                        new SceneLine("hunterwife1", "Ох, сестрица… Сын мой совсем занемог. Лежит, горит, а я ничем помочь не могу."),
                        new SceneLine("hunterwife2", "Да ты потерпи, милая. Знахарь вернётся — поднимет. Он моего мужа от лихоманки вытянул, и твоего вытянет."),
                        new SceneLine("hunterwife1", "Вернулся бы… А то мой-то нож потерял, сам не свой ходит. Только и слышу: «Где нож, где нож»."),
                        new SceneLine("hunterwife2", "А мой-то всё на Крестьянина злится. Будто мой муж его овцу и зарезал! Да мой-то мужик горячий, да не вор."),
                        new SceneLine("hunterwife1", "Ох, беда за бедой… Ты бы хоть мужа-то своего успокоила. А я пойду — сыну надо травяной отвар сменить.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "elderwife_elder",
                    Condition = qm => qm.GetFlag("elder_at_village") && !qm.GetFlag("healer_killed") && !qm.GetFlag("elder_rewarded"),
                    Lines = new[]
                    {
                        new SceneLine("elderwife", "Опять хмурый сидишь, старик? Служитель-то вон по деревне ходит, порядок наводит."),
                        new SceneLine("elder", "Хмурый, потому как дел много. Мальчик Охотника 1 не поправился, знахаря нет, Гнида у врат, волки в лесу. А ты всё с пирогами да с языком."),
                        new SceneLine("elderwife", "С пирогами, между прочим, тоже польза: без них ты бы давно отощал и ворчать перестал. Ты служителю-то помоги, чем можешь, а не молчи в бороду."),
                        new SceneLine("elder", "Помогу, коли он дело сделает. Не люблю пустых слов. А как сделает — деревня в долгу не останется."),
                        new SceneLine("elderwife", "Вот и скажи ему это по-человечески, а не «ступай, служитель, не задерживайся». Эх, каменный ты человек, старик.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "peasant_peasantwife",
                    Condition = qm => !qm.GetFlag("sheep_case_truth") && !qm.GetFlag("sheep_case_framed_hunter2"),
                    Lines = new[]
                    {
                        new SceneLine("peasant", "Овца моя… Кормилица. А этот Охотник 2 ходит и делает вид, что не при делах!"),
                        new SceneLine("peasantwife", "Да ты потише, муж. Может, разобраться сначала? Нешто он один в деревне с ножом ходит."),
                        new SceneLine("peasant", "Разобраться? Мы с ним на днях из-за проигрыша поссорились! Он мне долг не отдавал, а теперь руки разводит: «Я порядочный»."),
                        new SceneLine("peasantwife", "Порядочный, порядочный… А ты-то у меня тоже хорош: раскричался на весь двор, а толку-то. Пришёл бы служитель — он бы и разобрался."),
                        new SceneLine("peasant", "Служитель? Ну да, пусть разберётся. А я ему все улики покажу: и тушу, и ноги отрезанные. Пусть только найдёт этого живодёра!")
                    }
                },
                new NpcSceneDef
                {
                    Id = "trader_elder",
                    Condition = qm => !qm.GetFlag("healer_killed"),
                    Lines = new[]
                    {
                        new SceneLine("elder", "Ну что, торговец, есть вести из Гильдии? Лекаря-то для мальчика можно сыскать?"),
                        new SceneLine("trader", "Всё не так скоро, уважаемый. Написал я в Гильдию, а ответа пока нет. Пока суд да дело — может, ваш знахарь отыщется. Или трава из Рощи понадобится."),
                        new SceneLine("elder", "Знахарь пропал. А трава… Ты бы не очень на неё надеялся. Старик травы не продаёт и чужих к ним не подпускает."),
                        new SceneLine("trader", "Так ведь запрета нет, уважаемый. А я человек торговый: где спрос — там и предложение. Найдутся люди — найдут и траву."),
                        new SceneLine("elder", "Ох, торговец… Ты бы хоть про мальчика подумал, а не только про барыш."),
                        new SceneLine("trader", "Так я и думаю, уважаемый: написал я в Гильдию, а лекарь — он тоже денег стоит. Всё в этом мире стоит, даже доброта.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "trader_gnida_village",
                    Condition = qm => qm.GetFlag("healer_killed") && qm.GetFlag("gnida_in_village") &&
                                      !qm.GetFlag("gnida_dead_before_enlightenment") && !qm.GetFlag("gnida_killed_after_enlightenment"),
                    Lines = new[]
                    {
                        new SceneLine("gnida", "Торговец… Ты писал в Гильдию? Про лекаря для мальчика?"),
                        new SceneLine("trader", "Написал, написал. Только ты, Гнида, не стой над душой, а то покупатели пугаются. И не смотри так, будто сейчас душить начнёшь."),
                        new SceneLine("gnida", "Не буду. Я… я раньше много чего мог. Теперь не буду. Скажи, что ещё сделать, чтобы мальчику помочь."),
                        new SceneLine("trader", "Для начала — вот, отнеси мешок к лавке. Да смотри не урони. А я пока подумаю, кому ещё написать: у Гильдии лекари дорогие, но если скинуться всем островом…"),
                        new SceneLine("gnida", "Я отработаю. Сколько надо — столько и отработаю. Я не за деньги — я за мальчика."),
                        new SceneLine("trader", "Вот ведь дела… Вчера с луком у врат стоял, сегодня мешки носит. А я-то, грешный, всё наживу считаю. Ладно, Гнида, будет тебе работа.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "gnida_hunterwife1_help",
                    Condition = qm => qm.GetFlag("healer_killed") && qm.GetFlag("gnida_in_village") &&
                                      !qm.GetFlag("hunter1_dead") &&
                                      !qm.GetFlag("gnida_dead_before_enlightenment") && !qm.GetFlag("gnida_killed_after_enlightenment"),
                    Lines = new[]
                    {
                        new SceneLine("gnida", "Я… принёс воды. И травы. Торговец сказал, отвар из них жар сбивает."),
                        new SceneLine("hunterwife1", "Ох… Спасибо, конечно. Только не знаю, как тебя и звать-то. Ты ж у врат стоял, кричал, к себе не подпускал."),
                        new SceneLine("gnida", "Не надо меня звать. Я не заслужил. Просто скажи, что ещё нужно — я принесу. Мальчику — всё, что смогу."),
                        new SceneLine("hunterwife1", "Ох, горе-то какое… Все-то вы, мужики, с оружием да с обидой, а дитё страдает. Ладно. Поставь воду вон туда. И травы давай — я отвар сварю."),
                        new SceneLine("gnida", "Я на крыльце посижу. Если что — позови. Я не уйду.")
                    }
                },
                new NpcSceneDef
                {
                    Id = "hunter1_hunterwife1_family",
                    Condition = qm => !qm.GetFlag("child_healed") && !qm.GetFlag("hunter1_dead") && !qm.GetFlag("healer_killed"),
                    Lines = new[]
                    {
                        new SceneLine("hunterwife1", "Как сын-то, легче ему? Или всё так же горит?"),
                        new SceneLine("hunter1", "Всё так же. Травы не помогают. Знахаря бы найти — он бы поднял."),
                        new SceneLine("hunterwife1", "А ты бы не ходил в лес-то, а? Волки там, да и нож ты потерял. Что я одна с сыном делать буду?"),
                        new SceneLine("hunter1", "Не пойду я никуда. Пока сын не поправится — я от него не отойду. А служитель, коли что, знахаря сыщет."),
                        new SceneLine("hunterwife1", "Дай-то боги. Ты бы поел хоть, а то ходишь чёрнее тучи.")
                    }
                }
            };
        }
    }
}
