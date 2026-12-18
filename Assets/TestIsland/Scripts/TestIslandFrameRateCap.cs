using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Ограничивает частоту кадров сцены TestIsland_Terrain значением 60 FPS
    /// (для 60-Гц экрана это снижает нагрев и энергопотребление без потери плавности).
    /// При выходе из Play Mode / выгрузке сцены возвращает прежние настройки.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class TestIslandFrameRateCap : MonoBehaviour
    {
        [SerializeField] private int targetFrameRate = 60;

        private int _previousTargetFrameRate;
        private int _previousVSyncCount;
        private bool _applied;

        public int TargetFrameRate => targetFrameRate;

        private void Awake()
        {
            Apply();
        }

        private void OnEnable()
        {
            Apply();
        }

        private void OnDestroy()
        {
            if (!_applied) return;
            Application.targetFrameRate = _previousTargetFrameRate;
            QualitySettings.vSyncCount = _previousVSyncCount;
            _applied = false;
        }

        private void Apply()
        {
            if (_applied) return;
            _previousTargetFrameRate = Application.targetFrameRate;
            _previousVSyncCount = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.Max(1, targetFrameRate);
            _applied = true;
        }
    }
}
