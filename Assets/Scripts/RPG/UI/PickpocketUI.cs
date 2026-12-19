using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class PickpocketUI : MonoBehaviour, IModalWindow
    {
        public static PickpocketUI Instance { get; private set; }

        [Header("Panel")]
        [SerializeField] private GameObject panel;

        [Header("Attention Bar")]
        [SerializeField] private Image attentionFill;
        [SerializeField] private TextMeshProUGUI attentionText;
        [SerializeField] private TextMeshProUGUI timerText;

        [Header("Fail Screen")]
        [SerializeField] private GameObject failPanel;
        [SerializeField] private TextMeshProUGUI failText;

        [Header("NPC Items")]
        [SerializeField] private Transform gridParent;
        [SerializeField] private GameObject slotPrefab;
        [SerializeField] private Scrollbar npcScrollbar;
        [SerializeField] private TextMeshProUGUI titleText;

        [Header("Player Items (for planting)")]
        [SerializeField] private Transform playerGridParent;
        [SerializeField] private GameObject playerSlotPrefab;

        [Tooltip("Минимум видимых ячеек инвентаря игрока")]
        [SerializeField] private int minPlayerSlots = 24;

        [Header("Buttons")]
        [SerializeField] private Button exitButton;

        [Header("Hints")]
        [SerializeField] private TextMeshProUGUI hintText;
        [SerializeField] private TextMeshProUGUI exitButtonLabel;

        private bool _hoverPreview;
        private float _feedbackUntil;
        private PickpocketManager.PickpocketState _lastState = PickpocketManager.PickpocketState.Watching;

        public ModalType Type => ModalType.Pickpocket;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }
        public GameObject FocusRoot => panel;

        public bool HasSelectedPlantItem => _selectedPlayerSlot != null;
        private PlayerInventory.InventorySlot _selectedPlayerSlot;

        private PlayerInventory _cachedPlayerInventory; // 🛠 Ссылка на инвентарь игрока

        private List<GameObject> _spawnedSlots = new();
        private List<GameObject> _spawnedPlayerSlots = new();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (panel != null) panel.SetActive(false);
            IsOpen = false;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);

            if (PickpocketManager.Instance != null)
            {
                PickpocketManager.Instance.OnSessionStarted += OnSessionStart;
                PickpocketManager.Instance.OnStateChanged += UpdateAttentionUI;
                PickpocketManager.Instance.OnActionFailed += HandleActionFailed;
                PickpocketManager.Instance.OnCaught += HandleCaught;
            }

            if (exitButtonLabel == null && exitButton != null)
                exitButtonLabel = exitButton.GetComponentInChildren<TextMeshProUGUI>();

            if (exitButton != null)
                exitButton.onClick.AddListener(() => PickpocketManager.Instance.ExitByUser());
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
            if (PickpocketManager.Instance != null)
            {
                PickpocketManager.Instance.OnSessionStarted -= OnSessionStart;
                PickpocketManager.Instance.OnStateChanged -= UpdateAttentionUI;
                PickpocketManager.Instance.OnActionFailed -= HandleActionFailed;
                PickpocketManager.Instance.OnCaught -= HandleCaught;
            }
        }

        public void OnModalShow()
        {
            IsOpen = true;
            if (panel != null) panel.SetActive(true);
            if (failPanel != null) failPanel.SetActive(false);
            _hoverPreview = false;
            _feedbackUntil = 0f;
            _lastState = PickpocketManager.Instance != null
                ? PickpocketManager.Instance.CurrentState
                : PickpocketManager.PickpocketState.Watching;
            UpdateHintDefault();
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (panel != null) panel.SetActive(false);
            if (failPanel != null) failPanel.SetActive(false);
            _hoverPreview = false;
            _feedbackUntil = 0f;
            ClearSlots();
            ClearPlayerSlots();
            _selectedPlayerSlot = null;

            // 🛠 Отписываемся от инвентаря при закрытии
            if (_cachedPlayerInventory != null)
            {
                _cachedPlayerInventory.OnInventoryChanged -= RefreshPlayerSlots;
                _cachedPlayerInventory = null;
            }

            if (PickpocketManager.Instance != null)
                PickpocketManager.Instance.ForceCleanup();
        }

        private void OnSessionStart(PickpocketInfo target)
        {
            RefreshSlots(target);

            // 🛠 Подписываемся на изменения инвентаря игрока
            _cachedPlayerInventory = FindFirstObjectByType<PlayerInventory>();
            if (_cachedPlayerInventory != null)
            {
                // Защита от двойной подписки
                _cachedPlayerInventory.OnInventoryChanged -= RefreshPlayerSlots;
                _cachedPlayerInventory.OnInventoryChanged += RefreshPlayerSlots;
            }

            RefreshPlayerSlots();
            _selectedPlayerSlot = null;
        }

        private void RefreshSlots(PickpocketInfo target)
        {
            ClearSlots();
            if (target == null) return;

            if (titleText != null) titleText.text = target.name;

            foreach (var state in PickpocketManager.Instance.SessionSlots)
            {
                var obj = Instantiate(slotPrefab, gridParent);
                if (obj.TryGetComponent(out PickpocketSlotUI slotUI))
                {
                    slotUI.Setup(state, PickpocketManager.Instance);
                    _spawnedSlots.Add(obj);
                }
            }

            UpdateNpcScrollbar();
            RefreshPlantTargets();
        }

        private void UpdateNpcScrollbar()
        {
            if (gridParent == null) return;

            var scroll = gridParent.GetComponentInParent<ScrollRect>();
            var content = gridParent as RectTransform;
            if (scroll == null || scroll.viewport == null || content == null) return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            bool overflow = content.rect.height > scroll.viewport.rect.height + 1f;
            if (npcScrollbar != null)
                npcScrollbar.gameObject.SetActive(overflow);
            if (!overflow)
                scroll.verticalNormalizedPosition = 1f;
        }

        private void RefreshPlayerSlots()
        {
            ClearPlayerSlots();

            var inventory = _cachedPlayerInventory ?? FindFirstObjectByType<PlayerInventory>();
            if (inventory == null || playerGridParent == null) return;

            int spawned = 0;
            foreach (var slot in inventory.Slots)
            {
                if (slot.Item == null) continue;

                // Показываем ВЕСЬ инвентарь игрока, включая надетое и золото.
                // Иначе кажется, что предмет «исчез» или ушёл торговцу.
                bool canPlant = slot.EquippedSlot == EquipmentType.None
                                && slot.Item.ItemId != "gold";

                var obj = Instantiate(playerSlotPrefab, playerGridParent);
                if (obj.TryGetComponent(out PickpocketPlayerSlotUI slotUI))
                {
                    slotUI.Setup(slot, this, canPlant);
                    _spawnedPlayerSlots.Add(obj);
                    spawned++;
                }
            }

            int targetCount = Mathf.Max(minPlayerSlots, spawned);
            for (int i = spawned; i < targetCount; i++)
            {
                var obj = Instantiate(playerSlotPrefab, playerGridParent);
                if (obj.TryGetComponent(out PickpocketPlayerSlotUI emptyUI))
                {
                    emptyUI.Setup(null, this);
                    _spawnedPlayerSlots.Add(obj);
                }
            }

            // 🛠 Если мы воруем и обновляется инвентарь, надо обновить и подсветку
            RefreshPlayerSlotHighlights();
            UpdatePlayerScrollbar();
        }

        private void UpdatePlayerScrollbar()
        {
            if (playerGridParent == null) return;

            var scroll = playerGridParent.GetComponentInParent<ScrollRect>();
            var content = playerGridParent as RectTransform;
            if (scroll == null || scroll.viewport == null || content == null) return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            bool overflow = content.rect.height > scroll.viewport.rect.height + 1f;
            if (scroll.verticalScrollbar != null)
                scroll.verticalScrollbar.gameObject.SetActive(overflow);

            if (!overflow)
                scroll.verticalNormalizedPosition = 1f;
        }

        public void SelectPlayerSlot(PlayerInventory.InventorySlot slot)
        {
            if (slot == null || slot.Item == null) return;

            if (slot.EquippedSlot != EquipmentType.None || slot.Item.ItemId == "gold")
            {
                ShowPlayerSlotStatus(slot);
                return;
            }

            if (_selectedPlayerSlot == slot) _selectedPlayerSlot = null;
            else _selectedPlayerSlot = slot;

            RefreshPlayerSlotHighlights();
            RefreshPlantTargets();
            UpdateHintDefault();
        }

        public void ShowPlantTargetInvalid()
        {
            _feedbackUntil = Time.unscaledTime + 2f;
            SetHint("Нужен пустой раскрытый слот", new Color(1f, 0.85f, 0.3f));
        }

        public void ShowPlayerSlotStatus(PlayerInventory.InventorySlot slot)
        {
            if (slot == null || slot.Item == null) return;

            string reason = slot.EquippedSlot != EquipmentType.None
                ? "Предмет надет — снимите, чтобы подложить"
                : "Золото нельзя подложить";

            _feedbackUntil = Time.unscaledTime + 2f;
            SetHint(reason, new Color(1f, 0.85f, 0.3f));
        }

        public void RefreshPlantTargets()
        {
            bool hasSelection = HasSelectedPlantItem;
            foreach (var obj in _spawnedSlots)
            {
                if (obj != null && obj.TryGetComponent(out PickpocketSlotUI slotUI))
                    slotUI.SetPlantTargetHighlight(hasSelection && slotUI.CanAcceptPlant);
            }
        }

        public void TryPlantSelected(PickpocketSlotUI targetSlotUI)
        {
            if (_selectedPlayerSlot == null) return;
            if (targetSlotUI == null) return;

            bool success = PickpocketManager.Instance.TryPlantSlot(_selectedPlayerSlot, targetSlotUI.State);

            if (success)
            {
                _selectedPlayerSlot = null;
                // RefreshPlayerSlots вызовется автоматически через OnInventoryChanged
                foreach (var s in _spawnedSlots)
                    if (s != null && s.TryGetComponent(out PickpocketSlotUI pSlot))
                        pSlot.RefreshVisuals();

                RefreshPlayerSlotHighlights();
                RefreshPlantTargets();
                UpdateHintDefault();
            }
        }

        private void RefreshPlayerSlotHighlights()
        {
            foreach (var obj in _spawnedPlayerSlots)
            {
                if (obj != null && obj.TryGetComponent(out PickpocketPlayerSlotUI slotUI))
                {
                    // Пустой слот не должен светиться, даже если ничего не выбрано
                    bool selected = _selectedPlayerSlot != null && slotUI.Slot == _selectedPlayerSlot;
                    slotUI.SetHighlighted(selected);
                }
            }

            // Если выбранного слота больше нет в списке, сбрасываем выбор
            if (_selectedPlayerSlot != null && _cachedPlayerInventory != null)
            {
                if (!_cachedPlayerInventory.Slots.Contains(_selectedPlayerSlot))
                    _selectedPlayerSlot = null;
            }

            RefreshPlantTargets();
        }

        private void ClearSlots()
        {
            foreach (var s in _spawnedSlots) Destroy(s);
            _spawnedSlots.Clear();
        }

        private void ClearPlayerSlots()
        {
            foreach (var s in _spawnedPlayerSlots) Destroy(s);
            _spawnedPlayerSlots.Clear();
        }

        private void UpdateAttentionUI()
        {
            if (PickpocketManager.Instance == null) return;
            var m = PickpocketManager.Instance;

            float att = m.CurrentAttention;
            float percent = Mathf.Clamp01(att / 100f);

            if (attentionFill != null)
            {
                attentionFill.fillAmount = percent;
                if (att >= m.CriticalThreshold) attentionFill.color = Color.red;
                else if (att >= m.SuspiciousThreshold) attentionFill.color = Color.yellow;
                else attentionFill.color = Color.green;
            }

            if (attentionText != null)
            {
                attentionText.text = $"Внимание {att:F0} / {m.CriticalAttentionThreshold:F0}";
                attentionText.color = att >= m.CriticalAttentionThreshold
                    ? new Color(1f, 0.35f, 0.3f)
                    : (att >= m.SuspicionThreshold ? new Color(1f, 0.85f, 0.3f) : Color.white);
            }

            if (timerText != null)
            {
                if (m.IsTimerActive)
                {
                    timerText.gameObject.SetActive(true);
                    timerText.text = $"Таймер: {m.TimerRemaining:F1} с";
                    timerText.color = Color.red;
                }
                else timerText.gameObject.SetActive(false);
            }

            if (exitButtonLabel != null)
                exitButtonLabel.text = "×";

            if (_lastState == PickpocketManager.PickpocketState.Suspicious &&
                m.CurrentState == PickpocketManager.PickpocketState.Watching &&
                !_hoverPreview)
            {
                _feedbackUntil = Time.unscaledTime + 2.5f;
                SetHint("Вас больше не подозревают — статус изменился",
                    new Color(0.4f, 1f, 0.5f));
            }
            _lastState = m.CurrentState;

            if (!_hoverPreview && Time.unscaledTime >= _feedbackUntil)
                UpdateHintDefault();

            if (failPanel != null)
            {
                bool caught = m.CurrentState == PickpocketManager.PickpocketState.Caught;
                failPanel.SetActive(caught);
                if (caught && failText != null) { failText.text = "ПРОВАЛ"; failText.color = Color.red; }
            }

            if (m.CurrentState == PickpocketManager.PickpocketState.Caught)
            {
                foreach (var slot in _spawnedSlots) if (slot != null) slot.SetActive(false);
                foreach (var slot in _spawnedPlayerSlots) if (slot != null) slot.SetActive(false);
            }
        }

        public void ShowSlotPreview(PickpocketSlotState state)
        {
            var m = PickpocketManager.Instance;
            if (m == null || state == null) { ClearSlotPreview(); return; }

            _hoverPreview = true;

            if (state.IsStolen)
            {
                SetHint("Украдено", new Color(0.6f, 0.6f, 0.6f));
                return;
            }

            if (HasSelectedPlantItem)
            {
                if (state.IsEmpty && state.IsRevealed)
                {
                    SetHint("Нажмите, чтобы подложить предмет", new Color(0.4f, 1f, 0.5f));
                    return;
                }

                if (!state.IsRevealed)
                {
                    float cost = m.GetRevealCost();
                    bool danger = m.WouldBeCaught(cost);
                    SetHint($"Обыскать: +{cost:F0} внимания" + (danger ? " · ВАС ЗАМЕТЯТ" : ""),
                        danger ? new Color(1f, 0.35f, 0.3f) : Color.white);
                    return;
                }

                SetHint("Нужен пустой раскрытый слот", new Color(1f, 0.85f, 0.3f));
                return;
            }

            if (!state.IsRevealed)
            {
                float cost = m.GetRevealCost();
                bool danger = m.WouldBeCaught(cost);
                SetHint($"Обыскать: +{cost:F0} внимания" + (danger ? " · ВАС ЗАМЕТЯТ" : ""),
                    danger ? new Color(1f, 0.35f, 0.3f) : Color.white);
                return;
            }

            if (state.IsEmpty)
            {
                SetHint(HasSelectedPlantItem
                    ? "Нажмите, чтобы подложить предмет"
                    : "Пусто", new Color(0.7f, 0.7f, 0.7f));
                return;
            }

            var item = state.RealSlot.Item;
            float stealCost = m.GetStealCost(state);
            bool willBeCaught = m.WouldBeCaught(stealCost);
            SetHint($"{item.ItemName} · украсть: +{stealCost:F0} · риск {item.PickpocketDifficulty}/5" +
                    (willBeCaught ? " · ВАС ЗАМЕТЯТ" : ""),
                willBeCaught ? new Color(1f, 0.35f, 0.3f) : Color.white);
        }

        public void ClearSlotPreview()
        {
            _hoverPreview = false;
            if (Time.unscaledTime < _feedbackUntil) return;
            UpdateHintDefault();
        }

        private void UpdateHintDefault()
        {
            var m = PickpocketManager.Instance;
            if (m == null || hintText == null) return;

            if (m.CurrentState == PickpocketManager.PickpocketState.Caught)
            {
                SetHint("Статус: ПОЙМАН\nШтраф и возврат предметов", new Color(1f, 0.35f, 0.3f));
                return;
            }

            if (m.CurrentState == PickpocketManager.PickpocketState.Suspicious)
            {
                SetHint($"Статус: ПОДОЗРЕНИЕ · таймер {m.TimerRemaining:F1} с\nУйдите или замрите",
                    new Color(1f, 0.85f, 0.3f));
                return;
            }

            if (HasSelectedPlantItem)
            {
                SetHint("Режим: подложить предмет\nВыберите пустой раскрытый слот\nПКМ по предмету — отмена",
                    new Color(0.4f, 1f, 0.5f));
                return;
            }

            bool risky = m.CurrentAttention >= m.SuspicionThreshold * 0.7f;
            string riskText = risky ? "рискованно" : "спокойно";
            string decayText = m.CurrentAttention > m.AttentionFloor + 0.5f
                ? "внимание снижается"
                : "внимание стабильно";

            string text = $"Статус: {riskText} · {decayText}\nКлик — обыскать · ещё клик — украсть · ПКМ по своему предмету — подложить";

            if (m.EnvironmentMultiplier > 1.01f || (m.CurrentTarget != null && m.CurrentTarget.IsSleeping))
            {
                text += "\n";
                if (m.EnvironmentMultiplier > 1.01f)
                    text += $"Свидетели ×{m.EnvironmentMultiplier:F1}";
                if (m.CurrentTarget != null && m.CurrentTarget.IsSleeping)
                    text += (m.EnvironmentMultiplier > 1.01f ? " · " : "") + "NPC спит ×0.5";
            }

            if (m.ExpectedExitPenalty > 0.5f)
                text += $"\nКрестик — уйти (+{m.ExpectedExitPenalty:F0} внимания)";

            SetHint(text, risky ? new Color(1f, 0.85f, 0.3f) : new Color(0.85f, 0.85f, 0.85f));
        }

        private void SetHint(string text, Color color)
        {
            if (hintText == null) return;
            hintText.text = text;
            hintText.color = color;
        }

        private void HandleActionFailed(string reason)
        {
            _feedbackUntil = Time.unscaledTime + 2f;
            SetHint(reason, new Color(1f, 0.35f, 0.3f));
        }

        private void HandleCaught(string reason)
        {
            _feedbackUntil = Time.unscaledTime + 2f;
            SetHint("Вас поймали: " + reason, new Color(1f, 0.35f, 0.3f));
        }
    }
}