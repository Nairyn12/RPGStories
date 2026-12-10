using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Skill_", menuName = "RPG/Skill Definition")]
    public class SkillDefinitionSO : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("”никальный ID дл€ сохранений (например, nimbleness, sword_mastery)")]
        public string SkillId;
        public string DisplayName;
        [TextArea] public string Description;
        public Sprite Icon;

        [Header("Hierarchy")]
        [Tooltip("¬етка (категори€), к которой относитс€ этот навык")]
        public SkillBranchSO Branch;

        [Header("Progression")]
        [Range(1, 10)] public int MaxValue = 5;
        [Tooltip("—тоимость повышени€ на каждом уровне (0->1, 1->2 и т.д.)")]
        public int[] CostPerLevel = { 1, 1, 2, 2, 3 };

        [Header("Teacher Requirement")]
        [Tooltip("≈сли включено, навык нельз€ качать в меню, только через учител€")]
        public bool RequiresTeacher = false;

        public int GetCostForNextPoint(int currentLevel)
        {
            if (currentLevel < 0 || currentLevel >= CostPerLevel.Length) return 999;
            return CostPerLevel[currentLevel];
        }
    }
}