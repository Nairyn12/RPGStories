using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.RPG
{
    public class CharacterMenuUI : MonoBehaviour, IModalWindow
    {
        [Header("Panel")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;

        [Header("Data")]
        [SerializeField] private PlayerStats stats;
        [SerializeField] private PlayerLeveling leveling;

        [Header("Header")]
        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private Image xpFill;
        [SerializeField] private TextMeshProUGUI xpText;
        [SerializeField] private TextMeshProUGUI skillPointsText;
        [Tooltip("Сводка боевых статов (урон/броня). Если не задана, создаётся кодом в шапке окна.")]
        [SerializeField] private TextMeshProUGUI resourcesText;

        [Header("Columns")]
        [SerializeField] private Transform attributesContainer;
        [SerializeField] private Transform branchesContent;
        [SerializeField] private Transform skillsContent;
        [SerializeField] private TextMeshProUGUI selectedBranchText;

        [Header("Style")]
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite rowSprite;

        public ModalType Type => ModalType.Stats;
        public ModalCategory Category => ModalCategory.Info;
        public bool IsOpen { get; private set; }
        public GameObject FocusRoot => panel;

        private PlayerControls _controls;
        private SkillBranchSO _selectedBranch;

        private readonly List<GameObject> _attributeRows = new();
        private readonly List<GameObject> _branchRows = new();
        private readonly List<GameObject> _skillRows = new();

        private static readonly StatType[] AttributeOrder =
        {
            StatType.Agility,
            StatType.Combat,
            StatType.Magic,
            StatType.Charisma,
            StatType.Endurance,
            StatType.Craft,
            StatType.Perception
        };

        private static readonly string[] AttributeNames =
        {
            "Ловкость",
            "Боевые",
            "Магия",
            "Харизма",
            "Выносливость",
            "Ремесло",
            "Восприятие"
        };

        private void Awake()
        {
            _controls = new PlayerControls();
        }

        private void OnEnable()
        {
            _controls.Player.Enable();
            _controls.Player.ToggleStats.performed += OnToggleStats;
        }

        private void OnDisable()
        {
            _controls.Player.Disable();
            _controls.Player.ToggleStats.performed -= OnToggleStats;
        }

        private void Start()
        {
            if (stats == null)
            {
                var lvl = FindFirstObjectByType<PlayerLeveling>();
                if (lvl != null) stats = lvl.GetComponent<PlayerStats>();
            }
            if (stats == null) stats = FindFirstObjectByType<PlayerStats>();
            if (leveling == null) leveling = FindFirstObjectByType<PlayerLeveling>();

            if (panel != null) panel.SetActive(false);
            IsOpen = false;

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }

            if (stats != null) stats.OnStatsChanged += HandleStatsChanged;
            if (leveling != null)
            {
                leveling.OnXpChanged += HandleXpChanged;
                leveling.OnLevelUp += HandleLevelUp;
            }

            if (font == null && levelText != null) font = levelText.font;
            EnsureResourcesText();

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        private void EnsureResourcesText()
        {
            if (resourcesText != null) return;
            Transform parent = levelText != null ? levelText.transform.parent : null;
            if (parent == null && panel != null) parent = panel.transform.Find("Window");
            if (parent == null) return;

            resourcesText = CreateText(parent, "ResourcesText", string.Empty, 15f,
                new Color(0.82f, 0.88f, 1f), TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(250f, -70f), new Vector2(240f, 28f));
        }

        private void OnDestroy()
        {
            if (stats != null) stats.OnStatsChanged -= HandleStatsChanged;
            if (leveling != null)
            {
                leveling.OnXpChanged -= HandleXpChanged;
                leveling.OnLevelUp -= HandleLevelUp;
            }

            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
        }

        private void OnToggleStats(InputAction.CallbackContext ctx)
        {
            if (DialogueRunner.IsDialogueActive) return;
            if (ModalManager.Instance == null) return;
            ModalManager.Instance.ToggleInfoWindow(this);
        }

        public void OnModalShow()
        {
            IsOpen = true;
            if (panel != null) panel.SetActive(true);
            RefreshAll();
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (panel != null) panel.SetActive(false);
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }

        public void Close()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.CloseModal(this);
        }

        private void HandleStatsChanged()
        {
            if (IsOpen) RefreshAll();
        }

        private void HandleXpChanged(int current, int required)
        {
            if (IsOpen) UpdateHeader();
        }

        private void HandleLevelUp(int newLevel)
        {
            if (IsOpen) RefreshAll();
        }

        private void RefreshAll()
        {
            if (stats == null) return;

            if (TooltipManager.Instance != null)
                TooltipManager.Instance.HideTooltip();

            float branchScroll = GetNormalizedScroll(branchesContent);
            float skillScroll = GetNormalizedScroll(skillsContent);

            UpdateHeader();
            BuildAttributes();
            BuildBranches();
            BuildSkills();

            RestoreScroll(branchesContent, branchScroll);
            RestoreScroll(skillsContent, skillScroll);
        }

        private static float GetNormalizedScroll(Transform content)
        {
            var scroll = content != null ? content.GetComponentInParent<ScrollRect>() : null;
            return scroll != null ? scroll.verticalNormalizedPosition : 1f;
        }

        private static void RestoreScroll(Transform content, float normalized)
        {
            var scroll = content != null ? content.GetComponentInParent<ScrollRect>() : null;
            if (scroll == null || scroll.content == null || scroll.viewport == null) return;

            if (scroll.content.rect.height > scroll.viewport.rect.height + 1f)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(normalized);
        }

        private void UpdateHeader()
        {
            if (stats == null) return;

            if (levelText != null) levelText.text = $"Уровень {stats.Level}";
            if (skillPointsText != null)
                skillPointsText.text = stats.SkillPoints > 0
                    ? $"ОП: {stats.SkillPoints}"
                    : "ОП: 0 · нет очков";
            if (resourcesText != null)
                resourcesText.text = $"Урон: {stats.GetStat(StatType.Damage):0.#}   Броня: {stats.GetStat(StatType.Armor):0.#}";

            if (leveling != null)
            {
                if (xpText != null)
                    xpText.text = $"{leveling.CurrentXp} / {leveling.XpForNextLevel} XP";
                if (xpFill != null)
                    xpFill.fillAmount = leveling.XpProgress01;
            }
        }

        private void BuildAttributes()
        {
            ClearRows(_attributeRows);
            if (attributesContainer == null || stats == null) return;

            for (int i = 0; i < AttributeOrder.Length; i++)
            {
                var stat = AttributeOrder[i];
                int value = stats.GetInvestedPoints(stat);
                int spent = stats.GetInvestedSkillPointCost(stat);

                var row = CreateRow(attributesContainer, 44f, new Color(1f, 1f, 1f, 0.055f));
                _attributeRows.Add(row);

                CreateText(row.transform, "Name", AttributeNames[i], 16f,
                    new Color(0.9f, 0.9f, 0.95f), TextAlignmentOptions.Left,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(12f, 0f), new Vector2(125f, 24f));

                CreateText(row.transform, "Value", value.ToString(), 18f,
                    new Color(1f, 0.86f, 0.55f), TextAlignmentOptions.Right,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-12f, 5f), new Vector2(60f, 22f));

                CreateText(row.transform, "Spent", $"{spent} ОП", 11f,
                    new Color(0.65f, 0.65f, 0.7f), TextAlignmentOptions.Right,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-12f, -11f), new Vector2(70f, 16f));
            }
        }

        private void BuildBranches()
        {
            ClearRows(_branchRows);
            if (branchesContent == null || stats == null) return;

            var branches = stats.Branches;
            if (branches == null || branches.Count == 0)
            {
                if (selectedBranchText != null) selectedBranchText.text = "Навыки";
                return;
            }

            var sorted = new List<SkillBranchSO>(branches);
            sorted.Sort((a, b) =>
            {
                int orderA = a.AttributeType == StatType.None ? 999 : (int)a.AttributeType;
                int orderB = b.AttributeType == StatType.None ? 999 : (int)b.AttributeType;
                int byAttribute = orderA.CompareTo(orderB);
                if (byAttribute != 0) return byAttribute;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
            });

            if (_selectedBranch == null || !sorted.Contains(_selectedBranch))
                _selectedBranch = sorted[0];

            foreach (var branch in sorted)
            {
                int current = stats.GetBranchInvested(branch);
                int max = stats.GetBranchMax(branch);
                bool selected = branch == _selectedBranch;

                Color background = selected
                    ? new Color(0.55f, 0.42f, 0.18f, 0.75f)
                    : new Color(1f, 1f, 1f, 0.055f);

                var row = CreateRow(branchesContent, 34f, background);
                _branchRows.Add(row);

                string branchName = string.IsNullOrEmpty(branch.DisplayName) ? branch.name : branch.DisplayName;

                CreateText(row.transform, "Name", branchName, 15f,
                    new Color(0.9f, 0.9f, 0.95f), TextAlignmentOptions.Left,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(10f, 0f), new Vector2(145f, 22f));

                CreateText(row.transform, "Progress", $"{current}/{max}", 12f,
                    new Color(0.65f, 0.65f, 0.7f), TextAlignmentOptions.Right,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-10f, 0f), new Vector2(60f, 20f));

                var button = row.AddComponent<Button>();
                button.targetGraphic = row.GetComponent<Image>();
                button.transition = Selectable.Transition.None;
                var captured = branch;
                button.onClick.AddListener(() =>
                {
                    _selectedBranch = captured;
                    BuildBranches();
                    BuildSkills();
                });
            }
        }

        private void BuildSkills()
        {
            ClearRows(_skillRows);
            if (skillsContent == null || stats == null) return;

            if (_selectedBranch == null)
            {
                if (selectedBranchText != null) selectedBranchText.text = "Навыки";
                return;
            }

            string branchName = string.IsNullOrEmpty(_selectedBranch.DisplayName)
                ? _selectedBranch.name
                : _selectedBranch.DisplayName;
            if (selectedBranchText != null) selectedBranchText.text = $"Навыки: {branchName}";

            if (_selectedBranch.Skills == null || _selectedBranch.Skills.Count == 0)
            {
                CreateText(skillsContent, "Empty", "В этой ветке пока нет навыков.", 14f,
                    new Color(0.6f, 0.6f, 0.65f), TextAlignmentOptions.Left,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(10f, -12f), new Vector2(260f, 24f));
                return;
            }

            foreach (var skill in _selectedBranch.Skills)
            {
                if (skill == null) continue;

                int current = stats.GetBaseSkillValue(skill.SkillId);
                const int cost = 1; // каждый уровень навыка в меню стоит 1 ОП
                bool isMax = current >= skill.MaxValue;
                bool canLearnWithoutTeacher = !skill.RequiresTeacher;
                bool showPlus = canLearnWithoutTeacher && !isMax && stats.SkillPoints > 0;

                var row = CreateRow(skillsContent, 54f, new Color(1f, 1f, 1f, 0.055f));
                _skillRows.Add(row);

                string skillName = string.IsNullOrWhiteSpace(skill.DisplayName)
                    ? skill.SkillId
                    : skill.DisplayName.Trim();

                CreateText(row.transform, "Name", skillName, 16f,
                    new Color(0.92f, 0.92f, 0.96f), TextAlignmentOptions.Left,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(12f, -6f), new Vector2(220f, 22f));

                string progress = isMax
                    ? $"Максимум · {current}/{skill.MaxValue}"
                    : $"Уровень {current}/{skill.MaxValue} · следующий: {cost} ОП";

                CreateText(row.transform, "Progress", progress, 11f,
                    new Color(0.65f, 0.65f, 0.7f), TextAlignmentOptions.Left,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(12f, 7f), new Vector2(230f, 18f));

                row.AddComponent<SkillTooltipTrigger>().Setup(skill, stats);

                if (showPlus)
                {
                    bool affordable = cost <= stats.SkillPoints;
                    Color plusColor = affordable
                        ? new Color(0.25f, 0.6f, 0.32f, 0.95f)
                        : new Color(0.32f, 0.32f, 0.35f, 0.95f);

                    var plus = CreateButton(row.transform, "Plus", "+", plusColor,
                        new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                        new Vector2(-8f, 0f), new Vector2(28f, 28f), 20f);

                    plus.interactable = affordable;
                    var capturedSkill = skill;
                    plus.onClick.AddListener(() =>
                    {
                        bool spent = stats.TrySpendOneSkillPoint(capturedSkill);
                        if (ModalManager.Instance != null)
                        {
                            if (spent)
                                ModalManager.Instance.ShowToast($"{skillName}: +1", ToastKind.Success);
                            else
                                ModalManager.Instance.ShowToast("Недостаточно очков навыков", ToastKind.Warning);
                        }
                    });
                    plus.gameObject.AddComponent<SkillTooltipTrigger>().Setup(skill, stats);
                }
                else if (isMax)
                {
                    CreateText(row.transform, "Max", "MAX", 12f,
                        new Color(0.6f, 0.6f, 0.65f), TextAlignmentOptions.Right,
                        new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                        new Vector2(-12f, 0f), new Vector2(70f, 20f));
                }
                else if (skill.RequiresTeacher)
                {
                    CreateText(row.transform, "Teacher", "Учитель", 11f,
                        new Color(0.6f, 0.6f, 0.65f), TextAlignmentOptions.Right,
                        new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                        new Vector2(-12f, 0f), new Vector2(80f, 20f));
                }
            }
        }

        private GameObject CreateRow(Transform parent, float height, Color background)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            go.layer = 5;
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            if (rowSprite != null)
            {
                image.sprite = rowSprite;
                image.type = Image.Type.Sliced;
            }
            image.color = background;
            image.raycastTarget = true;

            var layout = go.GetComponent<LayoutElement>();
            layout.preferredHeight = height;
            layout.minHeight = height;

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, height);

            return go;
        }

        private TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            go.transform.SetParent(parent, false);

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font == null) font = TMP_Settings.defaultFontAsset;
            if (font != null)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = font.material;
            }

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;

            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            return tmp;
        }

        private Button CreateButton(
            Transform parent,
            string name,
            string label,
            Color background,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = 5;
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            if (rowSprite != null)
            {
                image.sprite = rowSprite;
                image.type = Image.Type.Sliced;
            }
            image.color = background;
            image.raycastTarget = true;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            button.colors = colors;

            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            CreateText(go.transform, "Label", label, fontSize, Color.white, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            return button;
        }

        private void ClearRows(List<GameObject> rows)
        {
            foreach (var row in rows)
            {
                if (row == null) continue;
                row.SetActive(false);
                Destroy(row);
            }
            rows.Clear();
        }
    }
}
