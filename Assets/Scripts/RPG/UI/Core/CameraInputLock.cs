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

        private void HandleModalState(ModalSnapshot snapshot)
        {
            if (_input != null)
                _input.enabled = !snapshot.HasAny;
        }
    }
}
