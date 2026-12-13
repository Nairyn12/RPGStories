using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class QuestJournalEntryUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private Button button;

        private ActiveQuest _quest;
        private QuestJournalUI _journalUI;
        private Image _background;
        private Color _baseColor = Color.white;
        private bool _selected;

        public string QuestId => _quest?.Quest != null ? _quest.Quest.QuestId : null;

        private void Awake()
        {
            _background = GetComponent<Image>();
            if (_background != null)
                _baseColor = _background.color;
        }

        public void Setup(ActiveQuest quest, QuestJournalUI journalUI)
        {
            _quest = quest;
            _journalUI = journalUI;

            if (titleText != null)
            {
                titleText.text = quest != null && quest.Quest != null ? quest.Quest.Title : "Квест";
                titleText.color = quest != null && quest.IsReadyToTurnIn ? Color.yellow : Color.white;
            }

            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => _journalUI.ShowDetails(_quest));
            }

            SetSelected(_selected);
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
