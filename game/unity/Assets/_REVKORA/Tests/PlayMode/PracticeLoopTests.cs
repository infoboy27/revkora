using System.Collections;
using System.IO;
using NUnit.Framework;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.UI;
using UnityEngine;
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

        [UnityTest]
        public IEnumerator FullRunFinishesRewardsAndRestarts()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = Object.FindFirstObjectByType<StripController>();
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 } : default;
            strip.BeginCountdown();
            Time.timeScale = 8;
            float limit = Time.realtimeSinceStartup + 30;
            while (strip.Session.Phase != RacePhase.Finished && Time.realtimeSinceStartup < limit) yield return null;
            yield return null;
            Assert.AreEqual(RacePhase.Finished, strip.Session.Phase);
            Assert.AreEqual(5100, GameSession.Garage.Credits);
            Assert.AreEqual(strip.Session.Result.ElapsedSeconds, GameSession.Garage.Data.bestElapsedSeconds);
            Assert.NotNull(GameObject.Find("Results"));
            strip.Restart();
            yield return null;
            Assert.AreEqual(RacePhase.Staging, strip.Session.Phase);
            Assert.Less(strip.Session.Simulation.DistanceM, 0.001);
        }
    }
}
