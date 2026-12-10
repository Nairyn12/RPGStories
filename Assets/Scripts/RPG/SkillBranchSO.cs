using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Branch_", menuName = "RPG/Skill Branch")]
    public class SkillBranchSO : ScriptableObject
    {
        [Header("Identity")]
        public string Id; // Например, acrobatics
        public string DisplayName; // Акробатика
        [TextArea] public string Description;
        public Sprite Icon;

        [Header("Hierarchy")]
        [Tooltip("К какой ХАРАКТЕРИСТИКЕ относится эта ветка")]
        public StatType AttributeType; // Сюда мы будем класть StatType.Agility, StatType.Combat и т.д.

        [Header("Content")]
        public List<SkillDefinitionSO> Skills = new();
    }
}