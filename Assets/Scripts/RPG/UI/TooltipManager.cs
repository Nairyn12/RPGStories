using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class TooltipManager : MonoBehaviour
    {
        public static TooltipManager Instance { get; private set; }

        [SerializeField] private GameObject tooltipPanel;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI descText;
        [SerializeField] private TextMeshProUGUI statsText;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            HideTooltip();
        }

        public void ShowTooltip(ItemDataSO item, Vector2 position)
        {
            ShowTooltip(item, position, null);
        }

        public void ShowTooltip(ItemDataSO item, Vector2 position, string statusLine)
        {
            if (item == null || tooltipPanel == null) return;

            tooltipPanel.SetActive(true);
            titleText.text = item.ItemName;
            descText.text = item.Description;

            statsText.text = "";
            if (item is ArmorItemSO armor)
            {
                foreach (var mod in armor.Modifiers)
                    statsText.text += $"{mod.Stat}: +{mod.Value}\n";
            }
            else if (item is WeaponItemSO weapon)
            {
                statsText.text += $"Урон: {weapon.BaseDamage}\n";
            }

            if (!string.IsNullOrEmpty(statusLine))
                statsText.text += statusLine + "\n";

            PlaceTooltip(position);
        }

        public void ShowSkillTooltip(SkillDefinitionSO skill, PlayerStats stats, Vector2 position)
        {
            if (skill == null || tooltipPanel == null) return;

            tooltipPanel.SetActive(true);
            titleText.text = string.IsNullOrEmpty(skill.DisplayName) ? skill.SkillId : skill.DisplayName;
            descText.text = string.IsNullOrEmpty(skill.Description) ? "Описание отсутствует." : skill.Description;

            int current = stats != null ? stats.GetBaseSkillValue(skill.SkillId) : 0;

            statsText.text = $"Уровень: {current}/{skill.MaxValue}\n";
            statsText.text += current >= skill.MaxValue ? "Максимум\n" : "Следующий: 1 ОП\n";
            statsText.text += skill.RequiresTeacher ? "Требуется учитель" : "Можно изучить самостоятельно";

            PlaceTooltip(position);
        }

        private void PlaceTooltip(Vector2 position)
        {
            // Двигаем панель (небольшой отступ от курсора) и держим её в пределах экрана
            var rt = tooltipPanel.transform as RectTransform;
            if (rt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

                var canvas = tooltipPanel.GetComponentInParent<Canvas>();
                float scale = canvas != null ? canvas.scaleFactor : 1f;
                Vector2 size = rt.rect.size * scale;

                Vector2 pos = position + new Vector2(20f, -20f);
                pos.x = Mathf.Clamp(pos.x, 0f, Mathf.Max(0f, Screen.width - size.x));
                pos.y = Mathf.Clamp(pos.y, Mathf.Min(size.y, Screen.height), Screen.height);

                tooltipPanel.transform.position = pos;
            }
            else
            {
                tooltipPanel.transform.position = position + new Vector2(20, -20);
            }
        }

        public void HideTooltip()
        {
            if (tooltipPanel != null) tooltipPanel.SetActive(false);
        }
    }
}
