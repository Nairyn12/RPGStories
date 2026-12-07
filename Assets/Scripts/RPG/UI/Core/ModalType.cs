namespace Game.RPG
{
    public enum ModalCategory
    {
        None = 0,
        System = 1,       // Смерть, Главное меню
        Info = 2,         // Инвентарь, Статы, Журнал
        Interactive = 3   // Торговля, Диалог, Сундук, Воровство, Взлом
    }

    public enum ModalType
    {
        None = 0,

        // System
        Death = 1,
        MainMenu = 2,

        // Info
        Inventory = 10,
        Stats = 11,
        QuestJournal = 12,

        // Interactive
        Trade = 20,
        Dialogue = 21,
        Chest = 22,
        Pickpocket = 23,
        Lockpick = 24
    }

    public static class ModalTypeExtensions
    {
        public static ModalCategory GetCategory(this ModalType type)
        {
            if (type == ModalType.None) return ModalCategory.None;
            int v = (int)type;
            if (v >= 1 && v < 10) return ModalCategory.System;
            if (v >= 10 && v < 20) return ModalCategory.Info;
            if (v >= 20 && v < 30) return ModalCategory.Interactive;
            return ModalCategory.None;
        }
    }
}