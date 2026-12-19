using System.Collections;
using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>Мировые проверки Скрытности у врат: подслушивание Гниды и скрытный проход мимо него.</summary>
    public sealed class TestIslandStealthPoint : MonoBehaviour, IInteractable
    {
        public enum PointMode
        {
            Eavesdrop,
            GateSneak
        }

        [SerializeField] private PointMode mode = PointMode.Eavesdrop;
        [SerializeField] private string interactionText = "Подслушать";
        [SerializeField] private string labelText = "";
        [SerializeField] private float labelHeight = 1.6f;
        [SerializeField] private float statThreshold = 3f;
        [SerializeField] private Transform destination;
        [SerializeField] private GameObject gnidaNpc;

        private TestIslandNpcOverhead _overhead;

        private static readonly string[] OverheardPhrases =
        {
            "Паскуда… Отомщу… Подлость… Знахарь — лжец!",
            "Он говорил, что вылечит. Он говорил! А Паскуда… Паскуда не вернулся.",
            "Я видел сон… голос… Он сказал, что я должен… Я должен отомстить.",
            "Ты слышишь, Паскуда? Я пришёл. Я не бросил тебя."
        };

        public string GetInteractionText() => interactionText;

        private void Start()
        {
            if (!string.IsNullOrWhiteSpace(labelText))
            {
                _overhead = GetComponent<TestIslandNpcOverhead>();
                if (_overhead == null) _overhead = gameObject.AddComponent<TestIslandNpcOverhead>();
                _overhead.Offset = new Vector3(0f, labelHeight, 0f);
                _overhead.ShowPersistent(labelText);
            }
            if (gnidaNpc == null)
                gnidaNpc = GameObject.Find("TestIsland_NPCs/NPCs/NPC_Gnida");
        }

        public void Interact(GameObject interactor)
        {
            if (WorldNoteOverlay.IsOpen || DialogueRunner.IsDialogueActive) return;

            QuestManager qm = QuestManager.Instance;
            if (qm == null) return;

            if (mode == PointMode.Eavesdrop)
                HandleEavesdrop(qm);
            else
                HandleGateSneak(qm, interactor);
        }

        private void HandleEavesdrop(QuestManager qm)
        {
            if (!IsGnidaMad(qm) || gnidaNpc == null || !gnidaNpc.activeInHierarchy)
            {
                Toast("Здесь уже тихо.");
                return;
            }

            if (qm.GetFlag("gnida_overheard"))
            {
                StartCoroutine(ShowOverheadSequence());
                return;
            }

            if (GetStealth() >= statThreshold)
            {
                qm.SetFlag("gnida_overheard");
                StartCoroutine(ShowOverheadSequence());
            }
            else
            {
                TestIslandGameplayBootstrap.Overhead(gnidaNpc, "Кто там?! Выходи, не то стрелу пущу!", 4f);
                StartCoroutine(HandleFailedStealth(qm));
            }
        }

        private void HandleGateSneak(QuestManager qm, GameObject interactor)
        {
            if (IsGnidaMad(qm))
            {
                if (IsEquipped(interactor, "healer_robe") || IsEquipped(interactor, "paskuda_jacket"))
                {
                    Toast("В облике мимо врат не проскользнуть.");
                    return;
                }

                if (qm.GetFlag("gate_sneaked_past"))
                {
                    Teleport(interactor);
                    return;
                }

                if (GetStealth() >= statThreshold)
                {
                    qm.SetFlag("gate_sneaked_past");
                    Teleport(interactor);
                    Toast("Ты бесшумно проскальзываешь мимо Гниды к вратам Рощи.");
                }
                else
                {
                    if (gnidaNpc != null)
                        TestIslandGameplayBootstrap.Overhead(gnidaNpc, "Кто там?! Выходи!", 4f);
                    StartCoroutine(HandleFailedStealth(qm));
                }
                return;
            }

            Teleport(interactor);
            Toast("Врата свободны — можно пройти.");
        }

        private IEnumerator ShowOverheadSequence()
        {
            if (gnidaNpc == null) yield break;
            foreach (string phrase in OverheardPhrases)
            {
                while (DialogueRunner.IsDialogueActive) yield return null;
                TestIslandGameplayBootstrap.Overhead(gnidaNpc, phrase, 3.2f);
                yield return new WaitForSecondsRealtime(2.4f);
            }
        }

        private IEnumerator HandleFailedStealth(QuestManager qm)
        {
            // Если игрок остался рядом с Гнидой и не ушёл — начинается бой (упрощённо разрешается победой игрока).
            yield return new WaitForSecondsRealtime(3.2f);
            if (QuestOrPlayerMissing()) yield break;
            GameObject player = GameObject.Find("Player");
            if (player == null || gnidaNpc == null) yield break;
            if (DialogueRunner.IsDialogueActive || WorldNoteOverlay.IsOpen) yield break;
            if (!IsGnidaMad(qm)) yield break;

            Vector3 a = player.transform.position;
            Vector3 b = gnidaNpc.transform.position;
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            if (dx * dx + dz * dz > 11f * 11f)
                yield break; // игрок ушёл из зоны видимости — боя нет

            TestIslandGameplayBootstrap.Overhead(gnidaNpc, "Ну всё, держись!", 3f);
            Toast("Гнида бросается в бой!");
            yield return new WaitForSecondsRealtime(1.2f);
            if (qm == null || qm.GetFlag("gnida_dead_before_enlightenment") || qm.GetFlag("healer_killed"))
                yield break;
            QuestManager.Instance.SetFlag("gnida_dead_before_enlightenment");
            Toast("Ты одолеваешь Гниду в короткой схватке.");
        }

        private bool QuestOrPlayerMissing()
        {
            return QuestManager.Instance == null || GameObject.Find("Player") == null;
        }

        private bool IsGnidaMad(QuestManager qm)
        {
            if (qm == null || gnidaNpc == null || !gnidaNpc.activeInHierarchy) return false;
            return !qm.GetFlag("gnida_dead_before_enlightenment") &&
                   !qm.GetFlag("gnida_killed_after_enlightenment") &&
                   !qm.GetFlag("healer_killed");
        }

        private float GetStealth()
        {
            PlayerStats stats = FindFirstObjectByType<PlayerStats>();
            return stats != null ? stats.GetStat(StatType.Stealth) : 0f;
        }

        private static bool IsEquipped(GameObject player, string itemId)
        {
            PlayerInventory inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
            if (inventory == null) return false;
            foreach (var slot in inventory.Slots)
            {
                if (slot == null || slot.Item == null) continue;
                if (slot.EquippedSlot == EquipmentType.None) continue;
                if (string.Equals(slot.Item.ItemId, itemId, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void Teleport(GameObject interactor)
        {
            if (destination == null) return;
            GameObject playerGo = interactor != null && interactor.GetComponent<PlayerController>() != null
                ? interactor
                : GameObject.Find("Player");
            if (playerGo == null) return;

            Rigidbody rb = playerGo.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = destination.position;
                rb.rotation = destination.rotation;
            }
            playerGo.transform.SetPositionAndRotation(destination.position, destination.rotation);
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
