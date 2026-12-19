using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.RPG.Tests
{
    public class GamepadDialoguePlayModeTests
    {
        [UnityTest]
        public IEnumerator FocusSkipsDisabledChoicesAndSubmitRebuildsOnce()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            var events = new GameObject("Test events", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var root = new GameObject("Test dialogue", typeof(DialogueUI));
            var panel = new GameObject("Panel");
            panel.transform.SetParent(root.transform);
            var prototype = new GameObject("Choice", typeof(RectTransform), typeof(Button));
            var dialogue = root.GetComponent<DialogueUI>();
            SetField(dialogue, "dialoguePanel", panel);
            SetField(dialogue, "choicesContainer", panel.transform);
            SetField(dialogue, "choiceButtonPrefab", prototype);
            try
            {
                yield return null;
                dialogue.OnModalShow();
                int calls = 0;
                dialogue.SpawnChoiceButton("Unavailable", 0, false, _ => Assert.Fail());
                dialogue.SpawnChoiceButton("First", 1, true, _ => Assert.Fail());
                dialogue.SpawnChoiceButton("Unavailable", 2, false, _ => Assert.Fail());
                dialogue.SpawnChoiceButton("Second", 3, true, _ =>
                {
                    calls++;
                    dialogue.ClearChoices();
                    dialogue.SpawnChoiceButton("Finish", 4, true, _ => Assert.Fail());
                });
                yield return null;
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(panel.transform.GetChild(1).gameObject));
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadDown));
                yield return null;
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(panel.transform.GetChild(3).gameObject));
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null;
                yield return null;
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(panel.transform.GetChild(0).gameObject));
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(prototype);
                Object.Destroy(events);
                InputSystem.RemoveDevice(pad);
            }
        }

        private static void SetField(DialogueUI dialogue, string name, object value) =>
            typeof(DialogueUI).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(dialogue, value);
    }
}
