using Revkora.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Revkora.UI
{
    /// <summary>
    /// Phone performance: asks for 60 fps (Android and iOS default to 30), picks a starting quality level and steps down
    /// between scenes, never mid-race, when the device cannot hold it. Desktop keeps its configured level.
    /// </summary>
    public sealed class PerformanceProfile : MonoBehaviour
    {
        public const int MobileTargetFps = 60;
        private const string LevelKey = "rvk.quality";
        private static bool _forced;
        private readonly FrameBudget _budget = new FrameBudget();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (!Application.isMobilePlatform) return;
            Application.targetFrameRate = MobileTargetFps;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (_forced) return;
            int start = DeviceTier.StartLevel(SystemInfo.systemMemorySize, SystemInfo.processorCount);
            QualitySettings.SetQualityLevel(Mathf.Min(start, PlayerPrefs.GetInt(LevelKey, start)), true);
            DontDestroyOnLoad(new GameObject("Performance Profile", typeof(PerformanceProfile)));
        }

        /// <summary>Fixes the level for measurements.</summary>
        public static void Force(int level)
        {
            _forced = true;
            QualitySettings.SetQualityLevel(level, true);
        }

        private void OnEnable() => SceneManager.sceneLoaded += SceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= SceneLoaded;
        private void Update() => _budget.Add(Time.unscaledDeltaTime);

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            int level = QualitySettings.GetQualityLevel();
            if (!_forced && _budget.Exceeded && level > 0)
            {
                QualitySettings.SetQualityLevel(level - 1, true);
                PlayerPrefs.SetInt(LevelKey, level - 1);
            }
            _budget.Reset();
        }
    }
}
