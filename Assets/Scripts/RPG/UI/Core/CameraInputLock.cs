using Unity.Cinemachine;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Отключает ввод камеры, пока открыто любое модальное окно.
    /// Время при этом не останавливается — блокируется только управление камерой.
    /// </summary>
    [RequireComponent(typeof(CinemachineInputAxisController))]
    public class CameraInputLock : MonoBehaviour
    {
        [SerializeField] private bool recoverMouseInEditor;

        private CinemachineInputAxisController _input;
        private bool _subscribed;

        private void Awake()
        {
            _input = GetComponent<CinemachineInputAxisController>();
        }

        private void Start()
        {
            if (ModalManager.Instance == null) return;

            ModalManager.Instance.OnStateChanged += HandleModalState;
            _subscribed = true;
            HandleModalState(ModalManager.Instance.CurrentSnapshot);
        }

        private void OnDestroy()
        {
            if (_subscribed && ModalManager.Instance != null)
                ModalManager.Instance.OnStateChanged -= HandleModalState;
        }

#if UNITY_EDITOR
        private void LateUpdate()
        {
            if (!recoverMouseInEditor || !Application.isFocused)
                return;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || mouse.enabled)
                return;

            // Play Mode can leave the pointer disabled after the Game view regains focus.
            if (UnityEditor.EditorWindow.focusedWindow?.GetType().FullName == "UnityEditor.GameView")
                UnityEngine.InputSystem.InputSystem.EnableDevice(mouse);
        }
#endif

        private void Update()
        {
            if (_subscribed && _input != null && !_input.enabled && ModalManager.Instance != null &&
                !ModalManager.Instance.BlocksGameplayInput)
                _input.enabled = true;
        }

        private void HandleModalState(ModalSnapshot snapshot)
        {
            if (_input != null)
                _input.enabled = !snapshot.HasAny && !ModalManager.Instance.BlocksGameplayInput;
        }
    }
}
