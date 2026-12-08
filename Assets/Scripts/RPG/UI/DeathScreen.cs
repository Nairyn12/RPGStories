using UnityEngine;

namespace Game.RPG
{
    public class DeathScreen : MonoBehaviour, IModalWindow
    {
        public ModalType Type => ModalType.Death;
        public ModalCategory Category => ModalCategory.System;
        public bool IsOpen { get; private set; }

        [SerializeField] private PlayerHealth playerHealth;

        private void Start()
        {
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();

            if (playerHealth != null)
                playerHealth.OnDeath += OnPlayerDeath;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        private void OnDestroy()
        {
            if (playerHealth != null)
                playerHealth.OnDeath -= OnPlayerDeath;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
        }

        private void OnPlayerDeath()
        {
            Debug.Log("[DeathScreen] Игрок погиб.");
            if (ModalManager.Instance != null)
                ModalManager.Instance.OpenModal(this);
        }

        public void OnModalShow()
        {
            IsOpen = true;
            // Пока никакого UI — просто блокируем управление.
        }

        public void OnModalHide()
        {
            IsOpen = false;
        }
    }
}