using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class LockpickingUI : MonoBehaviour
    {
        public static LockpickingUI Instance { get; private set; }

        [Header("Text UI")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TextMeshProUGUI promptText;
        [SerializeField] private TextMeshProUGUI pinText;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            panel.SetActive(false);
            if (LockpickingManager.Instance != null)
            {
                LockpickingManager.Instance.OnStateChanged += UpdateUI;
                LockpickingManager.Instance.OnPinChanged += UpdatePins;
            }
        }

        private void OnDestroy()
        {
            if (LockpickingManager.Instance != null)
            {
                LockpickingManager.Instance.OnStateChanged -= UpdateUI;
                LockpickingManager.Instance.OnPinChanged -= UpdatePins;
            }
        }

        public void Show() => panel.SetActive(true);
        public void Hide() => panel.SetActive(false);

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