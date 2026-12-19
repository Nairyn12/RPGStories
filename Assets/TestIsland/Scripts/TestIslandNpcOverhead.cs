using TMPro;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>Всплывающий текст над головой NPC или объектом (оверхед-барк).</summary>
    public sealed class TestIslandNpcOverhead : MonoBehaviour
    {
        [SerializeField] private Vector3 offset = new Vector3(0f, 2.35f, 0f);
        [SerializeField] private float fontSize = 3.2f;
        [SerializeField] private float width = 9f;
        [SerializeField] private float height = 2.2f;
        [SerializeField] private string initialPersistentText = "";

        private TextMeshPro _text;
        private float _hideAt;
        private bool _persistent;
        private string _persistentText;

        public Vector3 Offset
        {
            get => offset;
            set => offset = value;
        }

        public string CurrentText => _text != null ? _text.text : string.Empty;
        public bool IsVisible => _text != null && _text.gameObject.activeSelf;

        public void Show(string text, float duration = 4f)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            EnsureText();
            _persistent = false;
            _persistentText = null;
            _text.text = text;
            _text.gameObject.SetActive(true);
            _hideAt = Time.time + Mathf.Max(0.1f, duration);
            UpdateBillboard();
        }

        public void ShowPersistent(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            EnsureText();
            _persistent = true;
            _persistentText = text;
            _text.text = text;
            _text.gameObject.SetActive(true);
            _hideAt = float.PositiveInfinity;
            UpdateBillboard();
        }

        public void ClearPersistent()
        {
            if (!_persistent) return;
            _persistent = false;
            _persistentText = null;
            if (_text != null)
                _text.gameObject.SetActive(false);
        }

        public void Hide()
        {
            _persistent = false;
            _persistentText = null;
            if (_text != null)
                _text.gameObject.SetActive(false);
        }

        private void Awake()
        {
            if (!string.IsNullOrWhiteSpace(initialPersistentText))
                ShowPersistent(initialPersistentText);
            else if (!string.IsNullOrWhiteSpace(_persistentText))
                ShowPersistent(_persistentText);
        }

        private void LateUpdate()
        {
            if (_text == null || !_text.gameObject.activeSelf) return;

            if (!_persistent && Time.time >= _hideAt)
            {
                _text.gameObject.SetActive(false);
                return;
            }

            UpdateBillboard();
        }

        private void EnsureText()
        {
            if (_text != null) return;

            GameObject go = new GameObject("OverheadText");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = offset;

            _text = go.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null)
                _text.font = TMP_Settings.defaultFontAsset;
            else
            {
                TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                if (font != null) _text.font = font;
            }

            _text.fontSize = fontSize;
            _text.alignment = TextAlignmentOptions.Center;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.color = Color.white;
            _text.outlineWidth = 0.16f;
            _text.outlineColor = new Color32(0, 0, 0, 220);
            _text.rectTransform.sizeDelta = new Vector2(width, height);
            _text.text = string.Empty;
            _text.gameObject.SetActive(false);
        }

        private void UpdateBillboard()
        {
            if (_text == null) return;
            Camera cam = Camera.main;
            if (cam != null)
                _text.transform.rotation = cam.transform.rotation;
        }
    }
}
