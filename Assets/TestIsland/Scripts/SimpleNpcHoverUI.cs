using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Подпись NPC при наведении прицела из центра экрана (Play Mode).
    /// </summary>
    public sealed class SimpleNpcHoverUI : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float maxDistance = 30f;
        [SerializeField] private bool showCrosshair = true;

        private SimpleNpcImitator _hovered;
        private Texture2D _pixel;
        private GUIStyle _labelStyle;
        private GUIStyle _shadowStyle;

        private void Update()
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                Camera[] cams = FindObjectsByType<Camera>(FindObjectsSortMode.None);
                for (int i = 0; i < cams.Length; i++)
                {
                    if (cams[i] != null && cams[i].isActiveAndEnabled)
                    {
                        cam = cams[i];
                        break;
                    }
                }
            }
            _hovered = null;
            if (cam == null) return;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, ~0, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return;

            // Сортируем по расстоянию (массив небольшой).
            for (int i = 1; i < hits.Length; i++)
            {
                RaycastHit key = hits[i];
                int j = i - 1;
                while (j >= 0 && hits[j].distance > key.distance)
                {
                    hits[j + 1] = hits[j];
                    j--;
                }
                hits[j + 1] = key;
            }

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                Transform root = col.transform.root;
                if (root != null && root.name == "Player") continue;

                SimpleNpcImitator npc = col.GetComponentInParent<SimpleNpcImitator>();
                if (npc != null)
                {
                    _hovered = npc;
                    break;
                }
                if (!col.isTrigger)
                    break;
            }
        }

        private void EnsureStyles()
        {
            if (_pixel == null)
            {
                _pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _pixel.SetPixel(0, 0, Color.white);
                _pixel.Apply();
            }
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    wordWrap = false
                };
                _labelStyle.normal.textColor = Color.white;
            }
            if (_shadowStyle == null)
            {
                _shadowStyle = new GUIStyle(_labelStyle);
                _shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            }
        }

        private void OnGUI()
        {
            EnsureStyles();
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            if (showCrosshair)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.65f);
                GUI.DrawTexture(new Rect(cx - 2f, cy - 2f, 4f, 4f), _pixel);
                GUI.color = Color.white;
            }

            if (_hovered == null) return;
            string text = _hovered.DisplayName;
            if (string.IsNullOrEmpty(text)) return;

            Rect textRect = new Rect(cx - 160f, cy + 26f, 320f, 30f);
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(textRect.x + 40f, textRect.y + 2f, textRect.width - 80f, textRect.height - 4f), _pixel);
            GUI.color = Color.white;
            GUI.Label(new Rect(textRect.x + 1f, textRect.y + 1f, textRect.width, textRect.height), text, _shadowStyle);
            GUI.Label(textRect, text, _labelStyle);
        }
    }
}
