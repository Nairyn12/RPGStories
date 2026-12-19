using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    public sealed class TestIslandChildBed : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactionText = "Осмотреть ребёнка";
        [SerializeField] private string labelText = "Постель ребёнка";
        [SerializeField] private float labelHeight = 1.5f;

        private const string PreHealText =
            "Мальчик лежит под тёплым одеялом: лицо бледное, губы пересохли. Жар не спадает. Рядом — пустые склянки из-под трав.";
        private const string PostHealText =
            "Мальчик спит ровно, жар спал. На щеках появился румянец. Рядом сидит Знахарь и перебирает травы.";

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

            if (qm.GetFlag("child_healed"))
            {
                Toast(PostHealText);
                return;
            }

            if (qm.GetFlag("healer_killed"))
            {
                Toast(PreHealText);
                return;
            }

            if (qm.GetFlag("healer_returned"))
            {
                qm.ReportEvent("child_healed");
                Toast("Знахарь хлопочет у постели: жар спадает. Мальчик будет жить.");
                return;
            }

            Toast(PreHealText);
        }

        private static void Toast(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            if (ModalManager.Instance != null)
                ModalManager.Instance.ShowToast(message, ToastKind.Info);
            else
                Debug.Log("[TestIsland] " + message);
        }
    }
}
