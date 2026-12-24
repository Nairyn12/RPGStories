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
        public static Func<Vector3, float> WaterSpeedMultiplierProvider;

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

        public static void ClearProvider()
        {
            WaterSpeedMultiplierProvider = null;
        }
    }
}
