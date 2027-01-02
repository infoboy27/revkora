using System;
using System.Collections.Generic;
using Revkora.Tuning;

namespace Revkora.Racing
{
    /// <summary>
    /// Knockout cup for eight drivers. Slot 0 is the player; the same seed always gives the same rivals and results.
    /// Every rival is matched to the player's time by the normal rules. Later rounds only bring sharper drivers.
    /// </summary>
    public sealed class Cup
    {
        public const int Rounds = 3, Drivers = 8;
        /// <summary>Repeat titles pay little, so an easy cup is not the best way to earn credits.</summary>
        private const int FirstPrizeWins = 5;

        private readonly RivalEntry[] _rivals = new RivalEntry[Drivers];
        private readonly int[][] _slots = new int[Rounds][];

        public Cup(RaceClass c, double playerSeconds, IReadOnlyList<RaceCar> cars, IReadOnlyList<PartSpec> catalog, int seed)
        {
            Class = c;
            PlayerSeconds = playerSeconds;
            Tier = TimeCategory.For(playerSeconds);
            Seed = seed;
            for (int i = 1; i < Drivers; i++)
            {
                var rival = Matchmaker.Find(c, playerSeconds, cars, catalog, unchecked(seed + i * 7919) & int.MaxValue);
                // Who can be met in the first round, the semifinal and the final.
                int round = i == 1 ? 0 : i < 4 ? 1 : 2;
                rival.Skill = DriverSkill.ForTier(TimeCategory.For(rival.EstimatedSeconds) + round - 1);
                _rivals[i] = rival;
            }
            _slots[0] = new int[Drivers];
            for (int i = 0; i < Drivers; i++) _slots[0][i] = i;
            for (int r = 1; r < Rounds; r++)
            {
                var previous = _slots[r - 1];
                _slots[r] = new int[previous.Length / 2];
                for (int i = 0; i < _slots[r].Length; i++) _slots[r][i] = i == 0 ? 0 : Winner(previous[2 * i], previous[2 * i + 1], r - 1);
            }
        }

        public RaceClass Class { get; }
        public double PlayerSeconds { get; }
        public int Tier { get; }
        public int Seed { get; }

        /// <summary>Drivers left at the start of a round, in bracket order, as if the player had won every round before it.</summary>
        public IReadOnlyList<int> Slots(int round) => _slots[round];
        public RivalEntry Rival(int slot) => _rivals[slot];
        public int OpponentSlot(int round) => _slots[round][1];
        public RivalEntry Opponent(int round) => ForRound(OpponentSlot(round), round);

        public static long Prize(int tier, bool first) => TimeCategory.WinReward(tier) * (first ? FirstPrizeWins : 1);

        /// <summary>Same car and driver, with a fresh run for each round.</summary>
        private RivalEntry ForRound(int slot, int round)
        {
            var r = _rivals[slot];
            return new RivalEntry { Car = r.Car, Parts = r.Parts, Spec = r.Spec, EstimatedSeconds = r.EstimatedSeconds, Skill = r.Skill, Seed = (r.Seed + round) & int.MaxValue };
        }

        private int Winner(int a, int b, int round)
        {
            RivalEntry ra = ForRound(a, round), rb = ForRound(b, round);
            double ta = Target(ra), tb = Target(rb);
            bool handicap = Class == RaceClass.Bracket;
            return Referee.Decide(Run(ra, ta, handicap ? Math.Max(0, tb - ta) : 0), Run(rb, tb, handicap ? Math.Max(0, ta - tb) : 0)).playerWins ? a : b;
        }

        private double Target(RivalEntry r) => Class == RaceClass.Index ? RaceRules.IndexFor(PlayerSeconds)
            : Class == RaceClass.Bracket ? RivalDriver.DialIn(r.Spec, r.Seed, r.Skill, r.EstimatedSeconds) : 0;

        private static LaneRun Run(RivalEntry r, double target, double delay) => LaneRun.From(RivalDriver.SimulateRun(r.Spec, r.Seed, r.Skill), target, delay);
    }
}
