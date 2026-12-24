using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [RequireComponent(typeof(Collider))]
    public class WeaponHitbox : MonoBehaviour
    {
        [Tooltip("Слой, по которому может бить оружие (например, Enemy)")]
        public LayerMask targetLayer;

        private Collider _collider;
        private float _damage;
        private GameObject _owner;
        private bool _isActive;

        // Чтобы не ударить одного и того же врага дважды за один взмах
        private HashSet<IDamageable> _hitTargets = new HashSet<IDamageable>();

        private void Awake()
        {
            _collider = GetComponent<Collider>();
            _collider.isTrigger = true;
            _collider.enabled = false;
        }

        public void Activate(GameObject owner, float damage, float duration)
        {
            CancelInvoke(nameof(Deactivate));
            _owner = owner;
            _damage = damage;
            _isActive = true;
            _hitTargets.Clear();

            if (_collider == null) _collider = GetComponent<Collider>();
            _collider.enabled = true;

            Invoke(nameof(Deactivate), Mathf.Max(0.01f, duration));
        }

        private void Deactivate()
        {
            _isActive = false;
            if (_collider != null) _collider.enabled = false;
        }

        public void ForceDeactivate()
        {
            CancelInvoke(nameof(Deactivate));
            Deactivate();
        }

        private void OnDisable()
        {
            ForceDeactivate();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isActive) return;
            if (other.gameObject == _owner) return;

            if (other.TryGetComponent(out IDamageable damageable))
            {
                if (!_hitTargets.Contains(damageable))
                {
                    _hitTargets.Add(damageable);
                    damageable.TakeDamage(_damage, _owner);
                    float hitStrength = Mathf.Clamp(0.62f + _damage / 120f, 0.62f, 1f);
                    RpgAudio.PlayHit(other.transform.position, hitStrength);
                    Debug.Log($"[Hitbox] Попадание по {other.name}! Урон: {_damage:F1}");
                }
            }
        }
    }
}
