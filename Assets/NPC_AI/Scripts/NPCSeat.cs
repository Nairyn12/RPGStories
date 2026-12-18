using System.Collections;
using UnityEngine;

namespace Game.RPG.NPC
{
    public sealed class NPCSeat : MonoBehaviour
    {
        [SerializeField] private string seatId;
        [SerializeField] private string seatGroupId;
        [SerializeField] private Transform approachPoint;
        [SerializeField] private Transform sitPose;

        [SerializeField, Min(0f)] private float pullDistance;
        [SerializeField, Min(0f)] private float slideDuration = 0.3f;

        private NPCBrain _owner;
        private Vector3 _insertedPosition;

        public bool Slides => pullDistance > 0f;

        public string SeatId => seatId;
        public string SeatGroupId => seatGroupId;
        public Transform ApproachPoint => approachPoint;
        public Transform SitPose => sitPose;
        public bool IsAvailable => _owner == null;
        public NPCBrain Owner => _owner;

        private void OnEnable()
        {
            _insertedPosition = transform.position;
            if (NPCPointRegistry.Instance != null)
                NPCPointRegistry.Instance.Register(this);
        }

        private void OnDisable()
        {
            if (_owner != null)
                Release(_owner);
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
            if (owner == null || _owner != owner)
                return;

            if (Slides)
                transform.position = _insertedPosition;
            _owner = null;
        }

        public IEnumerator Slide(bool pulledOut, Transform passenger = null)
        {
            if (!Slides || sitPose == null)
                yield break;

            Vector3 start = transform.position;
            Vector3 end = _insertedPosition - (pulledOut ? sitPose.forward * pullDistance : Vector3.zero);
            float elapsed = 0f;
            while (true)
            {
                float t = slideDuration > 0f ? Mathf.Clamp01(elapsed / slideDuration) : 1f;
                Vector3 position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t));
                Vector3 delta = position - transform.position;
                transform.position = position;
                if (passenger != null)
                    passenger.position += delta;
                if (t >= 1f)
                    yield break;
                yield return null;
                elapsed += Time.deltaTime;
            }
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
