using System.Collections;
using System.IO;
using NUnit.Framework;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Revkora.Tests.PlayMode
{
    public class PracticeLoopTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Application.temporaryCachePath, "playmode-test.json");
            Clean();
            GameSession.SavePathOverride = _path;
            GameSession.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            GameSession.SavePathOverride = null;
            GameSession.Reset();
            Clean();
        }

        private void Clean()
        {
            foreach (var s in new[] { "", ".bak", ".tmp" }) File.Delete(_path + s);
        }

        [UnityTest]
        public IEnumerator BootOpensGarage()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot);
            float limit = Time.realtimeSinceStartup + 10;
            while (SceneManager.GetActiveScene().name != SceneNames.Garage && Time.realtimeSinceStartup < limit) yield return null;
            yield return null;
            Assert.AreEqual(SceneNames.Garage, SceneManager.GetActiveScene().name);
            Assert.NotNull(GameObject.Find("GarageUI"));
        }

        private static void Touch(string button, int finger, bool down, float height = 0.9f)
        {
            var go = GameObject.Find(button);
            var e = new PointerEventData(EventSystem.current) { pointerId = finger };
            var corners = new Vector3[4];
            ((RectTransform)go.transform).GetWorldCorners(corners);
            e.position = new Vector2((corners[0].x + corners[2].x) / 2, Mathf.Lerp(corners[0].y, corners[1].y, height));
            if (down) ExecuteEvents.Execute(go, e, ExecuteEvents.pointerDownHandler);
            else ExecuteEvents.Execute(go, e, ExecuteEvents.pointerUpHandler);
        }

        private static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < limit) yield return null;
            Assert.IsTrue(done(), "timed out");
        }

        [UnityTest]
        public IEnumerator TouchPedalsWorkTogetherAndPauseFreezesTheRun()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = Object.FindFirstObjectByType<StripController>();
            var sim = strip.Session.Simulation;
            Touch("Brake", 1, true);
            Touch("Throttle", 2, true, 0.28f * HoldButton.FullTravelHeight);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(2500, sim.EngineRpm, 250);
            Touch("Throttle", 2, false);
            Touch("Throttle", 2, true);
            strip.BeginCountdown();
            if (strip.Paused) strip.SetPaused(false);
            yield return Until(() => strip.Session.Phase == RacePhase.Running, 5);
            Assert.Greater(sim.EngineRpm, 3000);
            Assert.AreEqual(0, sim.DistanceM);

            Touch("Brake", 1, false);
            yield return Until(() => sim.DistanceM > 3, 5);
            Touch("Throttle", 3, true);
            Touch("Throttle", 2, false);
            yield return Until(() => sim.DistanceM > 8, 5);
            Assert.Greater(sim.EngineTorqueNm, 0);
            Touch("ShiftUp", 4, true);
            Touch("ShiftUp", 4, false);
            yield return Until(() => sim.Gear == 2, 2);

            strip.SetPaused(true);
            double distance = sim.DistanceM, clock = strip.Session.ElapsedSeconds;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(distance, sim.DistanceM);
            Assert.AreEqual(clock, strip.Session.ElapsedSeconds);
            strip.SetPaused(false);
            yield return Until(() => sim.DistanceM > distance, 2);

            GameObject.Find("Throttle").GetComponent<HoldButton>().Release();
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(0, sim.EngineTorqueNm);
        }

        [UnityTest]
        public IEnumerator TutorialTeachesByTouchThenOpensANormalRun()
        {
            GameSession.TutorialRequested = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = Object.FindFirstObjectByType<StripController>();
            var sim = strip.Session.Simulation;
            strip.BeginCountdown();
            Assert.AreEqual(RacePhase.Staging, strip.Session.Phase);
            Assert.IsNull(GameObject.Find("Start"));
            Assert.IsNull(GameObject.Find("Rival Anchor"));

            Touch("Brake", 1, true);
            yield return Until(() => strip.Guide.Step == TutorialStep.Revs, 2);
            Assert.NotNull(GameObject.Find("RevBand"));
            Touch("Throttle", 2, true, 0.28f * HoldButton.FullTravelHeight);
            yield return Until(() => strip.Session.Phase == RacePhase.Countdown, 5);
            yield return Until(() => strip.Session.Phase == RacePhase.Running, 5);
            if (strip.Paused) strip.SetPaused(false);
            Touch("Throttle", 2, false);
            Touch("Throttle", 2, true);
            Touch("Brake", 1, false);
            yield return Until(() => strip.Guide.Holding, 8);
            double distance = sim.DistanceM, clock = strip.Session.ElapsedSeconds;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(distance, sim.DistanceM);
            Assert.AreEqual(clock, strip.Session.ElapsedSeconds);
            Touch("ShiftUp", 4, true);
            Touch("ShiftUp", 4, false);
            yield return Until(() => sim.Gear == 2 && strip.Guide.Step == TutorialStep.Drive, 2);

            strip.InputOverride = () => (new DriveInput { Throttle = 1, ShiftUp = sim.EngineRpm >= 6500 }, false);
            Time.timeScale = 8;
            yield return Until(() => strip.Session.Phase == RacePhase.Finished, 20);
            yield return null;
            Time.timeScale = 1;
            Assert.AreEqual(5000, GameSession.Garage.Credits);
            Assert.AreEqual(0, GameSession.Garage.Data.bestElapsedSeconds);
            Assert.IsTrue(GameSession.Garage.Data.tutorialDone);

            strip.InputOverride = () => (new DriveInput(), true);
            strip.Restart();
            yield return null;
            Assert.IsNull(strip.Guide);
            Assert.IsNull(GameObject.Find("Tutorial"));
            Assert.NotNull(GameObject.Find("Start"));
            Assert.NotNull(GameObject.Find("Rival Anchor"));
            strip.BeginCountdown();
            Assert.AreEqual(RacePhase.Countdown, strip.Session.Phase);
        }

        [UnityTest]
        public IEnumerator TutorialRepeatsAfterAFalseStartAndCanBeSkipped()
        {
            GameSession.TutorialRequested = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = Object.FindFirstObjectByType<StripController>();
            strip.InputOverride = () => (new DriveInput { Throttle = 0.28 }, strip.Session.Phase == RacePhase.Staging);
            yield return Until(() => strip.Session.Phase == RacePhase.FalseStart, 5);
            strip.InputOverride = () => (new DriveInput(), false);
            strip.Restart();
            yield return null;
            Assert.AreEqual(TutorialStep.Brake, strip.Guide.Step);
            Assert.NotNull(GameObject.Find("Tutorial"));
            strip.SkipTutorial();
            yield return null;
            Assert.IsNull(GameObject.Find("Tutorial"));
            Assert.NotNull(GameObject.Find("Start"));
            Assert.IsTrue(GameSession.Garage.Data.tutorialDone);
        }

        [UnityTest]
        public IEnumerator FullRunFinishesRewardsAndRestarts()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = Object.FindFirstObjectByType<StripController>();
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false)
                : (new DriveInput { Throttle = 0.28 }, true);
            strip.BeginCountdown();
            Time.timeScale = 8;
            float limit = Time.realtimeSinceStartup + 30;
            while (strip.Session.Phase != RacePhase.Finished && Time.realtimeSinceStartup < limit) yield return null;
            yield return null;
            Assert.AreEqual(RacePhase.Finished, strip.Session.Phase);
            Assert.NotNull(strip.RivalResult);
            Assert.AreEqual(RivalDriver.PlayerWins(strip.Session.Result, strip.RivalResult) ? 5150 : 5100, GameSession.Garage.Credits);
            Assert.AreEqual(strip.Session.Result.ElapsedSeconds, GameSession.Garage.Data.bestElapsedSeconds);
            Assert.NotNull(GameObject.Find("Results"));
            strip.Restart();
            yield return null;
            Assert.AreEqual(RacePhase.Staging, strip.Session.Phase);
            Assert.Less(strip.Session.Simulation.DistanceM, 0.001);
        }
    }
}
