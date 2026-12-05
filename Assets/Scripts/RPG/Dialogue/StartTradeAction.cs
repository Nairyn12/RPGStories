using UnityEngine;

namespace Game.RPG
{
    [CreateAssetMenu(fileName = "Action_StartTrade_", menuName = "RPG/Dialogue/Action - Start Trade")]
    public class StartTradeAction : DialogueAction
    {
        public override void Execute(GameObject player)
        {
            if (player == null || TradeUI.Instance == null) return;

            MerchantInfo nearest = null;
            float bestDist = float.MaxValue;
            var allMerchants = FindObjectsByType<MerchantInfo>(FindObjectsSortMode.None);

            foreach (var m in allMerchants)
            {
                float dist = Vector3.Distance(player.transform.position, m.transform.position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    nearest = m;
                }
            }

            if (nearest != null)
            {
                if (DialogueRunner.Instance != null) DialogueRunner.Instance.EndDialogue();
                TradeUI.Instance.OpenTrade(nearest);
            }
            else
            {
                Debug.LogError("[Trade] Не найден MerchantInfo рядом с игроком!");
            }
        }
    }
}