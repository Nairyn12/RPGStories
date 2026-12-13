using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>Реестр квестов для восстановления состояния по стабильному QuestId.</summary>
    [CreateAssetMenu(fileName = "QuestCatalog", menuName = "RPG/Quest Catalog")]
    public class QuestCatalogSO : ScriptableObject
    {
        [SerializeField] private List<QuestDataSO> quests = new();

        private Dictionary<string, QuestDataSO> _byId;

        public IReadOnlyList<QuestDataSO> Quests => quests;

        public QuestDataSO GetById(string questId)
        {
            if (string.IsNullOrWhiteSpace(questId)) return null;

            EnsureCache();
            return _byId.TryGetValue(questId, out var quest) ? quest : null;
        }

        public bool TryGetById(string questId, out QuestDataSO quest)
        {
            quest = GetById(questId);
            return quest != null;
        }

        public void RebuildCache()
        {
            _byId = new Dictionary<string, QuestDataSO>();
            foreach (var quest in quests)
            {
                if (quest == null)
                {
                    Debug.LogWarning("[QuestCatalog] В каталоге есть пустая ссылка на квест.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(quest.QuestId))
                {
                    Debug.LogWarning($"[QuestCatalog] У квеста '{quest.name}' пустой QuestId.");
                    continue;
                }

                if (_byId.ContainsKey(quest.QuestId))
                {
                    Debug.LogWarning($"[QuestCatalog] Дублирующийся QuestId: '{quest.QuestId}'.");
                    continue;
                }

                _byId.Add(quest.QuestId, quest);
            }
        }

        private void EnsureCache()
        {
            if (_byId == null) RebuildCache();
        }

        private void OnValidate()
        {
            _byId = null;
        }
    }
}
