using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Точка сидения для простых NPC-имитаций TestIsland.
    /// SitPose задаёт положение и поворот корня NPC, когда он сидит.
    /// </summary>
    public sealed class SimpleNpcSeat : MonoBehaviour
    {
        [SerializeField] private Transform sitPose;

        public Transform SitPose => sitPose;

        public Vector3 SitPosition => sitPose != null ? sitPose.position : transform.position;
        public Quaternion SitRotation => sitPose != null ? sitPose.rotation : transform.rotation;
    }
}
