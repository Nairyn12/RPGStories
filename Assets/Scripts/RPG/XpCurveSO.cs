using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Кривая опыта. X = уровень, Y = сколько XP нужно, чтобы с этого уровня
    /// перейти на следующий. Multiplier — глобальный множитель поверх кривой.
    /// Кривая редактируется прямо в инспекторе (AnimationCurve).
    /// </summary>
    [CreateAssetMenu(fileName = "XpCurve_", menuName = "RPG/XP Curve")]
    public class XpCurveSO : ScriptableObject
    {
        [Tooltip("X = уровень, Y = XP для перехода на следующий уровень. " +
                 "Дефолт аппроксимирует 100 × level^1.5.")]
        public AnimationCurve Curve = AnimationCurve.Constant(1, 20, 100);

        [Tooltip("Глобальный множитель поверх кривой. Для тюнинга «громкости» XP.")]
        [Range(0.1f, 10f)]
        public float Multiplier = 1f;

        [Range(0, 120)]
        public int MaxLevel = 120;

        public int GetXpForLevel(int level)
        {
            if (Curve == null || Curve.length == 0) return 100;
            float raw = Curve.Evaluate(level) * Multiplier;
            return Mathf.Max(1, Mathf.RoundToInt(raw));
        }

        private void OnEnable()
        {
            // На случай, если ассет создан без Reset (например, скопирован)
            if (Curve == null || Curve.length == 0)
                ResetToDefault();
        }

        [ContextMenu("Reset to default curve")]
        private void ResetToDefault()
        {
            Curve = new AnimationCurve();
            // Генерируем плоскую кривую до 60 уровня
            for (int i = 1; i <= 60; i++)
            {
                // Формула: 100 * level^1.3 (более плоская, чем ^1.5)
                float xp = 100f * Mathf.Pow(i, 1.3f);
                Curve.AddKey(i, xp);
            }

            for (int i = 0; i < Curve.length; i++)
                Curve.SmoothTangents(i, 0f);

            Multiplier = 1f;
            MaxLevel = 60;
        }

        private void Reset()
        {
            ResetToDefault();
        }
    }
}