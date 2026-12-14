using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>Хранит состояние Ink-диалогов между разговорами и сохраняет его в сейв.</summary>
    public class DialogueStateManager : MonoBehaviour, ISaveable
    {
        private const int SaveVersion = 1;

        [Serializable]
        public class DialogueStateEntry
        {
            public string DialogueId;
            public string StoryStateJson;
        }

        [Serializable]
        public class FlagEntry
        {
            public string FlagId;
            public bool Value;
        }

        [Serializable]
        public class SaveData
        {
            public int Version = SaveVersion;
            public List<DialogueStateEntry> Entries = new();
            public List<FlagEntry> Flags = new();
        }

        private readonly Dictionary<string, string> _states =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, bool> _flags =
            new(StringComparer.OrdinalIgnoreCase);

        public string SaveKey => "DialogueStateManager";

        public bool TryGetState(string dialogueId, out string stateJson)
        {
            if (string.IsNullOrWhiteSpace(dialogueId))
            {
                stateJson = null;
                return false;
            }
            return _states.TryGetValue(dialogueId, out stateJson) &&
                   !string.IsNullOrWhiteSpace(stateJson);
        }

        public void SaveState(string dialogueId, string stateJson)
        {
            if (string.IsNullOrWhiteSpace(dialogueId) || string.IsNullOrWhiteSpace(stateJson))
                return;
            _states[dialogueId] = stateJson;
        }

        public void ClearState(string dialogueId)
        {
            if (string.IsNullOrWhiteSpace(dialogueId)) return;
            _states.Remove(dialogueId);
        }

        public bool GetFlag(string flagId)
        {
            if (string.IsNullOrWhiteSpace(flagId)) return false;
            return _flags.TryGetValue(flagId, out bool value) && value;
        }

        public void SetFlag(string flagId, bool value)
        {
            if (string.IsNullOrWhiteSpace(flagId)) return;
            if (value) _flags[flagId] = true;
            else _flags.Remove(flagId);
        }

        public void ClearFlag(string flagId)
        {
            if (string.IsNullOrWhiteSpace(flagId)) return;
            _flags.Remove(flagId);
        }

        public string CaptureState()
        {
            var data = new SaveData { Version = SaveVersion };
            foreach (var pair in _states)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value))
                    continue;
                data.Entries.Add(new DialogueStateEntry
                {
                    DialogueId = pair.Key,
                    StoryStateJson = pair.Value
                });
            }
            foreach (var pair in _flags)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || !pair.Value) continue;
                data.Flags.Add(new FlagEntry { FlagId = pair.Key, Value = true });
            }
            return JsonUtility.ToJson(data);
        }

        public void RestoreState(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                _states.Clear();
                _flags.Clear();
                return;
            }

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[DialogueState] Не удалось прочитать сохранение диалогов: {exception.Message}");
                return;
            }

            if (data == null) return;

            _states.Clear();
            _flags.Clear();

            if (data.Entries != null)
            {
                foreach (var entry in data.Entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.DialogueId)) continue;
                    if (string.IsNullOrWhiteSpace(entry.StoryStateJson)) continue;
                    _states[entry.DialogueId] = entry.StoryStateJson;
                }
            }

            if (data.Flags != null)
            {
                foreach (var flag in data.Flags)
                {
                    if (flag == null || string.IsNullOrWhiteSpace(flag.FlagId) || !flag.Value) continue;
                    _flags[flag.FlagId] = true;
                }
            }
        }
    }
}
