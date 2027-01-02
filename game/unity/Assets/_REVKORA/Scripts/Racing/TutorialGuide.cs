using Revkora.Physics;

namespace Revkora.Racing
{
    /// <summary>The single most useful thing to improve after a tutorial run.</summary>
    public enum TutorialAdvice { None, Reaction, LowRevs, HighRevs, LateShift, EarlyShift }

    public enum TutorialStep { Brake, Revs, Countdown, Launch, Shift, Drive, Done }

    /// <summary>
    /// Teaches one practice run by watching the real session: it never drives the car or changes the physics.
    /// The only assistance is Holding, which asks the caller to stop ticking until the first upshift.
    /// </summary>
    public sealed class TutorialGuide
    {
        public const double MinStagingRpm = 2000;
        public const double MaxStagingRpm = 3200;
        public const double SteadySeconds = 0.6;
        private const double EngagedSpeedMps = 6;
        private const double SlowReactionSeconds = 0.6;
        private const double EarlyShiftRpm = 500;
        private const double LimiterMarginRpm = 60;

        private readonly double _shiftRpm, _limiterRpm;
        private readonly int _gears;
        private readonly bool _automatic;
        private int _steadyTicks, _gear = 1;
        private double _rpm;
        private bool _held, _hitLimiter;

        public TutorialGuide(double shiftRpm, double limiterRpm, int gears, bool automatic)
        {
            _limiterRpm = limiterRpm;
            _gears = gears;
            _shiftRpm = shiftRpm;
            _automatic = automatic;
        }

        public TutorialStep Step { get; private set; }
        /// <summary>The car waits, frozen, for the driver to shift up.</summary>
        public bool Holding { get; private set; }
        /// <summary>The engine is at the shift point in any gear that still has a higher one.</summary>
        public bool ShiftNow { get; private set; }
        public double LaunchRpm { get; private set; }
        /// <summary>Shifts the driver timed alone; the held one does not count.</summary>
        public int TimedShifts => GoodShifts + EarlyShifts + LateShifts;
        public int GoodShifts { get; private set; }
        public int EarlyShifts { get; private set; }
        public int LateShifts { get; private set; }

        public TutorialAdvice Advice(RaceResult result)
        {
            if (result.ReactionSeconds > SlowReactionSeconds) return TutorialAdvice.Reaction;
            if (LaunchRpm < MinStagingRpm) return TutorialAdvice.LowRevs;
            if (LaunchRpm > MaxStagingRpm) return TutorialAdvice.HighRevs;
            if (LateShifts > 0 && LateShifts >= EarlyShifts) return TutorialAdvice.LateShift;
            return EarlyShifts > 0 ? TutorialAdvice.EarlyShift : TutorialAdvice.None;
        }

        public void Restart()
        {
            Step = TutorialStep.Brake;
            Holding = ShiftNow = _held = _hitLimiter = false;
            _steadyTicks = 0;
            _gear = 1;
            LaunchRpm = _rpm = 0;
            GoodShifts = EarlyShifts = LateShifts = 0;
        }

        /// <summary>Call once after every session tick. Starts the countdown when the car is staged correctly.</summary>
        public void Observe(RaceSession session, bool brakeHeld)
        {
            var sim = session.Simulation;
            switch (session.Phase)
            {
                case RacePhase.Staging:
                    bool inBand = sim.EngineRpm >= MinStagingRpm && sim.EngineRpm <= MaxStagingRpm;
                    _steadyTicks = brakeHeld && inBand ? _steadyTicks + 1 : 0;
                    Step = brakeHeld ? TutorialStep.Revs : TutorialStep.Brake;
                    if (_steadyTicks * DragSimulation.TickSeconds < SteadySeconds) return;
                    session.StartCountdown();
                    Step = TutorialStep.Countdown;
                    break;
                case RacePhase.Running:
                    if (sim.DistanceM <= 0) LaunchRpm = sim.EngineRpm;
                    if (sim.Gear > _gear) CountShift();
                    _gear = sim.Gear;
                    _rpm = sim.EngineRpm;
                    _hitLimiter |= _rpm >= _limiterRpm - LimiterMarginRpm;
                    ShiftNow = !_automatic && !sim.IsShifting && sim.Gear < _gears && sim.SpeedMps > EngagedSpeedMps && _rpm >= _shiftRpm;
                    bool shifting = !_automatic && sim.Gear == 1;
                    Step = sim.DistanceM <= 0 ? TutorialStep.Launch : shifting ? TutorialStep.Shift : TutorialStep.Drive;
                    Holding = Step == TutorialStep.Shift && ShiftNow;
                    _held |= Holding;
                    break;
                case RacePhase.Finished:
                    Step = TutorialStep.Done;
                    Holding = ShiftNow = false;
                    break;
            }
        }

        private void CountShift()
        {
            if (_held) _held = false;
            else if (_automatic) return;
            else if (_hitLimiter) LateShifts++;
            else if (_rpm < _shiftRpm - EarlyShiftRpm) EarlyShifts++;
            else GoodShifts++;
            _hitLimiter = false;
        }
    }
}
