using System.Collections;
using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>Шлюз перед диалогом: блокирует разговор со Старостой в пути и запускает ветки Кожанки у Гниды.</summary>
    public sealed class TestIslandNpcDialogueGate : MonoBehaviour, IDialogueGate
    {
        [SerializeField] private string npcId = "";
        private bool _pendingJacketFight;

        public bool CanInteract(GameObject interactor)
        {
            var qm = QuestManager.Instance;
            if (qm == null) return true;

            if (npcId == "elder")
            {
                if (TestIslandGameplayBootstrap.HouseTalkRunning) return false;
                if (qm.GetFlag("elder_on_way") && !qm.GetFlag("elder_at_village"))
                    return false;
                return true;
            }

            if (npcId == "healer")
            {
                if (qm.GetFlag("healer_killed")) return false;
                if (TestIslandGameplayBootstrap.HouseTalkRunning) return false;
                return true;
            }

            if (npcId == "gnida")
            {
                if (qm.GetFlag("gnida_dead_before_enlightenment") ||
                    qm.GetFlag("gnida_killed_after_enlightenment"))
                    return false;

                if (qm.GetFlag("healer_killed"))
                    return true;

                if (IsEquipped(interactor, "healer_robe"))
                    return true;

                if (!IsEquipped(interactor, "paskuda_jacket"))
                    return true;

                // Ветка Кожанки Паскуды: третий подход — сразу бой без окна диалога.
                if (qm.GetFlag("gnida_jacket_seen_twice"))
                {
                    _pendingJacketFight = true;
                    return false;
                }

                if (!qm.GetFlag("gnida_jacket_seen_once"))
                    TestIslandGameplayBootstrap.Overhead(gameObject, "Паскуда?.. Это ты? Но я сам… я сам видел…", 5f);
                else
                    TestIslandGameplayBootstrap.Overhead(gameObject, "Ты… опять? Но этого не может быть…", 5f);
                return true;
            }

            return true;
        }

        public void OnInteractionBlocked(GameObject interactor)
        {
            if (npcId == "elder")
            {
                if (TestIslandGameplayBootstrap.HouseTalkRunning) return;
                TestIslandGameplayBootstrap.Overhead(gameObject, "Вернусь в деревню — поговорим", 3f);
                return;
            }

            if (npcId == "gnida" && _pendingJacketFight)
            {
                _pendingJacketFight = false;
                TestIslandGameplayBootstrap.Overhead(gameObject, "Хватит! Я не верю тебе, призрак! Паскуда мёртв — и ты не он!", 4f);
                StartCoroutine(ResolveThirdJacketFight());
            }
        }

        private IEnumerator ResolveThirdJacketFight()
        {
            yield return new WaitForSecondsRealtime(1.25f);
            var qm = QuestManager.Instance;
            if (qm == null) yield break;
            if (qm.GetFlag("gnida_dead_before_enlightenment") || qm.GetFlag("healer_killed")) yield break;
            qm.SetFlag("gnida_jacket_fight_started");
            qm.SetFlag("gnida_deceived");
            qm.SetFlag("gnida_dead_before_enlightenment");
            TestIslandGameplayBootstrap.Overhead(gameObject, "Гнида бросается на тебя — но ты оказываешься быстрее.", 4f);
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
    }
}
