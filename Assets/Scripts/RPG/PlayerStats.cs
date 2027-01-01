using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.RPG
{
    public class PlayerStats : MonoBehaviour, ISaveable
    {
        [Header("Base Resources (Уровень 0)")]
        [SerializeField] private float baseHealth = 100f;
        [SerializeField] private float baseStamina = 50f;
        [SerializeField] private float baseMana = 30f;
        [SerializeField] private float baseSpeed = 5f;
        [Tooltip("Базовый урон без оружия (на кулаках) на 0 уровне.")]
        [SerializeField] private float baseUnarmedDamage = 2f;
        [Tooltip("Базовый урон с экипированным оружием на 0 уровне; урон самого оружия добавляется отдельно.")]
        [SerializeField] private float baseArmedDamage = 0f;
        [SerializeField] private float baseArmor = 0f;

        [Header("Per-Level Growth")]
        [SerializeField] private float healthPerLevel = 10f;
        [SerializeField] private float staminaPerLevel = 5f;
        [SerializeField] private float manaPerLevel = 2f;
        [SerializeField] private float damagePerLevel = 1f;
        [SerializeField] private float armorPerLevel = 0.5f;

        [Header("Attribute Scaling")]
        [SerializeField] private float speedPerAgility = 0.1f;
        [SerializeField] private float manaPerMagic = 0.5f;
        [SerializeField] private float healthPerEndurance = 0.5f;
        [SerializeField] private float staminaPerEndurance = 0.25f;
        [SerializeField] private float damagePerCombat = 0.5f;
        [SerializeField] private float armorPerEndurance = 0.25f;

        [Header("Level")]
        [SerializeField] private int level = 0;
        [SerializeField] private int skillPoints = 0;

        // 🛠 Теперь ключ - это строковый ID навыка (например, "nimbleness")
        private readonly Dictionary<string, int> _baseSkillValues = new();
        private readonly List<StatModifier> _modifiers = new();
        private bool _hasEquippedWeapon;

        // Кэш веток: Resources.LoadAll вызывается один раз, а не на каждый GetStat
        private SkillBranchSO[] _branches;

        public event Action OnStatsChanged;
        public event Action<StatType, float> OnStatChanged;

        public int Level => level;
        public int SkillPoints => skillPoints;
        public bool HasEquippedWeapon => _hasEquippedWeapon;

        private void Awake()
        {
            skillPoints = 4; // 🛠 Стартовые 4 очка

            // Один раз грузим каталог веток. Дальше GetStat работает без Resources.LoadAll.
            _branches = Resources.LoadAll<SkillBranchSO>("Branches");

            SkillCheckService.Register(this);
        }

        private void OnDestroy() => SkillCheckService.Unregister(this);

        /// <summary>
        /// Переключает базовый урон между безоружным (кулаки) и вооружённым состоянием.
        /// Вызывается PlayerCombat при экипировке/снятии оружия.
        /// </summary>
        public void SetWeaponEquippedForDamage(bool hasWeapon)
        {
            if (_hasEquippedWeapon == hasWeapon) return;
            _hasEquippedWeapon = hasWeapon;
            NotifyStatChanged(StatType.Damage);
        }

        public float GetStat(StatType stat)
        {
            float baseVal;

            if (stat.IsResource())
            {
                baseVal = GetResourceBase(stat);
            }
            else if (stat.IsAttribute()) // Это Характеристика (Ловкость, Боевые)
            {
                baseVal = GetAttributeSum(stat);
            }
            else // Это Ветка (Акробатика, Ближний бой)
            {
                baseVal = GetBranchSum(stat);
            }

            float flat = 0f, percent = 0f;
            foreach (var m in _modifiers)
            {
                if (m.Stat != stat) continue;
                if (m.Type == ModifierType.Flat) flat += m.Value;
                else percent += m.Value;
            }

            return (baseVal + flat) * (1f + percent);
        }

        public int GetBaseSkillValue(string skillId)
        {
            return _baseSkillValues.TryGetValue(skillId, out var v) ? v : 0;
        }

        public IReadOnlyList<SkillBranchSO> Branches => _branches;

        /// <summary>Сумма уровней навыков в характеристике/ветке (то, что влияет на формулы).</summary>
        public int GetInvestedPoints(StatType stat)
        {
            if (stat.IsAttribute())
                return GetAttributeSum(stat);

            if (stat.IsSkill())
                return GetBranchSum(stat);

            return 0;
        }

        /// <summary>Сколько ОП реально вложено в навыки характеристики/ветки с учётом стоимости уровней.</summary>
        public int GetInvestedSkillPointCost(StatType stat)
        {
            var allBranches = _branches;
            if (allBranches == null) return 0;

            int total = 0;
            foreach (var branch in allBranches)
            {
                bool matches = stat.IsAttribute()
                    ? branch.AttributeType == stat
                    : string.Equals(branch.name, stat.ToString(), StringComparison.OrdinalIgnoreCase)
                      || string.Equals(branch.Id, stat.ToString(), StringComparison.OrdinalIgnoreCase);

                if (!matches) continue;

                foreach (var skill in branch.Skills)
                {
                    if (skill == null) continue;
                    total += GetSkillPointCost(skill);
                }
            }
            return total;
        }

        public int GetBranchInvested(SkillBranchSO branch)
        {
            if (branch == null) return 0;
            int sum = 0;
            foreach (var skill in branch.Skills)
            {
                if (skill != null)
                    sum += GetBaseSkillValue(skill.SkillId);
            }
            return sum;
        }

        public int GetBranchMax(SkillBranchSO branch)
        {
            if (branch == null) return 0;
            int sum = 0;
            foreach (var skill in branch.Skills)
            {
                if (skill != null)
                    sum += skill.MaxValue;
            }
            return sum;
        }

        private int GetSkillPointCost(SkillDefinitionSO skill)
        {
            // В меню персонажа каждый уровень навыка стоит ровно 1 ОП.
            return GetBaseSkillValue(skill.SkillId);
        }

        // 🛠 Суммирует все навыки в конкретной ветке (например, всю Акробатику)
        private int GetBranchSum(StatType branchType)
        {
            // Нам нужно найти все навыки, у которых Branch.AttributeType == branchType
            // Для этого в коде мы можем пробежаться по всем ассетам (или закешировать их при старте)
            // Для оптимизации лучше сделать кеш, но для MVP сгодится и так:
            int sum = 0;
            var allBranches = _branches;
            if (allBranches == null) return 0;

            foreach (var branch in allBranches)
            {
                // Если это та самая ветка (например, Акробатика)
                if (string.Equals(branch.name, branchType.ToString(), StringComparison.OrdinalIgnoreCase)
                    || string.Equals(branch.Id, branchType.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var skill in branch.Skills)
                    {
                        sum += GetBaseSkillValue(skill.SkillId);
                    }
                }
            }
            return sum;
        }

        // 🛠 Суммирует все ветки внутри Характеристики (например, всю Ловкость)
        private int GetAttributeSum(StatType attributeType)
        {
            int sum = 0;
            var allBranches = _branches;
            if (allBranches == null) return 0;

            foreach (var branch in allBranches)
            {
                if (branch.AttributeType == attributeType)
                {
                    foreach (var skill in branch.Skills)
                    {
                        sum += GetBaseSkillValue(skill.SkillId);
                    }
                }
            }
            return sum;
        }

        private float GetResourceBase(StatType resource)
        {
            float agility = GetAttributeSum(StatType.Agility);
            float combat = GetAttributeSum(StatType.Combat);
            float magic = GetAttributeSum(StatType.Magic);
            float endurance = GetAttributeSum(StatType.Endurance);

            return resource switch
            {
                StatType.HealthMax => baseHealth + (level * healthPerLevel) + (endurance * healthPerEndurance),
                StatType.StaminaMax => baseStamina + (level * staminaPerLevel) + (endurance * staminaPerEndurance),
                StatType.ManaMax => baseMana + (level * manaPerLevel) + (magic * manaPerMagic),
                StatType.Speed => baseSpeed + (agility * speedPerAgility),
                StatType.Damage => (_hasEquippedWeapon ? baseArmedDamage : baseUnarmedDamage)
                    + (level * damagePerLevel) + (combat * damagePerCombat),
                StatType.Armor => baseArmor + (level * armorPerLevel) + (endurance * armorPerEndurance),
                _ => 0f
            };
        }

        public void AddModifier(StatModifier m) { _modifiers.Add(m); NotifyStatChanged(m.Stat); }

        public void RemoveModifiersBySource(string sourceId)
        {
            if (string.IsNullOrEmpty(sourceId)) return;
            bool removed = false;
            for (int i = _modifiers.Count - 1; i >= 0; i--)
                if (_modifiers[i].SourceId == sourceId) { _modifiers.RemoveAt(i); removed = true; }
            if (removed) OnStatsChanged?.Invoke();
        }

        public IReadOnlyList<StatModifier> GetAllModifiers() => _modifiers;

        // 🛠 Тратим очки на конкретный навык (SkillDefinitionSO)
        public bool TrySpendSkillPoint(SkillDefinitionSO skillDef)
        {
            if (skillDef == null) return false;
            if (skillDef.RequiresTeacher) return false;

            int current = GetBaseSkillValue(skillDef.SkillId);

            int cost = skillDef.GetCostForNextPoint(current);
            if (cost <= 0 || skillPoints < cost) return false;
            if (current >= skillDef.MaxValue) return false;

            skillPoints -= cost;
            _baseSkillValues[skillDef.SkillId] = current + 1;

            // Уведомляем UI и другие системы
            NotifyStatChanged(StatType.None);

            return true;
        }

        /// <summary>Изучение навыка из меню персонажа: ровно 1 ОП за уровень.</summary>
        public bool TrySpendOneSkillPoint(SkillDefinitionSO skillDef)
        {
            if (skillDef == null || skillDef.RequiresTeacher) return false;

            int current = GetBaseSkillValue(skillDef.SkillId);
            if (current >= skillDef.MaxValue || skillPoints < 1) return false;

            skillPoints -= 1;
            _baseSkillValues[skillDef.SkillId] = current + 1;
            NotifyStatChanged(StatType.None);
            return true;
        }

        public void AddSkillPoints(int amount) { if (amount > 0) { skillPoints += amount; OnStatsChanged?.Invoke(); } }

        public void LevelUp(int pointsGranted = 2)
        {
            level++;
            skillPoints += pointsGranted;

            NotifyStatChanged(StatType.HealthMax);
            NotifyStatChanged(StatType.StaminaMax);
            NotifyStatChanged(StatType.ManaMax);
            NotifyStatChanged(StatType.Damage);
            NotifyStatChanged(StatType.Armor);
            OnStatsChanged?.Invoke();
        }

        // ==== СОХРАНЕНИЕ ====
        public string SaveKey => "PlayerStats";

        public string CaptureState()
        {
            var state = new RPGState { Level = level, SkillPoints = skillPoints };
            // Сохраняем словарь как список
            foreach (var kv in _baseSkillValues)
                state.Skills.Add(new SkillSaveEntry { Id = kv.Key, Value = kv.Value });

            foreach (var m in _modifiers)
                if (m.Source is ModifierSource.PermanentBoost or ModifierSource.QuestReward)
                    state.PermanentModifiers.Add(new ModifierEntry { Stat = m.Stat, Type = m.Type, Value = m.Value, SourceId = m.SourceId, Source = m.Source });

            return JsonUtility.ToJson(state);
        }

        public void RestoreState(string json)
        {
            var state = JsonUtility.FromJson<RPGState>(json);
            if (state == null) return;

            _baseSkillValues.Clear();
            _modifiers.Clear();

            level = state.Level;
            skillPoints = state.SkillPoints;

            foreach (var e in state.Skills)
                _baseSkillValues[e.Id] = e.Value;

            foreach (var m in state.PermanentModifiers)
                _modifiers.Add(new StatModifier(m.Stat, m.Type, m.Value, m.SourceId, m.Source));

            OnStatsChanged?.Invoke();
        }

        private void NotifyStatChanged(StatType stat)
        {
            OnStatChanged?.Invoke(stat, GetStat(stat));
            OnStatsChanged?.Invoke();
        }
    }

    // ==== СОХРАНЯЕМЫЕ СТРУКТУРЫ ====
    [Serializable]
    public class RPGState
    {
        public int Level;
        public int SkillPoints;
        public List<SkillSaveEntry> Skills = new();
        public List<ModifierEntry> PermanentModifiers = new();
    }

    [Serializable]
    public class SkillSaveEntry { public string Id; public int Value; }

    [Serializable]
    public class ModifierEntry { public StatType Stat; public ModifierType Type; public float Value; public string SourceId; public ModifierSource Source; }
}