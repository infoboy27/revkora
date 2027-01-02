using System;
using Revkora.Physics;

namespace Revkora.Racing
{
    /// <summary>Spread of a driver's mistakes. Quicker categories have sharper drivers.</summary>
    public struct DriverSkill
    {
        public double ReactionMin, ReactionSpread, ShiftSpreadRpm, LaunchSpreadRpm, RedLightChance;

        public static DriverSkill Default => new DriverSkill { ReactionMin = 0.25, ReactionSpread = 0.25, ShiftSpreadRpm = 900, LaunchSpreadRpm = 2000 };

        public static DriverSkill ForTier(int tier)
        {
            double k = Math.Max(0, Math.Min(1, tier / (TimeCategory.Count - 1.0)));
            return new DriverSkill
            {
                ReactionMin = 0.28 - 0.18 * k, ReactionSpread = 0.27 - 0.15 * k,
                ShiftSpreadRpm = 900 - 650 * k, LaunchSpreadRpm = 2000 - 1500 * k, RedLightChance = 0.06 - 0.03 * k
            };
        }
    }

    /// <summary>
    /// Offline rival. It races the same rules in its own RaceSession and never reads the player's state,
    /// so there is no rubber-banding. The seed varies reaction and shift points within a fixed skill range.
    /// </summary>
    public sealed class RivalDriver
    {
        private readonly double _reactionSeconds, _stagedThrottle, _shiftRpm, _foulSeconds;
        private double _sinceGreen;

        public RivalDriver(VehicleSpec spec, int seed, DriverSkill? driver = null)
        {
            var skill = driver ?? DriverSkill.Default;
            var random = new Random(seed);
            _reactionSeconds = skill.ReactionMin + skill.ReactionSpread * random.NextDouble();
            double launch = 2500 - 0.25 * skill.LaunchSpreadRpm + skill.LaunchSpreadRpm * random.NextDouble();
            _stagedThrottle = (launch - spec.IdleRpm) / (spec.RedlineRpm - spec.IdleRpm);
            _shiftRpm = spec.RedlineRpm - 200 - skill.ShiftSpreadRpm * random.NextDouble();
            if (random.NextDouble() < skill.RedLightChance) _foulSeconds = 0.02 + 0.13 * random.NextDouble();
            Session = new RaceSession(spec);
        }

        public RaceSession Session { get; }

        public void Tick()
        {
            bool running = Session.Phase == RacePhase.Running;
            bool jumps = _foulSeconds > 0 && Session.Phase == RacePhase.Countdown && Session.SecondsToGreen <= _foulSeconds;
            bool staged = !jumps && (!running || _sinceGreen < _reactionSeconds);
            if (running) _sinceGreen += DragSimulation.TickSeconds;
            Session.Tick(new DriveInput
            {
                Throttle = staged ? _stagedThrottle : 1,
                ShiftUp = !staged && Session.Simulation.EngineRpm >= _shiftRpm
            }, staged);
        }

        /// <summary>Runs the same race at once. Equal seeds give the result the visible rival will reach.</summary>
        public static RaceSession SimulateRun(VehicleSpec spec, int seed, DriverSkill? skill = null)
        {
            var rival = new RivalDriver(spec, seed, skill);
            rival.Session.StartCountdown();
            for (int i = 0; i < 60 * 120 && rival.Session.Result == null && rival.Session.Phase != RacePhase.FalseStart; i++) rival.Tick();
            return rival.Session;
        }

        /// <summary>Dial-in the rival writes: usually a little slower than it is honest to hope for, so breakouts are rare.</summary>
        public static double DialIn(VehicleSpec spec, int seed, DriverSkill skill, double estimatedSeconds)
        {
            double et = SimulateRun(spec, seed, skill).Result?.ElapsedSeconds ?? estimatedSeconds;
            return Math.Round(et - 0.10 + 0.12 * new Random(seed + 1).NextDouble(), 2);
        }

        public static RaceResult Simulate(VehicleSpec spec, int seed) => SimulateRun(spec, seed).Result;
    }
}
