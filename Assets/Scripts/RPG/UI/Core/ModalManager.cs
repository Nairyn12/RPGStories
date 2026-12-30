using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class ModalManager : MonoBehaviour
    {
        public static ModalManager Instance { get; private set; }

        [Header("HUD & Hotbar")]
        [SerializeField] private GameObject playerHUD;
        [SerializeField] private GameObject hotbarPanel;

        [Header("Feedback")]
        [SerializeField] private ToastUI toastUI;

        [Header("Debug")]
        [SerializeField] private bool logStateChanges = false;

        // ==== Регистрация окон ====
        private readonly Dictionary<ModalType, IModalWindow> _windows = new();

        // ==== Текущее состояние ====
        private ModalType _currentSystem = ModalType.None;
        private ModalType _currentInfo = ModalType.None;
        private ModalType _currentInteractive = ModalType.None;

        private PlayerController _playerController;
        private PlayerControls _controls;

        public event Action<ModalSnapshot> OnStateChanged;
        public ModalSnapshot CurrentSnapshot => BuildSnapshot();
        private int _closedFrame = -1;
        public bool BlocksGameplayInput => CurrentSnapshot.HasAny || _closedFrame == Time.frameCount;

        public IModalWindow GetWindow(ModalType type) => _windows.TryGetValue(type, out var window) ? window : null;

        public void ShowToast(string message, ToastKind kind = ToastKind.Info)
        {
            if (toastUI != null)
                toastUI.Show(message, kind);
            else
                Debug.Log($"[Toast] {message}");
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _controls = new PlayerControls();
        }

        private void Start()
        {
            _playerController = FindFirstObjectByType<PlayerController>();
            if (_playerController != null) _playerController.enabled = true;

            // Подписка на Cancel живёт в OnEnable/OnDisable, чтобы не дублироваться.

            // Применяем начальное состояние (всё закрыто, время идёт)
            ApplyGlobalEffects();
            OnStateChanged?.Invoke(BuildSnapshot());
            if (GetComponent<GamepadModalPointer>() == null)
                gameObject.AddComponent<GamepadModalPointer>();
        }

        private void OnEnable()
        {
            if (_controls != null) _controls.Player.Enable();
            if (_controls != null) _controls.Player.Cancel.performed += OnEscPressed;
        }

        private void OnDisable()
        {
            if (_controls != null) _controls.Player.Disable();
            if (_controls != null) _controls.Player.Cancel.performed -= OnEscPressed;
        }

        private void OnDestroy() => _controls?.Dispose();

        // ==== ПУБЛИЧНЫЙ API ====

        /// <summary>Каждое окно регистрируется при старте.</summary>
        public void Register(IModalWindow window)
        {
            if (window == null) return;
            if (_windows.ContainsKey(window.Type))
            {
                Debug.LogWarning($"[ModalManager] Окно {window.Type} уже зарегистрировано!");
                return;
            }
            _windows[window.Type] = window;
        }

        public void Unregister(IModalWindow window)
        {
            if (window == null) return;
            _windows.Remove(window.Type);
        }

        /// <summary>Запрос на открытие окна.</summary>
        public void OpenModal(IModalWindow window, bool force = false)
        {
            if (window == null || window.IsOpen) return;

            var category = window.Category;

            if (category == ModalCategory.System)
            {
                CloseCurrent(ModalCategory.Interactive);
                CloseCurrent(ModalCategory.Info);
                CloseCurrent(ModalCategory.System);

                _currentSystem = window.Type;
                window.OnModalShow();
            }
            else if (category == ModalCategory.Info)
            {
                // Info не открывается, если открыт System
                if (_currentSystem != ModalType.None) return;

                // 🛠 Info не открывается поверх Interactive (кроме force)
                if (!force && _currentInteractive != ModalType.None) return;

                CloseCurrent(ModalCategory.Info);
                _currentInfo = window.Type;
                window.OnModalShow();
            }
            else if (category == ModalCategory.Interactive)
            {
                if (_currentSystem != ModalType.None) return;
                if (_currentInteractive != ModalType.None) return;

                _currentInteractive = window.Type;
                window.OnModalShow();
            }

            ApplyGlobalEffects();
            NotifyStateChanged();
        }

        /// <summary>Закрыть окно.</summary>
        public void CloseModal(IModalWindow window)
        {
            if (window == null || !window.IsOpen) return;

            var category = window.Category;
            _closedFrame = Time.frameCount;
            GetComponent<GamepadModalPointer>()?.CancelPointer();

            if (category == ModalCategory.System && _currentSystem == window.Type)
            {
                _currentSystem = ModalType.None;
            }
            else if (category == ModalCategory.Info && _currentInfo == window.Type)
            {
                _currentInfo = ModalType.None;
            }
            else if (category == ModalCategory.Interactive && _currentInteractive == window.Type)
            {
                _currentInteractive = ModalType.None;
            }

            window.OnModalHide();
            ApplyGlobalEffects();
            NotifyStateChanged();
        }

        /// <summary>Закрыть текущее окно в категории.</summary>
        public void CloseCurrent(ModalCategory category)
        {
            ModalType currentType = ModalType.None;
            if (category == ModalCategory.System) currentType = _currentSystem;
            else if (category == ModalCategory.Info) currentType = _currentInfo;
            else if (category == ModalCategory.Interactive) currentType = _currentInteractive;

            if (currentType == ModalType.None) return;
            if (_windows.TryGetValue(currentType, out var window) && window.IsOpen)
            {
                CloseModal(window);
            }
        }

        // ==== ХОТКЕИ ====

        private void OnEscPressed(InputAction.CallbackContext ctx)
        {
            if (_currentSystem != ModalType.None) return;

            if (_currentInteractive != ModalType.None)
            {
                // Воровство — выход со штрафом
                if (_currentInteractive == ModalType.Pickpocket && PickpocketManager.Instance != null)
                {
                    PickpocketManager.Instance.ExitByUser();
                    return;
                }

                // Взлом — отмена без поломки отмычки
                if (_currentInteractive == ModalType.Lockpick && LockpickingManager.Instance != null)
                {
                    LockpickingManager.Instance.CancelLockpick();
                    return;
                }

                CloseCurrent(ModalCategory.Interactive);
                return;
            }

            // Esc закрывает и информационные окна (инвентарь, журнал, статы)
            if (_currentInfo != ModalType.None)
                CloseCurrent(ModalCategory.Info);
        }

        /// <summary>
        /// Хоткей Info-окна (Tab/J/C). Вызывается из самих окон.
        /// Если окно уже открыто — закрывается. Иначе открывается вместо текущего Info.
        /// </summary>
        public void ToggleInfoWindow(IModalWindow window)
        {
            if (window == null) return;

            if (_currentSystem != ModalType.None) return;
            if (_currentInteractive != ModalType.None) return;

            if (_currentInfo == window.Type)
                CloseModal(window);
            else
                OpenModal(window);
        }

        // ==== ГЛОБАЛЬНЫЕ ЭФФЕКТЫ ====

        private void ApplyGlobalEffects()
        {
            var snap = BuildSnapshot();

            // 🛠 Для Death (System) timeScale = 1 (мир продолжает жить)
            if (_currentSystem == ModalType.Death)
                Time.timeScale = 1f;
            else
                Time.timeScale = snap.IsPaused ? 0f : 1f;

            Cursor.lockState = snap.HasAny ? CursorLockMode.None : CursorLockMode.Locked;
            RefreshCursorVisibility();

            if (_playerController != null)
                _playerController.enabled = !snap.HasAny;

            if (playerHUD != null) playerHUD.SetActive(snap.ShowHUD);
            // Хотбар показываем и поверх инвентаря/журнала, чтобы в него можно
            // было перетаскивать предметы и видеть назначенные слоты.
            if (hotbarPanel != null)
                hotbarPanel.SetActive(!snap.HasSystem && !snap.HasInteractive);

            if (logStateChanges)
                Debug.Log($"[ModalManager] System={_currentSystem}, Info={_currentInfo}, Interactive={_currentInteractive}, Paused={snap.IsPaused}");
        }


        internal void RefreshCursorVisibility() => Cursor.visible = CurrentSnapshot.HasAny && !GamepadModalPointer.UsingGamepad;

        // ==== ВСПОМОГАТЕЛЬНОЕ ====

        private ModalSnapshot BuildSnapshot()
        {
            return new ModalSnapshot
            {
                CurrentSystem = _currentSystem,
                CurrentInfo = _currentInfo,
                CurrentInteractive = _currentInteractive
            };
        }

        private void NotifyStateChanged()
        {
            OnStateChanged?.Invoke(BuildSnapshot());
        }
    }
}