using System;
using UnityEngine;

namespace Game.RPG
{
    [RequireComponent(typeof(ContainerBase))]
    public class MerchantInfo : MonoBehaviour, ISaveable
    {
        [Header("Faction & Settings")]
        public FactionDataSO Faction;

        [Header("Starting Stats")]
        public int StartGold = 500;
        [Tooltip("Требуемый навык Убеждения для покупки уникальных вещей")]
        public int RequiredPersuasionForUnique = 5;

        private int _currentGold;
        private ContainerBase _container;

        public int CurrentGold => _currentGold;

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
            _currentGold = StartGold;
        }

        public void AddGold(int amount) { _currentGold += amount; }
        public void RemoveGold(int amount) { _currentGold = Mathf.Max(0, _currentGold - amount); }

        // ==== ISaveable ====
        public string SaveKey => $"Merchant_{gameObject.name}";

        [Serializable]
        private class SaveData
        {
            public int Gold;
        }

        public string CaptureState()
        {
            return JsonUtility.ToJson(new SaveData { Gold = _currentGold });
        }

        public void RestoreState(string json)
        {
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data != null)
            {
                _currentGold = data.Gold;
            }
        }
    }
}