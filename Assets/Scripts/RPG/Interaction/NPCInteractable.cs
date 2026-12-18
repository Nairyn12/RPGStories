using UnityEngine;

namespace Game.RPG
{
    public interface IDialogueParticipant
    {
        void SetDialogueTarget(Transform target);
    }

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
            var runner = DialogueRunner.Instance;
            if (runner == null || DialogueRunner.IsDialogueActive)
                return;

            if (inkDialogue != null)
                runner.StartInkDialogue(inkDialogue, interactor, faction);
            else if (dialogue != null)
                runner.StartDialogue(dialogue, interactor, faction);
            else
                return;

            if (interactor != null)
                runner.SetParticipant(GetComponent<IDialogueParticipant>(), interactor.transform);
        }
    }
}