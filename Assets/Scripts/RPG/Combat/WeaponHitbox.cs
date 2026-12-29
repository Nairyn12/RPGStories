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
        private BoxCollider _boxCollider;
        private float _damage;
        private GameObject _owner;
        private bool _isActive;

        // Чтобы не ударить одного и того же врага дважды за один взмах
        private HashSet<IDamageable> _hitTargets = new HashSet<IDamageable>();
        private readonly Collider[] _overlapBuffer = new Collider[24];

        private void Awake()
        {
            _collider = GetComponent<Collider>();
            _boxCollider = _collider as BoxCollider;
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

            if (_collider == null)
            {
                _collider = GetComponent<Collider>();
                _boxCollider = _collider as BoxCollider;
            }
            _collider.enabled = true;

            // Проверяем пересечение сразу, не дожидаясь следующего физического шага.
            CheckOverlaps();

            Invoke(nameof(Deactivate), Mathf.Max(0.01f, duration));
        }

        private void FixedUpdate()
        {
            if (!_isActive) return;
            CheckOverlaps();
        }

        private void CheckOverlaps()
        {
            if (_boxCollider == null && _collider == null) return;

            int mask = targetLayer.value != 0 ? targetLayer.value : ~0;
            int hitCount;

            if (_boxCollider != null)
            {
                Transform t = _boxCollider.transform;
                Vector3 scale = t.lossyScale;
                Vector3 halfExtents = Vector3.Scale(
                    _boxCollider.size * 0.5f,
                    new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                halfExtents = new Vector3(
                    Mathf.Max(0.001f, halfExtents.x),
                    Mathf.Max(0.001f, halfExtents.y),
                    Mathf.Max(0.001f, halfExtents.z));

                Vector3 center = t.TransformPoint(_boxCollider.center);
                hitCount = Physics.OverlapBoxNonAlloc(
                    center, halfExtents, _overlapBuffer, t.rotation, mask, QueryTriggerInteraction.Collide);
            }
            else
            {
                Bounds bounds = _collider.bounds;
                hitCount = Physics.OverlapBoxNonAlloc(
                    bounds.center, bounds.extents, _overlapBuffer, Quaternion.identity, mask, QueryTriggerInteraction.Collide);
            }

            for (int i = 0; i < hitCount; i++)
            {
                if (_overlapBuffer[i] != null)
                    TryHit(_overlapBuffer[i]);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isActive) return;
            TryHit(other);
        }

        private void TryHit(Collider other)
        {
            if (!_isActive || other == null) return;

            if (_owner != null &&
                (other.gameObject == _owner || other.transform.IsChildOf(_owner.transform)))
                return;

            int mask = targetLayer.value != 0 ? targetLayer.value : ~0;
            if (((1 << other.gameObject.layer) & mask) == 0) return;

            IDamageable damageable = other.GetComponentInParent<IDamageable>();
            if (damageable == null) return;

            Object damageableObject = damageable as Object;
            if (damageableObject == null) return;

            if (_hitTargets.Contains(damageable)) return;
            _hitTargets.Add(damageable);

            damageable.TakeDamage(_damage, _owner);
            float hitStrength = Mathf.Clamp(0.62f + _damage / 120f, 0.62f, 1f);
            RpgAudio.PlayHit(other.transform.position, hitStrength);
            Debug.Log($"[Hitbox] Попадание по {other.name}! Урон: {_damage:F1}");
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
    }
}
