using UnityEngine;

namespace Game.RPG
{
    public class DeathScreen : MonoBehaviour, IModalWindow
    {
        public ModalType Type => ModalType.Death;
        public ModalCategory Category => ModalCategory.System;
        public bool IsOpen { get; private set; }

        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private GameObject panel;
        public GameObject FocusRoot => panel;
        private SaveManager _loadSource;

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
            UnsubscribeLoad();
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
            if (panel != null) panel.SetActive(true);
            // Пока никакого UI — просто блокируем управление.
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (panel != null) panel.SetActive(false);
        }
        public void OnLoadButtonClicked()
        {
            var saves = SaveManager.Instance;
            if (!IsOpen || saves == null || saves.IsLoading) return;
            UnsubscribeLoad();
            _loadSource = saves;
            _loadSource.OnGameLoaded += OnGameLoaded;
            _loadSource.LoadGame();
            if (!_loadSource.IsLoading) UnsubscribeLoad();
        }

        private void OnGameLoaded()
        {
            UnsubscribeLoad();
            if (playerHealth != null && !playerHealth.IsDead) ModalManager.Instance?.CloseModal(this);
        }

        private void UnsubscribeLoad()
        {
            if (_loadSource != null) _loadSource.OnGameLoaded -= OnGameLoaded;
            _loadSource = null;
        }
    }
}