using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Armor_", menuName = "RPG/Items/Armor")]
    public class ArmorItemSO : ItemDataSO
    {
        [Header("Stat Modifiers")]
        [Tooltip("Какие бонусы даёт предмет при надевании (например, +2 к выносливости)")]
        public List<StatModifier> Modifiers = new();

        [Header("Visuals")]
        [Tooltip("Префаб части одежды/доспеха, который показывается на игроке при экипировке")]
        public GameObject EquippedVisualPrefab;
    }
}
