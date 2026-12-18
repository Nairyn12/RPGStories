using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG.NPC
{
    [RequireComponent(typeof(Animator))]
    public sealed class NPCAnimatorDriver : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float transitionDuration = 0.15f;

        private readonly HashSet<string> _missingStates = new();
        private Animator _animator;
        private NPCAnimationProfile _profile = new();
        private string _currentState;
        private bool _locomotionEnabled = true;
        private bool _isSitting;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
        }

        public void Configure(NPCAnimationProfile profile)
        {
            _profile = profile ?? new NPCAnimationProfile();
        }

        public void BeginTravel()
        {
            _locomotionEnabled = true;
            _isSitting = false;
        }

        public void SetMovementSpeed(float currentSpeed, float runSpeed)
        {
            if (!_locomotionEnabled)
                return;

            float normalizedSpeed = runSpeed > 0f ? Mathf.Clamp01(currentSpeed / runSpeed) : 0f;
            if (normalizedSpeed < 0.05f)
                PlayState(_profile.IdleState);
            else if (normalizedSpeed < 0.7f)
                PlayState(_profile.WalkState);
            else
                PlayState(_profile.RunState);
        }

        public void SetActivity(NPCActionType action)
        {
            _locomotionEnabled = false;
            PlayState(_profile.GetActionState(action));
        }

        public void BeginSit()
        {
            _locomotionEnabled = false;
            PlayState(_profile.SitDownState);
        }

        public void SetSitting(bool value)
        {
            _isSitting = value;
            _locomotionEnabled = false;
            if (value)
                PlayState(_profile.SittingIdleState);
        }

        public void BeginStand()
        {
            _locomotionEnabled = false;
            PlayState(_profile.StandUpState);
        }

        private float? _speedBeforeSleep;

        public void SetSleeping(bool value, bool settledPose = false)
        {
            if (!value)
            {
                if (_speedBeforeSleep.HasValue && _animator != null)
                    _animator.speed = _speedBeforeSleep.Value;
                _speedBeforeSleep = null;
                return;
            }

            _locomotionEnabled = false;
            if (!settledPose)
            {
                PlayState(_profile.SleepState);
                return;
            }

            // The imported clip raises the feet during its entrance; the bed is aligned to its hold pose.
            int state = Animator.StringToHash(_profile.SleepState);
            if (_animator != null && _animator.HasState(0, state))
            {
                _currentState = _profile.SleepState;
                _speedBeforeSleep ??= _animator.speed;
                _animator.Play(state, 0, 0.95f);
                _animator.Update(0f);
                _animator.speed = 0f;
            }
        }

        public void BeginTalk()
        {
            _locomotionEnabled = false;
            PlayState(_isSitting ? _profile.SittingTalkState : _profile.TalkState);
        }

        private void PlayState(string stateName)
        {
            if (_animator == null || string.IsNullOrWhiteSpace(stateName) || _currentState == stateName)
                return;

            int stateHash = Animator.StringToHash($"Base Layer.{stateName}");
            if (!_animator.HasState(0, stateHash))
            {
                if (_missingStates.Add(stateName))
                    Debug.LogWarning($"[NPCAnimatorDriver] В controller отсутствует state '{stateName}'.", this);
                return;
            }

            _animator.CrossFadeInFixedTime(stateHash, transitionDuration);
            _currentState = stateName;
        }

        private void OnValidate()
        {
            transitionDuration = Mathf.Max(0f, transitionDuration);
        }
    }
}
