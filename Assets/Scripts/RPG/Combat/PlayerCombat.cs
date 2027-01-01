using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class PlayerCombat : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerStats stats;
        [SerializeField] private PlayerStamina stamina;
        [SerializeField] private CombatState combatState;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerAnimator playerAnimator;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private WeaponHitbox hitbox;
        [SerializeField] private WeaponItemSO currentWeapon;

        [Header("Combo Settings")]
        [Tooltip("Максимальное число ударов в серии")]
        [SerializeField] private int maxComboHits = 5;
        [Tooltip("Доля анимации, после которой можно поставить следующий удар в очередь")]
        [Range(0f, 1f)] [SerializeField] private float comboWindowStart = 0.55f;
        [Tooltip("Доля анимации, после которой следующий удар из очереди начнётся досрочно")]
        [Range(0f, 1f)] [SerializeField] private float comboEarlyStart = 0.82f;
        [Tooltip("Момент включения хитбокса (доля длительности удара)")]
        [Range(0f, 1f)] [SerializeField] private float hitboxWindup = 0.30f;
        [Tooltip("Длительность активного хитбокса (доля длительности удара)")]
        [Range(0f, 1f)] [SerializeField] private float hitboxActive = 0.55f;
        [Tooltip("Урон без оружия")]
        [SerializeField] private float defaultDamage = 10f;

        [Header("Weapon Visual")]
        [Tooltip("Кость руки, к которой крепится визуал оружия")]
        [SerializeField] private Transform weaponVisualSocket;
        [Tooltip("Кость левой руки для лука")]
        [SerializeField] private Transform leftHandVisualSocket;
        [Tooltip("Штатный визуал меча (для оружия без кастомной модели)")]
        [SerializeField] private Transform defaultWeaponVisual;

        [Header("Draw / Sheathe")]
        [SerializeField] private float swordDrawDuration = 0.85f;
        [SerializeField] private float swordSheatheDuration = 0.80f;
        [SerializeField] private float knifeDrawDuration = 0.55f;
        [SerializeField] private float knifeSheatheDuration = 0.50f;
        [SerializeField] private float bowDrawDuration = 1.1f;
        [SerializeField] private float bowSheatheDuration = 1.1f;

        [Header("Bow")]
        [SerializeField] private float bowTensionDuration = 0.5f;
        [SerializeField] private float arrowSpeed = 32f;
        [SerializeField] private float arrowMaxRange = 80f;
        [SerializeField] private float arrowGravityScale = 1f;
        private const float ArrowVisualScale = 1.4f;
        // Ориентация лука в левой руке для Humanoid-клипов (Shooting Arrow / Standing Disarm Bow):
        // компенсирует оси кисти Mixamo, чтобы локальная +X лука смотрела по направлению стрельбы.
        private static readonly Quaternion BowClipHandLocalRotation = Quaternion.Euler(3.19f, 271.49f, 175.04f);

        [Header("Block Settings")]
        [Tooltip("Сколько выносливости снимает один заблокированный удар")]
        [SerializeField] private float blockStaminaCostPerHit = 15f;

        public bool IsAttacking { get; private set; }
        public bool IsKnifeAttacking => IsAttacking && currentWeapon != null &&
                                        currentWeapon.AttackStyle == WeaponAttackStyle.Knife;
        public bool IsBlocking { get; private set; }
        public bool IsInCombat => combatState != null && combatState.IsInCombat;
        public int CurrentComboIndex => _comboIndex;
        public int AttackSerial { get; private set; }
        public int BowShotSerial { get; private set; }
        public WeaponItemSO CurrentWeapon => currentWeapon;
        public GameObject CurrentWeaponVisual => _weaponVisualInstance;

        /// <summary>Идёт натяжение лука.</summary>
        public bool IsBowAiming => _bowDrawing && IsWeaponDrawn && IsRangedWeapon(currentWeapon);
        public bool IsBowDrawing => _bowDrawing;
        public float BowDrawTension => _bowTension;
        public Vector3 BowNockLocalPosition => _bowVisual != null
            ? _bowVisual.NockLocalPosition
            : new Vector3(-0.23f, 0f, 0f);

        /// <summary>Оружие в руке (достано и не убрано).</summary>
        public bool IsWeaponDrawn { get; private set; }
        /// <summary>Идёт анимация доставания или убирания оружия.</summary>
        public bool IsWeaponActionInProgress => _weaponAction != WeaponAction.None;
        public bool IsDrawingWeapon => _weaponAction == WeaponAction.Draw;
        public bool IsSheathingWeapon => _weaponAction == WeaponAction.Sheathe;
        /// <summary>Визуал текущего оружия сейчас должен находиться в руке, а не на бедре.</summary>
        public bool IsCurrentWeaponInHand => IsWeaponDrawn || _weaponAction != WeaponAction.None;
        /// <summary>
        /// Видимая в руке модель оружия. Для лука при доставании/убирании
        /// переключается примерно на середине клипа, в момент захвата/укладки за спину.
        /// </summary>
        public bool IsWeaponInHandVisualVisible
        {
            get
            {
                if (_weaponAction == WeaponAction.None) return IsWeaponDrawn;
                if (IsRangedWeapon(currentWeapon))
                {
                    float progress = _weaponActionDuration > 0.001f
                        ? Mathf.Clamp01(_weaponActionTimer / _weaponActionDuration)
                        : 1f;
                    return _weaponAction == WeaponAction.Draw ? progress >= 0.55f : progress < 0.55f;
                }
                return true;
            }
        }

        private enum WeaponAction
        {
            None,
            Draw,
            Sheathe
        }

        private const string WeaponDamageSourceId = "combat_weapon_damage";

        private PlayerControls _controls;
        private PlayerWeaponHolsterVisuals _holsterVisuals;
        private PlayerBowAimCamera _bowAimCamera;
        private float _lastAttackTime = -999f;
        private float _attackDuration;
        private float _attackTimer;
        private int _comboIndex;
        private bool _comboQueued;
        private bool _hitboxTriggered;
        private GameObject _weaponVisualInstance;
        private Renderer[] _defaultWeaponRenderers;
        private BowVisual _bowVisual;
        private AmmoItemSO _arrowItem;

        private WeaponAction _weaponAction = WeaponAction.None;
        private float _weaponActionTimer;
        private float _weaponActionDuration;
        private bool _blockNeedsRelease;

        private bool _bowDrawing;
        private bool _bowNeedsRelease;
        private float _bowDrawTimer;
        private float _bowTension;

        private void Awake()
        {
            _controls = new PlayerControls();

            if (stats == null) stats = FindFirstObjectByType<PlayerStats>();
            if (stamina == null) stamina = FindFirstObjectByType<PlayerStamina>();
            if (combatState == null) combatState = FindFirstObjectByType<CombatState>();
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            if (playerAnimator == null) playerAnimator = FindFirstObjectByType<PlayerAnimator>();
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();

            _holsterVisuals = GetComponent<PlayerWeaponHolsterVisuals>();
            if (_holsterVisuals == null) _holsterVisuals = gameObject.AddComponent<PlayerWeaponHolsterVisuals>();
            _holsterVisuals.Initialize(this);

            ResolveArrowItem();
            ApplyWeaponDamageModifier();
            EnsureBowAimCamera();
            RefreshWeaponVisual();
        }

        private void Start()
        {
            // Синхронизируем оружие в руках с реально надетым в слот оружия.
            // Стартовый нож лежит в инвентаре и появляется на бедре, когда его
            // надевают или кладут в хотбар.
            PlayerInventory inventory = FindFirstObjectByType<PlayerInventory>();
            WeaponItemSO equipped = null;
            if (inventory != null)
            {
                var slot = inventory.GetEquippedSlot(EquipmentType.Weapon);
                if (slot != null) equipped = slot.Item as WeaponItemSO;
            }
            if (currentWeapon != equipped)
                EquipWeapon(equipped);
            else
                RefreshWeaponVisualState();
        }

        private void OnEnable()
        {
            if (_controls == null) _controls = new PlayerControls();
            _controls.Player.Enable();
            _controls.Player.Attack.performed += OnAttackPerformed;
            _controls.Player.Block.performed += OnBlockPerformed;
            _controls.Player.Sheathe.performed += OnSheathePerformed;
            _blockNeedsRelease = _controls.Player.Block.IsPressed();
        }

        private void OnDisable()
        {
            if (_controls != null)
            {
                _controls.Player.Attack.performed -= OnAttackPerformed;
                _controls.Player.Block.performed -= OnBlockPerformed;
                _controls.Player.Sheathe.performed -= OnSheathePerformed;
                _controls.Player.Disable();
            }
            IsBlocking = false;
            IsAttacking = false;
            _bowDrawing = false;
            _bowNeedsRelease = false;
            _bowDrawTimer = 0f;
            _bowTension = 0f;
            _blockNeedsRelease = false;
            CancelWeaponActionInternal();
            if (playerAnimator != null) playerAnimator.StopAttack();
            if (hitbox != null) hitbox.ForceDeactivate();
            if (_bowAimCamera != null) _bowAimCamera.ResetZoom();
        }

        private void EnsureBowAimCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            if (_bowAimCamera == null) _bowAimCamera = cam.GetComponent<PlayerBowAimCamera>();
            if (_bowAimCamera == null) _bowAimCamera = cam.gameObject.AddComponent<PlayerBowAimCamera>();
            _bowAimCamera.Initialize(this);
        }

        private void Update()
        {
            UpdateWeaponAction();
            UpdateBowAiming();
            UpdateBlocking();
            UpdateAttack();
        }

        private bool GameplayBlocked =>
            (ModalManager.Instance != null && ModalManager.Instance.BlocksGameplayInput) ||
            DialogueRunner.IsDialogueActive ||
            Time.timeScale == 0f;

        private static bool IsMouseOverUi(InputAction.CallbackContext ctx)
        {
            return ctx.control != null && ctx.control.device is Mouse &&
                   EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private bool CanStartWeaponAction()
        {
            if (playerController == null || currentWeapon == null) return false;
            if (playerController.IsDead || playerController.IsRolling || playerController.IsRecovering ||
                playerController.IsStunned || playerController.IsLanding || !playerController.IsGroundedOrSwimming)
                return false;
            return true;
        }

        private static bool IsRangedWeapon(WeaponItemSO weapon)
        {
            return weapon != null && weapon.Grip == WeaponGrip.Ranged;
        }

        private void OnAttackPerformed(InputAction.CallbackContext ctx)
        {
            if (GameplayBlocked) return;
            if (IsMouseOverUi(ctx)) return;

            if (playerController == null) return;
            if (playerController.IsDead || playerController.IsRolling || playerController.IsRecovering ||
                playerController.IsStunned || playerController.IsLanding) return;
            if (!playerController.IsGroundedOrSwimming) return;

            if (IsWeaponActionInProgress) return;
            if (IsRangedWeapon(currentWeapon))
            {
                // Лук лежит за спиной: первый клик достаёт его в левую руку.
                // Натяжение и выстрел при взятом луке обрабатываются в UpdateBowAiming.
                if (!IsWeaponDrawn)
                    StartWeaponAction(WeaponAction.Draw);
                return;
            }

            // Пока оружие на бедре, первый клик только достаёт его.
            if (currentWeapon != null && !IsWeaponDrawn)
            {
                StartWeaponAction(WeaponAction.Draw);
                return;
            }

            // Если идёт атака, ставим следующий удар в очередь.
            if (IsAttacking)
            {
                if (_attackDuration > 0f && _attackTimer >= _attackDuration * comboWindowStart)
                    _comboQueued = true;
                return;
            }

            if (Time.time < _lastAttackTime + GetAttackCooldown()) return;
            StartAttack(0);
        }

        private void OnBlockPerformed(InputAction.CallbackContext ctx)
        {
            if (GameplayBlocked) return;
            if (IsMouseOverUi(ctx))
            {
                _blockNeedsRelease = true;
                return;
            }

            if (playerController == null) return;
            if (playerController.IsDead || playerController.IsRolling || playerController.IsRecovering ||
                playerController.IsStunned || playerController.IsLanding || !playerController.IsGroundedOrSwimming)
                return;

            if (IsWeaponActionInProgress) return;
            if (IsRangedWeapon(currentWeapon)) return;

            // ПКМ, пока оружие на бедре, тоже сначала только достаёт оружие.
            if (currentWeapon != null && !IsWeaponDrawn)
            {
                StartWeaponAction(WeaponAction.Draw);
                _blockNeedsRelease = true;
            }
        }

        private void OnSheathePerformed(InputAction.CallbackContext ctx)
        {
            if (GameplayBlocked) return;
            if (playerController == null) return;
            if (currentWeapon == null || !IsWeaponDrawn || IsWeaponActionInProgress) return;
            if (playerController.IsDead || playerController.IsRolling || playerController.IsRecovering ||
                playerController.IsStunned || playerController.IsLanding || !playerController.IsGroundedOrSwimming)
                return;
            if (IsAttacking) return;

            StartWeaponAction(WeaponAction.Sheathe);
        }

        private void StartWeaponAction(WeaponAction action)
        {
            if (playerController == null || currentWeapon == null) return;
            if (action == WeaponAction.Draw && IsWeaponDrawn) return;
            if (action == WeaponAction.Sheathe && !IsWeaponDrawn) return;

            if (IsAttacking) EndAttack();
            IsBlocking = false;

            bool ranged = IsRangedWeapon(currentWeapon);
            _bowDrawing = false;
            _bowDrawTimer = 0f;
            _bowTension = 0f;
            _bowNeedsRelease = ranged && action == WeaponAction.Draw;

            _weaponAction = action;
            _weaponActionTimer = 0f;
            _weaponActionDuration = GetWeaponActionDuration(action, currentWeapon);

            if (action == WeaponAction.Draw)
            {
                if (combatState != null) combatState.EnterCombat();
                _blockNeedsRelease = _controls != null && _controls.Player.Block.IsPressed();
            }

            RefreshWeaponVisualState();
            if (playerAnimator != null)
            {
                if (ranged)
                    playerAnimator.PlayBowWeaponAction(action == WeaponAction.Draw, _weaponActionDuration);
                else
                    playerAnimator.PlayWeaponAction(action == WeaponAction.Draw, currentWeapon, _weaponActionDuration);
            }

            Debug.Log($"[Combat] {(action == WeaponAction.Draw ? "Достаём" : "Убираем")} оружие: {currentWeapon.ItemName} ({_weaponActionDuration:F2}с)");
        }

        private float GetWeaponActionDuration(WeaponAction action, WeaponItemSO weapon)
        {
            if (weapon != null && weapon.Grip == WeaponGrip.Ranged)
            {
                float clipDuration = playerAnimator != null ? playerAnimator.BowWeaponActionDuration : 0f;
                if (clipDuration > 0.05f) return clipDuration;
                return Mathf.Max(0.15f, action == WeaponAction.Draw ? bowDrawDuration : bowSheatheDuration);
            }
            bool knife = weapon != null && weapon.AttackStyle == WeaponAttackStyle.Knife;
            if (action == WeaponAction.Draw)
                return Mathf.Max(0.15f, knife ? knifeDrawDuration : swordDrawDuration);
            return Mathf.Max(0.15f, knife ? knifeSheatheDuration : swordSheatheDuration);
        }

        private void UpdateWeaponAction()
        {
            if (_weaponAction == WeaponAction.None) return;

            if (playerController != null && playerController.IsDead)
            {
                CancelWeaponActionInternal();
                return;
            }

            _weaponActionTimer += Time.deltaTime;
            if (IsRangedWeapon(currentWeapon))
                RefreshWeaponVisualState();
            if (_weaponActionTimer < _weaponActionDuration) return;

            WeaponAction finished = _weaponAction;
            _weaponAction = WeaponAction.None;
            _weaponActionTimer = 0f;
            _weaponActionDuration = 0f;

            if (finished == WeaponAction.Draw)
            {
                IsWeaponDrawn = true;
                Debug.Log($"[Combat] Оружие в руке: {(currentWeapon != null ? currentWeapon.ItemName : "нет")}");
            }
            else if (finished == WeaponAction.Sheathe)
            {
                IsWeaponDrawn = false;
                Debug.Log("[Combat] Оружие убрано на бедро");
            }

            if (playerAnimator != null) playerAnimator.CancelWeaponAction();
            RefreshWeaponVisualState();
        }

        private void CancelWeaponActionInternal()
        {
            if (_weaponAction == WeaponAction.None) return;
            _weaponAction = WeaponAction.None;
            _weaponActionTimer = 0f;
            _weaponActionDuration = 0f;
            if (playerAnimator != null) playerAnimator.CancelWeaponAction();
            RefreshWeaponVisualState();
        }

        // ==========================================
        // ЛУК
        // ==========================================

        private void ResolveArrowItem()
        {
            if (_arrowItem != null) return;
            _arrowItem = Resources.Load<AmmoItemSO>("Items/SimpleArrow");
            if (_arrowItem != null) return;

            ItemDataSO[] allItems = Resources.LoadAll<ItemDataSO>("Items");
            for (int i = 0; i < allItems.Length; i++)
            {
                if (allItems[i] != null &&
                    string.Equals(allItems[i].ItemId, "simple_arrow", System.StringComparison.OrdinalIgnoreCase))
                {
                    _arrowItem = allItems[i] as AmmoItemSO;
                    break;
                }
            }
        }

        private void UpdateBowAiming()
        {
            if (!IsRangedWeapon(currentWeapon))
            {
                if (_bowDrawing || _bowNeedsRelease)
                {
                    _bowDrawing = false;
                    _bowNeedsRelease = false;
                    _bowDrawTimer = 0f;
                    _bowTension = 0f;
                }
                return;
            }

            if (IsWeaponActionInProgress)
            {
                if (_bowDrawing)
                {
                    _bowDrawing = false;
                    _bowDrawTimer = 0f;
                    _bowTension = 0f;
                }
                UpdateBowVisualState();
                return;
            }

            if (!IsWeaponDrawn)
            {
                _bowDrawing = false;
                _bowNeedsRelease = false;
                _bowDrawTimer = 0f;
                _bowTension = 0f;
                UpdateBowVisualState();
                return;
            }

            bool attackHeld = _controls != null && _controls.Player.Attack != null &&
                              _controls.Player.Attack.IsPressed();
            bool blockHeld = _controls != null && _controls.Player.Block != null &&
                             _controls.Player.Block.IsPressed();
            bool held = attackHeld || blockHeld;

            if (_bowNeedsRelease)
            {
                if (!held) _bowNeedsRelease = false;
                held = false;
            }

            bool invalidState = GameplayBlocked ||
                                playerController == null ||
                                playerController.IsDead ||
                                playerController.IsRolling ||
                                playerController.IsRecovering ||
                                playerController.IsStunned ||
                                playerController.IsLanding ||
                                !playerController.IsGroundedOrSwimming;

            if (invalidState)
            {
                _bowDrawing = false;
                _bowDrawTimer = 0f;
                _bowTension = 0f;
                UpdateBowVisualState();
                return;
            }

            if (held)
            {
                if (!_bowDrawing)
                {
                    _bowDrawing = true;
                    _bowDrawTimer = 0f;
                    _bowTension = 0f;
                    if (combatState != null) combatState.EnterCombat();
                    Debug.Log("[Bow] Натяжение лука.");
                }

                if (combatState != null) combatState.RefreshCombat();
                _bowDrawTimer += Time.deltaTime;
                float k = Mathf.Clamp01(_bowDrawTimer / Mathf.Max(0.05f, bowTensionDuration));
                _bowTension = Mathf.SmoothStep(0f, 1f, k);
            }
            else if (_bowDrawing)
            {
                FireArrow();
                _bowDrawing = false;
                _bowDrawTimer = 0f;
                _bowTension = 0f;
            }
            else
            {
                _bowTension = 0f;
            }

            UpdateBowVisualState();
        }

        private void UpdateBowVisualState()
        {
            if (_bowVisual == null && _weaponVisualInstance != null)
                _bowVisual = _weaponVisualInstance.GetComponent<BowVisual>();

            if (_bowVisual != null && IsRangedWeapon(currentWeapon))
            {
                bool inHand = IsWeaponInHandVisualVisible;
                _bowVisual.SetTension(inHand ? _bowTension : 0f, inHand && _bowDrawing);
            }
        }

        private void FireArrow()
        {
            if (currentWeapon == null || !IsRangedWeapon(currentWeapon)) return;
            ResolveArrowItem();

            if (_arrowItem == null || _arrowItem.ProjectileVisualPrefab == null)
            {
                Debug.LogWarning("[Bow] Не найден предмет/модель стрелы Simple Arrow.");
                return;
            }

            Vector3 spawnPosition = _bowVisual != null
                ? _bowVisual.GetArrowWorldPosition()
                : transform.position + Vector3.up * 1.35f + transform.forward * 0.45f;
            Quaternion spawnRotation = _bowVisual != null
                ? _bowVisual.GetArrowWorldRotation()
                : transform.rotation;

            Vector3 targetPoint = ResolveAimPoint();
            float weaponDamage = currentWeapon.CalculateDamage(stats);
            float arrowDamage = _arrowItem.BaseDamage;
            float totalDamage = Mathf.Max(0f, weaponDamage) + Mathf.Max(0f, arrowDamage);

            GameObject arrowObject = Instantiate(
                _arrowItem.ProjectileVisualPrefab,
                spawnPosition,
                spawnRotation);
            arrowObject.name = "SimpleArrow_Projectile";
            arrowObject.transform.localScale = Vector3.one * ArrowVisualScale;
            foreach (Collider col in arrowObject.GetComponentsInChildren<Collider>(true))
                col.enabled = false;
            foreach (Rigidbody body in arrowObject.GetComponentsInChildren<Rigidbody>(true))
                Destroy(body);
            foreach (Animator anim in arrowObject.GetComponentsInChildren<Animator>(true))
                anim.enabled = false;

            ArrowProjectile projectile = arrowObject.GetComponent<ArrowProjectile>();
            if (projectile == null) projectile = arrowObject.AddComponent<ArrowProjectile>();
            projectile.Launch(gameObject, totalDamage, targetPoint, arrowSpeed, arrowGravityScale);
            BowShotSerial++;

            if (combatState != null) combatState.RefreshCombat();
            RpgAudio.PlaySwing(transform.position);
            Debug.Log($"[Bow] Выстрел: урон {totalDamage:F1} (лук {weaponDamage:F1} + стрела {arrowDamage:F1}).");
        }

        public Vector3 ResolveAimPoint()
        {
            Camera cam = Camera.main;
            if (_bowAimCamera == null && cam != null)
                EnsureBowAimCamera();

            Ray aimRay;
            if (_bowAimCamera != null && _bowAimCamera.TryGetAimRay(out Ray virtualAimRay))
            {
                // Всегда прицеливаемся по виртуальному лучу обычной камеры:
                // при приближении к глазу камера смотрит в эту же точку, а не «плывёт» за лучом из глаза.
                aimRay = virtualAimRay;
            }
            else if (cam != null)
            {
                aimRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            }
            else
            {
                Vector3 origin = transform.position + Vector3.up * 1.4f;
                aimRay = new Ray(origin, transform.forward);
            }

            RaycastHit[] hits = Physics.RaycastAll(
                aimRay,
                Mathf.Max(1f, arrowMaxRange),
                ~0,
                QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.root == transform.root || col.transform.IsChildOf(transform)) continue;
                return hits[i].point;
            }

            return aimRay.GetPoint(Mathf.Max(1f, arrowMaxRange));
        }

        private float GetAttackCooldown()
        {
            return currentWeapon != null ? currentWeapon.AttackCooldown : 0f;
        }

        private bool StartAttack(int comboIndex)
        {
            if (playerController == null) return false;
            if (playerController.IsDead || playerController.IsRolling || playerController.IsRecovering ||
                playerController.IsStunned || playerController.IsLanding || !playerController.IsGroundedOrSwimming)
                return false;
            if (IsWeaponActionInProgress) return false;
            if (IsRangedWeapon(currentWeapon)) return false;

            if (comboIndex < 0) comboIndex = 0;
            int maxHits = Mathf.Clamp(maxComboHits, 1, 5);
            if (comboIndex >= maxHits) return false;

            if (currentWeapon != null && currentWeapon.StaminaCost > 0f && stamina != null)
            {
                if (!stamina.TryConsume(currentWeapon.StaminaCost)) return false;
            }

            if (combatState != null)
            {
                if (comboIndex == 0) combatState.EnterCombat();
                else combatState.RefreshCombat();
            }

            IsBlocking = false;
            IsAttacking = true;
            AttackSerial++;
            _comboIndex = comboIndex;
            _comboQueued = false;
            _attackTimer = 0f;
            _hitboxTriggered = false;
            RpgAudio.PlaySwing(transform.position);
            _lastAttackTime = Time.time;
            _attackDuration = playerAnimator != null ? playerAnimator.GetAttackDuration(comboIndex) : 0.9f;
            if (_attackDuration <= 0.05f) _attackDuration = 0.9f;

            if (hitbox != null) hitbox.ForceDeactivate();
            if (playerAnimator != null) playerAnimator.PlayAttack(comboIndex);

            Debug.Log($"[Combat] Атака {comboIndex + 1}/{maxHits} (длительность {_attackDuration:F2}с)");
            return true;
        }

        private void UpdateAttack()
        {
            if (!IsAttacking) return;

            _attackTimer += Time.deltaTime;

            if (!_hitboxTriggered && _attackTimer >= _attackDuration * hitboxWindup)
            {
                _hitboxTriggered = true;
                ActivateHitbox();
            }

            bool hasNext = _comboIndex + 1 < Mathf.Clamp(maxComboHits, 1, 5);

            if (_comboQueued && hasNext && _attackTimer >= _attackDuration * comboEarlyStart)
            {
                if (StartAttack(_comboIndex + 1)) return;
                EndAttack();
                return;
            }

            if (_attackTimer >= _attackDuration)
            {
                if (_comboQueued && hasNext)
                {
                    if (StartAttack(_comboIndex + 1)) return;
                }
                EndAttack();
            }
        }

        private void ActivateHitbox()
        {
            if (hitbox == null) return;
            float damage;
            if (currentWeapon != null)
                damage = currentWeapon.CalculateDamage(stats);
            else if (stats != null)
                damage = stats.GetStat(StatType.Damage);
            else
                damage = defaultDamage;
            damage = Mathf.Max(0f, damage);
            float activeTime = Mathf.Max(0.08f, _attackDuration * hitboxActive);
            hitbox.Activate(gameObject, damage, activeTime);
            Debug.Log($"[Combat] Атака {_comboIndex + 1}: урон {damage:F1}");
        }

        private void EndAttack()
        {
            IsAttacking = false;
            _comboQueued = false;
            _comboIndex = 0;
            _attackTimer = 0f;
            _hitboxTriggered = false;
            if (hitbox != null) hitbox.ForceDeactivate();
            if (playerAnimator != null) playerAnimator.StopAttack();
        }

        /// <summary>
        /// Принудительное прерывание атаки (блокировка, удар врага).
        /// </summary>
        public void CancelAttack()
        {
            if (!IsAttacking) return;
            EndAttack();
        }

        private void UpdateBlocking()
        {
            bool pressed = _controls != null && _controls.Player.Block != null && _controls.Player.Block.IsPressed();
            if (_blockNeedsRelease)
            {
                if (!pressed) _blockNeedsRelease = false;
            }

            bool weaponReady = currentWeapon == null ||
                               (IsWeaponDrawn && !IsRangedWeapon(currentWeapon));
            bool wantBlock = pressed && !_blockNeedsRelease && weaponReady && !IsWeaponActionInProgress;

            bool canBlock = wantBlock &&
                            !GameplayBlocked &&
                            playerController != null &&
                            !playerController.IsDead &&
                            playerController.IsGroundedOrSwimming &&
                            !playerController.IsRolling &&
                            !playerController.IsRecovering &&
                            !playerController.IsStunned &&
                            !playerController.IsLanding &&
                            !IsAttacking;

            IsBlocking = canBlock;
        }

        /// <summary>
        /// Вызывается из PlayerHealth при получении урона. Возвращает true, если удар заблокирован.
        /// </summary>
        public bool TryBlockIncomingDamage()
        {
            if (!IsBlocking) return false;
            if (stamina == null) return true;
            bool absorbed = stamina.TryConsume(blockStaminaCostPerHit);
            if (absorbed)
                Debug.Log("[Block] Удар заблокирован.");
            else
                Debug.Log("[Block] Не хватило выносливости для блока.");
            return absorbed;
        }

        public void ForceStopBlocking()
        {
            IsBlocking = false;
        }

        public void EquipWeapon(WeaponItemSO newWeapon)
        {
            if (IsAttacking) EndAttack();
            if (_weaponAction != WeaponAction.None)
            {
                _weaponAction = WeaponAction.None;
                _weaponActionTimer = 0f;
                _weaponActionDuration = 0f;
            }
            if (playerAnimator != null) playerAnimator.CancelWeaponAction();

            currentWeapon = newWeapon;
            IsWeaponDrawn = false;
            IsBlocking = false;
            _blockNeedsRelease = false;
            _bowDrawing = false;
            _bowNeedsRelease = false;
            _bowDrawTimer = 0f;
            _bowTension = 0f;
            ApplyWeaponDamageModifier();
            RefreshWeaponVisual();
            Debug.Log($"[Combat] Экипировано оружие: {(newWeapon != null ? newWeapon.ItemName : "нет")}");
        }

        /// <summary>
        /// Визуал оружия в руке создаётся сразу, но включается только когда оружие
        /// достано (или проигрывается анимация доставания/убирания).
        /// </summary>
        private void RefreshWeaponVisual()
        {
            ResolveWeaponVisualReferences();

            if (_weaponVisualInstance != null)
            {
                _weaponVisualInstance.SetActive(false);
                Destroy(_weaponVisualInstance);
                _weaponVisualInstance = null;
            }
            _bowVisual = null;

            bool ranged = IsRangedWeapon(currentWeapon);
            Transform visualSocket = ranged
                ? (leftHandVisualSocket != null ? leftHandVisualSocket : weaponVisualSocket)
                : weaponVisualSocket;
            bool hasCustomVisual = currentWeapon != null &&
                                   currentWeapon.EquippedVisualPrefab != null &&
                                   visualSocket != null;

            if (hasCustomVisual)
            {
                _weaponVisualInstance = Instantiate(currentWeapon.EquippedVisualPrefab, visualSocket);
                _weaponVisualInstance.name = currentWeapon.EquippedVisualPrefab.name + "_Equipped";
                Transform visualTransform = _weaponVisualInstance.transform;
                visualTransform.localPosition = currentWeapon.HandLocalPosition;
                Quaternion visualLocalRotation = Quaternion.Euler(currentWeapon.HandLocalEuler);
                if (ranged) visualLocalRotation *= BowClipHandLocalRotation;
                visualTransform.localRotation = visualLocalRotation;
                visualTransform.localScale = currentWeapon.HandLocalScale == Vector3.zero
                    ? Vector3.one
                    : currentWeapon.HandLocalScale;

                foreach (Collider col in _weaponVisualInstance.GetComponentsInChildren<Collider>(true))
                    col.enabled = false;
                foreach (Rigidbody body in _weaponVisualInstance.GetComponentsInChildren<Rigidbody>(true))
                    Destroy(body);

                if (ranged)
                {
                    _bowVisual = _weaponVisualInstance.GetComponent<BowVisual>();
                    if (_bowVisual != null) _bowVisual.SetTension(0f, false);
                }
            }

            RefreshWeaponVisualState();
        }

        private void RefreshWeaponVisualState()
        {
            bool inHand = IsWeaponInHandVisualVisible;

            if (_weaponVisualInstance != null)
                _weaponVisualInstance.SetActive(inHand);

            bool hasCustomVisual = currentWeapon != null &&
                                   currentWeapon.EquippedVisualPrefab != null &&
                                   (IsRangedWeapon(currentWeapon)
                                       ? (leftHandVisualSocket != null || weaponVisualSocket != null)
                                       : weaponVisualSocket != null);
            bool showDefaultVisual = !hasCustomVisual && currentWeapon != null && inHand;
            if (_defaultWeaponRenderers != null)
            {
                for (int i = 0; i < _defaultWeaponRenderers.Length; i++)
                {
                    if (_defaultWeaponRenderers[i] != null)
                        _defaultWeaponRenderers[i].enabled = showDefaultVisual;
                }
            }
        }

        /// <summary>
        /// Применяет базовый урон оружия к характеристике Damage.
        /// </summary>
        private void ApplyWeaponDamageModifier()
        {
            if (stats == null) return;
            stats.RemoveModifiersBySource(WeaponDamageSourceId);
            stats.SetWeaponEquippedForDamage(currentWeapon != null);
            if (currentWeapon == null || currentWeapon.BaseDamage == 0f) return;
            stats.AddModifier(new StatModifier(
                StatType.Damage, ModifierType.Flat, currentWeapon.BaseDamage,
                WeaponDamageSourceId, ModifierSource.Equipment));
        }

        private void ResolveWeaponVisualReferences()
        {
            if (weaponVisualSocket == null)
            {
                Animator animator = playerAnimator != null ? playerAnimator.GetComponent<Animator>() : null;
                if (animator == null) animator = GetComponentInChildren<Animator>();
                if (animator != null && animator.isHuman)
                {
                    weaponVisualSocket = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    if (leftHandVisualSocket == null)
                        leftHandVisualSocket = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                }

                if (weaponVisualSocket == null)
                {
                    foreach (Transform t in GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "mixamorig:RightHand")
                        {
                            weaponVisualSocket = t;
                            break;
                        }
                    }
                }
                if (leftHandVisualSocket == null)
                {
                    foreach (Transform t in GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "mixamorig:LeftHand")
                        {
                            leftHandVisualSocket = t;
                            break;
                        }
                    }
                }
            }
            else if (leftHandVisualSocket == null)
            {
                Animator animator = playerAnimator != null ? playerAnimator.GetComponent<Animator>() : null;
                if (animator != null && animator.isHuman)
                    leftHandVisualSocket = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (leftHandVisualSocket == null)
                {
                    foreach (Transform t in GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "mixamorig:LeftHand")
                        {
                            leftHandVisualSocket = t;
                            break;
                        }
                    }
                }
            }

            if (weaponVisualSocket != null && defaultWeaponVisual == null)
            {
                defaultWeaponVisual = weaponVisualSocket.Find("Sword");
                if (defaultWeaponVisual == null)
                {
                    foreach (Transform child in weaponVisualSocket)
                    {
                        if (child.name == "Sword")
                        {
                            defaultWeaponVisual = child;
                            break;
                        }
                    }
                }
            }

            if (defaultWeaponVisual != null && _defaultWeaponRenderers == null)
                _defaultWeaponRenderers = defaultWeaponVisual.GetComponentsInChildren<Renderer>(true);
        }
    }
}
