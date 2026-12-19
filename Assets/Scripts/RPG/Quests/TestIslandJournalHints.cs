using System.Collections.Generic;

namespace Game.RPG
{
    /// <summary>Условные подсказки и исходы журнала для квестов TestIsland (раздел 4.4 спеки).</summary>
    public static class TestIslandJournalHints
    {
        public static string GetActiveHint(QuestDataSO quest, ActiveQuest active, QuestManager qm)
        {
            if (quest == null || active == null || qm == null || quest.Stages == null) return string.Empty;
            int stageIndex = active.CurrentStageIndex;
            if (stageIndex < 0 || stageIndex >= quest.Stages.Count) return string.Empty;
            var stage = quest.Stages[stageIndex];
            string stageId = stage != null ? stage.StageId : string.Empty;

            switch (quest.QuestId)
            {
                case "main_help_child":
                {
                    if (qm.GetFlag("child_healed")) return string.Empty;
                    if (qm.GetFlag("healer_killed") && qm.GetFlag("gnida_in_village"))
                        return "Знахарь мёртв. Ребёнок жив, но времени мало. Торговец ищет лекарство через Гильдию; Гнида помогает, чем может.";
                    if (qm.GetFlag("healer_killed"))
                        return "Знахарь мёртв. Торговец ищет способ через Гильдию. Гнида, кажется, что-то задумал.";
                    if (qm.GetFlag("healer_returned"))
                        return "Знахарь возвращается. Нужно дождаться лечения.";
                    if (qm.GetFlag("elder_intro_done") && !qm.GetFlag("healer_found"))
                        return "Староста говорит, что Знахарь пропал. Его ищут в Священной Роще.";
                    return "Староста у дома знахаря должен знать, что случилось.";
                }

                case "main_find_healer":
                {
                    if (stageId == "find_healer")
                    {
                        var lines = new List<string>
                        {
                            "Староста сказал, что Знахарь ушёл в Священную Рощу. Врата у Рощи перекрыты, но есть и другие пути."
                        };
                        if (qm.GetFlag("gnida_overheard"))
                            lines.Add("Гнида бормочет о Паскуде, знахаре и сне.");
                        if (qm.GetFlag("climb_path_known"))
                            lines.Add("Охотник 1 говорил об уступе на скалах: если уметь лазать, можно перебраться в Рощу.");
                        if (qm.GetFlag("ledge_climbed"))
                            lines.Add("Уступ пройден: путь в Рощу открыт.");
                        return string.Join("\n", lines);
                    }
                    if (stageId == "return_healer")
                    {
                        var lines = new List<string>();
                        if (qm.GetFlag("healer_found") && !qm.GetFlag("healer_returned"))
                            lines.Add("Знахарь у Идола. Его нужно убедить вернуться в деревню.");
                        if (qm.GetFlag("ledge_climbed"))
                            lines.Add("Уступ пройден: путь в Рощу открыт.");
                        if (qm.GetFlag("ancient_note_found"))
                            lines.Add("Древняя записка с болота может что-то значить для Знахаря.");
                        if (qm.GetFlag("ruined_house_examined"))
                            lines.Add("В тёмном лесу — разрушенный дом. Говорят, здесь когда-то жила девушка, которую убили. Знахарь знает об этом больше, чем говорит.");
                        return string.Join("\n", lines);
                    }
                    if (stageId == "heal_child")
                        return "Знахарь вернулся. Нужно вылечить мальчика.";
                    if (stageId == "report_elder")
                        return "Староста ждёт в деревне.";
                    return string.Empty;
                }

                case "side_hunting_knife":
                {
                    if (qm.GetFlag("knife_returned")) return "Квест завершён.";
                    return "Охотник 1 обронил нож на болоте.";
                }

                case "side_herbs_trader":
                    return "Редкая трава растёт в Священной Роще.";

                case "side_sheep_case":
                {
                    bool carcass = qm.GetFlag("sheep_carcass_examined");
                    bool bag = qm.GetFlag("gnida_camp_bag_examined");
                    if (carcass && bag)
                        return "Улики собраны. Можно вернуться к Крестьянину.";
                    if (carcass)
                        return "Овца зарезана аккуратно, задние ноги отрезаны, следов волков нет. Нужно поискать другие следы.";
                    return "Крестьянин подозревает Охотника 2. Стоит осмотреть загон.";
                }

                case "side_wolf_hunt":
                {
                    if (qm.GetFlag("wolf_hunt_resolved")) return "Волки в Глухом лесу перебиты.";
                    if (qm.GetFlag("wolf_hunt_solo")) return "Игрок идёт на волков один.";
                    var hunters = new List<string>();
                    if (qm.GetFlag("wolf_hunt_with_both_hunters") ||
                        qm.GetFlag("wolf_hunt_with_hunter1_only"))
                        hunters.Add("Охотник 1");
                    if (qm.GetFlag("wolf_hunt_with_both_hunters") ||
                        qm.GetFlag("wolf_hunt_with_hunter2_only"))
                        hunters.Add("Охотник 2");
                    string text = hunters.Count > 0 ? "На охоту идут: " + string.Join(", ", hunters) + "." : string.Empty;
                    string role = qm.GetFlag("wolf_hunt_player_fights")
                        ? "Игрок сражается."
                        : qm.GetFlag("wolf_hunt_player_stands_back")
                            ? "Игрок остаётся в стороне."
                            : qm.GetFlag("wolf_hunt_player_absent")
                                ? "Игрок отпустил охотников без себя."
                                : string.Empty;
                    if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(role)) return text + " " + role;
                    if (!string.IsNullOrEmpty(text)) return text;
                    return role;
                }
            }

            return string.Empty;
        }

        public static bool TryGetCompletedOverride(QuestDataSO quest, QuestRecord record, QuestManager qm,
            out string title, out string description)
        {
            title = null;
            description = null;
            if (quest == null || qm == null) return false;

            if (quest.QuestId == "side_wolf_hunt")
            {
                if (qm.GetFlag("hunter_dead"))
                {
                    title = "Охотник погиб";
                    description = "Один из охотников не вернулся с охоты.";
                }
                else if (qm.GetFlag("hunter_wounded"))
                {
                    title = "Один охотник ранен";
                    description = "Охотники перебили волков, но один из них ранен.";
                }
                else
                {
                    title = "Все охотники живы";
                    description = "Волки в Глухом лесу перебиты, никто из охотников не пострадал.";
                }
                return true;
            }

            if (quest.QuestId == "side_sheep_case" && record != null &&
                string.Equals(record.OutcomeId, "completed", System.StringComparison.OrdinalIgnoreCase))
            {
                if (qm.GetFlag("sheep_case_truth"))
                {
                    title = "Правда раскрыта";
                    description = "Следы ведут к Гниде.";
                }
                else if (qm.GetFlag("sheep_case_framed_hunter2"))
                {
                    title = "Охотник 2 обвинён";
                    description = "Охотник 2 обвинён.";
                }
                return true;
            }

            return false;
        }
    }
}
