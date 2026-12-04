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

        public event Action<string> OnPickpocketPromptChanged;

        private PlayerControls _controls;
        private PickpocketTarget _currentTarget;

        private void Awake() => _controls = new PlayerControls();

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
            // Блокируем во время других UI
            if ((InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
                (TradeUI.Instance != null && TradeUI.Instance.IsOpen) ||
                (ChestUI.Instance != null && ChestUI.Instance.IsOpen) ||
                (PickpocketManager.Instance != null && PickpocketManager.Instance.IsActive) ||
                (LockpickingManager.Instance != null && LockpickingManager.Instance.IsActive) ||
                DialogueRunner.IsDialogueActive)
            {
                UpdatePrompt(null);
                return;
            }

            // Ищем ближайший PickpocketTarget
            var targets = Physics.OverlapSphere(transform.position, searchRadius, npcLayer);
            PickpocketTarget nearest = null;
            float bestDist = float.MaxValue;
            foreach (var col in targets)
            {
                var target = col.GetComponentInParent<PickpocketTarget>();
                if (target == null) continue;
                float dist = Vector3.Distance(transform.position, target.transform.position);
                if (dist < bestDist) { bestDist = dist; nearest = target; }
            }

            UpdatePrompt(nearest);
        }

        private void UpdatePrompt(PickpocketTarget target)
        {
            if (_currentTarget == target) return;
            _currentTarget = target;

            if (target != null)
                OnPickpocketPromptChanged?.Invoke("[F] Обокрасть");
            else
                OnPickpocketPromptChanged?.Invoke(null);
        }

        private void OnPickpocketPressed(InputAction.CallbackContext ctx)
        {
            if (_currentTarget == null) return;

            var stats = FindFirstObjectByType<PlayerStats>();
            var inventory = FindFirstObjectByType<PlayerInventory>();

            PickpocketManager.Instance.StartPickpocket(_currentTarget, stats, inventory, (success) =>
            {
                if (success) Debug.Log("[Pickpocket] Сессия завершена успешно.");
                else Debug.Log("[Pickpocket] Провал!");
            });
        }
    }
}