using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Показывает надетую одежду/доспехи на активной модели игрока (Mixamo/Alpha).
    /// Меши Polytope привязаны к своему скелету, поэтому при показе они
    /// перепривязываются к скелету Mixamo: берутся bindpose-матрицы Mixamo,
    /// а имена костей Polytope сопоставляются с mixamorig:*.
    /// </summary>
    public class PlayerEquipmentVisuals : MonoBehaviour
    {
        private class VisualTemplate
        {
            public Mesh Mesh;
            public Material[] Materials;
            public string[] BoneNames;
            public Bounds LocalBounds;
        }

        private PlayerInventory _inventory;
        private Transform _playerRoot;
        private Transform _mixamoRoot;
        private Transform _alphaSurfaceTransform;
        private SkinnedMeshRenderer _alphaSurface;
        private readonly List<Renderer> _alphaRenderers = new List<Renderer>();
        private readonly Dictionary<string, Transform> _mixamoBones = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Matrix4x4> _alphaBindposes = new Dictionary<string, Matrix4x4>();
        private readonly Dictionary<GameObject, VisualTemplate> _templates = new Dictionary<GameObject, VisualTemplate>();
        private readonly Dictionary<Mesh, Mesh> _remappedMeshes = new Dictionary<Mesh, Mesh>();
        private readonly List<GameObject> _activeVisuals = new List<GameObject>();
        private readonly List<Mesh> _createdMeshes = new List<Mesh>();
        private EquipmentVisualCatalog _catalog;
        private bool _refsResolved;
        private bool _subscribed;

        public void Initialize(PlayerInventory inventory, Transform playerRoot)
        {
            if (_subscribed && _inventory != null)
                _inventory.OnEquipmentChanged -= Refresh;

            _inventory = inventory;
            _playerRoot = playerRoot;
            if (_inventory != null)
            {
                _inventory.OnEquipmentChanged += Refresh;
                _subscribed = true;
            }
        }

        private void Start()
        {
            Refresh();
        }

        private void OnDestroy()
        {
            if (_subscribed && _inventory != null)
                _inventory.OnEquipmentChanged -= Refresh;
            for (int i = 0; i < _createdMeshes.Count; i++)
                if (_createdMeshes[i] != null) Destroy(_createdMeshes[i]);
            _createdMeshes.Clear();
        }

        public void Refresh()
        {
            if (_inventory == null || _playerRoot == null) return;
            if (!ResolveReferences()) return;

            ClearActiveVisuals();

            GameObject bodyPrefab = GetVisualPrefab(EquipmentType.Armor);
            GameObject pantsPrefab = GetVisualPrefab(EquipmentType.Pants);
            GameObject glovesPrefab = GetVisualPrefab(EquipmentType.Gloves);
            GameObject bootsPrefab = GetVisualPrefab(EquipmentType.Boots);
            GameObject helmetPrefab = GetVisualPrefab(EquipmentType.Helmet);

            bool hasAnyClothing = bodyPrefab != null || pantsPrefab != null ||
                                  glovesPrefab != null || bootsPrefab != null || helmetPrefab != null;
            if (!hasAnyClothing)
            {
                SetAlphaVisible(true);
                return;
            }

            if (_catalog == null)
            {
                SetAlphaVisible(true);
                return;
            }
            SetAlphaVisible(false);

            // Голова и причёска — базовый слой, чтобы персонаж не был без головы.
            AddVisual(_catalog.BaseHead);
            if (helmetPrefab == null) AddVisual(_catalog.BaseHair);

            // Торс/руки: надетый предмет или базовый «нижний слой».
            if (bodyPrefab != null) AddVisual(bodyPrefab);
            else AddVisual(_catalog.BaseBody);

            // Ноги: штаны, либо базовые подштанники (если торс закрыт одеждой,
            // иначе их уже включает BaseBody).
            if (pantsPrefab != null) AddVisual(pantsPrefab);
            else if (bodyPrefab != null) AddVisual(_catalog.BaseLegs);

            // Кисти и стопы всегда закрываем: перчатками/обувью или базовыми обмотками.
            AddVisual(glovesPrefab != null ? glovesPrefab : _catalog.BaseHands);
            AddVisual(bootsPrefab != null ? bootsPrefab : _catalog.BaseFeet);
            if (helmetPrefab != null) AddVisual(helmetPrefab);
        }

        private bool ResolveReferences()
        {
            if (_refsResolved) return true;

            _mixamoBones.Clear();
            _alphaBindposes.Clear();
            _alphaRenderers.Clear();

            Transform hips = null;
            Transform anyHips = null;
            foreach (Transform t in _playerRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "mixamorig:Hips") continue;
                if (anyHips == null) anyHips = t;
                if (t.gameObject.activeInHierarchy) { hips = t; break; }
            }
            if (hips == null) hips = anyHips;
            if (hips == null) return false;

            _mixamoRoot = hips.parent != null ? hips.parent : hips;
            CollectBones(_mixamoRoot, _mixamoBones);

            foreach (SkinnedMeshRenderer smr in _playerRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.transform.IsChildOf(_mixamoRoot)) continue;
                if (smr.name == "Alpha_Surface")
                {
                    _alphaSurface = smr;
                    _alphaSurfaceTransform = smr.transform;
                }
                if (smr.name == "Alpha_Surface" || smr.name == "Alpha_Joints")
                    _alphaRenderers.Add(smr);
            }
            if (_alphaSurface == null || _alphaSurface.sharedMesh == null) return false;

            Transform[] bones = _alphaSurface.bones;
            Matrix4x4[] bindposes = _alphaSurface.sharedMesh.bindposes;
            int count = Mathf.Min(bones.Length, bindposes.Length);
            for (int i = 0; i < count; i++)
            {
                if (bones[i] != null && !_alphaBindposes.ContainsKey(bones[i].name))
                    _alphaBindposes[bones[i].name] = bindposes[i];
            }
            if (!_alphaBindposes.ContainsKey("mixamorig:Hips")) return false;

            _catalog = Resources.Load<EquipmentVisualCatalog>("EquipmentVisualCatalog");
            _refsResolved = true;
            return true;
        }

        private static void CollectBones(Transform root, Dictionary<string, Transform> bones)
        {
            if (root == null) return;
            if (!bones.ContainsKey(root.name)) bones[root.name] = root;
            foreach (Transform child in root)
                CollectBones(child, bones);
        }

        private GameObject GetVisualPrefab(EquipmentType slot)
        {
            InventorySlotData slotData = GetEquippedSlot(slot);
            ItemDataSO item = slotData != null ? slotData.Item : null;
            if (item is ArmorItemSO armor) return armor.EquippedVisualPrefab;
            if (item is HelmetItemSO helmet) return helmet.EquippedVisualPrefab;
            return null;
        }

        // Вспомогательный тип, чтобы не тащить сюда вложенный класс PlayerInventory.
        private class InventorySlotData
        {
            public ItemDataSO Item;
        }

        private InventorySlotData GetEquippedSlot(EquipmentType slot)
        {
            var invSlot = _inventory.GetEquippedSlot(slot);
            if (invSlot == null || invSlot.Item == null) return null;
            return new InventorySlotData { Item = invSlot.Item };
        }

        private void SetAlphaVisible(bool visible)
        {
            for (int i = 0; i < _alphaRenderers.Count; i++)
                if (_alphaRenderers[i] != null) _alphaRenderers[i].enabled = visible;
        }

        private void ClearActiveVisuals()
        {
            for (int i = 0; i < _activeVisuals.Count; i++)
            {
                if (_activeVisuals[i] == null) continue;
                _activeVisuals[i].SetActive(false);
                Destroy(_activeVisuals[i]);
            }
            _activeVisuals.Clear();
        }

        private void AddVisual(GameObject prefab)
        {
            if (prefab == null || _mixamoRoot == null || _alphaSurfaceTransform == null) return;
            VisualTemplate template = GetTemplate(prefab);
            if (template == null || template.Mesh == null) return;

            GameObject go = new GameObject("EquipVisual_" + prefab.name);
            go.transform.SetParent(_mixamoRoot, false);
            go.transform.localPosition = _alphaSurfaceTransform.localPosition;
            go.transform.localRotation = _alphaSurfaceTransform.localRotation;
            go.transform.localScale = _alphaSurfaceTransform.localScale;

            SkinnedMeshRenderer smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = template.Mesh;
            smr.sharedMaterials = template.Materials;
            smr.rootBone = _mixamoBones["mixamorig:Hips"];
            smr.updateWhenOffscreen = true;
            smr.quality = SkinQuality.Bone4;
            smr.localBounds = template.LocalBounds;

            Transform[] mapped = new Transform[template.BoneNames.Length];
            for (int i = 0; i < template.BoneNames.Length; i++)
            {
                string want = MapBone(template.BoneNames[i]);
                Transform bone;
                if (want != null && _mixamoBones.TryGetValue(want, out bone))
                    mapped[i] = bone;
                else
                    mapped[i] = _mixamoBones["mixamorig:Hips"];
            }
            smr.bones = mapped;
            _activeVisuals.Add(go);
        }

        private VisualTemplate GetTemplate(GameObject prefab)
        {
            VisualTemplate cached;
            if (_templates.TryGetValue(prefab, out cached)) return cached;

            GameObject inst = Instantiate(prefab);
            inst.SetActive(false);
            SkinnedMeshRenderer src = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (src == null || src.sharedMesh == null)
            {
                Destroy(inst);
                return null;
            }

            Mesh sourceMesh = src.sharedMesh;
            Mesh remapped;
            if (!_remappedMeshes.TryGetValue(sourceMesh, out remapped))
            {
                remapped = Instantiate(sourceMesh);
                string[] sourceBoneNames = new string[src.bones.Length];
                Matrix4x4[] newBindposes = new Matrix4x4[src.bones.Length];
                for (int i = 0; i < src.bones.Length; i++)
                {
                    string boneName = src.bones[i] != null ? src.bones[i].name : "";
                    sourceBoneNames[i] = boneName;
                    Matrix4x4 bind;
                    string want = MapBone(boneName);
                    if (want == null || !_alphaBindposes.TryGetValue(want, out bind))
                        bind = _alphaBindposes["mixamorig:Hips"];
                    newBindposes[i] = bind;
                }
                remapped.bindposes = newBindposes;
                _remappedMeshes[sourceMesh] = remapped;
                _createdMeshes.Add(remapped);
                cached = new VisualTemplate
                {
                    Mesh = remapped,
                    Materials = src.sharedMaterials,
                    BoneNames = sourceBoneNames,
                    LocalBounds = src.localBounds
                };
            }
            else
            {
                cached = _templates.ContainsKey(prefab) ? _templates[prefab] : null;
                if (cached == null)
                {
                    // Тот же меш, но другой префаб — просто переиспользуем remapped-меш.
                    string[] names = new string[src.bones.Length];
                    for (int i = 0; i < names.Length; i++)
                        names[i] = src.bones[i] != null ? src.bones[i].name : "";
                    cached = new VisualTemplate
                    {
                        Mesh = remapped,
                        Materials = src.sharedMaterials,
                        BoneNames = names,
                        LocalBounds = src.localBounds
                    };
                }
            }

            _templates[prefab] = cached;
            Destroy(inst);
            return cached;
        }

        private static string MapBone(string ptName)
        {
            if (string.IsNullOrEmpty(ptName)) return null;
            string n = ptName.StartsWith("PT_") ? ptName.Substring(3) : ptName;
            if (n == "Hips") return "mixamorig:Hips";
            if (n == "Spine") return "mixamorig:Spine";
            if (n == "Spine2") return "mixamorig:Spine1";
            if (n == "Spine3") return "mixamorig:Spine2";
            if (n == "Neck") return "mixamorig:Neck";
            if (n == "Head" || n == "HeadTop" || n == "HeadTopFeathers") return "mixamorig:Head";
            if (n == "LeftShoulder") return "mixamorig:LeftShoulder";
            if (n == "RightShoulder") return "mixamorig:RightShoulder";
            if (n == "LeftArm" || n == "LeftArmTwist") return "mixamorig:LeftArm";
            if (n == "RightArm" || n == "RightArmTwist") return "mixamorig:RightArm";
            if (n == "LeftForeArm") return "mixamorig:LeftForeArm";
            if (n == "RightForeArm") return "mixamorig:RightForeArm";
            if (n == "LeftHand") return "mixamorig:LeftHand";
            if (n == "RightHand") return "mixamorig:RightHand";
            if (n == "LeftUpLeg") return "mixamorig:LeftUpLeg";
            if (n == "RightUpLeg") return "mixamorig:RightUpLeg";
            if (n == "LeftLeg") return "mixamorig:LeftLeg";
            if (n == "RightLeg") return "mixamorig:RightLeg";
            if (n == "LeftFoot") return "mixamorig:LeftFoot";
            if (n == "RightFoot") return "mixamorig:RightFoot";
            if (n == "LeftToe") return "mixamorig:LeftToeBase";
            if (n == "RightToe") return "mixamorig:RightToeBase";
            if (n.StartsWith("LeftHand")) return "mixamorig:" + n;
            if (n.StartsWith("RightHand")) return "mixamorig:" + n;
            if (n.Contains("Cape")) return "mixamorig:Spine2";
            if (n.Contains("Cloth")) return "mixamorig:Hips";
            return null;
        }
    }
}
