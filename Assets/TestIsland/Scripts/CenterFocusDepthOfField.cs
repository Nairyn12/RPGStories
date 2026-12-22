using System.Collections.Generic;
using Game.RPG;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Game.TestIsland
{
    /// <summary>
    /// Фокусирует URP Depth of Field на объекте под центром экрана (перекрестием).
    /// Все параметры DOF и наведения меняются в инспекторе, в том числе в Play Mode.
    /// В Edit Mode значения синхронизируются с Volume Profile для предпросмотра в сцене.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class CenterFocusDepthOfField : MonoBehaviour
    {
        private const float RaycastStep = 0.01f;
        private const int MaxRaycastSteps = 16;
        private static readonly Vector3 CenterViewportPoint = new Vector3(0.5f, 0.5f, 0f);

        [Header("Ссылки")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Volume targetVolume;

        [Header("Фокус на объекте в центре экрана")]
        [Tooltip("Включено: фокус автоматически наводится на объект под центром экрана. Выключено: используется Manual Focus Distance.")]
        [SerializeField] private bool autoFocus = true;
        [Tooltip("Дистанция фокуса вручную (работает, когда Auto Focus выключен). В Edit Mode также используется для предпросмотра в сцене.")]
        [Min(0.1f)]
        [SerializeField] private float manualFocusDistance = 10f;
        [Tooltip("Слои объектов, которые могут быть целью фокуса.")]
        [SerializeField] private LayerMask focusMask = ~0;
        [Tooltip("Учитывать ли триггерные коллайдеры (NPC, интерактивные объекты) при поиске цели.")]
        [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Collide;
        [Tooltip("Не фокусироваться на триггерных зонах локальных Volume (болото, тёмное плато и т.п.).")]
        [SerializeField] private bool ignoreVolumeTriggers = true;
        [Tooltip("Игнорировать коллайдеры игрока при поиске цели.")]
        [SerializeField] private bool ignorePlayerColliders = true;
        [Min(0.1f)]
        [SerializeField] private float maxRayDistance = 200f;
        [Tooltip("Добавка к расстоянию до цели, метры.")]
        [SerializeField] private float focusOffset = 0f;
        [Min(0.1f)]
        [SerializeField] private float minFocusDistance = 1.5f;
        [SerializeField] private float maxFocusDistance = 120f;
        [Tooltip("Дистанция фокуса, если луч не попал ни в один объект.")]
        [SerializeField] private float fallbackFocusDistance = 20f;
        [Tooltip("Скорость сглаживания перехода фокуса. 0 — мгновенно.")]
        [Min(0f)]
        [SerializeField] private float focusSmoothing = 8f;

        [Header("Depth of Field (URP)")]
        [Tooltip("Off — выключить DOF, Bokeh — физичный фокус с размытием переднего и заднего плана, Gaussian — простое размытие по дистанции.")]
        [SerializeField] private DepthOfFieldMode mode = DepthOfFieldMode.Bokeh;
        [Tooltip("Диафрагма (Bokeh): меньше значение — сильнее размытие.")]
        [Range(1f, 32f)]
        [SerializeField] private float aperture = 4f;
        [Tooltip("Фокусное расстояние (Bokeh), мм.")]
        [Range(1f, 300f)]
        [SerializeField] private float focalLength = 50f;
        [Tooltip("Количество лепестков диафрагмы (Bokeh).")]
        [Range(3, 9)]
        [SerializeField] private int bladeCount = 6;
        [Tooltip("Кривизна лепестков диафрагмы (Bokeh). 1 — идеально круглый боке.")]
        [Range(0f, 1f)]
        [SerializeField] private float bladeCurvature = 1f;
        [Tooltip("Поворот лепестков диафрагмы (Bokeh), градусы.")]
        [Range(-180f, 180f)]
        [SerializeField] private float bladeRotation = 0f;
        [Tooltip("Высокое качество сэмплирования (Bokeh): меньше мерцания, но медленнее.")]
        [SerializeField] private bool highQualitySampling = false;

        [Tooltip("Начало размытия для режима Gaussian, метры от камеры.")]
        [Min(0f)]
        [SerializeField] private float gaussianStart = 5f;
        [Tooltip("Конец размытия для режима Gaussian, метры от камеры.")]
        [Min(0f)]
        [SerializeField] private float gaussianEnd = 30f;
        [Range(0.5f, 1.5f)]
        [SerializeField] private float gaussianMaxRadius = 1f;

        [Header("Состояние (только чтение)")]
        [Tooltip("Текущая дистанция фокуса. Обновляется в Play Mode.")]
        [SerializeField] private float currentFocusDistance = 10f;
        [Tooltip("Имя объекта, на котором сейчас фокус. Обновляется в Play Mode.")]
        [SerializeField] private string currentFocusTarget = "";

        private DepthOfField _dof;
        private Volume _dofVolume;
        private Transform _playerRoot;
        private bool _hasFocus;

        public float CurrentFocusDistance => currentFocusDistance;
        public string CurrentFocusTarget => currentFocusTarget;

        private void OnEnable()
        {
            _hasFocus = false;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                SyncProfileAssetInEditor();
#endif
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            ResolveReferences();
            UpdateFocus(0f, true);
            ApplyDofSettings();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            ResolveReferences();
            UpdateFocus(Time.deltaTime, false);
            ApplyDofSettings();
        }

        private void OnValidate()
        {
            ClampValues();

#if UNITY_EDITOR
            if (!Application.isPlaying)
                SyncProfileAssetInEditor();
#endif

            if (Application.isPlaying && _dof != null)
                ApplyDofSettings();
        }

        private void ClampValues()
        {
            manualFocusDistance = Mathf.Max(0.1f, manualFocusDistance);
            maxRayDistance = Mathf.Max(0.1f, maxRayDistance);
            minFocusDistance = Mathf.Max(0.1f, minFocusDistance);
            maxFocusDistance = Mathf.Max(minFocusDistance, maxFocusDistance);
            fallbackFocusDistance = Mathf.Clamp(fallbackFocusDistance, minFocusDistance, maxFocusDistance);
            focusSmoothing = Mathf.Max(0f, focusSmoothing);

            aperture = Mathf.Clamp(aperture, 1f, 32f);
            focalLength = Mathf.Clamp(focalLength, 1f, 300f);
            bladeCount = Mathf.Clamp(bladeCount, 3, 9);
            bladeCurvature = Mathf.Clamp01(bladeCurvature);
            bladeRotation = Mathf.Clamp(bladeRotation, -180f, 180f);
            gaussianStart = Mathf.Max(0f, gaussianStart);
            gaussianEnd = Mathf.Max(gaussianStart, gaussianEnd);
            gaussianMaxRadius = Mathf.Clamp(gaussianMaxRadius, 0.5f, 1.5f);

            currentFocusDistance = Mathf.Clamp(currentFocusDistance, minFocusDistance, maxFocusDistance);
        }

        private void ResolveReferences()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetVolume == null) targetVolume = GetComponent<Volume>();

            if (Application.isPlaying && targetVolume != null)
            {
                if (_dofVolume != targetVolume)
                {
                    _dofVolume = targetVolume;
                    _dof = null;
                }

                if (_dof == null)
                {
                    VolumeProfile profile = targetVolume.profile;
                    if (profile != null && !profile.TryGet(out _dof))
                        _dof = profile.Add<DepthOfField>(true);
                }
            }

            if (ignorePlayerColliders && _playerRoot == null)
            {
                PlayerController player = FindFirstObjectByType<PlayerController>();
                if (player != null) _playerRoot = player.transform;
            }
        }

        private void UpdateFocus(float deltaTime, bool immediate)
        {
            float targetDistance;
            string targetName;

            if (!autoFocus)
            {
                targetDistance = Mathf.Clamp(manualFocusDistance, minFocusDistance, maxFocusDistance);
                targetName = "(Manual)";
            }
            else
            {
                Camera cam = targetCamera != null ? targetCamera : Camera.main;
                if (cam == null) return;

                bool hasHit = TryGetCenterHit(cam, out float hitDistance, out string hitName);
                targetDistance = hasHit ? hitDistance + focusOffset : fallbackFocusDistance;
                targetDistance = Mathf.Clamp(targetDistance, minFocusDistance, maxFocusDistance);
                targetName = hasHit ? hitName : "";
            }

            if (immediate || !_hasFocus || focusSmoothing <= 0.0001f)
            {
                currentFocusDistance = targetDistance;
            }
            else
            {
                float t = 1f - Mathf.Exp(-focusSmoothing * Mathf.Max(0f, deltaTime));
                currentFocusDistance = Mathf.Lerp(currentFocusDistance, targetDistance, t);
            }

            currentFocusDistance = Mathf.Clamp(currentFocusDistance, minFocusDistance, maxFocusDistance);
            currentFocusTarget = targetName;
            _hasFocus = true;
        }

        private bool TryGetCenterHit(Camera cam, out float distance, out string targetName)
        {
            Ray ray = cam.ViewportPointToRay(CenterViewportPoint);
            Vector3 origin = ray.origin;
            Vector3 direction = ray.direction;
            float travelled = 0f;

            for (int i = 0; i < MaxRaycastSteps; i++)
            {
                float remaining = maxRayDistance - travelled;
                if (remaining <= 0.0001f) break;

                if (!Physics.Raycast(origin, direction, out RaycastHit hit, remaining, focusMask, triggerInteraction))
                    break;

                Collider col = hit.collider;
                if (col != null && !ShouldIgnoreCollider(col))
                {
                    distance = travelled + hit.distance;
                    targetName = col.name;
                    return true;
                }

                float step = hit.distance + RaycastStep;
                if (step >= remaining) break;
                travelled += step;
                origin += direction * step;
            }

            distance = 0f;
            targetName = "";
            return false;
        }

        private bool ShouldIgnoreCollider(Collider col)
        {
            if (col == null) return false;

            if (ignoreVolumeTriggers && col.isTrigger && col.GetComponentInParent<Volume>() != null)
                return true;

            if (!ignorePlayerColliders) return false;
            if (_playerRoot == null) return false;
            Transform t = col.transform;
            return t == _playerRoot || t.IsChildOf(_playerRoot);
        }

        private void ApplyDofSettings()
        {
            if (_dof == null) return;
            float focus = autoFocus ? currentFocusDistance : manualFocusDistance;
            ApplyDofSettingsTo(_dof, focus);
        }

        /// <summary>
        /// Применяет настройки компонента к указанному DepthOfField. Возвращает true, если что-то изменилось.
        /// </summary>
        public bool ApplyDofSettingsTo(DepthOfField dof, float focusDistance)
        {
            if (dof == null) return false;

            bool changed = false;
            bool shouldBeActive = mode != DepthOfFieldMode.Off;
            if (dof.active != shouldBeActive)
            {
                dof.active = shouldBeActive;
                changed = true;
            }

            changed |= OverrideIfChanged(dof.mode, mode);
            changed |= OverrideIfChanged(dof.focusDistance, Mathf.Max(0.1f, focusDistance));
            changed |= OverrideIfChanged(dof.aperture, aperture);
            changed |= OverrideIfChanged(dof.focalLength, focalLength);
            changed |= OverrideIfChanged(dof.bladeCount, bladeCount);
            changed |= OverrideIfChanged(dof.bladeCurvature, bladeCurvature);
            changed |= OverrideIfChanged(dof.bladeRotation, bladeRotation);
            changed |= OverrideIfChanged(dof.highQualitySampling, highQualitySampling);
            changed |= OverrideIfChanged(dof.gaussianStart, gaussianStart);
            changed |= OverrideIfChanged(dof.gaussianEnd, gaussianEnd);
            changed |= OverrideIfChanged(dof.gaussianMaxRadius, gaussianMaxRadius);
            return changed;
        }

        private static bool OverrideIfChanged<T>(VolumeParameter<T> parameter, T value)
        {
            if (parameter.overrideState && EqualityComparer<T>.Default.Equals(parameter.value, value))
                return false;
            parameter.Override(value);
            return true;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Синхронизирует значения из инспектора с общим Volume Profile в Edit Mode (для предпросмотра в сцене).
        /// </summary>
        public bool SyncProfileAssetInEditor()
        {
            if (Application.isPlaying) return false;
            if (targetVolume == null) targetVolume = GetComponent<Volume>();
            if (targetVolume == null) return false;

            VolumeProfile profile = targetVolume.sharedProfile;
            if (profile == null) return false;

            if (!profile.TryGet(out DepthOfField dof))
            {
                dof = profile.Add<DepthOfField>(true);
                if (EditorUtility.IsPersistent(profile))
                    AssetDatabase.AddObjectToAsset(dof, profile);
            }

            float focus = autoFocus ? currentFocusDistance : manualFocusDistance;
            if (!ApplyDofSettingsTo(dof, focus)) return false;

            EditorUtility.SetDirty(dof);
            EditorUtility.SetDirty(profile);
            return true;
        }
#endif
    }
}
