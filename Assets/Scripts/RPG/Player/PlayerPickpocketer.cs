using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class PlayerPickpocketer : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float searchRadius = 2.5f;
        [SerializeField] private LayerMask npcLayer;
        [SerializeField] private PlayerController playerController;

        public event Action<string> OnPickpocketPromptChanged;

        private PlayerControls _controls;
        private PickpocketInfo _currentTarget;
        private readonly Collider[] _npcBuffer = new Collider[16];

        private void Awake()
        {
            _controls = new PlayerControls();
            playerController = FindFirstObjectByType<PlayerController>();
        }

        private void OnEnable()
        {
            _controls.Player.Enable();
            _controls.Player.Pickpocket.performed += OnPickpocketPressed;
        }
        private void OnDisable()
        {
            _controls.Player.Disable();
            _controls.Player.Pickpocket.performed -= OnPickpocketPressed;
        }

        private void Update()
        {
            if (playerController != null && !playerController.IsCrouching)
            {
                UpdatePrompt(null);
                return;
            }

            if (ModalManager.Instance != null && ModalManager.Instance.CurrentSnapshot.HasAny)
            {
                UpdatePrompt(null);
                return;
            }

            if (WorldNoteOverlay.IsOpen ||
                (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
                (TradeUI.Instance != null && TradeUI.Instance.IsOpen) ||
                (ContainerUI.Instance != null && ContainerUI.Instance.IsOpen) ||
                (PickpocketManager.Instance != null && PickpocketManager.Instance.IsActive) ||
                (LockpickingManager.Instance != null && LockpickingManager.Instance.IsActive) ||
                DialogueRunner.IsDialogueActive)
            {
                UpdatePrompt(null);
                return;
            }

            int count = Physics.OverlapSphereNonAlloc(
                transform.position, searchRadius, _npcBuffer, npcLayer, QueryTriggerInteraction.Collide);

            PickpocketInfo nearest = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var col = _npcBuffer[i];
                if (col == null) continue;

                var info = col.GetComponentInParent<PickpocketInfo>();
                if (info == null) continue;
                // Нельзя обокрасть мёртвого через воровство (только лут)
                if (info.Container != null && info.Container.IsOwnerDead) continue;
                float dist = Vector3.Distance(transform.position, info.transform.position);
                if (dist < bestDist) { bestDist = dist; nearest = info; }
            }

            UpdatePrompt(nearest);
        }

        private void UpdatePrompt(PickpocketInfo target)
        {
            if (_currentTarget == target) return;
            _currentTarget = target;

            if (target != null)
                OnPickpocketPromptChanged?.Invoke("[F] Воровать");
            else
                OnPickpocketPromptChanged?.Invoke(null);
        }

        private void OnPickpocketPressed(InputAction.CallbackContext ctx)
        {
            if (ModalManager.Instance != null && ModalManager.Instance.CurrentSnapshot.HasAny)
                return;

            if (playerController != null && !playerController.IsCrouching)
                return;

            if (_currentTarget == null) return;

            if (PickpocketManager.Instance == null)
            {
                Debug.LogError("[Pickpocket] PickpocketManager не найден!");
                return;
            }

            var stats = FindFirstObjectByType<PlayerStats>();
            var inventory = FindFirstObjectByType<PlayerInventory>();
            if (stats == null || inventory == null) return;

            PickpocketManager.Instance.StartPickpocket(_currentTarget, stats, inventory, (success) =>
            {
                if (success) Debug.Log("[Pickpocket] Успех.");
                else Debug.Log("[Pickpocket] Провал.");
            });
        }
    }
}