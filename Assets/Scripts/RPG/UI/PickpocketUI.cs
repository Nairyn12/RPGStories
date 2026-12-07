using System.Collections.Generic;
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

        [Header("Items")]
        [SerializeField] private Transform gridParent;
        [SerializeField] private GameObject slotPrefab;
        [SerializeField] private TextMeshProUGUI titleText;

        [Header("Buttons")]
        [SerializeField] private Button exitButton;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Pickpocket;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }

        private List<GameObject> _spawnedSlots = new();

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
                PickpocketManager.Instance.OnSessionStarted += RefreshSlots;
                PickpocketManager.Instance.OnStateChanged += UpdateAttentionUI;
            }

            if (exitButton != null)
                exitButton.onClick.AddListener(() => PickpocketManager.Instance.ExitByUser());
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
            if (PickpocketManager.Instance != null)
            {
                PickpocketManager.Instance.OnSessionStarted -= RefreshSlots;
                PickpocketManager.Instance.OnStateChanged -= UpdateAttentionUI;
            }
        }

        // ==== IModalWindow ====
        public void OnModalShow()
        {
            IsOpen = true;
            if (panel != null) panel.SetActive(true);
            if (failPanel != null) failPanel.SetActive(false);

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

        public void OnModalHide()
        {
            IsOpen = false;
            if (panel != null) panel.SetActive(false);
            if (failPanel != null) failPanel.SetActive(false);
            ClearSlots();

            // Сообщаем менеджеру, что окно закрылось
            if (PickpocketManager.Instance != null)
                PickpocketManager.Instance.ForceCleanup();
        }

        // ==== Обновление UI ====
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

            if (m.CurrentState == PickpocketManager.PickpocketState.Caught)
            {
                foreach (var slot in _spawnedSlots)
                    if (slot != null) slot.SetActive(false);
            }
        }
    }
}