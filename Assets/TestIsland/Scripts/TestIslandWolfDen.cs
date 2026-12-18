using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>Логово волков в Глухом лесу: осмотр и разрешение охоты по флагам согласия.</summary>
    public sealed class TestIslandWolfDen : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactionText = "Осмотреть логово";
        [SerializeField] private string labelText = "Логово волков";
        [SerializeField] private float labelHeight = 1.8f;

        private const string DenDescription =
            "Логово в овраге: кости, клочья шерсти, тяжёлый запах зверя. В траве — свежие следы, не меньше пяти волков.";

        public string GetInteractionText() => interactionText;

        private void Start()
        {
            if (string.IsNullOrWhiteSpace(labelText)) return;
            var overhead = GetComponent<TestIslandNpcOverhead>();
            if (overhead == null) overhead = gameObject.AddComponent<TestIslandNpcOverhead>();
            overhead.Offset = new Vector3(0f, labelHeight, 0f);
            overhead.ShowPersistent(labelText);
        }

        public void Interact(GameObject interactor)
        {
            if (WorldNoteOverlay.IsOpen || DialogueRunner.IsDialogueActive) return;
            QuestManager qm = QuestManager.Instance;
            if (qm == null) return;

            if (qm.GetFlag("wolf_hunt_agreed") && !qm.GetFlag("wolf_hunt_resolved"))
            {
                ResolveHunt(qm);
                return;
            }

            WorldNoteOverlay.Show("Логово волков", DenDescription);
        }

        private void ResolveHunt(QuestManager qm)
        {
            bool solo = qm.GetFlag("wolf_hunt_solo");
            bool both = qm.GetFlag("wolf_hunt_with_both_hunters");
            bool h1only = qm.GetFlag("wolf_hunt_with_hunter1_only");
            bool h2only = qm.GetFlag("wolf_hunt_with_hunter2_only");
            bool standsBack = qm.GetFlag("wolf_hunt_player_stands_back");
            bool absent = qm.GetFlag("wolf_hunt_player_absent");

            bool h1Dead = false, h1Wounded = false, h2Dead = false, h2Wounded = false;

            if (!solo)
            {
                bool singleHunter = h1only || h2only;
                float deathChance = singleHunter && (absent || standsBack) ? (absent ? 0.20f : 0.05f) : 0f;
                float woundChance = both
                    ? (absent ? 0.15f : 0.05f)
                    : (absent ? 0.50f : (standsBack ? 0.40f : 0.10f));

                if (Random.value < deathChance)
                {
                    if (h1only) h1Dead = true;
                    else if (h2only) h2Dead = true;
                    else if (Random.value < 0.5f) h1Dead = true;
                    else h2Dead = true;
                }
                else if (Random.value < woundChance)
                {
                    if (h1only) h1Wounded = true;
                    else if (h2only) h2Wounded = true;
                    else if (Random.value < 0.5f) h1Wounded = true;
                    else h2Wounded = true;
                }
            }

            string summary;
            if (solo)
            {
                summary = "Ты один выслеживаешь волков у старого логова. Стая бросается на тебя — но ты оказываешься быстрее и опытнее. Когда всё стихает, волков больше нет.";
            }
            else if (h1Dead)
            {
                summary = "Волков перебили… а Охотника 1 мы не досчитались. Не надо было его отпускать. Как теперь сыну его в глаза смотреть?..";
            }
            else if (h2Dead)
            {
                summary = "Волков перебили… а Охотника 2 мы не досчитались. Не надо было его отпускать. Зря я не настоял, чтобы он дома остался.";
            }
            else if (h1Wounded)
            {
                summary = "Волков перебили, но Охотника 1 задели. Жить будет, а вот охотиться теперь… не знаю. Да и сын у него болен — как бы не слег обратно от переживаний.";
            }
            else if (h2Wounded)
            {
                summary = "Волков перебили, но Охотника 2 задели. Жить будет, а вот охотиться теперь… не знаю. Зато баек теперь на весь год.";
            }
            else if (standsBack)
            {
                summary = "Волков перебили, никого не задело. Ты хоть и не махал клинком, а всё ж рядом был. Спасибо, служитель.";
            }
            else if (absent)
            {
                summary = "Охотники справились без тебя: волков перебили, никого не задело. Спасибо на добром слове.";
            }
            else if (both)
            {
                summary = "Вы идёте на логово втроём. Охотники прикрывают друг друга, ты рубишь напропалую. Волки перебиты, никто из охотников не пострадал.";
            }
            else
            {
                summary = "Волков перебили, никого не задело. Вдвоём управились. Спасибо, служитель.";
            }

            if (h1Dead) qm.SetFlag("hunter1_dead");
            if (h1Wounded) qm.SetFlag("hunter1_wounded");
            if (h2Dead) qm.SetFlag("hunter2_dead");
            if (h2Wounded) qm.SetFlag("hunter2_wounded");
            if (h1Dead || h2Dead) qm.SetFlag("hunter_dead");
            else if (h1Wounded || h2Wounded) qm.SetFlag("hunter_wounded");

            qm.ReportEvent("wolf_hunt_resolved");
            WorldNoteOverlay.Show("Охота на волков", summary);
        }
    }
}
