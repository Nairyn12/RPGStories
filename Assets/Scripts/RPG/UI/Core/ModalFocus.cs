using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.RPG
{
    internal sealed class ModalFocus
    {
        private readonly Dictionary<ModalType, Selectable> _lastSelection = new();
        private ModalType _front;
        private GameObject _root, _tabs;
        private Selectable _selection;

        public static bool Contains(GameObject root, GameObject target) => root != null && target != null &&
            root.activeInHierarchy && target.transform.IsChildOf(root.transform);

        private bool Available(Selectable selectable) => selectable != null && selectable.IsActive() &&
            selectable.IsInteractable() && selectable.navigation.mode != Navigation.Mode.None &&
            (Contains(_root, selectable.gameObject) || Contains(_tabs, selectable.gameObject));

        public void Refresh(EventSystem events, ModalManager modals, ModalSnapshot snapshot, GameObject tabs)
        {
            if (events == null) return;
            var front = snapshot.UsesGamepadPointer ? snapshot.FrontWindow : ModalType.None;
            if (_front != front)
            {
                if (_front != ModalType.None && modals.GetWindow(_front)?.IsOpen != true) _lastSelection.Remove(_front);
                if (_selection != null && events.currentSelectedGameObject == _selection.gameObject)
                    events.SetSelectedGameObject(null);
                _selection = null;
                _front = front;
            }
            _root = modals.GetWindow(front)?.FocusRoot;
            _tabs = tabs;
            if (_root == null || !_root.activeInHierarchy) return;
            var selected = events.currentSelectedGameObject;
            var current = selected != null ? selected.GetComponent<Selectable>() : null;
            if (!Available(current))
            {
                _lastSelection.TryGetValue(front, out current);
                if (!Available(current))
                {
                    current = null;
                    foreach (var candidate in _root.GetComponentsInChildren<Selectable>())
                    {
                        if (!Available(candidate)) continue;
                        current = candidate;
                        break;
                    }
                }
                var target = current != null ? current.gameObject : null;
                if (events.currentSelectedGameObject != target) events.SetSelectedGameObject(target);
            }
            _selection = current;
            if (current != null) _lastSelection[front] = current;
        }

        public void Move(Vector2 direction, EventSystem events)
        {
            if (!Available(_selection)) return;
            Selectable next;
            if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
                next = direction.x > 0 ? _selection.FindSelectableOnRight() : _selection.FindSelectableOnLeft();
            else
                next = direction.y > 0 ? _selection.FindSelectableOnUp() : _selection.FindSelectableOnDown();
            if (Available(next)) events.SetSelectedGameObject(next.gameObject);
        }
    }
}
