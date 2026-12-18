using System;
using UnityEngine;

namespace Game.RPG
{
    [RequireComponent(typeof(PlayerStats))]
    public class PlayerLeveling : MonoBehaviour, ISaveable
    {
        [SerializeField] private XpCurveSO xpCurve;
        [SerializeField] private int currentXp = 0;

        private PlayerStats _stats;

        public event Action<int, int> OnXpChanged;   // (current, required)
        public event Action<int> OnLevelUp;          // (newLevel)

        public int CurrentXp => currentXp;
        public int CurrentLevel => _stats != null ? _stats.Level : 1;
        public int MaxLevel => xpCurve ? xpCurve.MaxLevel : 99;
        public int XpForNextLevel => xpCurve ? xpCurve.GetXpForLevel(_stats.Level) : 100;
        public float XpProgress01 => XpForNextLevel > 0 ? Mathf.Clamp01((float)currentXp / XpForNextLevel) : 0f;

        private void Awake() => _stats = GetComponent<PlayerStats>();

        public void AddXp(int amount)
        {
            if (amount <= 0 || _stats.Level >= MaxLevel) return;
            currentXp += amount;

            while (_stats.Level < MaxLevel)
            {
                int required = xpCurve.GetXpForLevel(_stats.Level);
                if (currentXp < required) break;
                currentXp -= required;

                // 🛠 Начисляем очки по новым правилам
                int pointsToGrant = 2; // Обычный уровень
                int nextLevel = _stats.Level + 1;
                if (nextLevel % 10 == 0) pointsToGrant = 4; // Каждый 10-й
                else if (nextLevel % 5 == 0) pointsToGrant = 3; // Каждый 5-й

                _stats.LevelUp(pointsToGrant);
                OnLevelUp?.Invoke(_stats.Level);
            }

            if (_stats.Level >= MaxLevel) currentXp = 0;
            OnXpChanged?.Invoke(currentXp, XpForNextLevel);
        }

        // ==== ISaveable ====
        public string SaveKey => "PlayerLeveling";
        public string CaptureState() => JsonUtility.ToJson(new XpData { Xp = currentXp });
        public void RestoreState(string json)
        {
            var data = JsonUtility.FromJson<XpData>(json);
            if (data != null) { currentXp = Mathf.Max(0, data.Xp); OnXpChanged?.Invoke(currentXp, XpForNextLevel); }
        }
        [Serializable] private class XpData { public int Xp; }
    }
}