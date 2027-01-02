using System;
using Revkora.Physics;

namespace Revkora.Racing
{
    public enum RacePhase { Staging, Countdown, Running, Finished, FalseStart }

    public sealed class RaceResult
    {
        /// <summary>Green light to first movement.</summary>
        public double ReactionSeconds;
        /// <summary>First movement to finish line; reaction time is not included.</summary>
        public double ElapsedSeconds;
        public double TrapSpeedMps;
    }

    /// <summary>Practice run state machine. Advances only in fixed simulation ticks.</summary>
    public sealed class RaceSession
    {
        public const int CountdownLights = 3;
        public const double LightIntervalSeconds = 0.5;
        /// <summary>Pro tree: dark pause before the ambers, then ambers to green.</summary>
        private const double ProHoldSeconds = 0.9, ProAmberSeconds = 0.4;
        private const double LaunchThrottle = 0.05;

        private readonly double _length;
        private int _phaseTicks;
        private int _runTicks;
        private bool _launched;
        private StartTree _tree;
        private double _delay;
        private double _reaction;

        public RaceSession(VehicleSpec spec, double lengthMeters = Units.QuarterMileMeters)
        {
            if (!(lengthMeters > 0)) throw new ArgumentOutOfRangeException(nameof(lengthMeters));
            _length = lengthMeters;
            Simulation = new DragSimulation(spec);
        }

        public DragSimulation Simulation { get; }
        public RacePhase Phase { get; private set; }
        public RaceResult Result { get; private set; }
        public double ElapsedSeconds => Result != null ? Result.ElapsedSeconds : _runTicks * DragSimulation.TickSeconds;

        /// <summary>How early the car left; zero unless the phase is FalseStart.</summary>
        public double FoulSeconds { get; private set; }

        private double GreenSeconds => _delay + (_tree == StartTree.Pro ? ProHoldSeconds + ProAmberSeconds : CountdownLights * LightIntervalSeconds);
        public double SecondsToGreen => Phase == RacePhase.Countdown ? GreenSeconds - _phaseTicks * DragSimulation.TickSeconds : 0;

        public int LightsLit
        {
            get
            {
                if (Phase != RacePhase.Countdown) return 0;
                double t = _phaseTicks * DragSimulation.TickSeconds - _delay;
                if (_tree == StartTree.Pro) return t < ProHoldSeconds - 1e-9 ? 0 : CountdownLights;
                return t < -1e-9 ? 0 : Math.Min(CountdownLights, 1 + (int)(t / LightIntervalSeconds));
            }
        }

        /// <param name="delaySeconds">Handicap: the quicker lane waits this long before its lights start.</param>
        public void StartCountdown(StartTree tree = StartTree.Full, double delaySeconds = 0)
        {
            if (Phase != RacePhase.Staging) return;
            _tree = tree;
            _delay = Math.Max(0, delaySeconds);
            Phase = RacePhase.Countdown;
            _phaseTicks = 0;
        }

        public void Restart()
        {
            Simulation.Reset();
            Phase = RacePhase.Staging;
            Result = null;
            _phaseTicks = _runTicks = 0;
            _launched = false;
            _reaction = FoulSeconds = 0;
        }

        /// <param name="input">Throttle and shift intent for this tick.</param>
        /// <param name="brakeHeld">Launch brake: holds the car so the engine can be revved before green.</param>
        public void Tick(DriveInput input, bool brakeHeld)
        {
            bool go = !brakeHeld && input.Throttle > LaunchThrottle;
            switch (Phase)
            {
                case RacePhase.Staging:
                    Simulation.StepStaged(input.Throttle);
                    break;
                case RacePhase.Countdown:
                    Simulation.StepStaged(input.Throttle);
                    if (go)
                    {
                        FoulSeconds = Math.Max(DragSimulation.TickSeconds, SecondsToGreen);
                        Phase = RacePhase.FalseStart;
                        return;
                    }
                    _phaseTicks++;
                    if (SecondsToGreen <= 1e-9)
                    {
                        Phase = RacePhase.Running;
                        _phaseTicks = 0;
                    }
                    break;
                case RacePhase.Running:
                    Run(input, go);
                    break;
            }
        }

        private void Run(DriveInput input, bool go)
        {
            if (!_launched)
            {
                if (!go)
                {
                    Simulation.StepStaged(input.Throttle);
                    _phaseTicks++;
                    return;
                }
                _launched = true;
                _reaction = _phaseTicks * DragSimulation.TickSeconds;
            }

            double startDistance = Simulation.DistanceM;
            double startSpeed = Simulation.SpeedMps;
            Simulation.Step(input);
            if (Simulation.DistanceM < _length) { _runTicks++; return; }

            // Interpolate the crossing inside the tick so timing does not snap to 1/60 s.
            double f = (_length - startDistance) / (Simulation.DistanceM - startDistance);
            Result = new RaceResult
            {
                ReactionSeconds = _reaction,
                ElapsedSeconds = (_runTicks + f) * DragSimulation.TickSeconds,
                TrapSpeedMps = startSpeed + f * (Simulation.SpeedMps - startSpeed)
            };
            Phase = RacePhase.Finished;
        }
    }
}
