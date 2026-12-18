using UnityEngine;

namespace Game.RPG.NPC
{
    public sealed class NPCSchedulePoint : MonoBehaviour
    {
        [SerializeField] private string pointId;
        [SerializeField, Min(0.05f)] private float arrivalRadius = 0.25f;
        [SerializeField] private bool alignRotationOnArrival = true;

        [SerializeField] private Transform sleepPose;

        public Transform SleepPose => sleepPose;
        public string PointId => pointId;
        public float ArrivalRadius => arrivalRadius;
        public bool AlignRotationOnArrival => alignRotationOnArrival;

        private void OnEnable()
        {
            if (NPCPointRegistry.Instance != null)
                NPCPointRegistry.Instance.Register(this);
        }

        private void OnDisable()
        {
            if (NPCPointRegistry.Instance != null)
                NPCPointRegistry.Instance.Unregister(this);
        }

        private void OnValidate()
        {
            arrivalRadius = Mathf.Max(0.05f, arrivalRadius);
        }
    }
}
