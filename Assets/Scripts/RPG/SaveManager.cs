using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.RPG
{
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        /// <summary>Позволяет тестам и инструментам сохранять в отдельный файл.</summary>
        public string SavePathOverride { get; set; }
        public bool IsLoading { get; private set; }
        public event Action OnGameLoaded;

        [Tooltip("Перезагружать сцену при загрузке сохранения (сброс состояния мира к сейву).")]
        [SerializeField] private bool reloadSceneOnLoad = false;
        [Tooltip("Создавать стартовое автосохранение, если файла сохранения ещё нет.")]
        [SerializeField] private bool autoSaveAtStartIfMissing = false;

        public bool HasSaveFile => File.Exists(SavePath);

        private string SavePath
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(SavePathOverride))
                    return SavePathOverride;
                return Path.Combine(Application.persistentDataPath, "save_slot_1.json");
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            if (autoSaveAtStartIfMissing && !HasSaveFile)
                StartCoroutine(AutoSaveAtStartRoutine());
        }

        private void Update()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

            // F5/F9 перехватываются ОС/браузером/редактором, поэтому быстрые
            // сохранение и загрузка вынесены на свободные клавиши K и L.
            if (keyboard.kKey.wasPressedThisFrame) SaveGame();
            if (keyboard.lKey.wasPressedThisFrame && !IsLoading) LoadGame();
        }

        private IEnumerator AutoSaveAtStartRoutine()
        {
            // Даём сцене и бутстрапу завершить Start и выставить стартовые флаги/квесты.
            yield return null;
            yield return null;
            if (!HasSaveFile && !IsLoading) SaveGame();
        }

        public void SaveGame()
        {
            if (IsLoading) return;

            var health = FindFirstObjectByType<PlayerHealth>();
            if (health != null && health.IsDead)
            {
                Debug.LogWarning("[SaveManager] Нельзя сохраняться мёртвым.");
                return;
            }
            // Позиция игрока — у PlayerController, данные уровня — у PlayerStats.
            var stats = FindFirstObjectByType<PlayerStats>();
            var player = FindFirstObjectByType<PlayerController>();
            if (stats == null || player == null) { Debug.LogError("Игрок не найден!"); return; }

            GameSaveData data = new GameSaveData
            {
                SceneName = SceneManager.GetActiveScene().name,
                PlayerPosition = player.transform.position,
                PlayerRotation = player.transform.rotation,
                SaveDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                PlayerLevel = stats.Level
            };

            MonoBehaviour[] allScripts = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var script in allScripts)
            {
                if (script is ISaveable saveable)
                {
                    data.Entries.Add(new SaveEntry { Key = saveable.SaveKey, Json = saveable.CaptureState() });
                }
            }

            WriteSaveFile(JsonUtility.ToJson(data, true));
            Debug.Log($"[SaveManager] Сохранено. Объектов: {data.Entries.Count}");
        }

        public void LoadGame()
        {
            if (IsLoading) return;
            if (!File.Exists(SavePath)) { Debug.LogWarning("Сейв не найден!"); return; }

            GameSaveData data;
            try
            {
                data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(SavePath));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveManager] Не удалось прочитать сейв: {exception.Message}");
                return;
            }

            if (data == null) { Debug.LogWarning("[SaveManager] Пустой сейв."); return; }
            StartCoroutine(LoadSceneAndApplyData(data));
        }

        private void WriteSaveFile(string json)
        {
            string savePath = SavePath;
            string directory = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            string tempPath = savePath + ".tmp";
            File.WriteAllText(tempPath, json);

            try
            {
                if (File.Exists(savePath)) File.Replace(tempPath, savePath, null);
                else File.Move(tempPath, savePath);
            }
            catch (Exception)
            {
                File.Copy(tempPath, savePath, true);
                File.Delete(tempPath);
            }
        }

        private IEnumerator LoadSceneAndApplyData(GameSaveData data)
        {
            IsLoading = true;
            bool sceneDiffers = !string.IsNullOrWhiteSpace(data.SceneName) &&
                                SceneManager.GetActiveScene().name != data.SceneName;
            if (!string.IsNullOrWhiteSpace(data.SceneName) && (reloadSceneOnLoad || sceneDiffers))
            {
                var operation = SceneManager.LoadSceneAsync(data.SceneName);
                if (operation != null) yield return operation;
            }
            yield return null;

            // Позицию восстанавливаем на объекте игрока, а не на данных статов.
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                var rb = player.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.position = data.PlayerPosition;
                    rb.rotation = data.PlayerRotation;
                }
                player.transform.SetPositionAndRotation(data.PlayerPosition, data.PlayerRotation);
            }

            MonoBehaviour[] allScripts = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var script in allScripts)
            {
                if (script is ISaveable saveable)
                {
                    var entry = data.Entries.Find(e => e.Key == saveable.SaveKey);
                    if (entry != null) saveable.RestoreState(entry.Json);
                }
            }

            var playerAnimator = FindFirstObjectByType<PlayerAnimator>();
            if (playerAnimator != null) playerAnimator.ResetAfterRespawn();

            IsLoading = false;
            Debug.Log("[SaveManager] Игра загружена.");
            OnGameLoaded?.Invoke();
        }
    }
}
