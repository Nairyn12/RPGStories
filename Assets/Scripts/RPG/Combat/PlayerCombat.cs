using UnityEngine;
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
        [Tooltip("Максимум ударов в серии")]
        [SerializeField] private int maxComboHits = 5;
        [Tooltip("Доля длины анимации, с которой начинается окно для следующего нажатия")]
        [Range(0f, 1f)]
        [SerializeField] private float comboWindowStart = 0.55f;
        [Tooltip("Доля длины анимации, после которой поставленный в очередь удар стартует сразу")]
        [Range(0f, 1f)]
        [SerializeField] private float comboEarlyStart = 0.82f;
        [Tooltip("Доля длины анимации до момента включения хитбокса")]
        [Range(0f, 1f)]
        [SerializeField] private float hitboxWindup = 0.30f;
        [Tooltip("Доля длины анимации, сколько хитбокс активен")]
        [Range(0f, 1f)]
        [SerializeField] private float hitboxActive = 0.55f;
        [Tooltip("Урон, если оружие не назначено")]
        [SerializeField] private float defaultDamage = 10f;

        [Header("Weapon Visual")]
        [Tooltip("Сокет правой руки. Если не задан, ищется кость RightHand у активного Animator.")]
        [SerializeField] private Transform weaponVisualSocket;
        [Tooltip("Заглушка оружия в руке (кубики), которая скрывается, когда у предмета есть 3D-модель.")]
        [SerializeField] private Transform defaultWeaponVisual;

        [Header("Block Settings")]
        [Tooltip("Сколько стамины тратится за один сдержанный удар")]
        [SerializeField] private float blockStaminaCostPerHit = 15f;

        public bool IsAttacking { get; private set; }
        public bool IsBlocking { get; private set; }
        public bool IsInCombat => combatState != null && combatState.IsInCombat;
        public int CurrentComboIndex => _comboIndex;
        public int AttackSerial { get; private set; }
        public WeaponItemSO CurrentWeapon => currentWeapon;
        public GameObject CurrentWeaponVisual => _weaponVisualInstance;

        private const string WeaponDamageSourceId = "combat_weapon_damage";

        private PlayerControls _controls;
        private float _lastAttackTime = -999f;
        private float _attackDuration;
        private float _attackTimer;
        private int _comboIndex;
        private bool _comboQueued;
        private bool _hitboxTriggered;
        private GameObject _weaponVisualInstance;
        private Renderer[] _defaultWeaponRenderers;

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

            ApplyWeaponDamageModifier();
            RefreshWeaponVisual();
        }

        private void OnEnable()
        {
            if (_controls == null) _controls = new PlayerControls();
            _controls.Player.Enable();
            _controls.Player.Attack.performed += OnAttackPerformed;
        }

        private void OnDisable()
        {
            if (_controls != null)
            {
                _controls.Player.Attack.performed -= OnAttackPerformed;
                _controls.Player.Disable();
            }
            IsBlocking = false;
            IsAttacking = false;
            if (playerAnimator != null) playerAnimator.StopAttack();
            if (hitbox != null) hitbox.ForceDeactivate();
        }

        private void Update()
        {
            UpdateBlocking();
            UpdateAttack();
        }

        private bool GameplayBlocked =>
            (ModalManager.Instance != null && ModalManager.Instance.BlocksGameplayInput) ||
            DialogueRunner.IsDialogueActive ||
            Time.timeScale == 0f;

        private void OnAttackPerformed(InputAction.CallbackContext ctx)
        {
            if (GameplayBlocked) return;
            bool fromMouse = ctx.control != null && ctx.control.device is Mouse;
            if (fromMouse && UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;

            if (playerController == null) return;
            if (playerController.IsDead || playerController.IsRolling || playerController.IsRecovering ||
                playerController.IsStunned || playerController.IsLanding) return;
            if (!playerController.IsGrounded) return;

            // Во время серии учитываем только НОВОЕ нажатие в окне продолжения.
            if (IsAttacking)
            {
                if (_attackDuration > 0f && _attackTimer >= _attackDuration * comboWindowStart)
                    _comboQueued = true;
                return;
            }

            if (Time.time < _lastAttackTime + GetAttackCooldown()) return;
            StartAttack(0);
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

            Debug.Log($"[Combat] Удар {comboIndex + 1}/{maxHits} (длина {_attackDuration:F2}с)");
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
            Debug.Log($"[Combat] Удар {_comboIndex + 1}: урон {damage:F1}");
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
        /// Прерывает текущую атаку (например, при получении урона).
        /// </summary>
        public void CancelAttack()
        {
            if (!IsAttacking) return;
            EndAttack();
        }

        private void UpdateBlocking()
        {
            bool wantBlock = _controls != null && _controls.Player.Block != null && _controls.Player.Block.IsPressed();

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
        /// Пытается заблокировать входящий удар. true — урон полностью поглощён.
        /// false — стамины не хватило, блок пробит и урон проходит.
        /// </summary>
        public bool TryBlockIncomingDamage()
        {
            if (!IsBlocking) return false;
            if (stamina == null) return true;
            bool absorbed = stamina.TryConsume(blockStaminaCostPerHit);
            if (absorbed)
                Debug.Log("[Block] Удар заблокирован.");
            else
                Debug.Log("[Block] Блок пробит: недостаточно стамины.");
            return absorbed;
        }

        public void ForceStopBlocking()
        {
            IsBlocking = false;
        }

        public void EquipWeapon(WeaponItemSO newWeapon)
        {
            currentWeapon = newWeapon;
            ApplyWeaponDamageModifier();
            RefreshWeaponVisual();
            Debug.Log($"[Combat] Экипировано оружие: {(newWeapon != null ? newWeapon.ItemName : "нет")}");
        }

        /// <summary>
        /// Урон текущего оружия хранится в общем стате Damage. Модификатор
        /// пересоздаётся при смене оружия, чтобы урон не задваивался.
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

                // Модель в руке не должна участвовать в физике/рейкастах взаимодействия.
                foreach (Collider col in _weaponVisualInstance.GetComponentsInChildren<Collider>(true))
                    col.enabled = false;
                foreach (Rigidbody body in _weaponVisualInstance.GetComponentsInChildren<Rigidbody>(true))
                    Destroy(body);
            }

            bool showDefaultVisual = !hasCustomVisual && currentWeapon != null;
            if (_defaultWeaponRenderers != null)
            {
                for (int i = 0; i < _defaultWeaponRenderers.Length; i++)
                {
                    if (_defaultWeaponRenderers[i] != null)
                        _defaultWeaponRenderers[i].enabled = showDefaultVisual;
                }
            }
        }
    }
}
