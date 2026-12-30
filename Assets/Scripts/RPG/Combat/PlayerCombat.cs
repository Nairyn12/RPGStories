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
        [Tooltip("Штатный визуал меча (для оружия без кастомной модели)")]
        [SerializeField] private Transform defaultWeaponVisual;

        [Header("Draw / Sheathe")]
        [SerializeField] private float swordDrawDuration = 0.85f;
        [SerializeField] private float swordSheatheDuration = 0.80f;
        [SerializeField] private float knifeDrawDuration = 0.55f;
        [SerializeField] private float knifeSheatheDuration = 0.50f;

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
        public WeaponItemSO CurrentWeapon => currentWeapon;
        public GameObject CurrentWeaponVisual => _weaponVisualInstance;

        /// <summary>Оружие в руке (достано и не убрано).</summary>
        public bool IsWeaponDrawn { get; private set; }
        /// <summary>Идёт анимация доставания или убирания оружия.</summary>
        public bool IsWeaponActionInProgress => _weaponAction != WeaponAction.None;
        public bool IsDrawingWeapon => _weaponAction == WeaponAction.Draw;
        public bool IsSheathingWeapon => _weaponAction == WeaponAction.Sheathe;
        /// <summary>Визуал текущего оружия сейчас должен находиться в руке, а не на бедре.</summary>
        public bool IsCurrentWeaponInHand => IsWeaponDrawn || _weaponAction != WeaponAction.None;

        private enum WeaponAction
        {
            None,
            Draw,
            Sheathe
        }

        private const string WeaponDamageSourceId = "combat_weapon_damage";

        private PlayerControls _controls;
        private PlayerWeaponHolsterVisuals _holsterVisuals;
        private float _lastAttackTime = -999f;
        private float _attackDuration;
        private float _attackTimer;
        private int _comboIndex;
        private bool _comboQueued;
        private bool _hitboxTriggered;
        private GameObject _weaponVisualInstance;
        private Renderer[] _defaultWeaponRenderers;

        private WeaponAction _weaponAction = WeaponAction.None;
        private float _weaponActionTimer;
        private float _weaponActionDuration;
        private bool _blockNeedsRelease;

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

            ApplyWeaponDamageModifier();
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
            _blockNeedsRelease = false;
            CancelWeaponActionInternal();
            if (playerAnimator != null) playerAnimator.StopAttack();
            if (hitbox != null) hitbox.ForceDeactivate();
        }

        private void Update()
        {
            UpdateWeaponAction();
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
            if (IsRangedWeapon(currentWeapon)) return false;
            if (playerController.IsDead || playerController.IsRolling || playerController.IsRecovering ||
                playerController.IsStunned || playerController.IsLanding || !playerController.IsGrounded)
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
            if (!playerController.IsGrounded) return;

            if (IsWeaponActionInProgress) return;
            // Лук носится за спиной и пока не имеет анимаций стрельбы/доставания.
            if (IsRangedWeapon(currentWeapon)) return;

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
                playerController.IsStunned || playerController.IsLanding || !playerController.IsGrounded)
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
                playerController.IsStunned || playerController.IsLanding || !playerController.IsGrounded)
                return;
            if (IsAttacking) return;

            StartWeaponAction(WeaponAction.Sheathe);
        }

        private void StartWeaponAction(WeaponAction action)
        {
            if (playerController == null || currentWeapon == null) return;
            if (IsRangedWeapon(currentWeapon)) return;
            if (action == WeaponAction.Draw && IsWeaponDrawn) return;
            if (action == WeaponAction.Sheathe && !IsWeaponDrawn) return;

            if (IsAttacking) EndAttack();
            IsBlocking = false;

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
                playerAnimator.PlayWeaponAction(action == WeaponAction.Draw, currentWeapon, _weaponActionDuration);

            Debug.Log($"[Combat] {(action == WeaponAction.Draw ? "Достаём" : "Убираем")} оружие: {currentWeapon.ItemName} ({_weaponActionDuration:F2}с)");
        }

        private float GetWeaponActionDuration(WeaponAction action, WeaponItemSO weapon)
        {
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

        private float GetAttackCooldown()
        {
            return currentWeapon != null ? currentWeapon.AttackCooldown : 0f;
        }

        private bool StartAttack(int comboIndex)
        {
            if (playerController == null) return false;
            if (playerController.IsDead || playerController.IsRolling || playerController.IsRecovering ||
                playerController.IsStunned || playerController.IsLanding || !playerController.IsGrounded)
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

            bool weaponReady = currentWeapon == null || IsWeaponDrawn;
            bool wantBlock = pressed && !_blockNeedsRelease && weaponReady && !IsWeaponActionInProgress;

            bool canBlock = wantBlock &&
                            !GameplayBlocked &&
                            playerController != null &&
                            !playerController.IsDead &&
                            playerController.IsGrounded &&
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
                if (playerAnimator != null) playerAnimator.CancelWeaponAction();
            }

            currentWeapon = newWeapon;
            IsWeaponDrawn = false;
            IsBlocking = false;
            _blockNeedsRelease = false;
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

            bool hasCustomVisual = currentWeapon != null &&
                                   currentWeapon.EquippedVisualPrefab != null &&
                                   weaponVisualSocket != null;

            if (hasCustomVisual)
            {
                _weaponVisualInstance = Instantiate(currentWeapon.EquippedVisualPrefab, weaponVisualSocket);
                _weaponVisualInstance.name = currentWeapon.EquippedVisualPrefab.name + "_Equipped";
                Transform visualTransform = _weaponVisualInstance.transform;
                visualTransform.localPosition = currentWeapon.HandLocalPosition;
                visualTransform.localRotation = Quaternion.Euler(currentWeapon.HandLocalEuler);
                visualTransform.localScale = currentWeapon.HandLocalScale == Vector3.zero
                    ? Vector3.one
                    : currentWeapon.HandLocalScale;

                foreach (Collider col in _weaponVisualInstance.GetComponentsInChildren<Collider>(true))
                    col.enabled = false;
                foreach (Rigidbody body in _weaponVisualInstance.GetComponentsInChildren<Rigidbody>(true))
                    Destroy(body);
            }

            RefreshWeaponVisualState();
        }

        private void RefreshWeaponVisualState()
        {
            bool inHand = IsCurrentWeaponInHand;

            if (_weaponVisualInstance != null)
                _weaponVisualInstance.SetActive(inHand);

            bool hasCustomVisual = currentWeapon != null &&
                                   currentWeapon.EquippedVisualPrefab != null &&
                                   weaponVisualSocket != null;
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
                    weaponVisualSocket = animator.GetBoneTransform(HumanBodyBones.RightHand);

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
