using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class LockpickingUI : MonoBehaviour, IModalWindow
    {
        public static LockpickingUI Instance { get; private set; }

        [Header("Text UI")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private TextMeshProUGUI promptText;
        [SerializeField] private TextMeshProUGUI pinText;
        [SerializeField] private Image vibrationWarning;

        [Header("Visual Maze UI")]
        [SerializeField] private RectTransform lockArea;
        [SerializeField] private RectTransform pickIcon;
        [SerializeField] private RectTransform wallLeft;
        [SerializeField] private RectTransform wallRight;

        [Header("Feedback Markers")]
        [SerializeField] private Image pickImage;
        [SerializeField] private Image impactFlash;
        [SerializeField] private Image gapHighlight;

        private Coroutine _impactRoutine;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Lockpick;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (panel != null) panel.SetActive(false);
            if (promptText != null) promptText.gameObject.SetActive(false);
            IsOpen = false;

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);

            if (LockpickingManager.Instance != null)
            {
                LockpickingManager.Instance.OnStateChanged += UpdateUI;
                LockpickingManager.Instance.OnPinChanged += UpdatePins;
                LockpickingManager.Instance.OnForwardBlocked += HandleForwardBlocked;
            }

            if (pickImage == null && pickIcon != null)
                pickImage = pickIcon.GetComponent<Image>();
            if (impactFlash != null) impactFlash.gameObject.SetActive(false);
            if (gapHighlight != null) gapHighlight.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
            if (LockpickingManager.Instance != null)
            {
                LockpickingManager.Instance.OnStateChanged -= UpdateUI;
                LockpickingManager.Instance.OnPinChanged -= UpdatePins;
                LockpickingManager.Instance.OnForwardBlocked -= HandleForwardBlocked;
            }
        }

        // ==== IModalWindow ====
        public void OnModalShow()
        {
            IsOpen = true;
            if (panel != null) panel.SetActive(true);
            if (promptText != null) promptText.gameObject.SetActive(false);
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (panel != null) panel.SetActive(false);
        }

        public void Close()
        {
            if (LockpickingManager.Instance != null)
                LockpickingManager.Instance.CancelLockpick();
        }

        // ==== Остальной код без изменений ====
        private void Update()
        {
            if (LockpickingManager.Instance == null || !LockpickingManager.Instance.IsActive) return;
            if (LockpickingManager.Instance.CurrentState is LockpickingManager.LockState.Pushing or LockpickingManager.LockState.Searching)
                UpdateUI();
            UpdateMazeVisuals();
            UpdateDangerWarning();
        }

        private void UpdateMazeVisuals()
        {
            if (lockArea == null || pickIcon == null) return;
            float areaWidth = lockArea.rect.width;
            float areaHeight = lockArea.rect.height;
            var man = LockpickingManager.Instance;

            float pickX = (man.CurrentAngle / man.MaxAngle) * (areaWidth / 2);
            float pickY = -(areaHeight / 2f) + (man.VisualDepth / man.MaxDepth) * areaHeight;
            pickIcon.anchoredPosition = new Vector2(pickX, pickY);

            // Никакой подсветки паза и стенок: игрок чувствует проход по движению отмычки.
            if (pickImage != null) pickImage.color = Color.white;

            if (wallLeft != null) wallLeft.gameObject.SetActive(false);
            if (wallRight != null) wallRight.gameObject.SetActive(false);
            if (gapHighlight != null) gapHighlight.gameObject.SetActive(false);
        }

        private void HandleForwardBlocked(float strength)
        {
            if (impactFlash == null || lockArea == null) return;
            if (LockpickingManager.Instance == null) return;

            var man = LockpickingManager.Instance;
            float areaWidth = lockArea.rect.width;
            float areaHeight = lockArea.rect.height;
            float x = (man.CurrentAngle / man.MaxAngle) * (areaWidth / 2);
            float y = -(areaHeight / 2f) + (man.VisualDepth / man.MaxDepth) * areaHeight;

            impactFlash.rectTransform.anchoredPosition = new Vector2(x, y);
            impactFlash.color = new Color(1f, 0.15f, 0.1f, 1f);
            impactFlash.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.4f, strength);
            impactFlash.gameObject.SetActive(true);

            if (_impactRoutine != null) StopCoroutine(_impactRoutine);
            _impactRoutine = StartCoroutine(FadeImpactFlash());
        }

        private IEnumerator FadeImpactFlash()
        {
            float t = 0f;
            const float duration = 0.28f;
            Color c = impactFlash.color;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                c.a = 1f - Mathf.Clamp01(t / duration);
                impactFlash.color = c;
                yield return null;
            }
            impactFlash.gameObject.SetActive(false);
            _impactRoutine = null;
        }

        private void UpdateDangerWarning()
        {
            if (vibrationWarning == null) return;
            var man = LockpickingManager.Instance;

            if (man.CurrentState == LockpickingManager.LockState.Searching && !man.IsOverGap)
            {
                float danger = man.DangerLevel;
                if (danger > 0.01f)
                {
                    vibrationWarning.gameObject.SetActive(true);
                    float blinkSpeed = Mathf.Lerp(10f, 40f, danger);
                    float alpha = Mathf.PingPong(Time.unscaledTime * blinkSpeed, 1f);

                    // Красный — нажим вперёд, жёлтый — перекрут в сторону
                    Color c = man.PressureDanger >= man.AngleDanger
                        ? new Color(1f, 0.2f, 0.15f, 1f)
                        : new Color(1f, 0.85f, 0.2f, 1f);
                    c.a = alpha;
                    vibrationWarning.color = c;
                }
                else vibrationWarning.gameObject.SetActive(false);
            }
            else if (man.CurrentState == LockpickingManager.LockState.Broken)
            {
                vibrationWarning.gameObject.SetActive(true);
                Color c = vibrationWarning.color;
                c.a = 1f;
                vibrationWarning.color = c;
            }
            else vibrationWarning.gameObject.SetActive(false);
        }

        private void UpdatePins(int current, int total)
        {
            if (pinText != null) pinText.text = $"Штифт {current + 1} из {total}";
        }

        private void UpdateUI()
        {
            if (LockpickingManager.Instance == null || promptText == null) return;

            var man = LockpickingManager.Instance;

            switch (man.CurrentState)
            {
                case LockpickingManager.LockState.Pushing:
                case LockpickingManager.LockState.Searching:
                    promptText.gameObject.SetActive(true);
                    promptText.color = Color.white;
                    string hint = man.UsingStick ? "Правый стик — отмычка · B — отмена" : "Мышь — отмычка · Esc — отмена";
                    if (promptText.text != hint) promptText.text = hint;
                    break;
                case LockpickingManager.LockState.Unlocked:
                    promptText.gameObject.SetActive(true);
                    promptText.text = "ЗАМОК ОТКРЫТ!";
                    promptText.color = Color.green;
                    break;
                case LockpickingManager.LockState.Broken:
                    promptText.gameObject.SetActive(true);
                    promptText.text = "ОТМЫЧКА СЛОМАЛАСЬ!";
                    promptText.color = Color.red;
                    break;
            }
        }
    }
}