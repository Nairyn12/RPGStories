using System.Collections.Generic;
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
            ConfigureLayout();
            HideTooltip();
        }

        private void ConfigureLayout()
        {
            if (tooltipPanel == null) return;

            ResetTextLayout(titleText);
            ResetTextLayout(descText);
            ResetTextLayout(statsText);

            var layout = tooltipPanel.GetComponent<VerticalLayoutGroup>();
            if (layout == null) layout = tooltipPanel.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = tooltipPanel.GetComponent<ContentSizeFitter>();
            if (fitter == null) fitter = tooltipPanel.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private static void ResetTextLayout(TextMeshProUGUI text)
        {
            if (text == null) return;
            text.margin = Vector4.zero;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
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
            if (item is ArmorItemSO armor) AppendModifiers(armor.Modifiers);
            else if (item is HelmetItemSO helmet) AppendModifiers(helmet.Modifiers);
            else if (item is ShieldItemSO shield) AppendModifiers(shield.Modifiers);
            else if (item is RingItemSO ring) AppendModifiers(ring.Modifiers);
            else if (item is WeaponItemSO weapon) statsText.text += $"Урон: {weapon.BaseDamage}\n";
            else if (item is AmmoItemSO ammo) statsText.text += $"Урон: {ammo.BaseDamage}\n";

            if (!string.IsNullOrEmpty(statusLine))
                statsText.text += statusLine + "\n";

            PlaceTooltip(position);
        }

        private void AppendModifiers(List<StatModifier> modifiers)
        {
            if (modifiers == null) return;
            foreach (var mod in modifiers)
            {
                string sign = mod.Value >= 0f ? "+" : "";
                string suffix = mod.Type == ModifierType.Percent ? "%" : "";
                statsText.text += $"{DisplayStatName(mod.Stat)}: {sign}{mod.Value}{suffix}\n";
            }
        }

        private static string DisplayStatName(StatType stat)
        {
            return stat switch
            {
                StatType.HealthMax => "Здоровье",
                StatType.StaminaMax => "Стамина",
                StatType.ManaMax => "Мана",
                StatType.Speed => "Скорость",
                StatType.Damage => "Урон",
                StatType.Armor => "Броня",
                _ => stat.ToString()
            };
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
            // Двигаем панель (небольшой отступ от курсора) и держим её в пределах экрана.
            var rt = tooltipPanel.transform as RectTransform;
            if (rt != null)
            {
                Canvas.ForceUpdateCanvases();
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
