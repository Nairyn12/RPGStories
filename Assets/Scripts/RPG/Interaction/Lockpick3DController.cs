using UnityEngine;

namespace Game.RPG
{
    public class Lockpick3DController : MonoBehaviour
    {
        [Header("Models")]
        [SerializeField] private Transform lockModel;
        [SerializeField] private Transform pickModel;

        [Header("Movement Settings")]
        [Tooltip("Насколько глубоко отмычка входит в замок по оси Z (визуально)")]
        [SerializeField] private float maxDepthDistance = 1.5f;

        [Tooltip("Во сколько раз сократить визуальный путь вглубь (например, 10)")]
        [SerializeField] private float depthReductionFactor = 10f;

        [Tooltip("Максимальный угол поворота отмычки вокруг своей оси")]
        [SerializeField] private float maxRotationAngle = 90f;

        [Header("Vibration Settings")]
        [Tooltip("Максимальная амплитуда дрожания (в юнитах)")]
        [SerializeField] private float shakeAmplitude = 0.03f;
        [Tooltip("Скорость дрожания (частота синусоиды)")]
        [SerializeField] private float shakeFrequency = 50f;

        private Vector3 _pickDefaultPos;

        private void Start()
        {
            if (pickModel != null)
                _pickDefaultPos = pickModel.localPosition;
        }

        private void Update()
        {
            if (LockpickingManager.Instance == null || !LockpickingManager.Instance.IsActive)
                return;

            var man = LockpickingManager.Instance;

            // 1. Прогресс глубины (от 0 до 1)
            float depthRatio = man.CurrentDepth / man.MaxDepth;

            // 2. Прогресс угла (от -1 до 1)
            float angleRatio = man.CurrentAngle / man.MaxAngle;

            // Применяем делитель к визуальной глубине
            float visualDepth = depthRatio * (maxDepthDistance / Mathf.Max(1f, depthReductionFactor));

            // Базовая позиция отмычки (по оси Z)
            Vector3 targetPos = _pickDefaultPos + new Vector3(0, 0, visualDepth);

            // ИНВЕРСИЯ ПОВОРОТА
            float targetAngle = -angleRatio * maxRotationAngle;

            // 🛠 ПЛАВНОЕ ДРОЖАНИЕ (Тряска)
            if (man.DangerLevel > 0f && pickModel != null)
            {
                // Используем синусоиду для плавного покачивания
                float currentShakeAmplitude = man.DangerLevel * shakeAmplitude;
                float time = Time.unscaledTime * shakeFrequency;

                // Разные оси с разным смещением фазы, чтобы двигалось по кругу/эллипсу
                float shakeX = Mathf.Sin(time) * currentShakeAmplitude;
                float shakeY = Mathf.Cos(time * 1.3f) * currentShakeAmplitude;

                // Смещение применяется только к локальной позиции модели внутри Pivot (или напрямую)
                targetPos += new Vector3(shakeX, shakeY, 0);
            }

            // Применяем к модели
            if (pickModel != null)
            {
                pickModel.localPosition = targetPos;
                pickModel.localRotation = Quaternion.Euler(0, 0, targetAngle);
            }
        }
    }
}