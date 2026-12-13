using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class PlayerHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerStamina stamina;
        [SerializeField] private PlayerLeveling leveling;
        [SerializeField] private PlayerMana mana;

        [Header("UI Elements")]
        [SerializeField] private Image healthFill;
        [SerializeField] private Image staminaFill;
        [SerializeField] private Image manaFill;
        [SerializeField] private Image xpFill;
        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private TextMeshProUGUI healthText;
        [SerializeField] private TextMeshProUGUI staminaText;
        [SerializeField] private TextMeshProUGUI manaText;
        [SerializeField] private TextMeshProUGUI xpText;

        private void Start()
        {
            // АВТОПОИСК
            if (health == null) health = FindFirstObjectByType<PlayerHealth>();
            if (stamina == null) stamina = FindFirstObjectByType<PlayerStamina>();
            if (leveling == null) leveling = FindFirstObjectByType<PlayerLeveling>();
            if (mana == null) mana = FindFirstObjectByType<PlayerMana>();

            if (health == null || stamina == null || leveling == null) return;

            // Подписываемся на события
            health.OnHealthChanged += UpdateHealth;
            stamina.OnStaminaChanged += UpdateStamina;
            leveling.OnXpChanged += UpdateXp;
            leveling.OnLevelUp += UpdateLevel;

            // Инициализируем при старте
            UpdateHealth(health.CurrentHealth, health.MaxHealth);
            UpdateStamina(stamina.CurrentStamina, stamina.MaxStamina);
            UpdateXp(leveling.CurrentXp, leveling.XpForNextLevel);
            UpdateLevel(leveling.MaxLevel > 0 ? leveling.CurrentXp : 1);

            mana.OnManaChanged += UpdateMana;
            UpdateMana(mana.CurrentMana, mana.MaxMana);
        }

        private void OnDestroy()
        {
            // Отписываемся, чтобы не было утечек памяти
            if (health != null) health.OnHealthChanged -= UpdateHealth;
            if (stamina != null) stamina.OnStaminaChanged -= UpdateStamina;
            if (leveling != null) leveling.OnXpChanged -= UpdateXp;
            if (leveling != null) leveling.OnLevelUp -= UpdateLevel;
            if (mana != null) mana.OnManaChanged -= UpdateMana;
        }

        private void UpdateHealth(float current, float max)
        {
            if (healthFill != null && max > 0f) healthFill.fillAmount = current / max;
            if (healthText != null)
                healthText.text = $"HP {Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
        }

        private void UpdateStamina(float current, float max)
        {
            if (staminaFill != null && max > 0f) staminaFill.fillAmount = current / max;
            if (staminaText != null)
                staminaText.text = $"ST {Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
        }

        private void UpdateMana(float current, float max)
        {
            if (manaFill != null && max > 0f) manaFill.fillAmount = current / max;
            if (manaText != null)
                manaText.text = $"MN {Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
        }

        private void UpdateXp(int current, int required)
        {
            if (xpFill != null && required > 0) xpFill.fillAmount = (float)current / required;
            if (xpText != null)
                xpText.text = $"XP {current}/{required}";
        }

        private void UpdateLevel(int newLevel)
        {
            var stats = health.GetComponent<PlayerStats>();
            if (stats != null && levelText != null) levelText.text = $"LVL {stats.Level}";
        }
    }
}