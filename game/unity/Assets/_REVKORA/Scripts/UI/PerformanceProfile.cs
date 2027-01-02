using Revkora.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Revkora.UI
{
    /// <summary>
    /// Graphics level: the player's choice, or automatic. Automatic starts from the device and then follows measured times,
    /// one level at a time and only between scenes, never mid-race. Phones ask for 60 fps (Android and iOS default to 30).
    /// </summary>
    public sealed class PerformanceProfile : MonoBehaviour
    {
        public const int MobileTargetFps = 60, Auto = -1;
        private const string ChoiceKey = "rvk.graphics", LevelKey = "rvk.graphics.auto", CeilingKey = "rvk.graphics.ceiling";
        private static bool _forced;
        private readonly FrameBudget _budget = new FrameBudget();
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private string _measured = "";

        public static int Level => QualitySettings.GetQualityLevel();
        public static int Choice => PlayerPrefs.GetInt(ChoiceKey, Auto);

        private static int Guess() => Application.isMobilePlatform
            ? DeviceTier.StartLevel(SystemInfo.systemMemorySize, SystemInfo.processorCount, Application.platform == RuntimePlatform.IPhonePlayer)
            : DeviceTier.DesktopLevel(SystemInfo.graphicsMemorySize);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (Application.isMobilePlatform)
            {
                Application.targetFrameRate = MobileTargetFps;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
            if (_forced || Application.isEditor) return;
            QualitySettings.SetQualityLevel(Choice == Auto ? PlayerPrefs.GetInt(LevelKey, Guess()) : Choice, true);
            DontDestroyOnLoad(new GameObject("Performance Profile", typeof(PerformanceProfile)));
        }

        /// <summary>Fixes the level for measurements, without touching the player's choice.</summary>
        public static void Force(int level)
        {
            _forced = true;
            QualitySettings.SetQualityLevel(level, true);
        }

        /// <summary>Goes through Auto, Low, Medium, High and Ultra.</summary>
        public static void StepChoice()
        {
            int choice = Choice == DeviceTier.Top ? Auto : Choice + 1;
            PlayerPrefs.SetInt(ChoiceKey, choice);
            if (choice == Auto)
            {
                // Choosing automatic again also forgets old measurements.
                PlayerPrefs.DeleteKey(CeilingKey);
                PlayerPrefs.DeleteKey(LevelKey);
            }
            PlayerPrefs.Save();
            QualitySettings.SetQualityLevel(choice == Auto ? Guess() : choice, true);
        }

        private void OnEnable() => SceneManager.sceneLoaded += SceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= SceneLoaded;

        private void Update()
        {
            FrameTimingManager.CaptureFrameTimings();
            double gpu = FrameTimingManager.GetLatestTimings(1, _timing) > 0 ? _timing[0].gpuFrameTime / 1000 : 0;
            _budget.Add(Time.unscaledDeltaTime, gpu);
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            int level = Level;
            if (Choice == Auto && !_forced)
            {
                if (_budget.Exceeded && level > 0)
                {
                    PlayerPrefs.SetInt(CeilingKey, level - 1);
                    Move(level - 1);
                }
                // The strip is the heaviest scene, so only a race can show spare time.
                else if (_budget.Spare && _measured == SceneNames.Strip && level < PlayerPrefs.GetInt(CeilingKey, DeviceTier.Top)) Move(level + 1);
            }
            _measured = scene.name;
            _budget.Reset();
        }

        private static void Move(int level)
        {
            PlayerPrefs.SetInt(LevelKey, level);
            QualitySettings.SetQualityLevel(level, true);
        }
    }
}
