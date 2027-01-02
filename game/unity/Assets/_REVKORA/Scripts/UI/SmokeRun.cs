#if DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using Revkora.Physics;
using Revkora.Racing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Revkora.UI
{
    /// <summary>
    /// Development-build self check: REVKORA.exe -rvkSmoke OUT_DIR. Drives the real scenes with a temporary save,
    /// writes screenshots and result.txt, then exits 0 on success or 1 on failure. Not compiled into release builds.
    /// </summary>
    public sealed class SmokeRun : MonoBehaviour
    {
        private string _dir;
        private int _errors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-rvkSmoke");
            if (i < 0 || i + 1 >= args.Length) return;
            Directory.CreateDirectory(args[i + 1]);
            string save = Path.Combine(args[i + 1], "save.json");
            foreach (var s in new[] { "", ".bak" }) File.Delete(save + s);
            GameSession.SavePathOverride = save;
            Application.runInBackground = true;
            var runner = new GameObject("SmokeRun").AddComponent<SmokeRun>();
            runner._dir = args[i + 1];
            DontDestroyOnLoad(runner.gameObject);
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

            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = FindFirstObjectByType<StripController>();
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false)
                : (new DriveInput { Throttle = 0.28 }, true);
            yield return Shot("3-staging");
            strip.BeginCountdown();
            int frames = 0;
            float started = 0;
            bool shot = false;
            limit = Time.realtimeSinceStartup + 40;
            while (strip.Session.Phase != RacePhase.Finished && Time.realtimeSinceStartup < limit)
            {
                if (strip.Session.Phase == RacePhase.Running)
                {
                    if (frames++ == 0) started = Time.realtimeSinceStartup;
                    if (!shot && strip.Session.Simulation.DistanceM > 120) { shot = true; yield return Shot("4-race"); }
                }
                yield return null;
            }
            float fps = frames / Mathf.Max(0.001f, Time.realtimeSinceStartup - started);
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("5-results");
            var result = strip.Session.Result;
            var rival = strip.RivalResult;
            strip.Restart();
            yield return null;
            bool ok = result != null && _errors == 0 && strip.Session.Phase == RacePhase.Staging && GameSession.Garage.Credits >= 5100 && rival != null;
            File.WriteAllText(Path.Combine(_dir, "result.txt"),
                $"ok={ok} et={result?.ElapsedSeconds:0.000} trapKmh={result?.TrapSpeedMps * Units.MpsToKmh:0.0} errors={_errors} rivalEt={rival?.ElapsedSeconds:0.000} " +
                $"avgFps={fps:0} {Screen.width}x{Screen.height} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} gpu={SystemInfo.graphicsDeviceName}");
            Application.Quit(ok ? 0 : 1);
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return null;
        }
    }
}
#endif
