using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Helmet_", menuName = "RPG/Items/Helmet")]
    public class HelmetItemSO : ItemDataSO
    {
        [Header("Stat Modifiers")]
        public List<StatModifier> Modifiers = new();
    }
}
