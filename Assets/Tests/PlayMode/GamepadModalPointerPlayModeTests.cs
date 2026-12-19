using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.RPG.Tests
{
    public class GamepadModalPointerPlayModeTests
    {
        private sealed class Window : IModalWindow
        {
            public ModalType Type { get; set; }
            public ModalCategory Category => Type.GetCategory();
            public bool IsOpen => FocusRoot.activeSelf;
            public GameObject FocusRoot { get; set; }
            public void OnModalShow() => FocusRoot.SetActive(true);
            public void OnModalHide() => FocusRoot.SetActive(false);
        }

        [UnityTest]
        public IEnumerator Pointer_ClicksOnce_AndRestoresUnderlyingFocus()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            var root = new GameObject("Test canvas", typeof(Canvas), typeof(GraphicRaycaster));
            var events = new GameObject("Test EventSystem", typeof(EventSystem));
            var managerObject = new GameObject("Test ModalManager", typeof(ModalManager));
            var manager = managerObject.GetComponent<ModalManager>();
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                var inventory = CreateWindow(root.transform, ModalType.Inventory, out var item);
                var chest = CreateWindow(root.transform, ModalType.Chest, out var chestItem);
                manager.Register(inventory);
                manager.Register(chest);
                int clicked = 0, rightClicks = 0, scrolls = 0, drags = 0, ended = 0, drops = 0;
                item.onClick.AddListener(() => clicked++);
                var probe = item.gameObject.AddComponent<EventTrigger>();
                Track(probe, EventTriggerType.PointerClick, e =>
                {
                    if (e is PointerEventData { button: PointerEventData.InputButton.Right }) rightClicks++;
                });
                Track(probe, EventTriggerType.Scroll, _ => scrolls++);
                Track(probe, EventTriggerType.BeginDrag, _ => drags++);
                Track(probe, EventTriggerType.EndDrag, _ => ended++);
                Track(probe, EventTriggerType.Drop, _ => drops++);
                yield return null;

                manager.OpenModal(inventory);
                yield return null;
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(item.gameObject));

                manager.OpenModal(chest);
                yield return null;
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(chestItem.gameObject));
                manager.CloseModal(chest);
                yield return null;
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(item.gameObject));

                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                yield return null;
                Assert.That(clicked, Is.EqualTo(1));

                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.up }.WithButton(GamepadButton.West));
                yield return null;
                yield return null;
                Assert.That(rightClicks, Is.EqualTo(1));
                Assert.That(scrolls, Is.GreaterThan(0));

                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.right }.WithButton(GamepadButton.South));
                float until = Time.realtimeSinceStartup + 2f;
                while (drags == 0 && Time.realtimeSinceStartup < until) yield return null;
                Assert.That(drags, Is.EqualTo(1));
                InputSystem.RemoveDevice(pad);
                Assert.That(ended, Is.EqualTo(1));
                Assert.That(drops, Is.Zero);
                Assert.That(clicked, Is.EqualTo(1));
                manager.CloseModal(inventory);
            }
            finally
            {
                Object.Destroy(managerObject);
                Object.Destroy(events);
                Object.Destroy(root);
                if (pad.added) InputSystem.RemoveDevice(pad);
                Time.timeScale = 1;
            }
        }

        private static void Track(EventTrigger probe, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> listener)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(listener);
            probe.triggers.Add(entry);
        }

        private static Window CreateWindow(Transform parent, ModalType type, out Button button)
        {
            var panel = new GameObject(type.ToString(), typeof(RectTransform));
            panel.transform.SetParent(parent, false);
            var element = new GameObject("Action", typeof(RectTransform), typeof(Image), typeof(Button));
            element.transform.SetParent(panel.transform, false);
            button = element.GetComponent<Button>();
            panel.SetActive(false);
            return new Window { Type = type, FocusRoot = panel };
        }
    }
}
