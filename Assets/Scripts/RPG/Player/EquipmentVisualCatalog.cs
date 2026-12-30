using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Базовые меши-слои для визуала одежды игрока: голова, волосы и «нижний слой»
    /// (подштанники/обмотки), которые показываются, если соответствующий слот пуст.
    /// </summary>
    [CreateAssetMenu(fileName = "EquipmentVisualCatalog", menuName = "RPG/Equipment Visual Catalog")]
    public class EquipmentVisualCatalog : ScriptableObject
    {
        public GameObject BaseHead;
        public GameObject BaseHair;
        public GameObject BaseBody;
        public GameObject BaseLegs;
        public GameObject BaseHands;
        public GameObject BaseFeet;
    }
}
