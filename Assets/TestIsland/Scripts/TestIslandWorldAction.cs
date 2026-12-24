using System;
using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Универсальное взаимодействие с объектом мира TestIsland: условие/проверка характеристики,
    /// выдача предметов, установка флагов, отчёт квестам, телепорт и сообщение игроку.
    /// </summary>
    public sealed class TestIslandWorldAction : MonoBehaviour, IInteractable
    {
        [Header("Interaction")]
        [SerializeField] private string interactionText = "Осмотреть";
        [SerializeField] private string labelText = "";
        [SerializeField] private float labelHeight = 1.6f;
        [SerializeField] private bool once;
        [SerializeField] private bool disableColliderAfterUse = true;

        [Header("Conditions")]
        [SerializeField] private string requiredFlag = "";
        [SerializeField] private string forbiddenFlag = "";
        [SerializeField] private string requiredEquippedItemId = "";
        [SerializeField] private string blockedMessage = "";

        [Header("Stat Check")]
        [SerializeField] private string statName = "";
        [SerializeField] private int statThreshold;
        [SerializeField] private string failMessage = "";
        [SerializeField] private string skipCheckFlag = "";

        [Header("Success")]
        [SerializeField] private string successMessage = "";
        [SerializeField] private string longMessageTitle = "";
        [SerializeField] [TextArea(3, 12)] private string longMessageBody = "";
        [SerializeField] private string[] grantItemIds;
        [SerializeField] private int[] grantItemCounts;
        [SerializeField] private string[] setFlags;
        [SerializeField] private string[] clearFlags;
        [SerializeField] private string reportInteractId = "";
        [SerializeField] private string reportInteractTopicId = "";
        [SerializeField] private string reportEventId = "";
        [SerializeField] private Transform teleportTarget;

        private bool _used;
        private TestIslandNpcOverhead _overhead;

        public string GetInteractionText() => interactionText;

        private void Start()
        {
            if (!string.IsNullOrWhiteSpace(labelText))
            {
                _overhead = GetComponent<TestIslandNpcOverhead>();
                if (_overhead == null) _overhead = gameObject.AddComponent<TestIslandNpcOverhead>();
                _overhead.Offset = new Vector3(0f, labelHeight, 0f);
                _overhead.ShowPersistent(labelText);
            }
        }

        public void Interact(GameObject interactor)
        {
            if (once && _used) return;
            if (WorldNoteOverlay.IsOpen) return;

            QuestManager qm = QuestManager.Instance;
            if (!string.IsNullOrWhiteSpace(requiredFlag) && !HasFlag(qm, requiredFlag))
            {
                Toast(blockedMessage);
                return;
            }
            if (!string.IsNullOrWhiteSpace(forbiddenFlag) && HasFlag(qm, forbiddenFlag))
            {
                Toast(blockedMessage);
                return;
            }
            if (!string.IsNullOrWhiteSpace(requiredEquippedItemId) && !IsEquipped(interactor, requiredEquippedItemId))
            {
                Toast(blockedMessage);
                return;
            }

            if (!string.IsNullOrWhiteSpace(statName) && statThreshold > 0)
            {
                bool skip = !string.IsNullOrWhiteSpace(skipCheckFlag) && HasFlag(qm, skipCheckFlag);
                if (!skip)
                {
                    if (!Enum.TryParse(statName, true, out StatType stat))
                    {
                        Debug.LogWarning($"[TestIslandWorldAction] {name}: неизвестная характеристика '{statName}'.");
                    }
                    else
                    {
                        PlayerStats stats = interactor != null ? interactor.GetComponent<PlayerStats>() : null;
                        if (stats == null) stats = FindFirstObjectByType<PlayerStats>();
                        float value = stats != null ? stats.GetStat(stat) : 0f;
                        if (value < statThreshold)
                        {
                            Toast(failMessage);
                            return;
                        }
                    }
                }
            }

            _used = true;
            if (grantItemIds != null && grantItemIds.Length > 0)
                TestIslandAudioManager.PlayPickup(transform.position);
            else if (name.IndexOf("passage", StringComparison.OrdinalIgnoreCase) >= 0)
                TestIslandAudioManager.PlayBarrier(transform.position);
            else
                TestIslandAudioManager.PlayWorldInteract(transform.position);

            PlayerInventory inventory = interactor != null ? interactor.GetComponent<PlayerInventory>() : null;
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();

            if (grantItemIds != null && inventory != null)
            {
                for (int i = 0; i < grantItemIds.Length; i++)
                {
                    string itemId = grantItemIds[i];
                    if (string.IsNullOrWhiteSpace(itemId)) continue;
                    int amount = grantItemCounts != null && i < grantItemCounts.Length ? Mathf.Max(1, grantItemCounts[i]) : 1;
                    ItemDataSO item = DialogueAssetLookup.GetItem(itemId);
                    if (item == null)
                    {
                        Debug.LogWarning($"[TestIslandWorldAction] {name}: предмет '{itemId}' не найден в Resources/Items.");
                        continue;
                    }
                    inventory.AddItem(item, amount);
                }
            }

            if (setFlags != null && qm != null)
                foreach (string flag in setFlags)
                    if (!string.IsNullOrWhiteSpace(flag)) qm.SetFlag(flag);
            if (clearFlags != null && qm != null)
                foreach (string flag in clearFlags)
                    if (!string.IsNullOrWhiteSpace(flag)) qm.ClearFlag(flag);

            if (qm != null)
            {
                if (!string.IsNullOrWhiteSpace(reportInteractId))
                    qm.ReportInteract(reportInteractId, reportInteractTopicId ?? string.Empty);
                if (!string.IsNullOrWhiteSpace(reportEventId))
                    qm.ReportEvent(reportEventId);
            }

            if (teleportTarget != null)
                Teleport(interactor, teleportTarget);

            if (!string.IsNullOrWhiteSpace(longMessageBody))
                WorldNoteOverlay.Show(longMessageTitle, longMessageBody);
            else if (!string.IsNullOrWhiteSpace(successMessage))
                Toast(successMessage);

            if (once)
            {
                if (_overhead != null) _overhead.ClearPersistent();
                if (disableColliderAfterUse)
                {
                    if (TryGetComponent(out Collider col)) col.enabled = false;
                }
            }
        }

        private static bool HasFlag(QuestManager qm, string flag)
        {
            return qm != null && qm.GetFlag(flag);
        }

        private static bool IsEquipped(GameObject player, string itemId)
        {
            PlayerInventory inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
            if (inventory == null) return false;
            foreach (var slot in inventory.Slots)
            {
                if (slot == null || slot.Item == null) continue;
                if (slot.EquippedSlot == EquipmentType.None) continue;
                if (string.Equals(slot.Item.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void Teleport(GameObject interactor, Transform target)
        {
            GameObject playerGo = interactor != null && interactor.GetComponent<PlayerController>() != null
                ? interactor
                : GameObject.Find("Player");
            if (playerGo == null) return;

            Rigidbody rb = playerGo.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = target.position;
                rb.rotation = target.rotation;
            }
            playerGo.transform.SetPositionAndRotation(target.position, target.rotation);
        }

        private static void Toast(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            if (ModalManager.Instance != null)
                ModalManager.Instance.ShowToast(message, ToastKind.Info);
            else
                Debug.Log("[TestIsland] " + message);
        }
    }
}
