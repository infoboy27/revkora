using System;
using Revkora.Audio;
using Revkora.Core;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Revkora.UI
{
    /// <summary>Feeds fixed ticks to RaceSession and presents the result. Frame rate never changes timing.</summary>
    public sealed class StripController : MonoBehaviour
    {
        private const float RivalLaneX = -2.4f;
        private const int RivalColorSlots = 8;
        private const float LaunchThrottle = 0.5f, StallHintSeconds = 0.8f;

        [SerializeField] private VehicleDefinition vehicle;
        [SerializeField] private Transform carAnchor;
        [SerializeField] private Camera raceCamera;
        [SerializeField] private Vector3 cameraOffset = new Vector3(5.2f, 2.1f, -6.5f);

        private DriverInput _input;
        private VehicleVisual _visual;
        private readonly FixedTickClock _clock = new FixedTickClock();
        private double _previousDistance, _previousRivalDistance;
        private bool _paused;
        private float _throttle, _stalledSeconds, _shiftSeconds, _boost;
        private bool _brake;
        private int _shownLights, _shownGear = 1, _rivalSeed;
        private RivalDriver _rival;
        private Transform _rivalAnchor;
        private VehicleVisual _rivalVisual;
        private CarAudio _audio;
        private string _runId;
        private RacePhase _shownPhase = (RacePhase)(-1);

        private TextMeshProUGUI _speed, _gear, _rpm, _timer, _message, _hint, _torque, _resultText, _resultTitle, _reward, _pauseLabel, _again, _tutorialStep, _tutorialText;
        private Image _rpmFill;
        private GameObject _start, _touch, _results, _pause, _tutorial, _revBand;
        private HoldButton _brakeButton, _throttleButton, _shiftButton;
        private (TutorialStep step, bool shift, bool overRevving)? _shownTutorial;
        private readonly Image[] _lights = new Image[RaceSession.CountdownLights + 1];

        public RaceSession Session { get; private set; }
        public bool Paused => _paused;
        public RaceResult RivalResult { get; private set; }
        /// <summary>Null outside the tutorial.</summary>
        public TutorialGuide Guide { get; private set; }
        /// <summary>Automated runs replace player input and the launch brake through this hook.</summary>
        public Func<(DriveInput drive, bool brake)> InputOverride { get; set; }

        private void Start()
        {
            var spec = GameSession.TunedSpec(vehicle);
            _shiftSeconds = (float)spec.ShiftDelaySeconds;
            _boost = GameSession.Boost;
            Session = new RaceSession(spec);
            _input = new DriverInput();
            _visual = Instantiate(vehicle.prefab, carAnchor, false).GetComponent<VehicleVisual>();
            _rivalAnchor = new GameObject("Rival Anchor").transform;
            _rivalAnchor.position = new Vector3(RivalLaneX, 0, 0);
            _rivalVisual = Instantiate(vehicle.prefab, _rivalAnchor, false).GetComponent<VehicleVisual>();
            PaintRival();
            _audio = new GameObject("Car Audio", typeof(AudioSource)).AddComponent<CarAudio>();
            NewRun();
            BuildHud();
            if (GameSession.TutorialRequested)
                Guide = new TutorialGuide(vehicle.redlineRpm * 0.97, vehicle.limiterRpm, vehicle.gearRatios.Length, GameSession.Garage.Data.automaticShift);
            GameSession.TutorialRequested = false;
            _rivalAnchor.gameObject.SetActive(Guide == null);
            Present();
        }

        private void OnDestroy() => _input?.Dispose();

        public void BeginCountdown()
        {
            // The tutorial starts the countdown itself once the car is staged.
            if (Guide != null || _paused || Session.Phase != RacePhase.Staging) return;
            Session.StartCountdown();
            _rival.Session.StartCountdown();
        }

        private void NewRun()
        {
            _runId = Guid.NewGuid().ToString("N");
            _rivalSeed = UnityEngine.Random.Range(0, int.MaxValue);
            // The rival drives the stock car; tuning is the player's advantage in this sandbox.
            _rival = new RivalDriver(vehicle.ToSpec(), _rivalSeed);
            RivalResult = null;
            _clock.Reset();
            _previousDistance = _previousRivalDistance = 0;
            _input.Timeline.Flush();
        }

        private void PaintRival()
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", Brand.Orange);
            foreach (var r in _rivalVisual.GetComponentsInChildren<Renderer>(true))
                for (int i = 0; i < Mathf.Min(RivalColorSlots, r.sharedMaterials.Length); i++)
                    if (r.sharedMaterials[i] != null && r.sharedMaterials[i].name.Contains("paint")) r.SetPropertyBlock(block, i);
        }

        /// <summary>Freezes car and clock together. Losing focus or a long stall must not decide a race.</summary>
        public void SetPaused(bool paused)
        {
            if (paused && Session.Phase != RacePhase.Countdown && Session.Phase != RacePhase.Running) return;
            _paused = paused;
            _pause.SetActive(paused);
            _input.Timeline.Flush();
        }

        private void OnApplicationFocus(bool focused) { if (!focused && Session != null && InputOverride == null) SetPaused(true); }
        private void OnApplicationPause(bool paused) { if (paused && Session != null && InputOverride == null) SetPaused(true); }

        public void Restart()
        {
            SetPaused(false);
            if (Guide != null && Session.Phase == RacePhase.Finished) EndTutorial();
            Guide?.Restart();
            Session.Restart();
            NewRun();
        }

        /// <summary>Leaves the tutorial for a normal practice run. Skipping also counts as seen.</summary>
        public void SkipTutorial()
        {
            if (Guide == null) return;
            EndTutorial();
            Restart();
        }

        private void EndTutorial()
        {
            Guide = null;
            _rivalAnchor.gameObject.SetActive(true);
            // Staging to staging is not a phase change, so force the HUD to refresh.
            _shownPhase = (RacePhase)(-1);
            if (GameSession.Garage.Data.tutorialDone) return;
            GameSession.Garage.Data.tutorialDone = true;
            GameSession.Garage.Save();
        }

        private void Update()
        {
            if (_input.ConfirmPressed)
            {
                if (_paused) SetPaused(false);
                else if (Session.Phase == RacePhase.Staging) BeginCountdown();
                else if (Session.Phase == RacePhase.Finished || Session.Phase == RacePhase.FalseStart) Restart();
            }

            // Unscaled time is not clamped by Time.maximumDeltaTime, so slow frames are not silently shortened.
            int ticks = _paused ? 0 : _clock.Advance(Time.unscaledDeltaTime * Time.timeScale);
            if (ticks < 0) { SetPaused(true); ticks = 0; }
            if (_paused) _input.Timeline.Flush();
            double lastTick = Time.realtimeSinceStartupAsDouble - _clock.Alpha * DragSimulation.TickSeconds;
            for (int i = 0; i < ticks; i++)
            {
                _previousDistance = Session.Simulation.DistanceM;
                _previousRivalDistance = _rival.Session.Simulation.DistanceM;
                var (drive, brake) = ReadInput(lastTick - (ticks - 1 - i) * DragSimulation.TickSeconds);
                _throttle = (float)drive.Throttle;
                _brake = brake;
                if (Guide != null && Guide.Holding && !drive.ShiftUp) continue;
                Session.Tick(drive, brake);
                if (Guide != null) Guide.Observe(Session, brake);
                else _rival.Tick();
            }
            // With a mouse the brake stays latched; accelerating on green lets it go.
            bool waiting = Session.Phase == RacePhase.Running && Session.Simulation.DistanceM <= 0;
            if (waiting && _throttle >= LaunchThrottle) _brakeButton.Unlatch();
            _stalledSeconds = waiting && !_paused ? _stalledSeconds + Time.unscaledDeltaTime : 0;
            Present();
        }

        private (DriveInput, bool) ReadInput(double tickTime)
        {
            if (InputOverride != null) return InputOverride();
            var (drive, brake) = _input.Timeline.Sample(tickTime);
            drive.ShiftUp |= GameSession.Garage.Data.automaticShift && Session.Phase == RacePhase.Running
                && !Session.Simulation.IsShifting && Session.Simulation.EngineRpm >= vehicle.redlineRpm;
            return (drive, brake);
        }

        private void Present()
        {
            var sim = Session.Simulation;
            float alpha = (float)_clock.Alpha;
            float z = Session.Phase == RacePhase.Running
                ? Mathf.Lerp((float)_previousDistance, (float)sim.DistanceM, alpha) : (float)sim.DistanceM;
            carAnchor.localPosition = new Vector3(carAnchor.localPosition.x, 0, z);
            _visual.SetDistance(z);
            var rivalSim = _rival.Session.Simulation;
            float rz = Mathf.Lerp((float)_previousRivalDistance, (float)rivalSim.DistanceM, alpha);
            _rivalAnchor.localPosition = new Vector3(RivalLaneX, 0, rz);
            _rivalVisual.SetDistance(rz);
            PresentAudio(sim);
            raceCamera.transform.position = carAnchor.position + cameraOffset;
            raceCamera.transform.LookAt(carAnchor.position + new Vector3(0, 0.8f, 1.5f));

            _speed.text = $"{sim.SpeedMps * Units.MpsToKmh:0}<size=40%> km/h</size>";
            _gear.text = sim.Gear.ToString();
            _rpm.text = $"{sim.EngineRpm:0} rpm";
            _torque.text = sim.WheelSpin ? Strings.Get("spin") : $"{sim.EngineTorqueNm:0} N·m";
            _torque.color = sim.WheelSpin ? Brand.Red : Brand.Ice;
            _timer.text = Session.ElapsedSeconds.ToString("0.000");
            float rev = Mathf.Clamp01((float)sim.EngineRpm / vehicle.limiterRpm);
            _rpmFill.rectTransform.anchorMax = new Vector2(rev, 1);
            _rpmFill.color = sim.EngineRpm >= vehicle.redlineRpm ? Brand.Red : Brand.Orange;

            bool green = Session.Phase == RacePhase.Running || Session.Phase == RacePhase.Finished;
            for (int i = 0; i < RaceSession.CountdownLights; i++)
                _lights[i].color = i < Session.LightsLit ? Brand.Orange : Brand.Asphalt;
            _lights[RaceSession.CountdownLights].color =
                green ? Brand.Green : Session.Phase == RacePhase.FalseStart ? Brand.Red : Brand.Asphalt;

            if (Guide != null) PresentTutorial();
            else if (Session.Phase == RacePhase.Countdown)
                _message.text = Strings.Get("ready", RaceSession.CountdownLights + 1 - Session.LightsLit);
            else if (Session.Phase == RacePhase.Running)
                _message.text = _stalledSeconds > StallHintSeconds ? Strings.Get(_brake ? "release_brake" : "accelerate") : sim.DistanceM < 20 ? Strings.Get("go") : "";
            else if (Session.Phase == RacePhase.Staging)
                PresentStagingHint();
            if (Session.Phase != _shownPhase) PhaseChanged();
        }

        /// <summary>Revving before the lights are on does nothing by itself, so say what is missing.</summary>
        private void PresentStagingHint()
        {
            bool needsLights = _throttle >= LaunchThrottle;
            string key = needsLights ? "start_lights" : "staging";
            if (Application.isMobilePlatform) key += "_touch";
            _hint.text = Strings.Get(key);
            _hint.color = needsLights ? Brand.Orange : Brand.Ice;
        }

        private void PresentTutorial()
        {
            bool overRevving = Guide.Step == TutorialStep.Revs && Session.Simulation.EngineRpm > TutorialGuide.MaxStagingRpm;
            var now = (Guide.Step, Guide.ShiftNow, overRevving);
            if (_shownTutorial == now) return;
            if (Guide.ShiftNow) _audio.Synth.Beep(990);
            _gear.color = Guide.ShiftNow ? Brand.Green : Brand.Orange;
            _shownTutorial = now;
            var step = Guide.Step;
            string key = Guide.Holding ? "tut_hold" : overRevving ? "tut_over" : step switch
            {
                TutorialStep.Brake => "tut_brake",
                TutorialStep.Revs => "tut_revs",
                TutorialStep.Countdown => "tut_countdown",
                TutorialStep.Launch => "tut_launch",
                TutorialStep.Shift => "tut_shift",
                _ => GameSession.Garage.Data.automaticShift ? "tut_drive_auto" : "tut_drive"
            };
            if (Application.isMobilePlatform && Strings.Has(key + "_touch")) key += "_touch";
            _tutorialText.text = Strings.Get(key);
            _tutorialStep.text = Strings.Get("tut_step", Mathf.Min((int)step, (int)TutorialStep.Drive) + 1, (int)TutorialStep.Done);
            _revBand.SetActive(step == TutorialStep.Revs);
            _brakeButton.Highlight(step <= TutorialStep.Countdown);
            _throttleButton.Highlight(step == TutorialStep.Revs || step == TutorialStep.Launch);
            _shiftButton.Highlight(Guide.ShiftNow);
        }

        private void PresentAudio(DragSimulation sim)
        {
            bool ended = Session.Phase == RacePhase.Finished || Session.Phase == RacePhase.FalseStart;
            _audio.Synth.Set(ended ? vehicle.idleRpm : (float)sim.EngineRpm, ended || sim.IsShifting ? 0 : _throttle,
                !ended && sim.WheelSpin, _paused ? 0 : GameSession.Garage.Data.volume, _boost);
            if (Session.LightsLit > _shownLights) _audio.Synth.Beep(660);
            _shownLights = Session.LightsLit;
            if (sim.Gear != _shownGear && Session.Phase == RacePhase.Running) _audio.Synth.Shift(_shiftSeconds);
            _shownGear = sim.Gear;
        }

        private void PhaseChanged()
        {
            _shownPhase = Session.Phase;
            bool ended = _shownPhase == RacePhase.Finished || _shownPhase == RacePhase.FalseStart;
            _tutorial.SetActive(Guide != null && !ended);
            if (Guide == null)
            {
                _shownTutorial = null;
                _gear.color = Brand.Orange;
                _revBand.SetActive(false);
                foreach (var b in new[] { _brakeButton, _throttleButton, _shiftButton }) b.Highlight(false);
            }
            _again.text = Strings.Get(Guide != null && _shownPhase == RacePhase.Finished ? "tut_race" : "restart");
            _start.SetActive(Guide == null && _shownPhase == RacePhase.Staging);
            _hint.transform.parent.gameObject.SetActive(Guide == null && (_shownPhase == RacePhase.Staging || _shownPhase == RacePhase.Countdown));
            _touch.SetActive(!ended);
            _results.SetActive(ended);
            if (_shownPhase == RacePhase.Staging || ended) _message.text = "";
            if (_shownPhase == RacePhase.Running) _audio.Synth.Beep(1320);
            if (_shownPhase == RacePhase.FalseStart)
            {
                _audio.Synth.Beep(220);
                _resultTitle.text = Strings.Get("false_start");
                _resultTitle.color = Brand.Red;
                _resultText.text = Strings.Get("tut_false");
                _reward.text = "";
            }
            if (_shownPhase != RacePhase.Finished) return;

            if (Guide != null)
            {
                // Assisted runs give no credits and set no record.
                _resultTitle.text = Strings.Get("tut_done");
                _resultTitle.color = Brand.Green;
                var run = Session.Result;
                _resultText.text = Strings.Get("tut_result", run.ReactionSeconds, run.ElapsedSeconds)
                    + (Guide.TimedShifts > 0 ? "\n" + Strings.Get("tut_shifts", Guide.GoodShifts, Guide.TimedShifts) : "")
                    + "\n" + Strings.Get("tut_tip_" + Guide.Advice(run));
                _reward.text = "";
                GameSession.Garage.Data.tutorialDone = true;
                GameSession.Garage.Save();
                return;
            }

            var r = Session.Result;
            RivalResult = RivalDriver.Simulate(vehicle.ToSpec(), _rivalSeed);
            bool won = RivalDriver.PlayerWins(r, RivalResult);
            bool best = GameSession.Garage.RecordRun(_runId, r.ElapsedSeconds, won);
            _resultTitle.text = Strings.Get(won ? "win" : "lose");
            _resultTitle.color = won ? Brand.Green : Brand.Red;
            _resultText.text = Strings.Get("result", Strings.Time(r.ElapsedSeconds),
                r.ReactionSeconds.ToString("0.000") + " s", r.TrapSpeedMps * Units.MpsToKmh)
                + "\n" + Strings.Get("rival", Strings.Time(RivalResult.ElapsedSeconds), RivalResult.ReactionSeconds.ToString("0.000"));
            _reward.text = Strings.Get("reward", won ? Garage.GarageService.WinReward : Garage.GarageService.ValidRunReward)
                + (best ? "   " + Strings.Get("record") : "");
        }

        private void BuildHud()
        {
            var ui = UiFactory.Canvas("StripUI");
            var tree = UiFactory.Card(ui, "Lights", new Rect(0.4f, 0.88f, 0.2f, 0.08f)).transform;
            for (int i = 0; i < _lights.Length; i++)
                _lights[i] = UiFactory.Panel(tree, "Light" + i, new Rect(0.04f + i * 0.24f, 0.1f, 0.2f, 0.8f), Brand.Asphalt);
            foreach (var light in _lights) UiFactory.Skin(light, "lamp").preserveAspect = true;
            _message = UiFactory.Text(ui, "Message", new Rect(0.25f, 0.68f, 0.5f, 0.17f), 90, Brand.Ice, TextAlignmentOptions.Center, FontStyles.Bold);

            var dash = UiFactory.Card(ui, "Dash", new Rect(0.28f, 0.03f, 0.44f, 0.22f)).transform;
            var bar = UiFactory.Panel(dash, "RpmBar", new Rect(0.04f, 0.78f, 0.92f, 0.13f), Brand.Asphalt).transform;
            _rpmFill = UiFactory.Panel(bar, "Fill", new Rect(0, 0, 0, 1), Brand.Orange);
            var band = Brand.Green;
            band.a = 0.55f;
            float limiter = vehicle.limiterRpm;
            _revBand = UiFactory.Panel(bar, "RevBand", new Rect((float)TutorialGuide.MinStagingRpm / limiter, 0,
                (float)(TutorialGuide.MaxStagingRpm - TutorialGuide.MinStagingRpm) / limiter, 1), band).gameObject;
            _revBand.SetActive(false);
            UiFactory.Panel(bar, "Redline", new Rect(vehicle.redlineRpm / vehicle.limiterRpm, 0, 0.006f, 1), Brand.Red);
            _speed = UiFactory.Text(dash, "Speed", new Rect(0.04f, 0.1f, 0.36f, 0.62f), 84, Brand.Ice, style: FontStyles.Bold);
            _gear = UiFactory.Text(dash, "Gear", new Rect(0.42f, 0.1f, 0.14f, 0.62f), 96, Brand.Orange, TextAlignmentOptions.Center, FontStyles.Bold);
            _timer = UiFactory.Text(dash, "Timer", new Rect(0.58f, 0.4f, 0.38f, 0.34f), 48, Brand.Ice, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            _rpm = UiFactory.Text(dash, "Rpm", new Rect(0.58f, 0.08f, 0.19f, 0.3f), 24, Brand.Ice, TextAlignmentOptions.MidlineRight);
            _torque = UiFactory.Text(dash, "Torque", new Rect(0.78f, 0.08f, 0.18f, 0.3f), 24, Brand.Ice, TextAlignmentOptions.MidlineRight);

            _touch = UiFactory.Child(ui, "Touch", new Rect(0, 0, 1, 1)).gameObject;
            _brakeButton = UiFactory.Hold(_touch.transform, "Brake", new Rect(0.02f, 0.04f, 0.12f, 0.2f), Strings.Get("brake"), "pedal_brake", (v, t) => _input.TouchBrake(v > 0, t));
            _brakeButton.LatchesForMouse = true;
            _throttleButton = UiFactory.Hold(_touch.transform, "Throttle", new Rect(0.86f, 0.04f, 0.12f, 0.36f), Strings.Get("throttle"), "pedal_gas", _input.TouchThrottle, true);
            _shiftButton = UiFactory.Hold(_touch.transform, "ShiftUp", new Rect(0.75f, 0.17f, 0.09f, 0.13f), null, "paddle_up", (v, t) => { if (v > 0) _input.Timeline.Shift(t, true); });
            UiFactory.Hold(_touch.transform, "ShiftDown", new Rect(0.75f, 0.04f, 0.09f, 0.11f), null, "paddle_down", (v, t) => { if (v > 0) _input.Timeline.Shift(t, false); });

            var startLabel = UiFactory.Button(ui, "Start", new Rect(0.4f, 0.68f, 0.2f, 0.12f), BeginCountdown, true);
            startLabel.text = Strings.Get("start");
            _start = startLabel.transform.parent.gameObject;
            var hintBox = UiFactory.Card(ui, "HintBox", new Rect(0.17f, 0.265f, 0.56f, 0.105f));
            _hint = UiFactory.Text(hintBox.transform, "Hint", new Rect(0.02f, 0.06f, 0.96f, 0.88f), 30, Brand.Ice, TextAlignmentOptions.Center);
            _hint.text = Strings.Get(Application.isMobilePlatform ? "staging_touch" : "staging");

            _tutorial = UiFactory.Card(ui, "Tutorial", new Rect(0.2f, 0.67f, 0.6f, 0.18f)).gameObject;
            _tutorialStep = UiFactory.Text(_tutorial.transform, "Step", new Rect(0.03f, 0.68f, 0.6f, 0.26f), 28, Brand.Orange, style: FontStyles.Bold);
            _tutorialText = UiFactory.Text(_tutorial.transform, "Text", new Rect(0.03f, 0.06f, 0.76f, 0.62f), 38, Brand.Ice);
            UiFactory.Button(_tutorial.transform, "Skip", new Rect(0.82f, 0.18f, 0.155f, 0.64f), SkipTutorial).text = Strings.Get("skip");

            _results = UiFactory.Card(ui, "Results", new Rect(0.3f, 0.28f, 0.4f, 0.56f)).gameObject;
            var t = _results.transform;
            _resultTitle = UiFactory.Text(t, "Title", new Rect(0.06f, 0.78f, 0.88f, 0.18f), 60, Brand.Green, TextAlignmentOptions.Center, FontStyles.Bold);
            _resultText = UiFactory.Text(t, "Values", new Rect(0.1f, 0.4f, 0.8f, 0.36f), 38, Brand.Ice);
            _reward = UiFactory.Text(t, "Reward", new Rect(0.1f, 0.28f, 0.8f, 0.1f), 34, Brand.Orange);
            _again = UiFactory.Button(t, "Again", new Rect(0.06f, 0.06f, 0.5f, 0.18f), Restart, true);
            UiFactory.Button(t, "Back", new Rect(0.6f, 0.06f, 0.34f, 0.18f), () => SceneManager.LoadScene(SceneNames.Garage)).text = Strings.Get("back");

            _pause = UiFactory.Card(ui, "Pause", new Rect(0.35f, 0.38f, 0.3f, 0.34f)).gameObject;
            _pauseLabel = UiFactory.Text(_pause.transform, "Title", new Rect(0.06f, 0.55f, 0.88f, 0.35f), 56, Brand.Ice, TextAlignmentOptions.Center, FontStyles.Bold);
            _pauseLabel.text = Strings.Get("paused");
            UiFactory.Button(_pause.transform, "Resume", new Rect(0.15f, 0.12f, 0.7f, 0.32f), () => SetPaused(false), true).text = Strings.Get("resume");
            _pause.SetActive(false);
        }
    }
}
