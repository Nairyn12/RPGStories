using UnityEngine;

namespace Game.RPG
{
    public interface IDialogueParticipant
    {
        void SetDialogueTarget(Transform target);
    }

    /// <summary>Необязательный шлюз перед запуском диалога (состояние NPC, облик игрока и т.п.).</summary>
    public interface IDialogueGate
    {
        bool CanInteract(GameObject interactor);
        void OnInteractionBlocked(GameObject interactor);
    }

    public class NPCInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private DialogueSO dialogue;
        [SerializeField] private InkDialogueSO inkDialogue;
        [SerializeField] private FactionDataSO faction;

        public InkDialogueSO InkDialogue => inkDialogue;

        public string GetInteractionText()
        {
            if (inkDialogue != null)
                return $"Поговорить с {inkDialogue.NpcName}";

            string npcName = dialogue != null ? dialogue.NpcName : gameObject.name;
            return $"Поговорить с {npcName}";
        }

        public void Interact(GameObject interactor)
        {
            var runner = DialogueRunner.Instance;
            if (runner == null || DialogueRunner.IsDialogueActive)
                return;

            GameObject player = ResolvePlayerObject(interactor);
            var gate = GetComponent<IDialogueGate>();
            if (gate != null && !gate.CanInteract(player))
            {
                gate.OnInteractionBlocked(player);
                return;
            }

            if (inkDialogue != null)
                runner.StartInkDialogue(inkDialogue, player, faction);
            else if (dialogue != null)
                runner.StartDialogue(dialogue, player, faction);
            else
                return;

            if (player != null)
                runner.SetParticipant(GetComponent<IDialogueParticipant>(), player.transform);
        }

        /// <summary>PlayerInteractor может жить на системном объекте Manager, поэтому ищем настоящий Player.</summary>
        private static GameObject ResolvePlayerObject(GameObject interactor)
        {
            if (interactor != null && interactor.GetComponent<PlayerController>() != null)
                return interactor;
            PlayerController controller = FindFirstObjectByType<PlayerController>();
            return controller != null ? controller.gameObject : interactor;
        }
    }
}
