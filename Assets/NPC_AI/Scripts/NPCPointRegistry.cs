using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG.NPC
{
    public sealed class NPCPointRegistry : MonoBehaviour
    {
        public static NPCPointRegistry Instance { get; private set; }

        private readonly Dictionary<string, NPCSchedulePoint> _points = new();
        private readonly Dictionary<string, NPCSeat> _seats = new();
        private readonly Dictionary<string, List<NPCSeat>> _seatGroups = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("[NPCPointRegistry] В сцене найден второй registry.", this);
                enabled = false;
                return;
            }

            Instance = this;
            Rebuild();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void Rebuild()
        {
            _points.Clear();
            _seats.Clear();
            _seatGroups.Clear();

            foreach (NPCSchedulePoint point in FindObjectsByType<NPCSchedulePoint>(FindObjectsSortMode.None))
                Register(point);
            foreach (NPCSeat seat in FindObjectsByType<NPCSeat>(FindObjectsSortMode.None))
                Register(seat);
        }

        public void Register(NPCSchedulePoint point)
        {
            if (point == null || string.IsNullOrWhiteSpace(point.PointId))
            {
                if (point != null)
                    Debug.LogError($"[NPCPointRegistry] Точка {point.name} не имеет PointId.", point);
                return;
            }

            if (_points.TryGetValue(point.PointId, out NPCSchedulePoint existing) && existing != point)
            {
                Debug.LogError($"[NPCPointRegistry] Дублирующийся PointId '{point.PointId}'.", point);
                return;
            }

            _points[point.PointId] = point;
        }

        public void Unregister(NPCSchedulePoint point)
        {
            if (point != null && _points.TryGetValue(point.PointId, out NPCSchedulePoint existing) && existing == point)
                _points.Remove(point.PointId);
        }

        public void Register(NPCSeat seat)
        {
            if (seat == null || string.IsNullOrWhiteSpace(seat.SeatId) || string.IsNullOrWhiteSpace(seat.SeatGroupId))
            {
                if (seat != null)
                    Debug.LogError($"[NPCPointRegistry] Стул {seat.name} не имеет SeatId или SeatGroupId.", seat);
                return;
            }

            if (_seats.TryGetValue(seat.SeatId, out NPCSeat existing) && existing != seat)
            {
                Debug.LogError($"[NPCPointRegistry] Дублирующийся SeatId '{seat.SeatId}'.", seat);
                return;
            }

            _seats[seat.SeatId] = seat;
            if (!_seatGroups.TryGetValue(seat.SeatGroupId, out List<NPCSeat> group))
            {
                group = new List<NPCSeat>();
                _seatGroups.Add(seat.SeatGroupId, group);
            }

            if (!group.Contains(seat))
                group.Add(seat);
        }

        public void Unregister(NPCSeat seat)
        {
            if (seat == null)
                return;

            if (_seats.TryGetValue(seat.SeatId, out NPCSeat existing) && existing == seat)
                _seats.Remove(seat.SeatId);

            if (_seatGroups.TryGetValue(seat.SeatGroupId, out List<NPCSeat> group))
            {
                group.Remove(seat);
                if (group.Count == 0)
                    _seatGroups.Remove(seat.SeatGroupId);
            }
        }

        public bool TryGetPoint(string pointId, out NPCSchedulePoint point)
        {
            if (string.IsNullOrWhiteSpace(pointId))
            {
                point = null;
                return false;
            }

            return _points.TryGetValue(pointId, out point) && point != null;
        }

        public bool TryGetAvailableSeat(string groupId, string preferredSeatId, out NPCSeat seat)
        {
            seat = null;
            if (string.IsNullOrWhiteSpace(groupId))
                return false;

            if (!string.IsNullOrWhiteSpace(preferredSeatId)
                && _seats.TryGetValue(preferredSeatId, out NPCSeat preferred)
                && preferred != null
                && preferred.SeatGroupId == groupId
                && preferred.IsAvailable)
            {
                seat = preferred;
                return true;
            }

            if (!_seatGroups.TryGetValue(groupId, out List<NPCSeat> group))
                return false;

            foreach (NPCSeat candidate in group)
            {
                if (candidate != null && candidate.IsAvailable)
                {
                    seat = candidate;
                    return true;
                }
            }

            return false;
        }

        public bool TryReserveSeat(string groupId, string preferredSeatId, NPCBrain owner, out NPCSeat seat)
        {
            if (TryGetAvailableSeat(groupId, preferredSeatId, out seat) && seat.TryReserve(owner))
                return true;

            seat = null;
            return false;
        }
    }
}
