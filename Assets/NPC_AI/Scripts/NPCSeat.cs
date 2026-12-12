using UnityEngine;

namespace Game.RPG.NPC
{
    public sealed class NPCSeat : MonoBehaviour
    {
        [SerializeField] private string seatId;
        [SerializeField] private string seatGroupId;
        [SerializeField] private Transform approachPoint;
        [SerializeField] private Transform sitPose;

        private NPCBrain _owner;

        public string SeatId => seatId;
        public string SeatGroupId => seatGroupId;
        public Transform ApproachPoint => approachPoint;
        public Transform SitPose => sitPose;
        public bool IsAvailable => _owner == null;
        public NPCBrain Owner => _owner;

        private void OnEnable()
        {
            if (NPCPointRegistry.Instance != null)
                NPCPointRegistry.Instance.Register(this);
        }

        private void OnDisable()
        {
            _owner = null;
            if (NPCPointRegistry.Instance != null)
                NPCPointRegistry.Instance.Unregister(this);
        }

        public bool TryReserve(NPCBrain owner)
        {
            if (owner == null || (_owner != null && _owner != owner))
                return false;

            _owner = owner;
            return true;
        }

        public void Release(NPCBrain owner)
        {
            if (_owner == owner)
                _owner = null;
        }

        private void OnValidate()
        {
            if (approachPoint == null)
                Debug.LogWarning($"[NPCSeat] {name}: не назначен ApproachPoint.", this);
            if (sitPose == null)
                Debug.LogWarning($"[NPCSeat] {name}: не назначен SitPose.", this);
        }
    }
}
