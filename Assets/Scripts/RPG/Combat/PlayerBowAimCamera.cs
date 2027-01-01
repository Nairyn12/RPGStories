using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Приближает камеру от третьего лица к правому глазу/щеке при натяжении лука.
    /// Работает после CinemachineBrain: запоминает обычную позу камеры как «виртуальную»
    /// для расчёта точки прицела и плавно подменяет итоговую позу камеры на прицельную.
    /// На выстреле/окончании прицеливания мгновенно возвращает обычную камеру.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    [RequireComponent(typeof(Camera))]
    public sealed class PlayerBowAimCamera : MonoBehaviour
    {
        [Header("Aim Camera")]
        [Tooltip("Смещение от кости головы к правому глазу/щеке (в осях головы): вправо, вверх, вперёд")]
        [SerializeField] private Vector3 rightEyeOffset = new Vector3(0.075f, 0.065f, 0.13f);
        [Tooltip("Отвод камеры назад вдоль линии прицела, чтобы лук, тетива и стрела помещались в кадре")]
        [SerializeField] private float aimBackOffset = 0.55f;
        [Tooltip("Смещение камеры вправо от линии глаза, чтобы лук был слева-снизу")]
        [SerializeField] private float aimRightOffset = 0.28f;
        [Tooltip("Смещение камеры вверх от линии глаза")]
        [SerializeField] private float aimUpOffset = 0.08f;
        [SerializeField] private float bodyHideMinZoom = 0.001f;

        private Camera _camera;
        private PlayerCombat _combat;
        private Animator _animator;
        private Transform _head;

        private Ray _regularRay;
        private bool _hasRegularRay;
        private Vector3 _regularPosition;
        private Quaternion _regularRotation;

        private float _zoom;
        private int _lastBowShotSerial;
        private bool _bodyHidden;
        private Renderer[] _hiddenRenderers;
        private bool[] _hiddenRendererStates;

        public bool IsZoomActive => _zoom > 0.0001f;
        public float ZoomAmount => _zoom;

        public void Initialize(PlayerCombat combat)
        {
            _combat = combat;
            ResolvePlayerReferences();
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _lastBowShotSerial = 0;
        }

        private void OnDisable()
        {
            RestoreBodyRenderers();
            _zoom = 0f;
        }

        private void OnDestroy()
        {
            RestoreBodyRenderers();
        }

        public void ResetZoom()
        {
            _zoom = 0f;
            RestoreBodyRenderers();
        }

        public bool TryGetAimRay(out Ray ray)
        {
            if (_hasRegularRay)
            {
                ray = _regularRay;
                return true;
            }
            Camera cam = _camera != null ? _camera : GetComponent<Camera>();
            if (cam != null)
            {
                ray = new Ray(cam.transform.position, cam.transform.forward);
                return true;
            }
            ray = default;
            return false;
        }

        private void ResolvePlayerReferences()
        {
            if (_combat == null)
                _combat = FindFirstObjectByType<PlayerCombat>();
            if (_combat == null) return;
            if (_animator == null)
            {
                PlayerAnimator[] playerAnimators = _combat.GetComponentsInChildren<PlayerAnimator>(true);
                for (int i = 0; i < playerAnimators.Length; i++)
                {
                    PlayerAnimator candidate = playerAnimators[i];
                    if (candidate == null || !candidate.gameObject.activeInHierarchy) continue;
                    Animator candidateAnimator = candidate.GetComponent<Animator>();
                    if (candidateAnimator != null && candidateAnimator.isHuman)
                    {
                        _animator = candidateAnimator;
                        break;
                    }
                }
                if (_animator == null)
                {
                    Animator[] animators = _combat.GetComponentsInChildren<Animator>(true);
                    for (int i = 0; i < animators.Length; i++)
                    {
                        Animator candidate = animators[i];
                        if (candidate != null && candidate.isActiveAndEnabled && candidate.isHuman)
                        {
                            _animator = candidate;
                            break;
                        }
                    }
                }
            }
            if (_animator != null && _animator.isHuman)
            {
                Transform humanHead = _animator.GetBoneTransform(HumanBodyBones.Head);
                if (humanHead != null) _head = humanHead;
            }
        }

        private void LateUpdate()
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_combat == null) ResolvePlayerReferences();

            // CinemachineBrain уже обновил камеру в этом кадре — запоминаем обычную (неприцельную) позу.
            _regularPosition = transform.position;
            _regularRotation = transform.rotation;
            _regularRay = new Ray(_regularPosition, _regularRotation * Vector3.forward);
            _hasRegularRay = true;

            if (_combat == null)
            {
                _zoom = 0f;
                RestoreBodyRenderers();
                return;
            }

            int shotSerial = _combat.BowShotSerial;
            bool shotJustFired = shotSerial != _lastBowShotSerial;
            if (shotJustFired)
                _lastBowShotSerial = shotSerial;

            if (shotJustFired || !_combat.IsBowAiming)
                _zoom = 0f;
            else
                _zoom = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_combat.BowDrawTension));

            bool hideBody = _combat.IsBowAiming && _zoom > bodyHideMinZoom;
            if (hideBody)
            {
                if (!_bodyHidden) HideBodyRenderers();
            }
            else
            {
                RestoreBodyRenderers();
            }

            if (_zoom <= 0.0001f)
                return;

            ResolvePlayerReferences();
            Vector3 eyePosition = GetRightEyePosition();
            Vector3 aimPoint = _combat.ResolveAimPoint();
            Vector3 toTarget = aimPoint - eyePosition;
            if (toTarget.sqrMagnitude < 0.0001f)
                toTarget = _regularRotation * Vector3.forward;
            Vector3 aimDirection = toTarget.normalized;
            Vector3 aimRight = Vector3.Cross(Vector3.up, aimDirection);
            if (aimRight.sqrMagnitude < 0.0001f)
                aimRight = _regularRotation * Vector3.right;
            aimRight.Normalize();

            Vector3 aimPosition = eyePosition
                - aimDirection * aimBackOffset
                + aimRight * aimRightOffset
                + Vector3.up * aimUpOffset;
            Vector3 aimToTarget = aimPoint - aimPosition;
            if (aimToTarget.sqrMagnitude < 0.0001f)
                aimToTarget = aimDirection;

            Quaternion eyeRotation = Quaternion.LookRotation(aimToTarget.normalized, Vector3.up);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_zoom));
            Vector3 position = Vector3.Lerp(_regularPosition, aimPosition, t);
            Quaternion rotation = Quaternion.Slerp(_regularRotation, eyeRotation, t);
            transform.SetPositionAndRotation(position, rotation);
        }

        private Vector3 GetRightEyePosition()
        {
            if (_head != null)
            {
                return _head.position
                    + _head.right * rightEyeOffset.x
                    + _head.up * rightEyeOffset.y
                    + _head.forward * rightEyeOffset.z;
            }

            if (_combat != null)
            {
                Transform root = _combat.transform;
                return root.position
                    + Vector3.up * 1.65f
                    + root.right * rightEyeOffset.x
                    + root.forward * rightEyeOffset.z;
            }

            return _regularPosition;
        }

        private void HideBodyRenderers()
        {
            if (_combat == null) return;
            RestoreBodyRenderers();

            Transform weaponVisual = _combat.CurrentWeaponVisual != null
                ? _combat.CurrentWeaponVisual.transform
                : null;
            Transform root = _combat.transform;
            if (root == null) return;

            Renderer[] allRenderers = root.GetComponentsInChildren<Renderer>(true);
            if (allRenderers == null || allRenderers.Length == 0) return;

            List<Renderer> hidden = new List<Renderer>(allRenderers.Length);
            List<bool> states = new List<bool>(allRenderers.Length);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer renderer = allRenderers[i];
                if (renderer == null) continue;
                if (weaponVisual != null &&
                    (renderer.transform == weaponVisual || renderer.transform.IsChildOf(weaponVisual)))
                    continue;

                hidden.Add(renderer);
                states.Add(renderer.enabled);
                renderer.enabled = false;
            }

            _hiddenRenderers = hidden.ToArray();
            _hiddenRendererStates = states.ToArray();
            _bodyHidden = true;
        }

        private void RestoreBodyRenderers()
        {
            if (!_bodyHidden) return;
            if (_hiddenRenderers != null && _hiddenRendererStates != null)
            {
                int count = Mathf.Min(_hiddenRenderers.Length, _hiddenRendererStates.Length);
                for (int i = 0; i < count; i++)
                {
                    Renderer renderer = _hiddenRenderers[i];
                    if (renderer != null)
                        renderer.enabled = _hiddenRendererStates[i];
                }
            }
            _hiddenRenderers = null;
            _hiddenRendererStates = null;
            _bodyHidden = false;
        }
    }
}
