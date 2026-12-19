using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class GamepadLockpickPlayModeTests
    {
        [UnityTest]
        public IEnumerator StickAdvancesAndBClosesLockpick()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            var manager = new GameObject("Test modal manager", typeof(ModalManager));
            var lockObject = new GameObject("Test lock", typeof(LockpickingManager));
            var ui = new GameObject("Test lock UI", typeof(LockpickingUI));
            var lockpick = lockObject.GetComponent<LockpickingManager>();
            try
            {
                yield return null;
                int calls = 0;
                lockpick.StartLockpick(2, null, success => { Assert.That(success, Is.False); calls++; });
                yield return null;
                Assert.That(lockpick.CurrentDepth, Is.Zero);
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.up });
                yield return null;
                yield return null;
                Assert.That(lockpick.CurrentDepth, Is.GreaterThan(0));
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
                yield return null;
                yield return null;
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(lockpick.IsActive, Is.False);
            }
            finally
            {
                Object.Destroy(lockObject);
                Object.Destroy(ui);
                Object.Destroy(manager);
                InputSystem.RemoveDevice(pad);
                Time.timeScale = 1;
            }
        }
        [UnityTest]
        public IEnumerator TwoPinLockCanBeCompletedWithoutMouseInput()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            var manager = new GameObject("Test modal manager", typeof(ModalManager));
            var lockObject = new GameObject("Test lock", typeof(LockpickingManager));
            var ui = new GameObject("Test lock UI", typeof(LockpickingUI));
            var lockpick = lockObject.GetComponent<LockpickingManager>();
            var angle = typeof(LockpickingManager).GetField("maxTargetAngle",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            angle.SetValue(lockpick, 0f);
            try
            {
                yield return null;
                int completed = 0;
                lockpick.StartLockpick(2, null, success => { if (success) completed++; });
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.up });
                float until = Time.realtimeSinceStartup + 8f;
                while (lockpick.IsActive && Time.realtimeSinceStartup < until) yield return null;
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(lockpick.IsActive, Is.False);
            }
            finally
            {
                Object.Destroy(lockObject);
                Object.Destroy(ui);
                Object.Destroy(manager);
                InputSystem.RemoveDevice(pad);
                Time.timeScale = 1;
            }
        }
    }
}
