using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Ammo_", menuName = "RPG/Items/Ammo")]
    public class AmmoItemSO : ItemDataSO
    {
        [Header("Ammo Stats")]
        [Tooltip("Урон стрелы, который прибавляется к урону оружия")]
        public float BaseDamage = 1f;

        [Header("Projectile")]
        [Tooltip("Визуальный префаб стрелы для полёта и натяжения лука")]
        public GameObject ProjectileVisualPrefab;
    }
}
