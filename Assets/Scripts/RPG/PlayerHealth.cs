using System;
using UnityEngine;

namespace Game.RPG
{
    [RequireComponent(typeof(PlayerStats))]
    public class PlayerHealth : MonoBehaviour, ISaveable
    {
        [SerializeField] private float currentHealth;
        private PlayerStats _stats;
        private float _lastMaxHealth;
        private PlayerController _playerController;

        public event Action<float, float> OnHealthChanged; // (current, max)
        public event Action OnDeath;
        public event Action OnDamaged;

        private float _lastDamageTime = -999f;
        [SerializeField] private float invulnerabilityDuration = 0.5f;

        private Coroutine _healCoroutine;

        public float CurrentHealth => currentHealth;
        public float MaxHealth => _stats.GetStat(StatType.HealthMax);
        public bool IsDead => currentHealth <= 0;

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
        }

        private void Start()
        {
            _lastMaxHealth = MaxHealth;
            currentHealth = MaxHealth;
            NotifyHealthChanged();
        }

        private void OnEnable()
        {
            if (_stats != null) _stats.OnStatChanged += HandleStatChanged;
        }

        private void OnDisable()
        {
            if (_stats != null) _stats.OnStatChanged -= HandleStatChanged;
        }

        private PlayerController GetPlayerController()
        {
            if (_playerController == null) _playerController = FindFirstObjectByType<PlayerController>();
            return _playerController;
        }

        private void HandleStatChanged(StatType stat, float newValue)
        {
            if (stat == StatType.HealthMax)
            {
                float delta = newValue - _lastMaxHealth;
                if (delta > 0) currentHealth += delta;
                _lastMaxHealth = newValue;
                currentHealth = Mathf.Clamp(currentHealth, 0, MaxHealth);
                NotifyHealthChanged();
            }
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0) return;
            if (Time.time < _lastDamageTime + invulnerabilityDuration) return;

            var pc = GetPlayerController();

            // Неуязвимость во время переката (i-frames)
            if (pc != null && pc.IsRollInvulnerable)
            {
                Debug.Log("[Defense] Урон проигнорирован: i-frames переката.");
                return;
            }

            // Блок: полностью поглощает урон за стамину. Если стамины не хватило — блок пробит.
            if (pc != null && pc.IsBlocking)
            {
                bool absorbed = pc.TryBlockDamage();
                if (absorbed) return;
                // блок пробит: урон проходит дальше
            }

            _lastDamageTime = Time.time;
            currentHealth = Mathf.Max(currentHealth - amount, 0);
            NotifyHealthChanged();
            OnDamaged?.Invoke();
            RpgAudio.PlayHit(transform.position, 0.72f);

            if (IsDead)
            {
                if (_healCoroutine != null)
                {
                    StopCoroutine(_healCoroutine);
                    _healCoroutine = null;
                }

                RpgAudio.PlayDeath(transform.position);
                OnDeath?.Invoke();
            }
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0) return;
            currentHealth = Mathf.Min(currentHealth + amount, MaxHealth);
            NotifyHealthChanged();
        }

        private void NotifyHealthChanged() => OnHealthChanged?.Invoke(currentHealth, MaxHealth);

        // ==========================================
        // ISaveable
        // ==========================================
        public string SaveKey => "PlayerHealth";

        public string CaptureState()
        {
            return JsonUtility.ToJson(new HealthData { Health = currentHealth });
        }

        public void RestoreState(string json)
        {
            var data = JsonUtility.FromJson<HealthData>(json);
            if (data != null)
            {
                _lastMaxHealth = MaxHealth;
                currentHealth = Mathf.Clamp(data.Health, 0f, MaxHealth);
                NotifyHealthChanged();
            }
        }

        [Serializable]
        private class HealthData { public float Health; }

        public void HealOverTime(float totalAmount, float duration)
        {
            if (IsDead || totalAmount <= 0) return;

            if (_healCoroutine != null) StopCoroutine(_healCoroutine);
            _healCoroutine = StartCoroutine(HealRoutine(totalAmount, duration));
        }

        private System.Collections.IEnumerator HealRoutine(float totalAmount, float duration)
        {
            float amountPerSecond = totalAmount / duration;
            float timeElapsed = 0f;

            while (timeElapsed < duration && !IsDead && currentHealth < MaxHealth)
            {
                float amountToHeal = amountPerSecond * Time.deltaTime;
                Heal(amountToHeal);
                timeElapsed += Time.deltaTime;
                yield return null;
            }
            _healCoroutine = null;
        }
    }
}
