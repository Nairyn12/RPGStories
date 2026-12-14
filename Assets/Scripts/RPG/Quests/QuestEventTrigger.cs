using UnityEngine;

namespace Game.RPG
{
    /// <summary>Триггер-зона: сообщает квестовой системе о посещении локации или событии.</summary>
    [RequireComponent(typeof(Collider))]
    public class QuestEventTrigger : MonoBehaviour
    {
        [SerializeField] private string locationId;
        [SerializeField] private string eventId;
        [SerializeField] private string requiredFlag;
        [SerializeField] private string forbiddenFlag;
        [SerializeField] private bool once = true;

        private bool _triggered;

        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (once && _triggered) return;
            if (other == null) return;
            if (other.GetComponentInParent<PlayerController>() == null &&
                other.GetComponentInParent<PlayerInventory>() == null) return;

            var manager = QuestManager.Instance;
            if (manager == null) return;
            if (!string.IsNullOrWhiteSpace(requiredFlag) && !manager.GetFlag(requiredFlag)) return;
            if (!string.IsNullOrWhiteSpace(forbiddenFlag) && manager.GetFlag(forbiddenFlag)) return;

            _triggered = true;
            if (!string.IsNullOrWhiteSpace(locationId))
                manager.ReportLocation(locationId);
            if (!string.IsNullOrWhiteSpace(eventId))
                manager.ReportEvent(eventId);
        }
    }
}
