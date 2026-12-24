using Game.RPG;
using Unity.Cinemachine;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Аномалия в центре болота: войдя в непроглядный туман, игрок теряет видимость,
    /// экран затемняется, и игрок переносится в случайную точку болота лицом наружу от центра.
    /// </summary>
    [DefaultExecutionOrder(5000)]
    public sealed class SwampAnomalyFog : MonoBehaviour
    {
        private enum Phase
        {
            Idle,
            MistIn,
            MistHold,
            Darken,
            BlackHold,
            Clear
        }

        [Header("Зона аномалии")]
        [SerializeField] private Vector3 fogCenter = new Vector3(291.5f, 0f, 379.5f);
        [SerializeField] private Vector2 swampRadii = new Vector2(105.3f, 99f);
        [SerializeField] private float fogRadius = 21f;
        [SerializeField] private float minGroundY = 7.3f;
        [SerializeField] private float maxGroundY = 10f;
        [SerializeField] private float maxGroundSlope = 0.55f;

        [Header("Тайминги")]
        [SerializeField] private float mistFadeIn = 0.35f;
        [SerializeField] private float mistHold = 0.65f;
        [SerializeField] private float darkenDuration = 1.1f;
        [SerializeField] private float blackHold = 0.45f;
        [SerializeField] private float clearFadeDuration = 1.25f;

        private Phase _phase = Phase.Idle;
        private float _phaseTime;
        private float _mistAlpha;
        private float _blackAlpha;

        private PlayerController _controller;
        private Rigidbody _rb;
        private Transform _player;
        private CinemachineInputAxisController _camInput;
        private CinemachineOrbitalFollow _orbit;
        private Terrain _terrain;

        private Texture2D _mistTex;
        private Texture2D _pixel;
        private TestIslandSkyWeather _skyWeather;

        private bool _frozen;
        private bool _savedControllerEnabled;
        private bool _savedInputEnabled;
        private bool _bypassToastShown;

        private Vector3 _lastPlayerPosition;
        private bool _hasLastPlayerPosition;
        private float _waterDisturbance;
        private float _waterMistAlpha;
        private float _nextWaterWhisperTime;

        public bool IsAnomalyActive => _phase != Phase.Idle;
        public float MistOverlayAlpha => _mistAlpha;
        public float BlackOverlayAlpha => _blackAlpha;
        public float WaterDisturbance => _waterDisturbance;
        public float WaterMistAlpha => _waterMistAlpha;

        private void Awake()
        {
            ResolveRefs();
        }

        private void OnDestroy()
        {
            if (_frozen) RestoreControls();
            if (_mistTex != null) Destroy(_mistTex);
            if (_pixel != null) Destroy(_pixel);
        }

        private void ResolveRefs()
        {
            if (_terrain == null)
                _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
            if (_player == null)
            {
                _controller = FindFirstObjectByType<PlayerController>();
                if (_controller != null)
                {
                    _player = _controller.transform;
                    _rb = _controller.GetComponent<Rigidbody>();
                }
                else
                {
                    GameObject playerGo = GameObject.Find("Player");
                    if (playerGo != null)
                    {
                        _player = playerGo.transform;
                        _rb = playerGo.GetComponent<Rigidbody>();
                    }
                }
            }
            if (_camInput == null) _camInput = FindFirstObjectByType<CinemachineInputAxisController>();
            if (_orbit == null) _orbit = FindFirstObjectByType<CinemachineOrbitalFollow>();
            if (_skyWeather == null) _skyWeather = FindFirstObjectByType<TestIslandSkyWeather>();
        }

        private Color GetFogTint()
        {
            if (_skyWeather == null) _skyWeather = FindFirstObjectByType<TestIslandSkyWeather>();
            if (_skyWeather != null && _skyWeather.HasAtmosphere)
            {
                Color c = _skyWeather.CurrentAtmosphere.fogColor;
                // Немного поднимаем яркость экранной мглы, чтобы она читалась поверх сцены,
                // но сохраняла тон и яркость текущего времени суток/погоды.
                return new Color(
                    Mathf.Clamp01(c.r * 1f + 0.02f),
                    Mathf.Clamp01(c.g * 1f + 0.022f),
                    Mathf.Clamp01(c.b * 1f + 0.025f),
                    1f);
            }
            return new Color(0.46f, 0.52f, 0.51f, 1f);
        }

        private void Update()
        {
            if (_phase == Phase.Idle)
            {
                ResolveRefs();
                if (_player == null) return;
                UpdateWaterReaction();
                float dx = _player.position.x - fogCenter.x;
                float dz = _player.position.z - fogCenter.z;
                if (dx * dx + dz * dz <= fogRadius * fogRadius)
                {
                    if (!CanBypassBarrier())
                    {
                        BeginAnomaly();
                    }
                    else if (!_bypassToastShown)
                    {
                        _bypassToastShown = true;
                        if (ModalManager.Instance != null)
                        {
                            if (QuestManager.Instance != null && QuestManager.Instance.GetFlag("gnida_dead_before_enlightenment"))
                                ModalManager.Instance.ShowToast("Гнида мёртв — и барьер, кажется, ослаб. Туман расступается.", ToastKind.Info);
                            else
                                ModalManager.Instance.ShowToast("Балахон знахаря… Болото словно узнаёт его и пропускает меня.", ToastKind.Info);
                        }
                    }
                }
                return;
            }

            _phaseTime += Time.unscaledDeltaTime;
            switch (_phase)
            {
                case Phase.MistIn:
                    _mistAlpha = Smooth01(_phaseTime / Mathf.Max(0.01f, mistFadeIn));
                    if (_phaseTime >= mistFadeIn)
                    {
                        _mistAlpha = 1f;
                        _phase = Phase.MistHold;
                        _phaseTime = 0f;
                    }
                    break;

                case Phase.MistHold:
                    _mistAlpha = 1f;
                    if (_phaseTime >= mistHold)
                    {
                        _phase = Phase.Darken;
                        _phaseTime = 0f;
                    }
                    break;

                case Phase.Darken:
                    _mistAlpha = 1f;
                    _blackAlpha = Smooth01(_phaseTime / Mathf.Max(0.01f, darkenDuration));
                    if (_phaseTime >= darkenDuration)
                    {
                        _blackAlpha = 1f;
                        TeleportPlayer();
                        _phase = Phase.BlackHold;
                        _phaseTime = 0f;
                    }
                    break;

                case Phase.BlackHold:
                    _mistAlpha = 0f;
                    _blackAlpha = 1f;
                    if (_phaseTime >= blackHold)
                    {
                        _phase = Phase.Clear;
                        _phaseTime = 0f;
                    }
                    break;

                case Phase.Clear:
                    _mistAlpha = 0f;
                    _blackAlpha = 1f - Smooth01(_phaseTime / Mathf.Max(0.01f, clearFadeDuration));
                    if (_phaseTime >= clearFadeDuration)
                    {
                        _blackAlpha = 0f;
                        _mistAlpha = 0f;
                        _phase = Phase.Idle;
                        _phaseTime = 0f;
                        RestoreControls();
                    }
                    break;
            }
        }

        private bool CanBypassBarrier()
        {
            if (_player == null) return false;

            // Барьер болота пропускает в Балахоне Знахаря или после смерти Гниды до просветления.
            if (QuestManager.Instance != null && QuestManager.Instance.GetFlag("gnida_dead_before_enlightenment"))
                return true;

            GameObject playerGo = _player.gameObject;
            var inventory = playerGo.GetComponent<PlayerInventory>();
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
            if (inventory == null) return false;

            foreach (var slot in inventory.Slots)
            {
                if (slot == null || slot.Item == null) continue;
                if (slot.EquippedSlot == EquipmentType.None) continue;
                if (string.Equals(slot.Item.ItemId, "healer_robe", System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void BeginAnomaly()
        {
            _phase = Phase.MistIn;
            _phaseTime = 0f;
            _mistAlpha = 0f;
            _blackAlpha = 0f;
            _waterMistAlpha = 0f;
            Vector3 soundPos = _player != null
                ? new Vector3(_player.position.x, 7.15f, _player.position.z)
                : new Vector3(fogCenter.x, 7.15f, fogCenter.z);
            TestIslandAudioManager.PlayBarrier(soundPos);
            if (ModalManager.Instance != null)
                ModalManager.Instance.ShowToast("Воздух дрожит. Шаг вперёд — и меня словно отбрасывает обратно, в грязь и туман.", ToastKind.Info);
            FreezeControls();
        }

        // Deep or fast wading in the swamp stirs the anomaly: its mist pulses at the screen edges
        // and faint whispers follow the player, warning that the centre of the swamp is dangerous.
        private void UpdateWaterReaction()
        {
            if (_player == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;

            Vector3 position = _player.position;
            float moveSpeed = 0f;
            if (_hasLastPlayerPosition)
            {
                Vector3 delta = position - _lastPlayerPosition;
                delta.y = 0f;
                float moved = delta.magnitude;
                if (moved < 6f) moveSpeed = moved / dt;
            }
            _lastPlayerPosition = position;
            _hasLastPlayerPosition = true;

            float depth = 0f;
            bool inSwampWater = false;
            if (TestIslandWaterInteraction.TrySampleWater(position, out float waterDepth, out bool isSwamp))
            {
                if (isSwamp && waterDepth > 0.08f)
                {
                    inSwampWater = true;
                    depth = waterDepth;
                }
            }

            float target = 0f;
            if (inSwampWater)
            {
                float depthT = Mathf.InverseLerp(0.08f, 0.75f, depth);
                float motionT = Mathf.Clamp01(moveSpeed / 3.5f);
                target = Mathf.Clamp01(0.2f + 0.4f * depthT + 0.4f * motionT);
            }

            _waterDisturbance = Mathf.MoveTowards(_waterDisturbance, target, dt * 1.1f);
            float pulse = 0.62f + 0.38f * Mathf.Sin(Time.unscaledTime * 1.7f + depth * 4f);
            float mistTarget = _waterDisturbance * 0.24f * pulse;
            _waterMistAlpha = Mathf.MoveTowards(_waterMistAlpha, mistTarget, dt * 0.7f);

            if (_waterDisturbance > 0.55f && Time.time >= _nextWaterWhisperTime)
            {
                _nextWaterWhisperTime = Time.time + Random.Range(6f, 11f);
                TestIslandAudioManager.PlayAnomalyWhisper(new Vector3(position.x, 7.15f, position.z));
            }
        }

        private void FreezeControls()
        {
            if (_frozen) return;
            ResolveRefs();
            if (_controller != null)
            {
                _savedControllerEnabled = _controller.enabled;
                _controller.enabled = false;
            }
            if (_camInput != null)
            {
                _savedInputEnabled = _camInput.enabled;
                _camInput.enabled = false;
            }
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.isKinematic = true;
            }
            _frozen = true;
        }

        private void RestoreControls()
        {
            if (!_frozen) return;
            _frozen = false;
            if (_rb != null)
            {
                _rb.isKinematic = false;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            if (_controller != null) _controller.enabled = _savedControllerEnabled;
            if (_camInput != null) _camInput.enabled = _savedInputEnabled;
        }

        private void TeleportPlayer()
        {
            ResolveRefs();
            if (_player == null) return;
            Vector3 dest = PickDestination();
            Vector3 center = new Vector3(fogCenter.x, 0f, fogCenter.z);
            Vector3 outward = dest - center;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.001f) outward = Vector3.forward;
            outward.Normalize();
            float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

            if (_rb != null)
            {
                _rb.position = dest;
                _rb.rotation = rot;
            }
            _player.SetPositionAndRotation(dest, rot);

            // Камера-орбита смотрит туда же, куда развёрнут игрок (наружу от центра болота)
            if (_orbit != null)
            {
                InputAxis ha = _orbit.HorizontalAxis;
                ha.Value = yaw;
                _orbit.HorizontalAxis = ha;
            }
        }

        private Vector3 PickDestination()
        {
            ResolveRefs();
            Vector2 center2 = new Vector2(fogCenter.x, fogCenter.z);
            float minDist = fogRadius + 7f;

            // Случайная точка в кольце болота снаружи зоны аномалии (равномерно по площади кольца).
            for (int attempt = 0; attempt < 240; attempt++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float maxRadius = EllipseRadiusAtAngle(swampRadii, ang) * 0.94f;
                if (maxRadius <= minDist + 1f) continue;
                float r = Mathf.Sqrt(UnityEngine.Random.Range(minDist * minDist, maxRadius * maxRadius));
                Vector2 p = center2 + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                if (TryMakeSwampSpot(p, out Vector3 pos))
                    return pos;
            }

            // Детерминированный запасной обход по кольцам болота (снаружи от зоны тумана)
            for (int ring = 0; ring < 6; ring++)
            {
                float frac = 0.72f + ring * 0.04f;
                for (int i = 0; i < 64; i++)
                {
                    float ang = i * Mathf.PI * 2f / 64f + ring * 0.27f;
                    float r = EllipseRadiusAtAngle(swampRadii, ang) * frac;
                    if (r < minDist) continue;
                    Vector2 p = center2 + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                    if (TryMakeSwampSpot(p, out Vector3 pos))
                        return pos;
                }
            }

            float fallbackAng = 0f;
            float fallbackR = Mathf.Min(swampRadii.x * 0.9f, Mathf.Max(minDist + 2f, swampRadii.x * 0.82f));
            Vector2 fallback = center2 + new Vector2(Mathf.Cos(fallbackAng), Mathf.Sin(fallbackAng)) * fallbackR;
            return new Vector3(fallback.x, SampleGround(fallback.x, fallback.y) + 0.06f, fallback.y);
        }

        private static float EllipseRadiusAtAngle(Vector2 radii, float angle)
        {
            float c = Mathf.Cos(angle) / Mathf.Max(0.001f, radii.x);
            float s = Mathf.Sin(angle) / Mathf.Max(0.001f, radii.y);
            return 1f / Mathf.Max(0.0001f, Mathf.Sqrt(c * c + s * s));
        }

        private float SampleGround(float x, float z)
        {
            if (_terrain == null) return minGroundY;
            return _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
        }

        // Точка должна лежать на пологом дне/кочке болота (не на склоне берега или холме) и быть свободной.
        private bool TryMakeSwampSpot(Vector2 p, out Vector3 pos)
        {
            pos = default;
            float ground = SampleGround(p.x, p.y);
            if (ground < minGroundY || ground > maxGroundY) return false;
            if (_terrain != null)
            {
                const float d = 1.5f;
                float gx = (SampleGround(p.x + d, p.y) - SampleGround(p.x - d, p.y)) / (2f * d);
                float gz = (SampleGround(p.x, p.y + d) - SampleGround(p.x, p.y - d)) / (2f * d);
                if (gx * gx + gz * gz > maxGroundSlope * maxGroundSlope) return false;
            }
            pos = new Vector3(p.x, ground + 0.06f, p.y);
            return !IsBlocked(pos);
        }

        private bool IsBlocked(Vector3 pos)
        {
            Collider[] hits = Physics.OverlapSphere(pos + Vector3.up * 1.0f, 0.75f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null) continue;
                if (col is TerrainCollider) continue;
                if (_player != null && col.transform.root == _player.root) continue;
                if (col.attachedRigidbody != null && _rb != null && col.attachedRigidbody == _rb) continue;
                return true;
            }
            return false;
        }

        private void EnsureOverlayTextures()
        {
            if (_pixel == null)
            {
                _pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _pixel.SetPixel(0, 0, Color.white);
                _pixel.Apply();
            }
            if (_mistTex != null) return;
            const int size = 192;
            _mistTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _mistTex.name = "SwampAnomalyMistOverlay";
            _mistTex.wrapMode = TextureWrapMode.Repeat;
            _mistTex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            Color dark = new Color(0.56f, 0.56f, 0.56f, 1f);
            Color light = new Color(1.00f, 1.00f, 1.00f, 1f);
            for (int y = 0; y < size; y++)
            {
                float fy = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float fx = x / (float)size;
                    float n = SeamlessNoise(fx, fy, 3f) * 0.7f + SeamlessNoise(fx, fy, 7f) * 0.3f;
                    pixels[y * size + x] = Color.Lerp(dark, light, Mathf.Clamp01(n));
                }
            }
            _mistTex.SetPixels(pixels);
            _mistTex.Apply();
        }

        private static float SeamlessNoise(float fx, float fy, float freq)
        {
            float n00 = Mathf.PerlinNoise(fx * freq, fy * freq);
            float n10 = Mathf.PerlinNoise((fx - 1f) * freq, fy * freq);
            float n01 = Mathf.PerlinNoise(fx * freq, (fy - 1f) * freq);
            float n11 = Mathf.PerlinNoise((fx - 1f) * freq, (fy - 1f) * freq);
            float nx0 = Mathf.Lerp(n00, n10, fx);
            float nx1 = Mathf.Lerp(n01, n11, fx);
            return Mathf.Lerp(nx0, nx1, fy);
        }

        private static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private void OnGUI()
        {
            if (_mistAlpha <= 0.001f && _waterMistAlpha <= 0.001f && _blackAlpha <= 0.001f) return;
            EnsureOverlayTextures();
            GUI.depth = -1000;
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            float mistAlpha = Mathf.Clamp01(Mathf.Max(_mistAlpha, _waterMistAlpha));
            if (mistAlpha > 0.001f)
            {
                float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.777f;
                float t = Time.unscaledTime;
                const float scale = 1.25f;
                Rect uv = new Rect(t * 0.018f, t * 0.009f, aspect * scale, scale);
                Color tint = GetFogTint();
                tint.a = mistAlpha;
                GUI.color = tint;
                GUI.DrawTextureWithTexCoords(full, _mistTex, uv, true);
            }
            if (_blackAlpha > 0.001f)
            {
                GUI.color = new Color(0f, 0f, 0f, _blackAlpha);
                GUI.DrawTexture(full, _pixel);
            }
            GUI.color = Color.white;
        }
    }
}
