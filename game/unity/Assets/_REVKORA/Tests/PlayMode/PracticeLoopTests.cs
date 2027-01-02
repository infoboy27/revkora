using System.Linq;
using System.Collections;
using System.IO;
using NUnit.Framework;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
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
        public IEnumerator UpgradesPreviewBuyInstallAndRunTheDyno()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Garage);
            yield return null;
            void Click(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            bool Enabled(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().interactable;
            Click("OpenUpgrades");
            Assert.IsNull(GameObject.Find("Race"));
            Click("SlotTurbo");
            Assert.IsFalse(Enabled("Action"), "stock is already installed");
            Click("Level2");
            Assert.AreEqual(5000, GameSession.Garage.Credits, "a preview is free");
            Click("Action");
            Assert.AreEqual(2600, GameSession.Garage.Credits);
            Click("SlotEngine");
            Click("Level2");
            Click("Action");
            Click("SlotWeight");
            Click("Level2");
            Click("Action");
            Click("SlotTransmission");
            Click("Level2");
            Assert.IsFalse(Enabled("Action"), "not enough credits");
            Click("Dyno");
            var panel = Object.FindFirstObjectByType<UpgradePanel>();
            Assert.IsTrue(panel.Pulling);
            var car = Object.FindFirstObjectByType<Revkora.Vehicles.VehicleVisual>().transform;
            var home = car.parent;
            yield return Until(() => panel.OnDyno, 3);
            yield return new WaitForSecondsRealtime(0.5f);
            Transform Wheel(string id) => car.Find(id);
            Assert.AreEqual(0.434f, Wheel("wheel_FL").position.y, 0.03f, "driven wheels rest on the rollers");
            Assert.AreEqual(0.2f, Wheel("wheel_RL").position.y, 0.03f, "the free axle stays on the floor");
            var still = Wheel("wheel_RL").localRotation;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(still, Wheel("wheel_RL").localRotation);
            Time.timeScale = 8;
            yield return Until(() => !panel.Pulling, 5);
            Assert.AreEqual(home, car.parent);
            Assert.AreEqual(Vector3.zero, car.localPosition);
            Time.timeScale = 1;
            Click("CloseUpgrades");
            Assert.NotNull(GameObject.Find("Race"));
            StringAssert.Contains("1008 kg", GameObject.Find("Specs").GetComponent<TMPro.TextMeshProUGUI>().text);
        }

        [UnityTest]
        public IEnumerator PaintWheelsPlateAndFlagShowOnTheCarAndFollowItToTheStrip()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Garage);
            yield return null;
            void Click(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            var style = Object.FindFirstObjectByType<Revkora.Vehicles.VehicleStyle>();
            Mesh Tire() => style.transform.Find("wheel_FL").GetComponentInChildren<MeshFilter>().sharedMesh;
            var factory = Tire();
            var stock = style.PaintColor;
            Assert.IsFalse(style.FlagShown);
            Click("OpenStyle");
            Click("Paint9");
            Assert.AreNotEqual(stock, style.PaintColor);
            Material Paint() => style.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).First(m => m.name.Contains("paint"));
            Assert.AreEqual("REVKORA/CarPaint", Paint().shader.name);
            Assert.IsTrue(Paint().shader.isSupported);
            Click("Finish2");
            Assert.AreEqual(0, Paint().GetFloat("_ClearCoatMask"), "matte paint has no coat");
            Click("Finish0");
            Assert.AreEqual(1, Paint().GetFloat("_DetailAlbedoMapScale"), "metallic paint has flakes");

            Click("TabWheels");
            Click("Wheel1");
            Assert.AreNotEqual(factory, Tire(), "trying a design on shows it");
            Assert.AreEqual(5000, GameSession.Garage.Credits);
            Click("TabPaint");
            Assert.AreEqual(factory, Tire(), "a design that was not bought goes back");
            Click("TabWheels");
            Click("Wheel1");
            Click("BuyWheels");
            Assert.AreEqual(4600, GameSession.Garage.Credits);

            Click("TabPlate");
            GameObject.Find("PlateInput").GetComponent<TMPro.TMP_InputField>().onEndEdit.Invoke("jfm-27");
            Click("FlagNext");
            Assert.AreEqual("JFM-27", style.PlateText);
            Assert.IsTrue(style.FlagShown);
            Assert.NotNull(GameObject.Find("Flag Banner"));
            var paint = style.PaintColor;
            Click("CloseStyle");
            Assert.NotNull(GameObject.Find("Race"));

            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            style = GameObject.Find("Car Anchor").GetComponentInChildren<Revkora.Vehicles.VehicleStyle>();
            Assert.AreEqual(("JFM-27", paint), (style.PlateText, style.PaintColor));
            Rect Area(string name)
            {
                var c = new Vector3[4];
                ((RectTransform)GameObject.Find(name).transform).GetWorldCorners(c);
                return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
            }
            var boxes = new[] { "Versus", "RivalLights", "Lights", "HintBox", "Start", "Tachometer", "Dash", "Brake", "Throttle", "ShiftUp", "ShiftDown" };
            for (int i = 0; i < boxes.Length; i++)
                for (int j = i + 1; j < boxes.Length; j++)
                    Assert.IsFalse(Area(boxes[i]).Overlaps(Area(boxes[j])), boxes[i] + " covers " + boxes[j]);
            Assert.AreNotEqual(factory, Tire());
            var rival = GameObject.Find("Rival Anchor").GetComponentInChildren<Revkora.Vehicles.VehicleStyle>();
            Assert.IsTrue(rival.FlagShown);
            Assert.AreNotEqual(style.PlateText, rival.PlateText);
        }

        [UnityTest]
        public IEnumerator CupRunsFromEntryToTheNextRoundOrBackToTheGarage()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Garage);
            yield return null;
            void Click(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.IsNull(GameObject.Find("Trophy Shelf"));
            Click("OpenCup");
            Click("CupRace");
            Assert.IsTrue(GameSession.Garage.InCup);
            Assert.NotNull(GameObject.Find("Slot0_7"));
            Click("CloseCup");
            Assert.IsFalse(GameObject.Find("OpenUpgrades").GetComponent<UnityEngine.UI.Button>().interactable);
            Click("OpenCup");
            Click("CupRace");
            yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Strip, 5);
            yield return null;
            var strip = Object.FindFirstObjectByType<StripController>();
            Assert.AreEqual(GameSession.Cup.Opponent(0).Seed, strip.Rival.Seed);
            var view = Camera.main.transform;
            var car = GameObject.Find("Car Anchor").transform;
            Assert.Greater(view.position.z, car.position.z, "the strip opens on the front of the car");
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false) : (new DriveInput { Throttle = 0.28 }, true);
            strip.BeginCountdown();
            Time.timeScale = 8;
            yield return Until(() => strip.Session.Phase == RacePhase.Finished, 20);
            yield return null;
            Time.timeScale = 1;
            bool won = strip.Outcome.Value.playerWins;
            Assert.AreEqual(won, GameSession.Garage.InCup);
            if (won)
            {
                yield return Until(() => view.position.z > car.position.z + 5, 5);
                Assert.Greater(Object.FindFirstObjectByType<ParticleSystem>().particleCount, 0);
                strip.Restart();
                yield return null;
                Assert.AreEqual(GameSession.Cup.Opponent(1).Seed, strip.Rival.Seed);
                // Accelerating without the brake is a false start, and that ends the cup.
                strip.InputOverride = () => (new DriveInput { Throttle = 1 }, false);
                strip.BeginCountdown();
                yield return Until(() => view.position.z < car.position.z - 7, 2);
                yield return Until(() => strip.Session.Phase == RacePhase.FalseStart, 5);
                yield return null;
            }
            if (!GameSession.Garage.InCup)
            {
                Assert.IsNull(GameObject.Find("Back"));
                Click("Again");
                yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Garage, 5);
            }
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

        private static void Mouse(string button, bool down, float height = 0.9f)
        {
            var go = GameObject.Find(button);
            var corners = new Vector3[4];
            ((RectTransform)go.transform).GetWorldCorners(corners);
            var e = new ExtendedPointerEventData(EventSystem.current)
            {
                pointerId = 1, pointerType = UIPointerType.MouseOrPen,
                position = new Vector2((corners[0].x + corners[2].x) / 2, Mathf.Lerp(corners[0].y, corners[1].y, height))
            };
            if (down) ExecuteEvents.Execute(go, e, ExecuteEvents.pointerDownHandler);
            else ExecuteEvents.Execute(go, e, ExecuteEvents.pointerUpHandler);
        }

        [UnityTest]
        public IEnumerator OneMousePointerCanStageAndLaunchInTheTutorial()
        {
            GameSession.TutorialRequested = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = Object.FindFirstObjectByType<StripController>();
            Mouse("Brake", true);
            Mouse("Brake", false);
            yield return Until(() => strip.Guide.Step == TutorialStep.Revs, 2);
            Mouse("Throttle", true, 0.28f * HoldButton.FullTravelHeight);
            yield return Until(() => strip.Session.Phase == RacePhase.Running, 8);
            Assert.AreEqual(0, strip.Session.Simulation.DistanceM);
            Mouse("Throttle", false);
            Mouse("Throttle", true);
            yield return Until(() => strip.Session.Simulation.DistanceM > 3, 5);
            Assert.IsFalse(GameObject.Find("Brake").GetComponent<HoldButton>().Latched);
        }

        [UnityTest]
        public IEnumerator KeyboardStagesLaunchesAndShifts()
        {
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior;
            var routing = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
                yield return null;
                var strip = Object.FindFirstObjectByType<StripController>();
                var sim = strip.Session.Simulation;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space, Key.S));
                yield return new WaitForSecondsRealtime(1.5f);
                Assert.AreEqual(2500, sim.EngineRpm, 250);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space, Key.S, Key.R));
                yield return Until(() => strip.Session.Phase == RacePhase.Running, 5);
                // Full throttle with the brake still held: the car waits and the screen says why.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space, Key.W));
                yield return new WaitForSecondsRealtime(1.2f);
                Assert.AreEqual(0, sim.DistanceM);
                StringAssert.Contains(Revkora.Core.Strings.Get("release_brake"), GameObject.Find("Message").GetComponent<TMPro.TextMeshProUGUI>().text);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return Until(() => sim.DistanceM > 3, 5);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.E));
                yield return Until(() => sim.Gear == 2, 3);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = routing;
            }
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
            Assert.AreEqual(0, GameSession.Garage.Car.bestElapsedSeconds);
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
        public IEnumerator ShowroomClassesAndABracketHandicapWorkTogether()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Garage);
            yield return null;
            void Click(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            bool Enabled(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().interactable;
            for (int i = 0; i < (int)RaceClass.Muscle; i++) Click("ClassNext");
            Assert.IsFalse(Enabled("Race"), "the stock hatchback is not a muscle car");
            Click("CarNext");
            Assert.AreEqual("kairo_r6", GameSession.Vehicle.id);
            Assert.IsTrue(Enabled("Race"));
            Assert.IsFalse(Enabled("BuyCar"), "5,000 GC are not enough");
            Assert.IsFalse(Enabled("OpenUpgrades"));
            for (int i = (int)RaceClass.Muscle; i > (int)RaceClass.Bracket; i--) Click("ClassPrev");
            double dial = GameSession.DialIn(GameSession.MatchSeconds());
            Click("DialUp");
            Assert.AreEqual(dial + 0.05, GameSession.DialIn(GameSession.MatchSeconds()), 1e-6);

            yield return SceneManager.LoadSceneAsync(SceneNames.Strip);
            yield return null;
            var strip = Object.FindFirstObjectByType<StripController>();
            strip.InputOverride = () => strip.Session.Phase == RacePhase.Running
                ? (new DriveInput { Throttle = 1, ShiftUp = strip.Session.Simulation.EngineRpm >= 6500 }, false)
                : (new DriveInput { Throttle = 0.28 }, true);
            strip.BeginCountdown();
            Time.timeScale = 8;
            yield return Until(() => strip.Session.Phase == RacePhase.Finished, 30);
            yield return null;
            Time.timeScale = 1;
            Assert.IsTrue(strip.Outcome.HasValue);
            Assert.AreEqual(5000, GameSession.Garage.Credits, "a test drive pays nothing");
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
            Assert.AreEqual(strip.Outcome.Value.playerWins ? 5150 : 5100, GameSession.Garage.Credits);
            Assert.AreEqual(strip.Session.Result.ElapsedSeconds, GameSession.Garage.Car.bestElapsedSeconds);
            Assert.NotNull(GameObject.Find("Results"));
            strip.Restart();
            yield return null;
            Assert.AreEqual(RacePhase.Staging, strip.Session.Phase);
            Assert.Less(strip.Session.Simulation.DistanceM, 0.001);
        }
    }
}
