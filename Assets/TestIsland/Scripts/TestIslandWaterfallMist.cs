using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Lightweight mist/splash emitter for stream waterfalls. Builds its particle system at runtime
    /// from the shared water droplet material so the waterfall environment stays self-contained.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TestIslandWaterfallMist : MonoBehaviour
    {
        [SerializeField] private float width = 1.6f;
        [SerializeField] private float rate = 22f;
        [SerializeField] private float upwardSpeed = 0.75f;
        [SerializeField] private bool lightMist = true;

        private ParticleSystem _particles;
        private Material _material;
        private Texture2D _texture;
        private float _accumulator;

        private void Awake()
        {
            BuildParticles();
        }

        private void OnDestroy()
        {
            if (_particles != null) Destroy(_particles.gameObject);
            if (_material != null) Destroy(_material);
            if (_texture != null) Destroy(_texture);
        }

        private void BuildParticles()
        {
            _texture = BuildDropletTexture(24);
            Shader shader = Resources.Load<Shader>("Shaders/TestIslandMudParticle");
            if (shader == null) shader = Shader.Find("TestIsland/MudParticle");
            if (shader != null)
            {
                _material = new Material(shader);
                _material.SetTexture("_MainTex", _texture);
                _material.SetColor("_Color", new Color(0.86f, 0.93f, 0.97f, 1f));
            }

            GameObject go = new GameObject("WaterfallMistParticles");
            go.transform.SetParent(transform, false);
            go.transform.position = transform.position;
            _particles = go.AddComponent<ParticleSystem>();

            var main = _particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.startSpeed = 0f;
            main.startLifetime = 0.7f;
            main.startSize = 0.07f;
            main.startColor = new Color(0.84f, 0.92f, 0.96f, 0.45f);
            main.gravityModifier = lightMist ? -0.02f : 0.65f;

            var emission = _particles.emission;
            emission.enabled = false;
            var shape = _particles.shape;
            shape.enabled = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                if (_material != null) renderer.sharedMaterial = _material;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            _particles.Play();
        }

        private void Update()
        {
            if (_particles == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            _accumulator += dt * Mathf.Max(0f, rate);
            int emit = Mathf.Min(8, Mathf.FloorToInt(_accumulator));
            if (emit <= 0) return;
            _accumulator -= emit;

            Vector3 origin = transform.position;
            for (int i = 0; i < emit; i++)
            {
                float x = Random.Range(-0.5f, 0.5f) * width;
                Vector3 pos = origin + new Vector3(x, Random.Range(0f, 0.14f), Random.Range(-0.18f, 0.18f));
                Vector3 vel = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(upwardSpeed * 0.6f, upwardSpeed * 1.6f), Random.Range(-0.3f, 0.3f));
                Color c = new Color(0.84f, 0.92f, 0.96f, Random.Range(0.3f, 0.55f));
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = vel,
                    startLifetime = Random.Range(0.45f, 0.95f),
                    startSize = Random.Range(0.05f, 0.15f),
                    startColor = c
                };
                _particles.Emit(ep, 1);
            }
        }

        private static Texture2D BuildDropletTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "WaterfallMistDroplet",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
