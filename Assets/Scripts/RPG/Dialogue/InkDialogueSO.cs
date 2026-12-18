using Ink.UnityIntegration;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>Диалог, написанный на Ink и скомпилированный в InkFile.</summary>
    [CreateAssetMenu(fileName = "InkDialogue_", menuName = "RPG/Dialogue/Ink Dialogue")]
    public class InkDialogueSO : ScriptableObject
    {
        [Tooltip("Стабильный ID диалога для сохранения состояния")]
        public string DialogueId;
        [Tooltip("Стабильный ID NPC для квестовых целей TalkToNPC")]
        public string NpcId;
        public string NpcName;
        public InkFile StoryFile;
        public string StartKnot = "start";
    }
}
