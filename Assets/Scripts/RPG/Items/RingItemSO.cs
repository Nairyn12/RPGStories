using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Ring_", menuName = "RPG/Items/Ring")]
    public class RingItemSO : ItemDataSO
    {
        [Header("Stat Modifiers")]
        public List<StatModifier> Modifiers = new();
    }
}
