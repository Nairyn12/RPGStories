using System.Collections;
using TMPro;
using UnityEngine;

namespace Game.RPG
{
    public class LevelUpNotification : MonoBehaviour
    {
        [SerializeField] private PlayerLeveling playerLeveling;
        [SerializeField] private GameObject notificationPanel;
        [SerializeField] private TextMeshProUGUI notificationText;

        private void Start()
        {
            if (playerLeveling == null) playerLeveling = FindFirstObjectByType<PlayerLeveling>();
            if (playerLeveling != null) playerLeveling.OnLevelUp += ShowNotification;

            if (notificationPanel != null) notificationPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (playerLeveling != null) playerLeveling.OnLevelUp -= ShowNotification;
        }

        private void ShowNotification(int newLevel)
        {
            if (notificationPanel == null) return;
            StopAllCoroutines();
            StartCoroutine(NotificationRoutine(newLevel));
        }

        private IEnumerator NotificationRoutine(int newLevel)
        {
            notificationPanel.SetActive(true);
            if (notificationText != null)
                notificationText.text = $"УРОВЕНЬ {newLevel}!\nДоступны новые очки навыков.";

            // Ждем 3 секунды
            yield return new WaitForSecondsRealtime(3f);

            notificationPanel.SetActive(false);
        }
    }
}