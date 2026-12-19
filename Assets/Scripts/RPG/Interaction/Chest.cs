using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    public class Chest : ContainerBase, IInteractable
    {
        [Header("Chest Default Loot")]
        [SerializeField] private List<ItemDataSO> _startLoot = new();
        [SerializeField] private List<int> _startAmounts = new();
        [SerializeField] private string interactionText = "Открыть сундук";

        private bool _initialized = false;

        private void Awake()
        {
            if (_initialized) return;
            _initialized = true;

            if (_slots.Count == 0 && _startLoot.Count > 0)
            {
                for (int i = 0; i < _startLoot.Count; i++)
                {
                    if (_startLoot[i] == null) continue;
                    int amount = i < _startAmounts.Count ? _startAmounts[i] : 1;

                    var slot = new ContainerSlot(_startLoot[i], amount);
                    slot.CanSteal = true;
                    slot.CanTrade = false;
                    slot.CanLoot = true;
                    _slots.Add(slot);
                }
            }
        }

        protected override void ApplyDefaultFlags(ContainerSlot slot)
        {
            slot.CanSteal = true;
            slot.CanTrade = false;
            slot.CanLoot = true;
        }

        // 🛠 ВОЗВРАЩАЕМ IInteractable
        public string GetInteractionText()
        {
            return string.IsNullOrWhiteSpace(interactionText) ? "Открыть сундук" : interactionText;
        }

        public void Interact(GameObject interactor)
        {
            if (ContainerUI.Instance != null)
                ContainerUI.Instance.Open(this);
        }
    }
}