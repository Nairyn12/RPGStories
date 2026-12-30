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

            // Базовая модель игрока (Mixamo/Alpha) всегда остаётся видимой и
            // анимируется своим Animator-ом. Одежда лишь надевается поверх неё
            // и следует за теми же костями.
            SetAlphaVisible(true);

            bool hasAnyClothing = bodyPrefab != null || pantsPrefab != null ||
                                  glovesPrefab != null || bootsPrefab != null || helmetPrefab != null;
            if (hasAnyClothing)
            {
                // Шаровые «суставы» Alpha_Joints торчат сквозь ткань и создают
                // синие просветы — под одеждой оставляем только основную кожу.
                for (int i = 0; i < _alphaRenderers.Count; i++)
                    if (_alphaRenderers[i] != null && _alphaRenderers[i].name == "Alpha_Joints")
                        _alphaRenderers[i].enabled = false;
            }

            AddVisual(bodyPrefab);
            AddVisual(pantsPrefab);
            AddVisual(glovesPrefab);
            AddVisual(bootsPrefab);
            AddVisual(helmetPrefab);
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

        private struct FitSettings
        {
            public Vector3 Offset;
            public Vector3 Scale;
            public float Inflate;
            public float LowerExtra;
            public float LowerStartY;
            public float LowerEndY;

            public FitSettings(Vector3 offset, Vector3 scale, float inflate,
                float lowerExtra = 0f, float lowerStartY = 1f, float lowerEndY = 0.7f)
            {
                Offset = offset;
                Scale = scale;
                Inflate = inflate;
                LowerExtra = lowerExtra;
                LowerStartY = lowerStartY;
                LowerEndY = lowerEndY;
            }
        }

        private static FitSettings GetFitSettings(string prefabName)
        {
            // Подгонка под более крупную комплекцию Mixamo/Alpha: Polytope-одежда
            // на нём сидит узковато и сдвинута назад, поэтому немного расширяем
            // её по бокам/глубине и раздвигаем вперёд. Нижняя часть куртки
            // (полы) раздувается сильнее, чтобы штаны не пробивали ткань.
            switch (prefabName)
            {
                case "PT_Male_Armor_cloth_00_body":
                    return new FitSettings(new Vector3(0f, 0.005f, 0.025f), new Vector3(1.15f, 1.10f, 1.34f), 0.062f);
                case "PT_Male_Armor_cloth_00_legs":
                    return new FitSettings(new Vector3(0f, 0.04f, 0.004f), new Vector3(1.38f, 1.12f, 1.54f), 0.060f);
                case "PT_Male_Armor_cloth_00_boots":
                    return new FitSettings(new Vector3(0f, 0.01f, 0.02f), new Vector3(1.20f, 1.12f, 1.20f), 0.030f);
                case "PT_Male_Armor_cloth_00_gauntlets":
                    return new FitSettings(new Vector3(0f, 0f, 0.03f), new Vector3(1.03f, 1.12f, 1.34f), 0.040f);
                case "PT_Male_Armor_05_C_body":
                    return new FitSettings(new Vector3(0f, 0.005f, 0.02f), new Vector3(1.13f, 1.07f, 1.26f), 0.048f,
                        0.03f, 1.02f, 0.72f);
                case "PT_Male_Armor_05_C_helmet":
                    return new FitSettings(new Vector3(0f, 0f, 0.005f), new Vector3(1.10f, 1.05f, 1.08f), 0.015f);
                default:
                    return new FitSettings(Vector3.zero, Vector3.one, 0.01f);
            }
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
                Vector3[] restOffsets = new Vector3[src.bones.Length];
                Matrix4x4[] sourceBindposes = sourceMesh.bindposes;
                int bpCount = Mathf.Min(sourceBindposes.Length, src.bones.Length);
                for (int i = 0; i < src.bones.Length; i++)
                {
                    string boneName = src.bones[i] != null ? src.bones[i].name : "";
                    sourceBoneNames[i] = boneName;
                    Matrix4x4 bind;
                    string want = MapBone(boneName);
                    if (want == null || !_alphaBindposes.TryGetValue(want, out bind))
                    {
                        want = "mixamorig:Hips";
                        bind = _alphaBindposes[want];
                    }
                    newBindposes[i] = bind;

                    // Разница положений сустава в rest-позе Polytope и Mixamo:
                    // переносит одежду к тем же суставам, чтобы она не съезжала.
                    // Вспомогательные кости полы/плаща (Cloth/Cape) не имеют
                    // пары в Mixamo — их вершины оставляем на месте, иначе
                    // подол «съезжал» бы к тазу и комкался.
                    bool isHelperBone = boneName.Contains("Cloth") || boneName.Contains("Cape");
                    if (i < bpCount && !isHelperBone)
                    {
                        Vector4 polyPos = sourceBindposes[i].inverse.GetColumn(3);
                        Vector4 mixPos = _alphaBindposes[want].inverse.GetColumn(3);
                        restOffsets[i] = new Vector3(mixPos.x - polyPos.x, mixPos.y - polyPos.y, mixPos.z - polyPos.z);
                    }
                }
                remapped.bindposes = newBindposes;

                FitSettings fit = GetFitSettings(prefab.name);
                Vector3[] verts = remapped.vertices;
                Vector3[] normals = remapped.normals;
                BoneWeight[] weights = remapped.boneWeights;
                if (verts.Length > 0 && weights.Length == verts.Length)
                {
                    // У low-poly меша нормали раздвоены на жёстких рёбрах.
                    // Раздувать по «сырым» нормалям нельзя — грани разойдутся
                    // щелями. Усредняем нормали по совпадающим позициям.
                    Vector3[] smoothNormals = new Vector3[verts.Length];
                    if (normals.Length == verts.Length)
                    {
                        var normalSums = new Dictionary<Vector3, Vector3>(verts.Length);
                        for (int v = 0; v < verts.Length; v++)
                        {
                            Vector3 key = new Vector3(
                                Mathf.Round(verts[v].x * 10000f),
                                Mathf.Round(verts[v].y * 10000f),
                                Mathf.Round(verts[v].z * 10000f));
                            Vector3 acc;
                            normalSums.TryGetValue(key, out acc);
                            normalSums[key] = acc + normals[v];
                        }
                        for (int v = 0; v < verts.Length; v++)
                        {
                            Vector3 key = new Vector3(
                                Mathf.Round(verts[v].x * 10000f),
                                Mathf.Round(verts[v].y * 10000f),
                                Mathf.Round(verts[v].z * 10000f));
                            Vector3 n;
                            smoothNormals[v] = normalSums.TryGetValue(key, out n) && n.sqrMagnitude > 0.0001f
                                ? n.normalized
                                : Vector3.zero;
                        }
                    }

                    Vector3 pivot = remapped.bounds.center;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 p = verts[v];
                        p = pivot + Vector3.Scale(p - pivot, fit.Scale);
                        BoneWeight bw = weights[v];
                        float wSum = bw.weight0 + bw.weight1 + bw.weight2 + bw.weight3;
                        Vector3 shift = Vector3.zero;
                        if (wSum > 0.0001f)
                        {
                            if (bw.weight0 > 0f) shift += restOffsets[bw.boneIndex0] * bw.weight0;
                            if (bw.weight1 > 0f) shift += restOffsets[bw.boneIndex1] * bw.weight1;
                            if (bw.weight2 > 0f) shift += restOffsets[bw.boneIndex2] * bw.weight2;
                            if (bw.weight3 > 0f) shift += restOffsets[bw.boneIndex3] * bw.weight3;
                            shift /= wSum;
                        }
                        p += shift + fit.Offset;
                        float inflate = fit.Inflate;
                        if (fit.LowerExtra > 0f && p.y < fit.LowerStartY)
                        {
                            float t = Mathf.Clamp01((fit.LowerStartY - p.y) / Mathf.Max(0.01f, fit.LowerStartY - fit.LowerEndY));
                            inflate += fit.LowerExtra * t;
                        }
                        p += smoothNormals[v] * inflate;
                        verts[v] = p;
                    }
                    remapped.vertices = verts;
                }
                remapped.RecalculateBounds();
                _remappedMeshes[sourceMesh] = remapped;
                _createdMeshes.Add(remapped);
                cached = new VisualTemplate
                {
                    Mesh = remapped,
                    Materials = src.sharedMaterials,
                    BoneNames = sourceBoneNames,
                    LocalBounds = remapped.bounds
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
                        LocalBounds = remapped.bounds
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
            // Полы/лямки одежды в скелете Polytope — дочерние кости бёдер.
            // В Mixamo-скелете их отдельных костей нет, поэтому привязываем
            // их к соответствующему бедру: так подол следует за ногой и не
            // даёт штанам пробивать ткань при сгибании.
            if (n.Contains("FrontCloth") || n.Contains("BackCloth"))
            {
                if (n.Contains("Left")) return "mixamorig:LeftUpLeg";
                if (n.Contains("Right")) return "mixamorig:RightUpLeg";
            }
            if (n.Contains("Cloth")) return "mixamorig:Hips";
            return null;
        }
    }
}
