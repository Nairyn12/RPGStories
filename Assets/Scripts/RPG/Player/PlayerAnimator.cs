using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [RequireComponent(typeof(Animator))]
    public class PlayerAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Rigidbody rb;
        [SerializeField] private PlayerController controller;
        [SerializeField] private PlayerCombat combat;

        [Header("Root Motion (атаки)")]
        [Tooltip("Включать root motion только на время анимации атаки. Вне атак движение остаётся in-place.")]
        [SerializeField] private bool useAttackRootMotion = true;
        [Tooltip("Применять поворот из root motion атаки к персонажу.")]
        [SerializeField] private bool applyAttackRootRotation = false;
        [Tooltip("Множитель поступательного движения из root motion атаки.")]
        [Range(0f, 2f)]
        [SerializeField] private float attackRootMotionScale = 1f;
        [Tooltip("Множитель поворота из root motion атаки.")]
        [Range(0f, 2f)]
        [SerializeField] private float attackRootRotationScale = 1f;

        private const float AttackCrossFadeDuration = 0.06f;
        private const float GetUpVisualCrossFade = 0.15f;
        private const float GetUpFadeDuration = 0.15f;
        private const float GetUpRootMotionScale = 0.73f;
        private const float VisualGroundPenetrationAllowance = 0.06f;
        private const float VisualOffsetResetSpeed = 3.5f;
        private const float CrouchUprightBlendDuration = 0.12f;
        // Целевой наклон корпуса в приседе: у клипов Crouched Idle/Walking
        // спина сильно сгорблена вперёд и завалена влево.
        private const float CrouchIdleTorsoPitch = 20f;
        private const float CrouchWalkTorsoPitch = 24f;
        private const float CrouchHeadPitch = 8f;
        // Присед: поза корпуса идёт из Crouching Idle (выпрямляется ниже),
        // а шаг ног строится процедурным two-bone IK: стопа ставится на землю
        // строго под корпусом и движется прямолинейно вперёд-назад.
        // У исходного клипа Crouched Walking стопа уходит по диагонали в сторону.
        private const float CrouchWalkBlendDuration = 0.1f;
        private const float CrouchWalkStrideLength = 1.08f;
        private const float CrouchWalkStanceHalfWidth = 0.17f;
        private const float CrouchWalkStepLift = 0.10f;

        private Animator _animator;
        private bool _attackRootMotionActive;
        private float _rootMotionResumeTime;
        private Vector3 _pendingRootPosition;

        // Поворот от root motion атаки применяется к визуальной модели, а не к капсуле:
        // так персонаж в бою продолжает смотреть по направлению камеры,
        // а анимация сохраняет свой разворот/замах.
        private float _attackVisualYaw;
        private float _appliedAttackYaw;
        private float _attackYawBlendFrom;
        private float _attackYawBlendStartTime;
        private float _attackYawBlendDuration;
        private float _attackYawResumeTime;
        private Quaternion _baseLocalRotation;

        // Визуальный root motion для FallFlat/GetUp: двигаем только модель, не Rigidbody.
        private bool _visualRootMotionActive;
        private bool _getUpVisualTransition;
        private float _visualRootOffsetY;
        private float _appliedVisualOffsetY;
        private float _getUpTransitionStartTime;
        private float _getUpTransitionFromOffset;
        private Vector3 _baseLocalPosition;
        private Transform[] _groundClampBones;
        private Transform _leftUpLeg;
        private Transform _rightUpLeg;
        private Transform _leftLeg;
        private Transform _rightLeg;
        private Transform _spine;
        private Transform _spine1;
        private Transform _chest;
        private Transform _neck;
        private Transform _head;
        private Transform _leftFoot;
        private Transform _rightFoot;
        private Transform _leftToes;
        private Transform _rightToes;
        private float _crouchWalkBlend;
        private float _crouchWalkPhase;
        private float _crouchUprightWeight;

        // Автоподгонка высоты визуальной модели, чтобы ступни не уходили под землю
        // в Idle/Walk/Block/Combat (у клипов разная высота посадки стоп).
        private const float FootSoleThickness = 0.05f;
        private const float LocomotionGroundLiftDownSpeed = 0.9f;
        private const float MudFootSinkAllowance = 0.35f;
        private const float DeathVisualGroundLift = 0.06f;
        private const float FootIkMaxLower = 0.07f;
        // В стоячих стойках стопы в клипах заметно приподняты на носки:
        // мягко опускаем пятки и ставим стопу плоско на землю.
        private const float IdleFootFlatBlendDuration = 0.15f;
        private const float IdleFootFlatPitchDegrees = 18f;
        private float _idleFootFlatWeight;
        private float _locomotionGroundOffset;
        private readonly RaycastHit[] _footIkHits = new RaycastHit[8];

        // Бег с оружием: мягко разжимаем локоть и гасим замах руки с оружием
        // вверх/к голове, сохраняя саму беговую анимацию и хват оружия.
        private const float WeaponRunArmBlendDuration = 0.12f;
        private const float WeaponRunElbowExtend = 0.12f;
        private const float WeaponRunRaiseDamp = 0.25f;
        private const float WeaponRunDownDamp = 0.85f;
        private const float WeaponRunSwingDamp = 0.85f;
        private const float WeaponRunMinOutwardX = 0.08f;
        private const float WeaponRunInwardDamp = 0.65f;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;
        private Transform _leftUpperArm;
        private Transform _leftLowerArm;
        private Transform _leftHand;
        private Transform _hips;
        private Vector3 _weaponBladeLocal;
        private float _runWeaponArmWeight;
        private float _bowHoldWeight;
        private float _bowAimWeight;
        private float _bowAimYaw;
        private float _bowAimPitch;
        private float _bowAimYawVelocity;
        private float _bowAimPitchVelocity;
        private float _bowBodyExtraYaw;

        // Клиповый режим лука: доставание/убирание (Standing Disarm Bow) и
        // прицеливание/выстрел (Shooting Arrow) полностью управляют руками и корпусом.
        private enum BowClipMode
        {
            None,
            DrawWeapon,
            SheatheWeapon,
            AimRise,
            AimHold,
            AimRelease
        }

        private BowClipMode _bowClipMode = BowClipMode.None;
        private float _bowClipStartTime;
        private int _lastBowShotSerial;
        private bool _wasBowAiming;
        private const float BowShootHoldNormalized = 0.55f;
        private const float BowShootRiseSpeed = 5.6f;
        private const float BowShootReleaseSpeed = 3.2f;
        private const float BowVisualMaxYawDegrees = 70f;
        private const float BowVisualMaxPitchDegrees = 25f;
        private const float BowHoldBlendDuration = 0.16f;
        private const float BowAimBlendDuration = 0.18f;
        private const float BowStanceYawDegrees = 0f;
        private const float BowMaxTorsoTwistDegrees = 45f;
        private const float BowMaxBodyPitchDegrees = 35f;
        private const float BowAimYawSmoothTime = 0.07f;
        private const float BowAimPitchSmoothTime = 0.08f;
        private const float BowAimYawMaxSpeed = 360f;
        private const float BowAimPitchMaxSpeed = 240f;
        private const float BowBodyTurnSmoothTime = 0.15f;
        private const float BowBodyTurnMaxSpeed = 150f;
        private const float BowStanceLeftFootYawDegrees = 5f;
        private const float BowStanceRightFootYawDegrees = 45f;
        private const float BowFootStepHeight = 0.085f;
        private const float BowFootStepSpeed = 1.25f;
        private float _lastPlanarSpeed;

        private bool _bowFootPlantInit;
        private bool _bowFootStepActive;
        private int _bowFootStepFoot;
        private int _bowLastStepFoot;
        private float _bowFootStepTimer;
        private float _bowFootStepDuration;
        private float _bowFootStepCooldown;
        private Vector3 _bowLeftFootPlanted;
        private Vector3 _bowRightFootPlanted;
        private Vector3 _bowFootStepStart;
        private Vector3 _bowFootStepEnd;
        private float _bowFootStepLift;
        private bool _bowLeftFootIkActive;
        private bool _bowRightFootIkActive;
        private Vector3 _bowLeftFootIkTarget;
        private Vector3 _bowRightFootIkTarget;
        private float _bowLeftFootIkLift;
        private float _bowRightFootIkLift;

        // Процедурные анимации оружия: доставание/убирание и удар ножом.
        private bool _weaponActionActive;
        private bool _weaponActionDrawing;
        private float _weaponActionStartTime;
        private float _weaponActionDuration;
        private WeaponAttackStyle _weaponActionStyle;
        private Vector3 _weaponActionWeaponLocalPos;
        private Quaternion _weaponActionWeaponLocalRot = Quaternion.identity;

        private bool _knifeAttackActive;
        private float _knifeAttackStartTime;
        private Vector3 _knifeAttackForward = Vector3.forward;
        private Vector3 _knifeAttackRight = Vector3.right;
        private bool _knifeAttackMoving;
        private float _knifeAttackBodyOffset;
        private const float KnifeAttackStepLength = 0.17f;
        private const float KnifeAttackLeftTurnoutDegrees = 11f;

        // Animator parameters
        private int _speedHash;
        private int _isGroundedHash;
        private int _verticalVelHash;
        private int _isCrouchHash;
        private int _hitHash;
        private int _moveXHash;
        private int _moveZHash;
        private int _inCombatHash;
        private int _isBlockingHash;
        private int _blockMoveLayerIndex = -1;
        private float _blockMoveLayerWeight;
        private int _attackLayerIndex = -1;
        private float _attackLayerWeight;
        private int _bowArmsLayerIndex = -1;
        private float _bowArmsLayerWeight;
        private const float BowArmsLayerFadeDuration = 0.08f;

        // State name hashes
        private int _idleHash;
        private int _walkHash;
        private int _runHash;
        private int _crouchIdleHash;
        private int _crouchWalkHash;
        private int _combatIdleHash;
        private int _combatWalkHash;
        private int _combatBackHash;
        private int _strafeLeftHash;
        private int _strafeRightHash;
        private int _attackMoveFwdHash;
        private int _attackMoveBackHash;
        private int _attackMoveLeftHash;
        private int _attackMoveRightHash;
        private int _blockHash;
        private int _jumpHash;
        private int _fallHash;
        private int _landingHash;
        private int _fallFlatHash;
        private int _getUpHash;
        private int _hitStateHash;
        private int _deathHash;
        private int _rollHash;
        private int _bowDisarmHash;
        private int _bowDrawHash;
        private int _bowShootHash;
        private int _bowShootSpeedHash;
        private int _swimIdleHash;
        private int _swimMoveHash;
        private int[] _attackHashes;

        private int _currentStateHash;

        private enum AnimLock
        {
            None,
            Attack,
            Roll,
            Hit,
            Landing,
            FallFlat,
            GetUp,
            Death
        }

        private AnimLock _lock = AnimLock.None;
        private float _lockUntil;

        private bool _playingJump;
        private float _jumpUntil;
        private float _jumpGraceUntil;

        private readonly Dictionary<string, float> _clipLengths = new Dictionary<string, float>();

        // Должно совпадать со скоростями состояний в Animator Controller
        private static readonly string[] AttackClipNames =
        {
            "Sword And Shield Slash",
            "Sword And Shield Slash (2)",
            "Sword And Shield Attack",
            "Standing Melee Attack Horizontal",
            "MeeleeAttack_OneHanded"
        };

        private static readonly float[] AttackStateSpeeds = { 1.35f, 1.35f, 1.35f, 1.5f, 1.0f };

        // Нож: спокойный одиночный выпад правой рукой с балансировкой левой.
        private const float KnifeAttackDuration = 0.9f;

        private const float RollStateSpeed = 1.8f;
        private const float LandingStateSpeed = 1.0f;
        private const float FallFlatStateSpeed = 1.7f;
        private const float GetUpStateSpeed = 2.0f;
        private const float HitStateSpeed = 1.3f;
        private const float JumpStateSpeed = 1.0f;

        private const string RollClipName = "RollForward";
        private const string LandingClipName = "JumpDown";
        private const string FallFlatClipName = "Falling Forward Death";
        private const string GetUpClipName = "Standing Up";
        private const string HitClipName = "Sword And Shield Impact";
        private const string JumpClipName = "JumpUp";

        public bool IsRecovering => _lock == AnimLock.FallFlat || _lock == AnimLock.GetUp;
        public bool IsDeadLocked => _lock == AnimLock.Death;
        public bool IsAttackRootMotionActive => _attackRootMotionActive && _animator != null && _animator.applyRootMotion;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                // При прицеливании рендереры тела скрываются, но клип Shooting Arrow должен
                // продолжать обновлять позу и кости (лук привязан к левой руке).
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            _baseLocalPosition = transform.localPosition;
            _baseLocalRotation = transform.localRotation;

            if (controller == null) controller = FindFirstObjectByType<PlayerController>();
            if (rb == null && controller != null) rb = controller.GetComponent<Rigidbody>();
            if (combat == null) combat = FindFirstObjectByType<PlayerCombat>();

            _speedHash = Animator.StringToHash("Speed");
            _isGroundedHash = Animator.StringToHash("IsGrounded");
            _verticalVelHash = Animator.StringToHash("VerticalVelocity");
            _isCrouchHash = Animator.StringToHash("IsCrouching");
            _hitHash = Animator.StringToHash("Hit");
            _moveXHash = Animator.StringToHash("MoveX");
            _moveZHash = Animator.StringToHash("MoveZ");
            _inCombatHash = Animator.StringToHash("IsInCombat");
            _isBlockingHash = Animator.StringToHash("IsBlocking");
            _blockMoveLayerIndex = _animator != null ? _animator.GetLayerIndex("BlockMove") : -1;
            _attackLayerIndex = _animator != null ? _animator.GetLayerIndex("AttackUpper") : -1;
            _bowArmsLayerIndex = _animator != null ? _animator.GetLayerIndex("BowArms") : -1;
            if (_attackLayerIndex >= 0)
            {
                _attackLayerWeight = 0f;
                _animator.SetLayerWeight(_attackLayerIndex, 0f);
            }
            if (_bowArmsLayerIndex >= 0)
            {
                _bowArmsLayerWeight = 0f;
                _animator.SetLayerWeight(_bowArmsLayerIndex, 0f);
            }

            _idleHash = Animator.StringToHash("Idle");
            _walkHash = Animator.StringToHash("Walk");
            _runHash = Animator.StringToHash("Run");
            _crouchIdleHash = Animator.StringToHash("CrouchIdle");
            _crouchWalkHash = Animator.StringToHash("CrouchWalk");
            _combatIdleHash = Animator.StringToHash("CombatIdle");
            _combatWalkHash = Animator.StringToHash("CombatWalk");
            _combatBackHash = Animator.StringToHash("CombatBack");
            _strafeLeftHash = Animator.StringToHash("StrafeLeft");
            _strafeRightHash = Animator.StringToHash("StrafeRight");
            _attackMoveFwdHash = Animator.StringToHash("AttackMoveFwd");
            _attackMoveBackHash = Animator.StringToHash("AttackMoveBack");
            _attackMoveLeftHash = Animator.StringToHash("AttackMoveLeft");
            _attackMoveRightHash = Animator.StringToHash("AttackMoveRight");
            _blockHash = Animator.StringToHash("Block");
            _jumpHash = Animator.StringToHash("Jump");
            _fallHash = Animator.StringToHash("Fall");
            _landingHash = Animator.StringToHash("Landing");
            _fallFlatHash = Animator.StringToHash("FallFlat");
            _getUpHash = Animator.StringToHash("GetUp");
            _hitStateHash = Animator.StringToHash("Hit");
            _deathHash = Animator.StringToHash("Death");
            _rollHash = Animator.StringToHash("Roll");
            _bowDisarmHash = Animator.StringToHash("BowDisarm");
            _bowDrawHash = Animator.StringToHash("BowDraw");
            _bowShootHash = Animator.StringToHash("BowShoot");
            _bowShootSpeedHash = Animator.StringToHash("BowShootSpeed");
            _swimIdleHash = Animator.StringToHash("SwimIdle");
            _swimMoveHash = Animator.StringToHash("SwimMove");

            _attackHashes = new int[5];
            for (int i = 0; i < _attackHashes.Length; i++)
                _attackHashes[i] = Animator.StringToHash("Attack" + (i + 1));

            CacheClipLengths();
            CacheGroundClampBones();
        }

        private void CacheGroundClampBones()
        {
            string[] names =
            {
                "mixamorig:LeftToeBase", "mixamorig:RightToeBase",
                "mixamorig:LeftFoot", "mixamorig:RightFoot",
                "mixamorig:LeftHand", "mixamorig:RightHand",
                "mixamorig:LeftLeg", "mixamorig:RightLeg"
            };
            var bones = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "mixamorig:LeftUpLeg") _leftUpLeg = t;
                else if (t.name == "mixamorig:RightUpLeg") _rightUpLeg = t;
                else if (t.name == "mixamorig:LeftLeg") _leftLeg = t;
                else if (t.name == "mixamorig:RightLeg") _rightLeg = t;
                else if (t.name == "mixamorig:Spine") _spine = t;
                else if (t.name == "mixamorig:Spine1") _spine1 = t;
                else if (t.name == "mixamorig:Spine2") _chest = t;
                else if (t.name == "mixamorig:Neck") _neck = t;
                else if (t.name == "mixamorig:Head") _head = t;
                else if (t.name == "mixamorig:Hips") _hips = t;

                for (int i = 0; i < names.Length; i++)
                {
                    if (t.name == names[i])
                    {
                        bones.Add(t);
                        break;
                    }
                }
            }
            _groundClampBones = bones.ToArray();
            if (_animator != null)
            {
                _leftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                _leftToes = _animator.GetBoneTransform(HumanBodyBones.LeftToes);
                _rightToes = _animator.GetBoneTransform(HumanBodyBones.RightToes);
                _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _rightLowerArm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _leftLowerArm = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (_hips == null) _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            }
        }

        private void OnDisable()
        {
            _attackRootMotionActive = false;
            _rootMotionResumeTime = 0f;
            _pendingRootPosition = Vector3.zero;
            _attackVisualYaw = 0f;
            _appliedAttackYaw = 0f;
            _attackYawBlendFrom = 0f;
            _attackYawBlendDuration = 0f;
            _attackYawResumeTime = 0f;
            _visualRootMotionActive = false;
            _getUpVisualTransition = false;
            _visualRootOffsetY = 0f;
            _appliedVisualOffsetY = 0f;
            _crouchWalkBlend = 0f;
            _crouchWalkPhase = 0f;
            _runWeaponArmWeight = 0f;
            _bowHoldWeight = 0f;
            _bowAimWeight = 0f;
            _bowAimYaw = 0f;
            _bowAimPitch = 0f;
            _bowAimYawVelocity = 0f;
            _bowAimPitchVelocity = 0f;
            _bowBodyExtraYaw = 0f;
            _lastPlanarSpeed = 0f;
            ResetBowFootPlanting();
            ResetBowClipModeState();
            _weaponBladeLocal = Vector3.zero;
            _weaponActionActive = false;
            _knifeAttackActive = false;
            _knifeAttackMoving = false;
            _knifeAttackBodyOffset = 0f;
            _idleFootFlatWeight = 0f;
            _locomotionGroundOffset = 0f;
            transform.localPosition = _baseLocalPosition;
            transform.localRotation = _baseLocalRotation;
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.speed = 1f;
                if (_attackLayerIndex >= 0) _animator.SetLayerWeight(_attackLayerIndex, 0f);
                if (_bowArmsLayerIndex >= 0) _animator.SetLayerWeight(_bowArmsLayerIndex, 0f);
            }
            _attackLayerWeight = 0f;
            _bowArmsLayerWeight = 0f;
        }

        private void FixedUpdate()
        {
            if (!_attackRootMotionActive || rb == null)
            {
                _pendingRootPosition = Vector3.zero;
                return;
            }

            if (_pendingRootPosition.sqrMagnitude > 0.0000001f)
            {
                Vector3 targetPosition = rb.position + _pendingRootPosition;
                if (rb.isKinematic)
                    rb.position = targetPosition;
                else
                    rb.MovePosition(targetPosition);
                _pendingRootPosition = Vector3.zero;
            }
        }

        private void OnAnimatorMove()
        {
            if (_visualRootMotionActive)
            {
                if (_animator != null && _animator.applyRootMotion)
                {
                    float deltaY = _animator.deltaPosition.y;
                    // Вставание импортировано из другого скелета: масштабируем подъём,
                    // чтобы стопы оставались на земле, а финальная поза совпала с Idle.
                    if (_lock == AnimLock.GetUp) deltaY *= GetUpRootMotionScale;
                    _visualRootOffsetY += deltaY;
                }
                return;
            }

            if (!_attackRootMotionActive || _animator == null || rb == null) return;
            if (!_animator.applyRootMotion) return;

            if (Time.time >= _rootMotionResumeTime)
            {
                Vector3 delta = _animator.deltaPosition;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.0000001f)
                {
                    // Оставляем только движение вперёд относительно текущего взгляда:
                    // боковой/обратный сдвиг из клипа не должен уводить персонажа в сторону.
                    Vector3 forward = rb != null ? rb.rotation * Vector3.forward : transform.forward;
                    forward.y = 0f;
                    if (forward.sqrMagnitude > 0.0001f)
                    {
                        forward.Normalize();
                        float forwardDelta = Vector3.Dot(delta, forward);
                        if (forwardDelta > 0f)
                            _pendingRootPosition += forward * (forwardDelta * attackRootMotionScale);
                    }
                }
            }

            if (applyAttackRootRotation && attackRootRotationScale > 0f && Time.time >= _attackYawResumeTime)
            {
                Quaternion deltaRotation = _animator.deltaRotation;
                Vector3 forward = rb.rotation * Vector3.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 0.0001f)
                {
                    forward.Normalize();
                    Vector3 rotatedForward = deltaRotation * forward;
                    float yawDelta = Vector3.SignedAngle(forward, rotatedForward, Vector3.up) * attackRootRotationScale;
                    _attackVisualYaw += yawDelta;
                }
            }
        }

        private void LateUpdate()
        {
            if (_animator == null) return;

            if (_visualRootMotionActive)
            {
                float targetOffset = _visualRootOffsetY;
                if (_getUpVisualTransition)
                {
                    float k = Mathf.Clamp01((Time.time - _getUpTransitionStartTime) / GetUpVisualCrossFade);
                    _appliedVisualOffsetY = Mathf.Lerp(_getUpTransitionFromOffset, targetOffset, k);
                    if (k >= 1f) _getUpVisualTransition = false;
                }
                else
                {
                    _appliedVisualOffsetY = targetOffset;
                }
                _appliedVisualOffsetY = ApplyVisualGroundClamp(_appliedVisualOffsetY);
                if (_lock == AnimLock.Death)
                    _appliedVisualOffsetY += DeathVisualGroundLift;
                _locomotionGroundOffset = 0f;
            }
            else
            {
                if (Mathf.Abs(_appliedVisualOffsetY) > 0.0001f)
                    _appliedVisualOffsetY = Mathf.MoveTowards(_appliedVisualOffsetY, 0f, VisualOffsetResetSpeed * Time.deltaTime);
                UpdateLocomotionGroundOffset();
            }

            if (_attackYawBlendDuration > 0f)
            {
                float yawK = Mathf.Clamp01((Time.time - _attackYawBlendStartTime) / _attackYawBlendDuration);
                _appliedAttackYaw = Mathf.Lerp(_attackYawBlendFrom, _attackVisualYaw, yawK);
                if (yawK >= 1f) _attackYawBlendDuration = 0f;
            }
            else
            {
                _appliedAttackYaw = _attackVisualYaw;
            }

            float totalGroundOffset = _appliedVisualOffsetY + (_visualRootMotionActive ? 0f : _locomotionGroundOffset);
            Vector3 bodyOffset = Vector3.zero;
            if (_knifeAttackActive && _knifeAttackBodyOffset > 0.0001f)
            {
                Vector3 forward = _knifeAttackForward;
                if (transform.parent != null)
                    forward = transform.parent.InverseTransformDirection(forward);
                forward.y = 0f;
                if (forward.sqrMagnitude > 0.0001f)
                {
                    forward.Normalize();
                    bodyOffset = forward * _knifeAttackBodyOffset;
                }
            }
            transform.localPosition = _baseLocalPosition + Vector3.up * totalGroundOffset + bodyOffset;
            transform.localRotation = _baseLocalRotation * Quaternion.Euler(0f, _appliedAttackYaw, 0f);
            ApplyBowArmAimRotation();
            ApplyBowAimOrientation();
            ApplyCrouchUprightFix();
            // Поворот стоп делаем после Animator/IK: цель IK-поворота для стоп
            // зависит от настроек аватара, а прямая доводка кости даёт ровную стопу.
            ApplyIdleFootFlatten();
            ApplyRunWeaponWristFix();
        }

        private void UpdateLocomotionGroundOffset()
        {
            // Постановкой стоп по поверхности теперь занимается foot IK (OnAnimatorIK),
            // поэтому общий подъём всей модели отключён и плавно сбрасывается.
            if (Mathf.Abs(_locomotionGroundOffset) > 0.0001f)
                _locomotionGroundOffset = Mathf.MoveTowards(_locomotionGroundOffset, 0f, LocomotionGroundLiftDownSpeed * Time.deltaTime);
            else
                _locomotionGroundOffset = 0f;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null) return;
            // Unity вызывает OnAnimatorIK для каждого слоя с включённым IK Pass.
            // Вся ручная IK и доворот корпуса должны считаться один раз за кадр,
            // иначе повороты/цели применяются дважды.
            if (layerIndex != 0) return;

            // Лук теперь полностью анимируется Humanoid-клипами (Standing Disarm Bow / Shooting Arrow):
            // процедурные IK рук, корпуса и стойки для него отключены.
            bool customArms = _weaponActionActive || _knifeAttackActive;
            if (!customArms)
            {
                ApplyWeaponRunArmIK();
            }
            else
            {
                _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            }

            if (_weaponActionActive)
            {
                ApplyWeaponActionIK();
            }
            else if (_knifeAttackActive)
            {
                ApplyKnifeAttackIK();
            }

            if (!_knifeAttackActive)
            {
                _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            }

            if (_knifeAttackActive && !_knifeAttackMoving)
            {
                ApplyKnifeAttackLegIK();
                return;
            }

            // Ноги шага в приседе выставляем до foot IK, только один раз за кадр.
            if (layerIndex == 0)
                ApplyCrouchWalkLegProcedure();

            bool active = controller != null &&
                          controller.IsGrounded &&
                          !controller.IsSwimming &&
                          !controller.IsDead &&
                          _lock == AnimLock.None &&
                          !_visualRootMotionActive &&
                          !_attackRootMotionActive;
            if (!active)
            {
                _animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
                _animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
                return;
            }

            float mudScale = 1f;
            if (MudFootprintSystem.Instance != null &&
                MudFootprintSystem.Instance.IsMudAt(transform.root.position))
            {
                mudScale = MudFootSinkAllowance;
            }

            ApplyFootIK(AvatarIKGoal.LeftFoot, _leftFoot, _leftToes, mudScale);
            ApplyFootIK(AvatarIKGoal.RightFoot, _rightFoot, _rightToes, mudScale);
        }

        private static float Smooth01(float value)
        {
            value = Mathf.Clamp01(value);
            return value * value * (3f - 2f * value);
        }

        private static Vector3 EvaluateBezier(Vector3 p0, Vector3 control, Vector3 p2, float t)
        {
            float inv = 1f - t;
            return inv * inv * p0 + 2f * inv * t * control + t * t * p2;
        }

        private void GetPlayerAxes(out Vector3 forward, out Vector3 right)
        {
            Transform root = rb != null ? rb.transform : transform;
            forward = root.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();
            right = Vector3.Cross(Vector3.up, forward).normalized;
        }

        private Quaternion GetHandRotationForWeaponBlade(Vector3 bladeDirection, Vector3 flatSideDirection)
        {
            if (bladeDirection.sqrMagnitude < 0.0001f) return _rightHand != null ? _rightHand.rotation : Quaternion.identity;
            Vector3 blade = bladeDirection.normalized;
            Vector3 flat = flatSideDirection - Vector3.Dot(flatSideDirection, blade) * blade;
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.Cross(blade, Vector3.up);
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.right;

            // Модель оружия направлена осью +Y (клинок) и +Z (плоская сторона).
            Quaternion weaponWorldRotation = Quaternion.LookRotation(flat.normalized, blade);
            Quaternion weaponLocalRotation = combat != null && combat.CurrentWeapon != null
                ? Quaternion.Euler(combat.CurrentWeapon.HandLocalEuler)
                : Quaternion.identity;
            return weaponWorldRotation * Quaternion.Inverse(weaponLocalRotation);
        }

        private void ApplyWeaponActionIK()
        {
            if (!_weaponActionActive || _rightHand == null || _rightUpperArm == null || _rightLowerArm == null)
                return;

            float duration = Mathf.Max(0.05f, _weaponActionDuration);
            float progress = Mathf.Clamp01((Time.time - _weaponActionStartTime) / duration);
            float eased = Smooth01(progress);

            Vector3 animatedHandPos = _rightHand.position;
            Quaternion animatedHandRot = _rightHand.rotation;

            Transform playerRoot = rb != null ? rb.transform : transform;
            GetPlayerAxes(out Vector3 rootForward, out Vector3 rootRight);

            WeaponHolsterPose.GetPose(
                _weaponActionStyle,
                playerRoot,
                _hips,
                0,
                out Vector3 holsterPosition,
                out Quaternion holsterRotation);

            Quaternion holsterHandRot = holsterRotation * Quaternion.Inverse(_weaponActionWeaponLocalRot);
            Vector3 holsterHandPos = holsterPosition - holsterHandRot * _weaponActionWeaponLocalPos;

            Vector3 startPos;
            Quaternion startRot;
            Vector3 endPos;
            Quaternion endRot;
            if (_weaponActionDrawing)
            {
                startPos = holsterHandPos;
                startRot = holsterHandRot;
                endPos = animatedHandPos;
                endRot = animatedHandRot;
            }
            else
            {
                startPos = animatedHandPos;
                startRot = animatedHandRot;
                endPos = holsterHandPos;
                endRot = holsterHandRot;
            }

            Vector3 mid = (startPos + endPos) * 0.5f;
            Vector3 control;
            if (_weaponActionStyle == WeaponAttackStyle.Knife)
                control = mid + rootRight * 0.10f + rootForward * 0.10f + Vector3.up * 0.04f;
            else
                control = mid + rootRight * 0.12f + rootForward * 0.22f + Vector3.up * 0.10f;

            Vector3 handPos = EvaluateBezier(startPos, control, endPos, eased);
            Quaternion handRot = Quaternion.Slerp(startRot, endRot, eased);

            _animator.SetIKPosition(AvatarIKGoal.RightHand, handPos);
            _animator.SetIKRotation(AvatarIKGoal.RightHand, handRot);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);

            Vector3 hintDir = _weaponActionStyle == WeaponAttackStyle.Knife
                ? (rootRight * 0.65f - rootForward * 0.25f - Vector3.up * 0.30f)
                : (rootRight * 0.55f + rootForward * 0.25f - Vector3.up * 0.15f);
            if (hintDir.sqrMagnitude < 0.0001f) hintDir = rootRight;
            _animator.SetIKHintPosition(
                AvatarIKHint.RightElbow,
                _rightUpperArm.position + hintDir.normalized * 0.45f);
            _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0.35f);
        }

        private void ApplyKnifeAttackIK()
        {
            if (!_knifeAttackActive || _rightUpperArm == null || _rightLowerArm == null || _rightHand == null)
                return;

            float progress = Mathf.Clamp01((Time.time - _knifeAttackStartTime) / KnifeAttackDuration);
            Vector3 rootForward = _knifeAttackForward.sqrMagnitude > 0.0001f
                ? _knifeAttackForward
                : transform.forward;
            Vector3 rootRight = _knifeAttackRight.sqrMagnitude > 0.0001f
                ? _knifeAttackRight
                : Vector3.Cross(Vector3.up, rootForward);

            Vector3 animRightPos = _rightHand.position;
            Quaternion animRightRot = _rightHand.rotation;

            float rightArmLength = Mathf.Max(
                0.2f,
                Vector3.Distance(_rightUpperArm.position, _rightLowerArm.position) +
                Vector3.Distance(_rightLowerArm.position, _rightHand.position));

            Vector3 rightShoulder = _rightUpperArm.position;
            Vector3 windupPos = rightShoulder
                - rootForward * (rightArmLength * 0.18f)
                + rootRight * (rightArmLength * 0.12f)
                - Vector3.up * (rightArmLength * 0.42f);
            // Чуть ниже и не в полный распрям: локоть остаётся слегка согнутым,
            // поэтому рука в выпаде не выглядит «сломанной».
            Vector3 lungePos = rightShoulder
                + rootForward * (rightArmLength * 0.88f)
                + rootRight * (rightArmLength * 0.04f)
                - Vector3.up * (rightArmLength * 0.22f);

            Vector3 lungeBladeDir = (rootForward + Vector3.up * 0.05f).normalized;
            Quaternion lungeRot = GetHandRotationForWeaponBlade(lungeBladeDir, rootRight);

            Vector3 rightPos;
            Quaternion rightRot;
            if (progress < 0.25f)
            {
                float k = Smooth01(progress / 0.25f);
                rightPos = Vector3.Lerp(animRightPos, windupPos, k);
                rightRot = animRightRot;
            }
            else if (progress < 0.55f)
            {
                float k = Smooth01((progress - 0.25f) / 0.30f);
                rightPos = Vector3.Lerp(windupPos, lungePos, k);
                rightRot = Quaternion.Slerp(animRightRot, lungeRot, k);
            }
            else if (progress < 0.68f)
            {
                rightPos = lungePos;
                rightRot = lungeRot;
            }
            else
            {
                float k = Smooth01((progress - 0.68f) / 0.32f);
                rightPos = Vector3.Lerp(lungePos, animRightPos, k);
                rightRot = Quaternion.Slerp(lungeRot, animRightRot, k);
            }

            _animator.SetIKPosition(AvatarIKGoal.RightHand, rightPos);
            _animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
            _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);

            if (_leftUpperArm != null && _leftLowerArm != null && _leftHand != null)
            {
                float leftArmLength = Mathf.Max(
                    0.2f,
                    Vector3.Distance(_leftUpperArm.position, _leftLowerArm.position) +
                    Vector3.Distance(_leftLowerArm.position, _leftHand.position));
                Vector3 leftShoulder = _leftUpperArm.position;
                Vector3 animLeftPos = _leftHand.position;

                Vector3 leftGuardPos = leftShoulder
                    - rootRight * (leftArmLength * 0.18f)
                    + rootForward * (leftArmLength * 0.28f)
                    - Vector3.up * (leftArmLength * 0.10f);
                Vector3 leftBalancePos = leftShoulder
                    - rootRight * (leftArmLength * 0.80f)
                    - rootForward * (leftArmLength * 0.28f)
                    + Vector3.up * (leftArmLength * 0.02f);

                Vector3 leftPos;
                if (progress < 0.25f)
                {
                    float k = Smooth01(progress / 0.25f);
                    leftPos = Vector3.Lerp(animLeftPos, leftGuardPos, k);
                }
                else if (progress < 0.55f)
                {
                    float k = Smooth01((progress - 0.25f) / 0.30f);
                    leftPos = Vector3.Lerp(leftGuardPos, leftBalancePos, k);
                }
                else if (progress < 0.68f)
                {
                    leftPos = leftBalancePos;
                }
                else
                {
                    float k = Smooth01((progress - 0.68f) / 0.32f);
                    leftPos = Vector3.Lerp(leftBalancePos, animLeftPos, k);
                }

                _animator.SetIKPosition(AvatarIKGoal.LeftHand, leftPos);
                _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
                _animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            }
        }

        private static float EvaluateKnifeStep(float progress, out float lift)
        {
            float step = 0f;
            lift = 0f;
            if (progress >= 0.16f && progress < 0.48f)
            {
                float k = Smooth01((progress - 0.16f) / 0.32f);
                step = k;
                lift = Mathf.Sin(k * Mathf.PI) * 0.08f;
            }
            else if (progress >= 0.48f && progress < 0.64f)
            {
                step = 1f;
            }
            else if (progress >= 0.64f && progress < 0.94f)
            {
                float k = Smooth01((progress - 0.64f) / 0.30f);
                step = 1f - k;
                lift = Mathf.Sin(k * Mathf.PI) * 0.065f;
            }
            return step;
        }

        // Тело догоняет шагнувшую правую ногу и затем возвращается обратно.
        private static float EvaluateKnifeBodyStep(float progress)
        {
            if (progress >= 0.30f && progress < 0.58f)
                return Smooth01((progress - 0.30f) / 0.28f);
            if (progress >= 0.58f && progress < 0.68f)
                return 1f;
            if (progress >= 0.70f && progress < 0.98f)
                return 1f - Smooth01((progress - 0.70f) / 0.28f);
            return 0f;
        }

        private void UpdateKnifeAttackPose(float speed)
        {
            if (!_knifeAttackActive)
            {
                _knifeAttackMoving = false;
                _knifeAttackBodyOffset = 0f;
                return;
            }

            bool movingNow = controller != null &&
                             (controller.MoveInput.sqrMagnitude > 0.04f || speed > 0.35f);
            if (movingNow)
                _knifeAttackMoving = true;

            if (_knifeAttackMoving)
            {
                _knifeAttackBodyOffset = 0f;
                return;
            }

            float progress = Mathf.Clamp01((Time.time - _knifeAttackStartTime) / KnifeAttackDuration);
            _knifeAttackBodyOffset = KnifeAttackStepLength * EvaluateKnifeBodyStep(progress);
        }

        private void ApplyKnifeAttackLegIK()
        {
            if (_rightFoot == null || _leftFoot == null) return;
            float progress = Mathf.Clamp01((Time.time - _knifeAttackStartTime) / KnifeAttackDuration);
            Vector3 rootForward = _knifeAttackForward.sqrMagnitude > 0.0001f
                ? _knifeAttackForward
                : transform.forward;

            // Небольшой шаг правой ногой вперёд на выпаде и возврат обратно.
            float step = EvaluateKnifeStep(progress, out float lift);

            // Body offset применяется в LateUpdate к визуальной модели, поэтому
            // компенсируем его в IK-целях, чтобы опорная нога осталась на месте.
            float bodyOffset = _knifeAttackMoving ? 0f : _knifeAttackBodyOffset;

            Vector3 rightFootBasePos = _rightFoot.position;
            Quaternion rightFootBaseRot = _rightFoot.rotation;
            Vector3 rightFootTarget = rightFootBasePos
                + rootForward * (KnifeAttackStepLength * step - bodyOffset)
                + Vector3.up * lift;
            _animator.SetIKPosition(AvatarIKGoal.RightFoot, rightFootTarget);
            _animator.SetIKRotation(AvatarIKGoal.RightFoot, rightFootBaseRot);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 1f);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 1f);

            // Левая нога остаётся опорной и чуть разворачивает носок/голень наружу.
            Vector3 leftFootBasePos = _leftFoot.position;
            Quaternion leftFootBaseRot = _leftFoot.rotation;
            float turnout = KnifeAttackLeftTurnoutDegrees * step;
            Quaternion leftFootTargetRot = Quaternion.AngleAxis(-turnout, Vector3.up) * leftFootBaseRot;
            Vector3 leftFootTarget = leftFootBasePos - rootForward * bodyOffset;
            _animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftFootTarget);
            _animator.SetIKRotation(AvatarIKGoal.LeftFoot, leftFootTargetRot);
            _animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 1f);
            _animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, step > 0.001f ? 1f : 0f);
        }

        private static Quaternion GetBowAimRotation(Vector3 aimDirection, Vector3 up)
        {
            if (aimDirection.sqrMagnitude < 0.0001f) aimDirection = Vector3.forward;
            aimDirection.Normalize();
            Vector3 y = up - Vector3.Dot(up, aimDirection) * aimDirection;
            if (y.sqrMagnitude < 0.0001f)
            {
                y = Vector3.Cross(aimDirection, Vector3.right);
                if (y.sqrMagnitude < 0.0001f) y = Vector3.up;
            }
            y.Normalize();
            Vector3 z = Vector3.Cross(aimDirection, y).normalized;
            return Quaternion.LookRotation(z, y);
        }

        private float GetBowStanceYaw()
        {
            return (BowStanceYawDegrees + _bowBodyExtraYaw) * Mathf.Clamp01(_bowAimWeight);
        }

        private float GetBowTorsoTwistYaw()
        {
            float twist = Mathf.Clamp(
                _bowAimYaw - _bowBodyExtraYaw,
                -BowMaxTorsoTwistDegrees,
                BowMaxTorsoTwistDegrees);
            return twist * Mathf.Clamp01(_bowAimWeight);
        }

        private Vector3 GetBowAimDirection(Vector3 rootForward, Vector3 rootRight)
        {
            return Quaternion.AngleAxis(_bowAimYaw, Vector3.up)
                * Quaternion.AngleAxis(-_bowAimPitch, rootRight)
                * rootForward;
        }

        /// <summary>
        /// Клип Shooting Arrow держит лук боком: вытянутая левая рука и направление стрельбы
        /// идут вдоль локальной -X модели. Строим поворот модели так, чтобы локальная -X
        /// смотрела точно в точку прицела, а локальный +Y оставался вертикальным.
        /// </summary>
        public bool IsBowAimClipActive =>
            _bowClipMode == BowClipMode.AimRise ||
            _bowClipMode == BowClipMode.AimHold ||
            _bowClipMode == BowClipMode.AimRelease;

        /// <summary>
        /// Клип Shooting Arrow анимирует лук в левой руке вбок (локальная -X).
        /// Поворачиваем только цепочку левой руки вокруг плеча в сторону взгляда/цели,
        /// не трогая туловище и ноги. Правая рука остаётся в клиповой позе у щеки.
        /// </summary>
        private void ApplyBowArmAimRotation()
        {
            if (!IsBowAimClipActive || combat == null || _leftUpperArm == null) return;

            Vector3 aimPoint = combat.ResolveAimPoint();
            Vector3 desiredDir = aimPoint - _leftUpperArm.position;
            if (desiredDir.sqrMagnitude < 0.0001f) return;
            desiredDir.Normalize();

            // Направление вытянутой левой руки в клиповой позе прицела (в локальных осях модели).
            // Фиксированный базис сохраняет анимацию подъёма/опускания руки, но разворачивает её
            // из «влево» в сторону взгляда/цели.
            Vector3 clipAimDir = transform.TransformDirection(new Vector3(-0.98f, 0.12f, 0.15f)).normalized;
            Quaternion delta = Quaternion.FromToRotation(clipAimDir, desiredDir);
            _leftUpperArm.rotation = delta * _leftUpperArm.rotation;
        }

        /// <summary>
        /// Точная доводка лука в руке по направлению на точку прицела (тетива, стрела и камера
        /// остаются процедурными). Клип задаёт позу рук, а лук смотрит ровно в цель.
        /// </summary>
        private void ApplyBowAimOrientation()
        {
            if (!IsBowAimClipActive || combat == null) return;
            Transform bow = combat.CurrentWeaponVisual != null ? combat.CurrentWeaponVisual.transform : null;
            if (bow == null) return;

            Vector3 aimPoint = combat.ResolveAimPoint();
            Vector3 aimDir = aimPoint - bow.position;
            if (aimDir.sqrMagnitude < 0.0001f) return;
            aimDir.Normalize();

            Vector3 up = Vector3.up;
            Vector3 yAxis = up - Vector3.Dot(up, aimDir) * aimDir;
            if (yAxis.sqrMagnitude < 0.0001f)
                yAxis = Vector3.Cross(aimDir, Vector3.right);
            if (yAxis.sqrMagnitude < 0.0001f) yAxis = Vector3.up;
            yAxis.Normalize();
            Vector3 zAxis = Vector3.Cross(aimDir, yAxis).normalized;
            bow.rotation = Quaternion.LookRotation(zAxis, yAxis);
        }

        private void ApplyBowStanceRootRotation()
        {
            transform.localRotation = _baseLocalRotation * Quaternion.Euler(0f, _appliedAttackYaw + GetBowStanceYaw(), 0f);
        }

        // Прямая запись bone.rotation внутри OnAnimatorIK либо затирается
        // гуманоидным решателем, либо суммируется с IK-пасом. Поэтому считаем
        // желаемые мировые повороты всей цепочки и отдаём только локальные
        // повороты через SetBoneLocalRotation.
        private void SetHumanoidBoneWorld(HumanBodyBones boneId, Quaternion desiredWorld, Quaternion parentDesiredWorld)
        {
            if (_animator == null) return;
            _animator.SetBoneLocalRotation(
                boneId,
                Quaternion.Inverse(parentDesiredWorld) * desiredWorld);
        }

        // Выполняется в OnAnimatorIK до ручного IK: наклон/доворот туловища
        // должен успеть переместить плечи, чтобы руки и лук строились уже
        // относительно наклонённого корпуса.
        private void ApplyBowBodyPose()
        {
            float weight = Mathf.Clamp01(_bowAimWeight);
            if (weight <= 0.0001f) return;

            Transform root = rb != null ? rb.transform : (transform.parent != null ? transform.parent : transform);
            Vector3 rootForward = root.forward;
            rootForward.y = 0f;
            if (rootForward.sqrMagnitude < 0.0001f) rootForward = Vector3.forward;
            rootForward.Normalize();

            float torsoTwist = GetBowTorsoTwistYaw();
            float bodyPitch = Mathf.Clamp(
                _bowAimPitch,
                -BowMaxBodyPitchDegrees,
                BowMaxBodyPitchDegrees) * weight;

            Vector3 aimFlat = Quaternion.AngleAxis(_bowAimYaw, Vector3.up) * rootForward;
            aimFlat.y = 0f;
            if (aimFlat.sqrMagnitude < 0.0001f) aimFlat = rootForward;
            aimFlat.Normalize();
            Vector3 aimRight = Vector3.Cross(Vector3.up, aimFlat).normalized;

            // Голова и шея смотрят точно в точку прицела: компенсируют боковую
            // стойку корпуса по горизонтали и добирают наклон по вертикали.
            float chestYawRelativeRoot = GetBowStanceYaw() + torsoTwist;
            float desiredHeadYaw = _bowAimYaw * weight;
            float headYawDelta = Mathf.DeltaAngle(0f, desiredHeadYaw - chestYawRelativeRoot);
            float pitchSign = -1f;
            float pitchSpine = pitchSign * bodyPitch * 0.26f;
            float pitchSpine1 = pitchSign * bodyPitch * 0.30f;
            float pitchChest = pitchSign * bodyPitch * 0.26f;
            float pitchNeck = pitchSign * bodyPitch * 0.09f;
            float pitchHead = pitchSign * bodyPitch * 0.09f;

            // Горизонтальный доворот: позвоночник/грудь поворачиваются вслед за
            // направлением на точку под прицелом, пока хватает запаса ±45°.
            // Наклон вверх/вниз идёт в плоскости выстрела, ноги остаются на земле.
            Quaternion deltaSpine = Quaternion.AngleAxis(pitchSpine, aimRight)
                * Quaternion.AngleAxis(torsoTwist * 0.30f, Vector3.up);
            Quaternion deltaSpine1 = Quaternion.AngleAxis(pitchSpine1, aimRight)
                * Quaternion.AngleAxis(torsoTwist * 0.35f, Vector3.up) * deltaSpine;
            Quaternion deltaChest = Quaternion.AngleAxis(pitchChest, aimRight)
                * Quaternion.AngleAxis(torsoTwist * 0.35f, Vector3.up) * deltaSpine1;
            Quaternion deltaNeck = Quaternion.AngleAxis(pitchNeck, aimRight)
                * Quaternion.AngleAxis(headYawDelta * 0.45f, Vector3.up) * deltaChest;
            Quaternion deltaHead = Quaternion.AngleAxis(pitchHead, aimRight)
                * Quaternion.AngleAxis(headYawDelta * 0.55f, Vector3.up) * deltaNeck;

            Quaternion hipsWorld = _hips != null
                ? _hips.rotation
                : (_spine != null && _spine.parent != null ? _spine.parent.rotation : Quaternion.identity);
            Quaternion spineWorld = _spine != null ? deltaSpine * _spine.rotation : Quaternion.identity;
            Quaternion spine1World = _spine1 != null ? deltaSpine1 * _spine1.rotation : Quaternion.identity;
            Quaternion chestWorld = _chest != null ? deltaChest * _chest.rotation : Quaternion.identity;
            Quaternion neckWorld = _neck != null ? deltaNeck * _neck.rotation : Quaternion.identity;
            Quaternion headWorld = _head != null ? deltaHead * _head.rotation : Quaternion.identity;

            SetHumanoidBoneWorld(HumanBodyBones.Spine, spineWorld, hipsWorld);
            SetHumanoidBoneWorld(HumanBodyBones.Chest, spine1World, spineWorld);
            SetHumanoidBoneWorld(HumanBodyBones.UpperChest, chestWorld, spine1World);
            SetHumanoidBoneWorld(HumanBodyBones.Neck, neckWorld, chestWorld);
            SetHumanoidBoneWorld(HumanBodyBones.Head, headWorld, neckWorld);
        }

        private void ApplyBowFootOrientation()
        {
            float weight = Mathf.Clamp01(_bowAimWeight);
            if (weight <= 0.0001f) return;

            // Стопы в лучной стойке: передняя (левая) направлена почти на цель,
            // задняя (правая) остаётся под углом. Доп. доворот всего тела они
            // наследуют от корня визуальной модели.
            if (_leftFoot != null)
            {
                float delta = -(BowStanceYawDegrees - BowStanceLeftFootYawDegrees) * weight;
                _leftFoot.rotation = Quaternion.AngleAxis(delta, Vector3.up) * _leftFoot.rotation;
            }
            if (_rightFoot != null)
            {
                float delta = -(BowStanceYawDegrees - BowStanceRightFootYawDegrees) * weight;
                _rightFoot.rotation = Quaternion.AngleAxis(delta, Vector3.up) * _rightFoot.rotation;
            }
        }

        private Vector2 GetStanceLocalInput(Vector2 input)
        {
            float stanceYaw = GetBowStanceYaw();
            if (Mathf.Abs(stanceYaw) < 0.5f || input.sqrMagnitude < 0.0001f) return input;
            float rad = stanceYaw * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return new Vector2(
                input.x * cos - input.y * sin,
                input.x * sin + input.y * cos);
        }

        private void ApplyBowIK()
        {
            if (combat == null || combat.CurrentWeapon == null ||
                _leftUpperArm == null || _leftLowerArm == null || _leftHand == null)
                return;

            float holdWeight = Mathf.Clamp01(_bowHoldWeight);
            if (holdWeight <= 0.0001f) return;
            float aimWeight = Mathf.Clamp01(_bowAimWeight) * holdWeight;

            Transform root = rb != null ? rb.transform : transform;
            Vector3 rootForward = root.forward;
            rootForward.y = 0f;
            if (rootForward.sqrMagnitude < 0.0001f) rootForward = Vector3.forward;
            rootForward.Normalize();
            Vector3 rootRight = Vector3.Cross(Vector3.up, rootForward).normalized;

            // Направление берём не от камеры, а от персонажа к точке под центральным
            // прицелом — тогда корпус и лук доворачиваются именно к цели.
            Vector3 aimDirection = GetBowAimDirection(rootForward, rootRight);
            if (aimDirection.sqrMagnitude < 0.0001f) aimDirection = rootForward;
            aimDirection.Normalize();
            Vector3 aimFlat = new Vector3(aimDirection.x, 0f, aimDirection.z);
            if (aimFlat.sqrMagnitude < 0.0001f) aimFlat = rootForward;
            aimFlat.Normalize();
            Vector3 aimRight = Vector3.Cross(Vector3.up, aimFlat).normalized;

            float leftArmLength = Mathf.Max(
                0.2f,
                Vector3.Distance(_leftUpperArm.position, _leftLowerArm.position) +
                Vector3.Distance(_leftLowerArm.position, _leftHand.position));
            Vector3 leftShoulder = _leftUpperArm.position;

            // В покое лук опущен вперёд-влево, при прицеливании поднимается и вытягивается.
            Vector3 readyDir = (rootForward * 0.58f + rootRight * 0.16f - Vector3.up * 0.32f).normalized;
            Vector3 readyGrip = leftShoulder
                + rootForward * (leftArmLength * 0.46f)
                - rootRight * (leftArmLength * 0.06f)
                - Vector3.up * (leftArmLength * 0.42f);
            // Смещение по aimRight уводит линию тетивы от центра головы к правой
            // щеке/скуле: кисть тянет тетиву перед лицом, а не за головой.
            Vector3 aimGrip = leftShoulder
                + aimDirection * (leftArmLength * 0.88f)
                + aimRight * (leftArmLength * 0.43f)
                + Vector3.up * (leftArmLength * 0.22f);

            Vector3 bowPosition = Vector3.Lerp(readyGrip, aimGrip, aimWeight);
            Quaternion bowRotation = Quaternion.Slerp(
                GetBowAimRotation(readyDir, Vector3.up),
                GetBowAimRotation(aimDirection, Vector3.up),
                aimWeight);

            WeaponItemSO weapon = combat.CurrentWeapon;
            Vector3 handLocalPosition = weapon != null ? weapon.HandLocalPosition : Vector3.zero;
            Quaternion handLocalRotation = weapon != null
                ? Quaternion.Euler(weapon.HandLocalEuler)
                : Quaternion.identity;
            // Humanoid IK левой кисти для этого рига даёт постоянный доворот +90° вокруг X,
            // компенсируем его, чтобы лук смотрел точно вдоль aimDirection.
            Quaternion humanoidHandOffset = Quaternion.Euler(-90f, 0f, 0f);
            Quaternion leftHandRotation = bowRotation * Quaternion.Inverse(handLocalRotation) * humanoidHandOffset;
            Vector3 leftHandPosition = bowPosition - leftHandRotation * handLocalPosition;

            _animator.SetIKPosition(AvatarIKGoal.LeftHand, leftHandPosition);
            _animator.SetIKRotation(AvatarIKGoal.LeftHand, leftHandRotation);
            _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, holdWeight);
            _animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, holdWeight);
            Vector3 leftHintDir = -rootRight * 0.35f - rootForward * 0.05f - Vector3.up * 0.32f;
            _animator.SetIKHintPosition(
                AvatarIKHint.LeftElbow,
                _leftUpperArm.position + leftHintDir.normalized * 0.42f);
            _animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0.35f * holdWeight);

            if (aimWeight > 0.0001f && _rightHand != null && _rightUpperArm != null)
            {
                Vector3 nockWorld = bowPosition + bowRotation * combat.BowNockLocalPosition;
                // Кисть тянет тетиву к правой щеке/шее перед туловищем.
                _animator.SetIKPosition(AvatarIKGoal.RightHand, nockWorld);
                _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, aimWeight);

                // Локоть уводим назад-вправо от кисти на уровне плеча. Поляру
                // проецируем на плоскость, перпендикулярную линии плечо–кисть,
                // иначе при близкой к плечу кисти IK задирает локоть вверх к голове.
                Vector3 bodyForward = transform.forward;
                bodyForward.y = 0f;
                if (bodyForward.sqrMagnitude < 0.0001f) bodyForward = rootForward;
                bodyForward.Normalize();
                Vector3 shoulderToHand = nockWorld - _rightUpperArm.position;
                Vector3 armAxis = shoulderToHand.sqrMagnitude > 0.0001f
                    ? shoulderToHand.normalized
                    : -aimFlat;
                Vector3 preferredPole = -aimFlat * 0.75f - bodyForward * 0.25f - Vector3.up * 0.45f;
                Vector3 rightPole = Vector3.ProjectOnPlane(preferredPole, armAxis);
                if (rightPole.sqrMagnitude < 0.0001f) rightPole = -Vector3.up;
                _animator.SetIKHintPosition(
                    AvatarIKHint.RightElbow,
                    _rightUpperArm.position + rightPole.normalized * 0.44f);
                _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0.95f * aimWeight);
            }
            else
            {
                _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            }
        }

        private void ResetBowFootPlanting()
        {
            _bowFootPlantInit = false;
            _bowFootStepActive = false;
            _bowFootStepFoot = 0;
            _bowLastStepFoot = 0;
            _bowFootStepTimer = 0f;
            _bowFootStepDuration = 0f;
            _bowFootStepCooldown = 0f;
            _bowFootStepLift = 0f;
            _bowLeftFootIkActive = false;
            _bowRightFootIkActive = false;
            _bowLeftFootIkLift = 0f;
            _bowRightFootIkLift = 0f;
        }

        // Пока персонаж стоит и доворачивается корпусом/всем телом в лучной стойке,
        // стопы остаются на земле, а при нехватке угла поочерёдно переступают
        // небольшими шагами в сторону доворота.
        private void UpdateBowFootPlanting()
        {
            bool active = _bowAimWeight > 0.04f &&
                          controller != null &&
                          controller.IsGrounded &&
                          !controller.IsDead &&
                          !controller.IsCrouching &&
                          _lock == AnimLock.None &&
                          !_visualRootMotionActive &&
                          !_attackRootMotionActive &&
                          _lastPlanarSpeed < 0.25f &&
                          controller.MoveInput.sqrMagnitude < 0.04f &&
                          _leftFoot != null && _rightFoot != null;

            if (!active)
            {
                _bowLeftFootIkActive = false;
                _bowRightFootIkActive = false;
                _bowLeftFootIkLift = 0f;
                _bowRightFootIkLift = 0f;
                _bowFootPlantInit = false;
                _bowFootStepActive = false;
                _bowFootStepFoot = 0;
                _bowFootStepTimer = 0f;
                _bowFootStepLift = 0f;
                return;
            }

            if (!_bowFootPlantInit)
            {
                _bowLeftFootPlanted = _leftFoot.position;
                _bowRightFootPlanted = _rightFoot.position;
                _bowFootPlantInit = true;
                _bowFootStepActive = false;
                _bowFootStepFoot = 0;
                _bowFootStepTimer = 0f;
                _bowFootStepCooldown = 0f;
                _bowFootStepLift = 0f;
            }

            GetPlayerAxes(out Vector3 rootForward, out Vector3 rootRight);
            float bodyYaw = GetBowStanceYaw();
            Vector3 bodyForward = Quaternion.AngleAxis(bodyYaw, Vector3.up) * rootForward;
            bodyForward.y = 0f;
            if (bodyForward.sqrMagnitude < 0.0001f) bodyForward = rootForward;
            bodyForward.Normalize();
            Vector3 bodyRight = Vector3.Cross(Vector3.up, bodyForward).normalized;

            Vector3 basePosition = transform.position;
            Vector3 desiredLeft = basePosition - bodyRight * 0.32f + bodyForward * 0.04f;
            Vector3 desiredRight = basePosition + bodyRight * 0.30f + bodyForward * 0.04f;

            float dt = Time.deltaTime;
            _bowFootStepCooldown = Mathf.Max(0f, _bowFootStepCooldown - dt);

            if (_bowFootStepActive)
            {
                _bowFootStepTimer += dt;
                float k = Mathf.Clamp01(_bowFootStepTimer / Mathf.Max(0.05f, _bowFootStepDuration));
                float eased = Smooth01(k);
                Vector3 pos = Vector3.Lerp(_bowFootStepStart, _bowFootStepEnd, eased);
                pos.y = _bowFootStepFoot == 1 ? _bowLeftFootPlanted.y : _bowRightFootPlanted.y;
                if (_bowFootStepFoot == 1) _bowLeftFootPlanted = pos;
                else _bowRightFootPlanted = pos;
                _bowFootStepLift = Mathf.Sin(k * Mathf.PI) * BowFootStepHeight;
                if (k >= 1f)
                {
                    _bowFootStepActive = false;
                    _bowFootStepFoot = 0;
                    _bowFootStepLift = 0f;
                    _bowFootStepCooldown = 0.025f;
                }
            }
            else
            {
                float dL = Vector3.Distance(
                    new Vector3(_bowLeftFootPlanted.x, 0f, _bowLeftFootPlanted.z),
                    new Vector3(desiredLeft.x, 0f, desiredLeft.z));
                float dR = Vector3.Distance(
                    new Vector3(_bowRightFootPlanted.x, 0f, _bowRightFootPlanted.z),
                    new Vector3(desiredRight.x, 0f, desiredRight.z));

                if (_bowFootStepCooldown <= 0f && Mathf.Max(dL, dR) > 0.012f)
                {
                    int foot;
                    if (Mathf.Abs(dL - dR) < 0.03f && _bowLastStepFoot != 0)
                        foot = _bowLastStepFoot == 1 ? 2 : 1;
                    else
                        foot = dL >= dR ? 1 : 2;

                    Vector3 start = foot == 1 ? _bowLeftFootPlanted : _bowRightFootPlanted;
                    Vector3 end = foot == 1 ? desiredLeft : desiredRight;
                    float dist = Vector3.Distance(
                        new Vector3(start.x, 0f, start.z),
                        new Vector3(end.x, 0f, end.z));
                    _bowFootStepStart = new Vector3(start.x, start.y, start.z);
                    _bowFootStepEnd = new Vector3(end.x, start.y, end.z);
                    _bowFootStepFoot = foot;
                    _bowLastStepFoot = foot;
                    _bowFootStepActive = true;
                    _bowFootStepTimer = 0f;
                    _bowFootStepDuration = Mathf.Clamp(dist / BowFootStepSpeed, 0.11f, 0.24f);
                    _bowFootStepLift = 0f;
                }
            }

            _bowLeftFootIkActive = true;
            _bowRightFootIkActive = true;
            _bowLeftFootIkTarget = _bowLeftFootPlanted;
            _bowRightFootIkTarget = _bowRightFootPlanted;
            _bowLeftFootIkLift = _bowFootStepActive && _bowFootStepFoot == 1 ? _bowFootStepLift : 0f;
            _bowRightFootIkLift = _bowFootStepActive && _bowFootStepFoot == 2 ? _bowFootStepLift : 0f;
        }

        private void UpdateBowWeights()
        {
            bool hasBow = combat != null && combat.CurrentWeapon != null &&
                          combat.CurrentWeapon.Grip == WeaponGrip.Ranged;
            bool inHand = hasBow && combat.IsCurrentWeaponInHand;
            bool aiming = inHand && combat.IsBowAiming;

            float dt = Time.deltaTime;
            _bowHoldWeight = Mathf.MoveTowards(
                _bowHoldWeight,
                inHand ? 1f : 0f,
                dt / Mathf.Max(0.01f, BowHoldBlendDuration));
            _bowAimWeight = Mathf.MoveTowards(
                _bowAimWeight,
                aiming ? 1f : 0f,
                dt / Mathf.Max(0.01f, BowAimBlendDuration));

            float rawYaw = 0f;
            float rawPitch = 0f;
            if (aiming)
            {
                GetPlayerAxes(out Vector3 rootForward, out Vector3 rootRight);
                Vector3 pivot = _chest != null
                    ? _chest.position
                    : transform.position + Vector3.up * 1.35f;
                Vector3 aimPoint = combat.ResolveAimPoint();
                Vector3 toAim = aimPoint - pivot;
                Vector3 flat = new Vector3(toAim.x, 0f, toAim.z);
                if (flat.sqrMagnitude > 0.0001f && toAim.sqrMagnitude > 0.0001f)
                {
                    rawYaw = Mathf.Clamp(
                        Vector3.SignedAngle(rootForward, flat.normalized, Vector3.up),
                        -120f, 120f);
                    rawPitch = Mathf.Clamp(
                        Mathf.Atan2(toAim.y, flat.magnitude) * Mathf.Rad2Deg,
                        -70f, 70f);
                }
            }

            _bowAimYaw = Mathf.SmoothDampAngle(
                _bowAimYaw,
                rawYaw,
                ref _bowAimYawVelocity,
                BowAimYawSmoothTime,
                BowAimYawMaxSpeed,
                dt);
            _bowAimPitch = Mathf.SmoothDampAngle(
                _bowAimPitch,
                rawPitch,
                ref _bowAimPitchVelocity,
                BowAimPitchSmoothTime,
                BowAimPitchMaxSpeed,
                dt);

            // Визуальная доводка модели под прицел выполняется в LateUpdate.
            _bowBodyExtraYaw = 0f;
        }

        private void ApplyWeaponRunArmIK()
        {
            if (_animator == null) return;
            float weight = Mathf.Clamp01(_runWeaponArmWeight);
            if (weight <= 0.0001f || _rightUpperArm == null || _rightLowerArm == null || _rightHand == null)
            {
                _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                return;
            }

            _weaponBladeLocal = GetCurrentWeaponBladeLocal();

            Transform root = rb != null ? rb.transform : transform;
            Vector3 rootForward = root.forward;
            rootForward.y = 0f;
            if (rootForward.sqrMagnitude < 0.0001f) rootForward = Vector3.forward;
            rootForward.Normalize();
            Vector3 rootRight = Vector3.Cross(Vector3.up, rootForward);
            Vector3 rootUp = Vector3.up;

            float armLength = Vector3.Distance(_rightUpperArm.position, _rightLowerArm.position) +
                              Vector3.Distance(_rightLowerArm.position, _rightHand.position);
            if (armLength < 0.05f) return;

            Vector3 shoulder = _rightUpperArm.position;
            Vector3 offset = _rightHand.position - shoulder;
            float x = Vector3.Dot(offset, rootRight);
            float y = offset.y;
            float z = Vector3.Dot(offset, rootForward);

            // 1) Гасим замах вверх (к голове) и заведение кисти внутрь к центру корпуса,
            //    но оставляем естественный мах вперёд-назад от беговой анимации.
            y = y > 0f ? y * WeaponRunRaiseDamp : y * WeaponRunDownDamp;
            z *= WeaponRunSwingDamp;
            if (x < WeaponRunMinOutwardX)
                x = Mathf.Lerp(x, WeaponRunMinOutwardX, WeaponRunInwardDamp);

            Vector3 adjusted = rootRight * x + Vector3.up * y + rootForward * z;
            float currentDist = adjusted.magnitude;
            if (currentDist < 0.001f) return;

            // 2) Слегка разжимаем локоть: немного удлиняем руку, не выпрямляя её до конца.
            float extendedDist = Mathf.Min(armLength * 0.96f, currentDist + armLength * WeaponRunElbowExtend);
            Vector3 targetPos = shoulder + adjusted * (extendedDist / currentDist);

            // 3) Страховка: если кисть всё же подошла близко к голове, мягко отводим её
            //    вниз-вправо, чтобы клинок не прошёл через голову.
            if (_head != null)
            {
                Vector3 headPos = _head.position;
                Vector3 toHead = targetPos - headPos;
                const float minHandClearance = 0.52f;
                if (toHead.sqrMagnitude < minHandClearance * minHandClearance)
                {
                    Vector3 fallback = (rootRight * 0.7f - rootUp * 0.65f + rootForward * 0.15f).normalized;
                    Vector3 away = toHead.sqrMagnitude > 0.0001f ? toHead.normalized : fallback;
                    Vector3 pushDir = (away + fallback * 0.75f).normalized;
                    if (pushDir.sqrMagnitude < 0.0001f) pushDir = fallback;
                    targetPos = headPos + pushDir * minHandClearance;
                    Vector3 fromShoulder = targetPos - shoulder;
                    float maxReach = armLength * 0.96f;
                    if (fromShoulder.sqrMagnitude > maxReach * maxReach)
                        targetPos = shoulder + fromShoulder.normalized * maxReach;
                }
            }

            // Позицию кисти ведём через IK, а разворот кисти/оружия делаем
            // напрямую по кости в LateUpdate (см. ApplyRunWeaponWristFix).
            _animator.SetIKPosition(AvatarIKGoal.RightHand, targetPos);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, weight);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
        }

        private Vector3 GetCurrentWeaponBladeLocal()
        {
            if (combat != null && combat.CurrentWeapon != null)
            {
                Vector3 blade = Quaternion.Euler(combat.CurrentWeapon.HandLocalEuler) * Vector3.up;
                if (blade.sqrMagnitude > 0.0001f) return blade.normalized;
            }
            Transform sword = _rightHand != null ? _rightHand.Find("Sword") : null;
            if (sword != null)
            {
                Vector3 blade = sword.localRotation * Vector3.up;
                if (blade.sqrMagnitude > 0.0001f) return blade.normalized;
            }
            return Vector3.left;
        }

        private void ApplyRunWeaponWristFix()
        {
            if (_weaponActionActive || _knifeAttackActive) return;
            if (combat == null || !combat.IsWeaponDrawn || combat.IsWeaponActionInProgress) return;
            if (combat.CurrentWeapon != null && combat.CurrentWeapon.Grip == WeaponGrip.Ranged) return;
            float weight = Mathf.Clamp01(_runWeaponArmWeight);
            if (weight <= 0.0001f || _rightHand == null || _rightLowerArm == null) return;
            _weaponBladeLocal = GetCurrentWeaponBladeLocal();

            Transform root = rb != null ? rb.transform : transform;
            Vector3 rootForward = root.forward;
            rootForward.y = 0f;
            if (rootForward.sqrMagnitude < 0.0001f) rootForward = Vector3.forward;
            rootForward.Normalize();
            Vector3 rootRight = Vector3.Cross(Vector3.up, rootForward);

            Vector3 forearmAxis = _rightHand.position - _rightLowerArm.position;
            if (forearmAxis.sqrMagnitude < 0.0001f) return;
            forearmAxis.Normalize();

            Vector3 animatedBladeDir = _rightHand.rotation * _weaponBladeLocal;
            Vector3 bladeInPlane = Vector3.ProjectOnPlane(animatedBladeDir, forearmAxis);
            if (bladeInPlane.sqrMagnitude < 0.001f) return;

            // В плоскости, перпендикулярной предплечью, оставляем клинок
            // поднятым вверх-наружу (как в беговой анимации), но уводим
            // его в сторону от головы. Поворот только вокруг оси предплечья
            // (пронация/супинация), поэтому изгиб запястья не меняется.
            Vector3 carryDir = (Vector3.up * 0.72f + rootRight * 0.66f - rootForward * 0.15f).normalized;
            Vector3 safeInPlane = Vector3.ProjectOnPlane(carryDir, forearmAxis);
            if (safeInPlane.sqrMagnitude < 0.02f)
            {
                // Предплечье почти параллельно направлению клинка:
                // берём ближайшее перпендикулярное «вверх-наружу».
                safeInPlane = Vector3.ProjectOnPlane(Vector3.up + rootRight * 0.8f, forearmAxis);
                if (safeInPlane.sqrMagnitude < 0.0001f) return;
            }

            float twist = Vector3.SignedAngle(bladeInPlane.normalized, safeInPlane.normalized, forearmAxis);
            twist = Mathf.Clamp(twist, -60f, 60f);
            Quaternion targetRot = Quaternion.AngleAxis(twist, forearmAxis) * _rightHand.rotation;
            _rightHand.rotation = Quaternion.Slerp(_rightHand.rotation, targetRot, weight);
        }

        private void UpdateRunWeaponArmWeight()
        {
            bool runWithWeapon = combat != null && combat.CurrentWeapon != null &&
                                 combat.CurrentWeapon.Grip != WeaponGrip.Ranged &&
                                 combat.IsWeaponDrawn && !combat.IsWeaponActionInProgress &&
                                 !_knifeAttackActive && !_weaponActionActive &&
                                 _lock == AnimLock.None && _currentStateHash == _runHash &&
                                 controller != null && controller.IsGrounded && !controller.IsDead &&
                                 !_visualRootMotionActive && !_attackRootMotionActive;
            _runWeaponArmWeight = Mathf.MoveTowards(
                _runWeaponArmWeight,
                runWithWeapon ? 1f : 0f,
                Time.deltaTime / Mathf.Max(0.01f, WeaponRunArmBlendDuration));
        }

        private void ApplyFootIK(AvatarIKGoal goal, Transform foot, Transform toes, float mudScale)
        {
            if (foot == null)
            {
                _animator.SetIKPositionWeight(goal, 0f);
                _animator.SetIKRotationWeight(goal, 0f);
                return;
            }

            bool bowTargetActive = goal == AvatarIKGoal.LeftFoot
                ? _bowLeftFootIkActive
                : _bowRightFootIkActive;
            if (bowTargetActive)
            {
                Vector3 planted = goal == AvatarIKGoal.LeftFoot
                    ? _bowLeftFootIkTarget
                    : _bowRightFootIkTarget;
                float lift = goal == AvatarIKGoal.LeftFoot
                    ? _bowLeftFootIkLift
                    : _bowRightFootIkLift;
                float bowGroundY = SampleFootGround(planted);
                Vector3 bowTarget = new Vector3(
                    planted.x,
                    bowGroundY + FootSoleThickness + lift,
                    planted.z);
                _animator.SetIKPosition(goal, bowTarget);
                _animator.SetIKPositionWeight(goal, 1f);
                _animator.SetIKRotationWeight(goal, 0f);
                return;
            }

            Vector3 rawPos = foot.position;
            Quaternion rawRot = foot.rotation;
            float soleY = rawPos.y;
            if (toes != null) soleY = Mathf.Min(soleY, toes.position.y);
            soleY -= FootSoleThickness;

            float groundY = SampleFootGround(rawPos);
            float above = soleY - groundY;

            float correction;
            if (above < 0f)
                correction = -above; // подошва провалилась — поднимаем стопу
            else if (above <= FootIkMaxLower)
                correction = -above; // стопа у земли — опускаем на поверхность
            else
                correction = 0f; // маховая нога высоко — не трогаем

            Vector3 target = rawPos + Vector3.up * (correction * mudScale);

            if (_idleFootFlatWeight > 0.0001f && toes != null)
            {
                Vector3 toeVec = toes.position - rawPos;
                Vector3 toeHorizontal = new Vector3(toeVec.x, 0f, toeVec.z);
                if (toeHorizontal.sqrMagnitude > 0.0001f && toeVec.sqrMagnitude > 0.0001f)
                {
                    toeHorizontal.Normalize();
                    float pitchRad = IdleFootFlatPitchDegrees * Mathf.Deg2Rad;
                    Vector3 flatDir = (toeHorizontal * Mathf.Cos(pitchRad) + Vector3.down * Mathf.Sin(pitchRad)).normalized;
                    Vector3 rotatedToeOffset = Quaternion.FromToRotation(toeVec.normalized, flatDir) * toeVec;
                    Vector3 toeAfter = rawPos + rotatedToeOffset;
                    float groundFoot = SampleFootGround(rawPos);
                    float groundToe = SampleFootGround(new Vector3(toeAfter.x, rawPos.y, toeAfter.z));
                    float ground = Mathf.Max(groundFoot, groundToe);
                    float flatY = ground + FootSoleThickness - rotatedToeOffset.y;

                    float flatW = Mathf.Clamp01(_idleFootFlatWeight);
                    target = Vector3.Lerp(target, new Vector3(rawPos.x, flatY, rawPos.z), flatW);
                }
            }

            _animator.SetIKPosition(goal, target);
            _animator.SetIKPositionWeight(goal, 1f);
            _animator.SetIKRotationWeight(goal, 0f);
        }

        private void ApplyIdleFootFlatten()
        {
            if (_idleFootFlatWeight <= 0.0001f) return;
            float flatW = Mathf.Clamp01(_idleFootFlatWeight);
            FlattenFoot(_leftFoot, _leftToes, flatW);
            FlattenFoot(_rightFoot, _rightToes, flatW);
        }

        private void FlattenFoot(Transform foot, Transform toes, float weight)
        {
            if (foot == null || toes == null) return;
            Vector3 toeVec = toes.position - foot.position;
            Vector3 toeHorizontal = new Vector3(toeVec.x, 0f, toeVec.z);
            if (toeVec.sqrMagnitude < 0.0001f || toeHorizontal.sqrMagnitude < 0.0001f) return;
            toeHorizontal.Normalize();
            float pitchRad = IdleFootFlatPitchDegrees * Mathf.Deg2Rad;
            Vector3 flatDir = (toeHorizontal * Mathf.Cos(pitchRad) + Vector3.down * Mathf.Sin(pitchRad)).normalized;
            Quaternion delta = Quaternion.FromToRotation(toeVec.normalized, flatDir);
            Quaternion targetRot = delta * foot.rotation;
            foot.rotation = Quaternion.Slerp(foot.rotation, targetRot, weight);
        }

        private void UpdateIdleFootFlatWeight()
        {
            bool standingIdle = _lock == AnimLock.None && !_visualRootMotionActive && !_attackRootMotionActive &&
                                controller != null && controller.IsGrounded && !controller.IsDead && !controller.IsCrouching &&
                                (_currentStateHash == _idleHash || _currentStateHash == _combatIdleHash ||
                                 _currentStateHash == _blockHash);
            _idleFootFlatWeight = Mathf.MoveTowards(
                _idleFootFlatWeight,
                standingIdle ? 1f : 0f,
                Time.deltaTime / Mathf.Max(0.01f, IdleFootFlatBlendDuration));
        }

        private float SampleFootGround(Vector3 footPosition)
        {
            Vector3 origin = new Vector3(footPosition.x, footPosition.y + 0.7f, footPosition.z);
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, _footIkHits, 1.9f, ~0, QueryTriggerInteraction.Ignore);
            float ground = float.NaN;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _footIkHits[i].collider;
                if (col == null || col.transform.root == transform.root) continue;
                float hitY = _footIkHits[i].point.y;
                if (hitY > footPosition.y + 0.35f) continue;
                if (float.IsNaN(ground) || hitY > ground) ground = hitY;
            }
            if (!float.IsNaN(ground)) return ground;
            return transform.parent != null ? transform.parent.position.y : footPosition.y;
        }

        // Процедурный шаг в приседе: Crouching Idle даёт прямую устойчивую позу,
        // а стопы по two-bone IK ставятся на землю и ходят вперёд-назад.
        // Вызывается из OnAnimatorIK до расчёта foot IK, поэтому стопы затем
        // дополнительно подтягиваются к земле существующим IK.
        private void ApplyCrouchWalkLegProcedure()
        {
            if (_crouchWalkBlend <= 0.0001f ||
                _leftUpLeg == null || _rightUpLeg == null ||
                _leftLeg == null || _rightLeg == null ||
                _leftFoot == null || _rightFoot == null) return;

            Transform playerRoot = rb != null ? rb.transform : (transform.parent != null ? transform.parent : transform);
            float w = _crouchWalkBlend;
            ApplyCrouchLegStep(_leftUpLeg, _leftLeg, _leftFoot, -1f, _crouchWalkPhase, w, playerRoot);
            ApplyCrouchLegStep(_rightUpLeg, _rightLeg, _rightFoot, 1f, _crouchWalkPhase + Mathf.PI, w, playerRoot);
        }

        private void ApplyCrouchLegStep(Transform upLeg, Transform lowerLeg, Transform foot, float side, float phase, float weight, Transform playerRoot)
        {
            Vector3 hipPos = upLeg.position;
            Vector3 rawFootPos = foot.position;
            Quaternion rawFootRot = foot.rotation;
            Vector3 baseLocal = playerRoot.InverseTransformPoint(rawFootPos);
            Vector3 hipsLocal = playerRoot.InverseTransformPoint(upLeg.parent != null ? upLeg.parent.position : hipPos);
            float ankleHeight = baseLocal.y;

            float cos = Mathf.Cos(phase);
            float sin = Mathf.Sin(phase);
            float strideHalf = CrouchWalkStrideLength * 0.25f;
            float targetZ = hipsLocal.z + strideHalf * cos;
            float lift = Mathf.Max(0f, -sin);
            lift = lift * lift * (3f - 2f * lift) * CrouchWalkStepLift;

            Vector3 desiredLocal = new Vector3(side * CrouchWalkStanceHalfWidth, ankleHeight + lift, targetZ);
            Vector3 desiredWorld = playerRoot.TransformPoint(desiredLocal);
            float ground = SampleFootGround(new Vector3(desiredWorld.x, playerRoot.position.y + 0.3f, desiredWorld.z));
            desiredWorld.y = ground + ankleHeight + lift;

            Vector3 target = Vector3.Lerp(rawFootPos, desiredWorld, weight);

            Vector3 kneeCur = lowerLeg.position;
            float l1 = (kneeCur - hipPos).magnitude;
            float l2 = (rawFootPos - kneeCur).magnitude;
            if (l1 < 0.0001f || l2 < 0.0001f) return;

            Vector3 toTarget = target - hipPos;
            float dist = toTarget.magnitude;
            if (dist < 0.0001f) return;
            float minDist = Mathf.Abs(l1 - l2) + 0.02f;
            float maxDist = l1 + l2 - 0.01f;
            dist = Mathf.Clamp(dist, minDist, maxDist);
            Vector3 dir = toTarget / toTarget.magnitude;
            target = hipPos + dir * dist;

            Vector3 pole = playerRoot.forward + playerRoot.right * (side * 0.35f);
            Vector3 polePerp = pole - dir * Vector3.Dot(pole, dir);
            if (polePerp.sqrMagnitude < 0.0001f)
                polePerp = playerRoot.up - dir * Vector3.Dot(playerRoot.up, dir);
            if (polePerp.sqrMagnitude < 0.0001f) return;
            polePerp.Normalize();

            float cosA = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 kneeTarget = hipPos + dir * (l1 * cosA) + polePerp * (l1 * sinA);

            Vector3 curUpper = (lowerLeg.position - upLeg.position).normalized;
            Vector3 wantUpper = (kneeTarget - upLeg.position).normalized;
            if (curUpper.sqrMagnitude > 0.0001f && wantUpper.sqrMagnitude > 0.0001f)
                upLeg.rotation = Quaternion.FromToRotation(curUpper, wantUpper) * upLeg.rotation;

            Vector3 curLower = (foot.position - lowerLeg.position).normalized;
            Vector3 wantLower = (target - lowerLeg.position).normalized;
            if (curLower.sqrMagnitude > 0.0001f && wantLower.sqrMagnitude > 0.0001f)
                lowerLeg.rotation = Quaternion.FromToRotation(curLower, wantLower) * lowerLeg.rotation;

            // Стопа остаётся плоской, как в приседе; при переносе чуть поднимается носок.
            float liftFactor = Mathf.Max(0f, -sin) * weight;
            Quaternion desiredFootRot = Quaternion.AngleAxis(-12f * liftFactor, playerRoot.right) * rawFootRot;
            foot.rotation = Quaternion.Slerp(foot.rotation, desiredFootRot, weight);
        }

        // В клипах Crouched Idle и Crouched Walking корпус сильно сгорблен вперёд
        // и завален влево. Выпрямляем верх корпуса до лёгкого наклона вперёд,
        // распределяя доворот по трём позвонкам, и отдельно выравниваем голову.
        private void ApplyCrouchUprightFix()
        {
            // В ударе из приседа верх тела играет AttackUpper: не накладываем
            // поверх него выпрямление корпуса, иначе поза удара искажается.
            if (_lock == AnimLock.Attack) return;

            bool crouchWalk = _currentStateHash == _crouchWalkHash;
            bool crouchIdle = _currentStateHash == _crouchIdleHash;
            float target = (crouchWalk || crouchIdle) ? 1f : 0f;
            _crouchUprightWeight = Mathf.MoveTowards(
                _crouchUprightWeight,
                target,
                Time.deltaTime / Mathf.Max(0.01f, CrouchUprightBlendDuration));

            if (_crouchUprightWeight <= 0.0001f || _spine == null || _chest == null) return;

            float targetPitch = crouchWalk ? CrouchWalkTorsoPitch : CrouchIdleTorsoPitch;
            Vector3 targetUp = transform.rotation * Quaternion.AngleAxis(targetPitch, Vector3.right) * Vector3.up;
            Vector3 currentUp = _chest.up;
            if (currentUp.sqrMagnitude < 0.0001f) return;

            Quaternion fix = Quaternion.FromToRotation(currentUp.normalized, targetUp.normalized);
            Quaternion weighted = Quaternion.Slerp(Quaternion.identity, fix, _crouchUprightWeight);

            if (_spine1 != null)
            {
                _spine.rotation = Quaternion.Slerp(Quaternion.identity, weighted, 0.4f) * _spine.rotation;
                _spine1.rotation = Quaternion.Slerp(Quaternion.identity, weighted, 0.3f) * _spine1.rotation;
                _chest.rotation = Quaternion.Slerp(Quaternion.identity, weighted, 0.3f) * _chest.rotation;
            }
            else
            {
                _spine.rotation = weighted * _spine.rotation;
            }

            if (_neck == null || _head == null) return;
            Vector3 headTargetUp = transform.rotation * Quaternion.AngleAxis(CrouchHeadPitch, Vector3.right) * Vector3.up;
            Vector3 headUp = _head.up;
            if (headUp.sqrMagnitude < 0.0001f) return;

            Quaternion headFix = Quaternion.FromToRotation(headUp.normalized, headTargetUp.normalized);
            Quaternion headWeighted = Quaternion.Slerp(Quaternion.identity, headFix, _crouchUprightWeight);
            _neck.rotation = Quaternion.Slerp(Quaternion.identity, headWeighted, 0.5f) * _neck.rotation;
            _head.rotation = Quaternion.Slerp(Quaternion.identity, headWeighted, 0.5f) * _head.rotation;
        }

        // Не даём конечностям визуальной модели уходить под землю при FallFlat/GetUp
        // (клипы из другого скелета после ретаргета и кроссфейда могут «закапываться»).
        private float ApplyVisualGroundClamp(float offsetY)
        {
            if (_groundClampBones == null || _groundClampBones.Length == 0 || transform.parent == null)
                return offsetY;

            transform.localPosition = _baseLocalPosition + Vector3.up * offsetY;

            float minBoneY = float.MaxValue;
            for (int i = 0; i < _groundClampBones.Length; i++)
            {
                Transform bone = _groundClampBones[i];
                if (bone == null) continue;
                float y = bone.position.y;
                if (y < minBoneY) minBoneY = y;
            }

            if (minBoneY == float.MaxValue) return offsetY;

            float minAllowedY = transform.parent.position.y - VisualGroundPenetrationAllowance;
            if (minBoneY < minAllowedY)
                offsetY += minAllowedY - minBoneY;
            return offsetY;
        }

        private void BeginAttackRootMotion(bool comboContinuation)
        {
            _pendingRootPosition = Vector3.zero;
            StopVisualRootMotion();

            if (!useAttackRootMotion)
            {
                StopAttackRootMotion(false);
                return;
            }

            if (!comboContinuation && rb != null && !rb.isKinematic)
            {
                Vector3 velocity = rb.linearVelocity;
                rb.linearVelocity = new Vector3(0f, velocity.y, 0f);
            }

            _attackRootMotionActive = true;
            _rootMotionResumeTime = comboContinuation ? Time.time + AttackCrossFadeDuration : 0f;
            RefreshApplyRootMotion();
        }

        private void StopAttackRootMotion(bool zeroPlanarVelocity)
        {
            _attackRootMotionActive = false;
            _rootMotionResumeTime = 0f;
            _pendingRootPosition = Vector3.zero;
            ResetAttackVisualYaw();
            RefreshApplyRootMotion();

            if (zeroPlanarVelocity && rb != null && !rb.isKinematic)
            {
                Vector3 velocity = rb.linearVelocity;
                rb.linearVelocity = new Vector3(0f, velocity.y, 0f);
            }
        }

        private void ResetAttackVisualYaw()
        {
            _attackYawBlendFrom = _appliedAttackYaw;
            _attackVisualYaw = 0f;
            _attackYawBlendStartTime = Time.time;
            _attackYawBlendDuration = AttackCrossFadeDuration;
            _attackYawResumeTime = float.PositiveInfinity;
        }

        private void DisableAttackRootMotionIfNeeded()
        {
            if (_attackRootMotionActive) StopAttackRootMotion(false);
        }

        private void StopVisualRootMotion()
        {
            _visualRootMotionActive = false;
            _getUpVisualTransition = false;
            RefreshApplyRootMotion();
        }

        private void BeginFallFlatVisualRootMotion()
        {
            _visualRootMotionActive = true;
            _getUpVisualTransition = false;
            _visualRootOffsetY = _appliedVisualOffsetY;
            RefreshApplyRootMotion();
        }

        private void BeginGetUpVisualRootMotion()
        {
            _visualRootMotionActive = true;
            _getUpVisualTransition = true;
            _getUpTransitionFromOffset = _appliedVisualOffsetY;
            _getUpTransitionStartTime = Time.time;
            _visualRootOffsetY = 0f;
            RefreshApplyRootMotion();
        }

        private void RefreshApplyRootMotion()
        {
            if (_animator != null)
                _animator.applyRootMotion = _attackRootMotionActive || _visualRootMotionActive;
        }

        private void CacheClipLengths()
        {
            _clipLengths.Clear();
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            var clips = _animator.runtimeAnimatorController.animationClips;
            if (clips == null) return;
            foreach (var clip in clips)
            {
                if (clip == null) continue;
                if (!_clipLengths.ContainsKey(clip.name)) _clipLengths.Add(clip.name, clip.length);
            }
        }

        private float GetClipLength(string clipName, float fallback)
        {
            if (_clipLengths.TryGetValue(clipName, out float length) && length > 0.001f) return length;
            return fallback;
        }

        private float GetScaledLength(string clipName, float speed, float fallback)
        {
            return GetClipLength(clipName, fallback * speed) / Mathf.Max(0.01f, speed);
        }

        private bool IsKnifeAttack()
        {
            return combat != null && combat.CurrentWeapon != null &&
                   combat.CurrentWeapon.AttackStyle == WeaponAttackStyle.Knife;
        }

        public float GetAttackDuration(int comboIndex)
        {
            if (IsKnifeAttack())
                return KnifeAttackDuration;

            int idx = Mathf.Clamp(comboIndex, 0, AttackClipNames.Length - 1);
            return GetScaledLength(AttackClipNames[idx], AttackStateSpeeds[idx], 0.9f);
        }

        public void PlayWeaponAction(bool drawing, WeaponItemSO weapon, float duration)
        {
            if (weapon == null) return;
            _weaponActionActive = true;
            _weaponActionDrawing = drawing;
            _weaponActionStyle = weapon.AttackStyle;
            _weaponActionWeaponLocalPos = weapon.HandLocalPosition;
            _weaponActionWeaponLocalRot = Quaternion.Euler(weapon.HandLocalEuler);
            _weaponActionStartTime = Time.time;
            _weaponActionDuration = Mathf.Max(0.05f, duration);
        }

        public void CancelWeaponAction()
        {
            _weaponActionActive = false;
            _weaponActionDuration = 0f;
            if (_bowClipMode != BowClipMode.None)
                CancelBowClipMode();
            else
                SetBowShootSpeed(1f);
        }

        public float BowWeaponActionDuration => GetClipLength("Standing Disarm Bow", 1.1f);

        public void PlayBowWeaponAction(bool drawing, float duration)
        {
            if (_animator == null) return;
            CancelBowClipMode();
            _bowClipMode = drawing ? BowClipMode.DrawWeapon : BowClipMode.SheatheWeapon;
            _bowClipStartTime = Time.time;
            _wasBowAiming = false;
            SetAnimatorSpeed(1f);
            SetBowShootSpeed(1f);
            _animator.Play(drawing ? _bowDrawHash : _bowDisarmHash, 0, 0f);
            _currentStateHash = drawing ? _bowDrawHash : _bowDisarmHash;
        }

        private float GetBowShootClipLength()
        {
            return GetClipLength("Shooting Arrow", 5f);
        }

        private void SetBowShootSpeed(float speed)
        {
            if (_animator != null)
                _animator.SetFloat(_bowShootSpeedHash, speed);
        }

        private void BeginBowAimRise()
        {
            _bowClipMode = BowClipMode.AimRise;
            _bowClipStartTime = Time.time;
            SetAnimatorSpeed(1f);
            SetBowShootSpeed(BowShootRiseSpeed);
            if (_bowArmsLayerIndex >= 0)
                _animator.Play(_bowShootHash, _bowArmsLayerIndex, 0f);
        }

        private void BeginBowRelease()
        {
            _bowClipMode = BowClipMode.AimRelease;
            _bowClipStartTime = Time.time;
            SetAnimatorSpeed(1f);
            SetBowShootSpeed(BowShootReleaseSpeed);
            if (_bowArmsLayerIndex >= 0)
                _animator.Play(_bowShootHash, _bowArmsLayerIndex, BowShootHoldNormalized);
        }

        private void CancelBowClipMode()
        {
            bool baseOverride = _bowClipMode == BowClipMode.DrawWeapon ||
                                _bowClipMode == BowClipMode.SheatheWeapon;
            _bowClipMode = BowClipMode.None;
            if (_animator != null)
                _animator.SetFloat(_bowShootSpeedHash, 1f);
            if (baseOverride)
                _currentStateHash = 0;
            SetAnimatorSpeed(1f);
        }

        private void UpdateBowArmsLayerWeight()
        {
            if (_animator == null || _bowArmsLayerIndex < 0) return;
            bool armActive = _bowClipMode == BowClipMode.AimRise ||
                             _bowClipMode == BowClipMode.AimHold ||
                             _bowClipMode == BowClipMode.AimRelease;
            float target = armActive ? 1f : 0f;
            _bowArmsLayerWeight = Mathf.MoveTowards(
                _bowArmsLayerWeight,
                target,
                Time.deltaTime / Mathf.Max(0.01f, BowArmsLayerFadeDuration));
            _animator.SetLayerWeight(_bowArmsLayerIndex, _bowArmsLayerWeight);
        }

        private void ResetBowClipModeState()
        {
            _bowClipMode = BowClipMode.None;
            _bowClipStartTime = 0f;
            _lastBowShotSerial = combat != null ? combat.BowShotSerial : 0;
            _wasBowAiming = false;
        }

        private bool UpdateBowClipOverride()
        {
            if (_animator == null) return false;

            bool hasRanged = combat != null && combat.CurrentWeapon != null &&
                             combat.CurrentWeapon.Grip == WeaponGrip.Ranged;
            int shotSerial = combat != null ? combat.BowShotSerial : 0;
            bool aimingNow = hasRanged && combat.IsBowAiming;
            bool shotFired = shotSerial != _lastBowShotSerial;
            if (shotFired) _lastBowShotSerial = shotSerial;

            if (_bowClipMode == BowClipMode.DrawWeapon || _bowClipMode == BowClipMode.SheatheWeapon)
            {
                bool stillAction = combat != null && combat.IsWeaponActionInProgress && hasRanged &&
                    ((_bowClipMode == BowClipMode.DrawWeapon && combat.IsDrawingWeapon) ||
                     (_bowClipMode == BowClipMode.SheatheWeapon && combat.IsSheathingWeapon));
                if (stillAction)
                {
                    SetAnimatorSpeed(1f);
                    _wasBowAiming = aimingNow;
                    return true;
                }
                _bowClipMode = BowClipMode.None;
                _currentStateHash = 0;
                SetBowShootSpeed(1f);
                // Дальше в этом же кадре обычная логика локомоции подхватит Idle/Run.
            }

            if (shotFired && (_bowClipMode == BowClipMode.AimRise || _bowClipMode == BowClipMode.AimHold))
                BeginBowRelease();

            if (aimingNow && !_wasBowAiming && _bowClipMode == BowClipMode.None)
                BeginBowAimRise();
            _wasBowAiming = aimingNow;

            switch (_bowClipMode)
            {
                case BowClipMode.AimRise:
                {
                    if (!aimingNow)
                    {
                        CancelBowClipMode();
                        return false;
                    }
                    float clipLength = Mathf.Max(0.05f, GetBowShootClipLength());
                    float normalized = (Time.time - _bowClipStartTime) * BowShootRiseSpeed / clipLength;
                    if (normalized >= BowShootHoldNormalized)
                    {
                        // Замораживаем уже сыгранную позу прицела; не перематываем Play при speed=0,
                        // иначе Animator может оставить прошлую позу до следующего обновления.
                        _bowClipMode = BowClipMode.AimHold;
                        SetBowShootSpeed(0f);
                    }
                    SetAnimatorSpeed(1f);
                    return false;
                }
                case BowClipMode.AimHold:
                {
                    if (!aimingNow)
                    {
                        CancelBowClipMode();
                        return false;
                    }
                    SetAnimatorSpeed(1f);
                    SetBowShootSpeed(0f);
                    return false;
                }
                case BowClipMode.AimRelease:
                {
                    float clipLength = Mathf.Max(0.05f, GetBowShootClipLength());
                    float normalized = BowShootHoldNormalized +
                        (Time.time - _bowClipStartTime) * BowShootReleaseSpeed / clipLength;
                    if (normalized >= 1f)
                    {
                        CancelBowClipMode();
                        return false;
                    }
                    SetAnimatorSpeed(1f);
                    return false;
                }
            }
            return false;
        }

        public float RollDuration => GetScaledLength(RollClipName, RollStateSpeed, 0.87f);
        public float LandingDuration => GetScaledLength(LandingClipName, LandingStateSpeed, 0.733f);
        public float FallFlatDuration => GetScaledLength(FallFlatClipName, FallFlatStateSpeed, 1.51f);
        public float GetUpDuration => GetScaledLength(GetUpClipName, GetUpStateSpeed, 1.97f);
        public float HitDuration => GetScaledLength(HitClipName, HitStateSpeed, 0.54f);
        public float JumpDuration => GetScaledLength(JumpClipName, JumpStateSpeed, 0.533f);
        public float FallRecoveryDuration => FallFlatDuration + GetUpDuration;

        private void SetAnimatorSpeed(float value)
        {
            if (_animator != null && !Mathf.Approximately(_animator.speed, value))
                _animator.speed = value;
        }

        private void Update()
        {
            if (_animator == null || rb == null || controller == null) return;

            UpdateAttackLayerWeight();
            UpdateBowArmsLayerWeight();
            UpdateRunWeaponArmWeight();
            UpdateBowWeights();
            UpdateIdleFootFlatWeight();

            Vector3 velocity = rb.linearVelocity;
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            float speed = horizontal.magnitude;
            _lastPlanarSpeed = speed;

            UpdateCrouchWalkCycle(speed);
            UpdateKnifeAttackPose(speed);

            // Параметры (оставлены для просмотра/расширения контроллера)
            _animator.SetFloat(_speedHash, speed, 0.08f, Time.deltaTime);
            Vector3 localVel = transform.InverseTransformDirection(horizontal);
            _animator.SetFloat(_moveXHash, localVel.x, 0.08f, Time.deltaTime);
            _animator.SetFloat(_moveZHash, localVel.z, 0.08f, Time.deltaTime);
            _animator.SetFloat(_verticalVelHash, velocity.y);
            _animator.SetBool(_isGroundedHash, controller.IsGrounded);
            _animator.SetBool(_isCrouchHash, controller.IsCrouching);
            _animator.SetBool(_inCombatHash, combat != null && combat.IsInCombat);
            bool isBlocking = combat != null && combat.IsBlocking;
            _animator.SetBool(_isBlockingHash, isBlocking);
            UpdateBlockMoveLayer(isBlocking, controller.IsGrounded, speed);
            _animator.ResetTrigger(_hitHash);

            if (_lock != AnimLock.None)
                SetAnimatorSpeed(1f);

            if (_lock != AnimLock.Attack && _attackRootMotionActive)
                StopAttackRootMotion(false);

            // Игрок начал двигаться во время посадочной анимации — сразу выходим из лока.
            if (_lock == AnimLock.Landing && controller.MoveInput.sqrMagnitude > 0.01f)
            {
                _lock = AnimLock.None;
                _lockUntil = 0f;
                _currentStateHash = 0;
            }

            // Смерть — терминальное состояние
            if (_lock == AnimLock.Death) return;

            // Во время удара верх тела играет AttackUpper, а ноги продолжают
            // шагать по базовому слою с замедленной скоростью.
            if (_lock == AnimLock.Attack)
            {
                _playingJump = false;
                if (controller.IsSwimming)
                    CrossFade(_swimIdleHash, 0.12f);
                else if (!controller.IsGrounded)
                    CrossFade(_fallHash, 0.12f);
                else
                    ChooseAttackLocomotion(speed);
                return;
            }

            // Одноразовые/блокирующие состояния
            if (_lock != AnimLock.None)
            {
                if (Time.time < _lockUntil) return;

                if (_lock == AnimLock.FallFlat)
                {
                    PlayGetUp();
                    return;
                }

                if (_lock == AnimLock.GetUp)
                    StopVisualRootMotion();

                _lock = AnimLock.None;
                _currentStateHash = 0;
            }

            // Доставание/убирание лука играет на базовом слое; прицеливание/выстрел — только руки на слое BowArms.
            if (UpdateBowClipOverride())
                return;

            // Плавание по поверхности: вертикальная поза, без прыжков/падения.
            if (controller.IsSwimming)
            {
                _playingJump = false;
                SetAnimatorSpeed(1f);
                bool swimmingMoving = speed > 0.15f || controller.MoveInput.sqrMagnitude > 0.04f;
                CrossFade(swimmingMoving ? _swimMoveHash : _swimIdleHash, 0.18f);
                return;
            }

            // Прыжок: короткий грейс, чтобы состояние не перебилось в тот же кадр
            if (_playingJump && Time.time < _jumpGraceUntil)
            {
                CrossFade(_jumpHash, 0.05f);
                return;
            }

            if (!controller.IsGrounded)
            {
                SetAnimatorSpeed(1f);
                if (_playingJump && Time.time < _jumpUntil && velocity.y > -0.5f)
                {
                    CrossFade(_jumpHash, 0.06f);
                }
                else
                {
                    _playingJump = false;
                    CrossFade(_fallHash, 0.12f);
                }
                return;
            }

            _playingJump = false;
            ChooseLocomotion(localVel, speed);
        }

        private void UpdateCrouchWalkCycle(float speed)
        {
            float target = _currentStateHash == _crouchWalkHash && controller.IsGrounded ? 1f : 0f;
            _crouchWalkBlend = Mathf.MoveTowards(
                _crouchWalkBlend,
                target,
                Time.deltaTime / Mathf.Max(0.01f, CrouchWalkBlendDuration));

            if (_crouchWalkBlend > 0.001f && speed > 0.05f)
                _crouchWalkPhase += speed / Mathf.Max(0.2f, CrouchWalkStrideLength) * Mathf.PI * 2f * Time.deltaTime;
        }

        private void UpdateAttackLayerWeight()
        {
            if (_attackLayerIndex < 0 || _animator == null) return;

            float target = _lock == AnimLock.Attack && !_knifeAttackActive ? 1f : 0f;
            if (Mathf.Approximately(_attackLayerWeight, target)) return;

            _attackLayerWeight = Mathf.MoveTowards(
                _attackLayerWeight,
                target,
                Time.deltaTime / Mathf.Max(0.01f, AttackCrossFadeDuration));
            _animator.SetLayerWeight(_attackLayerIndex, _attackLayerWeight);
        }

        private void UpdateBlockMoveLayer(bool isBlocking, bool isGrounded, float speed)
        {
            if (_animator == null || _blockMoveLayerIndex < 0) return;

            // В блоке базовый слой остаётся в Block (щит поднят), а слой BlockMove
            // подменяет только ноги анимацией шага, пока персонаж двигается.
            bool moving = isBlocking && isGrounded && _lock == AnimLock.None && speed > 0.25f;
            float target = moving ? 1f : 0f;
            _blockMoveLayerWeight = Mathf.MoveTowards(_blockMoveLayerWeight, target, Time.deltaTime * 8f);
            _animator.SetLayerWeight(_blockMoveLayerIndex, _blockMoveLayerWeight);
        }

        private void ChooseAttackLocomotion(float speed)
        {
            int target;
            if (controller.IsCrouching)
            {
                target = speed > 0.15f ? _crouchWalkHash : _crouchIdleHash;
            }
            else
            {
                Vector2 input = controller.MoveInput;
                bool hasInput = input.sqrMagnitude > 0.04f;
                if (hasInput)
                {
                    float absX = Mathf.Abs(input.x);
                    float absY = Mathf.Abs(input.y);
                    if (absX > 0.25f && absX >= absY)
                        target = input.x < 0f ? _attackMoveLeftHash : _attackMoveRightHash;
                    else if (input.y < -0.25f)
                        target = _attackMoveBackHash;
                    else
                        target = _attackMoveFwdHash;
                }
                else if (speed > 0.25f)
                {
                    target = _attackMoveFwdHash;
                }
                else
                {
                    target = _combatIdleHash;
                }
            }

            SetAnimatorSpeed(1f);
            CrossFade(target, 0.1f);
        }

        private void ChooseLocomotion(Vector3 localVel, float speed)
        {
            int target;

            if (combat != null && combat.IsBlocking)
            {
                target = _blockHash;
            }
            else if (controller.IsCrouching)
            {
                // Присед важнее боевой стойки: после удара в приседе из боя
                // нельзя переключаться на стоячий CombatIdle/CombatWalk.
                target = speed > 0.2f || controller.MoveInput.sqrMagnitude > 0.04f
                    ? _crouchWalkHash
                    : _crouchIdleHash;
            }
            else if (combat != null && combat.IsInCombat)
            {
                Vector2 input = GetStanceLocalInput(controller.MoveInput);
                bool hasInput = input.sqrMagnitude > 0.04f;

                if (speed > 0.3f || hasInput)
                {
                    float absX = Mathf.Abs(input.x);
                    float absY = Mathf.Abs(input.y);

                    // Быстрое движение вперёд в бою (в т.ч. сразу после атаки) должно
                    // играть бег, а не ускоренный шаг; иначе после удара бег «ломается».
                    if (input.y > 0.25f && absX < 0.75f &&
                        (controller.IsSprinting || speed > 2.5f))
                        target = _runHash;
                    else if (absX > 0.25f && absX >= absY)
                        target = input.x < 0f ? _strafeLeftHash : _strafeRightHash;
                    else if (input.y < -0.25f)
                        target = _combatBackHash;
                    else
                        target = _combatWalkHash;
                }
                else
                {
                    target = _combatIdleHash;
                }
            }
            else if (speed > 0.35f)
            {
                // Обычное перемещение — лёгкий бег; темп анимации подстраивается под фактическую скорость.
                target = _runHash;
            }
            else
            {
                target = _idleHash;
            }

            if (target == _runHash && controller != null)
            {
                float referenceSpeed = controller.SprintSpeed;
                float ratio = referenceSpeed > 0.01f ? speed / referenceSpeed : 1f;
                SetAnimatorSpeed(Mathf.Clamp(ratio, 0.55f, 1.25f));
            }
            else
            {
                SetAnimatorSpeed(1f);
            }

            CrossFade(target, 0.1f);
        }

        private void CrossFade(int stateHash, float fade)
        {
            if (_currentStateHash == stateHash) return;
            _animator.CrossFadeInFixedTime(stateHash, fade, 0, 0f);
            _currentStateHash = stateHash;
        }

        private void ForceCrossFade(int stateHash, float fade)
        {
            _animator.CrossFadeInFixedTime(stateHash, fade, 0, 0f);
            _currentStateHash = stateHash;
        }

        // ==== ПУБЛИЧНОЕ API ДЛЯ КОНТРОЛЛЕРА/БОЯ ====

        public void PlayJump()
        {
            DisableAttackRootMotionIfNeeded();
            StopVisualRootMotion();
            SetAnimatorSpeed(1f);
            _playingJump = true;
            _jumpUntil = Time.time + JumpDuration;
            _jumpGraceUntil = Time.time + 0.12f;
            ForceCrossFade(_jumpHash, 0.05f);
        }

        public void PlayLanding()
        {
            DisableAttackRootMotionIfNeeded();
            StopVisualRootMotion();
            SetAnimatorSpeed(1f);
            _playingJump = false;
            _lock = AnimLock.Landing;
            _lockUntil = Time.time + LandingDuration;
            ForceCrossFade(_landingHash, 0.12f);
        }

        /// <summary>
        /// Досрочно снимает посадочный лок (например, если игрок продолжил бег/спринт).
        /// </summary>
        public void CancelLanding()
        {
            if (_lock != AnimLock.Landing) return;
            _lock = AnimLock.None;
            _lockUntil = 0f;
            _currentStateHash = 0;
        }

        public void PlayFallFlat()
        {
            if (_bowClipMode != BowClipMode.None) CancelBowClipMode();
            DisableAttackRootMotionIfNeeded();
            SetAnimatorSpeed(1f);
            _playingJump = false;
            _lock = AnimLock.FallFlat;
            _lockUntil = Time.time + FallFlatDuration;
            BeginFallFlatVisualRootMotion();
            ForceCrossFade(_fallFlatHash, 0.05f);
        }

        public void PlayGetUp()
        {
            DisableAttackRootMotionIfNeeded();
            SetAnimatorSpeed(1f);
            _lock = AnimLock.GetUp;
            _lockUntil = Time.time + GetUpDuration;
            BeginGetUpVisualRootMotion();
            ForceCrossFade(_getUpHash, GetUpFadeDuration);
        }

        public void PlayHit()
        {
            if (_bowClipMode != BowClipMode.None) CancelBowClipMode();
            DisableAttackRootMotionIfNeeded();
            StopVisualRootMotion();
            SetAnimatorSpeed(1f);
            _lock = AnimLock.Hit;
            _lockUntil = Time.time + HitDuration;
            ForceCrossFade(_hitStateHash, 0.04f);
        }

        public void PlayRoll()
        {
            if (_bowClipMode != BowClipMode.None) CancelBowClipMode();
            DisableAttackRootMotionIfNeeded();
            StopVisualRootMotion();
            SetAnimatorSpeed(1f);
            _lock = AnimLock.Roll;
            _lockUntil = Time.time + RollDuration;
            ForceCrossFade(_rollHash, 0.05f);
        }

        /// <summary>
        /// Сброс анимационного состояния после загрузки сохранения/возрождения:
        /// снимает Death/GetUp/Attack-локи и возвращает персонажа в Idle.
        /// </summary>
        public void ResetAfterRespawn()
        {
            _lock = AnimLock.None;
            _lockUntil = 0f;
            _currentStateHash = 0;
            _playingJump = false;
            _attackRootMotionActive = false;
            _rootMotionResumeTime = 0f;
            _pendingRootPosition = Vector3.zero;
            _attackVisualYaw = 0f;
            _appliedAttackYaw = 0f;
            _attackYawBlendFrom = 0f;
            _attackYawBlendDuration = 0f;
            _attackYawResumeTime = 0f;
            _visualRootMotionActive = false;
            _getUpVisualTransition = false;
            _visualRootOffsetY = 0f;
            _appliedVisualOffsetY = 0f;
            _crouchWalkBlend = 0f;
            _crouchWalkPhase = 0f;
            _crouchUprightWeight = 0f;
            _locomotionGroundOffset = 0f;
            _blockMoveLayerWeight = 0f;
            _attackLayerWeight = 0f;
            _bowArmsLayerWeight = 0f;
            _runWeaponArmWeight = 0f;
            _bowHoldWeight = 0f;
            _bowAimWeight = 0f;
            _bowAimYaw = 0f;
            _bowAimPitch = 0f;
            _bowAimYawVelocity = 0f;
            _bowAimPitchVelocity = 0f;
            _bowBodyExtraYaw = 0f;
            _lastPlanarSpeed = 0f;
            ResetBowFootPlanting();
            ResetBowClipModeState();
            if (_animator != null) _animator.SetFloat(_bowShootSpeedHash, 1f);
            _weaponBladeLocal = Vector3.zero;
            _idleFootFlatWeight = 0f;
            _weaponActionActive = false;
            _weaponActionDuration = 0f;
            _knifeAttackActive = false;
            _knifeAttackMoving = false;
            _knifeAttackBodyOffset = 0f;

            transform.localPosition = _baseLocalPosition;
            transform.localRotation = _baseLocalRotation;
            SetAnimatorSpeed(1f);
            RefreshApplyRootMotion();

            if (_animator != null)
            {
                if (_blockMoveLayerIndex >= 0)
                    _animator.SetLayerWeight(_blockMoveLayerIndex, 0f);
                if (_attackLayerIndex >= 0)
                    _animator.SetLayerWeight(_attackLayerIndex, 0f);
                if (_bowArmsLayerIndex >= 0)
                    _animator.SetLayerWeight(_bowArmsLayerIndex, 0f);
                _animator.SetBool(_isBlockingHash, false);
                _animator.SetFloat(_speedHash, 0f);
                ForceCrossFade(_idleHash, 0f);
            }
        }

        public void PlayDeath()
        {
            if (_bowClipMode != BowClipMode.None) CancelBowClipMode();
            DisableAttackRootMotionIfNeeded();
            StopVisualRootMotion();
            SetAnimatorSpeed(1f);
            _playingJump = false;
            _lock = AnimLock.Death;
            _lockUntil = float.PositiveInfinity;
            // Смерть падает с root motion (опускание таза/корпуса на землю);
            // без него тело зависает над поверхностью.
            BeginFallFlatVisualRootMotion();
            ForceCrossFade(_deathHash, 0.08f);
        }

        public void PlayAttack(int comboIndex)
        {
            if (_bowClipMode != BowClipMode.None) CancelBowClipMode();
            SetAnimatorSpeed(1f);
            int idx = Mathf.Clamp(comboIndex, 0, _attackHashes.Length - 1);
            _lock = AnimLock.Attack;
            _lockUntil = float.PositiveInfinity;

            // Удар остаётся на месте: корпус и ноги не укатывает рут-моушном,
            // а верхняя часть тела проигрывает анимацию замаха на отдельном слое.
            StopAttackRootMotion(false);
            _attackYawBlendFrom = 0f;
            _attackVisualYaw = 0f;
            _attackYawBlendDuration = 0f;
            _attackYawResumeTime = float.PositiveInfinity;

            if (IsKnifeAttack())
            {
                // Нож: чистый выпад правой рукой и баланс левой, без PunchRight
                // и без лишних движений второй рукой из клипа.
                _knifeAttackActive = true;
                _knifeAttackStartTime = Time.time;
                GetPlayerAxes(out _knifeAttackForward, out _knifeAttackRight);
                _knifeAttackMoving = controller != null && controller.MoveInput.sqrMagnitude > 0.04f;
                if (!_knifeAttackMoving && rb != null)
                {
                    Vector3 planar = rb.linearVelocity;
                    planar.y = 0f;
                    _knifeAttackMoving = planar.sqrMagnitude > 0.1225f;
                }
                _knifeAttackBodyOffset = 0f;
                return;
            }

            _knifeAttackActive = false;
            int attackStateHash = _attackHashes[idx];

            if (_attackLayerIndex >= 0)
            {
                _animator.CrossFadeInFixedTime(attackStateHash, AttackCrossFadeDuration, _attackLayerIndex, 0f);
            }
            else
            {
                ForceCrossFade(attackStateHash, AttackCrossFadeDuration);
            }
        }

        public void StopAttack()
        {
            _knifeAttackActive = false;
            _knifeAttackMoving = false;
            _knifeAttackBodyOffset = 0f;
            if (_lock == AnimLock.Attack)
            {
                _lock = AnimLock.None;
                _lockUntil = 0f;
                // Базовый слой не сбрасываем и не перезапускаем: после удара
                // локомоция продолжается с того же места без дёрганья ног.
                StopAttackRootMotion(false);
            }
            else
            {
                StopAttackRootMotion(false);
            }
        }

        // Совместимость со старыми вызовами
        public void PlayAttackAnimation()
        {
            PlayAttack(0);
        }

        public void PlayHitAnimation()
        {
            PlayHit();
        }
    }
}
