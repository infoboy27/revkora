using System;
using NUnit.Framework;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.Tuning;
using Revkora.Vehicles;
using UnityEditor;

namespace Revkora.Tests.EditMode
{
    public class SimulationTests
    {
        private const string KairoPath = "Assets/_REVKORA/ScriptableObjects/KairoC1.asset";
        private VehicleDefinition _kairo;
        private VehicleSpec _spec;

        [SetUp]
        public void SetUp()
        {
            _kairo = AssetDatabase.LoadAssetAtPath<VehicleDefinition>(KairoPath);
            Assert.NotNull(_kairo, "Run REVKORA/Setup Project first");
            _spec = _kairo.ToSpec();
        }

        private static DriveInput Drive(DragSimulation s, double shiftRpm) =>
            new DriveInput { Throttle = 1, ShiftUp = s.EngineRpm >= shiftRpm };

        private static RaceSession Run(VehicleSpec spec, double shiftRpm = 6500)
        {
            var race = new RaceSession(spec);
            race.StartCountdown();
            for (int i = 0; i < 60 * 60 && race.Phase != RacePhase.Finished; i++)
                race.Tick(race.Phase == RacePhase.Running ? Drive(race.Simulation, shiftRpm) : default, false);
            Assert.AreEqual(RacePhase.Finished, race.Phase);
            return race;
        }

        [Test]
        public void KairoMatchesTheBrief()
        {
            Assert.AreEqual(1080, _kairo.massKg);
            Assert.AreEqual(1.6f, _kairo.displacementLiters);
            Assert.AreEqual(5, _kairo.gearRatios.Length);
            Assert.AreEqual(DriveLayout.FrontWheelDrive, _kairo.layout);
            Assert.AreEqual(120, _kairo.PeakPowerHp(), 1);
        }

        [Test]
        public void TorqueInterpolatesAndClamps()
        {
            var c = new TorqueCurve(new double[] { 1000, 2000 }, new double[] { 100, 200 });
            Assert.AreEqual(150, c.Evaluate(1500), 1e-9);
            Assert.AreEqual(100, c.Evaluate(0), 1e-9);
            Assert.AreEqual(200, c.Evaluate(9000), 1e-9);
            Assert.Throws<ArgumentException>(() => new TorqueCurve(new double[] { 2, 1 }, new double[] { 1, 1 }));
        }

        [Test]
        public void InvalidSpecsAreRejected()
        {
            _spec.GearRatios = new[] { 1.0, 2.0 };
            Assert.Throws<ArgumentException>(() => new DragSimulation(_spec));
            _spec = _kairo.ToSpec();
            _spec.MassKg = double.NaN;
            Assert.Throws<ArgumentException>(() => new DragSimulation(_spec));
        }

        [Test]
        public void TwentyRunsAreIdentical()
        {
            var first = Run(_spec).Result;
            for (int i = 0; i < 19; i++)
            {
                var r = Run(_spec).Result;
                Assert.AreEqual(first.ElapsedSeconds, r.ElapsedSeconds);
                Assert.AreEqual(first.TrapSpeedMps, r.TrapSpeedMps);
            }
        }

        [Test]
        public void QuarterMileIsInProvisionalBalanceWindow()
        {
            var r = Run(_spec).Result;
            TestContext.WriteLine($"ET {r.ElapsedSeconds:0.000} s, trap {r.TrapSpeedMps * 3.6:0.0} km/h");
            Assert.That(r.ElapsedSeconds, Is.InRange(15.0, 19.0));
            Assert.That(r.TrapSpeedMps * 3.6, Is.InRange(120, 155));
        }

        [Test]
        public void FinishTimeIsInterpolatedInsideTheTick()
        {
            double ticks = Run(_spec).Result.ElapsedSeconds / DragSimulation.TickSeconds;
            Assert.That(Math.Abs(ticks - Math.Round(ticks)), Is.GreaterThan(1e-6));
        }

        [Test]
        public void ShiftCutsTorqueForTheConfiguredDelay()
        {
            var s = new DragSimulation(_spec);
            for (int i = 0; i < 120; i++) s.Step(new DriveInput { Throttle = 1 });
            s.Step(new DriveInput { Throttle = 1, ShiftUp = true });
            Assert.AreEqual(2, s.Gear);
            Assert.AreEqual(0, s.EngineTorqueNm);
            int ticks = 1;
            while (s.IsShifting) { s.Step(new DriveInput { Throttle = 1 }); ticks++; }
            Assert.AreEqual(_spec.ShiftDelaySeconds, ticks * DragSimulation.TickSeconds, 2 * DragSimulation.TickSeconds);
            Assert.Greater(s.EngineTorqueNm, 0);
        }

