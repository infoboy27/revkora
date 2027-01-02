using Revkora.Physics;

namespace Revkora.Racing
{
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

        private readonly double _shiftRpm;
        private readonly bool _automatic;
        private int _steadyTicks;

        public TutorialGuide(double shiftRpm, bool automatic)
        {
            _shiftRpm = shiftRpm;
            _automatic = automatic;
        }

        public TutorialStep Step { get; private set; }
        /// <summary>The car waits, frozen, for the driver to shift up.</summary>
        public bool Holding { get; private set; }

        public void Restart()
        {
            Step = TutorialStep.Brake;
            Holding = false;
            _steadyTicks = 0;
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
                    bool shifting = !_automatic && sim.Gear == 1;
                    Step = sim.DistanceM <= 0 ? TutorialStep.Launch : shifting ? TutorialStep.Shift : TutorialStep.Drive;
                    Holding = Step == TutorialStep.Shift && sim.SpeedMps > EngagedSpeedMps && sim.EngineRpm >= _shiftRpm;
                    break;
                case RacePhase.Finished:
                    Step = TutorialStep.Done;
                    Holding = false;
                    break;
            }
        }
    }
}
