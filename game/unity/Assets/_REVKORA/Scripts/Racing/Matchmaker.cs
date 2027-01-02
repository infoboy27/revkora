using System;
using System.Collections.Generic;
using Revkora.Physics;
using Revkora.Tuning;

namespace Revkora.Racing
{
    public sealed class RivalEntry
    {
        public RaceCar Car;
        public List<PartSpec> Parts = new List<PartSpec>();
        public VehicleSpec Spec;
        /// <summary>Clean-run time of the car, before driver mistakes.</summary>
        public double EstimatedSeconds;
        public int Seed;
        public DriverSkill Skill;
    }

    /// <summary>
    /// Builds a rival from real cars and catalog parts, close to the player's own time and legal for the class.
    /// The same seed gives the same rival; nothing changes during the race.
    /// </summary>
    public static class Matchmaker
    {
        private const double GoodEnough = 0.05, BracketSpread = 1.5;

        public static RivalEntry Find(RaceClass c, double playerSeconds, IReadOnlyList<RaceCar> cars, IReadOnlyList<PartSpec> catalog, int seed)
        {
            var random = new Random(seed);
            int tier = TimeCategory.For(playerSeconds);
            double quick = TimeCategory.Quick(tier), slow = TimeCategory.Slow(tier), target;
            switch (c)
            {
                case RaceClass.Index:
                    quick = 0;
                    slow = double.PositiveInfinity;
                    target = RaceRules.IndexFor(playerSeconds) + 0.03 + 0.25 * random.NextDouble();
                    break;
                case RaceClass.Bracket:
                    quick = 0;
                    slow = double.PositiveInfinity;
                    target = playerSeconds + BracketSpread * (2 * random.NextDouble() - 1);
                    break;
                default:
                    target = Math.Max(quick, playerSeconds - 0.10 + 0.40 * random.NextDouble());
                    if (target >= slow) target = slow - 0.02;
                    break;
            }

            RivalEntry best = null;
            double bestError = double.PositiveInfinity;
            foreach (var car in Shuffled(cars, random))
            {
                var parts = new List<PartSpec>();
                if (c == RaceClass.Turbo && !car.FactoryTurbo) Add(parts, catalog, UpgradeSlot.Turbo, 1);
                if (!RaceRules.Allows(c, car, parts)) continue;
                double et = Consider(parts);
                foreach (var part in Shuffled(catalog, random))
                {
                    if (bestError < GoodEnough || et <= target) break;
                    if (!RaceRules.AllowsPart(c, part)) continue;
                    var next = parts.FindAll(p => p.slot != part.slot);
                    if (next.Count < parts.Count && parts.Find(p => p.slot == part.slot).level >= part.level) continue;
                    next.Add(part);
                    double quicker = Consider(next);
                    // Skip a part that overshoots; a smaller one may still fit.
                    if (quicker < target - 0.15) continue;
                    parts = next;
                    et = quicker;
                }
                if (bestError < GoodEnough) break;

                double Consider(List<PartSpec> build)
                {
                    var spec = new TuningSetup { FinalDriveScale = 1, Parts = build }.Apply(car.Stock);
                    double seconds = PerformanceEstimate.Run(spec).ElapsedSeconds;
                    double error = Math.Abs(seconds - target) + (seconds < quick || seconds >= slow ? 10 : 0);
                    if (error >= bestError) return seconds;
                    bestError = error;
                    best = new RivalEntry { Car = car, Parts = new List<PartSpec>(build), Spec = spec, EstimatedSeconds = seconds };
                    return seconds;
                }
            }
            if (best == null) throw new ArgumentException("No car on the list is legal for " + c);
            if (c == RaceClass.Index && best.EstimatedSeconds < target) ThrottleStop(best, target);
            best.Seed = random.Next();
            best.Skill = DriverSkill.ForTier(TimeCategory.For(best.EstimatedSeconds));
            return best;
        }

        /// <summary>Index racers slow a quick car with a throttle stop; here it caps torque until the car runs the target.</summary>
        private static void ThrottleStop(RivalEntry rival, double target)
        {
            var full = rival.Spec.Torque;
            double low = 0.5, high = 1;
            for (int i = 0; i < 10; i++)
            {
                double share = (low + high) / 2;
                rival.Spec.Torque = full.Scale(_ => share);
                rival.EstimatedSeconds = PerformanceEstimate.Run(rival.Spec).ElapsedSeconds;
                if (rival.EstimatedSeconds < target) high = share; else low = share;
            }
            rival.Spec.Torque = full.Scale(_ => low);
            rival.EstimatedSeconds = PerformanceEstimate.Run(rival.Spec).ElapsedSeconds;
        }

        private static void Add(List<PartSpec> parts, IReadOnlyList<PartSpec> catalog, UpgradeSlot slot, int level)
        {
            foreach (var p in catalog) if (p.slot == slot && p.level == level) parts.Add(p);
        }

        private static List<T> Shuffled<T>(IReadOnlyList<T> source, Random random)
        {
            var list = new List<T>(source);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }
}
