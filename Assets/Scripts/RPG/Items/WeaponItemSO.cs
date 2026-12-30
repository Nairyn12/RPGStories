using UnityEngine;

namespace Game.RPG
{
    public enum WeaponGrip
    {
        OneHanded,
        TwoHanded,
        Ranged
    }

    public enum WeaponAttackStyle
    {
        Sword,
        Knife
    }

    [CreateAssetMenu(fileName = "Weapon_", menuName = "RPG/Items/Weapon")]
    public class WeaponItemSO : ItemDataSO
    {
        [Header("Combat Stats")]
        [Tooltip("Одноручное, двуручное или стрелковое (лук/арбалет/метательное)")]
        public WeaponGrip Grip = WeaponGrip.OneHanded;

        public bool BlocksShield => Grip != WeaponGrip.OneHanded;

        public float BaseDamage = 10f;
        public float AttackCooldown = 0.8f;
        public float AttackRange = 1.5f;
        public float StaminaCost = 0f;

        [Header("Scaling")]
        [Tooltip("Насколько процентов растет урон за 1 единицу навыка Melee")]
        public float MeleeScaling = 0.05f;

        public float CalculateDamage(PlayerStats stats)
        {
            if (stats == null) return BaseDamage;

            // BaseDamage учитывается в общем стате Damage (добавляется при экипировке).
            float damage = Mathf.Max(0f, stats.GetStat(StatType.Damage));
            float meleeSkill = stats.GetStat(StatType.Melee);
            return damage * (1f + (meleeSkill * MeleeScaling));
        }

        [Header("Animations")]
        [Tooltip("Набор анимаций атаки для этого типа оружия")]
        public WeaponAttackStyle AttackStyle = WeaponAttackStyle.Sword;

        [Header("Visuals")]
        [Tooltip("Префаб 3D-модели оружия для отображения в правой руке при экипировке")]
        public GameObject EquippedVisualPrefab;
        [Tooltip("Локальная позиция модели относительно кости правой руки")]
        public Vector3 HandLocalPosition = Vector3.zero;
        [Tooltip("Локальный поворот модели относительно кости правой руки (градусы)")]
        public Vector3 HandLocalEuler = Vector3.zero;
        [Tooltip("Локальный масштаб модели в руке")]
        public Vector3 HandLocalScale = Vector3.one;
    }
}
