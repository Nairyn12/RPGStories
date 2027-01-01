using System;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Decouples core movement code (Game.RPG assembly) from the scene-specific water simulation.
    /// TestIslandWaterInteraction registers a provider so player, NPC and enemy movement slows down
    /// with water depth without creating an assembly dependency from Game.RPG to scene scripts.
    /// </summary>
    public static class WorldMovementModifier
    {
        public struct WaterSample
        {
            public bool InWater;
            /// <summary>Мировая высота поверхности воды в точке запроса.</summary>
            public float SurfaceY;
            /// <summary>Глубина столба воды от поверхности до дна (террейна) в метрах.</summary>
            public float Depth;
        }

        public delegate bool WaterSampleProviderDelegate(Vector3 worldPosition, out WaterSample sample);

        public static Func<Vector3, float> WaterSpeedMultiplierProvider;
        public static WaterSampleProviderDelegate WaterSampleProvider;

        public static float GetWaterSpeedMultiplier(Vector3 worldPosition)
        {
            Func<Vector3, float> provider = WaterSpeedMultiplierProvider;
            if (provider == null) return 1f;
            try
            {
                float value = provider(worldPosition);
                if (float.IsNaN(value) || value <= 0f) return 1f;
                return Mathf.Min(1f, value);
            }
            catch
            {
                return 1f;
            }
        }

        public static bool TryGetWaterSample(Vector3 worldPosition, out WaterSample sample)
        {
            sample = default;
            WaterSampleProviderDelegate provider = WaterSampleProvider;
            if (provider == null) return false;
            try
            {
                if (!provider(worldPosition, out sample) || !sample.InWater)
                {
                    sample = default;
                    return false;
                }
                return true;
            }
            catch
            {
                sample = default;
                return false;
            }
        }

        public static void ClearProvider()
        {
            WaterSpeedMultiplierProvider = null;
            WaterSampleProvider = null;
        }
    }
}
