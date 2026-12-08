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
        [SerializeField] private TextMeshProUGUI promptText;
        [SerializeField] private TextMeshProUGUI pinText;
        [SerializeField] private Image vibrationWarning;

        [Header("Visual Maze UI")]
        [SerializeField] private RectTransform lockArea;
        [SerializeField] private RectTransform pickIcon;
        [SerializeField] private RectTransform wallLeft;
        [SerializeField] private RectTransform wallRight;
        [SerializeField] private float wallThickness = 10f;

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
            IsOpen = false;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);

            if (LockpickingManager.Instance != null)
            {
                LockpickingManager.Instance.OnStateChanged += UpdateUI;
                LockpickingManager.Instance.OnPinChanged += UpdatePins;
            }
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
            if (LockpickingManager.Instance != null)
            {
                LockpickingManager.Instance.OnStateChanged -= UpdateUI;
                LockpickingManager.Instance.OnPinChanged -= UpdatePins;
            }
        }

        // ==== IModalWindow ====
        public void OnModalShow()
        {
            IsOpen = true;
            if (panel != null) panel.SetActive(true);
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (panel != null) panel.SetActive(false);
        }

        // ==== Остальной код без изменений ====
        private void Update()
        {
            if (LockpickingManager.Instance == null || !LockpickingManager.Instance.IsActive) return;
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
            float pickY = -(areaHeight / 2f) + (man.CurrentDepth / man.MaxDepth) * areaHeight;
            pickIcon.anchoredPosition = new Vector2(pickX, pickY);

            if (man.CurrentState == LockpickingManager.LockState.Pushing || man.CurrentState == LockpickingManager.LockState.Searching)
            {
                float wallY = -(areaHeight / 2f) + (man.TargetDepth / man.MaxDepth) * areaHeight;
                float leftEdge = -areaWidth / 2;
                float gapLeft = (man.TargetAngle - man.AngleTolerance) / man.MaxAngle * (areaWidth / 2);
                float leftWidth = Mathf.Max(0, gapLeft - leftEdge);
                wallLeft.anchoredPosition = new Vector2(leftEdge + leftWidth / 2, wallY);
                wallLeft.sizeDelta = new Vector2(leftWidth, wallThickness);

                float gapRight = (man.TargetAngle + man.AngleTolerance) / man.MaxAngle * (areaWidth / 2);
                float rightEdge = areaWidth / 2;
                float rightWidth = Mathf.Max(0, rightEdge - gapRight);
                wallRight.anchoredPosition = new Vector2(gapRight + rightWidth / 2, wallY);
                wallRight.sizeDelta = new Vector2(rightWidth, wallThickness);

                wallLeft.gameObject.SetActive(true);
                wallRight.gameObject.SetActive(true);
            }
            else
            {
                wallLeft.gameObject.SetActive(false);
                wallRight.gameObject.SetActive(false);
            }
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
                    Color c = vibrationWarning.color;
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
            if (pinText != null) pinText.text = $"Штифт: {current + 1} / {total}";
        }

        private void UpdateUI()
        {
            if (LockpickingManager.Instance == null || promptText == null) return;

            switch (LockpickingManager.Instance.CurrentState)
            {
                case LockpickingManager.LockState.Pushing:
                    promptText.text = "Ведите мышь ВВЕРХ";
                    promptText.color = Color.white;
                    break;
                case LockpickingManager.LockState.Searching:
                    promptText.text = "Ищите паз, двигая мышь ВЛЕВО/ВПРАВО";
                    promptText.color = Color.yellow;
                    break;
                case LockpickingManager.LockState.Unlocked:
                    promptText.text = "ЗАМОК ОТКРЫТ!";
                    promptText.color = Color.green;
                    break;
                case LockpickingManager.LockState.Broken:
                    promptText.text = "ОТМЫЧКА СЛОМАЛАСЬ!";
                    promptText.color = Color.red;
                    break;
            }
        }
    }
}