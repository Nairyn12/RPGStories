using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Shield_", menuName = "RPG/Items/Shield")]
    public class ShieldItemSO : ItemDataSO
    {
        [Header("Stat Modifiers")]
        public List<StatModifier> Modifiers = new();
    }
}
