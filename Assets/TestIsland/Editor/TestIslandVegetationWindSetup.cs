using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.TestIsland.EditorTools
{
    /// <summary>
    /// Переводит материалы растительности на TestIsland/VegetationWind и запекает
    /// веса ветра в UV3 мешей GrassChunks/DarkGrassChunks/WheatChunks.
    /// Погодный ветер (сила и направление) приходит из TestIslandSkyWeather.
    /// </summary>
    public static class TestIslandVegetationWindSetup
    {
        public const string WindShaderName = "TestIsland/VegetationWind";
        private const string GeneratedFolder = "Assets/Generated/TestIsland";
        private const string GrassFolder = GeneratedFolder + "/Grass";

        private struct WindSettings
        {
            public float height;
            public float amplitude;
            public float flutter;
            public float frequency;
            public bool vertexWeight;
        }

        [MenuItem("Tools/TestIsland/Setup Vegetation Wind")]
        public static void ApplyToOpenScene()
        {
            int materialsChanged = ConvertSceneVegetationMaterials();
            int meshesChanged = EnsureGrassMeshWindData();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TestIslandVegetationWind] Материалов обработано: {materialsChanged}, мешей травы обновлено: {meshesChanged}");
        }

        /// <summary>Конвертирует материалы растительности в открытой сцене и возвращает число изменённых.</summary>
        public static int ConvertSceneVegetationMaterials()
        {
            Shader windShader = Shader.Find(WindShaderName);
            if (windShader == null)
            {
                Debug.LogError($"[TestIslandVegetationWind] Не найден шейдер {WindShaderName}");
                return 0;
            }

            Dictionary<Material, string> groupByMaterial = CollectVegetationMaterials();
            int changed = 0;
            foreach (var kv in groupByMaterial)
            {
                Material m = kv.Key;
                if (m == null) continue;
                string group = kv.Value;
                bool wasWind = m.shader != null && m.shader.name == WindShaderName;
                bool isLit = m.shader != null && m.shader.name == "Universal Render Pipeline/Lit";
                if (!wasWind && !isLit) continue;

                if (!wasWind)
                {
                    bool alphaTest = (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f)
                        || m.IsKeywordEnabled("_ALPHATEST_ON")
                        || m.renderQueue == (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    string[] oldKeywords = m.shaderKeywords;

                    m.shader = windShader;
                    foreach (string keyword in oldKeywords)
                    {
                        if (!string.IsNullOrEmpty(keyword))
                            m.EnableKeyword(keyword);
                    }
                    if (alphaTest)
                    {
                        m.SetFloat("_AlphaClip", 1f);
                        m.EnableKeyword("_ALPHATEST_ON");
                    }
                }

                WindSettings settings = GetSettings(group, m.name);
                ApplyWindSettings(m, settings);
                EditorUtility.SetDirty(m);
                changed++;
            }
            return changed;
        }

        private static Dictionary<Material, string> CollectVegetationMaterials()
        {
            var result = new Dictionary<Material, string>();
            GameObject env = GameObject.Find("Environment");
            if (env == null) return result;

            // Порядок важен: если материал используется и на дереве, и на кусте/камыше,
            // применяем настройки более высокого растения.
            string[] groupNames = { "Trees", "Bushes", "Reeds", "Flowers_Start", "GrassChunks", "DarkGrassChunks", "WheatChunks" };
            foreach (string groupName in groupNames)
            {
                Transform group = env.transform.Find(groupName);
                if (group == null) continue;
                Renderer[] renderers = group.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in renderers)
                {
                    if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SpriteRenderer) continue;
                    Material[] mats = r.sharedMaterials;
                    foreach (Material m in mats)
                    {
                        if (m == null || m.shader == null) continue;
                        if (m.name.IndexOf("Mushroom", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        string shaderName = m.shader.name;
                        if (shaderName != WindShaderName && shaderName != "Universal Render Pipeline/Lit") continue;
                        if (!result.ContainsKey(m))
                            result[m] = groupName;
                    }
                }
            }
            return result;
        }

        private static WindSettings GetSettings(string group, string materialName)
        {
            string lower = materialName != null ? materialName.ToLowerInvariant() : "";
            WindSettings s = new WindSettings { height = 8f, amplitude = 0.30f, flutter = 0.35f, frequency = 1f, vertexWeight = false };
            switch (group)
            {
                case "Trees":
                    s.frequency = 0.9f;
                    s.flutter = 0.40f;
                    if (lower.Contains("spruce") || lower.Contains("fir") || lower.Contains("pine") || lower.Contains("conifer"))
                    {
                        s.height = 10.5f;
                        s.amplitude = 0.52f;
                        s.flutter = 0.34f;
                        s.frequency = 0.85f;
                    }
                    else if (lower.Contains("fruit"))
                    {
                        s.height = 6.5f;
                        s.amplitude = 0.46f;
                        s.flutter = 0.44f;
                        s.frequency = 0.95f;
                    }
                    else
                    {
                        s.height = 8.5f;
                        s.amplitude = 0.50f;
                        s.flutter = 0.40f;
                    }
                    break;
                case "Bushes":
                    s.height = 4.0f;
                    s.amplitude = 0.34f;
                    s.flutter = 0.58f;
                    s.frequency = 1.05f;
                    break;
                case "Reeds":
                    s.height = 2.2f;
                    s.amplitude = 0.44f;
                    s.flutter = 0.72f;
                    s.frequency = 1.15f;
                    break;
                case "Flowers_Start":
                    s.height = 1.1f;
                    s.amplitude = 0.24f;
                    s.flutter = 0.72f;
                    s.frequency = 1.3f;
                    break;
                case "GrassChunks":
                    s.vertexWeight = true;
                    s.height = 1f;
                    s.amplitude = 0.20f;
                    s.flutter = 0.55f;
                    s.frequency = 1.15f;
                    break;
                case "DarkGrassChunks":
                    s.vertexWeight = true;
                    s.height = 1f;
                    s.amplitude = 0.15f;
                    s.flutter = 0.50f;
                    s.frequency = 1.1f;
                    break;
                case "WheatChunks":
                    s.vertexWeight = true;
                    s.height = 1f;
                    s.amplitude = 0.27f;
                    s.flutter = 0.65f;
                    s.frequency = 1.2f;
                    break;
            }
            return s;
        }

        public static void ApplyWindSettings(Material m, float height, float amplitude, float flutter, float frequency, bool vertexWeight)
        {
            if (m == null) return;
            if (m.HasProperty("_WindHeight")) m.SetFloat("_WindHeight", height);
            if (m.HasProperty("_WindAmplitude")) m.SetFloat("_WindAmplitude", amplitude);
            if (m.HasProperty("_WindFlutter")) m.SetFloat("_WindFlutter", flutter);
            if (m.HasProperty("_WindFrequency")) m.SetFloat("_WindFrequency", frequency);
            if (m.HasProperty("_WindVertexWeight")) m.SetFloat("_WindVertexWeight", vertexWeight ? 1f : 0f);
        }

        private static void ApplyWindSettings(Material m, WindSettings s)
        {
            ApplyWindSettings(m, s.height, s.amplitude, s.flutter, s.frequency, s.vertexWeight);
        }

        /// <summary>Запекает в UV3 мешей травы: x = вес по высоте (0..1), y = случайная фаза.</summary>
        public static int EnsureGrassMeshWindData()
        {
            int changed = 0;
            string[] guids = AssetDatabase.FindAssets("t:Mesh", new[] { GrassFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || !path.StartsWith(GrassFolder, StringComparison.OrdinalIgnoreCase)) continue;
                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null) continue;
                string meshName = mesh.name;
                if (meshName.IndexOf("GrassChunk", StringComparison.OrdinalIgnoreCase) < 0
                    && meshName.IndexOf("WheatChunk", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (ApplyWindDataToGrassMesh(mesh))
                {
                    EditorUtility.SetDirty(mesh);
                    changed++;
                }
            }
            return changed;
        }

        public static bool ApplyWindDataToGrassMesh(Mesh mesh)
        {
            if (mesh == null) return false;
            int vertexCount = mesh.vertexCount;
            if (vertexCount == 0 || vertexCount % 4 != 0) return false;
            Vector3[] verts = mesh.vertices;
            Vector4[] wind = new Vector4[vertexCount];
            for (int i = 0; i < vertexCount; i += 4)
            {
                Vector3 v0 = verts[i];
                Vector3 v1 = verts[i + 1];
                Vector3 v2 = verts[i + 2];
                Vector3 v3 = verts[i + 3];
                float baseY = Mathf.Min(Mathf.Min(v0.y, v1.y), Mathf.Min(v2.y, v3.y));
                float topY = Mathf.Max(Mathf.Max(v0.y, v1.y), Mathf.Max(v2.y, v3.y));
                float invSpan = 1f / Mathf.Max(0.0001f, topY - baseY);
                float h = Mathf.Sin(v0.x * 12.9898f + v0.z * 78.233f) * 43758.5453f;
                float phase = h - Mathf.Floor(h);
                wind[i] = new Vector4(Mathf.Clamp01((v0.y - baseY) * invSpan), phase, 0f, 0f);
                wind[i + 1] = new Vector4(Mathf.Clamp01((v1.y - baseY) * invSpan), phase, 0f, 0f);
                wind[i + 2] = new Vector4(Mathf.Clamp01((v2.y - baseY) * invSpan), phase, 0f, 0f);
                wind[i + 3] = new Vector4(Mathf.Clamp01((v3.y - baseY) * invSpan), phase, 0f, 0f);
            }
            mesh.SetUVs(3, wind);
            return true;
        }
    }
}
