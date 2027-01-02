using System;
using Revkora.Physics;

namespace Revkora.Racing
{
    /// <summary>
    /// Offline rival. It races the same rules in its own RaceSession and never reads the player's state,
    /// so there is no rubber-banding. The seed varies reaction and shift points within a fixed skill range.
    /// </summary>
    public sealed class RivalDriver
    {
        private readonly double _reactionSeconds, _stagedThrottle, _shiftRpm;
        private double _sinceGreen;

        public RivalDriver(VehicleSpec spec, int seed)
        {
            var random = new Random(seed);
            _reactionSeconds = 0.25 + 0.25 * random.NextDouble();
            double launch = 2000 + 2000 * random.NextDouble();
            _stagedThrottle = (launch - spec.IdleRpm) / (spec.RedlineRpm - spec.IdleRpm);
            _shiftRpm = spec.RedlineRpm - 200 - 900 * random.NextDouble();
            Session = new RaceSession(spec);
        }

        public RaceSession Session { get; }

        public void Tick()
        {
            bool running = Session.Phase == RacePhase.Running;
            bool staged = !running || _sinceGreen < _reactionSeconds;
            if (running) _sinceGreen += DragSimulation.TickSeconds;
            Session.Tick(new DriveInput
            {
                Throttle = staged ? _stagedThrottle : 1,
                ShiftUp = !staged && Session.Simulation.EngineRpm >= _shiftRpm
            }, staged);
        }

        /// <summary>Runs the same race at once. Equal seeds give the result the visible rival will reach.</summary>
        public static RaceResult Simulate(VehicleSpec spec, int seed)
        {
            var rival = new RivalDriver(spec, seed);
            rival.Session.StartCountdown();
            for (int i = 0; i < 60 * 120 && rival.Session.Result == null; i++) rival.Tick();
            return rival.Session.Result;
        }

        /// <summary>First across the line wins, so reaction time counts.</summary>
        public static bool PlayerWins(RaceResult player, RaceResult rival) =>
            rival == null || player.ReactionSeconds + player.ElapsedSeconds < rival.ReactionSeconds + rival.ElapsedSeconds;
    }
}
