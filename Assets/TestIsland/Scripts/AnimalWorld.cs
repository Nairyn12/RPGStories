using System.Collections.Generic;
using Game.RPG;
using UnityEngine;
using UnityEngine.AI;

namespace Game.TestIsland
{
    /// <summary>
    /// Central registry for animals and birds:
    /// - distance LOD: far animals are dormant, so NavMeshAgents do not consume CPU;
    /// - wolf pack target selection / bear defense coordination;
    /// - quick lookups of nearby animals and player.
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
        private NavMeshPath _packPath;

        private Transform _player;
        private PlayerHealth _playerHealth;
        private bool _started;
        private float _nextLodCheck;
        private float _nextPackThink;

        private AnimalWanderer _packTarget;
        private bool _packTargetIsPlayer;
        private float _packTargetExpire;
        private AnimalWanderer _defendBearTarget;
        private float _bearDefenseUntil;

        public static AnimalWorld Instance => _instance;

        public float SimulationRadius => simulationRadius;
        public float BirdSimulationRadius => birdSimulationRadius;
        public Transform PlayerTransform => _player;
        public PlayerHealth PlayerHealth => _playerHealth;
        public bool PlayerAlive => _player != null && _playerHealth != null && !_playerHealth.IsDead;
        public IReadOnlyList<AnimalWanderer> Agents => _agents;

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
            ApplyLod();
            _nextLodCheck = Time.time + lodCheckInterval;
            _nextPackThink = Time.time + 0.1f;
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

        private void UpdateWolfPack()
        {
            if (!PlayerAlive || _player == null)
            {
                ClearPackTarget();
                _defendBearTarget = null;
                return;
            }

            // Collect active living wolves (all share the same forest area mask).
            AnimalWanderer leader = null;
            int wolfCount = 0;
            Vector3 packCenter = Vector3.zero;
            int areaMask = 0;
            for (int i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                if (agent == null || agent.IsDead || !agent.IsSimulationActive) continue;
                if (agent.Species != AnimalSpecies.Wolf) continue;
                if (leader == null)
                {
                    leader = agent;
                    areaMask = agent.AreaMask;
                }
                if (agent.AreaMask != areaMask) continue;
                packCenter += agent.transform.position;
                wolfCount++;
            }
            if (leader == null || wolfCount == 0)
            {
                ClearPackTarget();
                return;
            }
            packCenter /= wolfCount;

            if (_defendBearTarget != null)
            {
                if (_defendBearTarget.IsDead || Time.time > _bearDefenseUntil || !_defendBearTarget.IsSimulationActive ||
                    _defendBearTarget.AreaMask != areaMask)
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
                        return;
                    }
                    _defendBearTarget = null;
                }
            }

            // Validate existing prey target; keep it while it stays valid and reachable.
            if (_packTargetIsPlayer)
            {
                if (!PlayerAlive || !IsPlayerReachableInArea(_player.position, areaMask))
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
                    deltaTarget.sqrMagnitude > 55f * 55f)
                    ClearPackTarget();
                else
                    _packTargetExpire = Time.time + 2f;
            }

            if (_packTarget != null || _packTargetIsPlayer) return;

            // Pick a new target: any non-wolf animal in the same forest area or the player if reachable.
            AnimalWanderer bestAnimal = null;
            bool bestIsPlayer = false;
            float bestScore = float.MaxValue;
            const float huntRange = 30f;

            for (int i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                if (agent == null || agent.IsDead || !agent.IsSimulationActive) continue;
                if (agent.AreaMask != areaMask) continue;
                if (agent.Species == AnimalSpecies.Wolf) continue;
                if (agent.Species == AnimalSpecies.Bear) continue; // bear handled via avoidance/defense

                Vector3 delta = agent.transform.position - packCenter;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > huntRange) continue;

                // Do not drag the pack next to the bear unless defending.
                AnimalWanderer bear = FindNearest(AnimalSpecies.Bear, agent.transform.position, 10f, areaMask, null);
                if (bear != null) continue;

                Vector3 targetPos = agent.transform.position;
                if (!NavMesh.CalculatePath(packCenter, targetPos, areaMask, _packPath) ||
                    _packPath.status != NavMeshPathStatus.PathComplete)
                    continue;

                if (dist < bestScore)
                {
                    bestScore = dist;
                    bestAnimal = agent;
                    bestIsPlayer = false;
                }
            }

            if (PlayerAlive)
            {
                Vector3 delta = _player.position - packCenter;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist <= 22f && IsPlayerReachableInArea(_player.position, areaMask))
                {
                    if (NavMesh.SamplePosition(_player.position, out NavMeshHit hit, 3f, areaMask))
                    {
                        if (NavMesh.CalculatePath(packCenter, hit.position, areaMask, _packPath) &&
                            _packPath.status == NavMeshPathStatus.PathComplete &&
                            dist - 2f < bestScore)
                        {
                            bestScore = dist - 2f;
                            bestAnimal = null;
                            bestIsPlayer = true;
                        }
                    }
                }
            }

            if (bestIsPlayer)
            {
                _packTarget = null;
                _packTargetIsPlayer = true;
                _packTargetExpire = Time.time + 12f;
            }
            else if (bestAnimal != null)
            {
                _packTarget = bestAnimal;
                _packTargetIsPlayer = false;
                _packTargetExpire = Time.time + 14f;
            }
            else
            {
                ClearPackTarget();
            }
        }
    }
}
