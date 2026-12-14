namespace Game.RPG
{
    /// <summary>Имена внешних функций и команд, которые понимает Ink-диалог.</summary>
    public static class DialogueApi
    {
        public static readonly string[] ExternalFunctions =
        {
            "has_item",
            "item_count",
            "quest_state",
            "stat",
            "skill",
            "reputation",
            "npc_reputation",
            "has_flag"
        };

        public static readonly string[] BuiltInCommands =
        {
            "start_quest",
            "turn_in_quest",
            "give_item",
            "take_item",
            "modify_reputation",
            "set_flag",
            "clear_flag",
            "start_trade",
            "end_dialogue"
        };
    }
}
