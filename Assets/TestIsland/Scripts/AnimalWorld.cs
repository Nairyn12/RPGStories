using System.Collections.Generic;
using Game.RPG;
using UnityEngine;
using UnityEngine.AI;

namespace Game.TestIsland
{
    public enum WolfRole
    {
        None,
        Attack,
        Herd,
        Circle
    }

    public struct WolfOrder
    {
        public bool hasTarget;
        public bool isPlayer;
        public AnimalWanderer animalTarget;
        public WolfRole role;
        public int slotIndex;
        public int slotCount;
        public float slotAngle;
        public float ringRadius;
        public float roleUntil;
    }

    public sealed class NpcState
    {
        public Transform Transform;
        public NavMeshAgent Agent;
        public KillableNpc Killable;
        public Vector3 Velocity;
        private Vector3 _lastPosition;

        public bool IsValid => Transform != null && Transform.gameObject.activeInHierarchy && (Killable == null || !Killable.IsDead);

        public void Init(Transform t)
        {
            Transform = t;
            Agent = t.GetComponent<NavMeshAgent>();
            Killable = t.GetComponentInParent<KillableNpc>();
            _lastPosition = t.position;
            Velocity = Vector3.zero;
        }

        public void UpdateState(float dt)
        {
            if (Transform == null) { Velocity = Vector3.zero; return; }
            Vector3 pos = Transform.position;
            if (Agent != null && Agent.enabled && Agent.isOnNavMesh)
            {
                Velocity = Agent.velocity;
                Velocity.y = 0f;
            }
            else if (dt > 0.0001f)
            {
                Vector3 delta = pos - _lastPosition;
                delta.y = 0f;
                Velocity = delta / dt;
                if (Velocity.sqrMagnitude > 100f) Velocity = Vector3.zero;
            }
            else
            {
                Velocity = Vector3.zero;
            }
            _lastPosition = pos;
        }
    }

    /// <summary>
    /// Central registry for animals and birds:
    /// - distance LOD: far animals are dormant, so NavMeshAgents do not consume CPU;
    /// - wolf pack coordination: distributed targets, quotas (hare 1, deer 2, boar 3),
    ///   player aggro with simultaneous attackers capped and circling waiters;
    /// - quick lookups of nearby animals, humanoid NPCs and player.
    /// </summary>
    [DefaultExecutionOrder(-250)]
    [DisallowMultipleComponent]
    public sealed class AnimalWorld : MonoBehaviour
    {
        [Header("Simulation LOD")]
        [SerializeField] private float simulationRadius = 90f;
        [SerializeField] private float birdSimulationRadius = 115f;
        [SerializeField] private float lodCheckInterval = 0.45f;
        [SerializeField] private float packThinkInterval = 0.5f;

        private static AnimalWorld _instance;

        private readonly List<AnimalWanderer> _agents = new List<AnimalWanderer>();
        private readonly List<BirdFlight> _birds = new List<BirdFlight>();
        private readonly List<NpcState> _npcs = new List<NpcState>();
        private readonly Dictionary<AnimalWanderer, WolfOrder> _wolfOrders = new Dictionary<AnimalWanderer, WolfOrder>();
        private readonly List<AnimalWanderer> _wolfList = new List<AnimalWanderer>();
        private readonly List<AnimalWanderer> _freeWolves = new List<AnimalWanderer>();
        private readonly List<AnimalWanderer> _preyList = new List<AnimalWanderer>();
        private readonly List<AnimalWanderer> _pruneKeys = new List<AnimalWanderer>();
        private NavMeshPath _packPath;

        private Transform _player;
        private Rigidbody _playerBody;
        private PlayerHealth _playerHealth;
        private bool _started;
        private float _nextLodCheck;
        private float _nextPackThink;
        private float _nextNpcRefresh;

        private AnimalWanderer _packTarget;
        private bool _packTargetIsPlayer;
        private float _packTargetExpire;
        private AnimalWanderer _defendBearTarget;
        private float _bearDefenseUntil;

        public static AnimalWorld Instance => _instance;

        public float SimulationRadius => simulationRadius;
        public float BirdSimulationRadius => birdSimulationRadius;
        public Transform PlayerTransform => _player;
        public Vector3 PlayerVelocity => _playerBody != null ? _playerBody.linearVelocity : Vector3.zero;
        public PlayerHealth PlayerHealth => _playerHealth;
        public bool PlayerAlive => _player != null && _playerHealth != null && !_playerHealth.IsDead;
        public IReadOnlyList<AnimalWanderer> Agents => _agents;
        public IReadOnlyList<NpcState> Npcs => _npcs;

        public AnimalWanderer WolfPackTargetAnimal => _packTargetIsPlayer ? null : _packTarget;
        public bool WolfPackTargetIsPlayer => _packTargetIsPlayer;

