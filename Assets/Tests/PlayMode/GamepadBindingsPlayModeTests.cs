using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class GamepadBindingsPlayModeTests
    {
        [UnityTest]
        public IEnumerator ActionsAreIndependent()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            using var controls = new PlayerControls();
            var calls = new List<string>();
            controls.Player.Interact.performed += _ => calls.Add("Interact");
            controls.Player.Attack.performed += _ => calls.Add("Attack");
            controls.Player.Pickpocket.performed += _ => calls.Add("Pickpocket");
            controls.Player.Enable();
            try
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                yield return null;
                CollectionAssert.AreEqual(new[] { "Interact", "Attack", "Pickpocket" }, calls);
            }
            finally
            {
                controls.Player.Disable();
                InputSystem.RemoveDevice(pad);
            }
        }

        private sealed class InfoWindow : IModalWindow
        {
            public ModalType Type => ModalType.Inventory;
            public ModalCategory Category => ModalCategory.Info;
            public bool IsOpen { get; private set; }
            public void OnModalShow() => IsOpen = true;
            public void OnModalHide() => IsOpen = false;
        }

        [UnityTest]
        public IEnumerator HotbarBanksAndCancelDoNotFallThrough()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            var owner = new GameObject("Test player", typeof(Rigidbody), typeof(CapsuleCollider), typeof(PlayerInventory), typeof(PlayerController));
            var manager = new GameObject("Test modals", typeof(ModalManager));
            var first = ScriptableObject.CreateInstance<MiscItemSO>();
            var fifth = ScriptableObject.CreateInstance<MiscItemSO>();
            try
            {
                first.ItemId = "test_first";
                fifth.ItemId = "test_fifth";
                var inventory = owner.GetComponent<PlayerInventory>();
                var player = owner.GetComponent<PlayerController>();
                var modals = manager.GetComponent<ModalManager>();
                inventory.AddItem(first);
                inventory.AddItem(fifth);
                inventory.SetQuickSlot(0, inventory.Slots[0]);
                inventory.SetQuickSlot(4, inventory.Slots[1]);
                var uses = new List<int>();
                inventory.OnQuickSlotUsed += uses.Add;
                yield return null;

                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadUp));
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.LeftShoulder).WithButton(GamepadButton.DpadUp));
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.LeftShoulder));
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.LeftShoulder).WithButton(GamepadButton.DpadUp));
                yield return null;
                CollectionAssert.AreEqual(new[] { 0, 4 }, uses);

                var window = new InfoWindow();
                modals.Register(window);
                modals.OpenModal(window);
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East).WithButton(GamepadButton.DpadUp));
                yield return null;
                yield return null;
                Assert.That(window.IsOpen, Is.False);
                Assert.That(player.IsCrouching, Is.False);
                CollectionAssert.AreEqual(new[] { 0, 4 }, uses);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
                yield return null;
                yield return null;
                Assert.That(player.IsCrouching, Is.True);
            }
            finally
            {
                Object.Destroy(owner);
                Object.Destroy(manager);
                Object.Destroy(first);
                Object.Destroy(fifth);
                InputSystem.RemoveDevice(pad);
                Time.timeScale = 1;
            }
        }

        [TestCase(ModalType.Death, ModalType.Inventory, ModalType.Dialogue, ModalType.Death, true)]
        [TestCase(ModalType.None, ModalType.Inventory, ModalType.Chest, ModalType.Chest, true)]
        [TestCase(ModalType.None, ModalType.Inventory, ModalType.Dialogue, ModalType.Dialogue, false)]
        [TestCase(ModalType.None, ModalType.None, ModalType.Lockpick, ModalType.Lockpick, false)]
        [TestCase(ModalType.None, ModalType.None, ModalType.None, ModalType.None, false)]
        public void FrontWindowOwnsPointer(ModalType system, ModalType info, ModalType interactive, ModalType front, bool pointer)
        {
            var snapshot = new ModalSnapshot { CurrentSystem = system, CurrentInfo = info, CurrentInteractive = interactive };
            Assert.That(snapshot.FrontWindow, Is.EqualTo(front));
            Assert.That(snapshot.UsesGamepadPointer, Is.EqualTo(pointer));
        }
    }
}
