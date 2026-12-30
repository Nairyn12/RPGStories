using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Мировые позы оружия на поясе/бедре. Используются и для визуала в ножнах,
    /// и для целевой точки руки во время анимации доставания/убирания.
    /// </summary>
    public static class WeaponHolsterPose
    {
        public static void GetPose(
            WeaponAttackStyle style,
            Transform playerRoot,
            Transform hips,
            int sameStyleIndex,
            out Vector3 position,
            out Quaternion rotation)
        {
            Vector3 forward = playerRoot != null ? playerRoot.forward : Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 up = Vector3.up;
            Vector3 hipCenter = hips != null ? hips.position : playerRoot.position + up * 0.95f;

            int index = Mathf.Max(0, sameStyleIndex);
            float sideExtra = index * 0.055f;
            float heightStep = index * 0.02f;
            float backStep = index * 0.045f;

            if (style == WeaponAttackStyle.Knife)
            {
                // Нож висит на правом бедре лезвием вниз, сбоку от ткани,
                // слегка отходя наружу к острию, чтобы едва касаться бедра.
                Vector3 bladeDir = (Vector3.down + right * 0.14f).normalized;
                position = hipCenter
                    + right * (0.21f + sideExtra)
                    + up * (0.045f - heightStep)
                    - forward * (0.01f + backStep);
                // Ось клинка (+Y модели) вниз, плоская сторона обращена наружу от бедра.
                Vector3 flatNormal = (right - bladeDir * Vector3.Dot(right, bladeDir)).normalized;
                rotation = Quaternion.LookRotation(flatNormal, bladeDir);
            }
            else
            {
                // Меч висит у левого бедра: рукоять у пояса, клинок вниз и наискось назад.
                Vector3 bladeDir = (Vector3.down * 0.88f - forward * 0.47f).normalized;
                position = hipCenter
                    - right * (0.19f + sideExtra)
                    + up * (0.045f - heightStep)
                    - forward * (0.04f + backStep);
                rotation = Quaternion.LookRotation(right, bladeDir);
            }
        }
    }
}
