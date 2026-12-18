using System;
using System.Collections.Generic;
using System.Linq;
using Game.RPG;
using UnityEditor;
using UnityEngine;

public class QuestValidationResult
{
    public readonly List<string> Errors = new();
    public readonly List<string> Warnings = new();
    public bool IsValid => Errors.Count == 0;

    public override string ToString()
    {
        if (IsValid && Warnings.Count == 0) return "Квесты в порядке: ошибок нет.";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Проверка квестов: ошибок {Errors.Count}, предупреждений {Warnings.Count}.");
        foreach (var error in Errors) sb.AppendLine("ERROR: " + error);
        foreach (var warning in Warnings) sb.AppendLine("WARN: " + warning);
        return sb.ToString();
    }
}

public static class QuestValidator
{
    private const string QuestCatalogPath = "Assets/Scripts/RPG/Quests/QuestCatalog.asset";

    [MenuItem("Tools/RPG/Validate Quests")]
    public static void ValidateMenu()
    {
        var result = ValidateAll();
        if (result.IsValid) Debug.Log("[QuestValidator] " + result);
        else Debug.LogError("[QuestValidator] " + result);
    }

    public static QuestValidationResult ValidateAll()
    {
        var result = new QuestValidationResult();
        var catalog = AssetDatabase.LoadAssetAtPath<QuestCatalogSO>(QuestCatalogPath);
        if (catalog == null)
        {
            result.Errors.Add($"Не найден каталог квестов {QuestCatalogPath}.");
            return result;
        }

        var quests = catalog.Quests.Where(q => q != null).ToList();
        var byId = new Dictionary<string, QuestDataSO>(StringComparer.OrdinalIgnoreCase);
        foreach (var quest in quests)
        {
            if (string.IsNullOrWhiteSpace(quest.QuestId))
            {
                result.Errors.Add($"Квест '{quest.name}' имеет пустой QuestId.");
                continue;
            }
            if (byId.ContainsKey(quest.QuestId))
            {
                result.Errors.Add($"Дублирующийся QuestId '{quest.QuestId}' (ассет {quest.name}).");
                continue;
            }
            byId[quest.QuestId] = quest;
        }

        var itemIds = new HashSet<string>(
            Resources.LoadAll<ItemDataSO>("Items")
                .Where(i => i != null && !string.IsNullOrWhiteSpace(i.ItemId))
                .Select(i => i.ItemId),
            StringComparer.OrdinalIgnoreCase);

        var factionIds = new HashSet<string>(
            Resources.LoadAll<FactionDataSO>("Factions")
                .Where(f => f != null && !string.IsNullOrWhiteSpace(f.FactionId))
                .Select(f => f.FactionId),
            StringComparer.OrdinalIgnoreCase);

        var npcIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var guid in AssetDatabase.FindAssets("t:InkDialogueSO"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var dialogue = AssetDatabase.LoadAssetAtPath<InkDialogueSO>(path);
            if (dialogue != null && !string.IsNullOrWhiteSpace(dialogue.NpcId))
                npcIds.Add(dialogue.NpcId);
        }

        foreach (var quest in quests)
        {
            if (string.IsNullOrWhiteSpace(quest.QuestId)) continue;
            string where = $"Quest '{quest.QuestId}'";

            if (string.IsNullOrWhiteSpace(quest.Title))
                result.Warnings.Add($"{where}: пустой Title.");

            if (quest.HasStages)
            {
                for (int i = 0; i < quest.Stages.Count; i++)
                {
                    var stage = quest.Stages[i];
                    if (stage == null)
                    {
                        result.Errors.Add($"{where}: этап {i} равен null.");
                        continue;
                    }
                    if (stage.Objectives == null || stage.Objectives.Count == 0)
                        result.Errors.Add($"{where}: этап '{stage.StageId}' не содержит целей.");
                    else
                        ValidateObjectives(where + $" stage '{stage.StageId}'", stage.Objectives, itemIds, npcIds, result);
                }
            }
            else
            {
                if (quest.Objectives == null || quest.Objectives.Count == 0)
                    result.Errors.Add($"{where}: нет ни этапов, ни целей.");
                else
                    ValidateObjectives(where, quest.Objectives, itemIds, npcIds, result);
            }

            ValidatePrerequisites(quest, byId, result);

            if (quest.Rewards != null)
            {
                foreach (var reward in quest.Rewards)
                {
                    if (reward == null) continue;
                    ValidateReward(where, reward, itemIds, factionIds, result);
                }
            }
            else if (quest.RewardItem != null && string.IsNullOrWhiteSpace(quest.RewardItem.ItemId))
            {
                result.Warnings.Add($"{where}: у legacy-награды пустой ItemId.");
            }

            ValidateOutcomes(where, quest, result);
        }

        return result;
    }

