using System;
using UnityEngine;

namespace Game.RPG.NPC
{
    [Serializable]
    public sealed class NPCScheduleEntry
    {
        [Header("Time")]
        [SerializeField, Range(0, 23)] private int startHour;
        [SerializeField, Range(0, 59)] private int startMinute;
        [SerializeField, Range(0, 23)] private int endHour;
        [SerializeField, Range(0, 59)] private int endMinute;

        [Header("Action")]
        [SerializeField] private NPCActionType action = NPCActionType.Idle;
        [SerializeField] private string pointId;
        [SerializeField] private string seatGroupId;
        [SerializeField] private string preferredSeatId;
        [SerializeField] private NPCMovementPace movementPace = NPCMovementPace.Walk;

        public int StartHour => startHour;
        public int StartMinute => startMinute;
        public int EndHour => endHour;
        public int EndMinute => endMinute;
        public int StartMinuteOfDay => startHour * 60 + startMinute;
        public int EndMinuteOfDay => endHour * 60 + endMinute;
        public NPCActionType Action => action;
        public string PointId => pointId;
        public string SeatGroupId => seatGroupId;
        public string PreferredSeatId => preferredSeatId;
        public NPCMovementPace MovementPace => movementPace;
        public bool HasValidInterval => StartMinuteOfDay != EndMinuteOfDay;
        public bool UsesSeat => action == NPCActionType.Sit;

        public bool ContainsMinute(int minuteOfDay)
        {
            if (!HasValidInterval)
                return false;

            int minute = PositiveModulo(minuteOfDay, NPCScheduleSO.MinutesPerDay);
            int start = StartMinuteOfDay;
            int end = EndMinuteOfDay;

            if (start < end)
                return minute >= start && minute < end;

            return minute >= start || minute < end;
        }

        public bool HasRequiredTarget()
        {
            return UsesSeat
                ? !string.IsNullOrWhiteSpace(seatGroupId)
                : !string.IsNullOrWhiteSpace(pointId);
        }

        private static int PositiveModulo(int value, int modulus)
        {
            int result = value % modulus;
            return result < 0 ? result + modulus : result;
        }
    }
}
