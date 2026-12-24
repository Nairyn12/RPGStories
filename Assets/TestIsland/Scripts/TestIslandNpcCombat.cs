using Game.RPG;
using UnityEngine;
using UnityEngine.AI;

namespace Game.TestIsland
{
    /// <summary>
    /// Связывает обычного NPC (SimpleNpcImitator + диалог) с боевой системой EnemyHealth/EnemyAI.
    /// По умолчанию NPC мирный; бой начинается, когда его атакуют, либо когда выставлен
    /// один из сюжетных флагов начала боя. После смерти выставляются сюжетные флаги,
    /// которые уже обрабатывают TestIslandGameplayBootstrap и квесты.
    /// </summary>
    public sealed class TestIslandNpcCombat : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        [Header("Identity")]
        [SerializeField] private string npcId = "gnida";
        [SerializeField] private string[] combatTriggerFlags = { "gnida_jacket_fight_started", "gnida_robe_attack", "gnida_caught_off_guard", "gnida_attack_started", "gnida_fight_started" };
        [SerializeField] private string deathFlagBeforeEnlightenment = "gnida_dead_before_enlightenment";
        [SerializeField] private string deathFlagAfterEnlightenment = "gnida_killed_after_enlightenment";
        [SerializeField] private string defeatFlag = "gnida_defeated";
        [SerializeField] private string deathEventId = "gnida_defeated";

        [Header("References")]
        [SerializeField] private EnemyHealth health;
        [SerializeField] private EnemyAI enemyAI;
        [SerializeField] private SimpleNpcImitator imitator;
        [SerializeField] private NPCInteractable interactable;
        [SerializeField] private TestIslandNpcDialogueGate dialogueGate;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Animator animator;

        [Header("Combat")]
        [SerializeField] private bool hostileOnStart;
        [SerializeField] private int hostileLayer = 7;

        private bool _combatActive;
        private bool _defeated;
        private bool _subscribed;
        private Vector3 _lastAnimPosition;

        public bool IsInCombat => _combatActive;
        public bool IsDefeated => _defeated;

        private void Awake()
        {
            ResolveRefs();
            if (enemyAI != null) enemyAI.enabled = false;
        }

        private void OnEnable()
        {
            ResolveRefs();
            if (health != null && !_subscribed)
            {
                health.OnHealthChanged += HandleHealthChanged;
                _subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (health != null && _subscribed)
            {
                health.OnHealthChanged -= HandleHealthChanged;
                _subscribed = false;
            }
        }

        private void Start()
        {
            if (enemyAI != null) enemyAI.enabled = false;

            if (hostileOnStart)
                BeginCombat();
            else if (HasCombatTriggerFlag())
                BeginCombat();
        }

        private void ResolveRefs()
        {
            if (health == null) health = GetComponent<EnemyHealth>();
            if (enemyAI == null) enemyAI = GetComponent<EnemyAI>();
            if (imitator == null) imitator = GetComponent<SimpleNpcImitator>();
            if (interactable == null) interactable = GetComponent<NPCInteractable>();
            if (dialogueGate == null) dialogueGate = GetComponent<TestIslandNpcDialogueGate>();
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponent<Animator>();
        }

        private void Update()
        {
            if (_defeated || health == null || health.IsDead) return;

            if (IsStoryDead())
                return;

            if (!_combatActive)
            {
                if (HasCombatTriggerFlag())
                    BeginCombat();
                return;
            }

            UpdateCombatAnimation();
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (_defeated) return;

            if (current <= 0f)
            {
                HandleDeath();
                return;
            }

            if (!_combatActive && current < max)
                BeginCombat();
        }

        private bool IsStoryDead()
        {
            QuestManager qm = QuestManager.Instance;
            if (qm == null) return false;
            return (!string.IsNullOrEmpty(deathFlagBeforeEnlightenment) && qm.GetFlag(deathFlagBeforeEnlightenment)) ||
                   (!string.IsNullOrEmpty(deathFlagAfterEnlightenment) && qm.GetFlag(deathFlagAfterEnlightenment));
        }

        private bool HasCombatTriggerFlag()
        {
            QuestManager qm = QuestManager.Instance;
            if (qm == null || combatTriggerFlags == null) return false;
            for (int i = 0; i < combatTriggerFlags.Length; i++)
            {
                string flag = combatTriggerFlags[i];
                if (!string.IsNullOrEmpty(flag) && qm.GetFlag(flag)) return true;
            }
            return false;
        }

        private void BeginCombat()
        {
            if (_combatActive || _defeated || health == null || health.IsDead) return;
            _combatActive = true;

            if (imitator != null) imitator.enabled = false;
            if (interactable != null) interactable.enabled = false;
            if (dialogueGate != null) dialogueGate.enabled = false;

            SetLayerRecursive(gameObject, hostileLayer);
            _lastAnimPosition = transform.position;

            if (agent != null)
            {
                if (!agent.enabled && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.5f, agent.areaMask))
                {
                    agent.enabled = true;
                    if (!agent.Warp(hit.position))
                        transform.position = hit.position;
                }
                if (agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.updateRotation = true;
                }
            }

            if (enemyAI != null)
            {
                enemyAI.enabled = true;
                enemyAI.ActivateAggro();
            }
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            if (root == null) return;
            root.layer = layer;
            foreach (Transform child in root.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private void UpdateCombatAnimation()
        {
            if (animator == null) return;

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            float movedSpeed = Vector3.Distance(transform.position, _lastAnimPosition) / dt;
            _lastAnimPosition = transform.position;

            float maxSpeed = agent != null ? Mathf.Max(0.1f, agent.speed) : 3.2f;
            animator.SetFloat(SpeedHash, Mathf.Clamp01(movedSpeed / maxSpeed), 0.08f, Time.deltaTime);
        }

        private void HandleDeath()
        {
            if (_defeated) return;
            _defeated = true;
            _combatActive = false;

            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            if (animator != null) animator.SetFloat(SpeedHash, 0f);

            QuestManager qm = QuestManager.Instance;
            if (qm == null) return;

            // Если Гнида уже перебралась в деревню после правды о знахаре — это «после прозрения»,
            // иначе смерть до прозрения (логика TestIslandGameplayBootstrap).
            bool afterEnlightenment = qm.GetFlag("healer_killed") && qm.GetFlag("gnida_in_village");
            string deathFlag = afterEnlightenment ? deathFlagAfterEnlightenment : deathFlagBeforeEnlightenment;
            if (!string.IsNullOrEmpty(deathFlag))
                qm.SetFlag(deathFlag);

            if (!string.IsNullOrEmpty(defeatFlag))
                qm.SetFlag(defeatFlag);
            if (!string.IsNullOrEmpty(deathEventId))
                qm.ReportEvent(deathEventId);
            if (!string.IsNullOrEmpty(npcId))
                qm.ReportKill(npcId);
        }
    }
}
