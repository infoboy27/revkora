using System;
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
        private const double MaxFrameSeconds = 0.25;

        [SerializeField] private VehicleDefinition vehicle;
        [SerializeField] private TireDefinition sportTire;
        [SerializeField] private Transform carAnchor;
        [SerializeField] private Camera raceCamera;
        [SerializeField] private Vector3 cameraOffset = new Vector3(5.2f, 2.1f, -6.5f);

        private DriverInput _input;
        private VehicleVisual _visual;
        private double _accumulator, _previousDistance;
        private bool _shiftUp, _shiftDown;
        private string _runId;
        private RacePhase _shownPhase = (RacePhase)(-1);

        private TextMeshProUGUI _speed, _gear, _rpm, _timer, _message, _hint, _torque, _resultText, _resultTitle, _reward;
        private Image _rpmFill;
        private GameObject _start, _touch, _results;
        private readonly Image[] _lights = new Image[RaceSession.CountdownLights + 1];

        public RaceSession Session { get; private set; }
        /// <summary>Automated tests replace player input through this hook.</summary>
        public Func<DriveInput> InputOverride { get; set; }

        private void Start()
        {
            Session = new RaceSession(GameSession.TunedSpec(vehicle, sportTire));
            _input = new DriverInput();
            _visual = Instantiate(vehicle.prefab, carAnchor, false).GetComponent<VehicleVisual>();
            _runId = Guid.NewGuid().ToString("N");
            BuildHud();
            Present();
        }

        private void OnDestroy() => _input?.Dispose();

        public void BeginCountdown() => Session.StartCountdown();

        public void Restart()
        {
            Session.Restart();
            _runId = Guid.NewGuid().ToString("N");
            _accumulator = _previousDistance = 0;
            _shiftUp = _shiftDown = false;
        }

        private void Update()
        {
            _shiftUp |= _input.ShiftUpPressed;
            _shiftDown |= _input.ShiftDownPressed;
            if (_input.ConfirmPressed)
            {
                if (Session.Phase == RacePhase.Staging) BeginCountdown();
                else if (Session.Phase == RacePhase.Finished || Session.Phase == RacePhase.FalseStart) Restart();
            }

            _accumulator += Math.Min(Time.deltaTime, MaxFrameSeconds);
            while (_accumulator >= DragSimulation.TickSeconds)
            {
                _accumulator -= DragSimulation.TickSeconds;
                _previousDistance = Session.Simulation.DistanceM;
                Session.Tick(ReadInput(), InputOverride == null && _input.Brake);
                _shiftUp = _shiftDown = false;
            }
            Present();
        }

        private DriveInput ReadInput()
        {
            if (InputOverride != null) return InputOverride();
            var spec = vehicle;
            bool auto = GameSession.Garage.Data.automaticShift && Session.Phase == RacePhase.Running
                && !Session.Simulation.IsShifting && Session.Simulation.EngineRpm >= spec.redlineRpm;
            return new DriveInput { Throttle = _input.Throttle, ShiftUp = _shiftUp || auto, ShiftDown = _shiftDown };
        }

        private void Present()
        {
            var sim = Session.Simulation;
            float alpha = (float)(_accumulator / DragSimulation.TickSeconds);
            float z = Session.Phase == RacePhase.Running
                ? Mathf.Lerp((float)_previousDistance, (float)sim.DistanceM, alpha) : (float)sim.DistanceM;
            carAnchor.localPosition = new Vector3(carAnchor.localPosition.x, 0, z);
            _visual.SetDistance(z);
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

            if (Session.Phase == RacePhase.Countdown)
                _message.text = Strings.Get("ready", RaceSession.CountdownLights + 1 - Session.LightsLit);
            else if (Session.Phase == RacePhase.Running)
                _message.text = sim.DistanceM < 20 ? Strings.Get("go") : "";
            if (Session.Phase != _shownPhase) PhaseChanged();
        }

        private void PhaseChanged()
        {
            _shownPhase = Session.Phase;
            bool ended = _shownPhase == RacePhase.Finished || _shownPhase == RacePhase.FalseStart;
            _start.SetActive(_shownPhase == RacePhase.Staging);
            _hint.gameObject.SetActive(_shownPhase == RacePhase.Staging || _shownPhase == RacePhase.Countdown);
            _touch.SetActive(!ended);
            _results.SetActive(ended);
            if (_shownPhase == RacePhase.Staging || ended) _message.text = "";
            if (_shownPhase == RacePhase.FalseStart)
            {
                _resultTitle.text = Strings.Get("false_start");
                _resultTitle.color = Brand.Red;
                _resultText.text = _reward.text = "";
            }
            if (_shownPhase != RacePhase.Finished) return;

            var r = Session.Result;
            bool best = GameSession.Garage.RecordRun(_runId, r.ElapsedSeconds);
            _resultTitle.text = Strings.Get(best ? "record" : "finish");
            _resultTitle.color = Brand.Green;
            _resultText.text = Strings.Get("result", Strings.Time(r.ElapsedSeconds),
                r.ReactionSeconds.ToString("0.000") + " s", r.TrapSpeedMps * Units.MpsToKmh);
            _reward.text = Strings.Get("reward", Garage.GarageService.ValidRunReward);
        }

        private void BuildHud()
        {
            var ui = UiFactory.Canvas("StripUI");
            var tree = UiFactory.Panel(ui, "Lights", new Rect(0.4f, 0.88f, 0.2f, 0.08f), Brand.Carbon).transform;
            for (int i = 0; i < _lights.Length; i++)
                _lights[i] = UiFactory.Panel(tree, "Light" + i, new Rect(0.04f + i * 0.24f, 0.15f, 0.2f, 0.7f), Brand.Asphalt);
            _message = UiFactory.Text(ui, "Message", new Rect(0.25f, 0.68f, 0.5f, 0.17f), 90, Brand.Ice, TextAlignmentOptions.Center, FontStyles.Bold);

            var dash = UiFactory.Panel(ui, "Dash", new Rect(0.28f, 0.03f, 0.44f, 0.22f), Brand.Carbon).transform;
            var bar = UiFactory.Panel(dash, "RpmBar", new Rect(0.04f, 0.78f, 0.92f, 0.13f), Brand.Asphalt).transform;
            _rpmFill = UiFactory.Panel(bar, "Fill", new Rect(0, 0, 0, 1), Brand.Orange);
            UiFactory.Panel(bar, "Redline", new Rect(vehicle.redlineRpm / vehicle.limiterRpm, 0, 0.006f, 1), Brand.Red);
            _speed = UiFactory.Text(dash, "Speed", new Rect(0.04f, 0.1f, 0.36f, 0.62f), 84, Brand.Ice, style: FontStyles.Bold);
            _gear = UiFactory.Text(dash, "Gear", new Rect(0.42f, 0.1f, 0.14f, 0.62f), 96, Brand.Orange, TextAlignmentOptions.Center, FontStyles.Bold);
            _timer = UiFactory.Text(dash, "Timer", new Rect(0.58f, 0.4f, 0.38f, 0.34f), 48, Brand.Ice, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            _rpm = UiFactory.Text(dash, "Rpm", new Rect(0.58f, 0.08f, 0.19f, 0.3f), 24, Brand.Ice, TextAlignmentOptions.MidlineRight);
            _torque = UiFactory.Text(dash, "Torque", new Rect(0.78f, 0.08f, 0.18f, 0.3f), 24, Brand.Ice, TextAlignmentOptions.MidlineRight);

            _touch = UiFactory.Child(ui, "Touch", new Rect(0, 0, 1, 1)).gameObject;
            UiFactory.Hold(_touch.transform, "Brake", new Rect(0.02f, 0.04f, 0.12f, 0.2f), Strings.Get("brake"), v => _input.TouchBrake = v);
            UiFactory.Hold(_touch.transform, "Throttle", new Rect(0.86f, 0.04f, 0.12f, 0.26f), Strings.Get("throttle"), v => _input.TouchThrottle = v);
            UiFactory.Hold(_touch.transform, "ShiftUp", new Rect(0.75f, 0.17f, 0.09f, 0.13f), "+", v => _shiftUp |= v);
            UiFactory.Hold(_touch.transform, "ShiftDown", new Rect(0.75f, 0.04f, 0.09f, 0.11f), "-", v => _shiftDown |= v);

            var startLabel = UiFactory.Button(ui, "Start", new Rect(0.4f, 0.4f, 0.2f, 0.12f), BeginCountdown, true);
            startLabel.text = Strings.Get("start");
            _start = startLabel.transform.parent.gameObject;
            _hint = UiFactory.Text(ui, "Hint", new Rect(0.15f, 0.27f, 0.7f, 0.06f), 28, Brand.Ice, TextAlignmentOptions.Center);
            _hint.text = Strings.Get("staging");

            _results = UiFactory.Panel(ui, "Results", new Rect(0.3f, 0.28f, 0.4f, 0.56f), Brand.Carbon).gameObject;
            var t = _results.transform;
            _resultTitle = UiFactory.Text(t, "Title", new Rect(0.06f, 0.78f, 0.88f, 0.18f), 60, Brand.Green, TextAlignmentOptions.Center, FontStyles.Bold);
            _resultText = UiFactory.Text(t, "Values", new Rect(0.1f, 0.4f, 0.8f, 0.36f), 38, Brand.Ice);
            _reward = UiFactory.Text(t, "Reward", new Rect(0.1f, 0.28f, 0.8f, 0.1f), 34, Brand.Orange);
            UiFactory.Button(t, "Again", new Rect(0.06f, 0.06f, 0.5f, 0.18f), Restart, true).text = Strings.Get("restart");
            UiFactory.Button(t, "Back", new Rect(0.6f, 0.06f, 0.34f, 0.18f), () => SceneManager.LoadScene(SceneNames.Garage)).text = Strings.Get("back");
        }
    }
}
