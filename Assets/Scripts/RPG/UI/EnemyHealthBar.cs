using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class EnemyHealthBar : MonoBehaviour
    {
        [SerializeField] private Image fillImage;
        [SerializeField] private Vector3 offset = new Vector3(0, 2f, 0); // Высота над головой

        [Header("Visibility")]
        [Tooltip("Сколько секунд полоска остаётся видимой после окончания боя")]
        [SerializeField] private float hideDelayAfterCombat = 10f;
        [Tooltip("Длительность плавного исчезновения, сек")]
        [SerializeField] private float fadeOutDuration = 1f;

        private EnemyHealth _enemyHealth;
        private EnemyAI _enemyAI;
        private Transform _target;
        private Camera _mainCamera;
        private CanvasGroup _canvasGroup;

        private bool _wasInCombat;
        private float _combatEndTime = -1f;
        private float _currentAlpha;

        public void Initialize(EnemyHealth health, Transform target, EnemyAI enemyAI = null)
        {
            if (_enemyHealth != null)
                _enemyHealth.OnHealthChanged -= UpdateBar;

            _enemyHealth = health;
            _enemyAI = enemyAI;
            _target = target;
            _mainCamera = Camera.main;

            EnsureCanvasGroup();
            _canvasGroup.alpha = 0f;
            _currentAlpha = 0f;
            _wasInCombat = false;
            _combatEndTime = -1f;

            if (fillImage != null)
            {
                fillImage.raycastTarget = false;
                fillImage.enabled = true;
            }

            if (_enemyHealth != null)
            {
                _enemyHealth.OnHealthChanged += UpdateBar;
                UpdateBar(_enemyHealth.CurrentHealth, _enemyHealth.MaxHealth);
            }

            gameObject.SetActive(true);
        }

        private void Awake()
        {
            EnsureCanvasGroup();
        }

        private void Start()
        {
            EnsureCanvasGroup();
        }

        private void EnsureCanvasGroup()
        {
            if (_canvasGroup != null) return;
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
        }

        private bool IsBlockedByUI()
        {
            if (ModalManager.Instance != null && ModalManager.Instance.CurrentSnapshot.HasAny)
                return true;
            return Time.timeScale <= 0f;
        }

        private void LateUpdate()
        {
            EnsureCanvasGroup();

            if (_target == null || _enemyHealth == null)
            {
                _canvasGroup.alpha = 0f;
                return;
            }

            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null)
            {
                _canvasGroup.alpha = 0f;
                return;
            }

            // Полоска не должна показываться поверх открытого UI и на паузе.
            if (IsBlockedByUI())
            {
                _canvasGroup.alpha = 0f;
                return;
            }

            bool inCombat = _enemyAI != null && _enemyAI.IsInCombat;
            float now = Time.time;

            if (inCombat)
            {
                _wasInCombat = true;
                _combatEndTime = -1f;
                _currentAlpha = 1f;
            }
            else if (_wasInCombat)
            {
                if (_combatEndTime < 0f) _combatEndTime = now;

                float elapsed = now - _combatEndTime;
                float delay = Mathf.Max(0f, hideDelayAfterCombat);
                if (elapsed <= delay)
                {
                    _currentAlpha = 1f;
                }
                else
                {
                    float fade = Mathf.Max(0.01f, fadeOutDuration);
                    _currentAlpha = 1f - Mathf.Clamp01((elapsed - delay) / fade);
                    if (_currentAlpha <= 0.0001f)
                    {
                        _currentAlpha = 0f;
                        _wasInCombat = false;
                        _combatEndTime = -1f;
                    }
                }
            }
            else
            {
                _currentAlpha = 0f;
            }

            if (_currentAlpha <= 0f)
            {
                _canvasGroup.alpha = 0f;
                return;
            }

            // Переводим мировую позицию врага в координаты экрана (пиксели).
            Vector3 screenPos = _mainCamera.WorldToScreenPoint(_target.position + offset);

            // Если враг за спиной камеры (Z < 0) — прячем полоску.
            if (screenPos.z < 0f)
            {
                _canvasGroup.alpha = 0f;
                return;
            }

            transform.position = screenPos;
            _canvasGroup.alpha = _currentAlpha;
        }

        private void UpdateBar(float current, float max)
        {
            if (fillImage != null)
                fillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        }

        private void OnDestroy()
        {
            if (_enemyHealth != null)
                _enemyHealth.OnHealthChanged -= UpdateBar;
        }
    }
}
