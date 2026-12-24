using UnityEngine;

namespace Game.RPG
{
    /// <summary>Убиваемый NPC: при смерти отправляет событие квестовой системы.</summary>
    public class KillableNpc : MonoBehaviour, IDamageable
    {
        [SerializeField] private string actorId = "npc";
        [SerializeField] private string killEventId;
        [SerializeField] private float maxHealth = 30f;
        [SerializeField] private bool disableCollidersOnDeath = true;

        private float _health;
        public string ActorId => actorId;
        public bool IsDead { get; private set; }

        private void Awake()
        {
            _health = maxHealth;
        }

        public void TakeDamage(float amount, GameObject source = null)
        {
            if (IsDead || amount <= 0f) return;
            _health -= amount;
            if (_health > 0f) return;
            Die();
        }

        private void Die()
        {
            IsDead = true;
            _health = 0f;
            RpgAudio.PlayDeath(transform.position);

            string eventId = !string.IsNullOrWhiteSpace(killEventId)
                ? killEventId
                : $"{actorId}_killed";

            if (QuestManager.Instance != null)
                QuestManager.Instance.ReportEvent(eventId);

            if (disableCollidersOnDeath)
            {
                foreach (var col in GetComponentsInChildren<Collider>())
                    if (col != null) col.enabled = false;
            }

            Debug.Log($"[KillableNpc] {actorId} убит, событие: {eventId}");
        }
    }
}
