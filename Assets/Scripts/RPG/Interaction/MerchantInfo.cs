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
        public int RequiredPersuasionForUnique = 5;

        private int _currentGold;
        private ContainerBase _container;

        public int CurrentGold => _currentGold;
        public event Action OnGoldChanged;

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
                Debug.LogError($"[MerchantInfo] {gameObject.name}: отсутствует ContainerBase!");
                enabled = false;
                return;
            }
            _currentGold = StartGold;
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            _currentGold += amount;
            OnGoldChanged?.Invoke();
        }

        public void RemoveGold(int amount)
        {
            if (amount <= 0) return;
            _currentGold = Mathf.Max(0, _currentGold - amount);
            OnGoldChanged?.Invoke();
        }

        public string SaveKey => $"Merchant_{gameObject.name}";

        [Serializable]
        private class SaveData { public int Gold; }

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
                OnGoldChanged?.Invoke();
            }
        }
    }
}