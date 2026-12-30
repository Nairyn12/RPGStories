using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Показывает на бедре все уникальные оружия из слота экипировки и хотбара:
    /// мечи — слева, ножи — справа. Оружие, которое сейчас в руке (или достаётся /
    /// убирается), на бедре скрывается.
    /// </summary>
    public class PlayerWeaponHolsterVisuals : MonoBehaviour
    {
        private class HolsterEntry
        {
            public WeaponItemSO Weapon;
            public GameObject Visual;
            public int StyleIndex;
        }

        private struct DesiredEntry
        {
            public WeaponItemSO Weapon;
            public int StyleIndex;
        }

        private PlayerCombat _combat;
        private PlayerInventory _inventory;
        private Animator _animator;
        private Transform _playerRoot;
        private Transform _hips;
        private Transform _chest;

        private readonly List<HolsterEntry> _entries = new List<HolsterEntry>();
        private readonly List<DesiredEntry> _desired = new List<DesiredEntry>();
        private readonly HashSet<string> _seenIds = new HashSet<string>();

        public void Initialize(PlayerCombat combat)
        {
            _combat = combat;
        }

        private void Start()
        {
            ResolveReferences();
            RefreshEntriesIfNeeded(true);
        }

        private void LateUpdate()
        {
            ResolveReferences();
            if (_combat == null || _inventory == null || _hips == null || _playerRoot == null) return;

            RefreshEntriesIfNeeded(false);

            for (int i = 0; i < _entries.Count; i++)
            {
                HolsterEntry entry = _entries[i];
                if (entry == null || entry.Visual == null || entry.Weapon == null) continue;

                bool backMounted = WeaponHolsterPose.UsesBackMount(entry.Weapon);
                bool inHand = !backMounted && _combat.IsCurrentWeaponInHand && _combat.CurrentWeapon == entry.Weapon;
                bool shouldBeActive = backMounted || !inHand;
                if (entry.Visual.activeSelf != shouldBeActive)
                    entry.Visual.SetActive(shouldBeActive);

                if (shouldBeActive == false) continue;

                Vector3 position;
                Quaternion rotation;
                if (backMounted)
                {
                    WeaponHolsterPose.GetBackPose(
                        _playerRoot,
                        _chest,
                        entry.Visual.transform.localScale,
                        out position,
                        out rotation);
                }
                else
                {
                    WeaponHolsterPose.GetPose(
                        entry.Weapon.AttackStyle,
                        _playerRoot,
                        _hips,
                        entry.StyleIndex,
                        out position,
                        out rotation);
                }
                entry.Visual.transform.SetPositionAndRotation(position, rotation);
            }
        }

        private void OnDestroy()
        {
            ClearEntries();
        }

        private void ResolveReferences()
        {
            if (_combat == null) _combat = GetComponent<PlayerCombat>();
            if (_inventory == null) _inventory = FindFirstObjectByType<PlayerInventory>();
            if (_combat != null)
            {
                _playerRoot = _combat.transform;
                if (_animator == null)
                {
                    Animator[] animators = _playerRoot.GetComponentsInChildren<Animator>(false);
                    for (int i = 0; i < animators.Length; i++)
                    {
                        if (animators[i] != null && animators[i].isActiveAndEnabled)
                        {
                            _animator = animators[i];
                            break;
                        }
                    }
                }
                if (_hips == null && _animator != null)
                {
                    _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
                    _chest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
                    if (_chest == null) _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
                }
                if (_hips == null && _playerRoot != null)
                {
                    foreach (Transform t in _playerRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "mixamorig:Hips" && t.gameObject.activeInHierarchy)
                        {
                            _hips = t;
                            break;
                        }
                    }
                }
                if (_chest == null && _playerRoot != null)
                {
                    foreach (Transform t in _playerRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if ((t.name == "mixamorig:Spine2" || t.name == "mixamorig:Spine1") &&
                            t.gameObject.activeInHierarchy)
                        {
                            _chest = t;
                            break;
                        }
                    }
                }
            }
        }

        private bool RefreshEntriesIfNeeded(bool force)
        {
            BuildDesiredList();
            if (!force && MatchesDesiredList()) return false;

            ClearEntries();
            for (int i = 0; i < _desired.Count; i++)
            {
                DesiredEntry desired = _desired[i];
                GameObject prefab = desired.Weapon != null ? desired.Weapon.EquippedVisualPrefab : null;
                if (prefab == null || _playerRoot == null) continue;

                GameObject instance = Instantiate(prefab, _playerRoot);
                instance.name = "Holster_" + prefab.name + "_" + i;
                foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                foreach (Rigidbody body in instance.GetComponentsInChildren<Rigidbody>(true))
                    Destroy(body);
                foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
                    animator.enabled = false;

                Transform visualTransform = instance.transform;
                Vector3 scale = desired.Weapon.HandLocalScale;
                visualTransform.localScale = scale.sqrMagnitude > 0.0001f ? scale : Vector3.one;

                _entries.Add(new HolsterEntry
                {
                    Weapon = desired.Weapon,
                    Visual = instance,
                    StyleIndex = desired.StyleIndex
                });
            }
            return true;
        }

        private void BuildDesiredList()
        {
            _desired.Clear();
            _seenIds.Clear();
            if (_inventory == null) return;

            var equipped = _inventory.GetEquippedSlot(EquipmentType.Weapon);
            if (equipped != null && equipped.Item is WeaponItemSO equippedWeapon)
                TryAddDesired(equippedWeapon);

            IReadOnlyList<PlayerInventory.InventorySlot> slots = _inventory.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                PlayerInventory.InventorySlot slot = slots[i];
                if (slot == null || slot.HotbarIndex < 0) continue;
                if (slot.Item is WeaponItemSO hotbarWeapon &&
                    !WeaponHolsterPose.UsesBackMount(hotbarWeapon))
                    TryAddDesired(hotbarWeapon);
            }
        }

        private void TryAddDesired(WeaponItemSO weapon)
        {
            if (weapon == null) return;
            if (weapon.EquippedVisualPrefab == null) return;

            string id = !string.IsNullOrEmpty(weapon.ItemId) ? weapon.ItemId : weapon.name;
            if (!_seenIds.Add(id)) return;

            int styleIndex = 0;
            for (int i = 0; i < _desired.Count; i++)
            {
                if (_desired[i].Weapon != null &&
                    (WeaponHolsterPose.UsesBackMount(_desired[i].Weapon) == WeaponHolsterPose.UsesBackMount(weapon)) &&
                    _desired[i].Weapon.AttackStyle == weapon.AttackStyle)
                    styleIndex++;
            }

            _desired.Add(new DesiredEntry
            {
                Weapon = weapon,
                StyleIndex = styleIndex
            });
        }

        private bool MatchesDesiredList()
        {
            if (_entries.Count != _desired.Count) return false;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i] == null || _entries[i].Weapon != _desired[i].Weapon)
                    return false;
                if (_entries[i].StyleIndex != _desired[i].StyleIndex)
                    return false;
            }
            return true;
        }

        private void ClearEntries()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i] != null && _entries[i].Visual != null)
                {
                    _entries[i].Visual.SetActive(false);
                    Destroy(_entries[i].Visual);
                }
            }
            _entries.Clear();
        }
    }
}
