using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.RPG;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.TestIsland.EditorTools
{
    /// <summary>
    /// Переносит общую игровую инфраструктуру из TestCore (UI, менеджеры, полного игрока)
    /// на сцену TestIsland_Terrain. Контент TestCore (NPC, сундуки, квесты, диалоги) не копируется.
    /// </summary>
    public static class TestIslandCoreMigration
    {
        private const string TargetScenePath = "Assets/Scenes/TestIsland_Terrain.unity";
        private const string SourceScenePath = "Assets/Scenes/TestScene/TestCore.unity";

        private static readonly string[] CopiedRoots =
        {
            "Manager",
            "Canvas",
            "EventSystem",
            "SaveManager"
        };

        [MenuItem("Tools/TestIsland/1. Migrate Core Systems from TestCore")]
        public static void MigrateMenu()
        {
            string summary = MigrateCoreSystems();
            Debug.Log("[TestIslandMigration] " + summary);
        }

        public static string MigrateCoreSystems()
        {
            var summary = new StringBuilder();
            Scene targetScene = SceneManager.GetActiveScene();
            if (targetScene.path != TargetScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return "Отменено пользователем.";
                targetScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            bool openedSource = false;
            Scene sourceScene = SceneManager.GetSceneByPath(SourceScenePath);
            if (!sourceScene.IsValid() || !sourceScene.isLoaded)
            {
                sourceScene = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
                openedSource = true;
            }

            SceneManager.SetActiveScene(targetScene);
            var map = new Dictionary<UnityEngine.Object, UnityEngine.Object>();
            var unresolved = new List<string>();

            try
            {
                // 1. Удаляем прежние копии корней, если миграция запускается повторно.
                foreach (string rootName in CopiedRoots)
                {
                    GameObject existing = FindRoot(targetScene, rootName);
                    if (existing != null)
                        UnityEngine.Object.DestroyImmediate(existing);
                }

                // 2. Клонируем общие корни (Manager, Canvas, EventSystem, SaveManager).
                foreach (string rootName in CopiedRoots)
                {
                    GameObject sourceRoot = FindRoot(sourceScene, rootName);
                    if (sourceRoot == null)
                    {
                        summary.AppendLine("Не найден корень в TestCore: " + rootName);
                        continue;
                    }

                    GameObject clone = UnityEngine.Object.Instantiate(sourceRoot);
                    clone.name = sourceRoot.name;
                    if (clone.scene != targetScene)
                        SceneManager.MoveGameObjectToScene(clone, targetScene);
                    BuildCloneMap(sourceRoot.transform, clone.transform, map);
                    summary.AppendLine("Склонирован корень: " + rootName + " (" + clone.GetComponentsInChildren<Transform>(true).Length + " объектов)");
                }

                // 3. Синхронизируем игрока TestCore -> существующий Player TestIsland.
                MigratePlayer(sourceScene, targetScene, map, summary);

                // 4. Синхронизируем камеры (конфигурация и ссылки), сохраняя позицию камер TestIsland.
                MigrateCamera(sourceScene, targetScene, "Main Camera", map, summary);
                MigrateCamera(sourceScene, targetScene, "CinemachineCamera", map, summary);

                // 5. Применяем карту ссылок ко всем склонированным корням и изменённым объектам.
                foreach (string rootName in CopiedRoots)
                {
                    GameObject clone = FindRoot(targetScene, rootName);
                    if (clone != null)
                        RemapHierarchy(clone.transform, map, sourceScene, unresolved);
                }

                foreach (string rootName in new[] { "Player", "Main Camera", "CinemachineCamera" })
                {
                    GameObject targetRoot = FindRoot(targetScene, rootName);
                    if (targetRoot != null)
                        RemapHierarchy(targetRoot.transform, map, sourceScene, unresolved, false);
                }

                // 6. Удаляем локальные дубли PlayerStats/PlayerHealth/PlayerStamina с Player TestIsland:
                // в TestCore они живут на Manager, и все ссылки перенесены туда.
                GameObject targetPlayer = FindRoot(targetScene, "Player");
                if (targetPlayer != null)
                {
                    // Сначала удаляем зависимые компоненты, затем PlayerStats (на него ссылается RequireComponent).
                    foreach (PlayerHealth local in targetPlayer.GetComponents<PlayerHealth>())
                        UnityEngine.Object.DestroyImmediate(local);
                    foreach (PlayerStamina local in targetPlayer.GetComponents<PlayerStamina>())
                        UnityEngine.Object.DestroyImmediate(local);
                    foreach (PlayerStats local in targetPlayer.GetComponents<PlayerStats>())
                        UnityEngine.Object.DestroyImmediate(local);
                }

            }
            finally
            {
                if (targetPlayerExists(targetScene))
                    ConfigureGroundLayer(targetScene);

                if (openedSource && sourceScene.IsValid() && sourceScene.isLoaded)
                {
                    SceneManager.SetActiveScene(targetScene);
                    EditorSceneManager.CloseScene(sourceScene, true);
                }
                else if (sourceScene.IsValid() && sourceScene.isLoaded)
                {
                    // Если TestCore был открыт аддитивно до вызова — просто выгружаем без сохранения.
                    SceneManager.SetActiveScene(targetScene);
                    EditorSceneManager.CloseScene(sourceScene, true);
                }
            }

            if (unresolved.Count > 0)
            {
                summary.AppendLine("НЕРАЗРЕШЁННЫЕ ССЫЛКИ (" + unresolved.Distinct().Count() + "):");
                foreach (string item in unresolved.Distinct().Take(40))
                    summary.AppendLine("  " + item);
            }
            else
            {
                summary.AppendLine("Неразрешённых ссылок на объекты TestCore не осталось.");
            }

            EditorSceneManager.MarkSceneDirty(targetScene);
            EditorSceneManager.SaveScene(targetScene, TargetScenePath);
            AssetDatabase.SaveAssets();
            summary.AppendLine("Сцена сохранена: " + TargetScenePath);
            return summary.ToString();
        }

        private static bool targetPlayerExists(Scene scene) => FindRoot(scene, "Player") != null;

        private static void ConfigureGroundLayer(Scene scene)
        {
            GameObject player = FindRoot(scene, "Player");
            if (player == null) return;
            var pc = player.GetComponent<PlayerController>();
            if (pc == null) return;

            int mask = 1; // Default — на нём террейн и большинство коллайдеров TestIsland
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer >= 0) mask |= 1 << groundLayer;

            var so = new SerializedObject(pc);
            var prop = so.FindProperty("groundLayer");
            if (prop != null)
            {
                prop.intValue = mask;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void MigratePlayer(Scene sourceScene, Scene targetScene, Dictionary<UnityEngine.Object, UnityEngine.Object> map, StringBuilder summary)
        {
            GameObject sourcePlayer = FindRoot(sourceScene, "Player");
            GameObject targetPlayer = FindRoot(targetScene, "Player");
            if (sourcePlayer == null || targetPlayer == null)
            {
                summary.AppendLine("Не найден Player в исходной или целевой сцене.");
                return;
            }

            // Приводим набор компонентов Player к TestCore: добавляем отсутствующие.
            EnsureComponentByFullName(sourcePlayer, "UnityEngine.InputSystem.PlayerInput", targetPlayer);
            EnsureComponent<PlayerCombat>(sourcePlayer, targetPlayer);
            EnsureComponent<PlayerPickpocketer>(sourcePlayer, targetPlayer);

            // Синхронизируем локальные трансформы прямых детей (GroundCheck, CameraTarget, HumanMale_Character_Free, WeaponHitbox).
            foreach (Transform sourceChild in sourcePlayer.transform)
            {
                Transform targetChild = FindDirectChild(targetPlayer.transform, sourceChild.name);
                if (targetChild == null)
                {
                    GameObject clonedChild = UnityEngine.Object.Instantiate(sourceChild.gameObject);
                    clonedChild.name = sourceChild.name;
                    if (clonedChild.scene != targetScene)
                        SceneManager.MoveGameObjectToScene(clonedChild, targetScene);
                    clonedChild.transform.SetParent(targetPlayer.transform, false);
                    targetChild = clonedChild.transform;
                }

                targetChild.localPosition = sourceChild.localPosition;
                targetChild.localRotation = sourceChild.localRotation;
                targetChild.localScale = sourceChild.localScale;
                targetChild.gameObject.SetActive(sourceChild.gameObject.activeSelf);

                MapMatchingObjects(sourceChild.gameObject, targetChild.gameObject, map, sourceChild.name == "WeaponHitbox");
            }

            // Мапим корень Player и его компоненты по типу.
            MapMatchingObjects(sourcePlayer, targetPlayer, map, false);

            // Копируем сериализованные данные компонентов Player из TestCore.
            CopyMappedComponentData(sourcePlayer, map, summary);
            foreach (Transform sourceChild in sourcePlayer.transform)
            {
                Transform targetChild = FindDirectChild(targetPlayer.transform, sourceChild.name);
                if (targetChild == null) continue;
                CopyMappedComponentData(sourceChild.gameObject, map, summary, sourceChild.name == "WeaponHitbox");
                if (sourceChild.name == "HumanMale_Character_Free")
                {
                    var sourceAnimator = sourceChild.GetComponent<Animator>();
                    var targetAnimator = targetChild.GetComponent<Animator>();
                    if (sourceAnimator != null && targetAnimator != null)
                    {
                        targetAnimator.runtimeAnimatorController = sourceAnimator.runtimeAnimatorController;
                        targetAnimator.avatar = sourceAnimator.avatar;
                        targetAnimator.applyRootMotion = sourceAnimator.applyRootMotion;
                        targetAnimator.cullingMode = sourceAnimator.cullingMode;
                        targetAnimator.updateMode = sourceAnimator.updateMode;
                    }
                }
            }

            // Применяем карту ссылок к компонентам Player (после CopySerialized там остались ссылки на объекты TestCore).
            RemapHierarchy(targetPlayer.transform, map, sourceScene, new List<string>(), true);
            summary.AppendLine("Player синхронизирован с TestCore: компоненты " + string.Join(",", targetPlayer.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name)));
        }

        private static void MigrateCamera(Scene sourceScene, Scene targetScene, string cameraName, Dictionary<UnityEngine.Object, UnityEngine.Object> map, StringBuilder summary)
        {
            GameObject source = FindRoot(sourceScene, cameraName);
            GameObject target = FindRoot(targetScene, cameraName);
            if (source == null || target == null)
            {
                summary.AppendLine("Камера не найдена: " + cameraName);
                return;
            }

            // Добавляем отсутствующие типы компонентов и мапим по типу/порядку.
            foreach (Component sourceComponent in source.GetComponents<Component>())
            {
                if (sourceComponent == null) continue;
                Type type = sourceComponent.GetType();
                if (type == typeof(Transform)) continue;
                if (!target.GetComponents<Component>().Any(c => c != null && c.GetType() == type))
                {
                    try { target.AddComponent(type); } catch { }
                }
            }

            MapMatchingObjects(source, target, map, true);
            CopyMappedComponentData(source, map, summary);
            RemapHierarchy(target.transform, map, sourceScene, new List<string>(), true);
            summary.AppendLine("Камера синхронизирована: " + cameraName);
        }

        private static void CopyMappedComponentData(GameObject sourceGo, Dictionary<UnityEngine.Object, UnityEngine.Object> map, StringBuilder summary, bool recursive = false)
        {
            foreach (Component sourceComponent in sourceGo.GetComponents<Component>())
            {
                if (sourceComponent == null || sourceComponent is Transform) continue;
                if (map.TryGetValue(sourceComponent, out UnityEngine.Object mappedObj) && mappedObj is Component targetComponent && targetComponent != sourceComponent)
                {
                    CopyComponentData(sourceComponent, targetComponent, summary);
                }
            }

            if (recursive)
            {
                foreach (Transform sourceChild in sourceGo.transform)
                {
                    Transform targetChild = FindDirectChildByMappedObject(sourceChild, map);
                    if (targetChild != null)
                        CopyMappedComponentData(sourceChild.gameObject, map, summary, true);
                }
            }
        }

        private static Transform FindDirectChildByMappedObject(Transform sourceChild, Dictionary<UnityEngine.Object, UnityEngine.Object> map)
        {
            if (map.TryGetValue(sourceChild, out UnityEngine.Object obj) && obj is Transform t) return t;
            return null;
        }

        private static void CopyComponentData(Component source, Component target, StringBuilder summary)
        {
            if (source == null || target == null || source.GetType() != target.GetType()) return;
            try
            {
                EditorUtility.CopySerialized(source, target);
            }
            catch (Exception ex)
            {
                summary.AppendLine("Не удалось скопировать " + source.GetType().Name + ": " + ex.Message);
            }
        }

        private static Component EnsureComponent<T>(GameObject source, GameObject target) where T : Component
        {
            T targetComp = target.GetComponent<T>();
            if (targetComp == null) targetComp = target.AddComponent<T>();
            return targetComp;
        }

        private static Component EnsureComponentByFullName(GameObject source, string fullTypeName, GameObject target)
        {
            Type type = FindType(fullTypeName);
            if (type == null) return null;
            Component existing = target.GetComponent(type);
            if (existing == null) existing = target.AddComponent(type);
            return existing;
        }

        private static Type FindType(string fullName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = assembly.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        private static void BuildCloneMap(Transform oldT, Transform newT, Dictionary<UnityEngine.Object, UnityEngine.Object> map)
        {
            map[oldT] = newT;
            map[oldT.gameObject] = newT.gameObject;

            Component[] oldComps = oldT.GetComponents<Component>();
            Component[] newComps = newT.GetComponents<Component>();
            MapComponentArrays(oldComps, newComps, map);

            int count = Mathf.Min(oldT.childCount, newT.childCount);
            for (int i = 0; i < count; i++)
                BuildCloneMap(oldT.GetChild(i), newT.GetChild(i), map);
        }

        private static void MapMatchingObjects(GameObject oldGo, GameObject newGo, Dictionary<UnityEngine.Object, UnityEngine.Object> map, bool recursiveChildren)
        {
            map[oldGo.transform] = newGo.transform;
            map[oldGo] = newGo;

            MapComponentArrays(oldGo.GetComponents<Component>(), newGo.GetComponents<Component>(), map);

            if (!recursiveChildren) return;
            foreach (Transform oldChild in oldGo.transform)
            {
                Transform newChild = FindDirectChild(newGo.transform, oldChild.name);
                if (newChild != null)
                    MapMatchingObjects(oldChild.gameObject, newChild.gameObject, map, true);
            }
        }

        private static void MapComponentArrays(Component[] oldComps, Component[] newComps, Dictionary<UnityEngine.Object, UnityEngine.Object> map)
        {
            if (oldComps.Length == newComps.Length)
            {
                for (int i = 0; i < oldComps.Length; i++)
                {
                    if (oldComps[i] == null || newComps[i] == null) continue;
                    if (oldComps[i].GetType() != newComps[i].GetType()) continue;
                    map[oldComps[i]] = newComps[i];
                }
                return;
            }

            var used = new HashSet<Component>();
            foreach (Component oldComp in oldComps)
            {
                if (oldComp == null) continue;
                Component match = newComps.FirstOrDefault(c => c != null && c.GetType() == oldComp.GetType() && !used.Contains(c));
                if (match != null)
                {
                    used.Add(match);
                    map[oldComp] = match;
                }
            }
        }

        private static void RemapHierarchy(Transform root, Dictionary<UnityEngine.Object, UnityEngine.Object> map, Scene sourceScene, List<string> unresolved, bool includeChildren = true)
        {
            var transforms = includeChildren ? root.GetComponentsInChildren<Transform>(true) : new[] { root };
            foreach (Transform t in transforms)
            {
                foreach (Component comp in t.GetComponents<Component>())
                {
                    if (comp == null || comp is Transform) continue;
                    RemapObject(comp, map, sourceScene, unresolved);
                }
            }
        }

        private static void RemapObject(UnityEngine.Object target, Dictionary<UnityEngine.Object, UnityEngine.Object> map, Scene sourceScene, List<string> unresolved)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            var it = so.GetIterator();
            bool changed = false;
            // Next(true) обходит все дочерние свойства, включая вложенные struct/Generic и элементы массивов.
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                UnityEngine.Object value = it.objectReferenceValue;
                if (value == null) continue;

                if (map.TryGetValue(value, out UnityEngine.Object replacement))
                {
                    if (replacement != value)
                    {
                        it.objectReferenceValue = replacement;
                        changed = true;
                    }
                    continue;
                }

                if (BelongsToScene(value, sourceScene))
                {
                    unresolved.Add(Describe(target) + "." + it.propertyPath + " -> " + Describe(value));
                }
            }
            if (changed)
                so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool BelongsToScene(UnityEngine.Object obj, Scene scene)
        {
            if (obj is Component c) return c != null && c.gameObject.scene == scene;
            if (obj is GameObject g) return g != null && g.scene == scene;
            return false;
        }

        private static string Describe(UnityEngine.Object obj)
        {
            if (obj == null) return "null";
            if (obj is Component c) return GetPath(c.transform) + "(" + c.GetType().Name + ")";
            if (obj is GameObject g) return GetPath(g.transform);
            return obj.name;
        }

        private static string GetPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == name) return go;
            return null;
        }

        private static Transform FindDirectChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
                if (child.name == name) return child;
            return null;
        }
    }
}
