using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class QuestJournalEntryUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private Button button;

        private QuestDataSO _quest;
        private ActiveQuest _activeQuest;
        private QuestRecord _record;
        private QuestJournalUI _journalUI;
        private QuestJournalUI.JournalTab _tab;
        private Image _background;
        private Color _baseColor = Color.white;
        private bool _selected;

        public string QuestId => _quest != null ? _quest.QuestId : null;

        private void Awake()
        {
            _background = GetComponent<Image>();
            if (_background != null)
                _baseColor = _background.color;
        }

        public void Setup(ActiveQuest quest, QuestJournalUI journalUI)
        {
            SetupInternal(quest != null ? quest.Quest : null, quest, null, journalUI, QuestJournalUI.JournalTab.Active);
        }

        public void Setup(QuestRecord record, QuestJournalUI journalUI, QuestJournalUI.JournalTab tab)
        {
            SetupInternal(record != null ? record.Quest : null, null, record, journalUI, tab);
        }

        private void SetupInternal(QuestDataSO quest, ActiveQuest activeQuest, QuestRecord record,
            QuestJournalUI journalUI, QuestJournalUI.JournalTab tab)
        {
            _quest = quest;
            _activeQuest = activeQuest;
            _record = record;
            _journalUI = journalUI;
            _tab = tab;

            if (titleText != null)
            {
                titleText.text = quest != null ? quest.Title : "Квест";
                if (quest != null && activeQuest != null && activeQuest.IsReadyToTurnIn)
                    titleText.color = new Color(1f, 0.86f, 0.4f);
                else if (tab == QuestJournalUI.JournalTab.Completed)
                    titleText.color = new Color(0.65f, 0.9f, 0.65f);
                else if (tab == QuestJournalUI.JournalTab.Failed)
                    titleText.color = new Color(0.9f, 0.55f, 0.5f);
                else
                    titleText.color = Color.white;
            }

            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => _journalUI.ShowDetails(_quest, _activeQuest, _record, _tab));
            }

            SetSelected(_quest != null && _quest.QuestId == _journalUI.SelectedQuestId);
        }

        public void SetSelected(bool selected)
        {
            _selected = selected;
            if (_background == null) return;

            _background.color = selected
                ? new Color(0.55f, 0.42f, 0.18f, 0.9f)
                : _baseColor;
        }
    }
}
