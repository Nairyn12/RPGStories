using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Game.TestIsland
{
    /// <summary>
    /// Локальный динамический NavMesh: строит тайл вокруг целей и пересобирает его
    /// при смещении целей на rebuildDistance. Не использует готовый NavMesh сцены.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public sealed class LocalDynamicNavMesh : MonoBehaviour
    {
        private class ObstacleBox
        {
            public Matrix4x4 matrix;
            public Vector3 size;
            public Bounds bounds;
        }

        [SerializeField] private Transform[] targets;
        [SerializeField] private float zoneSize = 100f;
        [SerializeField] private float rebuildDistance = 10f;
        [SerializeField] private float cellSize = 2.6f;
        [SerializeField] private int navArea = 2;
        [SerializeField] private bool includeBridge = true;
        [SerializeField] private Vector2 bridgeCenterXZ = new Vector2(383.55f, 275f);
        [SerializeField] private Vector2 bridgeSizeXZ = new Vector2(40.07f, 3.61f);
        [SerializeField] private float bridgeTopY = 11.25f;

        private Terrain _terrain;
        private readonly List<ObstacleBox> _obstacles = new List<ObstacleBox>();
        private Mesh _tileMesh;
        private NavMeshData _navData;
        private NavMeshDataInstance _navInstance;
        private bool _hasNav;
        private Vector3 _lastCenter;
        private float _nextCheckTime;

        public Vector3 CurrentCenter => _lastCenter;
        public bool HasNavMesh => _hasNav;

        private void Awake()
        {
            _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
            if (targets == null || targets.Length == 0)
                targets = new[] { transform };
            navArea = Mathf.Clamp(navArea, 0, 31);
            if (navArea != 0 && navArea != 1)
                NavMesh.SetAreaCost(navArea, 1f);
            CollectObstacles();
            BuildAt(ComputeTargetsCenter());
        }

        private void Update()
        {
            // Статичные зоны (rebuildDistance <= 0) строятся один раз в Awake.
            if (rebuildDistance <= 0f || Time.time < _nextCheckTime)
                return;
            _nextCheckTime = Time.time + 0.25f;
            Vector3 center = ComputeTargetsCenter();
            Vector3 delta = center - _lastCenter;
            delta.y = 0f;
            if (!_hasNav || delta.sqrMagnitude > rebuildDistance * rebuildDistance)
                BuildAt(center);
        }

        private void OnDestroy()
        {
            if (_hasNav)
                NavMesh.RemoveNavMeshData(_navInstance);
            if (_navData != null)
                Destroy(_navData);
            if (_tileMesh != null)
                Destroy(_tileMesh);
        }

        private Vector3 ComputeTargetsCenter()
        {
            if (targets == null || targets.Length == 0)
                return transform.position;
            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == null || !targets[i].gameObject.activeInHierarchy) continue;
                sum += targets[i].position;
                count++;
            }
            if (count == 0) return transform.position;
            return sum / count;
        }

        private void CollectObstacles()
        {
            _obstacles.Clear();
            // Дома, скалы и часть пропсов в сцене имеют MeshCollider/CapsuleCollider, а не BoxCollider.
            // Берём горизонтальный AABB любого твёрдого коллайдера и превращаем его в вертикальную колонну-препятствие.
            var colliders = FindObjectsByType<Collider>(FindObjectsSortMode.None);
            foreach (var col in colliders)
            {
                if (col == null || col.isTrigger) continue;
                if (col is TerrainCollider) continue;
                Transform t = col.transform;
                if (ShouldSkipCollider(t)) continue;
                Bounds worldBounds = col.bounds;
                Vector3 size = worldBounds.size;
                if (size.x < 0.35f || size.z < 0.35f) continue;
                if (size.x > 40f || size.z > 40f) continue;
                if (size.y < 0.15f) continue;
                // Высокая колонна от земли до неба: препятствие гарантированно перекрывает навмеш-поверхность.
                const float columnHeight = 150f;
                Vector3 columnCenter = new Vector3(worldBounds.center.x, 25f, worldBounds.center.z);
                Matrix4x4 boxMatrix = Matrix4x4.TRS(columnCenter, Quaternion.identity, Vector3.one);
                var obstacle = new ObstacleBox
                {
                    matrix = boxMatrix,
                    size = new Vector3(size.x, columnHeight, size.z),
                    bounds = new Bounds(worldBounds.center, new Vector3(size.x, 120f, size.z))
                };
                _obstacles.Add(obstacle);
            }
        }

        private bool ShouldSkipCollider(Transform t)
        {
            if (t == null) return true;
            if (t.GetComponentInParent<SimpleNpcImitator>() != null) return true;
            if (t.GetComponentInParent<AnimalWanderer>() != null) return true;
            if (t.GetComponentInParent<BirdFlight>() != null) return true;
            string rootName = t.root != null ? t.root.name : string.Empty;
            if (rootName == "Player") return true;
            Transform tr = t;
            int depth = 0;
            while (tr != null && depth < 12)
            {
                string n = tr.name;
                if (n == "Bridge_River" || n == "Swamp_WoodenWalkways" || n == "Seats" || n.StartsWith("Bench_") || n.StartsWith("Stool_"))
                    return true;
                tr = tr.parent;
                depth++;
            }
            return false;
        }

        private void BuildAt(Vector3 center)
        {
            if (_terrain == null) return;
            Vector3 terrainSize = _terrain.terrainData.size;
            float half = zoneSize * 0.36f; // запас, чтобы край тайла не обрывался у цели
            center.x = Mathf.Clamp(center.x, half, Mathf.Max(half, terrainSize.x - half));
            center.z = Mathf.Clamp(center.z, half, Mathf.Max(half, terrainSize.z - half));

            // Все зоны строятся на общей мировой сетке (шаг сетки и вокселя, фиксированные
            // границы по высоте). Тогда перекрывающиеся тайлы дают одинаковую поверхность
            // и агент не «проваливается» между двумя локальными навмешами.
            float baseCell = Mathf.Max(0.5f, cellSize);
            int cells = Mathf.Clamp(Mathf.Max(8, Mathf.RoundToInt(zoneSize / baseCell)), 8, 48);
            float step = baseCell;
            float tileExtent = cells * step;
            center.x = Mathf.Round(center.x / step) * step;
            center.z = Mathf.Round(center.z / step) * step;
            int cols = cells + 1;
            var vertices = new Vector3[cols * cols];
            var normals = new Vector3[cols * cols];
            var uvs = new Vector2[cols * cols];
            float x0 = center.x - tileExtent * 0.5f;
            float z0 = center.z - tileExtent * 0.5f;
            for (int iz = 0; iz < cols; iz++)
            {
                float z = Mathf.Clamp(z0 + iz * step, 0.01f, terrainSize.z - 0.01f);
                for (int ix = 0; ix < cols; ix++)
                {
                    float x = Mathf.Clamp(x0 + ix * step, 0.01f, terrainSize.x - 0.01f);
                    float y = _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
                    int idx = iz * cols + ix;
                    vertices[idx] = new Vector3(x, y, z);
                    normals[idx] = Vector3.up;
                    uvs[idx] = new Vector2(ix / (float)cells, iz / (float)cells);
                }
            }
            var tris = new int[cells * cells * 6];
            int ti = 0;
            for (int iz = 0; iz < cells; iz++)
            {
                for (int ix = 0; ix < cells; ix++)
                {
                    int v00 = iz * cols + ix;
                    int v10 = v00 + 1;
                    int v01 = v00 + cols;
                    int v11 = v01 + 1;
                    tris[ti++] = v00; tris[ti++] = v01; tris[ti++] = v10;
                    tris[ti++] = v10; tris[ti++] = v01; tris[ti++] = v11;
                }
            }
            var mesh = new Mesh { name = "LocalNavTerrain_" + name };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            const float heightMinY = 0f;
            const float heightExtent = 60f;
            Bounds bounds = new Bounds(
                new Vector3(center.x, heightMinY + heightExtent * 0.5f, center.z),
                new Vector3(tileExtent, heightExtent, tileExtent));
            var sources = new List<NavMeshBuildSource>();
            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Mesh,
                sourceObject = mesh,
                transform = Matrix4x4.identity,
                area = navArea
            });

            if (includeBridge)
            {
                Vector3 bridgePos = new Vector3(bridgeCenterXZ.x, bridgeTopY - 0.25f, bridgeCenterXZ.y);
                Bounds bridgeBounds = new Bounds(bridgePos, new Vector3(bridgeSizeXZ.x, 0.5f, bridgeSizeXZ.y));
                if (bridgeBounds.Intersects(bounds))
                {
                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Box,
                        size = new Vector3(bridgeSizeXZ.x, 0.5f, bridgeSizeXZ.y),
                        transform = Matrix4x4.TRS(bridgePos, Quaternion.identity, Vector3.one),
                        area = navArea
                    });
                }
            }

            int notWalkable = NavMesh.GetAreaFromName("Not Walkable");
            if (notWalkable < 0) notWalkable = 1;
            for (int i = 0; i < _obstacles.Count; i++)
            {
                var ob = _obstacles[i];
                if (!ob.bounds.Intersects(bounds)) continue;
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    size = ob.size,
                    transform = ob.matrix,
                    area = notWalkable
                });
            }

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.35f;
            settings.agentHeight = 1.8f;
            settings.agentSlope = 45f;
            settings.agentClimb = 0.35f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = step * 0.1f;
            settings.minRegionArea = 1f;

            NavMeshData newData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (newData == null)
            {
                Destroy(mesh);
                return;
            }
            newData.name = "LocalNavMesh_" + name;
            NavMeshDataInstance newInstance = NavMesh.AddNavMeshData(newData);
            if (_hasNav)
            {
                NavMesh.RemoveNavMeshData(_navInstance);
                if (_navData != null) Destroy(_navData);
            }
            if (_tileMesh != null) Destroy(_tileMesh);
            _navData = newData;
            _navInstance = newInstance;
            _tileMesh = mesh;
            _hasNav = true;
            _lastCenter = center;
        }
    }
}
