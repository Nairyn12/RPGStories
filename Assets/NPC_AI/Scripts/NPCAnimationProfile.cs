using System;
using UnityEngine;

namespace Game.RPG.NPC
{
    public enum NPCIdleAnimation
    {
        NPCIdle,
        ThoughtfulHeadNod
    }

    public enum NPCWalkAnimation
    {
        Walking,
        DrunkWalkingTurn,
        InjuredWalking,
        PoleWalking,
        LeftStrafeWalking,
        RightStrafeWalking,
        StartWalking,
        StopWalking
    }

    public enum NPCRunAnimation
    {
        Running,
        Running1,
        Running2
    }

    public enum NPCStandingActionAnimation
    {
        NPCIdle,
        Talking,
        Talking1,
        ThoughtfulHeadNod
    }

    public enum NPCSittingAnimation
    {
        Sitting,
        Sitting1,
        SittingIdle,
        SittingIdle1,
        SittingIdle2,
        SittingTalking
    }

    public enum NPCSleepAnimation
    {
        LyingDown
    }

    public enum NPCSitDownAnimation
    {
        StandToSit,
        Sitting,
        Sitting1
    }

    public enum NPCStandUpAnimation
    {
        SitToStand
    }

    [Serializable]
    public sealed class NPCAnimationProfile
    {
        [Header("Locomotion")]
        [SerializeField] private NPCIdleAnimation idle = NPCIdleAnimation.NPCIdle;
        [SerializeField] private NPCWalkAnimation walk = NPCWalkAnimation.Walking;
        [SerializeField] private NPCRunAnimation run = NPCRunAnimation.Running;

        [Header("Standing Actions")]
        [SerializeField] private NPCStandingActionAnimation work = NPCStandingActionAnimation.NPCIdle;
        [SerializeField] private NPCStandingActionAnimation eat = NPCStandingActionAnimation.NPCIdle;
        [SerializeField] private NPCStandingActionAnimation talk = NPCStandingActionAnimation.Talking;

        [Header("Sitting")]
        [SerializeField] private NPCSitDownAnimation standToSit = NPCSitDownAnimation.StandToSit;
        [SerializeField] private NPCSittingAnimation sittingIdle = NPCSittingAnimation.SittingIdle;
        [SerializeField] private NPCSittingAnimation sittingTalk = NPCSittingAnimation.SittingTalking;
        [SerializeField] private NPCStandUpAnimation sitToStand = NPCStandUpAnimation.SitToStand;

        [Header("Sleep")]
        [SerializeField] private NPCSleepAnimation sleep = NPCSleepAnimation.LyingDown;

        public string IdleState => idle.ToString();
        public string WalkState => walk.ToString();
        public string RunState => run.ToString();
        public string TalkState => talk.ToString();
        public string SitDownState => standToSit.ToString();
        public string SittingIdleState => sittingIdle.ToString();
        public string SittingTalkState => sittingTalk.ToString();
        public string StandUpState => sitToStand.ToString();
        public string SleepState => sleep.ToString();

        public string GetActionState(NPCActionType action)
        {
            return action switch
            {
                NPCActionType.Work => work.ToString(),
                NPCActionType.Eat => eat.ToString(),
                NPCActionType.Talk => talk.ToString(),
                _ => IdleState
            };
        }
    }
}
