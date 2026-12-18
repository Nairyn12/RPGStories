using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float interactDistance = 3f;
        [SerializeField] private LayerMask interactLayer;

        public event Action<string> OnInteractPromptChanged;
        public IInteractable CurrentInteractable => _currentInteractable;

        private PlayerControls _controls;
        private IInteractable _currentInteractable;
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[16];

        private void Awake()
        {
            _controls = new PlayerControls();

            // Для прицеливания используем итоговую рендер-камеру, а не виртуальную.
            if (Camera.main != null)
                cameraTransform = Camera.main.transform;
        }

        private void OnEnable()
        {
            _controls.Player.Enable();
            _controls.Player.Interact.performed += OnInteractPressed;
        }
        private void OnDisable()
        {
            _controls.Player.Disable();
            _controls.Player.Interact.performed -= OnInteractPressed;
        }

        private void Update()
        {
            if (cameraTransform == null) return;

            if (WorldNoteOverlay.IsOpen)
            {
                ClearCurrentInteractable();
                return;
            }

            // Любое модальное окно (включая персонажа) блокирует наведение и взаимодействие.
            if (ModalManager.Instance != null && ModalManager.Instance.CurrentSnapshot.HasAny)
            {
                ClearCurrentInteractable();
                return;
            }

            // 🛠 Заменено ContainerUI → ContainerUI
            if ((TradeUI.Instance != null && TradeUI.Instance.IsOpen) ||
                (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
                (ContainerUI.Instance != null && ContainerUI.Instance.IsOpen) ||
                (PickpocketManager.Instance != null && PickpocketManager.Instance.IsActive) ||
                (LockpickingManager.Instance != null && LockpickingManager.Instance.IsActive) ||
                DialogueRunner.IsDialogueActive)
            {
                ClearCurrentInteractable();
                return;
            }

            Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
            int hitCount = Physics.RaycastNonAlloc(
                ray, _hitBuffer, interactDistance, interactLayer, QueryTriggerInteraction.Collide);

            IInteractable nearest = null;
            float nearestDistance = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                var hit = _hitBuffer[i];
                if (hit.collider == null) continue;

                IInteractable candidate = null;
                if (hit.collider.TryGetComponent(out LockedObject lockedObj))
                    candidate = lockedObj;
                else
                    candidate = hit.collider.GetComponentInParent<IInteractable>();

                if (candidate != null && hit.distance < nearestDistance)
                {
                    nearestDistance = hit.distance;
                    nearest = candidate;
                }
            }

            if (nearest != null)
            {
                HandleInteractable(nearest);
                return;
            }

            ClearCurrentInteractable();
        }

        private void HandleInteractable(IInteractable interactable)
        {
            if (interactable is UnityEngine.Object obj && obj == null)
            {
                ClearCurrentInteractable();
                return;
            }

            if (_currentInteractable != interactable)
            {
                _currentInteractable = interactable;
                OnInteractPromptChanged?.Invoke(interactable.GetInteractionText());
            }
        }

        private void OnInteractPressed(InputAction.CallbackContext ctx)
        {
            if (WorldNoteOverlay.IsOpen)
                return;

            if (ModalManager.Instance != null && ModalManager.Instance.CurrentSnapshot.HasAny)
                return;

            if ((TradeUI.Instance != null && TradeUI.Instance.IsOpen) ||
                (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
                (ContainerUI.Instance != null && ContainerUI.Instance.IsOpen) ||
                (PickpocketManager.Instance != null && PickpocketManager.Instance.IsActive) ||
                (LockpickingManager.Instance != null && LockpickingManager.Instance.IsActive) ||
                DialogueRunner.IsDialogueActive)
                return;

            if (_currentInteractable != null)
            {
                _currentInteractable.Interact(gameObject);
                ClearCurrentInteractable();
            }
        }

        private void ClearCurrentInteractable()
        {
            if (_currentInteractable != null)
            {
                _currentInteractable = null;
                OnInteractPromptChanged?.Invoke(null);
            }
        }
    }
}