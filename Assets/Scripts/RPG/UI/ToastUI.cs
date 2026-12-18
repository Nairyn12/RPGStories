using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public enum ToastKind
    {
        Info,
        Success,
        Warning
    }

    /// <summary>Небольшие всплывающие сообщения поверх HUD.</summary>
    public class ToastUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TextMeshProUGUI text;
        [SerializeField] private Image background;

        [SerializeField] private float holdSeconds = 2.2f;
        [SerializeField] private float fadeSeconds = 0.18f;

        private readonly Queue<(string Message, ToastKind Kind)> _queue = new();
        private Coroutine _routine;

        private void Awake()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;
                group.interactable = false;
            }
        }

        private void OnDisable()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
            if (group != null) group.alpha = 0f;
        }

        public void Show(string message, ToastKind kind = ToastKind.Info)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            _queue.Enqueue((message, kind));
            if (_routine == null)
                _routine = StartCoroutine(PlayQueue());
        }

        private IEnumerator PlayQueue()
        {
            while (_queue.Count > 0)
            {
                var item = _queue.Dequeue();
                ApplyKind(item.Kind);

                if (text != null) text.text = item.Message;

                yield return FadeTo(1f, fadeSeconds);
                yield return new WaitForSecondsRealtime(holdSeconds);
                yield return FadeTo(0f, fadeSeconds);
            }

            _routine = null;
        }

        private IEnumerator FadeTo(float target, float duration)
        {
            if (group == null) yield break;

            float start = group.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(start, target, t / duration);
                yield return null;
            }

            group.alpha = target;
        }

        private void ApplyKind(ToastKind kind)
        {
            Color color = kind switch
            {
                ToastKind.Success => new Color(0.10f, 0.22f, 0.12f, 0.94f),
                ToastKind.Warning => new Color(0.28f, 0.13f, 0.08f, 0.94f),
                _ => new Color(0.08f, 0.09f, 0.12f, 0.94f)
            };

            if (background != null) background.color = color;
            if (text != null)
            {
                text.color = kind == ToastKind.Warning
                    ? new Color(1f, 0.78f, 0.55f)
                    : new Color(0.95f, 0.95f, 0.95f);
            }
        }
    }
}
