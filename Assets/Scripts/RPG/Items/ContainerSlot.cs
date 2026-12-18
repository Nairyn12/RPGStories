using System;

namespace Game.RPG
{
    [Serializable]
    public class ContainerSlot
    {
        public ItemDataSO Item;
        public int Amount;

        // ===== Флаги доступа =====
        // CanSteal=true,  CanTrade=false → карман NPC (можно украсть, но не купить)
        // CanSteal=false, CanTrade=true  → прилавок торговца (можно купить, но не украсть)
        // CanSteal=true,  CanTrade=true  → уникальный торговец (можно и то, и другое)
        // CanLoot=true                    → можно забрать с трупа/из сундука
        // CanPlant=true                   → можно подложить в чужой контейнер
        // IsEquipped=true                 → надето на NPC (крайне сложно украсть)
        public bool CanSteal = true;
        public bool CanTrade = false;
        public bool CanLoot = true;
        public bool CanPlant = false;
        public bool IsEquipped = false;

        public bool WasPlanted = false;
        public bool WasSoldByPlayer = false;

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
                IsEquipped = IsEquipped,
                WasPlanted = WasPlanted,
                WasSoldByPlayer = WasSoldByPlayer
            };
        }
    }
}