using System;
using Revkora.Audio;
using Revkora.Core;
using Revkora.Garage;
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
        private const float LaunchThrottle = 0.5f, StallHintSeconds = 0.8f;

        [SerializeField] private StartTree tree;
        [SerializeField] private Transform carAnchor;
        [SerializeField] private Camera raceCamera;
        [SerializeField] private Celebration celebration;
        [SerializeField] private Vector3 cameraOffset = new Vector3(2.5f, 1.9f, -7.4f);

        private VehicleDefinition vehicle;
        private RivalEntry _entry;
        private RaceClass _class;
        private Cup _cup;
        private string _cupId;
        private int _round;
        private int _tier;
        private double _playerTarget, _rivalTarget, _playerDelay, _rivalDelay;
        private string _rivalId;
        private DriverInput _input;
        private RaceCamera _view;
        private VehicleVisual _visual;
        private readonly FixedTickClock _clock = new FixedTickClock();
        private double _previousDistance, _previousRivalDistance;
        private bool _paused;
        private float _throttle, _stalledSeconds, _shiftSeconds, _boost;
        private bool _brake;
        private int _shownLights, _shownGear = 1;
        private RivalDriver _rival;
        private Transform _rivalAnchor;
        private VehicleVisual _rivalVisual;
        private CarAudio _audio;
        private string _runId;
        private RacePhase _shownPhase = (RacePhase)(-1);

        private GameObject _back, _dash, _stats;
        private TextMeshProUGUI _speed, _gear, _rpm, _timer, _message, _hint, _torque, _resultText, _resultTitle, _statTime, _statReaction, _statSpeed, _margin, _reward, _pauseLabel, _again, _target, _versus, _tutorialStep, _tutorialText;
        private Tachometer _tachometer;
        private RawImage _rivalFlag;
        private GameObject _start, _touch, _results, _pause, _tutorial, _rivalLights;
        private HoldButton _brakeButton, _throttleButton, _shiftButton;
        private (TutorialStep step, bool shift, bool overRevving)? _shownTutorial;
        /// <summary>Two lanes, left first like the trackside tree.</summary>
        private readonly Image[] _lights = new Image[2 * (RaceSession.CountdownLights + 1)];

        public RaceSession Session { get; private set; }
        public bool Paused => _paused;
        public RaceResult RivalResult { get; private set; }
        public RivalEntry Rival => _entry;
        /// <summary>Set when the round has been decided.</summary>
        public (bool playerWins, RoundReason reason)? Outcome { get; private set; }
        /// <summary>Null outside the tutorial.</summary>
        public TutorialGuide Guide { get; private set; }
        /// <summary>Automated runs replace player input and the launch brake through this hook.</summary>
        public Func<(DriveInput drive, bool brake)> InputOverride { get; set; }

        private void Start()
        {
            if (GameSession.CupRequested && (_cup = GameSession.Cup) != null)
            {
                _cupId = GameSession.Garage.Data.cup.id;
                GameSession.Garage.SelectCar(GameSession.Garage.Data.cup.carId);
            }
            GameSession.CupRequested = false;
            vehicle = GameSession.Vehicle;
            _class = _cup?.Class ?? GameSession.Class;
            var spec = GameSession.TunedSpec(vehicle);
            _shiftSeconds = (float)spec.ShiftDelaySeconds;
            _boost = GameSession.Boost;
            Session = new RaceSession(spec);
            _input = new DriverInput();
            _view = new RaceCamera(raceCamera, cameraOffset);
            _visual = Instantiate(vehicle.prefab, carAnchor, false).GetComponent<VehicleVisual>();
            _visual.GetComponent<VehicleStyle>().Apply(StyleOptions.Player());
            _rivalAnchor = new GameObject("Rival Anchor").transform;
            _rivalAnchor.position = new Vector3(RivalLaneX, 0, 0);
            _audio = new GameObject("Car Audio", typeof(AudioSource)).AddComponent<CarAudio>();
            _audio.Synth.Cylinders(vehicle.cylinders);
            BuildHud();
            NewRun();
            if (GameSession.TutorialRequested)
                Guide = new TutorialGuide(vehicle.redlineRpm * 0.97, vehicle.limiterRpm, vehicle.gearRatios.Length, GameSession.Garage.Data.automaticShift);
            GameSession.TutorialRequested = false;
            _rivalAnchor.gameObject.SetActive(Guide == null);
            if (Guide == null) _view.PlayIntro();
            Present();
        }

        private void OnDestroy() => _input?.Dispose();

        public void BeginCountdown()
        {
            // The tutorial starts the countdown itself once the car is staged.
            if (Guide != null || _paused || Session.Phase != RacePhase.Staging) return;
            _view.Skip();
            var lights = RaceRules.Tree(_class);
            Session.StartCountdown(lights, _playerDelay);
            _rival.Session.StartCountdown(lights, _rivalDelay);
        }

        private void NewRun()
        {
            _runId = Guid.NewGuid().ToString("N");
            ChooseRival(UnityEngine.Random.Range(0, int.MaxValue));
            RivalResult = null;
            Outcome = null;
            _clock.Reset();
            _previousDistance = _previousRivalDistance = 0;
            _input.Timeline.Flush();
            celebration.Stop();
            _view.Chase();
        }

        /// <summary>Same class and time category as the player; the handicap comes only from the class rules.</summary>
        private void ChooseRival(int seed)
        {
            double time = _cup?.PlayerSeconds ?? GameSession.MatchSeconds();
            _round = GameSession.Garage.Data.cup.round;
            _tier = TimeCategory.For(time);
            _entry = _cup?.Opponent(_round) ?? Matchmaker.Find(_class, time, Array.ConvertAll(VehicleCatalog.Default.vehicles, GameSession.Entry), PartCatalog.Default.parts, seed);
            _rival = new RivalDriver(_entry.Spec, _entry.Seed, _entry.Skill);
            _playerTarget = _rivalTarget = _playerDelay = _rivalDelay = 0;
            if (_class == RaceClass.Index) _playerTarget = _rivalTarget = RaceRules.IndexFor(time);
            if (_class == RaceClass.Bracket)
            {
                _playerTarget = GameSession.DialIn(GameSession.MatchSeconds());
                _rivalTarget = RivalDriver.DialIn(_entry.Spec, _entry.Seed, _entry.Skill, _entry.EstimatedSeconds);
                _playerDelay = Math.Max(0, _rivalTarget - _playerTarget);
                _rivalDelay = Math.Max(0, _playerTarget - _rivalTarget);
            }
            if (_rivalId != _entry.Car.Id)
            {
                _rivalId = _entry.Car.Id;
                if (_rivalVisual != null) Destroy(_rivalVisual.gameObject);
                _rivalVisual = Instantiate(VehicleCatalog.Default.Find(_rivalId).prefab, _rivalAnchor, false).GetComponent<VehicleVisual>();
            }
            string name = _cup != null ? GameSession.DriverName(_cup, _cup.OpponentSlot(_round)) : Strings.Get("driver_" + seed / 7 % GameSession.DriverNames);
            if (_cup != null) seed = _entry.Seed;
            var look = StyleOptions.Rival(seed, PlateText.Clean(name), _visual.GetComponent<VehicleStyle>().PaintColor);
            _rivalVisual.GetComponent<VehicleStyle>().Apply(look);
            _rivalFlag.texture = look.Flag;
            _versus.text = (_cup != null ? Strings.Get("cup_short", Strings.Get("class_" + _class), Strings.Get("round_" + _round)) : Strings.Get("class_" + _class)) + (_cup != null || RaceRules.HasBreakout(_class) ? "" : "  ·  " + Strings.Get("tier_" + _tier))
                + $"\n{name}  ·  {VehicleCatalog.Default.Find(_rivalId).displayName}  ·  {(_class == RaceClass.Bracket ? _rivalTarget : _entry.EstimatedSeconds):0.00} s";
            _target.text = _playerTarget > 0 ? Strings.Get(_class == RaceClass.Index ? "hud_index" : "hud_dial", _playerTarget) : "";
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
            if (_cup != null && !GameSession.Garage.InCup)
            {
                SceneManager.LoadScene(SceneNames.Garage);
                return;
            }
            if (Guide != null && Session.Phase == RacePhase.Finished) EndTutorial();
            Guide?.Restart();
            Session.Restart();
            NewRun();
            // A new cup round brings a new rival, so introduce both cars again.
            if (_cup != null) _view.PlayIntro();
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
            // Staging with the pedals also ends the opening shot.
            if (_view.InIntro && (_throttle > 0 || _brake)) _view.Skip();
            _view.Present(carAnchor.position, _paused ? 0 : Time.unscaledDeltaTime);
            tree.Show(0, _rival.Session);
            tree.Show(1, Session);

            _speed.text = $"{UiFactory.Digits((sim.SpeedMps * Units.MpsToKmh).ToString("0"))}<size=40%> km/h</size>";
            _gear.text = sim.Gear.ToString();
            _rpm.text = $"{sim.EngineRpm:0} rpm";
            _tachometer.Show((float)sim.EngineRpm);
            _torque.text = sim.WheelSpin ? Strings.Get("spin") : $"{sim.EngineTorqueNm:0} N·m";
            _torque.color = sim.WheelSpin ? Brand.Red : Brand.Ice;
            _timer.text = UiFactory.Digits(Session.ElapsedSeconds.ToString("0.000"));
            ShowLights(0, _rival.Session);
            ShowLights(1, Session);

            if (Guide != null) PresentTutorial();
            else if (Session.Phase == RacePhase.Countdown)
                _message.text = Session.LightsLit > 0 ? Strings.Get("ready", RaceSession.CountdownLights + 1 - Session.LightsLit)
                    : _playerDelay > 0 ? Strings.Get("wait_handicap", _playerDelay) : Strings.Get("wait");
            else if (Session.Phase == RacePhase.Running)
                _message.text = _stalledSeconds > StallHintSeconds ? Strings.Get(_brake ? "release_brake" : "accelerate") : sim.DistanceM < 20 ? Strings.Get("go") : _rival.Session.Phase == RacePhase.FalseStart && sim.DistanceM < 150 ? Strings.Get("rival_red") : "";
            else if (Session.Phase == RacePhase.Staging)
                PresentStagingHint();
            if (Session.Phase != _shownPhase) PhaseChanged();
        }

        private void ShowLights(int lane, RaceSession session)
        {
            int first = lane * (RaceSession.CountdownLights + 1);
            for (int i = 0; i < RaceSession.CountdownLights; i++)
                _lights[first + i].color = i < session.LightsLit ? Brand.Orange : Brand.Asphalt;
            bool green = session.Phase == RacePhase.Running || session.Phase == RacePhase.Finished;
            _lights[first + RaceSession.CountdownLights].color = green ? Brand.Green : session.Phase == RacePhase.FalseStart ? Brand.Red : Brand.Asphalt;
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
            _tachometer.Band.SetActive(step == TutorialStep.Revs);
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
            _versus.transform.parent.gameObject.SetActive(Guide == null);
            _target.gameObject.SetActive(Guide == null);
            _rivalLights.SetActive(Guide == null);
            if (Guide == null)
            {
                _shownTutorial = null;
                _gear.color = Brand.Orange;
                _tachometer.Band.SetActive(false);
                foreach (var b in new[] { _brakeButton, _throttleButton, _shiftButton }) b.Highlight(false);
            }
            _again.text = Strings.Get(Guide != null && _shownPhase == RacePhase.Finished ? "tut_race" : "restart");
            _start.SetActive(Guide == null && _shownPhase == RacePhase.Staging);
            _hint.transform.parent.gameObject.SetActive(Guide == null && _shownPhase == RacePhase.Staging);
            _touch.SetActive(!ended);
            // The results repeat these numbers, and the view stays clear for the car.
            _dash.SetActive(!ended);
            _tachometer.gameObject.SetActive(!ended);
            _results.SetActive(ended);
            ShowStats(Guide == null && _shownPhase == RacePhase.Finished);
            if (_shownPhase == RacePhase.Staging || ended) _message.text = "";
            if (_shownPhase == RacePhase.Running) _audio.Synth.Beep(1320);
            if (_shownPhase == RacePhase.FalseStart)
            {
                _audio.Synth.Beep(220);
                _resultTitle.text = Strings.Get("false_start");
                _resultTitle.color = Brand.Red;
                _resultText.text = Strings.Get("tut_false");
                _reward.text = "";
                if (Guide == null)
                {
                    Decide();
                    _resultText.text = Strings.Get("foul", Session.FoulSeconds) + "\n" + Strings.Get(Outcome.Value.reason == RoundReason.BothRedLight
                        ? Outcome.Value.playerWins ? "both_red_win" : "both_red_lose" : "reason_PlayerRedLight");
                    SettleCup(Outcome.Value.playerWins);
                }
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
            Decide();
            bool won = Outcome.Value.playerWins;
            bool owned = GameSession.Garage.OwnsSelected;
            long winReward = TimeCategory.WinReward(_tier);
            bool best = GameSession.Garage.RecordRun(_runId, r.ElapsedSeconds, won, winReward);
            _resultTitle.text = Strings.Get(won ? "win" : "lose");
            _resultTitle.color = won ? Brand.Green : Brand.Red;
            _statTime.text = Strings.Get("stat_time", r.ElapsedSeconds);
            _statReaction.text = Strings.Get("stat_reaction", r.ReactionSeconds);
            _statSpeed.text = Strings.Get("stat_speed", r.TrapSpeedMps * Units.MpsToKmh);
            double margin = RivalResult == null ? 0 : _rivalDelay + RivalResult.ReactionSeconds + RivalResult.ElapsedSeconds - _playerDelay - r.ReactionSeconds - r.ElapsedSeconds;
            bool atLine = Outcome.Value.reason == RoundReason.FinishLine;
            _margin.text = atLine ? Strings.Get(won ? "margin_win" : "margin_lose", Math.Abs(margin)) : Strings.Get("reason_" + Outcome.Value.reason);
            _margin.color = won ? Brand.Green : Brand.Red;
            _resultText.text = (RivalResult == null ? Strings.Get("rival_foul") : Strings.Get("rival", Strings.Time(RivalResult.ElapsedSeconds), RivalResult.ReactionSeconds.ToString("0.000")))
                + (_playerTarget > 0 ? "\n" + _target.text : "");
            _reward.text = owned ? Strings.Get("reward", won ? winReward : GarageService.ValidRunReward) + (best ? "   " + Strings.Get("record") : "")
                : Strings.Get("test_result");
            bool champion = SettleCup(won);
            if (!won) return;
            _view.Celebrate();
            celebration.Play(carAnchor.position, champion ? _tier : -1, champion
                ? $"{vehicle.displayName}\n{Strings.Get("cup_plaque", Strings.Get("class_" + _class), Strings.Get("tier_" + _tier))}\n{DateTime.Now:yyyy-MM-dd}" : "", best && owned);
            _audio.Synth.Beep(champion ? 1760 : 1320);
        }

        /// <summary>One run decides each cup round, false starts included.</summary>
        private bool SettleCup(bool won)
        {
            if (_cup == null) return false;
            var g = GameSession.Garage;
            long prize = Cup.Prize(_cup.Tier, !g.WonCup((int)_cup.Class, _cup.Tier));
            bool champion = g.FinishCupRound(_cupId, _round, won, Cup.Rounds, prize);
            if (champion)
            {
                _resultTitle.text = Strings.Get("champion");
                _resultTitle.color = Brand.Orange;
                _reward.text += "   " + Strings.Get("cup_won", prize);
            }
            else
            {
                _resultTitle.text = Strings.Get(won ? "cup_through" : "cup_out");
                _resultTitle.color = won ? Brand.Green : Brand.Red;
            }
            _again.text = g.InCup ? Strings.Get("round_" + g.Data.cup.round) : Strings.Get("back");
            _back.SetActive(g.InCup);
            return champion;
        }

        /// <summary>Large numbers for a finished race; other endings only need text.</summary>
        private void ShowStats(bool on)
        {
            _stats.SetActive(on);
            _resultText.rectTransform.anchorMax = new Vector2(_resultText.rectTransform.anchorMax.x, on ? 0.47f : 0.8f);
        }

        private void Decide()
        {
            var rival = RivalDriver.SimulateRun(_entry.Spec, _entry.Seed, _entry.Skill);
            RivalResult = rival.Result;
            Outcome = Referee.Decide(LaneRun.From(Session, _playerTarget, _playerDelay), LaneRun.From(rival, _rivalTarget, _rivalDelay));
        }

        private void BuildHud()
        {
            var ui = UiFactory.Canvas("StripUI");
            for (int lane = 0; lane < 2; lane++)
            {
                // Same order as on the track: the rival on the left, the player on the right.
                var row = UiFactory.Card(ui, lane == 0 ? "RivalLights" : "Lights", new Rect(lane == 0 ? 0.345f : 0.505f, 0.885f, 0.15f, 0.085f)).transform;
                UiFactory.Text(row, "Lane", new Rect(0.05f, 0.66f, 0.9f, 0.3f), 22, lane == 0 ? Brand.Ice : Brand.Orange, TextAlignmentOptions.Center, FontStyles.Bold).text = Strings.Get(lane == 0 ? "lane_rival" : "lane_you");
                for (int i = 0; i <= RaceSession.CountdownLights; i++)
                {
                    var light = UiFactory.Skin(UiFactory.Panel(row, "Light" + i, new Rect(0.05f + i * 0.235f, 0.06f, 0.195f, 0.6f), Brand.Asphalt), "lamp");
                    light.preserveAspect = true;
                    _lights[lane * (RaceSession.CountdownLights + 1) + i] = light;
                }
                if (lane == 0) _rivalLights = row.gameObject;
            }
            var versus = UiFactory.Card(ui, "Versus", new Rect(0.02f, 0.86f, 0.31f, 0.11f)).transform;
            _versus = UiFactory.Text(versus, "Text", new Rect(0.04f, 0.08f, 0.74f, 0.84f), 26, Brand.Ice);
            _rivalFlag = UiFactory.Child(versus, "Flag", new Rect(0.81f, 0.22f, 0.15f, 0.56f)).gameObject.AddComponent<RawImage>();
            _rivalFlag.raycastTarget = false;
            _target = UiFactory.Text(ui, "Target", new Rect(0.72f, 0.88f, 0.26f, 0.08f), 42, Brand.Orange, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            _message = UiFactory.Text(ui, "Message", new Rect(0.04f, 0.72f, 0.46f, 0.13f), 76, Brand.Ice, TextAlignmentOptions.Center, FontStyles.Bold);

            var dash = UiFactory.Card(ui, "Dash", new Rect(0.335f, 0.04f, 0.4f, 0.15f)).transform;
            _dash = dash.gameObject;
            _tachometer = Tachometer.Create(ui, new Rect(0.175f, 0.03f, 0.14f, 0.25f), vehicle.redlineRpm, vehicle.limiterRpm,
                new Vector2((float)TutorialGuide.MinStagingRpm, (float)TutorialGuide.MaxStagingRpm));
            _gear = _tachometer.Gear;
            _speed = UiFactory.Text(dash, "Speed", new Rect(0.05f, 0.1f, 0.45f, 0.8f), 72, Brand.Ice, style: FontStyles.Bold);
            _timer = UiFactory.Text(dash, "Timer", new Rect(0.56f, 0.46f, 0.4f, 0.44f), 46, Brand.Ice, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            _rpm = UiFactory.Text(dash, "Rpm", new Rect(0.5f, 0.1f, 0.23f, 0.32f), 24, Brand.Ice, TextAlignmentOptions.MidlineRight);
            _torque = UiFactory.Text(dash, "Torque", new Rect(0.74f, 0.1f, 0.22f, 0.32f), 24, Brand.Ice, TextAlignmentOptions.MidlineRight);

            _touch = UiFactory.Child(ui, "Touch", new Rect(0, 0, 1, 1)).gameObject;
            _brakeButton = UiFactory.Hold(_touch.transform, "Brake", new Rect(0.02f, 0.04f, 0.12f, 0.2f), Strings.Get("brake"), "pedal_brake", (v, t) => _input.TouchBrake(v > 0, t));
            _brakeButton.LatchesForMouse = true;
            _throttleButton = UiFactory.Hold(_touch.transform, "Throttle", new Rect(0.86f, 0.04f, 0.12f, 0.36f), Strings.Get("throttle"), "pedal_gas", _input.TouchThrottle, true);
            _shiftButton = UiFactory.Hold(_touch.transform, "ShiftUp", new Rect(0.75f, 0.17f, 0.09f, 0.13f), null, "paddle_up", (v, t) => { if (v > 0) _input.Timeline.Shift(t, true); });
            UiFactory.Hold(_touch.transform, "ShiftDown", new Rect(0.75f, 0.04f, 0.09f, 0.11f), null, "paddle_down", (v, t) => { if (v > 0) _input.Timeline.Shift(t, false); });

            var startLabel = UiFactory.Button(ui, "Start", new Rect(0.62f, 0.615f, 0.2f, 0.12f), BeginCountdown, true);
            startLabel.text = Strings.Get("start");
            _start = startLabel.transform.parent.gameObject;
            var hintBox = UiFactory.Card(ui, "HintBox", new Rect(0.16f, 0.745f, 0.68f, 0.105f));
            _hint = UiFactory.Text(hintBox.transform, "Hint", new Rect(0.02f, 0.06f, 0.96f, 0.88f), 30, Brand.Ice, TextAlignmentOptions.Center);
            _hint.text = Strings.Get(Application.isMobilePlatform ? "staging_touch" : "staging");

            _tutorial = UiFactory.Card(ui, "Tutorial", new Rect(0.2f, 0.67f, 0.6f, 0.18f)).gameObject;
            _tutorialStep = UiFactory.Text(_tutorial.transform, "Step", new Rect(0.03f, 0.68f, 0.6f, 0.26f), 28, Brand.Orange, style: FontStyles.Bold);
            _tutorialText = UiFactory.Text(_tutorial.transform, "Text", new Rect(0.03f, 0.06f, 0.76f, 0.62f), 38, Brand.Ice);
            UiFactory.Button(_tutorial.transform, "Skip", new Rect(0.82f, 0.18f, 0.155f, 0.64f), SkipTutorial).text = Strings.Get("skip");

            _results = UiFactory.Card(ui, "Results", new Rect(0.53f, 0.23f, 0.44f, 0.6f)).gameObject;
            var t = _results.transform;
            _stats = UiFactory.Child(t, "Stats", new Rect(0.07f, 0.48f, 0.86f, 0.34f)).gameObject;
            _statTime = UiFactory.Text(_stats.transform, "Time", new Rect(0, 0.3f, 0.56f, 0.7f), 92, Brand.Ice, style: FontStyles.Bold);
            _statReaction = UiFactory.Text(_stats.transform, "Reaction", new Rect(0.6f, 0.66f, 0.4f, 0.34f), 32, Brand.Ice, style: FontStyles.Bold);
            _statSpeed = UiFactory.Text(_stats.transform, "TrapSpeed", new Rect(0.6f, 0.3f, 0.4f, 0.34f), 32, Brand.Ice, style: FontStyles.Bold);
            _margin = UiFactory.Text(_stats.transform, "Margin", new Rect(0, 0.02f, 1, 0.24f), 34, Brand.Green, style: FontStyles.Bold);
            _resultTitle = UiFactory.Text(t, "Title", new Rect(0.06f, 0.83f, 0.88f, 0.14f), 54, Brand.Green, TextAlignmentOptions.Center, FontStyles.Bold);
            _resultText = UiFactory.Text(t, "Values", new Rect(0.07f, 0.34f, 0.86f, 0.13f), 28, Brand.Ice);
            _reward = UiFactory.Text(t, "Reward", new Rect(0.07f, 0.262f, 0.86f, 0.085f), 34, Brand.Orange, style: FontStyles.Bold);
            _again = UiFactory.Button(t, "Again", new Rect(0.06f, 0.06f, 0.5f, 0.18f), Restart, true);
            var back = UiFactory.Button(t, "Back", new Rect(0.6f, 0.06f, 0.34f, 0.18f), () => SceneManager.LoadScene(SceneNames.Garage));
            back.text = Strings.Get("back");
            _back = back.transform.parent.gameObject;

            _pause = UiFactory.Card(ui, "Pause", new Rect(0.35f, 0.38f, 0.3f, 0.34f)).gameObject;
            _pauseLabel = UiFactory.Text(_pause.transform, "Title", new Rect(0.06f, 0.55f, 0.88f, 0.35f), 56, Brand.Ice, TextAlignmentOptions.Center, FontStyles.Bold);
            _pauseLabel.text = Strings.Get("paused");
            UiFactory.Button(_pause.transform, "Resume", new Rect(0.15f, 0.12f, 0.7f, 0.32f), () => SetPaused(false), true).text = Strings.Get("resume");
            _pause.SetActive(false);
        }
    }
}