        [Test]
        public void DownshiftThatWouldOverRevIsRefused()
        {
            var s = new DragSimulation(_spec);
            while (s.Gear < 3) s.Step(Drive(s, 6500));
            while (s.EngineRpm < 6400 || s.IsShifting) s.Step(new DriveInput { Throttle = 1 });
            s.Step(new DriveInput { Throttle = 1, ShiftDown = true });
            Assert.AreEqual(3, s.Gear);
        }

        [Test]
        public void LimiterCapsFirstGear()
        {
            var s = new DragSimulation(_spec);
            for (int i = 0; i < 1200; i++)
            {
                s.Step(new DriveInput { Throttle = 1 });
                Assert.LessOrEqual(s.EngineRpm, _spec.LimiterRpm);
            }
            Assert.Less(s.SpeedMps * 3.6, 70);
        }

        [Test]
        public void MoreGripAndBetterShiftsImproveTheTime()
        {
            double stock = Run(_spec).Result.ElapsedSeconds;
            double grip = Run(new TuningSetup { FinalDriveScale = 1, Parts = new[] { new PartSpec { tireGrip = 1.1f } } }.Apply(_spec)).Result.ElapsedSeconds;
            Assert.Less(grip, stock);
            Assert.Less(stock, Run(_spec, 4000).Result.ElapsedSeconds);
        }

        [Test]
        public void FinalDriveChangesTelemetryAndIsClamped()
        {
            double stock = Run(_spec).Result.ElapsedSeconds;
            Assert.AreNotEqual(stock, Run(new TuningSetup { FinalDriveScale = 0.85 }.Apply(_spec)).Result.ElapsedSeconds);
            Assert.AreEqual(_spec.FinalDrive * 1.2, new TuningSetup { FinalDriveScale = 9 }.Apply(_spec).FinalDrive, 1e-9);
        }

        [Test]
        public void EarlyThrottleIsAFalseStartUnlessBraked()
        {
            var race = new RaceSession(_spec);
            race.StartCountdown();
            race.Tick(new DriveInput { Throttle = 1 }, true);
            Assert.AreEqual(RacePhase.Countdown, race.Phase);
            race.Tick(new DriveInput { Throttle = 1 }, false);
            Assert.AreEqual(RacePhase.FalseStart, race.Phase);
            Assert.IsNull(race.Result);
            race.Restart();
            Assert.AreEqual(RacePhase.Staging, race.Phase);
        }

        private static double LaunchFrom(VehicleSpec spec, double rpm)
        {
            var race = new RaceSession(spec);
            double throttle = (rpm - spec.IdleRpm) / (spec.RedlineRpm - spec.IdleRpm);
            race.StartCountdown();
            while (race.Phase == RacePhase.Countdown) race.Tick(new DriveInput { Throttle = throttle }, true);
            Assert.AreEqual(rpm, race.Simulation.EngineRpm, 5);
            while (race.Phase == RacePhase.Running) race.Tick(Drive(race.Simulation, 6500), false);
            return race.Result.ElapsedSeconds;
        }

        [Test]
        public void LaunchRpmDecidesTheStart()
        {
            double bog = LaunchFrom(_spec, 900), good = LaunchFrom(_spec, 2500), burn = LaunchFrom(_spec, 6600);
            TestContext.WriteLine($"launch 900: {bog:0.000}  2500: {good:0.000}  6600: {burn:0.000}");
            Assert.Less(good, bog - 0.1);
            Assert.Less(good, burn - 0.3);
        }

        [Test]
        public void FirstLaunchTickContinuesFromStagedRpm()
        {
            var s = new DragSimulation(_spec);
            for (int i = 0; i < 120; i++) s.StepStaged(1);
            double staged = s.EngineRpm;
            s.Step(new DriveInput { Throttle = 1 });
            Assert.AreEqual(staged, s.EngineRpm, 200);
            Assert.IsTrue(s.WheelSpin);
        }

