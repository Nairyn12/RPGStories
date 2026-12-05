using System;
using System.Collections.Generic;

namespace Game.RPG
{
    public interface IContainer
    {
        IReadOnlyList<ContainerSlot> Slots { get; }
        event Action OnChanged;

        void AddItem(ItemDataSO item, int amount = 1);
        bool RemoveItem(ContainerSlot slot, int amount = 1);
    }
}