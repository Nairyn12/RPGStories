using UnityEngine;

namespace Game.RPG
{
    public class ArrowProjectile : MonoBehaviour
    {
        private const float MaxLifetime = 8f;

        private Vector3 _velocity;
        private Vector3 _gravity;
        private float _damage;
        private GameObject _owner;
        private float _life;
        private bool _launched;

        public void Launch(GameObject owner, float damage, Vector3 targetPoint, float speed, float gravityScale = 1f)
        {
            _owner = owner;
            _damage = Mathf.Max(0f, damage);
            _gravity = Physics.gravity * Mathf.Max(0.01f, gravityScale);

            Vector3 start = transform.position;
            Vector3 to = targetPoint - start;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float horizontalDistance = flat.magnitude;
            float flightTime = Mathf.Clamp(horizontalDistance / Mathf.Max(1f, speed), 0.08f, 3f);

            // Начальная скорость для попадания в точку прицела по дуге с гравитацией.
            _velocity = (to - 0.5f * _gravity * flightTime * flightTime) / flightTime;
            if (_velocity.sqrMagnitude < 0.0001f)
                _velocity = transform.forward * Mathf.Max(1f, speed);

            transform.rotation = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
            _life = MaxLifetime;
            _launched = true;
        }

        private void Update()
        {
            if (!_launched) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _life -= dt;
            if (_life <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 position = transform.position;
            Vector3 nextPosition = position + _velocity * dt + 0.5f * _gravity * dt * dt;
            Vector3 nextVelocity = _velocity + _gravity * dt;
            Vector3 segment = nextPosition - position;
            float distance = segment.magnitude;

            if (distance > 0.0001f)
            {
                RaycastHit[] hits = Physics.RaycastAll(
                    position,
                    segment / distance,
                    distance,
                    ~0,
                    QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                for (int i = 0; i < hits.Length; i++)
                {
                    RaycastHit hit = hits[i];
                    if (hit.collider == null) continue;
                    if (IsOwnerCollider(hit.collider)) continue;

                    TryDamage(hit);
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position = nextPosition;
            _velocity = nextVelocity;
            if (_velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
        }

        private bool IsOwnerCollider(Collider col)
        {
            if (col == null || _owner == null) return false;
            return col.transform.root == _owner.transform.root ||
                   col.transform.IsChildOf(_owner.transform);
        }

        private void TryDamage(RaycastHit hit)
        {
            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable == null) return;

            Object damageableObject = damageable as Object;
            if (damageableObject == null) return;

            damageable.TakeDamage(_damage, _owner);
            RpgAudio.PlayHit(hit.point, 0.85f);
            Debug.Log($"[Arrow] Попадание по {hit.collider.name}! Урон: {_damage:F1}");
        }
    }
}
