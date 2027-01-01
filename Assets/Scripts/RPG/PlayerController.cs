using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private PlayerStats stats;
        [SerializeField] private PlayerStamina stamina;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private CombatState combatState;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private Transform groundCheckPoint;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerAnimator playerAnimator;

        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 3f;
        [Tooltip("Скорость обычного перемещения вне боя (лёгкий бег без Shift)")]
        [SerializeField] private float jogSpeed = 4.2f;
        [Tooltip("Скорость быстрого бега при зажатом Shift")]
        [SerializeField] private float runSpeed = 6f;
        [SerializeField] private float crouchSpeed = 1.5f;
        [Tooltip("Скорость шага во время удара (лёгкое скольжение вместо полной остановки)")]
        [SerializeField] private float attackMoveSpeed = 1.35f;
        [SerializeField] private float acceleration = 15f;
        [SerializeField] private float rotationSpeed = 12f;

        [Tooltip("Насколько процентов растет скорость за 1 единицу характеристик (Speed, Acrobatics)")]
        [SerializeField] private float speedBonusPerPoint = 0.025f;

        [Header("Jump & Roll Settings")]
        [SerializeField] private float baseJumpForce = 7f;
        [Tooltip("Начальная скорость переката")]
        [SerializeField] private float baseDodgeForce = 10f;
        [SerializeField] private float staminaCostPerSecondSprint = 10f;
        [SerializeField] private float staminaCostDodge = 20f;

        [Tooltip("Множитель прыжка/переката за 1 единицу Акробатики (0.01 = 1%)")]
        [SerializeField] private float acrobaticsBonusPerPoint = 0.01f;

        [Header("Roll Settings")]
        [SerializeField] private float rollDuration = 0.85f;
        [Tooltip("Окно неуязвимости (i-frames) в начале переката")]
        [SerializeField] private float rollInvulnerabilityDuration = 0.45f;
        [Tooltip("Задержка перед следующим перекатом после окончания предыдущего")]
        [SerializeField] private float rollCooldown = 0.4f;
        [Tooltip("Множитель скорости в конце переката")]
        [SerializeField] private float rollEndSpeedMultiplier = 0.25f;
        [Tooltip("Максимальный интервал между двумя нажатиями направления для переката")]
        [SerializeField] private float doubleTapWindow = 0.28f;
        [Tooltip("Множитель скорости движения во время блока")]
        [SerializeField] private float blockMoveSpeedMultiplier = 0.6f;

        [Header("Hit / Stun Settings")]
        [Tooltip("Длительность стана при получении урона (анимация Hit)")]
        [SerializeField] private float hitStunDuration = 0.45f;

        [Header("Fall Damage Settings")]
        [SerializeField] private float baseSafeFallHeight = 2f;
        [Tooltip("Насколько метров повышается безопасная высота за 1 единицу Акробатики")]
        [SerializeField] private float acrobaticsFallResistance = 0.1f;
        [SerializeField] private float damagePerMeter = 10f;

        [Header("Crouch Settings")]
        [SerializeField] private float standHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.0f;

        [Header("Landing Settings")]
        [Tooltip("Сколько секунд игрок не может двигаться после обычного приземления")]
        [SerializeField] private float landingLockDuration = 0.5f;

        [Header("Swimming Settings")]
        [Tooltip("Доля от скорости лёгкого бега при плавании по поверхности")]
        [SerializeField] private float swimSpeedFactor = 0.5f;
        [Tooltip("Глубина столба воды (от поверхности до дна), после которой персонаж переходит в плавание — выше груди")]
        [SerializeField] private float swimEnterDepth = 1.30f;
        [Tooltip("Глубина выхода из плавания (гистерезис, чтобы не дёргаться на границе)")]
        [SerializeField] private float swimExitDepth = 1.20f;
        [Tooltip("Насколько корень персонажа ниже поверхности воды в покое (Treading Water): вода выше подмышек")]
        [SerializeField] private float swimIdleRootDepth = 1.48f;
        [Tooltip("Насколько корень персонажа ниже поверхности воды при движении (Swimming): две трети тела в воде")]
        [SerializeField] private float swimMoveRootDepth = 0.72f;
        [Tooltip("Скорость перехода глубины погружения между покоем и плаванием")]
        [SerializeField] private float swimDepthTransitionSpeed = 1.5f;
        [Tooltip("Жёсткость возврата к поверхности воды")]
        [SerializeField] private float swimBuoyancyStiffness = 6f;
        [Tooltip("Скорость гашения вертикальной скорости в воде")]
        [SerializeField] private float swimBuoyancyDamping = 10f;
        [Tooltip("Предельная вертикальная скорость плавания")]
        [SerializeField] private float swimMaxVerticalSpeed = 2.2f;
        [Tooltip("Глубина воды, начиная с которой в воде отключается спринт (по грудь)")]
        [SerializeField] private float sprintBlockWaterDepth = 1.10f;

        public bool IsLanding { get; private set; }
        public bool IsGrounded => _isGrounded;
        public bool IsSwimming { get; private set; }
        public bool IsInWater { get; private set; }
        public bool IsGroundedOrSwimming => _isGrounded || IsSwimming;
        public bool IsSprintBlockedByWater => IsSwimming ||
            (IsInWater && _waterColumnDepth >= sprintBlockWaterDepth);
        public bool IsCrouching => _isCrouching;
        public bool IsRolling => _isRolling;
        public bool IsRollInvulnerable => _isRolling && _rollElapsed <= rollInvulnerabilityDuration;
        public bool IsStunned => _isStunned;
        public bool IsSprinting { get; private set; }
        public float JogSpeed => jogSpeed;
        public float SprintSpeed => runSpeed;
        public bool IsRecovering => _isRecovering;
        public bool IsDead => health != null && health.IsDead;
        public bool IsBlocking => playerCombat != null && playerCombat.IsBlocking;
        public Vector2 MoveInput => _moveInput;

        private Rigidbody _rb;
        private PlayerControls _controls;
        private Vector2 _moveInput;
        private bool _isSprintHeld;
        private bool _isCrouching;
        private bool _isGrounded;
        private bool _isStunned;
        private bool _isRecovering;

        private CapsuleCollider _capsule;
        private float _lastGroundedY;
        private float _fallStartY;
        private bool _fallInProgress;
        private bool _wasGroundedLastFrame;
        private Vector3 _lastTeleportCheckPosition;
        private const float TeleportResetDistance = 4f;

        private float _speedStatMultiplier = 1f;
        private float _acrobaticsValue = 0f;

        // Вода / плавание
        private float _waterSurfaceY;
        private float _waterColumnDepth;
        private float _waterLandingGraceUntil;
        private float _swimFloatDepth;

        // Перекат
        private bool _isRolling;
        private float _rollElapsed;
        private float _rollSpeed;
        private float _rollCooldownUntil;
        private Vector3 _rollDirection;
        private readonly float[] _lastTapTime = { -999f, -999f, -999f, -999f };
        private int _lastInputDirection = -1;

        private bool _directionHeld;
        private bool _hotbarBound;
        private bool _processingFallLanding;
        private Coroutine _landingRoutine;
        private Coroutine _recoveryRoutine;
        private Coroutine _stunCoroutine;
        private bool GameplayBlocked => ModalManager.Instance != null && ModalManager.Instance.BlocksGameplayInput;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _capsule = GetComponent<CapsuleCollider>();
            _controls = new PlayerControls();

            if (stats == null) stats = FindFirstObjectByType<PlayerStats>();
            if (stamina == null) stamina = FindFirstObjectByType<PlayerStamina>();
            if (health == null) health = FindFirstObjectByType<PlayerHealth>();
            if (playerCombat == null) playerCombat = GetComponent<PlayerCombat>();
            if (playerCombat == null) playerCombat = FindFirstObjectByType<PlayerCombat>();
            if (combatState == null) combatState = FindFirstObjectByType<CombatState>();
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
            if (playerAnimator == null) playerAnimator = FindFirstObjectByType<PlayerAnimator>();
        }

        // ==========================================
        // ХОТБАР
        // ==========================================

        private void HandleSlot1(InputAction.CallbackContext ctx) => UseHotbar(0);
        private void HandleSlot2(InputAction.CallbackContext ctx) => UseHotbar(1);
        private void HandleSlot3(InputAction.CallbackContext ctx) => UseHotbar(2);
        private void HandleSlot4(InputAction.CallbackContext ctx) => UseHotbar(3);
        private void HandleSlot5(InputAction.CallbackContext ctx) => UseHotbar(4);
        private void HandleSlot6(InputAction.CallbackContext ctx) => UseHotbar(5);
        private void HandleSlot7(InputAction.CallbackContext ctx) => UseHotbar(6);
        private void HandleSlot8(InputAction.CallbackContext ctx) => UseHotbar(7);

        private void HandleGamepadDirectionPerformed(InputAction.CallbackContext context)
        {
            if (_directionHeld) return;
            _directionHeld = true;
            if (context.control.device is not Gamepad pad) return;
            Vector2 value = context.ReadValue<Vector2>();
            int direction = Mathf.Abs(value.x) > Mathf.Abs(value.y) ? (value.x > 0 ? 1 : 3) : (value.y > 0 ? 0 : 2);
            UseHotbar(direction + (pad.leftShoulder.isPressed ? 4 : 0));
        }

        private void HandleGamepadDirectionReleased(InputAction.CallbackContext _) => _directionHeld = false;

        private void UseHotbar(int index)
        {
            if (inventory == null) return;

            // В открытом инвентаре цифра назначает предмет из-под курсора
            // на слот быстрого доступа. Это должно работать и на паузе
            // (когда PlayerController выключен модальным окном).
            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
            {
                var hovered = InventorySlotUI.CurrentlyHoveredSlot;
                if (hovered == null || hovered.Slot == null || hovered.Slot.Item == null)
                    return;

                if (!inventory.CanPlaceInHotbar(hovered.Slot.Item))
                {
                    if (ModalManager.Instance != null)
                        ModalManager.Instance.ShowToast(
                            $"{hovered.Slot.Item.ItemName} нельзя положить в хотбар", ToastKind.Warning);
                    else
                        Debug.LogWarning("[Hotbar] Этот предмет нельзя назначить на быструю клавишу!");
                    return;
                }

                inventory.SetQuickSlot(index, hovered.Slot);
                if (ModalManager.Instance != null)
                    ModalManager.Instance.ShowToast($"{hovered.Slot.Item.ItemName} → слот {index + 1}");
                Debug.Log($"[Hotbar] Предмет назначен на кнопку {index + 1}");
                return;
            }

            if (GameplayBlocked) return;

            if (Time.timeScale > 0f)
            {
                inventory.UseQuickSlot(index);
            }
        }

        private void OnEnable()
        {
            _controls.Player.Enable();
            _controls.Player.Crouch.performed += HandleCrouchPerformed;
            _controls.Player.JumpOrDodge.performed += HandleJumpOrDodgePerformed;

            // Хотбар должен работать и при открытом инвентаре: модальные окна
            // выключают компонент PlayerController, но цифры 1–8 нужны для
            // назначения предметов на слоты, поэтому его InputAction остаётся
            // включённым до уничтожения объекта.
            if (!_hotbarBound)
            {
                _directionHeld = Gamepad.current != null && Gamepad.current.dpad.IsActuated();
                _controls.Hotbar.GamepadDirection.performed += HandleGamepadDirectionPerformed;
                _controls.Hotbar.GamepadDirection.canceled += HandleGamepadDirectionReleased;
                _controls.Hotbar.Slot1.performed += HandleSlot1;
                _controls.Hotbar.Slot2.performed += HandleSlot2;
                _controls.Hotbar.Slot3.performed += HandleSlot3;
                _controls.Hotbar.Slot4.performed += HandleSlot4;
                _controls.Hotbar.Slot5.performed += HandleSlot5;
                _controls.Hotbar.Slot6.performed += HandleSlot6;
                _controls.Hotbar.Slot7.performed += HandleSlot7;
                _controls.Hotbar.Slot8.performed += HandleSlot8;
                _hotbarBound = true;
            }
            _controls.Hotbar.Enable();
        }

        private void HandleCrouchPerformed(InputAction.CallbackContext _) { if (!GameplayBlocked) ToggleCrouch(); }
        private void HandleJumpOrDodgePerformed(InputAction.CallbackContext _) { if (!GameplayBlocked) HandleJumpOrDodge(); }

        private void OnDisable()
        {
            if (_controls != null)
            {
                _controls.Player.Crouch.performed -= HandleCrouchPerformed;
                _controls.Player.JumpOrDodge.performed -= HandleJumpOrDodgePerformed;
                _controls.Player.Disable();
            }

            _moveInput = Vector2.zero;
            _isSprintHeld = false;
            _isRolling = false;
            IsSprinting = false;
            if (_rb != null && !_rb.isKinematic)
                _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
        }

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;

            CheckGround();
            _lastGroundedY = transform.position.y;
            _fallStartY = _lastGroundedY;
            _fallInProgress = false;
            _wasGroundedLastFrame = _isGrounded;
            _lastTeleportCheckPosition = transform.position;

            if (health != null)
            {
                health.OnDamaged += HandleDamageStun;
                health.OnDeath += HandleDeath;
            }
            if (stats != null)
            {
                stats.OnStatsChanged += RefreshStatCache;
                RefreshStatCache();
            }
        }

        private void RefreshStatCache()
        {
            if (stats == null) return;
            _speedStatMultiplier = 1f + stats.GetStat(StatType.Speed) * speedBonusPerPoint;
            _acrobaticsValue = stats.GetStat(StatType.Acrobatics);
        }

        private void Update()
        {
            if (_controls != null)
            {
                _moveInput = _controls.Player.Move.ReadValue<Vector2>();
                _isSprintHeld = _controls.Player.Sprint.IsPressed();
            }

            UpdateWaterState();
            CheckGround();
            HandleFallTracking();
            HandleDoubleTapRoll();

            // Если игрок уже держит направление (ходьбу/спринт) во время посадочного лока —
            // снимаем лок сразу, чтобы не терять скорость и не ждать конца анимации приземления.
            if (IsLanding && _isGrounded && _moveInput.sqrMagnitude > 0.01f)
                CancelLandingLock();
        }

        private void FixedUpdate()
        {
            if (_isRolling)
            {
                _rollElapsed += Time.fixedDeltaTime;
                if (_rollElapsed >= rollDuration)
                {
                    _isRolling = false;
                    _rollCooldownUntil = Time.time + rollCooldown;
                }
            }

            UpdateSwimFloatDepth();
            HandleMovement();
            HandleRotation();
            HandleSprintStamina();
        }

        private void UpdateSwimFloatDepth()
        {
            if (!IsSwimming)
            {
                _swimFloatDepth = swimIdleRootDepth;
                return;
            }

            Vector3 velocity = _rb.linearVelocity;
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            bool moving = _moveInput.sqrMagnitude > 0.04f || horizontal.sqrMagnitude > 0.09f;
            float targetDepth = moving ? swimMoveRootDepth : swimIdleRootDepth;
            _swimFloatDepth = Mathf.MoveTowards(
                _swimFloatDepth,
                targetDepth,
                Mathf.Max(0.01f, swimDepthTransitionSpeed) * Time.fixedDeltaTime);
        }

        // ==========================================
        // ПЕРЕКАТ
        // ==========================================

        private void UpdateWaterState()
        {
            bool hasSample = WorldMovementModifier.TryGetWaterSample(transform.position, out WorldMovementModifier.WaterSample sample);
            _waterSurfaceY = hasSample ? sample.SurfaceY : float.NegativeInfinity;
            _waterColumnDepth = hasSample ? sample.Depth : 0f;
            IsInWater = hasSample && transform.position.y < sample.SurfaceY - 0.02f;

            bool canSwim = false;
            if (hasSample && !IsDead)
            {
                float threshold = IsSwimming ? swimExitDepth : swimEnterDepth;
                bool deepEnough = sample.Depth > threshold;
                float feetDepth = sample.SurfaceY - transform.position.y;
                // Входим в воду при касании поверхности (или если уже плывём), но не с моста высоко над водой.
                bool atSurface = IsSwimming || feetDepth >= -0.15f;
                canSwim = deepEnough && atSurface;
            }

            if (canSwim != IsSwimming)
            {
                IsSwimming = canSwim;
                if (_rb != null)
                    _rb.useGravity = !IsSwimming;

                if (IsSwimming)
                {
                    if (_isCrouching) SetCrouchState(false);
                    if (IsLanding) CancelLandingLock();
                    _isRolling = false;
                    IsSprinting = false;
                    _swimFloatDepth = swimIdleRootDepth;
                    _fallInProgress = false;
                    _wasGroundedLastFrame = _isGrounded;
                    _lastGroundedY = transform.position.y;
                    _fallStartY = transform.position.y;
                }
                else
                {
                    // Выход на мель: не запускаем анимацию/урон приземления из-за плавного опускания на дно.
                    _waterLandingGraceUntil = Time.time + 0.6f;
                    _fallInProgress = false;
                    _wasGroundedLastFrame = true;
                    _lastGroundedY = transform.position.y;
                    _fallStartY = transform.position.y;
                }
            }
        }

        private void HandleDoubleTapRoll()
        {
            if (_isRolling || IsDead || !_isGrounded || IsSwimming || IsLanding || _isRecovering || _isStunned ||
                GameplayBlocked || Time.timeScale == 0f || Time.time < _rollCooldownUntil ||
                (playerCombat != null && playerCombat.IsAttacking))
            {
                if (_moveInput.sqrMagnitude < 0.25f) _lastInputDirection = -1;
                return;
            }

            if (_moveInput.magnitude < 0.5f)
            {
                _lastInputDirection = -1;
                return;
            }

            int direction = GetDominantInputDirection(_moveInput);
            if (direction < 0)
            {
                _lastInputDirection = -1;
                return;
            }

            if (direction != _lastInputDirection)
            {
                if (Time.time - _lastTapTime[direction] <= doubleTapWindow)
                {
                    _lastTapTime[direction] = -999f;
                    _lastInputDirection = direction;
                    TryStartRoll(GetCameraRelativeDirection(_moveInput));
                }
                else
                {
                    _lastTapTime[direction] = Time.time;
                    _lastInputDirection = direction;
                }
            }
        }

        private static int GetDominantInputDirection(Vector2 input)
        {
            if (Mathf.Abs(input.x) > Mathf.Abs(input.y))
                return input.x > 0f ? 1 : 3; // вправо / влево
            if (Mathf.Abs(input.y) > 0.01f)
                return input.y > 0f ? 0 : 2; // вперёд / назад
            return -1;
        }

        private Vector3 GetCameraRelativeDirection(Vector2 input)
        {
            Vector3 camForward = cameraTransform ? cameraTransform.forward : Vector3.forward;
            Vector3 camRight = cameraTransform ? cameraTransform.right : Vector3.right;
            camForward.y = 0f; camRight.y = 0f;
            camForward.Normalize(); camRight.Normalize();

            Vector3 dir = camForward * input.y + camRight * input.x;
            if (dir.sqrMagnitude < 0.01f) return transform.forward;
            return dir.normalized;
        }

        private void TryStartRoll(Vector3 direction)
        {
            if (IsDead || _isRolling) return;
            if (stamina != null && !stamina.TryConsume(staminaCostDodge)) return;

            float acroMult = 1f + (_acrobaticsValue * acrobaticsBonusPerPoint);
            _rollDirection = direction;
            _rollDirection.y = 0f;
            if (_rollDirection.sqrMagnitude < 0.01f) _rollDirection = transform.forward;
            _rollDirection.Normalize();

            _rollSpeed = baseDodgeForce * acroMult;
            _rollElapsed = 0f;
            _isRolling = true;
            IsSprinting = false;

            // Перекат отменяет блок (IsBlocking вычисляется в PlayerCombat и станет false из-за IsRolling)
            _rb.MoveRotation(Quaternion.LookRotation(_rollDirection, Vector3.up));
            if (playerAnimator != null) playerAnimator.PlayRoll();
            Debug.Log("[Roll] Перекат.");
        }

        // ==========================================
        // ДВИЖЕНИЕ
        // ==========================================

        private void HandleMovement()
        {
            if (IsDead)
            {
                IsSprinting = false;
                _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
                return;
            }

            if (_isRolling)
            {
                IsSprinting = false;
                float t = rollDuration > 0.001f ? Mathf.Clamp01(_rollElapsed / rollDuration) : 1f;
                float currentSpeed = Mathf.Lerp(_rollSpeed, _rollSpeed * rollEndSpeedMultiplier, t);
                _rb.linearVelocity = new Vector3(_rollDirection.x * currentSpeed, _rb.linearVelocity.y, _rollDirection.z * currentSpeed);
                return;
            }

            if (IsLanding && _isGrounded && _moveInput.sqrMagnitude > 0.01f)
                CancelLandingLock();

            bool attacking = playerCombat != null && playerCombat.IsAttacking;
            if (attacking && playerAnimator != null && playerAnimator.IsAttackRootMotionActive &&
                !IsLanding && !_isRecovering && !_isStunned)
            {
                // Во время атаки горизонтальное перемещение двигает root motion в PlayerAnimator.
                IsSprinting = false;
                return;
            }

            if (IsLanding || _isRecovering || _isStunned)
            {
                IsSprinting = false;
                _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
                return;
            }

            Vector3 camForward = cameraTransform ? cameraTransform.forward : Vector3.forward;
            Vector3 camRight = cameraTransform ? cameraTransform.right : Vector3.right;
            camForward.y = 0f; camRight.y = 0f;
            camForward.Normalize(); camRight.Normalize();

            Vector3 desiredDir = camForward * _moveInput.y + camRight * _moveInput.x;
            if (desiredDir.sqrMagnitude > 1f) desiredDir.Normalize();

            bool isBlocking = playerCombat != null && playerCombat.IsBlocking;
            bool isBowAiming = playerCombat != null && playerCombat.IsBowAiming;
            bool waterBlocksSprint = IsSprintBlockedByWater;
            bool sprinting = !attacking && desiredDir.sqrMagnitude > 0.01f && _isSprintHeld &&
                             !isBlocking && !isBowAiming && !IsSwimming && !waterBlocksSprint &&
                             stamina != null && stamina.CanSprint;

            if (sprinting && _isCrouching) ToggleCrouch();

            float targetSpeed = 0f;
            if (desiredDir.sqrMagnitude > 0.01f)
            {
                if (IsSwimming)
                {
                    // Плавание по поверхности: ровно jogSpeed * 0.5 * модификатор Speed,
                    // без дополнительного глубинного/водного множителя.
                    targetSpeed = jogSpeed * swimSpeedFactor * _speedStatMultiplier;
                }
                else
                {
                    bool inCombat = combatState != null && combatState.IsInCombat;
                    if (attacking) targetSpeed = attackMoveSpeed;
                    else if (sprinting) targetSpeed = runSpeed;
                    else if (_isCrouching) targetSpeed = crouchSpeed;
                    else if (isBlocking || inCombat) targetSpeed = walkSpeed;
                    else targetSpeed = jogSpeed;

                    if (isBlocking || isBowAiming) targetSpeed *= blockMoveSpeedMultiplier;
                    targetSpeed *= _speedStatMultiplier;
                    if (_isGrounded)
                    {
                        Vector3 movementPos = transform.position;
                        targetSpeed *= MudFootprintSystem.GetSpeedMultiplier(movementPos);
                        targetSpeed *= WorldMovementModifier.GetWaterSpeedMultiplier(movementPos);
                    }
                }
            }

            IsSprinting = sprinting;

            Vector3 targetVelocity = desiredDir * targetSpeed;
            Vector3 currentVel = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
            Vector3 newVel = Vector3.Lerp(currentVel, targetVelocity, acceleration * Time.fixedDeltaTime);
            float verticalVelocity = _rb.linearVelocity.y;
            if (IsSwimming)
            {
                float targetY = _waterSurfaceY - _swimFloatDepth;
                float error = targetY - _rb.position.y;
                float desiredVertical = Mathf.Clamp(
                    error * swimBuoyancyStiffness,
                    -swimMaxVerticalSpeed,
                    swimMaxVerticalSpeed);
                float k = 1f - Mathf.Exp(-Mathf.Max(0.01f, swimBuoyancyDamping) * Time.fixedDeltaTime);
                verticalVelocity = Mathf.Lerp(verticalVelocity, desiredVertical, k);
            }
            _rb.linearVelocity = new Vector3(newVel.x, verticalVelocity, newVel.z);
        }

        private void HandleRotation()
        {
            if (IsDead || _isRolling) return;

            // Стоячий выпад ножом не разворачиваем вслед за камерой, чтобы
            // направление удара и шага не менялось. На ходу — как с мечом.
            if (playerCombat != null && playerCombat.IsKnifeAttacking &&
                _moveInput.sqrMagnitude <= 0.04f) return;

            // При прицеливании/выстреле из лука корпус и ноги разворачиваются строго
            // в сторону точки прицела (куда смотрит игрок) и остаются в этом направлении.
            bool bowAimDirection = playerCombat != null &&
                (playerCombat.IsBowAiming || (playerAnimator != null && playerAnimator.IsBowAimClipActive));
            if (bowAimDirection)
            {
                Vector3 aimPoint = playerCombat.ResolveAimPoint();
                Vector3 aimDir = aimPoint - _rb.position;
                aimDir.y = 0f;
                if (aimDir.sqrMagnitude > 0.01f)
                {
                    Quaternion aimRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);
                    _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, aimRot, rotationSpeed * Time.fixedDeltaTime));
                }
                return;
            }

            if (combatState != null && combatState.IsInCombat)
            {
                // В бою персонаж смотрит по направлению камеры, а движение остаётся
                // камера-относительным: W — вперёд, S — назад (CombatBack), A/D — стрейф.
                // Фиксированная точка на земле раньше заставляла игрока разворачиваться,
                // когда он проходил мимо неё во время ходьбы.
                Vector3 targetDir = cameraTransform ? cameraTransform.forward : Vector3.forward;
                targetDir.y = 0f;

                if (targetDir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(targetDir.normalized, Vector3.up);
                    _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, targetRot, rotationSpeed * Time.fixedDeltaTime));
                }
                return;
            }

            if (playerCombat != null && playerCombat.IsAttacking &&
                playerAnimator != null && playerAnimator.IsAttackRootMotionActive)
                return;

            Vector3 horizontalVel = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
            if (horizontalVel.sqrMagnitude < 0.05f) return;

            Quaternion targetRotNormal = Quaternion.LookRotation(horizontalVel.normalized, Vector3.up);
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, targetRotNormal, rotationSpeed * Time.fixedDeltaTime));
        }

        private void HandleSprintStamina()
        {
            if (stamina == null) return;
            bool isMoving = _moveInput.sqrMagnitude > 0.01f;
            if (IsSprinting && isMoving && !_isCrouching && _isGrounded)
            {
                stamina.TryConsume(staminaCostPerSecondSprint * Time.fixedDeltaTime);
            }
        }

        // ==========================================
        // ПРЫЖОК
        // ==========================================

        private void HandleJumpOrDodge()
        {
            if (IsDead || _isCrouching || IsSwimming) return;
            if ((playerCombat != null && playerCombat.IsAttacking) || IsLanding || _isRecovering ||
                _isStunned || _isRolling) return;
            if (!_isGrounded) return;

            float acroMult = 1f + (_acrobaticsValue * acrobaticsBonusPerPoint);
            _rb.AddForce(Vector3.up * baseJumpForce * acroMult, ForceMode.VelocityChange);
            if (playerAnimator != null) playerAnimator.PlayJump();
            Debug.Log("[Jump] Прыжок.");
        }

        // ==========================================
        // ФИЗИКА И ПАДЕНИЕ
        // ==========================================

        private void CheckGround()
        {
            if (groundCheckPoint == null)
            {
                _isGrounded = false;
                return;
            }
            _isGrounded = Physics.CheckSphere(groundCheckPoint.position, 0.2f, groundLayer, QueryTriggerInteraction.Ignore);
        }

        private void HandleFallTracking()
        {
            Vector3 currentPosition = transform.position;
            float currentY = currentPosition.y;

            float dx = currentPosition.x - _lastTeleportCheckPosition.x;
            float dz = currentPosition.z - _lastTeleportCheckPosition.z;
            bool horizontalTeleport = dx * dx + dz * dz > TeleportResetDistance * TeleportResetDistance;
            bool verticalTeleport = Mathf.Abs(currentY - _lastTeleportCheckPosition.y) > 8f;
            if (horizontalTeleport || verticalTeleport)
            {
                _lastTeleportCheckPosition = currentPosition;
                _lastGroundedY = currentY;
                _fallStartY = currentY;
                _fallInProgress = false;
                _wasGroundedLastFrame = _isGrounded;
                return;
            }
            _lastTeleportCheckPosition = currentPosition;

            // В плавании и сразу после выхода на мель не копим падение и не запускаем landing.
            if (IsSwimming || Time.time < _waterLandingGraceUntil)
            {
                _fallInProgress = false;
                _wasGroundedLastFrame = _isGrounded;
                _lastGroundedY = currentY;
                _fallStartY = currentY;
                return;
            }

            if (_isGrounded)
            {
                if (!_wasGroundedLastFrame && !IsDead)
                {
                    float fallDistance = _fallInProgress ? _fallStartY - currentY : 0f;
                    _fallInProgress = false;
                    HandleLanding(fallDistance);
                }

                _lastGroundedY = currentY;
                _fallStartY = currentY;
                _wasGroundedLastFrame = true;
                return;
            }

            if (_wasGroundedLastFrame)
            {
                _fallStartY = _lastGroundedY;
                _fallInProgress = true;
            }
            else if (!_fallInProgress)
            {
                _fallStartY = _lastGroundedY;
                _fallInProgress = true;
            }
            _wasGroundedLastFrame = false;
        }

        private float CalculateFallDamage(float fallDistance)
        {
            if (fallDistance <= 0f) return 0f;
            float currentSafeHeight = baseSafeFallHeight + (_acrobaticsValue * acrobaticsFallResistance);
            if (fallDistance <= currentSafeHeight) return 0f;
            return (fallDistance - currentSafeHeight) * damagePerMeter;
        }

        private void HandleLanding(float fallDistance)
        {
            float damage = CalculateFallDamage(fallDistance);

            if (damage > 0f && health != null)
            {
                _processingFallLanding = true;
                float healthBefore = health.CurrentHealth;
                health.TakeDamage(damage, ignoreArmor: true);
                _processingFallLanding = false;

                bool damaged = health.CurrentHealth < healthBefore - 0.001f;
                Debug.Log($"[Fall] Падение с {fallDistance:F1}м. Урон: {damage:F1}, применён: {damaged}");

                if (health.IsDead)
                    return; // Death обработается через OnDeath

                if (damaged)
                {
                    IsLanding = false;
                    if (_landingRoutine != null)
                    {
                        StopCoroutine(_landingRoutine);
                        _landingRoutine = null;
                    }
                    StartFallRecovery();
                    return;
                }
            }

            // Если в момент касания земли игрок держит направление/спринт —
            // не включаем посадочный лок и не гасим горизонтальную скорость:
            // продолжаем бежать/спринтевать в ту же сторону без задержки.
            if (_moveInput.sqrMagnitude > 0.01f)
            {
                CancelLandingLock();
                return;
            }

            // Перекат и атака не должны прерываться анимацией приземления.
            if (_isRolling || (playerCombat != null && playerCombat.IsAttacking))
                return;

            // Обычное приземление
            if (playerAnimator != null) playerAnimator.PlayLanding();
            if (_landingRoutine != null) StopCoroutine(_landingRoutine);
            _landingRoutine = StartCoroutine(LandingRoutine());
        }

        private void CancelLandingLock()
        {
            IsLanding = false;
            if (_landingRoutine != null)
            {
                StopCoroutine(_landingRoutine);
                _landingRoutine = null;
            }
            if (playerAnimator != null)
                playerAnimator.CancelLanding();
        }

        private System.Collections.IEnumerator LandingRoutine()
        {
            IsLanding = true;
            float lockDuration = landingLockDuration;
            if (playerAnimator != null)
                lockDuration = Mathf.Max(lockDuration, playerAnimator.LandingDuration);
            yield return new WaitForSeconds(lockDuration);
            IsLanding = false;
            _landingRoutine = null;
        }

        private void StartFallRecovery()
        {
            _isRecovering = true;
            if (playerAnimator != null) playerAnimator.PlayFallFlat();

            float duration = playerAnimator != null ? playerAnimator.FallRecoveryDuration : 3.0f;
            if (_recoveryRoutine != null) StopCoroutine(_recoveryRoutine);
            _recoveryRoutine = StartCoroutine(FallRecoveryRoutine(duration));
        }

        private System.Collections.IEnumerator FallRecoveryRoutine(float duration)
        {
            yield return new WaitForSeconds(duration);
            _isRecovering = false;
            _recoveryRoutine = null;
        }

        // ==========================================
        // ПРИСЕД
        // ==========================================

        private void ToggleCrouch()
        {
            if (IsDead || IsSwimming) return;
            if (playerCombat != null && playerCombat.IsAttacking) return;

            SetCrouchState(!_isCrouching);
        }

        private void SetCrouchState(bool crouching)
        {
            if (_isCrouching == crouching) return;
            _isCrouching = crouching;

            if (_capsule != null)
            {
                _capsule.height = _isCrouching ? crouchHeight : standHeight;
                _capsule.center = new Vector3(0, _capsule.height / 2f, 0);
            }
        }

        private void OnDestroy()
        {
            if (_controls != null && _hotbarBound)
            {
                _controls.Hotbar.GamepadDirection.performed -= HandleGamepadDirectionPerformed;
                _controls.Hotbar.GamepadDirection.canceled -= HandleGamepadDirectionReleased;
                _controls.Hotbar.Slot1.performed -= HandleSlot1;
                _controls.Hotbar.Slot2.performed -= HandleSlot2;
                _controls.Hotbar.Slot3.performed -= HandleSlot3;
                _controls.Hotbar.Slot4.performed -= HandleSlot4;
                _controls.Hotbar.Slot5.performed -= HandleSlot5;
                _controls.Hotbar.Slot6.performed -= HandleSlot6;
                _controls.Hotbar.Slot7.performed -= HandleSlot7;
                _controls.Hotbar.Slot8.performed -= HandleSlot8;
                _controls.Hotbar.Disable();
                _hotbarBound = false;
            }
            _controls?.Dispose();
            if (health != null)
            {
                health.OnDamaged -= HandleDamageStun;
                health.OnDeath -= HandleDeath;
            }
            if (stats != null) stats.OnStatsChanged -= RefreshStatCache;
        }

        // ==========================================
        // УРОН / СМЕРТЬ
        // ==========================================

        public bool TryBlockDamage()
        {
            return playerCombat != null && playerCombat.TryBlockIncomingDamage();
        }

        private void HandleDamageStun()
        {
            if (health != null && health.IsDead) return;
            if (_processingFallLanding) return;
            if (!_isGrounded || IsLanding || _isRecovering || _isRolling || IsBlocking) return;
            if (IsDead) return;

            if (playerCombat != null) playerCombat.CancelAttack();

            if (_stunCoroutine != null) StopCoroutine(_stunCoroutine);
            _isStunned = true;
            if (playerAnimator != null) playerAnimator.PlayHit();
            _stunCoroutine = StartCoroutine(StunRoutine());
        }

        private System.Collections.IEnumerator StunRoutine()
        {
            _isStunned = true;
            yield return new WaitForSeconds(hitStunDuration);
            _isStunned = false;
            _stunCoroutine = null;
        }

        private void HandleDeath()
        {
            _isRolling = false;
            _isStunned = false;
            _isRecovering = false;
            IsLanding = false;
            IsSprinting = false;

            if (_landingRoutine != null) { StopCoroutine(_landingRoutine); _landingRoutine = null; }
            if (_recoveryRoutine != null) { StopCoroutine(_recoveryRoutine); _recoveryRoutine = null; }
            if (_stunCoroutine != null) { StopCoroutine(_stunCoroutine); _stunCoroutine = null; }

            if (playerCombat != null) playerCombat.CancelAttack();
            if (combatState != null) combatState.ForceExitCombat();
            if (playerAnimator != null) playerAnimator.PlayDeath();
            if (_rb != null && !_rb.isKinematic)
                _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
        }
    }
}
