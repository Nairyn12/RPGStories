using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    /// <summary>Простая читаемая панель для записок, молитв и осмотров (IMGUI, без окна диалога).</summary>
    public sealed class WorldNoteOverlay : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static WorldNoteOverlay Instance { get; private set; }

        private string _title = string.Empty;
        private string _body = string.Empty;
        private float _openedAt;
        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _hintStyle;

        public static void Show(string title, string body)
        {
            if (string.IsNullOrWhiteSpace(body) && string.IsNullOrWhiteSpace(title)) return;
            EnsureInstance();
            Instance._title = title ?? string.Empty;
            Instance._body = body ?? string.Empty;
            Instance._openedAt = Time.unscaledTime;
            IsOpen = true;
        }

        public static void Close()
        {
            IsOpen = false;
        }

        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("WorldNoteOverlay");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<WorldNoteOverlay>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsOpen = false;
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (Time.unscaledTime - _openedAt < 0.25f) return;

            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                (keyboard != null && keyboard.enterKey.wasPressedThisFrame) ||
                (keyboard != null && keyboard.spaceKey.wasPressedThisFrame))
            {
                Close();
            }
        }

        private void EnsureStyles()
        {
            if (_panelStyle == null)
            {
                _panelStyle = new GUIStyle(GUI.skin.box);
                _panelStyle.normal.background = Texture2D.whiteTexture;
                _panelStyle.normal.textColor = Color.white;
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 26,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true
                };
                _titleStyle.normal.textColor = new Color(1f, 0.9f, 0.72f);
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 21,
                    wordWrap = true
                };
                _bodyStyle.normal.textColor = new Color(0.94f, 0.94f, 0.9f);
            }
            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.LowerRight,
                    fontSize = 15,
                    wordWrap = false
                };
                _hintStyle.normal.textColor = new Color(0.8f, 0.8f, 0.75f);
            }
        }

        private void OnGUI()
        {
            if (!IsOpen) return;
            EnsureStyles();

            float width = Mathf.Min(Screen.width - 80f, 980f);
            float height = Mathf.Min(Screen.height - 80f, 640f);
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            Color oldColor = GUI.color;
            GUI.color = new Color(0.045f, 0.05f, 0.065f, 0.94f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(0.72f, 0.58f, 0.34f, 0.95f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(panel.x, panel.yMax - 2f, panel.width, 2f), Texture2D.whiteTexture);
            GUI.color = oldColor;

            float pad = 28f;
            Rect titleRect = new Rect(panel.x + pad, panel.y + 18f, panel.width - pad * 2f, 48f);
            if (!string.IsNullOrEmpty(_title))
                GUI.Label(titleRect, _title, _titleStyle);

            Rect bodyRect = new Rect(panel.x + pad, titleRect.yMax + 8f, panel.width - pad * 2f, panel.height - titleRect.height - 78f);
            GUI.Label(bodyRect, _body, _bodyStyle);

            Rect hintRect = new Rect(panel.x + pad, panel.yMax - 38f, panel.width - pad * 2f, 26f);
            GUI.Label(hintRect, "Enter / Пробел / ЛКМ / Esc — закрыть", _hintStyle);
        }
    }
}