        [Test]
        public void ShiftDuringLaunchCutsAllDrive()
        {
            var s = new DragSimulation(_spec);
            for (int i = 0; i < 120; i++) s.StepStaged(1);
            for (int i = 0; i < 6; i++) s.Step(new DriveInput { Throttle = 1 });
            s.Step(new DriveInput { Throttle = 1, ShiftUp = true });
            Assert.IsTrue(s.IsShifting);
            while (s.IsShifting)
            {
                double before = s.SpeedMps;
                s.Step(new DriveInput { Throttle = 1 });
                if (!s.IsShifting) break;
                Assert.Less(s.SpeedMps, before);
                Assert.IsFalse(s.WheelSpin);
            }
        }

        [Test]
        public void SlowFramesDoNotMoveInputBackInTime()
        {
            const double dt = DragSimulation.TickSeconds, stagedThrottle = 0.28;
            var probe = new RaceSession(_spec);
            probe.StartCountdown();
            double green = 0;
            while (probe.Phase == RacePhase.Countdown) { probe.Tick(new DriveInput { Throttle = stagedThrottle }, true); green += dt; }

            foreach (double frame in new[] { 1 / 144.0, 1 / 60.0, 0.1, 0.45, 1.3 })
            {
                var race = new RaceSession(_spec);
                var clock = new FixedTickClock();
                var input = new InputTimeline();
                input.Brake(0, true);
                input.Throttle(0, stagedThrottle);
                race.StartCountdown();
                double release = green + 0.2, now = 0;
                bool sent = false;
                while (now < green + 2)
                {
                    now += frame;
                    if (!sent && release <= now) { input.Brake(release, false); input.Throttle(release, 1); sent = true; }
                    int ticks = clock.Advance(frame);
                    double last = now - clock.Alpha * dt;
                    for (int i = 0; i < ticks; i++)
                    {
                        var (drive, brake) = input.Sample(last - (ticks - 1 - i) * dt);
                        race.Tick(drive, brake);
                    }
                }
                Assert.AreNotEqual(RacePhase.FalseStart, race.Phase, "frame " + frame);
                Assert.AreEqual(0.2, now - race.ElapsedSeconds - green, 3 * dt + frame, "frame " + frame);
                while (race.Phase == RacePhase.Running) race.Tick(Drive(race.Simulation, 6500), false);
                Assert.AreEqual(0.2, race.Result.ReactionSeconds, 2 * dt, "frame " + frame);
            }
        }

        [Test]
        public void TimelineKeepsEveryShiftAndFlushDropsThem()
        {
            var input = new InputTimeline();
            input.Throttle(1, 0.5);
            input.Shift(1, true);
            input.Shift(1, true);
            Assert.IsFalse(input.Sample(0.9).drive.ShiftUp);
            Assert.IsTrue(input.Sample(1).drive.ShiftUp);
            Assert.IsTrue(input.Sample(1.1).drive.ShiftUp);
            Assert.IsFalse(input.Sample(1.2).drive.ShiftUp);
            input.Shift(2, false);
            input.Throttle(2, 1);
            input.Flush();
            var (drive, _) = input.Sample(3);
            Assert.IsFalse(drive.ShiftDown);
            Assert.AreEqual(1, drive.Throttle);
        }

        [Test]
        public void ClockKeepsSlowFramesAndRejectsSuspensions()
        {
            foreach (double frame in new[] { 1 / 144.0, 1 / 30.0, 0.4, 1.0 })
            {
                var clock = new FixedTickClock();
                int ticks = 0, frames = (int)Math.Round(12 / frame);
                for (int i = 0; i < frames; i++) ticks += clock.Advance(frame);
                Assert.AreEqual(720, ticks, 1, "frame " + frame);
            }
            var c = new FixedTickClock();
            Assert.AreEqual(-1, c.Advance(30));
            Assert.AreEqual(1, c.Advance(0.02));
        }

