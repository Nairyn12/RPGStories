using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.RPG
{
    [DefaultExecutionOrder(-50)]
    public sealed class GamepadModalPointer : MonoBehaviour
    {
        internal sealed class PointerData : PointerEventData
        {
            public bool Cancelled;
            public PointerData(EventSystem events) : base(events) { pointerId = -10; }
        }

        private readonly List<RaycastResult> _hits = new();
        private readonly List<(InputAction action, int index, InputBinding binding)> _overrides = new();
        private readonly ModalFocus _focus = new();
        private ModalManager _modals;
        private InfoTabsUI _tabs;
        private InputSystemUIInputModule _module;
        private EventSystem _events;
        private ModalSnapshot _snapshot;
        private PointerData _data;
        private GameObject _press, _drag, _hover, _lastClick;
        private Vector2 _position;
        private float _lastClickTime;
        private bool _dragging, _down, _focusMode, _visible;
        private bool _awaitRelease;
        private Vector2 _previousLeft, _previousRight;
        public static bool UsingGamepad { get; private set; }

        private void OnEnable()
        {
            _modals = GetComponent<ModalManager>();
            _tabs = FindFirstObjectByType<InfoTabsUI>();
            _modals.OnStateChanged += OnModalChanged;
            InputSystem.onDeviceChange += OnDeviceChanged;
            OnModalChanged(_modals.CurrentSnapshot);
        }

        private void OnDisable()
        {
            if (_modals != null) _modals.OnStateChanged -= OnModalChanged;
            InputSystem.onDeviceChange -= OnDeviceChanged;
            CancelPointer();
            RestoreModule();
            UsingGamepad = false;
            if (_modals != null) _modals.RefreshCursorVisibility();
        }

        private void OnDeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (device is Gamepad && (change is InputDeviceChange.Removed or InputDeviceChange.Disconnected or InputDeviceChange.Disabled))
            {
                CancelPointer();
                UsingGamepad = false;
                _modals.RefreshCursorVisibility();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelPointer();
        }

        private void OnModalChanged(ModalSnapshot snapshot)
        {
            if (_snapshot.FrontWindow != snapshot.FrontWindow)
            {
                CancelPointer();
                if (!_snapshot.UsesGamepadPointer)
                    _position = new Vector2(Screen.width * .5f, Screen.height * .5f);
            }
            _snapshot = snapshot;
            SyncModule();
        }

        private void SyncModule()
        {
            var module = _snapshot.UsesGamepadPointer ? EventSystem.current?.currentInputModule as InputSystemUIInputModule : null;
            if (module == _module) return;
            RestoreModule();
            _module = module;
            if (module == null) return;
            OverrideGamepad(module.move?.action);
            OverrideGamepad(module.submit?.action);
        }

        private void OverrideGamepad(InputAction action)
        {
            if (action == null) return;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                string path = binding.effectivePath;
                string replacement = path == "*/{Submit}" ? "<Keyboard>/{Submit}" : string.Empty;
                if (replacement.Length == 0 && (path == null || !path.StartsWith("<Gamepad>", System.StringComparison.OrdinalIgnoreCase))) continue;
                _overrides.Add((action, i, binding));
                action.ApplyBindingOverride(i, new InputBinding { overridePath = replacement, overrideProcessors = binding.overrideProcessors, overrideInteractions = binding.overrideInteractions });
            }
        }

        private void RestoreModule()
        {
            foreach (var (action, index, binding) in _overrides)
                action.ApplyBindingOverride(index, binding);
            _overrides.Clear();
            _module = null;
        }

        private static bool MouseOrKeyboardUsed()
        {
            var mouse = Mouse.current;
            return (Keyboard.current?.anyKey.wasPressedThisFrame ?? false) || (mouse != null &&
                (mouse.delta.ReadValue().sqrMagnitude > 1 || mouse.scroll.ReadValue() != Vector2.zero ||
                mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame));
        }

        private void Update()
        {
            var pad = Gamepad.current;
            var left = pad?.leftStick.ReadValue() ?? Vector2.zero;
            var right = pad?.rightStick.ReadValue() ?? Vector2.zero;
            bool wasUsingGamepad = UsingGamepad;
            if (MouseOrKeyboardUsed() || pad == null)
            {
                if (UsingGamepad) CancelPointer();
                UsingGamepad = false;
            }
            else if (!UsingGamepad)
            {
                foreach (var control in pad.allControls)
                {
                    if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.wasPressedThisFrame)
                    {
                        UsingGamepad = true;
                        break;
                    }
                }
                UsingGamepad |= (left.sqrMagnitude > .05f && (_previousLeft.sqrMagnitude <= .05f || (left - _previousLeft).sqrMagnitude > .02f)) ||
                                (right.sqrMagnitude > .05f && (_previousRight.sqrMagnitude <= .05f || (right - _previousRight).sqrMagnitude > .02f));
            }
            _previousLeft = left;
            _previousRight = right;
            if (UsingGamepad != wasUsingGamepad) _modals.RefreshCursorVisibility();

            SyncModule();
            if (_events != EventSystem.current)
            {
                CancelPointer();
                _events = EventSystem.current;
                _data = null;
            }
            _focus.Refresh(_events, _modals, _snapshot, TabsRoot);
            if (!_snapshot.UsesGamepadPointer || !UsingGamepad || _events == null) return;
            _data ??= new PointerData(_events) { position = _position };

            var direction = pad.dpad.ReadValue();
            if (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame)
            {
                if (!_down)
                {
                    _focusMode = true;
                    _focus.Move(direction, _events);
                }
            }

            Vector2 stick = left;
            if (stick.sqrMagnitude > .01f || pad.buttonWest.wasPressedThisFrame || _down) _focusMode = false;
            _visible = !_focusMode;
            _position += stick * (Mathf.Max(1f, Screen.height) * .85f * Time.unscaledDeltaTime);
            _position.x = Mathf.Clamp(_position.x, 0, Mathf.Max(0, Screen.width - 1));
            _position.y = Mathf.Clamp(_position.y, 0, Mathf.Max(0, Screen.height - 1));
            UpdateHover(_visible ? Raycast() : default);

            if (_awaitRelease && !pad.buttonSouth.isPressed && !pad.buttonWest.isPressed &&
                !pad.buttonSouth.wasReleasedThisFrame && !pad.buttonWest.wasReleasedThisFrame)
                _awaitRelease = false;
            if (!_awaitRelease && pad.buttonSouth.wasPressedThisFrame)
            {
                if (_focusMode)
                    ExecuteEvents.Execute(_events.currentSelectedGameObject, new BaseEventData(_events), ExecuteEvents.submitHandler);
                else
                    Press();
            }
            if (!_snapshot.UsesGamepadPointer) return;
            if (_down && pad.buttonSouth.isPressed && _drag != null)
            {
                if (!_dragging && (_position - _data.pressPosition).sqrMagnitude >= _events.pixelDragThreshold * _events.pixelDragThreshold)
                {
                    _dragging = true;
                    _data.dragging = true;
                    ExecuteEvents.Execute(_drag, _data, ExecuteEvents.beginDragHandler);
                }
                if (_dragging) ExecuteEvents.Execute(_drag, _data, ExecuteEvents.dragHandler);
            }
            if (_down && pad.buttonSouth.wasReleasedThisFrame) Release(false);
            if (!_snapshot.UsesGamepadPointer || _hover == null || _awaitRelease) return;
            if (pad.buttonWest.wasPressedThisFrame && !_down)
            {
                _data.button = PointerEventData.InputButton.Right;
                _data.clickCount = 1;
                ExecuteEvents.ExecuteHierarchy(_hover, _data, ExecuteEvents.pointerClickHandler);
                _data.button = PointerEventData.InputButton.Left;
            }
            float scroll = right.y;
            if (Mathf.Abs(scroll) > .1f && !_down)
            {
                _data.scrollDelta = Vector2.up * (scroll * 18f * Time.unscaledDeltaTime);
                ExecuteEvents.ExecuteHierarchy(_hover, _data, ExecuteEvents.scrollHandler);
            }
        }

        private GameObject TabsRoot => _snapshot.HasInfo && !_snapshot.HasInteractive && !_snapshot.HasSystem && _tabs != null ? _tabs.FocusRoot : null;

        private RaycastResult Raycast()
        {
            _data.delta = _position - _data.position;
            _data.position = _position;
            _hits.Clear();
            _events.RaycastAll(_data, _hits);
            var front = _modals.GetWindow(_snapshot.FrontWindow)?.FocusRoot;
            var companion = _snapshot.FrontWindow == ModalType.Chest ? _modals.GetWindow(_snapshot.CurrentInfo)?.FocusRoot : null;
            var tabs = TabsRoot;
            foreach (var hit in _hits)
            {
                if (ModalFocus.Contains(front, hit.gameObject) || ModalFocus.Contains(companion, hit.gameObject) ||
                    ModalFocus.Contains(tabs, hit.gameObject)) return hit;
            }
            return default;
        }

        private void UpdateHover(RaycastResult hit)
        {
            if (_data == null) return;
            _data.pointerCurrentRaycast = hit;
            if (_hover == hit.gameObject) return;
            var previous = _hover;
            _hover = hit.gameObject;
            _data.pointerEnter = _hover;
            Transform oldRoot = previous != null ? previous.transform : null;
            Transform newRoot = _hover != null ? _hover.transform : null;
            Transform common = oldRoot;
            while (common != null && (newRoot == null || !newRoot.IsChildOf(common))) common = common.parent;
            for (var t = oldRoot; t != null && t != common; t = t.parent)
                ExecuteEvents.Execute(t.gameObject, _data, ExecuteEvents.pointerExitHandler);
            for (var t = newRoot; t != null && t != common; t = t.parent)
                ExecuteEvents.Execute(t.gameObject, _data, ExecuteEvents.pointerEnterHandler);
        }

        private void Press()
        {
            if (_hover == null) return;
            _down = true;
            _data.button = PointerEventData.InputButton.Left;
            _data.pressPosition = _position;
            _data.pointerPressRaycast = _data.pointerCurrentRaycast;
            _data.eligibleForClick = true;
            _press = ExecuteEvents.GetEventHandler<IPointerDownHandler>(_hover) ?? ExecuteEvents.GetEventHandler<IPointerClickHandler>(_hover);
            _drag = ExecuteEvents.GetEventHandler<IDragHandler>(_hover);
            _data.pointerPress = _press;
            _data.pointerDrag = _drag;
            ExecuteEvents.Execute(_press, _data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(_drag, _data, ExecuteEvents.initializePotentialDrag);
        }

        private void Release(bool cancelled)
        {
            var (press, drag, dragging) = (_press, _drag, _dragging);
            var data = _data;
            _down = _dragging = false;
            _press = _drag = null;
            data.Cancelled = cancelled;
            ExecuteEvents.Execute(press, data, ExecuteEvents.pointerUpHandler);
            if (dragging)
            {
                if (!cancelled) ExecuteEvents.ExecuteHierarchy(_hover, data, ExecuteEvents.dropHandler);
                ExecuteEvents.Execute(drag, data, ExecuteEvents.endDragHandler);
            }
            else if (!cancelled && press != null && press == ExecuteEvents.GetEventHandler<IPointerClickHandler>(_hover))
            {
                float now = Time.unscaledTime;
                data.clickCount = press == _lastClick && now - _lastClickTime <= .3f ? 2 : 1;
                _lastClick = data.clickCount == 2 ? null : press;
                _lastClickTime = now;
                ExecuteEvents.Execute(press, data, ExecuteEvents.pointerClickHandler);
            }
            data.pointerPress = data.pointerDrag = null;
            data.eligibleForClick = data.dragging = data.Cancelled = false;
        }

        public void CancelPointer()
        {
            if (_down) Release(true);
            UpdateHover(default);
            _visible = _focusMode = false;
            _awaitRelease = Gamepad.current?.buttonSouth.isPressed == true || Gamepad.current?.buttonWest.isPressed == true;
            _lastClick = null;
        }

        private void OnGUI()
        {
            if (!_visible || Event.current.type != EventType.Repaint) return;
            int previousDepth = GUI.depth;
            Color previousColor = GUI.color;
            GUI.depth = -100;
            float x = _position.x, y = Screen.height - _position.y;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x - 7, y - 7, 14, 14), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x - 5, y - 1, 10, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1, y - 5, 2, 10), Texture2D.whiteTexture);
            GUI.depth = previousDepth;
            GUI.color = previousColor;
        }
    }
}
