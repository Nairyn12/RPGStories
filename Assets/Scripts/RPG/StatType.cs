namespace Game.RPG
{
    public enum StatType
    {
        None = -1,

        // ===== Resources (0-99) =====
        HealthMax = 0,
        StaminaMax = 1,
        ManaMax = 2,
        Speed = 3, // Скорость передвижения (базовая + от модификаторов)
        Damage = 4, // Урон (базовый + оружие + модификаторы)
        Armor = 5, // Броня (снижает получаемый урон)

        // ===== Branches (100-199) =====
        Agility = 100,
        Combat = 101,
        Magic = 102,
        Charisma = 103,
        Endurance = 104,
        Craft = 105,

        // ===== Skills: Agility (200-299) =====
        Acrobatics = 200,
        Stealth = 201,
        Theft = 202,
        LockPicking = 203,

        // ===== Skills: Combat (300-399) =====
        Strength = 300,
        Melee = 301,
        Ranged = 302,
        Defense = 303,

        // ===== Skills: Magic (400-499) =====
        Elemental = 400,
        Restoration = 401,
        Manipulation = 402,
        Telekinesis = 403,
        MagicFashion = 404, // Волшебный модник

        // ===== Skills: Charisma (500-599) =====
        Persuasion = 500,
        Deception = 501,
        Trade = 502,

        // ===== Skills: Endurance (600-699) =====
        Resilience = 600,
        Regeneration = 601,

        // ===== Skills: Craft (700-799) =====
        Alchemy = 700,
        Blacksmithing = 701,
        Counterfeit = 702,

        // ===== No Branch (800-899) =====
        Perception = 800,
    }

    public static class StatTypeExtensions
    {
        public static bool IsResource(this StatType s) => (int)s >= 0 && (int)s < 100;

        // 🛠 Добавили проверку на характеристику
        public static bool IsAttribute(this StatType s) => (int)s >= 100 && (int)s < 200;

        // Всё, что от 200 и выше - это ветки (навыки)
        public static bool IsSkill(this StatType s) => (int)s >= 200;
    }
}