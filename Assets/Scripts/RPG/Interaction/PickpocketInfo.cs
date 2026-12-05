using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Правила воровства для NPC. Данные о предметах — в ContainerBase на том же объекте.
    /// </summary>
    [RequireComponent(typeof(ContainerBase))]
    public class PickpocketInfo : MonoBehaviour
    {
        [Header("State")]
        public bool IsSleeping = false;

        [HideInInspector] public float LastPickpocketEndTime = -999f;

        private ContainerBase _container;

        public ContainerBase Container
        {
            get
            {
                if (_container == null) _container = GetComponent<ContainerBase>();
                return _container;
            }
        }

        public bool HasRecentAttempt(float cooldown)
        {
            return (Time.time - LastPickpocketEndTime) < cooldown;
        }

        // Слоты, доступные для воровства (CanSteal + не IsEquipped)
        public List<ContainerSlot> GetStealableSlots()
        {
            return Container.GetSlotsFor(s => s.CanSteal && !s.IsEmpty && !s.IsEquipped);
        }

        // Слоты надетого (IsEquipped)
        public List<ContainerSlot> GetEquippedSlots()
        {
            return Container.GetSlotsFor(s => s.IsEquipped && !s.IsEmpty);
        }
    }
}