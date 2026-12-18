using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    public enum QuestType
    {
        Main,
        Side
    }

    public enum ObjectiveType
    {
        KillEnemy,
        CollectItem,
        TalkToNPC,
        ReachLocation,
        Interact,
        Custom
    }

    public enum QuestRewardType
    {
        Xp,
        Item,
        Reputation,
        PermanentStat
    }

    [System.Serializable]
    public class QuestObjective
    {
        public ObjectiveType Type;

        [Tooltip("ID цели: ID врага, предмета, NPC, локации, объекта или события")]
        public string TargetId;

        [Tooltip("Тема/реплика для TalkToNPC или Interact. Для остальных типов можно оставить пустым")]
        public string TopicId;

        [Tooltip("Текст цели для журнала")]
        public string DisplayText;

        [Tooltip("Сколько раз нужно выполнить цель")]
        public int RequiredAmount = 1;
    }

    [System.Serializable]
    public class QuestStage
    {
        public string StageId;
        public string Title;
        [TextArea(2, 4)]
        public string Description;
        public List<QuestObjective> Objectives = new();
    }

    [System.Serializable]
    public class QuestReward
    {
        public QuestRewardType Type;
        public ItemDataSO Item;
        [Tooltip("ID фракции для Reputation или имя StatType для PermanentStat")]
        public string TargetId;
        public int Amount = 1;

        [Tooltip("Награда выдаётся только если этот флаг установлен")]
        public string RequiredFlag;

        [Tooltip("Награда не выдаётся, если этот флаг установлен")]
        public string ForbiddenFlag;
    }

    [System.Serializable]
    public class QuestOutcomeDefinition
    {
        public string OutcomeId;
        public string Title;
        [TextArea(2, 4)]
        public string Description;
    }

    [CreateAssetMenu(fileName = "Quest_", menuName = "RPG/Quest")]
    public class QuestDataSO : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Стабильный ID для сохранений (например, find_healer)")]
        public string QuestId;
        public string Title;
        [TextArea(3, 5)]
        public string Description;
        public QuestType Type = QuestType.Side;
        public string QuestGiver;

        [Header("Structure")]
        public List<QuestStage> Stages = new();
        public List<QuestDataSO> Prerequisites = new();
        [Tooltip("Исход по умолчанию, если квест завершается автоматически или через turn_in_quest")]
        public string DefaultOutcomeId = "completed";
        [Tooltip("Если true — после выполнения последнего этапа квест сразу завершается, без сдачи NPC")]
        public bool AutoCompleteOnFinalStage;

        [Header("Legacy single-stage objectives")]
        public List<QuestObjective> Objectives = new();

        [Header("Rewards")]
        public List<QuestReward> Rewards = new();
        public List<QuestOutcomeDefinition> Outcomes = new();

        [Header("Legacy rewards")]
        public int RewardXp;
        public ItemDataSO RewardItem;
        public int RewardItemAmount = 1;

        public bool HasStages => Stages != null && Stages.Count > 0;
        public int StageCount => HasStages ? Stages.Count : 1;

        public List<QuestObjective> GetObjectives(int stageIndex)
        {
            if (HasStages)
            {
                if (stageIndex < 0 || stageIndex >= Stages.Count) return new List<QuestObjective>();
                var stage = Stages[stageIndex];
                return stage != null && stage.Objectives != null ? stage.Objectives : new List<QuestObjective>();
            }
            return stageIndex == 0 && Objectives != null ? Objectives : new List<QuestObjective>();
        }

        public string GetStageTitle(int stageIndex)
        {
            if (HasStages && stageIndex >= 0 && stageIndex < Stages.Count)
            {
                var stage = Stages[stageIndex];
                return stage != null ? stage.Title : string.Empty;
            }
            return string.Empty;
        }

        public string GetStageDescription(int stageIndex)
        {
            if (HasStages && stageIndex >= 0 && stageIndex < Stages.Count)
            {
                var stage = Stages[stageIndex];
                return stage != null ? stage.Description : string.Empty;
            }
            return string.Empty;
        }

        public QuestOutcomeDefinition GetOutcome(string outcomeId)
        {
            if (Outcomes == null || string.IsNullOrWhiteSpace(outcomeId)) return null;
            for (int i = 0; i < Outcomes.Count; i++)
            {
                var outcome = Outcomes[i];
                if (outcome != null && string.Equals(outcome.OutcomeId, outcomeId, System.StringComparison.OrdinalIgnoreCase))
                    return outcome;
            }
            return null;
        }

        public string ResolveOutcomeTitle(string outcomeId)
        {
            var outcome = GetOutcome(outcomeId);
            if (outcome != null && !string.IsNullOrWhiteSpace(outcome.Title)) return outcome.Title;
            return string.IsNullOrWhiteSpace(outcomeId) ? "Завершён" : outcomeId;
        }
    }
}
