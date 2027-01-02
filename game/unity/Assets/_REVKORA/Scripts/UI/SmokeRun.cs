#if DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Revkora.Physics;
using Revkora.Racing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Revkora.UI
{
    /// <summary>
    /// Development-build self check: REVKORA.exe -rvkSmoke OUT_DIR, or on Android the intent extra rvkSmoke (see
    /// tools/windows/smoke-android.ps1). The optional rvkQuality forces a quality level. Drives the real scenes with a temporary save,
    /// writes screenshots and result.txt, then exits 0 on success or 1 on failure. Not compiled into release builds.
    /// </summary>
    public sealed class SmokeRun : MonoBehaviour
    {
        private string _dir;
        private int _errors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            string dir = Argument("rvkSmoke");
            if (string.IsNullOrEmpty(dir)) return;
            if (Application.isMobilePlatform) dir = Path.Combine(Application.persistentDataPath, "smoke");
            Directory.CreateDirectory(dir);
            string save = Path.Combine(dir, "save.json");
            foreach (var s in new[] { "", ".bak", ".tmp" }) File.Delete(save + s);
            File.Delete(Path.Combine(dir, "result.txt"));
            if (int.TryParse(Argument("rvkQuality"), out int level)) PerformanceProfile.Force(level);
            GameSession.SavePathOverride = save;
            Application.runInBackground = true;
            var runner = new GameObject("SmokeRun").AddComponent<SmokeRun>();
            runner._dir = dir;
            DontDestroyOnLoad(runner.gameObject);
        }

        private static string Argument(string name)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                return intent.Call<string>("getStringExtra", name);
#else
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-" + name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
#endif
        }

        private IEnumerator Start()
        {
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) _errors++; };
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("1-boot");
            float limit = Time.realtimeSinceStartup + 20;
            while (SceneManager.GetActiveScene().name != SceneNames.Garage && Time.realtimeSinceStartup < limit) yield return null;
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("2-garage");

            GameSession.TutorialRequested = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = FindFirstObjectByType<StripController>();
            bool shiftNow = false;
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = shiftNow }, false)
                : (new DriveInput { Throttle = 0.28 }, true);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("6-tutorial-revs");
            limit = Time.realtimeSinceStartup + 15;
            while (!strip.Guide.Holding && Time.realtimeSinceStartup < limit) yield return null;
            double held = strip.Session.Simulation.DistanceM;
            yield return Shot("7-tutorial-shift");
            yield return new WaitForSecondsRealtime(0.5f);
            bool tutorial = strip.Guide.Holding && held > 0 && strip.Session.Simulation.DistanceM == held;
            shiftNow = true;
            yield return new WaitForSecondsRealtime(0.3f);
            tutorial &= strip.Guide.Step == TutorialStep.Drive && strip.Session.Simulation.DistanceM > held;
            strip.SkipTutorial();
            yield return null;
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false)
                : (new DriveInput { Throttle = 0.28 }, true);
            yield return Shot("3-staging");
            strip.BeginCountdown();
            var frames = new List<float>();
            double cpu = 0, gpu = 0;
            int timed = 0;
            var timing = new FrameTiming[1];
            bool shot = false;
            limit = Time.realtimeSinceStartup + 40;
            while (strip.Session.Phase != RacePhase.Finished && Time.realtimeSinceStartup < limit)
            {
                if (strip.Session.Phase == RacePhase.Running)
                {
                    frames.Add(Time.unscaledDeltaTime);
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
                    {
                        timed++;
                        cpu += Math.Max(timing[0].cpuMainThreadFrameTime, timing[0].cpuRenderThreadFrameTime);
                        gpu += timing[0].gpuFrameTime;
                    }
                    if (!shot && strip.Session.Simulation.DistanceM > 120) { shot = true; yield return Shot("4-race"); }
                }
                yield return null;
            }
            float total = 0;
            foreach (float f in frames) total += f;
            frames.Sort();
            float fps = frames.Count / Mathf.Max(0.001f, total);
            float p95 = frames.Count > 0 ? frames[(int)(frames.Count * 0.95f)] * 1000 : 0;
            int late = frames.FindAll(f => f > 0.025f).Count;
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("5-results");
            var result = strip.Session.Result;
            var rival = strip.RivalResult;
            strip.Restart();
            yield return null;
            bool ok = tutorial && result != null && _errors == 0 && strip.Session.Phase == RacePhase.Staging && GameSession.Garage.Credits >= 5100 && rival != null;
            File.WriteAllText(Path.Combine(_dir, "result.txt"),
                $"ok={ok} tutorial={tutorial} et={result?.ElapsedSeconds:0.000} trapKmh={result?.TrapSpeedMps * Units.MpsToKmh:0.0} errors={_errors} rivalEt={rival?.ElapsedSeconds:0.000} " +
                $"avgFps={fps:0} p95Ms={p95:0.0} framesOver25ms={late}/{frames.Count} cpuMs={cpu / Math.Max(1, timed):0.0} gpuMs={gpu / Math.Max(1, timed):0.0} {Screen.width}x{Screen.height} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} gpu={SystemInfo.graphicsDeviceName}");
            Application.Quit(ok ? 0 : 1);
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            // Mobile platforms resolve this path inside persistentDataPath.
            ScreenCapture.CaptureScreenshot(Application.isMobilePlatform ? "smoke/" + name + ".png" : Path.Combine(_dir, name + ".png"));
            yield return null;
        }
    }
}
#endif
