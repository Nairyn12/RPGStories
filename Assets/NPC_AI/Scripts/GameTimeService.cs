using System;
using UnityEngine;

namespace Game.RPG.NPC
{
    public sealed class GameTimeService : MonoBehaviour
    {
        public static GameTimeService Instance { get; private set; }

        [Header("Initial Time")]
        [SerializeField, Min(1)] private int initialDay = 1;
        [SerializeField, Range(0, 23)] private int initialHour = 8;
        [SerializeField, Range(0, 59)] private int initialMinute;
        [SerializeField, Min(0.01f)] private float realSecondsPerGameMinute = 1f;
        [SerializeField] private bool startPaused;

        private double _totalMinutes;
        private float _elapsedRealSeconds;
        private bool _isPaused;

        public int CurrentDay => Mathf.FloorToInt((float)(_totalMinutes / MinutesPerDay)) + 1;
        public int Hour => MinuteOfDay / 60;
        public int Minute => MinuteOfDay % 60;
        public int MinuteOfDay => PositiveModulo(Mathf.FloorToInt((float)_totalMinutes), MinutesPerDay);
        public bool IsPaused => _isPaused;
        public float RealSecondsPerGameMinute => realSecondsPerGameMinute;

        public event Action<int> OnMinuteChanged;
        public event Action<int> OnHourChanged;
        public event Action<int> OnDayChanged;

        private const int MinutesPerDay = 24 * 60;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("[GameTimeService] В сцене найден второй экземпляр сервиса времени.", this);
                enabled = false;
                return;
            }

            Instance = this;
            _isPaused = startPaused;
            _totalMinutes = ToTotalMinutes(initialDay, initialHour, initialMinute);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (_isPaused)
                return;

            _elapsedRealSeconds += Time.deltaTime;
            float secondsPerMinute = Mathf.Max(0.01f, realSecondsPerGameMinute);

            while (_elapsedRealSeconds >= secondsPerMinute)
            {
                _elapsedRealSeconds -= secondsPerMinute;
                AdvanceMinute();
            }
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
        }

        public void SetTime(int day, int hour, int minute)
        {
            int previousDay = CurrentDay;
            int previousHour = Hour;
            int previousMinuteOfDay = MinuteOfDay;

            _totalMinutes = ToTotalMinutes(day, hour, minute);
            _elapsedRealSeconds = 0f;

            if (CurrentDay != previousDay)
                OnDayChanged?.Invoke(CurrentDay);
            if (Hour != previousHour)
                OnHourChanged?.Invoke(Hour);
            if (MinuteOfDay != previousMinuteOfDay)
                OnMinuteChanged?.Invoke(MinuteOfDay);
        }

        private void AdvanceMinute()
        {
            int previousDay = CurrentDay;
            int previousHour = Hour;

            _totalMinutes += 1d;

            if (CurrentDay != previousDay)
                OnDayChanged?.Invoke(CurrentDay);
            if (Hour != previousHour)
                OnHourChanged?.Invoke(Hour);

            OnMinuteChanged?.Invoke(MinuteOfDay);
        }

        private static double ToTotalMinutes(int day, int hour, int minute)
        {
            int safeDay = Mathf.Max(1, day);
            int safeHour = Mathf.Clamp(hour, 0, 23);
            int safeMinute = Mathf.Clamp(minute, 0, 59);
            return (safeDay - 1) * MinutesPerDay + safeHour * 60 + safeMinute;
        }

        private static int PositiveModulo(int value, int modulus)
        {
            int result = value % modulus;
            return result < 0 ? result + modulus : result;
        }

        private void OnValidate()
        {
            initialDay = Mathf.Max(1, initialDay);
            initialHour = Mathf.Clamp(initialHour, 0, 23);
            initialMinute = Mathf.Clamp(initialMinute, 0, 59);
            realSecondsPerGameMinute = Mathf.Max(0.01f, realSecondsPerGameMinute);
        }
    }
}
