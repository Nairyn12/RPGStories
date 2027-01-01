using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Мутный подводный экранный эффект, когда камера оказывается ниже поверхности воды.
    /// Цвет берётся из текущей атмосферы неба: чем глубже камера, тем темнее и плотнее
    /// становится толща воды и тем хуже видно небо/поверхность.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(11000)]
    public sealed class TestIslandUnderwaterEffect : MonoBehaviour
    {
        [SerializeField] private TestIslandSkyWeather skyWeather;
        [SerializeField] private float maxDepthForDarkness = 6f;
        [SerializeField] private float deepDarkening = 0.16f;

        private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
        private static readonly int FogTintId = Shader.PropertyToID("_FogTint");
        private static readonly int DeepTintId = Shader.PropertyToID("_DeepTint");
        private static readonly int Depth01Id = Shader.PropertyToID("_Depth01");
        private static readonly int MurkId = Shader.PropertyToID("_Murk");
        private static readonly int TimeXId = Shader.PropertyToID("_TimeX");

        private Camera _camera;
        private Material _material;
        private bool _active;
        private float _depth01;
        private float _murk;
        private Color _skyTint = new Color(0.35f, 0.58f, 0.78f, 1f);
        private Color _fogTint = new Color(0.25f, 0.42f, 0.50f, 1f);
        private Color _deepTint = new Color(0.03f, 0.08f, 0.11f, 1f);

        public bool IsActive => _active;

        public void SetSkyWeather(TestIslandSkyWeather weather)
        {
            skyWeather = weather;
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            EnsureMaterial();
        }

        private void OnDestroy()
        {
            if (_material != null)
                Destroy(_material);
        }

        private void EnsureMaterial()
        {
            if (_material != null) return;
            Shader shader = Resources.Load<Shader>("Shaders/TestIslandUnderwaterOverlay");
            if (shader == null) shader = Shader.Find("TestIsland/UnderwaterOverlay");
            if (shader == null) return;
            _material = new Material(shader)
            {
                name = "RuntimeUnderwaterOverlay",
                hideFlags = HideFlags.HideAndDontSave
            };
            _material.renderQueue = 3900;
        }

        private void LateUpdate()
        {
            _active = false;
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera == null) return;
            EnsureMaterial();
            if (_material == null) return;

            if (skyWeather == null)
                skyWeather = FindFirstObjectByType<TestIslandSkyWeather>();

            Vector3 cameraPosition = transform.position;
            if (!WorldMovementModifier.TryGetWaterSample(cameraPosition, out WorldMovementModifier.WaterSample sample))
                return;

            float surfaceDepth = sample.SurfaceY - cameraPosition.y;
            if (surfaceDepth <= 0.01f) return;

            Color sky = new Color(0.35f, 0.58f, 0.78f, 1f);
            Color fog = new Color(0.25f, 0.42f, 0.50f, 1f);
            if (skyWeather != null && skyWeather.HasAtmosphere)
            {
                TestIslandAtmosphereState a = skyWeather.CurrentAtmosphere;
                sky = Color.Lerp(a.horizon, a.zenith, 0.35f);
                fog = a.fogColor;
            }

            float depth01 = Mathf.Clamp01(surfaceDepth / Mathf.Max(0.5f, maxDepthForDarkness));
            Color deep = Color.Lerp(
                sky * deepDarkening,
                new Color(0.02f, 0.05f, 0.065f, 1f),
                0.5f);
            deep.a = 1f;
            sky.a = 1f;
            fog.a = 1f;

            _depth01 = depth01;
            _murk = Mathf.Lerp(0.35f, 0.95f, depth01);
            _skyTint = sky;
            _fogTint = fog;
            _deepTint = deep;

            _material.SetColor(SkyTintId, _skyTint);
            _material.SetColor(FogTintId, _fogTint);
            _material.SetColor(DeepTintId, _deepTint);
            _material.SetFloat(Depth01Id, _depth01);
            _material.SetFloat(MurkId, _murk);
            _material.SetFloat(TimeXId, Time.time);
            _active = true;
        }

        private void OnGUI()
        {
            if (!_active || _material == null) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            Graphics.DrawTexture(
                new Rect(0f, 0f, Screen.width, Screen.height),
                Texture2D.whiteTexture,
                _material);
        }
    }
}
