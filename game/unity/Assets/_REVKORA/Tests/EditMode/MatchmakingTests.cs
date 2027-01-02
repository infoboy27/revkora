using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Revkora.Garage;
using Revkora.Persistence;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.Tuning;
using Revkora.Vehicles;
using UnityEngine;

namespace Revkora.Tests.EditMode
{
    public class MatchmakingTests
    {
        private static VehicleDefinition[] Vehicles => VehicleCatalog.Default.vehicles;
        private static PartSpec[] Parts => PartCatalog.Default.parts;
        private static readonly List<PartSpec> None = new List<PartSpec>();

        private static RaceCar Entry(VehicleDefinition v) => new RaceCar
            { Id = v.id, Stock = v.ToSpec(), FactoryTurbo = v.factoryTurbo, Liters = v.displacementLiters, RearDrive = v.layout == DriveLayout.RearWheelDrive };

        private static double Et(VehicleDefinition v, params PartSpec[] parts) =>
            PerformanceEstimate.Run(new TuningSetup { FinalDriveScale = 1, Parts = parts }.Apply(v.ToSpec())).ElapsedSeconds;

        [Test]
        public void QuickerTimesMoveToQuickerCategories()
        {
            Assert.AreEqual(0, TimeCategory.For(16.571));
            Assert.AreEqual(0, TimeCategory.For(16));
            Assert.AreEqual(1, TimeCategory.For(15.999));
            Assert.AreEqual(5, TimeCategory.For(9));
            for (int i = 1; i < TimeCategory.Count; i++) Assert.Greater(TimeCategory.WinReward(i), TimeCategory.WinReward(i - 1));
            Assert.AreEqual(GarageService.WinReward, TimeCategory.WinReward(0));
        }

        [Test]
        public void EveryCarHasItsPlaceAndUpgradesMoveIt()
        {
            CollectionAssert.AreEqual(new[] { "kairo_c1", "kairo_r6", "vektor_aster" }, Vehicles.Select(v => v.id));
            foreach (var v in Vehicles)
            {
                double stock = Et(v), sport = Et(v, Parts.Where(p => p.level == 1).ToArray()), race = Et(v, Parts.Where(p => p.level == 2).ToArray());
                TestContext.WriteLine($"{v.id}: {v.PeakPowerHp():0} hp, stock {stock:0.000}, sport {sport:0.000}, race {race:0.000}");
                Assert.Less(sport, stock - 0.3);
                Assert.Less(race, sport - 0.3);
                Assert.Greater(TimeCategory.For(race), TimeCategory.For(stock));
                foreach (UpgradeSlot slot in Enum.GetValues(typeof(UpgradeSlot)))
                    // All-wheel drive has traction to spare until the engine is upgraded, so tires alone may change nothing.
                    Assert.That(Et(v, PartCatalog.Default.Find(slot, 2)), v.layout == DriveLayout.AllWheelDrive && slot == UpgradeSlot.Tires
                        ? Is.LessThanOrEqualTo(stock) : (NUnit.Framework.Constraints.IResolveConstraint)Is.LessThan(stock), v.id + " " + slot);
            }
        }