        [Test]
        public void RivalIsRepeatableFairAndBeatable()
        {
            double best = LaunchFrom(_spec, 2500), fastest = double.MaxValue, slowest = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                var a = RivalDriver.Simulate(_spec, seed);
                Assert.AreEqual(a.ElapsedSeconds, RivalDriver.Simulate(_spec, seed).ElapsedSeconds);
                Assert.That(a.ReactionSeconds, Is.InRange(0.24, 0.52));
                fastest = Math.Min(fastest, a.ElapsedSeconds);
                slowest = Math.Max(slowest, a.ElapsedSeconds);
            }
            TestContext.WriteLine($"rival ET {fastest:0.000} - {slowest:0.000}, good player {best:0.000}");
            Assert.Greater(slowest, fastest);
            Assert.Less(best, fastest + 0.05);
            Assert.IsTrue(RivalDriver.PlayerWins(new RaceResult { ElapsedSeconds = 17, ReactionSeconds = 0.1 }, new RaceResult { ElapsedSeconds = 16.9, ReactionSeconds = 0.4 }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TutorialFollowsTheRunAndHoldsOnlyTheFirstManualShift(bool automatic)
        {
            var race = new RaceSession(_spec);
            var guide = new TutorialGuide(6400, 7000, 5, automatic);
            void Tick(double throttle, bool brake, bool up = false)
            {
                race.Tick(new DriveInput { Throttle = throttle, ShiftUp = up }, brake);
                guide.Observe(race, brake);
            }

            Tick(0, false);
            Assert.AreEqual(TutorialStep.Brake, guide.Step);
            for (int i = 0; i < 120; i++) Tick(1, true);
            Assert.AreEqual(RacePhase.Staging, race.Phase, "too many revs must not start the countdown");
            for (int i = 0; i < 20; i++) Tick(0.28, true);
            Tick(0.28, false);
            Assert.AreEqual(TutorialStep.Brake, guide.Step);
            for (int i = 0; i < 300 && race.Phase == RacePhase.Staging; i++) Tick(0.28, true);
            Assert.AreEqual(TutorialStep.Countdown, guide.Step);
            while (race.Phase == RacePhase.Countdown) Tick(0.28, true);
            Assert.AreEqual(TutorialStep.Launch, guide.Step);

            int holds = 0;
            for (int i = 0; i < 3600 && race.Phase == RacePhase.Running; i++)
            {
                if (guide.Holding) holds++;
                Tick(1, false, guide.Holding || race.Simulation.EngineRpm >= 6500);
            }
            Assert.AreEqual(automatic ? 0 : 1, holds);
            Assert.AreEqual(TutorialStep.Done, guide.Step);
            Assert.IsFalse(guide.Holding);
            Assert.AreEqual(automatic ? 0 : 2, guide.GoodShifts);
            Assert.AreEqual(guide.GoodShifts, guide.TimedShifts);
            Assert.AreEqual(TutorialAdvice.None, guide.Advice(race.Result));
        }

        [TestCase(0.28, 0, 6500, TutorialAdvice.None)]
        [TestCase(0.28, 60, 6500, TutorialAdvice.Reaction)]
        [TestCase(0.05, 0, 6500, TutorialAdvice.LowRevs)]
        [TestCase(0.9, 0, 6500, TutorialAdvice.HighRevs)]
        [TestCase(0.28, 0, 9000, TutorialAdvice.LateShift)]
        [TestCase(0.28, 0, 5000, TutorialAdvice.EarlyShift)]
        public void TutorialAdviceMatchesTheMistake(double staging, int delay, double shiftRpm, TutorialAdvice expected)
        {
            var race = new RaceSession(_spec);
            var guide = new TutorialGuide(6400, 7000, 5, false);
            guide.Restart();
            race.StartCountdown();
            int limited = 0;
            for (int i = 0; i < 3600 && race.Phase != RacePhase.Finished; i++)
            {
                bool wait = race.Phase == RacePhase.Countdown || delay-- > 0;
                limited = race.Simulation.EngineRpm >= 6990 ? limited + 1 : 0;
                bool up = guide.Holding || race.Simulation.EngineRpm >= shiftRpm || limited > 20;
                race.Tick(new DriveInput { Throttle = wait ? staging : 1, ShiftUp = !wait && up && race.Simulation.SpeedMps > 6 }, wait);
                guide.Observe(race, wait);
            }
            Assert.AreEqual(expected, guide.Advice(race.Result), $"launch {guide.LaunchRpm:0} early {guide.EarlyShifts} late {guide.LateShifts} good {guide.GoodShifts}");
        }

        [Test]
        public void ReactionIsMeasuredSeparatelyFromElapsedTime()
        {
            var race = new RaceSession(_spec);
            race.StartCountdown();
            while (race.Phase == RacePhase.Countdown) race.Tick(default, false);
            for (int i = 0; i < 30; i++) race.Tick(default, false);
            while (race.Phase == RacePhase.Running) race.Tick(Drive(race.Simulation, 6500), false);
            Assert.AreEqual(0.5, race.Result.ReactionSeconds, 1e-9);
            Assert.AreEqual(Run(_spec).Result.ElapsedSeconds, race.Result.ElapsedSeconds, 1e-9);
        }
    }
}
