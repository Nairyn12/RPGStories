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
        private Mesh _alphaSourceMesh;
        private Bounds _alphaSourceLocalBounds;
        private int[] _alphaTriangleHideMask;
        private readonly Dictionary<int, Mesh> _alphaMaskMeshes = new Dictionary<int, Mesh>();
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
            // и следует за теми же костями. Участки тела, закрытые одеждой,
            // отключаются в копии меша Alpha, чтобы ткань не просвечивала и
            // не приходилось раздувать одежду.
            SetAlphaVisible(true);

            int alphaMask = 0;
            if (bodyPrefab != null) alphaMask |= MaskShirt;
            if (pantsPrefab != null) alphaMask |= MaskPants;
            if (glovesPrefab != null) alphaMask |= MaskGloves;
            if (bootsPrefab != null) alphaMask |= MaskBoots;
            ApplyAlphaMask(alphaMask);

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

            _alphaSourceMesh = _alphaSurface.sharedMesh;
            _alphaSourceLocalBounds = _alphaSurface.localBounds;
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

        private const int MaskShirt = 1;
        private const int MaskPants = 2;
        private const int MaskGloves = 4;
        private const int MaskBoots = 8;

        // Границы скрытия участков тела Alpha под одеждой (в rest-координатах
        // Alpha, T-поза): края одежды перекрывают срез с запасом.
        private const float SleeveHideCutX = 0.35f;
        private const float GauntletHideCutX = 0.60f;
        private const float PantsHemHideCutY = 0.15f;
        private const float BootTopHideCutY = 0.24f;

        private void SetAlphaVisible(bool visible)
        {
            for (int i = 0; i < _alphaRenderers.Count; i++)
                if (_alphaRenderers[i] != null) _alphaRenderers[i].enabled = visible;
        }

        private void ApplyAlphaMask(int mask)
        {
            if (_alphaSurface == null || _alphaSourceMesh == null) return;
            if (mask == 0)
            {
                _alphaSurface.sharedMesh = _alphaSourceMesh;
                _alphaSurface.localBounds = _alphaSourceLocalBounds;
                return;
            }

            Mesh masked = GetAlphaMaskedMesh(mask);
            if (masked == null) return;
            _alphaSurface.sharedMesh = masked;
            _alphaSurface.localBounds = masked.bounds;
        }

        private Mesh GetAlphaMaskedMesh(int mask)
        {
            Mesh cached;
            if (_alphaMaskMeshes.TryGetValue(mask, out cached)) return cached;
            BuildAlphaTriangleMasks();
            if (_alphaTriangleHideMask == null) return null;

            int[] sourceTriangles = _alphaSourceMesh.triangles;
            int triangleCount = _alphaTriangleHideMask.Length;
            var kept = new List<int>(sourceTriangles.Length);
            for (int t = 0; t < triangleCount; t++)
            {
                if ((_alphaTriangleHideMask[t] & mask) != 0) continue;
                kept.Add(sourceTriangles[t * 3]);
                kept.Add(sourceTriangles[t * 3 + 1]);
                kept.Add(sourceTriangles[t * 3 + 2]);
            }

            Mesh copy = Instantiate(_alphaSourceMesh);
            copy.SetTriangles(kept, 0);
            copy.RecalculateBounds();
            _alphaMaskMeshes[mask] = copy;
            _createdMeshes.Add(copy);
            return copy;
        }

        private void BuildAlphaTriangleMasks()
        {
            if (_alphaTriangleHideMask != null) return;
            int[] triangles = _alphaSourceMesh.triangles;
            int triangleCount = triangles.Length / 3;
            _alphaTriangleHideMask = new int[triangleCount];
            if (!_alphaSourceMesh.isReadable || _alphaSurface.bones == null)
            {
                Debug.LogWarning("[EquipmentVisuals] Меш Alpha недоступен для чтения — маскирование тела отключено.");
                return;
            }

            Vector3[] verts = _alphaSourceMesh.vertices;
            BoneWeight[] weights = _alphaSourceMesh.boneWeights;
            Transform[] bones = _alphaSurface.bones;
            if (weights.Length != verts.Length || verts.Length == 0) return;

            float[] boneSums = new float[bones.Length];
            for (int t = 0; t < triangleCount; t++)
            {
                for (int b = 0; b < bones.Length; b++) boneSums[b] = 0f;
                Vector3 centroid = Vector3.zero;
                for (int k = 0; k < 3; k++)
                {
                    int vi = triangles[t * 3 + k];
                    centroid += verts[vi];
                    BoneWeight w = weights[vi];
                    if (w.weight0 > 0f && w.boneIndex0 >= 0 && w.boneIndex0 < bones.Length) boneSums[w.boneIndex0] += w.weight0;
                    if (w.weight1 > 0f && w.boneIndex1 >= 0 && w.boneIndex1 < bones.Length) boneSums[w.boneIndex1] += w.weight1;
                    if (w.weight2 > 0f && w.boneIndex2 >= 0 && w.boneIndex2 < bones.Length) boneSums[w.boneIndex2] += w.weight2;
                    if (w.weight3 > 0f && w.boneIndex3 >= 0 && w.boneIndex3 < bones.Length) boneSums[w.boneIndex3] += w.weight3;
                }
                centroid /= 3f;

                int bestBone = 0;
                float bestWeight = -1f;
                for (int b = 0; b < bones.Length; b++)
                {
                    if (boneSums[b] > bestWeight) { bestWeight = boneSums[b]; bestBone = b; }
                }
                string boneName = bones[bestBone] != null ? bones[bestBone].name : "";
                float ax = Mathf.Abs(centroid.x);
                int hide = 0;

                bool isSpine = boneName == "mixamorig:Spine" || boneName == "mixamorig:Spine1" || boneName == "mixamorig:Spine2";
                bool isHips = boneName == "mixamorig:Hips";
                bool isShoulderOrArm = boneName == "mixamorig:LeftShoulder" || boneName == "mixamorig:RightShoulder" ||
                                       boneName == "mixamorig:LeftArm" || boneName == "mixamorig:RightArm";
                bool isForeArmOrHand = boneName.Contains("ForeArm") || boneName.Contains("Hand");
                bool isUpLeg = boneName == "mixamorig:LeftUpLeg" || boneName == "mixamorig:RightUpLeg";
                bool isLeg = boneName == "mixamorig:LeftLeg" || boneName == "mixamorig:RightLeg";
                bool isFoot = boneName == "mixamorig:LeftFoot" || boneName == "mixamorig:RightFoot" ||
                              boneName == "mixamorig:LeftToeBase" || boneName == "mixamorig:RightToeBase";

                if (isSpine) hide |= MaskShirt;
                if (isHips) hide |= MaskShirt | MaskPants;
                if (isShoulderOrArm && ax < SleeveHideCutX) hide |= MaskShirt;
                if ((isShoulderOrArm || isForeArmOrHand) && ax > GauntletHideCutX) hide |= MaskGloves;
                if (isUpLeg || isLeg)
                {
                    if (centroid.y > PantsHemHideCutY) hide |= MaskPants;
                    if (isLeg && centroid.y < BootTopHideCutY) hide |= MaskBoots;
                }
                if (isFoot) hide |= MaskBoots;

                _alphaTriangleHideMask[t] = hide;
            }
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
            // Одежда Polytope уже подогнана под человеческий скелет; раньше её
            // приходилось сильно раздувать, чтобы она перекрывала тело Alpha.
            // Теперь закрытые одеждой участки Alpha отключаются, поэтому
            // оставляем почти исходный объём (рубаху делаем чуть уже).
            switch (prefabName)
            {
                case "PT_Male_Armor_cloth_00_body":
                    return new FitSettings(new Vector3(0f, 0f, 0.005f), new Vector3(0.95f, 1f, 1f), 0.006f);
                case "PT_Male_Armor_cloth_00_legs":
                    return new FitSettings(new Vector3(0f, 0.005f, 0f), new Vector3(1f, 1f, 1f), 0.006f);
                case "PT_Male_Armor_cloth_00_boots":
                    return new FitSettings(Vector3.zero, Vector3.one, 0.006f);
                case "PT_Male_Armor_cloth_00_gauntlets":
                    return new FitSettings(Vector3.zero, Vector3.one, 0.006f);
                case "PT_Male_Armor_05_C_body":
                    return new FitSettings(new Vector3(0f, 0f, 0.005f), new Vector3(0.98f, 1f, 1f), 0.008f);
                case "PT_Male_Armor_05_C_helmet":
                    return new FitSettings(Vector3.zero, Vector3.one, 0.006f);
                default:
                    return new FitSettings(Vector3.zero, Vector3.one, 0.006f);
            }
        }

        /// <summary>
        /// В меше рубахи Polytope есть готовые руки/кисти из тела Polytope
        /// (треугольники со «скиновым» UV-свотчем). Убираем их, чтобы на
        /// персонаже оставались только его собственные руки Mixamo, а от
        /// рубахи шли лишь торс, подол и короткие рукава.
        /// </summary>
        private static void StripShirtForeignArms(Mesh mesh)
        {
            Vector2[] uv = mesh.uv;
            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            if (uv == null || uv.Length == 0 || verts == null || tris == null || tris.Length == 0) return;
            var kept = new List<int>(tris.Length);
            for (int t = 0; t < tris.Length; t += 3)
            {
                int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                Vector2 u0 = uv[i0], u1 = uv[i1], u2 = uv[i2];
                Vector2 uc = (u0 + u1 + u2) / 3f;
                float cx = (verts[i0].x + verts[i1].x + verts[i2].x) / 3f;
                bool skinSwatch = uc.x < 0.06f && uc.y < 0.08f;
                bool beyondSleeve = Mathf.Abs(cx) > 0.45f;
                if (skinSwatch || beyondSleeve) continue;
                kept.Add(i0); kept.Add(i1); kept.Add(i2);
            }
            if (kept.Count != tris.Length)
            {
                mesh.SetTriangles(kept, 0);
                mesh.RecalculateBounds();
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
                if (prefab.name == "PT_Male_Armor_cloth_00_body")
                    StripShirtForeignArms(remapped);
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
