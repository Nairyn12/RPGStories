using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Здоровье животного. Принимает урон от игрока (WeaponHitbox) и других животных.
    /// Труп остаётся на месте и исчезает, когда игрок уходит достаточно далеко.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AnimalHealth : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] private float maxHealth = 10f;
        [SerializeField, Min(0f)] private float corpseDespawnDelay = 2f;
        [SerializeField, Min(1f)] private float corpseDespawnDistance = 35f;

        private AnimalWanderer _owner;
        private Collider _hitCollider;
        private Collider[] _colliders;
        private float _currentHealth;
        private bool _dead;
        private float _deathTime;
        private Transform _player;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => _currentHealth;
        public float HealthFraction => maxHealth > 0f ? Mathf.Clamp01(_currentHealth / maxHealth) : 0f;
        public bool IsDead => _dead;

        private void Awake()
        {
            _owner = GetComponent<AnimalWanderer>();
            _hitCollider = GetComponent<Collider>();
            _colliders = GetComponentsInChildren<Collider>(true);
            _currentHealth = maxHealth;
        }

        private void Start()
        {
            RefreshPlayer();
        }

        private void RefreshPlayer()
        {
            if (_player != null) return;
            var world = AnimalWorld.Instance;
            if (world != null && world.PlayerTransform != null)
            {
                _player = world.PlayerTransform;
                return;
            }
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) _player = pc.transform;
        }

        public void TakeDamage(float amount, GameObject source = null)
        {
            if (_dead || amount <= 0f) return;

            _currentHealth = Mathf.Max(0f, _currentHealth - amount);
            if (_currentHealth <= 0f)
            {
                _dead = true;
                _deathTime = Time.time;
                TestIslandAudioManager.PlayDeath(transform.position);
                if (_colliders != null)
                {
                    for (int i = 0; i < _colliders.Length; i++)
                        if (_colliders[i] != null) _colliders[i].enabled = false;
                }
                else if (_hitCollider != null)
                {
                    _hitCollider.enabled = false;
                }
                if (_owner != null) _owner.HandleDeath(source);
                AnimalWorld.NotifyDeath(_owner);
                return;
            }

            if (_owner != null) _owner.HandleDamage(amount, source);
        }

        /// <summary>Лечение/сброс используются при тестах и при необходимости.</summary>
        public void RestoreFullHealth()
        {
            if (_dead) return;
            _currentHealth = maxHealth;
        }

        private void Update()
        {
            if (!_dead) return;
            if (Time.time - _deathTime < corpseDespawnDelay) return;

            RefreshPlayer();
            if (_player == null) return;

            Vector3 delta = _player.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > corpseDespawnDistance * corpseDespawnDistance)
                Destroy(gameObject);
        }
    }
}
