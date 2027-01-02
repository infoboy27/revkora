using System;
using System.Collections.Generic;
using Revkora.Physics;
using Revkora.Tuning;

namespace Revkora.Racing
{
    /// <summary>Order is saved, so add new classes at the end.</summary>
    public enum RaceClass { Street, Open, Index, Bracket, Turbo, Muscle }

    /// <summary>Full: three ambers 0.5 s apart. Pro: all ambers together, green 0.4 s later.</summary>
    public enum StartTree { Full, Pro }

    /// <summary>One car as the class rules see it.</summary>
    public sealed class RaceCar
    {
        public string Id;
        public VehicleSpec Stock;
        public bool RearDrive, FactoryTurbo;
        public double Liters;
    }

    /// <summary>Quarter-mile time brackets. A quicker car moves to a quicker category.</summary>
    public static class TimeCategory
    {
        private static readonly double[] QuickLimits = { 16, 15, 14, 13, 12 };
        private static readonly long[] WinRewards = { 150, 225, 325, 450, 600, 800 };

        public const int Count = 6;
        public static int For(double elapsedSeconds)
        {
            for (int i = 0; i < QuickLimits.Length; i++) if (elapsedSeconds >= QuickLimits[i]) return i;
            return Count - 1;
        }

        /// <summary>Quickest time allowed; zero for the last category.</summary>
        public static double Quick(int tier) => tier < QuickLimits.Length ? QuickLimits[tier] : 0;
        /// <summary>Times reach up to this value, which belongs to the slower category; infinite for the first.</summary>
        public static double Slow(int tier) => tier == 0 ? double.PositiveInfinity : QuickLimits[tier - 1];
        public static long WinReward(int tier) => WinRewards[tier];
    }

    /// <summary>
    /// Class rules adapted from real drag racing: heads-up classes, index classes with breakout and a Pro tree, and
    /// bracket racing with dial-ins and a handicap start. Limits are scaled to this game, not official figures.
    /// </summary>
    public static class RaceRules
    {
        public const double MuscleLiters = 3.5, IndexStep = 0.5;

        public static StartTree Tree(RaceClass c) => c == RaceClass.Index ? StartTree.Pro : StartTree.Full;
        public static bool HasBreakout(RaceClass c) => c == RaceClass.Index || c == RaceClass.Bracket;
        /// <summary>The next half second the car can just beat; drivers must run close to it without going under.</summary>
        public static double IndexFor(double elapsedSeconds) => Math.Ceiling(elapsedSeconds / IndexStep - 1e-9) * IndexStep;

        public static bool Allows(RaceClass c, RaceCar car, IReadOnlyList<PartSpec> parts)
        {
            bool turbo = car.FactoryTurbo;
            foreach (var p in parts)
            {
                if (!AllowsPart(c, p)) return false;
                turbo |= p.slot == UpgradeSlot.Turbo;
            }
            return c switch
            {
                RaceClass.Turbo => turbo,
                RaceClass.Muscle => !turbo && car.RearDrive && car.Liters >= MuscleLiters,
                _ => true
            };
        }

        /// <summary>Street cars use no race-level parts; muscle cars breathe without a turbo.</summary>
        public static bool AllowsPart(RaceClass c, PartSpec p) =>
            !(c == RaceClass.Street && p.level > 1) && !(c == RaceClass.Muscle && p.slot == UpgradeSlot.Turbo);
    }

    /// <summary>What one lane did, ready for the referee.</summary>
    public struct LaneRun
    {
        /// <summary>Seconds the car left before green; zero for a fair start.</summary>
        public double FoulSeconds;
        /// <summary>Handicap: how long after the other lane this green can come on.</summary>
        public double StartDelay;
        public double Reaction, Elapsed;
        /// <summary>Index or dial-in. Zero when the class has no breakout.</summary>
        public double Target;

        /// <summary>Timing counts in thousandths, as on the scoreboard.</summary>
        public double Breakout => Target > 0 ? Math.Max(0, Target - Math.Round(Elapsed, 3)) : 0;

        public static LaneRun From(RaceSession session, double target, double delay)
        {
            var run = new LaneRun { FoulSeconds = session.FoulSeconds, Target = target, StartDelay = delay };
            if (session.Result == null) return run;
            run.Reaction = session.Result.ReactionSeconds;
            run.Elapsed = session.Result.ElapsedSeconds;
            return run;
        }
    }

    public enum RoundReason { FinishLine, RivalRedLight, PlayerRedLight, BothRedLight, RivalBreakout, PlayerBreakout, BothBreakout }

    /// <summary>A red light is worse than a breakout; when both lanes commit the same foul, the smaller one wins.</summary>
    public static class Referee
    {
        public static (bool playerWins, RoundReason reason) Decide(LaneRun player, LaneRun rival)
        {
            bool redP = player.FoulSeconds > 0, redR = rival.FoulSeconds > 0;
            if (redP && redR) return (player.FoulSeconds < rival.FoulSeconds, RoundReason.BothRedLight);
            if (redP) return (false, RoundReason.PlayerRedLight);
            if (redR) return (true, RoundReason.RivalRedLight);
            double outP = player.Breakout, outR = rival.Breakout;
            if (outP > 0 && outR > 0) return (outP < outR, RoundReason.BothBreakout);
            if (outP > 0) return (false, RoundReason.PlayerBreakout);
            if (outR > 0) return (true, RoundReason.RivalBreakout);
            return (player.StartDelay + player.Reaction + player.Elapsed < rival.StartDelay + rival.Reaction + rival.Elapsed, RoundReason.FinishLine);
        }
    }
}
