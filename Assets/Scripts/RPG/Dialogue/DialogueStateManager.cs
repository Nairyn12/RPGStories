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
        public class SaveData
        {
            public int Version = SaveVersion;
            public List<DialogueStateEntry> Entries = new();
        }

        private readonly Dictionary<string, string> _states =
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
            return JsonUtility.ToJson(data);
        }

        public void RestoreState(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                _states.Clear();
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
            if (data.Entries == null) return;

            foreach (var entry in data.Entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.DialogueId)) continue;
                if (string.IsNullOrWhiteSpace(entry.StoryStateJson)) continue;
                _states[entry.DialogueId] = entry.StoryStateJson;
            }
        }
    }
}
