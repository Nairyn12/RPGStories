using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Мировые позы оружия на поясе/бедре и за спиной. Используются и для визуала
    /// в ножнах, и для целевой точки руки во время анимации доставания/убирания.
    /// </summary>
    public static class WeaponHolsterPose
    {
        private const float BackBowTiltDegrees = 18f;
        private const float BackBowOffset = 0.14f;
        private const float BackBowVerticalOffset = 0.02f;
        // Геометрический центр модели лука относительно корня префаба.
        private static readonly Vector3 BowMeshCenter = new Vector3(-0.14f, 0.01f, 0f);

        public static bool UsesBackMount(WeaponItemSO weapon)
        {
            return weapon != null && weapon.Grip == WeaponGrip.Ranged;
        }

        public static void GetBackPose(
            Transform playerRoot,
            Transform chest,
            Vector3 modelScale,
            out Vector3 position,
            out Quaternion rotation)
        {
            Quaternion chestRotation = chest != null
                ? chest.rotation
                : (playerRoot != null ? playerRoot.rotation : Quaternion.identity);
            Vector3 up = chest != null ? chest.up : Vector3.up;
            if (up.sqrMagnitude < 0.0001f) up = Vector3.up;
            up.Normalize();

            // Модель лука лежит в плоскости XY, +Z — нормаль плоскости.
            // Разворачиваем её плоскостью к спине, +Z наружу от спины.
            Quaternion baseRotation = chestRotation * Quaternion.Euler(0f, 180f, 0f);
            rotation = baseRotation * Quaternion.Euler(0f, 0f, BackBowTiltDegrees);

            Vector3 forward = playerRoot != null ? playerRoot.forward : Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 mountCenter = chest != null
                ? chest.position
                : (playerRoot != null ? playerRoot.position + up * 1.34f : Vector3.zero);
            mountCenter += -forward * BackBowOffset + Vector3.up * BackBowVerticalOffset;

            Vector3 scaledLocalCenter = new Vector3(
                BowMeshCenter.x * modelScale.x,
                BowMeshCenter.y * modelScale.y,
                BowMeshCenter.z * modelScale.z);
            position = mountCenter - rotation * scaledLocalCenter;
        }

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