        public AnimalWanderer WolfBearDefenseTarget
        {
            get
            {
                if (_defendBearTarget == null) return null;
                if (_defendBearTarget.IsDead || Time.time > _bearDefenseUntil || !_defendBearTarget.IsSimulationActive)
                {
                    _defendBearTarget = null;
                    return null;
                }
                return _defendBearTarget;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            _packPath = new NavMeshPath();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Start()
        {
            _started = true;
            RefreshPlayer();
            RegisterSceneObjects();
            RefreshNpcs();
            ApplyLod();
            _nextLodCheck = Time.time + lodCheckInterval;
            _nextPackThink = Time.time + 0.1f;
            _nextNpcRefresh = Time.time + 2f;
        }

        private void RegisterSceneObjects()
        {
            foreach (var agent in FindObjectsByType<AnimalWanderer>(FindObjectsSortMode.None))
                AddAgent(agent);
            foreach (var bird in FindObjectsByType<BirdFlight>(FindObjectsSortMode.None))
                AddBird(bird);
        }

        public static AnimalWorld EnsureInstance()
        {
            if (_instance != null) return _instance;
            var existing = FindFirstObjectByType<AnimalWorld>();
            if (existing != null)
            {
                _instance = existing;
                return existing;
            }
            var go = new GameObject("AnimalWorldRuntime");
            return go.AddComponent<AnimalWorld>();
        }

        public static void Register(AnimalWanderer agent)
        {
            EnsureInstance().AddAgent(agent);
        }

        public static void Unregister(AnimalWanderer agent)
        {
            if (_instance != null) _instance.RemoveAgent(agent);
        }

        public static void RegisterBird(BirdFlight bird)
        {
            EnsureInstance().AddBird(bird);
        }

        public static void UnregisterBird(BirdFlight bird)
        {
            if (_instance != null) _instance._birds.Remove(bird);
        }

        private void AddAgent(AnimalWanderer agent)
        {
            if (agent == null || _agents.Contains(agent)) return;
            _agents.Add(agent);
            if (_started) RefreshPlayer();
        }

        private void RemoveAgent(AnimalWanderer agent)
        {
            if (agent == null) return;
            _agents.Remove(agent);
            _wolfOrders.Remove(agent);
            if (_packTarget == agent) ClearPackTarget();
        }

        private void AddBird(BirdFlight bird)
        {
            if (bird == null || _birds.Contains(bird)) return;
            _birds.Add(bird);
        }

        public void RefreshPlayer()
        {
            if (_player == null)
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc != null)
                    _player = pc.transform;
                else
                {
                    var playerGo = GameObject.Find("Player");
                    if (playerGo != null) _player = playerGo.transform;
                }
            }
            if (_playerHealth == null)
                _playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (_playerBody == null && _player != null)
                _playerBody = _player.GetComponent<Rigidbody>();
        }

