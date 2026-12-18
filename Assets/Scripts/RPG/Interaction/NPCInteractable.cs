using UnityEngine;

namespace Game.RPG
{
    public class NPCInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private DialogueSO dialogue;
        [SerializeField] private InkDialogueSO inkDialogue;
        [SerializeField] private FactionDataSO faction; // <-- НОВОЕ

        public string GetInteractionText()
        {
            if (inkDialogue != null)
                return $"Говорить · {inkDialogue.NpcName}";

            string npcName = dialogue != null ? dialogue.NpcName : gameObject.name;
            return $"Говорить · {npcName}";
        }

        public void Interact(GameObject interactor)
        {
            if (inkDialogue != null)
            {
                DialogueRunner.Instance.StartInkDialogue(inkDialogue, interactor, faction);
                return;
            }

            if (dialogue == null) return;

            // Передаем фракцию в Runner
            DialogueRunner.Instance.StartDialogue(dialogue, interactor, faction);
        }
    }
}