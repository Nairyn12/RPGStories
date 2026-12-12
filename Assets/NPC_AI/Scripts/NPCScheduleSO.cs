using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG.NPC
{
    [CreateAssetMenu(fileName = "NPCSchedule", menuName = "RPG/NPC AI/Schedule")]
    public sealed class NPCScheduleSO : ScriptableObject
    {
        public const int MinutesPerDay = 24 * 60;

        [SerializeField] private List<NPCScheduleEntry> entries = new();
        [SerializeField] private NPCScheduleEntry defaultEntry = new();

        public IReadOnlyList<NPCScheduleEntry> Entries => entries;
        public NPCScheduleEntry DefaultEntry => defaultEntry;

        public NPCScheduleEntry GetCurrentEntry(int minuteOfDay)
        {
            int minute = PositiveModulo(minuteOfDay, MinutesPerDay);

            foreach (NPCScheduleEntry entry in entries)
            {
                if (entry != null && entry.ContainsMinute(minute))
                    return entry;
            }

            return defaultEntry;
        }

        public NPCScheduleEntry GetNextEntry(int minuteOfDay)
        {
            NPCScheduleEntry next = null;
            int shortestDelta = int.MaxValue;
            int minute = PositiveModulo(minuteOfDay, MinutesPerDay);

            foreach (NPCScheduleEntry entry in entries)
            {
                if (entry == null || !entry.HasValidInterval)
                    continue;

                int delta = PositiveModulo(entry.StartMinuteOfDay - minute, MinutesPerDay);
                if (delta == 0)
                    delta = MinutesPerDay;

                if (delta < shortestDelta)
                {
                    shortestDelta = delta;
                    next = entry;
                }
            }

            return next;
        }

        public static int GetMinutesUntilStart(NPCScheduleEntry entry, int minuteOfDay)
        {
            if (entry == null)
                return int.MaxValue;

            return PositiveModulo(entry.StartMinuteOfDay - minuteOfDay, MinutesPerDay);
        }

        private void OnValidate()
        {
            if (defaultEntry == null)
            {
                Debug.LogError($"[NPCScheduleSO] {name}: отсутствует действие по умолчанию.", this);
                return;
            }

            ValidateTarget(defaultEntry, "действие по умолчанию");

            int[] occupiedBy = new int[MinutesPerDay];
            for (int i = 0; i < entries.Count; i++)
            {
                NPCScheduleEntry entry = entries[i];
                if (entry == null)
                {
                    Debug.LogError($"[NPCScheduleSO] {name}: запись {i} пуста.", this);
                    continue;
                }

                if (!entry.HasValidInterval)
                {
                    Debug.LogError($"[NPCScheduleSO] {name}: запись {i} имеет одинаковое время начала и окончания.", this);
                    continue;
                }

                ValidateTarget(entry, $"запись {i}");

                for (int minute = 0; minute < MinutesPerDay; minute++)
                {
                    if (!entry.ContainsMinute(minute))
                        continue;

                    if (occupiedBy[minute] != 0)
                    {
                        Debug.LogError($"[NPCScheduleSO] {name}: записи {occupiedBy[minute] - 1} и {i} пересекаются.", this);
                        break;
                    }

                    occupiedBy[minute] = i + 1;
                }
            }
        }

        private void ValidateTarget(NPCScheduleEntry entry, string label)
        {
            if (!entry.HasRequiredTarget())
                Debug.LogError($"[NPCScheduleSO] {name}: {label} не содержит обязательный ID назначения.", this);
        }

        private static int PositiveModulo(int value, int modulus)
        {
            int result = value % modulus;
            return result < 0 ? result + modulus : result;
        }
    }
}