        private void RefreshNpcs()
        {
            _npcs.Clear();
            var imitators = FindObjectsByType<SimpleNpcImitator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < imitators.Length; i++)
            {
                if (imitators[i] == null) continue;
                var state = new NpcState();
                state.Init(imitators[i].transform);
                _npcs.Add(state);
            }
            var killables = FindObjectsByType<KillableNpc>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < killables.Length; i++)
            {
                if (killables[i] == null) continue;
                Transform t = killables[i].transform;
                bool exists = false;
                for (int j = 0; j < _npcs.Count; j++)
                {
                    if (_npcs[j].Transform == t) { exists = true; break; }
                }
                if (exists) continue;
                var state = new NpcState();
                state.Init(t);
                _npcs.Add(state);
            }
        }

        private void UpdateNpcs(float dt)
        {
            for (int i = 0; i < _npcs.Count; i++)
                _npcs[i].UpdateState(dt);
        }

        public bool TryFindNearestNpc(Vector3 origin, float maxRange, out NpcState result)
        {
            result = null;
            float bestSq = maxRange * maxRange;
            for (int i = 0; i < _npcs.Count; i++)
            {
                NpcState npc = _npcs[i];
                if (npc == null || !npc.IsValid) continue;
                Vector3 delta = npc.Transform.position - origin;
                delta.y = 0f;
                float sq = delta.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    result = npc;
                }
            }
            return result != null;
        }

        public bool IsWithinSimulationRadius(Vector3 position)
        {
            if (_player == null) return true;
            Vector3 delta = position - _player.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= simulationRadius * simulationRadius;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt > 0f) UpdateNpcs(dt);
            if (Time.time >= _nextNpcRefresh)
            {
                RefreshNpcs();
                _nextNpcRefresh = Time.time + 2f;
            }

            if (Time.time >= _nextLodCheck)
            {
                RefreshPlayer();
                ApplyLod();
                _nextLodCheck = Time.time + lodCheckInterval;
            }

            if (Time.time >= _nextPackThink)
            {
                UpdateWolfPack();
                _nextPackThink = Time.time + packThinkInterval;
            }
        }

        private void ApplyLod()
        {
            if (_player == null) return;

            Vector3 playerPosition = _player.position;
            float landRadiusSq = simulationRadius * simulationRadius;
            for (int i = _agents.Count - 1; i >= 0; i--)
            {
                var agent = _agents[i];
                if (agent == null)
                {
                    _agents.RemoveAt(i);
                    continue;
                }
                if (agent.IsDead)
                {
                    agent.SetSimulationActive(false);
                    continue;
                }
                Vector3 delta = agent.transform.position - playerPosition;
                delta.y = 0f;
                agent.SetSimulationActive(delta.sqrMagnitude <= landRadiusSq);
            }

            float birdRadiusSq = birdSimulationRadius * birdSimulationRadius;
            for (int i = _birds.Count - 1; i >= 0; i--)
            {
                var bird = _birds[i];
                if (bird == null)
                {
                    _birds.RemoveAt(i);
                    continue;
                }
                Vector3 delta = bird.transform.position - playerPosition;
                delta.y = 0f;
                bird.SetSimulationActive(delta.sqrMagnitude <= birdRadiusSq);
            }
        }

        public AnimalWanderer FindNearest(AnimalSpecies wanted, Vector3 origin, float maxRange, int areaMask, AnimalWanderer exclude = null)
        {
            float bestSq = maxRange * maxRange;
            AnimalWanderer best = null;
            for (int i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                if (agent == null || agent == exclude || agent.IsDead || !agent.IsSimulationActive) continue;
                if (agent.Species != wanted || agent.AreaMask != areaMask) continue;
                Vector3 delta = agent.transform.position - origin;
                delta.y = 0f;
                float sq = delta.sqrMagnitude;
                if (sq >= bestSq) continue;
                bestSq = sq;
                best = agent;
            }
            return best;
        }

        public bool TryFindNearestTarget(Vector3 origin, float maxRange, int areaMask, AnimalWanderer exclude, out AnimalWanderer targetAnimal, out bool isPlayer)
        {
            targetAnimal = null;
            isPlayer = false;
            float bestSq = maxRange * maxRange;

            if (PlayerAlive)
            {
                Vector3 delta = _player.position - origin;
                delta.y = 0f;
                float sq = delta.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    isPlayer = true;
                }
            }

            for (int i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                if (agent == null || agent == exclude || agent.IsDead || !agent.IsSimulationActive) continue;
                if (agent.AreaMask != areaMask) continue;
                Vector3 delta = agent.transform.position - origin;
                delta.y = 0f;
                float sq = delta.sqrMagnitude;
                if (sq >= bestSq) continue;
                bestSq = sq;
                targetAnimal = agent;
                isPlayer = false;
            }

            return isPlayer || targetAnimal != null;
        }

        public static void NotifyDeath(AnimalWanderer agent)
        {
            if (_instance != null) _instance.OnAgentDied(agent);
        }

        private void OnAgentDied(AnimalWanderer agent)
        {
            if (agent == null) return;
            if (_packTarget == agent) ClearPackTarget();
            if (_defendBearTarget == agent) _defendBearTarget = null;
            _wolfOrders.Remove(agent);
            _agents.Remove(agent);
            agent.SetSimulationActive(false);
        }

        public static void NotifyBearAttackedWolf(AnimalWanderer bear)
        {
            if (bear == null) return;
            var world = EnsureInstance();
            world._defendBearTarget = bear;
            world._bearDefenseUntil = Time.time + 10f;
            world.ClearPackTarget();
        }

        public static void ProvokeWolfPack(GameObject source)
        {
            if (source == null) return;
            var world = EnsureInstance();
            world._defendBearTarget = null;
            world._bearDefenseUntil = 0f;

            if (world._player != null && (source == world._player.gameObject || source.transform.IsChildOf(world._player)))
            {
                world._packTarget = null;
                world._packTargetIsPlayer = true;
                world._packTargetExpire = Time.time + 12f;
                return;
            }

            var animal = source.GetComponentInParent<AnimalWanderer>();
            if (animal != null && animal.Species != AnimalSpecies.Wolf && animal.Species != AnimalSpecies.Bear && !animal.IsDead)
            {
                world._packTarget = animal;
                world._packTargetIsPlayer = false;
                world._packTargetExpire = Time.time + 12f;
            }
        }

        private void ClearPackTarget()
        {
            _packTarget = null;
            _packTargetIsPlayer = false;
            _packTargetExpire = 0f;
        }

        /// <summary>Возвращает персональный приказ волка (цель, роль и сектор загона/кружения).</summary>
        public bool TryGetWolfOrder(AnimalWanderer wolf, out WolfOrder order)
        {
            if (wolf != null && _wolfOrders.TryGetValue(wolf, out order) && order.hasTarget)
            {
                if (order.isPlayer)
                {
                    if (PlayerAlive) return true;
                }
                else if (order.animalTarget != null && !order.animalTarget.IsDead &&
                         order.animalTarget.IsSimulationActive && order.animalTarget.AreaMask == wolf.AreaMask)
                {
                    return true;
                }
                _wolfOrders.Remove(wolf);
            }
            order = default;
            return false;
        }

        // Совместимость со старым API (первый общий приказ стаи).
        public bool TryGetWolfPackTarget(int areaMask, out AnimalWanderer targetAnimal, out bool isPlayer)
        {
            targetAnimal = null;
            isPlayer = false;

            if (_defendBearTarget != null && !_defendBearTarget.IsDead &&
                Time.time <= _bearDefenseUntil && _defendBearTarget.IsSimulationActive &&
                _defendBearTarget.AreaMask == areaMask)
            {
                targetAnimal = _defendBearTarget;
                return true;
            }

            if (_packTargetIsPlayer)
            {
                if (!PlayerAlive || Time.time > _packTargetExpire) return false;
                if (!IsPlayerReachableInArea(_player.position, areaMask))
                {
                    ClearPackTarget();
                    return false;
                }
                isPlayer = true;
                return true;
            }

            if (_packTarget == null || _packTarget.IsDead || !_packTarget.IsSimulationActive ||
                _packTarget.AreaMask != areaMask || Time.time > _packTargetExpire)
            {
                ClearPackTarget();
                return false;
            }

            targetAnimal = _packTarget;
            return true;
        }

        private bool IsPlayerReachableInArea(Vector3 playerPosition, int areaMask)
        {
            if (!NavMesh.SamplePosition(playerPosition, out NavMeshHit hit, 3f, areaMask))
                return false;
            Vector3 delta = hit.position - playerPosition;
            delta.y = 0f;
            return delta.sqrMagnitude <= 9f;
        }

        private static int RequiredHunters(AnimalSpecies species)
        {
            switch (species)
            {
                case AnimalSpecies.Rabbit: return 1;
                case AnimalSpecies.Deer: return 2;
                case AnimalSpecies.Boar: return 3;
                case AnimalSpecies.Goat: return 2;
                default: return 1;
            }
        }

        private bool IsHuntablePrey(AnimalWanderer agent, int areaMask)
        {
            if (agent == null || agent.IsDead || !agent.IsSimulationActive) return false;
            if (agent.AreaMask != areaMask) return false;
            if (agent.Species == AnimalSpecies.Wolf || agent.Species == AnimalSpecies.Bear) return false;
            // Не заманиваем стаю к медведю, если волки не защищаются от него.
            if (FindNearest(AnimalSpecies.Bear, agent.transform.position, 10f, areaMask, null) != null) return false;
            return true;
        }

        private void UpdateWolfPack()
        {
            if (!PlayerAlive || _player == null)
            {
                _wolfOrders.Clear();
                ClearPackTarget();
                _defendBearTarget = null;
                return;
            }

            // Собираем активных волков одной зоны (лесная стая).
            _wolfList.Clear();
            AnimalWanderer leader = null;
            int areaMask = 0;
            Vector3 packCenter = Vector3.zero;
            for (int i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                if (agent == null || agent.IsDead || !agent.IsSimulationActive || agent.Species != AnimalSpecies.Wolf) continue;
                if (leader == null)
                {
                    leader = agent;
                    areaMask = agent.AreaMask;
                }
                if (agent.AreaMask != areaMask) continue;
                _wolfList.Add(agent);
                packCenter += agent.transform.position;
            }
            if (leader == null || _wolfList.Count == 0)
            {
                _wolfOrders.Clear();
                ClearPackTarget();
                return;
            }
            packCenter /= _wolfList.Count;

            // Убираем приказы умерших/усыплённых волков и волков из других зон.
            if (_wolfOrders.Count > 0)
            {
                _pruneKeys.Clear();
                foreach (var kv in _wolfOrders)
                {
                    var w = kv.Key;
                    if (w == null || !_wolfList.Contains(w) || w.IsDead || !w.IsSimulationActive)
                        _pruneKeys.Add(w);
                }
                for (int i = 0; i < _pruneKeys.Count; i++)
                    _wolfOrders.Remove(_pruneKeys[i]);
            }

            // Защита от медведя: все волки бросаются на него.
            if (_defendBearTarget != null)
            {
                if (_defendBearTarget.IsDead || Time.time > _bearDefenseUntil ||
                    !_defendBearTarget.IsSimulationActive || _defendBearTarget.AreaMask != areaMask)
                {
                    _defendBearTarget = null;
                }
                else
                {
                    Vector3 deltaBear = _defendBearTarget.transform.position - packCenter;
                    deltaBear.y = 0f;
                    if (deltaBear.sqrMagnitude <= 55f * 55f)
                    {
                        _packTarget = null;
                        _packTargetIsPlayer = false;
                        for (int i = 0; i < _wolfList.Count; i++)
                        {
                            _wolfOrders[_wolfList[i]] = new WolfOrder
                            {
                                hasTarget = true,
                                isPlayer = false,
                                animalTarget = _defendBearTarget,
                                role = WolfRole.Attack,
                                slotIndex = 0,
                                slotCount = 1,
                                ringRadius = 0f,
                                roleUntil = float.PositiveInfinity
                            };
                        }
                        return;
                    }
                    _defendBearTarget = null;
                }
            }

            // Проверяем глобальную спровоцированную цель (нападение на волка/стаю).
            if (_packTargetIsPlayer)
            {
                if (!PlayerAlive || Time.time > _packTargetExpire || !IsPlayerReachableInArea(_player.position, areaMask))
                {
                    ClearPackTarget();
                }
                else
                {
                    Vector3 deltaPlayer = _player.position - packCenter;
                    deltaPlayer.y = 0f;
                    if (deltaPlayer.sqrMagnitude > 55f * 55f) ClearPackTarget();
                    else _packTargetExpire = Time.time + 2f;
                }
            }
            else if (_packTarget != null)
            {
                Vector3 deltaTarget = _packTarget.transform.position - packCenter;
                deltaTarget.y = 0f;
                if (_packTarget.IsDead || !_packTarget.IsSimulationActive || _packTarget.AreaMask != areaMask ||
                    deltaTarget.sqrMagnitude > 55f * 55f || Time.time > _packTargetExpire)
                    ClearPackTarget();
                else
                    _packTargetExpire = Time.time + 2f;
            }

            // Если волков спровоцировал игрок — агрятся все.
            if (_packTargetIsPlayer)
            {
                AssignPlayerOrders(packCenter, true);
                return;
            }

            ValidateWolfOrders(packCenter, areaMask);

            bool hasPlayerOrders = false;
            for (int i = 0; i < _wolfList.Count; i++)
            {
                if (_wolfOrders.TryGetValue(_wolfList[i], out WolfOrder o) && o.hasTarget && o.isPlayer)
                {
                    hasPlayerOrders = true;
                    break;
                }
            }

            // Игрок рядом со стаей или со свободным волком — свободные волки агрятся на него.
            bool playerAggro = hasPlayerOrders;
            if (!playerAggro && IsPlayerReachableInArea(_player.position, areaMask))
            {
                Vector3 deltaPlayer = _player.position - packCenter;
                deltaPlayer.y = 0f;
                if (deltaPlayer.sqrMagnitude <= 24f * 24f)
                {
                    playerAggro = true;
                }
                else
                {
                    for (int i = 0; i < _wolfList.Count; i++)
                    {
                        AnimalWanderer w = _wolfList[i];
                        Vector3 dw = _player.position - w.transform.position;
                        dw.y = 0f;
                        if (dw.sqrMagnitude <= 14f * 14f)
                        {
                            playerAggro = true;
                            break;
                        }
                    }
                }
            }

            if (playerAggro)
            {
                bool anyOrders = AssignPlayerOrders(packCenter, true);
                if (anyOrders) return;
            }

            AllocateHunting(areaMask, packCenter, _packTarget);
        }

        private void ValidateWolfOrders(Vector3 packCenter, int areaMask)
        {
            if (_wolfOrders.Count == 0) return;
            _pruneKeys.Clear();
            foreach (var kv in _wolfOrders)
            {
                AnimalWanderer wolf = kv.Key;
                WolfOrder order = kv.Value;
                bool invalid = wolf == null || wolf.IsDead || !wolf.IsSimulationActive || wolf.AreaMask != areaMask;
                if (!invalid)
                {
                    if (!order.hasTarget) invalid = true;
                    else if (order.isPlayer)
                    {
                        if (!PlayerAlive || !IsPlayerReachableInArea(_player.position, areaMask))
                        {
                            invalid = true;
                        }
                        else
                        {
                            Vector3 d = _player.position - packCenter;
                            d.y = 0f;
                            if (d.sqrMagnitude > 55f * 55f) invalid = true;
                        }
                    }
                    else
                    {
                        AnimalWanderer t = order.animalTarget;
                        if (t == null || t.IsDead || !t.IsSimulationActive || t.AreaMask != areaMask)
                            invalid = true;
                        else if (t.Species == AnimalSpecies.Bear && _defendBearTarget != t)
                            invalid = true;
                    }
                }
                if (invalid) _pruneKeys.Add(kv.Key);
            }
            for (int i = 0; i < _pruneKeys.Count; i++)
                _wolfOrders.Remove(_pruneKeys[i]);
        }

        private static float FlatDistanceSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        /// <summary>
        /// Назначает роли вокруг игрока: одновременно атакуют 2–3 волка (в зависимости от размера стаи),
        /// остальные кружат по кольцу и ждут своей очереди. Атакующие периодически меняются с ожидающими.
        /// </summary>
        private bool AssignPlayerOrders(Vector3 packCenter, bool forceAll)
        {
            if (forceAll)
            {
                _pruneKeys.Clear();
                foreach (var kv in _wolfOrders)
                {
                    if (kv.Key != null && !kv.Value.isPlayer)
                        _pruneKeys.Add(kv.Key);
                }
                for (int i = 0; i < _pruneKeys.Count; i++) _wolfOrders.Remove(_pruneKeys[i]);
            }

            var candidates = new List<AnimalWanderer>();
            for (int i = 0; i < _wolfList.Count; i++)
            {
                AnimalWanderer w = _wolfList[i];
                if (_wolfOrders.TryGetValue(w, out WolfOrder o) && o.hasTarget && o.isPlayer)
                    candidates.Add(w);
                else if (!_wolfOrders.ContainsKey(w))
                    candidates.Add(w);
            }
            if (candidates.Count == 0) return false;

            int maxAttackers = candidates.Count >= 5 ? 3 : (candidates.Count >= 3 ? 2 : candidates.Count);
            maxAttackers = Mathf.Clamp(maxAttackers, 1, candidates.Count);

            var attackers = new List<AnimalWanderer>();
            var waitingPreferred = new List<AnimalWanderer>();
            var waitingExpired = new List<AnimalWanderer>();
            float now = Time.time;

            for (int i = 0; i < candidates.Count; i++)
            {
                AnimalWanderer w = candidates[i];
                if (_wolfOrders.TryGetValue(w, out WolfOrder o) && o.hasTarget && o.isPlayer && o.role == WolfRole.Attack)
                {
                    if (now < o.roleUntil) attackers.Add(w);
                    else waitingExpired.Add(w);
                }
                else
                {
                    waitingPreferred.Add(w);
                }
            }

            // Если атакующих больше лимита — самых дальних отправляем в ожидание.
            attackers.Sort((a, b) => FlatDistanceSq(a.transform.position, _player.position)
                .CompareTo(FlatDistanceSq(b.transform.position, _player.position)));
            while (attackers.Count > maxAttackers)
            {
                AnimalWanderer w = attackers[attackers.Count - 1];
                attackers.RemoveAt(attackers.Count - 1);
                waitingExpired.Add(w);
            }

            waitingPreferred.Sort((a, b) => FlatDistanceSq(a.transform.position, _player.position)
                .CompareTo(FlatDistanceSq(b.transform.position, _player.position)));
            int promoteIndex = 0;
            while (attackers.Count < maxAttackers && (promoteIndex < waitingPreferred.Count || waitingExpired.Count > 0))
            {
                AnimalWanderer w;
                if (promoteIndex < waitingPreferred.Count)
                {
                    w = waitingPreferred[promoteIndex];
                    waitingPreferred.RemoveAt(promoteIndex);
                }
                else
                {
                    w = waitingExpired[0];
                    waitingExpired.RemoveAt(0);
                }
                attackers.Add(w);
            }

            float newRoleUntil = now + Random.Range(4.5f, 6.8f);
            for (int i = 0; i < attackers.Count; i++)
            {
                AnimalWanderer w = attackers[i];
                _wolfOrders.TryGetValue(w, out WolfOrder existing);
                bool wasAttacker = existing.hasTarget && existing.isPlayer && existing.role == WolfRole.Attack;
                WolfOrder order = existing;
                order.hasTarget = true;
                order.isPlayer = true;
                order.animalTarget = null;
                order.role = WolfRole.Attack;
                order.slotIndex = 0;
                order.slotCount = 1;
                order.ringRadius = 0f;
                order.slotAngle = 0f;
                order.roleUntil = wasAttacker ? existing.roleUntil : newRoleUntil;
                _wolfOrders[w] = order;
            }

            var waiters = new List<AnimalWanderer>(waitingPreferred.Count + waitingExpired.Count);
            waiters.AddRange(waitingPreferred);
            waiters.AddRange(waitingExpired);
            int circleCount = waiters.Count;
            for (int i = 0; i < waiters.Count; i++)
            {
                AnimalWanderer w = waiters[i];
                _wolfOrders.TryGetValue(w, out WolfOrder order);
                order.hasTarget = true;
                order.isPlayer = true;
                order.animalTarget = null;
                order.role = WolfRole.Circle;
                order.slotIndex = i;
                order.slotCount = Mathf.Max(1, circleCount);
                order.ringRadius = 6.0f + (i % 2) * 1.6f;
                order.slotAngle = i * (360f / Mathf.Max(1, circleCount));
                order.roleUntil = 0f;
                _wolfOrders[w] = order;
            }
            return true;
        }

        private void AllocateHunting(int areaMask, Vector3 packCenter, AnimalWanderer forcedAnimal)
        {
            var groups = new Dictionary<AnimalWanderer, List<AnimalWanderer>>();
            if (_wolfOrders.Count > 0)
            {
                foreach (var kv in _wolfOrders)
                {
                    WolfOrder order = kv.Value;
                    if (!order.hasTarget || order.isPlayer || order.animalTarget == null) continue;
                    if (!groups.TryGetValue(order.animalTarget, out List<AnimalWanderer> list))
                    {
                        list = new List<AnimalWanderer>();
                        groups[order.animalTarget] = list;
                    }
                    list.Add(kv.Key);
                }
            }

            // Лишние волки сверх квоты (заяц 1, олень 2, кабан 3) освобождаются.
            if (groups.Count > 0)
            {
                _pruneKeys.Clear();
                foreach (var kv in groups)
                {
                    int required = RequiredHunters(kv.Key.Species);
                    if (kv.Value.Count <= required) continue;
                    for (int i = required; i < kv.Value.Count; i++)
                    {
                        _wolfOrders.Remove(kv.Value[i]);
                        _pruneKeys.Add(kv.Value[i]);
                    }
                    kv.Value.RemoveRange(required, kv.Value.Count - required);
                }
            }

            // Свободные волки.
            _freeWolves.Clear();
            for (int i = 0; i < _wolfList.Count; i++)
            {
                if (!_wolfOrders.ContainsKey(_wolfList[i]))
                    _freeWolves.Add(_wolfList[i]);
            }

            // Приоритетная спровоцированная цель (волка атаковали).
            if (forcedAnimal != null && IsHuntablePrey(forcedAnimal, areaMask))
            {
                int required = RequiredHunters(forcedAnimal.Species);
                if (!groups.TryGetValue(forcedAnimal, out List<AnimalWanderer> group))
                {
                    group = new List<AnimalWanderer>();
                    groups[forcedAnimal] = group;
                }
                if (group.Count < required)
                    FillGroup(forcedAnimal, required, group, packCenter, true);
            }
            else if (forcedAnimal != null)
            {
                _packTarget = null;
            }

            // Доукомплектовываем уже начатые группы.
            if (groups.Count > 0)
            {
                var existingKeys = new List<AnimalWanderer>(groups.Keys);
                for (int i = 0; i < existingKeys.Count; i++)
                {
                    AnimalWanderer prey = existingKeys[i];
                    if (prey == forcedAnimal) continue;
                    if (!IsHuntablePrey(prey, areaMask)) continue;
                    List<AnimalWanderer> group = groups[prey];
                    int required = RequiredHunters(prey.Species);
                    if (group.Count == 0 || group.Count >= required) continue;
                    FillGroup(prey, required, group, packCenter, false);
                }
            }

            // Новые цели: на каждую набираем полную группу (заяц 1, олень 2, кабан 3).
            if (_freeWolves.Count > 0)
            {
                _preyList.Clear();
                for (int i = 0; i < _agents.Count; i++)
                {
                    AnimalWanderer a = _agents[i];
                    if (a == null || a.IsDead || !a.IsSimulationActive) continue;
                    if (a.AreaMask != areaMask) continue;
                    if (a.Species == AnimalSpecies.Wolf || a.Species == AnimalSpecies.Bear) continue;
                    if (!IsHuntablePrey(a, areaMask)) continue;
                    if (groups.TryGetValue(a, out List<AnimalWanderer> existing) && existing.Count >= RequiredHunters(a.Species))
                        continue;
                    _preyList.Add(a);
                }

                var jobs = new List<AnimalWanderer>();
                for (int i = 0; i < _preyList.Count; i++)
                {
                    AnimalWanderer prey = _preyList[i];
                    if (groups.ContainsKey(prey)) continue;
                    int required = RequiredHunters(prey.Species);
                    int available = 0;
                    for (int f = 0; f < _freeWolves.Count; f++)
                    {
                        AnimalWanderer w = _freeWolves[f];
                        Vector3 d = prey.transform.position - w.transform.position;
                        d.y = 0f;
                        if (d.sqrMagnitude <= 34f * 34f) available++;
                    }
                    if (available >= required) jobs.Add(prey);
                }

                // Ближайшая к свободным волкам добыча получает группу первой; дальше — другие цели.
                jobs.Sort((a, b) =>
                {
                    float da = NearestFreeDistanceSq(a != null ? a.transform.position : packCenter);
                    float db = NearestFreeDistanceSq(b != null ? b.transform.position : packCenter);
                    return da.CompareTo(db);
                });

                for (int i = 0; i < jobs.Count; i++)
                {
                    AnimalWanderer prey = jobs[i];
                    if (prey == null || groups.ContainsKey(prey)) continue;
                    int required = RequiredHunters(prey.Species);
                    var chosen = new List<AnimalWanderer>();
                    var eligible = new List<AnimalWanderer>();
                    for (int f = 0; f < _freeWolves.Count; f++)
                    {
                        AnimalWanderer w = _freeWolves[f];
                        Vector3 d = prey.transform.position - w.transform.position;
                        d.y = 0f;
                        if (d.sqrMagnitude <= 34f * 34f) eligible.Add(w);
                    }
                    if (eligible.Count < required) continue;
                    eligible.Sort((a, b) => FlatDistanceSq(a.transform.position, prey.transform.position)
                        .CompareTo(FlatDistanceSq(b.transform.position, prey.transform.position)));
                    for (int k = 0; k < required; k++) chosen.Add(eligible[k]);
                    if (!CanReachPrey(chosen, prey, areaMask)) continue;

                    var group = new List<AnimalWanderer>();
                    for (int k = 0; k < chosen.Count; k++)
                    {
                        AnimalWanderer w = chosen[k];
                        _freeWolves.Remove(w);
                        group.Add(w);
                        _wolfOrders[w] = new WolfOrder
                        {
                            hasTarget = true,
                            isPlayer = false,
                            animalTarget = prey,
                            role = required > 1 ? WolfRole.Herd : WolfRole.Attack,
                            slotIndex = k,
                            slotCount = required,
                            ringRadius = required > 1 ? 4.5f : 0f,
                            roleUntil = float.PositiveInfinity
                        };
                    }
                    groups[prey] = group;
                    ApplyGroupSlots(prey, group, packCenter);
                }
            }

            // Для уже существующих групп обновляем распределение секторов, только если группа менялась.
            if (groups.Count > 0)
            {
                foreach (var kv in groups)
                {
                    AnimalWanderer prey = kv.Key;
                    List<AnimalWanderer> group = kv.Value;
                    if (prey == null || group.Count == 0) continue;
                    if (group.Count != RequiredHunters(prey.Species)) continue;
                }
            }
        }

        private float NearestFreeDistanceSq(Vector3 position)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _freeWolves.Count; i++)
            {
                if (_freeWolves[i] == null) continue;
                float d = FlatDistanceSq(_freeWolves[i].transform.position, position);
                if (d < best) best = d;
            }
            return best;
        }

        private bool CanReachPrey(List<AnimalWanderer> wolves, AnimalWanderer prey, int areaMask)
        {
            Vector3 targetPos = prey.transform.position;
            for (int i = 0; i < wolves.Count; i++)
            {
                if (wolves[i] == null) return false;
                if (!NavMesh.CalculatePath(wolves[i].transform.position, targetPos, areaMask, _packPath) ||
                    _packPath.status != NavMeshPathStatus.PathComplete)
                    return false;
            }
            return true;
        }

        private void FillGroup(AnimalWanderer prey, int required, List<AnimalWanderer> group, Vector3 packCenter, bool allowSteal)
        {
            int needed = required - group.Count;
            if (needed <= 0) return;

            var eligible = new List<AnimalWanderer>();
            for (int f = 0; f < _freeWolves.Count; f++)
            {
                AnimalWanderer w = _freeWolves[f];
                Vector3 d = prey.transform.position - w.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude <= 42f * 42f) eligible.Add(w);
            }
            eligible.Sort((a, b) => FlatDistanceSq(a.transform.position, prey.transform.position)
                .CompareTo(FlatDistanceSq(b.transform.position, prey.transform.position)));

            var chosen = new List<AnimalWanderer>();
            for (int i = 0; i < eligible.Count && chosen.Count < needed; i++)
                chosen.Add(eligible[i]);

            if (chosen.Count < needed && allowSteal)
            {
                // Забираем ближайших волков из других групп, чтобы отбить спровоцированную цель.
                var steal = new List<AnimalWanderer>();
                foreach (var kv in _wolfOrders)
                {
                    if (kv.Key == null || kv.Value.isPlayer || kv.Value.animalTarget == prey) continue;
                    steal.Add(kv.Key);
                }
                steal.Sort((a, b) => FlatDistanceSq(a.transform.position, prey.transform.position)
                    .CompareTo(FlatDistanceSq(b.transform.position, prey.transform.position)));
                for (int i = 0; i < steal.Count && chosen.Count < needed; i++)
                {
                    AnimalWanderer w = steal[i];
                    if (w == null) continue;
                    if (chosen.Contains(w)) continue;
                    AnimalWanderer oldPrey = _wolfOrders[w].animalTarget;
                    chosen.Add(w);
                    if (oldPrey != null && oldPrey != prey)
                    {
                        // Убираем волка из старой группы —ValidateWolfOrders/AllocateHunting
                        // подчистят её на следующем тике; здесь важно не оставить дубль.
                    }
                }
            }

            for (int i = 0; i < chosen.Count; i++)
            {
                AnimalWanderer w = chosen[i];
                _freeWolves.Remove(w);
                _wolfOrders[w] = new WolfOrder
                {
                    hasTarget = true,
                    isPlayer = false,
                    animalTarget = prey,
                    role = required > 1 ? WolfRole.Herd : WolfRole.Attack,
                    slotIndex = group.Count,
                    slotCount = required,
                    ringRadius = required > 1 ? 4.5f : 0f,
                    roleUntil = float.PositiveInfinity
                };
                group.Add(w);
            }

            if (chosen.Count > 0)
                ApplyGroupSlots(prey, group, packCenter);
        }

        /// <summary>
        /// Раскладывает wolves по секторам вокруг добычи: двое на оленя с разных сторон,
        /// трое на кабана — треугольником, чтобы загонять, а не бежать друг за другом.
        /// </summary>
        private void ApplyGroupSlots(AnimalWanderer prey, List<AnimalWanderer> group, Vector3 packCenter)
        {
            if (prey == null || group == null || group.Count == 0) return;
            Vector3 preyPos = prey.transform.position;
            Vector3 fromPack = packCenter - preyPos;
            fromPack.y = 0f;
            float baseAngle = fromPack.sqrMagnitude > 0.04f
                ? Mathf.Atan2(fromPack.x, fromPack.z) * Mathf.Rad2Deg
                : 0f;
            int count = group.Count;
            for (int i = 0; i < count; i++)
            {
                AnimalWanderer w = group[i];
                if (w == null) continue;
                if (!_wolfOrders.TryGetValue(w, out WolfOrder order)) continue;
                order.slotIndex = i;
                order.slotCount = count;
                order.slotAngle = baseAngle + i * (360f / count);
                order.role = count > 1 ? WolfRole.Herd : WolfRole.Attack;
                order.ringRadius = count > 1 ? 4.5f : 0f;
                _wolfOrders[w] = order;
            }
        }
    }
}
