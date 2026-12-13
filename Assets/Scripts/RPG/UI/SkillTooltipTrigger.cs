using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.RPG
{
    public class SkillTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private SkillDefinitionSO _skill;
        private PlayerStats _stats;

        public void Setup(SkillDefinitionSO skill, PlayerStats stats)
        {
            _skill = skill;
            _stats = stats;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_skill == null || TooltipManager.Instance == null) return;
            TooltipManager.Instance.ShowSkillTooltip(_skill, _stats, eventData.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null)
                TooltipManager.Instance.HideTooltip();
        }
    }
}
