using UnityEngine;

namespace Game.RPG.NPC
{
    [RequireComponent(typeof(Animator))]
    public sealed class NPCAnimatorDriver : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int SitHash = Animator.StringToHash("Sit");
        private static readonly int StandHash = Animator.StringToHash("Stand");
        private static readonly int TalkHash = Animator.StringToHash("Talk");
        private static readonly int SleepHash = Animator.StringToHash("Sleep");
        private static readonly int IsSittingHash = Animator.StringToHash("IsSitting");
        private static readonly int ActivityHash = Animator.StringToHash("Activity");

        private Animator _animator;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
        }

        public void SetMovementSpeed(float currentSpeed, float runSpeed)
        {
            float normalizedSpeed = runSpeed > 0f ? Mathf.Clamp01(currentSpeed / runSpeed) : 0f;
            _animator.SetFloat(SpeedHash, normalizedSpeed, 0.1f, Time.deltaTime);
        }

        public void SetActivity(NPCActionType action)
        {
            _animator.SetInteger(ActivityHash, (int)action);
        }

        public void BeginSit()
        {
            ResetTransientTriggers();
            _animator.SetTrigger(SitHash);
        }

        public void SetSitting(bool value)
        {
            _animator.SetBool(IsSittingHash, value);
        }

        public void BeginStand()
        {
            ResetTransientTriggers();
            _animator.SetTrigger(StandHash);
        }

        public void SetSleeping(bool value)
        {
            _animator.SetBool(SleepHash, value);
        }

        public void BeginTalk()
        {
            ResetTransientTriggers();
            _animator.SetTrigger(TalkHash);
        }

        public void ResetTransientTriggers()
        {
            _animator.ResetTrigger(SitHash);
            _animator.ResetTrigger(StandHash);
            _animator.ResetTrigger(TalkHash);
        }
    }
}
