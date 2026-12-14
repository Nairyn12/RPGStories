using Game.RPG;
using NUnit.Framework;
using UnityEngine;

namespace Game.RPG.Tests
{
    public class DialogueStateManagerTests
    {
        private GameObject _go;
        private DialogueStateManager _manager;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("DialogueStateTest");
            _manager = _go.AddComponent<DialogueStateManager>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        [Test]
        public void SetFlag_True_GetFlagReturnsTrue()
        {
            _manager.SetFlag("trader_greeted", true);

            Assert.IsTrue(_manager.GetFlag("trader_greeted"), "Установленный флаг должен читаться как true.");
        }

        [Test]
        public void SetFlag_False_RemovesFlag()
        {
            _manager.SetFlag("trader_greeted", true);
            _manager.SetFlag("trader_greeted", false);

            Assert.IsFalse(_manager.GetFlag("trader_greeted"), "Флаг со значением false должен исчезать.");
        }

        [Test]
        public void ClearFlag_RemovesExistingFlag()
        {
            _manager.SetFlag("trader_greeted", true);
            _manager.ClearFlag("trader_greeted");

            Assert.IsFalse(_manager.GetFlag("trader_greeted"), "ClearFlag должен снимать флаг.");
        }

        [Test]
        public void SaveState_EmptyJson_DoesNotOverwriteExistingState()
        {
            _manager.SaveState("trader_pilot", "{\"Variables\":[]}");
            _manager.SaveState("trader_pilot", "   ");

            Assert.IsTrue(_manager.TryGetState("trader_pilot", out string state) && state.Length > 0,
                "Пустой JSON не должен затирать сохранённое состояние диалога.");
        }

        [Test]
        public void CaptureState_ThenRestoreState_RoundtripsDialogueStateAndFlags()
        {
            _manager.SaveState("trader_pilot", "{\"Format\":\"variables\",\"Variables\":[]}");
            _manager.SetFlag("trader_greeted", true);
            string json = _manager.CaptureState();

            var restoredGo = new GameObject("DialogueStateRestoreTest");
            try
            {
                var restored = restoredGo.AddComponent<DialogueStateManager>();
                restored.RestoreState(json);

                Assert.IsTrue(restored.TryGetState("trader_pilot", out string state) && state.Length > 0,
                    "Состояние диалога должно переживать CaptureState/RestoreState.");
                Assert.IsTrue(restored.GetFlag("trader_greeted"), "Флаг должен переживать CaptureState/RestoreState.");
            }
            finally
            {
                Object.DestroyImmediate(restoredGo);
            }
        }

        [Test]
        public void RestoreState_LegacyFormatWithoutFlags_RestoresEntriesAndClearsFlags()
        {
            _manager.SetFlag("old_flag", true);
            const string legacyJson =
                "{\"Version\":1,\"Entries\":[{\"DialogueId\":\"trader_pilot\",\"StoryStateJson\":\"legacy\"}]}";

            _manager.RestoreState(legacyJson);

            Assert.IsTrue(_manager.TryGetState("trader_pilot", out string state) && state == "legacy",
                "Старый сейв без Flags должен восстанавливать состояния диалогов.");
            Assert.IsFalse(_manager.GetFlag("old_flag"), "Старый сейв без Flags должен очищать прежние флаги.");
        }

        [Test]
        public void RestoreState_EmptyJson_ClearsStatesAndFlags()
        {
            _manager.SaveState("trader_pilot", "state");
            _manager.SetFlag("trader_greeted", true);

            _manager.RestoreState(string.Empty);

            Assert.IsFalse(_manager.TryGetState("trader_pilot", out _), "Пустой JSON должен очищать состояния диалогов.");
            Assert.IsFalse(_manager.GetFlag("trader_greeted"), "Пустой JSON должен очищать флаги.");
        }
    }
}
