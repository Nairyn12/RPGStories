using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.RPG
{
    public class PickpocketUI : MonoBehaviour
    {
        public static PickpocketUI Instance { get; private set; }

        [Header("Panels")]
        [SerializeField] private GameObject panel;
        [SerializeField] private GameObject playerHUD;
        [SerializeField] private GameObject hotbarPanel;

        [Header("Attention Bar")]
        [SerializeField] private Image attentionFill;
        [SerializeField] private Image attentionBackground;
        [SerializeField] private TextMeshProUGUI attentionText;
        [SerializeField] private TextMeshProUGUI timerText;

        [Header("Fail Screen")]
        [Tooltip("Красный текст 'ПРОВАЛ', появляется при поимке")]
        [SerializeField] private GameObject failPanel;
        [SerializeField] private TextMeshProUGUI failText;

        [Header("Items")]
        [SerializeField] private Transform gridParent;
        [SerializeField] private GameObject slotPrefab;
        [SerializeField] private TextMeshProUGUI titleText;

        [Header("Buttons")]
        [SerializeField] private Button exitButton;

        private List<GameObject> _spawnedSlots = new();
        private PlayerControls _controls;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _controls = new PlayerControls();
        }

        private void OnEnable()
        {
            _controls.Player.Enable();
            _controls.Player.Cancel.performed += OnCancelPressed;
        }

        private void OnDisable()
        {
            _controls.Player.Disable();
            _controls.Player.Cancel.performed -= OnCancelPressed;
        }

        private void OnCancelPressed(InputAction.CallbackContext ctx)
        {
            if (PickpocketManager.Instance != null && PickpocketManager.Instance.IsActive)
                PickpocketManager.Instance.ExitByUser();
        }

        private void Start()
        {
            panel.SetActive(false);
            if (failPanel != null) failPanel.SetActive(false);

            if (PickpocketManager.Instance != null)
            {
                PickpocketManager.Instance.OnSessionStarted += RefreshSlots;
                PickpocketManager.Instance.OnStateChanged += UpdateAttentionUI;
            }

            if (exitButton != null)
                exitButton.onClick.AddListener(() => PickpocketManager.Instance.ExitByUser());
        }

        private void OnDestroy()
        {
            if (PickpocketManager.Instance != null)
            {
                PickpocketManager.Instance.OnSessionStarted -= RefreshSlots;
                PickpocketManager.Instance.OnStateChanged -= UpdateAttentionUI;
            }
        }

        public void Show()
        {
            panel.SetActive(true);
            if (failPanel != null) failPanel.SetActive(false);

            if (playerHUD != null) playerHUD.SetActive(false);
            if (hotbarPanel != null) hotbarPanel.SetActive(false);

            if (gridParent != null)
            {
                var grid = gridParent.GetComponent<GridLayoutGroup>();
                if (grid != null)
                {
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = 6;
                }
            }
        }

        public void Hide()
        {
            panel.SetActive(false);
            if (failPanel != null) failPanel.SetActive(false);

            if (playerHUD != null) playerHUD.SetActive(true);
            if (hotbarPanel != null) hotbarPanel.SetActive(true);
            ClearSlots();
        }

        private void RefreshSlots(PickpocketTarget target)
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
        }

        private void ClearSlots()
        {
            foreach (var s in _spawnedSlots) Destroy(s);
            _spawnedSlots.Clear();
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
                attentionText.text = $"Внимание: {att:F0}%";

            if (timerText != null)
            {
                if (m.IsTimerActive)
                {
                    timerText.gameObject.SetActive(true);
                    timerText.text = $"{m.TimerRemaining:F1}с";
                    timerText.color = Color.red;
                }
                else timerText.gameObject.SetActive(false);
            }

            // 🛠 Экран "ПРОВАЛ"
            if (failPanel != null)
            {
                bool caught = m.CurrentState == PickpocketManager.PickpocketState.Caught;
                failPanel.SetActive(caught);
                if (caught && failText != null)
                {
                    failText.text = "ПРОВАЛ";
                    failText.color = Color.red;
                }
            }

            // Блокируем клики по слотам, если поймали (визуально — просто не реагируют)
            if (m.CurrentState == PickpocketManager.PickpocketState.Caught)
            {
                foreach (var slot in _spawnedSlots)
                    if (slot != null) slot.SetActive(false);
            }
        }
    }
}