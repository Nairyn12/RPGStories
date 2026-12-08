using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [RequireComponent(typeof(ContainerBase))]
    public class PickpocketInfo : MonoBehaviour
    {
        [Header("State")]
        public bool IsSleeping = false;

        [Header("Runtime Penalty")]
        public float PenaltyLevel = 0f;
        private float _lastPenaltyUpdateTime;

        private ContainerBase _container;

        public ContainerBase Container
        {
            get
            {
                if (_container == null) _container = GetComponent<ContainerBase>();
                return _container;
            }
        }

        private void Awake()
        {
            _container = GetComponent<ContainerBase>();
            if (_container == null)
            {
                Debug.LogError($"[PickpocketInfo] {gameObject.name}: отсутствует ContainerBase!");
                enabled = false;
            }
            _lastPenaltyUpdateTime = Time.time;
        }

        // 🛠 Вычисляем затухание (1 в минуту) при обращении
        public void UpdatePenaltyDecay()
        {
            float timePassed = Time.time - _lastPenaltyUpdateTime;
            if (timePassed > 0)
            {
                float decay = timePassed / 60f; // 1 единица за 60 секунд
                PenaltyLevel = Mathf.Max(0f, PenaltyLevel - decay);
                _lastPenaltyUpdateTime = Time.time;
            }
        }

        public void AddPenalty(float amount)
        {
            UpdatePenaltyDecay(); // Сначала применяем старое затухание
            PenaltyLevel += amount;
            _lastPenaltyUpdateTime = Time.time;
        }

        public void SetPenalty(float amount)
        {
            PenaltyLevel = amount;
            _lastPenaltyUpdateTime = Time.time;
        }

        public List<ContainerSlot> GetStealableSlots()
        {
            return Container.GetSlotsFor(s => s.CanSteal && !s.IsEmpty && !s.IsEquipped);
        }

        public List<ContainerSlot> GetEquippedSlots()
        {
            return Container.GetSlotsFor(s => s.IsEquipped && !s.IsEmpty);
        }
    }
}