    private static void ValidateObjectives(string where, List<QuestObjective> objectives,
        HashSet<string> itemIds, HashSet<string> npcIds, QuestValidationResult result)
    {
        for (int i = 0; i < objectives.Count; i++)
        {
            var obj = objectives[i];
            if (obj == null)
            {
                result.Errors.Add($"{where}: цель {i} равна null.");
                continue;
            }
            if (string.IsNullOrWhiteSpace(obj.TargetId))
                result.Errors.Add($"{where}: цель {i} имеет пустой TargetId.");
            if (obj.RequiredAmount <= 0)
                result.Errors.Add($"{where}: цель {i} имеет RequiredAmount <= 0.");

            switch (obj.Type)
            {
                case ObjectiveType.CollectItem:
                    if (!string.IsNullOrWhiteSpace(obj.TargetId) && !itemIds.Contains(obj.TargetId))
                        result.Errors.Add($"{where}: предмет '{obj.TargetId}' для CollectItem не найден.");
                    break;
                case ObjectiveType.TalkToNPC:
                    if (string.IsNullOrWhiteSpace(obj.TopicId))
                        result.Errors.Add($"{where}: TalkToNPC '{obj.TargetId}' должен иметь TopicId конкретной реплики.");
                    if (!string.IsNullOrWhiteSpace(obj.TargetId) && npcIds.Count > 0 && !npcIds.Contains(obj.TargetId))
                        result.Errors.Add($"{where}: NPC '{obj.TargetId}' не найден среди InkDialogueSO.NpcId.");
                    break;
                case ObjectiveType.ReachLocation:
                case ObjectiveType.Interact:
                case ObjectiveType.Custom:
                    if (string.IsNullOrWhiteSpace(obj.TargetId))
                        result.Errors.Add($"{where}: цель {i} требует TargetId.");
                    break;
            }
        }
    }

    private static void ValidatePrerequisites(QuestDataSO quest, Dictionary<string, QuestDataSO> byId,
        QuestValidationResult result)
    {
        if (quest.Prerequisites == null) return;
        foreach (var prerequisite in quest.Prerequisites)
        {
            if (prerequisite == null)
            {
                result.Errors.Add($"Quest '{quest.QuestId}': null в Prerequisites.");
                continue;
            }
            if (string.IsNullOrWhiteSpace(prerequisite.QuestId) || !byId.ContainsKey(prerequisite.QuestId))
                result.Errors.Add($"Quest '{quest.QuestId}': предпосылка '{prerequisite.QuestId}' отсутствует в QuestCatalog.");
        }
        if (HasPrerequisiteCycle(quest, new HashSet<QuestDataSO>(), new HashSet<QuestDataSO>()))
            result.Errors.Add($"Quest '{quest.QuestId}': циклическая зависимость в Prerequisites.");
    }

    private static bool HasPrerequisiteCycle(QuestDataSO quest, HashSet<QuestDataSO> visiting, HashSet<QuestDataSO> visited)
    {
        if (quest == null) return false;
        if (visiting.Contains(quest)) return true;
        if (visited.Contains(quest)) return false;
        visiting.Add(quest);
        if (quest.Prerequisites != null)
        {
            foreach (var prerequisite in quest.Prerequisites)
            {
                if (HasPrerequisiteCycle(prerequisite, visiting, visited)) return true;
            }
        }
        visiting.Remove(quest);
        visited.Add(quest);
        return false;
    }

    private static void ValidateReward(string where, QuestReward reward, HashSet<string> itemIds,
        HashSet<string> factionIds, QuestValidationResult result)
    {
        if (reward.Amount < 0)
            result.Errors.Add($"{where}: отрицательное количество в награде ({reward.Amount}).");

        switch (reward.Type)
        {
            case QuestRewardType.Item:
                if (reward.Item != null)
                {
                    if (string.IsNullOrWhiteSpace(reward.Item.ItemId) || !itemIds.Contains(reward.Item.ItemId))
                        result.Errors.Add($"{where}: предмет награды '{reward.Item.name}' не найден в Resources/Items.");
                }
                else if (string.IsNullOrWhiteSpace(reward.TargetId) || !itemIds.Contains(reward.TargetId))
                {
                    result.Errors.Add($"{where}: награда-предмет '{reward.TargetId}' не найдена.");
                }
                break;
            case QuestRewardType.Reputation:
                if (string.IsNullOrWhiteSpace(reward.TargetId) || !factionIds.Contains(reward.TargetId))
                    result.Errors.Add($"{where}: фракция награды '{reward.TargetId}' не найдена.");
                break;
            case QuestRewardType.PermanentStat:
                if (!Enum.TryParse<StatType>(reward.TargetId, true, out _))
                    result.Errors.Add($"{where}: неизвестная характеристика награды '{reward.TargetId}'.");
                break;
        }
    }

    private static void ValidateOutcomes(string where, QuestDataSO quest, QuestValidationResult result)
    {
        if (quest.Outcomes == null || quest.Outcomes.Count == 0)
        {
            if (quest.AutoCompleteOnFinalStage)
                result.Errors.Add($"{where}: AutoCompleteOnFinalStage требует список Outcomes.");
            return;
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var outcome in quest.Outcomes)
        {
            if (outcome == null || string.IsNullOrWhiteSpace(outcome.OutcomeId))
            {
                result.Errors.Add($"{where}: исход с пустым OutcomeId.");
                continue;
            }
            if (!ids.Add(outcome.OutcomeId))
                result.Errors.Add($"{where}: дублирующийся OutcomeId '{outcome.OutcomeId}'.");
        }
        if (!string.IsNullOrWhiteSpace(quest.DefaultOutcomeId) && !ids.Contains(quest.DefaultOutcomeId))
            result.Errors.Add($"{where}: DefaultOutcomeId '{quest.DefaultOutcomeId}' отсутствует в Outcomes.");
    }
}
