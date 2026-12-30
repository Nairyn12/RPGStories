using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Helmet_", menuName = "RPG/Items/Helmet")]
    public class HelmetItemSO : ItemDataSO
    {
        [Header("Stat Modifiers")]
        public List<StatModifier> Modifiers = new();

        [Header("Visuals")]
        [Tooltip("Префаб головного убора/шлема, который показывается на игроке при экипировке")]
        public GameObject EquippedVisualPrefab;
    }
}
