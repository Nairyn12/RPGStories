using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    /// <summary>Общая верхняя панель вкладок для информационных окон.</summary>
    public class InfoTabsUI : MonoBehaviour
    {
        [SerializeField] private CharacterMenuUI statsWindow;
        [SerializeField] private InventoryUI inventoryWindow;
        [SerializeField] private QuestJournalUI journalWindow;
        [SerializeField] private TMP_FontAsset font;

        private GameObject _bar;
        internal GameObject FocusRoot => _bar;
        private GameObject _dim;
        private CanvasGroup _group;

        private Image _statsBackground;
        private Image _inventoryBackground;
        private Image _journalBackground;
        private TextMeshProUGUI _statsLabel;
        private TextMeshProUGUI _inventoryLabel;
        private TextMeshProUGUI _journalLabel;

        private static readonly Color BarColor = new(0.07f, 0.07f, 0.09f, 0.98f);
        private static readonly Color TabColor = new(0.14f, 0.14f, 0.18f, 0.95f);
        private static readonly Color TabSelectedColor = new(0.55f, 0.42f, 0.18f, 0.95f);
        private static readonly Color LabelColor = new(0.72f, 0.72f, 0.78f, 1f);
        private static readonly Color LabelSelectedColor = new(1f, 0.92f, 0.72f, 1f);
        private static readonly Color GoldColor = new(0.55f, 0.42f, 0.20f, 0.65f);

        private void Start()
        {
            if (statsWindow == null) statsWindow = FindFirstObjectByType<CharacterMenuUI>();
            if (inventoryWindow == null) inventoryWindow = FindFirstObjectByType<InventoryUI>();
            if (journalWindow == null) journalWindow = FindFirstObjectByType<QuestJournalUI>();

            Build();
            if (ModalManager.Instance != null)
            {
                ModalManager.Instance.OnStateChanged += HandleStateChanged;
                HandleStateChanged(ModalManager.Instance.CurrentSnapshot);
            }
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.OnStateChanged -= HandleStateChanged;
        }

        private void Build()
        {
            if (_bar != null) return;

            _dim = new GameObject("InfoDim",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _dim.layer = 5;
            _dim.transform.SetParent(transform, false);
            _dim.transform.SetSiblingIndex(2);

            var dimRT = (RectTransform)_dim.transform;
            dimRT.anchorMin = Vector2.zero;
            dimRT.anchorMax = Vector2.one;
            dimRT.offsetMin = Vector2.zero;
            dimRT.offsetMax = Vector2.zero;

            var dimImage = _dim.GetComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.55f);
            dimImage.raycastTarget = false;
            _dim.SetActive(false);

            _bar = new GameObject("InfoTabsBar",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            _bar.layer = 5;
            _bar.transform.SetParent(transform, false);
            _bar.transform.SetAsLastSibling();

            var rt = (RectTransform)_bar.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -15f);
            rt.sizeDelta = new Vector2(760f, 42f);

            var background = _bar.GetComponent<Image>();
            background.color = BarColor;
            background.raycastTarget = true;

            var outline = _bar.AddComponent<Outline>();
            outline.effectColor = GoldColor;
            outline.effectDistance = new Vector2(2f, -2f);

            _group = _bar.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _statsBackground = CreateTab("StatsTab", "ПЕРСОНАЖ", 10f,
                out _statsLabel, out var statsButton);
            _inventoryBackground = CreateTab("InventoryTab", "ИНВЕНТАРЬ", 246f,
                out _inventoryLabel, out var inventoryButton);
            _journalBackground = CreateTab("JournalTab", "ЖУРНАЛ", 482f,
                out _journalLabel, out var journalButton);
            CreateCloseButton();

            statsButton.onClick.AddListener(() => Open(statsWindow));
            inventoryButton.onClick.AddListener(() => Open(inventoryWindow));
            journalButton.onClick.AddListener(() => Open(journalWindow));
        }

        private Image CreateTab(string name, string label, float x,
            out TextMeshProUGUI labelText, out Button button)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = 5;
            go.transform.SetParent(_bar.transform, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(224f, 34f);

            var image = go.GetComponent<Image>();
            image.color = TabColor;
            image.raycastTarget = true;

            button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            labelText = CreateText(go.transform, "Label", label, 16f, LabelColor,
                TextAlignmentOptions.Center);
            return image;
        }

        private void CreateCloseButton()
        {
            var go = new GameObject("CloseButton",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = 5;
            go.transform.SetParent(_bar.transform, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-8f, 0f);
            rt.sizeDelta = new Vector2(34f, 34f);

            var image = go.GetComponent<Image>();
            image.color = new Color(0.42f, 0.14f, 0.12f, 0.95f);
            image.raycastTarget = true;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(Close);

            CreateText(go.transform, "Label", "×", 24f, Color.white,
                TextAlignmentOptions.Center);
        }

        private TextMeshProUGUI CreateText(Transform parent, string name, string value,
            float size, Color color, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            go.transform.SetParent(parent, false);

            var text = go.GetComponent<TextMeshProUGUI>();
            var actualFont = font != null ? font : TMP_Settings.defaultFontAsset;
            text.font = actualFont;
            if (actualFont != null) text.fontSharedMaterial = actualFont.material;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;

            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return text;
        }

        private void Open(IModalWindow window)
        {
            if (window == null || ModalManager.Instance == null) return;
            ModalManager.Instance.OpenModal(window);
        }

        private void Close()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.CloseCurrent(ModalCategory.Info);
        }

        private void HandleStateChanged(ModalSnapshot snapshot)
        {
            bool show = snapshot.CurrentSystem == ModalType.None &&
                        snapshot.CurrentInteractive == ModalType.None &&
                        (snapshot.CurrentInfo == ModalType.Stats ||
                         snapshot.CurrentInfo == ModalType.Inventory ||
                         snapshot.CurrentInfo == ModalType.QuestJournal);

            if (_group != null)
            {
                _group.alpha = show ? 1f : 0f;
                _group.blocksRaycasts = show;
                _group.interactable = show;
            }

            if (!show)
            {
                if (_dim != null) _dim.SetActive(false);
                return;
            }

            if (_dim != null)
                _dim.SetActive(snapshot.CurrentInfo == ModalType.Inventory ||
                              snapshot.CurrentInfo == ModalType.QuestJournal);

            SetTabSelected(_statsBackground, _statsLabel, snapshot.CurrentInfo == ModalType.Stats);
            SetTabSelected(_inventoryBackground, _inventoryLabel, snapshot.CurrentInfo == ModalType.Inventory);
            SetTabSelected(_journalBackground, _journalLabel, snapshot.CurrentInfo == ModalType.QuestJournal);
        }

        private static void SetTabSelected(Image background, TextMeshProUGUI label, bool selected)
        {
            if (background != null)
                background.color = selected ? TabSelectedColor : TabColor;
            if (label != null)
                label.color = selected ? LabelSelectedColor : LabelColor;
        }
    }
}
