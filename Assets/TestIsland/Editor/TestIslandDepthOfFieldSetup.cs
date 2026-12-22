using System.Linq;
using Game.TestIsland;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.TestIsland.EditorTools
{
    /// <summary>
    /// Настраивает Depth of Field с фокусом на объекте под центром экрана в TestIsland_Terrain.
    /// </summary>
    public static class TestIslandDepthOfFieldSetup
    {
        private const string ScenePath = "Assets/Scenes/TestIsland_Terrain.unity";
        private const string ProfilePath = "Assets/TestIsland/Atmosphere/CenterFocusDOFProfile.asset";
        private const string RootName = "TestIsland_DepthOfField";

        [MenuItem("Tools/TestIsland/3. Setup Center Focus Depth of Field")]
        public static void SetupMenu()
        {
            Debug.Log("[TestIslandDOF] " + Setup());
        }

        public static string Setup()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return "Отменено.";
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            SceneManager.SetActiveScene(scene);

            Camera mainCamera = FindMainCamera();
            if (mainCamera == null)
                return "Не найдена Main Camera.";

            EnsureFolder("Assets/TestIsland/Atmosphere");
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "CenterFocusDOFProfile";
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            GameObject volumeGo = GameObject.Find(RootName);
            if (volumeGo == null)
            {
                volumeGo = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(volumeGo, scene);
            }
            volumeGo.layer = 0;

            Volume volume = volumeGo.GetComponent<Volume>();
            if (volume == null) volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            volume.blendDistance = 0f;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);

            CenterFocusDepthOfField controller = volumeGo.GetComponent<CenterFocusDepthOfField>();
            if (controller == null) controller = volumeGo.AddComponent<CenterFocusDepthOfField>();
            var cSo = new SerializedObject(controller);
            var camProp = cSo.FindProperty("targetCamera");
            if (camProp != null && camProp.objectReferenceValue == null)
                camProp.objectReferenceValue = mainCamera;
            var volProp = cSo.FindProperty("targetVolume");
            if (volProp != null && volProp.objectReferenceValue == null)
                volProp.objectReferenceValue = volume;
            cSo.ApplyModifiedPropertiesWithoutUndo();

            // Приводим общий профиль к значениям из инспектора (создаёт DepthOfField при необходимости).
            controller.SyncProfileAssetInEditor();
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(profile);

            // Включаем пост-обработку на камере и гарантируем, что слой глобального Volume виден камере.
            UniversalAdditionalCameraData cameraData = mainCamera.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData == null) cameraData = mainCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            var camSo = new SerializedObject(cameraData);
            var ppProp = camSo.FindProperty("m_RenderPostProcessing");
            if (ppProp != null) ppProp.boolValue = true;
            var maskProp = camSo.FindProperty("m_VolumeLayerMask");
            if (maskProp != null)
            {
                int mask = maskProp.intValue;
                if ((mask & (1 << volumeGo.layer)) == 0) maskProp.intValue = mask | (1 << volumeGo.layer);
            }
            camSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cameraData);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            DepthOfField dof = profile.components.OfType<DepthOfField>().FirstOrDefault();
            string dofState = dof != null
                ? "DOF mode=" + dof.mode.value + ", aperture=" + dof.aperture.value + ", focalLength=" + dof.focalLength.value
                : "DOF не найден в профиле";
            return "Depth of Field настроен: глобальный Volume '" + RootName +
                   "', профиль '" + ProfilePath + "' (" + dofState + "), пост-обработка включена на '" + mainCamera.name + "'.";
        }

        private static Camera FindMainCamera()
        {
            Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            return cameras.FirstOrDefault(c => c.CompareTag("MainCamera")) ?? cameras.FirstOrDefault();
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = System.IO.Path.GetDirectoryName(assetFolder).Replace('\\', '/');
            string name = System.IO.Path.GetFileName(assetFolder);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
