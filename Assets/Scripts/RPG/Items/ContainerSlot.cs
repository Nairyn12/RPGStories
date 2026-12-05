using System;

namespace Game.RPG
{
    [Serializable]
    public class ContainerSlot
    {
        public ItemDataSO Item;
        public int Amount;

        // 🎯 Флаги доступа (в рантайме не редактируются пока что, но заложены)
        public bool CanSteal = true;
        public bool CanTrade = false;
        public bool CanLoot = true;
        public bool CanPlant = false;
        public bool IsEquipped = false;

        public bool IsEmpty => Item == null || Amount <= 0;

        public ContainerSlot() { }

        public ContainerSlot(ItemDataSO item, int amount = 1)
        {
            Item = item;
            Amount = amount;
        }

        public ContainerSlot Clone()
        {
            return new ContainerSlot
            {
                Item = Item,
                Amount = Amount,
                CanSteal = CanSteal,
                CanTrade = CanTrade,
                CanLoot = CanLoot,
                CanPlant = CanPlant,
                IsEquipped = IsEquipped
            };
        }
    }
}