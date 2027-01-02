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
            // For measurements: a lower render scale tells GPU limits from display waits.
            if (float.TryParse(Argument("rvkScale"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float scale))
                ((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)QualitySettings.renderPipeline).renderScale = scale;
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

        /// <summary>Repeats garage and race for the given minutes; one CSV row per lap shows drift in speed or memory.</summary>
        private IEnumerator Soak(float minutes)
        {
            string file = Path.Combine(_dir, "soak.csv");
            File.WriteAllText(file, "minute,avgFps,p95Ms,over25ms,frames,gpuMs,allocatedMB,reservedMB,errors\n");
            float start = Time.realtimeSinceStartup;
            var timing = new FrameTiming[1];
            while (Time.realtimeSinceStartup - start < minutes * 60)
            {
                yield return SceneManager.LoadSceneAsync(SceneNames.Garage);
                yield return new WaitForSecondsRealtime(6);
                yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
                yield return null;
                var strip = FindFirstObjectByType<StripController>();
                strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                    ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false)
                    : (new DriveInput { Throttle = 0.28 }, true);
                strip.BeginCountdown();
                var frames = new List<float>();
                float total = 0;
                double gpu = 0;
                int timed = 0;
                float limit = Time.realtimeSinceStartup + 60;
                while (strip != null && strip.Session.Phase != RacePhase.Finished && Time.realtimeSinceStartup < limit)
                {
                    frames.Add(Time.unscaledDeltaTime);
                    total += Time.unscaledDeltaTime;
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { timed++; gpu += timing[0].gpuFrameTime; }
                    yield return null;
                }
                if (strip == null || strip.Session.Phase != RacePhase.Finished) _errors++;
                frames.Sort();
                const float mb = 1f / (1 << 20);
                File.AppendAllText(file, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0:0.0},{1:0.0},{2:0.0},{3},{4},{5:0.0},{6:0.0},{7:0.0},{8}\n", (Time.realtimeSinceStartup - start) / 60, frames.Count / total,
                    frames[(int)(frames.Count * 0.95f)] * 1000, frames.FindAll(f => f > 0.025f).Count, frames.Count, gpu / Math.Max(1, timed),
                    UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() * mb, UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() * mb, _errors));
                yield return new WaitForSecondsRealtime(2);
            }
            File.WriteAllText(Path.Combine(_dir, "result.txt"), $"ok={_errors == 0} soakMinutes={minutes} errors={_errors}");
            Application.Quit(_errors == 0 ? 0 : 1);
        }

        private IEnumerator Start()
        {
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) _errors++; };
            if (float.TryParse(Argument("rvkSoak"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float minutes))
            {
                yield return Soak(minutes);
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("1-boot");
            float limit = Time.realtimeSinceStartup + 20;
            while (SceneManager.GetActiveScene().name != SceneNames.Garage && Time.realtimeSinceStartup < limit) yield return null;
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("2-garage");

            var garage = FindFirstObjectByType<GarageController>();
            garage.StepCar(1);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("10-kairo-r6");
            garage.StepCar(1);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("11-vektor-aster");
            garage.StepCar(1);
            garage.ShowStyle(true);
            GameSession.Garage.EditStyle(c => { c.paint = StyleOptions.Paints[9]; c.plate = "JFM-27"; c.rimColor = StyleOptions.Rims[1]; });
            GameSession.Garage.SetFlag("do");
            garage.Style.Open(StylePanel.Tab.Paint);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("15-style-paint");
            garage.Style.Open(StylePanel.Tab.Wheels);
            garage.Style.PreviewWheels("turbine");
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Shot("16-style-wheels");
            garage.Style.Open(StylePanel.Tab.Plate);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Shot("17-style-plate");
            garage.ShowStyle(false);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("18-garage-styled");
            garage.ShowUpgrades(true);
            garage.Upgrades.Select(Tuning.UpgradeSlot.Turbo);
            garage.Upgrades.Preview(2);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("8-upgrades");
            garage.Upgrades.Apply();
            bool upgrades = GameSession.Garage.Equipped(Tuning.UpgradeSlot.Turbo)?.level == 2 && GameSession.Garage.Credits == 2600;
            garage.Upgrades.StartPull();
            yield return new WaitForSecondsRealtime(4f);
            upgrades &= garage.Upgrades.Pulling && garage.Upgrades.OnDyno;
            yield return Shot("9-dyno");
            yield return new WaitForSecondsRealtime(4);
            upgrades &= !garage.Upgrades.Pulling && !garage.Upgrades.OnDyno;
            foreach (var id in new[] { "kairo_r6", "vektor_aster" })
            {
                garage.StepCar(1);
                garage.ShowUpgrades(true);
                garage.Upgrades.StartPull();
                yield return new WaitForSecondsRealtime(3f);
                yield return Shot("9-dyno-" + id);
            }
            garage.StepCar(1);
            garage.ShowUpgrades(true);
            garage.Upgrades.Select(Tuning.UpgradeSlot.Turbo);
            // The timed race below runs the stock car, so its result stays comparable between builds.
            garage.Upgrades.Preview(0);
            garage.Upgrades.Apply();
            long credits = GameSession.Garage.Credits;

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
            yield return Shot("19-finish");
            float total = 0;
            foreach (float f in frames) total += f;
            frames.Sort();
            float fps = frames.Count / Mathf.Max(0.001f, total);
            float p95 = frames.Count > 0 ? frames[(int)(frames.Count * 0.95f)] * 1000 : 0;
            int late = frames.FindAll(f => f > 0.025f).Count;
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("5-results");
            var result = strip.Session.Result;
            var outcome = strip.Outcome;
            string firstRival = strip.Rival.Car.Id;
            double rivalEt = strip.RivalResult?.ElapsedSeconds ?? 0;
            // Second race: a test drive of the coupe with dial-ins and a handicap start.
            GameSession.Garage.SelectCar("kairo_r6");
            GameSession.Garage.Data.raceClass = (int)RaceClass.Bracket;
            float loading = Time.realtimeSinceStartup;
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            loading = Time.realtimeSinceStartup - loading;
            strip = FindFirstObjectByType<StripController>();
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false)
                : (new DriveInput { Throttle = 0.28 }, true);
            strip.BeginCountdown();
            limit = Time.realtimeSinceStartup + 40;
            while (strip.Session.LightsLit < 2 && Time.realtimeSinceStartup < limit) yield return null;
            yield return Shot("12-bracket-lights");
            while (strip.Session.Simulation.DistanceM < 60 && Time.realtimeSinceStartup < limit) yield return null;
            yield return Shot("13-bracket-race");
            while (strip.Session.Phase != RacePhase.Finished && Time.realtimeSinceStartup < limit) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("14-bracket-results");
            string bracket = $"bracketEt={strip.Session.Result?.ElapsedSeconds:0.000} bracketRival={strip.Rival.Car.Id} {strip.Outcome?.reason} stripLoad={loading:0.00}";
            if (strip.Session.Result == null) _errors++;
            strip.Restart();
            yield return null;
            bool staged = strip.Session.Phase == RacePhase.Staging;
            // Cup: enter, look at the bracket, race one round and see the trophy shelf.
            GameSession.Garage.SelectCar("kairo_c1");
            GameSession.Garage.Data.raceClass = (int)RaceClass.Street;
            yield return SceneManager.LoadSceneAsync(SceneNames.Garage);
            yield return null;
            garage = FindFirstObjectByType<GarageController>();
            garage.ShowCup(true);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("20-cup-entry");
            float drawing = Time.realtimeSinceStartup;
            bool cup = GameSession.EnterCup(20270102) && GameSession.Cup != null;
            drawing = Time.realtimeSinceStartup - drawing;
            garage.Cups.Refresh();
            yield return Shot("21-cup-bracket");
            GameSession.CupRequested = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            strip = FindFirstObjectByType<StripController>();
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false)
                : (new DriveInput { Throttle = 0.28 }, true);
            var finalDrive = strip.InputOverride;
            strip.InputOverride = () => (new DriveInput(), false);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("25-intro");
            strip.InputOverride = finalDrive;
            strip.BeginCountdown();
            limit = Time.realtimeSinceStartup + 40;
            while (strip.Session.Phase != RacePhase.Finished && Time.realtimeSinceStartup < limit) yield return null;
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("22-cup-round");
            cup &= strip.Outcome != null && (strip.Outcome.Value.playerWins ? GameSession.Garage.Data.cup.round == 1 : !GameSession.Garage.InCup);
            // Jump to the final with the same seed, to see a title being won.
            GameSession.Garage.LeaveCup();
            cup &= GameSession.EnterCup(20270102);
            GameSession.Garage.Data.cup.round = Cup.Rounds - 1;
            GameSession.CupRequested = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            strip = FindFirstObjectByType<StripController>();
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false)
                : (new DriveInput { Throttle = 0.28 }, true);
            strip.BeginCountdown();
            limit = Time.realtimeSinceStartup + 40;
            while (strip.Session.Phase != RacePhase.Finished && Time.realtimeSinceStartup < limit) yield return null;
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("26-champion");
            cup &= GameSession.Garage.Car.trophies.Count == 1 && FindFirstObjectByType<Celebration>().TrophyShown;
            GameSession.EnterCup(20270102);
            GameSession.Garage.Data.cup.round = 1;
            // Screenshot only: trophies written by hand into the temporary save.
            for (int i = 0; i < 6; i++) GameSession.Garage.Car.trophies.Add(new Persistence.TrophySave { raceClass = i, tier = i, count = 1 });
            yield return SceneManager.LoadSceneAsync(SceneNames.Garage);
            yield return null;
            FindFirstObjectByType<GarageController>().ShowCup(true);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("23-cup-semifinal");
            FindFirstObjectByType<GarageController>().ShowCup(false);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("24-trophies");
            bracket += $" cup={cup} cupDraw={drawing:0.00}";
            bool ok = staged && cup && tutorial && upgrades && result != null && _errors == 0 && GameSession.Garage.Credits >= credits + 100 && outcome != null;
            File.WriteAllText(Path.Combine(_dir, "result.txt"),
                $"ok={ok} tutorial={tutorial} upgrades={upgrades} et={result?.ElapsedSeconds:0.000} trapKmh={result?.TrapSpeedMps * Units.MpsToKmh:0.0} errors={_errors} rival={firstRival} rivalEt={rivalEt:0.000} {outcome?.reason} {bracket} " +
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