        [Test]
        public void NewCarsHaveModelsPartsAndBudgets()
        {
            foreach (var v in Vehicles)
            {
                var visual = v.prefab.GetComponent<VehicleVisual>();
                Assert.AreEqual(18, visual.Slots.Length, v.id);
                var wheel = visual.Slots.First(s => s.slotId == "wheel_RL").transform.position;
                Assert.AreEqual(v.tireRadiusM, wheel.y, 0.005f, v.id);
                Assert.AreEqual(v.wheelbaseM, visual.Slots.First(s => s.slotId == "wheel_FL").transform.position.z - wheel.z, 0.03f, v.id);
                var lods = v.prefab.GetComponent<LODGroup>().GetLODs();
                int[] limits = { 50000, 25000, 10000 };
                for (int i = 0; i < 3; i++)
                    Assert.Less(lods[i].renderers.Where(r => r.name != "plate_text").Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3), limits[i], v.id + " LOD" + i);
                foreach (var m in v.prefab.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials)) Assert.NotNull(m, v.id);
            }
        }

        [Test]
        public void CupsAreRepeatableLegalAndGetHarder([Values] RaceClass c)
        {
            var cars = Vehicles.Select(Entry).ToArray();
            double time = Et(Vehicles[1]);
            Cup a = new Cup(c, time, cars, Parts, 20270102), b = new Cup(c, time, cars, Parts, 20270102);
            for (int r = 0; r < Cup.Rounds; r++)
            {
                CollectionAssert.AreEqual(a.Slots(r), b.Slots(r));
                Assert.AreEqual(Cup.Drivers >> r, a.Slots(r).Count);
                Assert.AreEqual(0, a.Slots(r)[0]);
                Assert.AreEqual(a.Opponent(r).Seed, b.Opponent(r).Seed);
                if (r > 0) foreach (int slot in a.Slots(r)) CollectionAssert.Contains(a.Slots(r - 1), slot);
            }
            for (int i = 1; i < Cup.Drivers; i++)
            {
                Assert.IsTrue(RaceRules.Allows(c, a.Rival(i).Car, a.Rival(i).Parts));
                if (!RaceRules.HasBreakout(c)) Assert.AreEqual(a.Tier, TimeCategory.For(a.Rival(i).EstimatedSeconds));
            }
            // Dial-in rivals come from several time categories, so their skill is not comparable directly.
            if (c != RaceClass.Bracket) Assert.Less(a.Rival(7).Skill.ReactionMin, a.Rival(1).Skill.ReactionMin);
            Assert.Greater(Cup.Prize(0, true), Cup.Prize(0, false));
        }

        [Test]
        public void ClassRulesFollowThePartsAndTheCar()
        {
            var c1 = Entry(Vehicles[0]);
            var r6 = Entry(Vehicles[1]);
            var aster = Entry(Vehicles[2]);
            var turbo = new List<PartSpec> { PartCatalog.Default.Find(UpgradeSlot.Turbo, 1) };
            var race = new List<PartSpec> { PartCatalog.Default.Find(UpgradeSlot.Tires, 2) };
            Assert.IsTrue(RaceRules.Allows(RaceClass.Street, c1, turbo));
            Assert.IsFalse(RaceRules.Allows(RaceClass.Street, c1, race));
            Assert.IsFalse(RaceRules.Allows(RaceClass.Turbo, c1, None));
            Assert.IsTrue(RaceRules.Allows(RaceClass.Turbo, c1, turbo));
            Assert.IsTrue(RaceRules.Allows(RaceClass.Turbo, aster, None));
            Assert.IsTrue(RaceRules.Allows(RaceClass.Muscle, r6, race));
            Assert.IsFalse(RaceRules.Allows(RaceClass.Muscle, r6, turbo));
            Assert.IsFalse(RaceRules.Allows(RaceClass.Muscle, c1, None));
            foreach (var car in new[] { c1, r6, aster }) Assert.IsTrue(RaceRules.Allows(RaceClass.Open, car, race));
            Assert.AreEqual(17, RaceRules.IndexFor(16.571));
            Assert.AreEqual(16.5, RaceRules.IndexFor(16.5));
        }

        [Test]
        public void RivalsAreLegalCloseAndRepeatable()
        {
            var cars = Vehicles.Select(Entry).ToArray();
            double worst = 0;
            foreach (RaceClass c in Enum.GetValues(typeof(RaceClass)))
                foreach (double time in new[] { 16.57, 15.4, 14.6, 13.7, 12.9 })
                    for (int seed = 0; seed < 4; seed++)
                    {
                        // Each class has its own range of cars; these are the times its real entries can reach.
                        if (c == RaceClass.Street && time < 13.8 || c == RaceClass.Muscle && (time > 15 || time < 12.9) || c == RaceClass.Turbo && time > 16.2) continue;
                        var rival = Matchmaker.Find(c, time, cars, Parts, seed);
                        string what = $"{c} {time} seed {seed}: {rival.Car.Id} {rival.EstimatedSeconds:0.000}";
                        Assert.IsTrue(RaceRules.Allows(c, rival.Car, rival.Parts), what);
                        Assert.AreEqual(rival.Parts.Count, rival.Parts.Select(p => p.slot).Distinct().Count(), what);
                        var again = Matchmaker.Find(c, time, cars, Parts, seed);
                        Assert.AreEqual(rival.EstimatedSeconds, again.EstimatedSeconds, what);
                        Assert.AreEqual(rival.Seed, again.Seed, what);
                        if (c == RaceClass.Index) Assert.That(rival.EstimatedSeconds - RaceRules.IndexFor(time), Is.InRange(0, 0.5), what);
                        else if (c != RaceClass.Bracket)
                        {
                            Assert.AreEqual(TimeCategory.For(time), TimeCategory.For(rival.EstimatedSeconds), what);
                            worst = Math.Max(worst, Math.Abs(rival.EstimatedSeconds - time));
                        }
                    }
            TestContext.WriteLine($"largest heads-up difference {worst:0.000} s");
            Assert.Less(worst, 0.6);
        }

        private static LaneRun Lane(double et, double reaction = 0.3, double target = 0, double delay = 0, double foul = 0) =>
            new LaneRun { Elapsed = et, Reaction = reaction, Target = target, StartDelay = delay, FoulSeconds = foul };

        [Test]
        public void RefereeAppliesRedLightBreakoutAndHandicap()
        {
            Assert.AreEqual((true, RoundReason.FinishLine), Referee.Decide(Lane(17, 0.1), Lane(16.9, 0.4)));
            Assert.AreEqual((false, RoundReason.PlayerRedLight), Referee.Decide(Lane(0, foul: 0.05), Lane(14, target: 15)), "a red light is worse than a breakout");
            Assert.AreEqual((true, RoundReason.BothRedLight), Referee.Decide(Lane(0, foul: 0.02), Lane(0, foul: 0.1)));
            Assert.AreEqual((false, RoundReason.PlayerBreakout), Referee.Decide(Lane(16.99, target: 17), Lane(17.4, target: 17)));
            Assert.AreEqual((true, RoundReason.FinishLine), Referee.Decide(Lane(17, target: 17), Lane(17.4, target: 17)));
            Assert.AreEqual((true, RoundReason.BothBreakout), Referee.Decide(Lane(16.98, target: 17), Lane(16.9, target: 17)));
            // The quicker car waits 2 s and must make them up on the track.
            Assert.AreEqual((false, RoundReason.FinishLine), Referee.Decide(Lane(14.5, target: 14.5, delay: 2), Lane(16.5, 0.2, 16.5)));
            Assert.AreEqual((true, RoundReason.FinishLine), Referee.Decide(Lane(14.5, 0.1, 14.5, 2), Lane(16.5, 0.2, 16.5)));
        }

        [Test]
        public void ProTreeFlashesTogetherAndHandicapDelaysTheLights()
        {
            var race = new RaceSession(Vehicles[0].ToSpec());
            race.StartCountdown(StartTree.Pro, 1);
            var seen = new List<int>();
            int ticks = 0, lit = 0;
            while (race.Phase == RacePhase.Countdown)
            {
                if (!seen.Contains(race.LightsLit)) seen.Add(race.LightsLit);
                if (race.LightsLit > 0) lit++;
                race.Tick(default, true);
                ticks++;
            }
            CollectionAssert.AreEqual(new[] { 0, 3 }, seen);
            Assert.AreEqual(0.4, lit / 60.0, 0.02);
            Assert.AreEqual(2.3, ticks / 60.0, 0.02);

            race.Restart();
            race.StartCountdown(StartTree.Full, 0.5);
            Assert.AreEqual(0, race.LightsLit);
            while (race.LightsLit < 3) race.Tick(default, true);
            race.Tick(new DriveInput { Throttle = 1 }, false);
            Assert.AreEqual(RacePhase.FalseStart, race.Phase);
            Assert.That(race.FoulSeconds, Is.InRange(0.45, 0.5));
        }

        [Test]
        public void SharperDriversReactFasterAndSometimesRedLight()
        {
            var spec = Vehicles[0].ToSpec();
            double Mean(int tier) => Enumerable.Range(0, 60).Select(s => RivalDriver.SimulateRun(spec, s, DriverSkill.ForTier(tier)).Result)
                .Where(r => r != null).Average(r => r.ReactionSeconds);
            Assert.Less(Mean(5), Mean(0) - 0.15);
            int fouls = Enumerable.Range(0, 300).Count(s => RivalDriver.SimulateRun(spec, s, DriverSkill.ForTier(0)).FoulSeconds > 0);
            Assert.That(fouls, Is.InRange(5, 40));
        }

        [Test]
        public void EachCarKeepsItsOwnPartsSetupAndRecord()
        {
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N") + ".json");
            try
            {
                // Save written by the single-car version of the game.
                File.WriteAllText(path, "{\"version\":1,\"ledger\":[{\"key\":\"starting-balance\",\"amount\":5000},{\"key\":\"run:x\",\"amount\":9000}],\"ownedParts\":[\"turbo_1\"],\"equippedParts\":[\"turbo_1\"],\"finalDriveScale\":1.1,\"bestElapsedSeconds\":16.2}");
                GarageService Open() => new GarageService(new SaveStore(path), Parts);
                var g = Open();
                Assert.AreEqual("kairo_c1", g.Car.id);
                Assert.AreEqual(16.2, g.Car.bestElapsedSeconds);
                Assert.AreEqual(UpgradeSlot.Turbo, g.Installed().Single().slot);

                g.SelectCar("kairo_r6");
                Assert.IsFalse(g.TryBuy(Parts[0]), "parts need an owned car");
                Assert.IsFalse(g.RecordRun("test", 14), "a test drive pays nothing");
                Assert.AreEqual(14000, g.Credits);
                Assert.IsTrue(g.TryBuyCar("kairo_r6", 6000));
                Assert.IsFalse(g.TryBuyCar("kairo_r6", 6000));
                Assert.IsFalse(g.TryBuyCar("vektor_aster", 9000));
                Assert.IsFalse(g.Owns("turbo_1"));
                Assert.IsTrue(g.TryBuy(PartCatalog.Default.Find(UpgradeSlot.Engine, 1)));
                g.RecordRun("a", 14.2, true, TimeCategory.WinReward(2));
                Assert.AreEqual(14.2, g.SetupBestSeconds);
                g.SetFinalDrive(1.05);
                Assert.AreEqual(0, g.SetupBestSeconds, "another setup starts again");

                g = Open();
                Assert.AreEqual("kairo_r6", g.Car.id);
                Assert.AreEqual(14000 - 6000 - 700 + 325, g.Credits);
                Assert.AreEqual(UpgradeSlot.Engine, g.Installed().Single().slot);
                g.SelectCar("kairo_c1");
                Assert.AreEqual(1.1f, g.Car.finalDriveScale);
                Assert.AreEqual(UpgradeSlot.Turbo, g.Installed().Single().slot);
            }
            finally { foreach (var s in new[] { "", ".bak", ".tmp" }) File.Delete(path + s); }
        }
    }
}
