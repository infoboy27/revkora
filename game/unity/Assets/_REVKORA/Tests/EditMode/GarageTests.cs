using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Revkora.Blockchain;
using Revkora.Core;
using Revkora.Economy;
using Revkora.Garage;
using Revkora.Persistence;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.Tuning;
using Revkora.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Revkora.Tests.EditMode
{
    public class GarageTests
    {
        private string _path;

        [SetUp] public void SetUp() => _path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N") + ".json");

        [TearDown]
        public void TearDown()
        {
            foreach (var s in new[] { "", ".bak", ".tmp" }) File.Delete(_path + s);
        }

        private GarageService Open() => new GarageService(new SaveStore(_path), Parts);
        private static PartSpec[] Parts => PartCatalog.Default.parts;
        private static PartSpec Part(UpgradeSlot slot, int level) => PartCatalog.Default.Find(slot, level);

        [Test]
        public void PurchaseTuningAndBestTimeSurviveReload()
        {
            var g = Open();
            Assert.AreEqual(5000, g.Credits);
            Assert.IsTrue(g.TryBuy(Part(UpgradeSlot.Tires, 1)));
            Assert.IsFalse(g.TryBuy(Part(UpgradeSlot.Tires, 1)));
            g.SetFinalDrive(1.1);
            Assert.IsTrue(g.RecordRun("a", 17));
            Assert.IsFalse(g.RecordRun("b", 18));

            g = Open();
            Assert.AreEqual(4600, g.Credits);
            Assert.AreEqual(1, g.Equipped(UpgradeSlot.Tires).level);
            Assert.AreEqual(1.1f, g.Car.finalDriveScale);
            Assert.AreEqual(17, g.Car.bestElapsedSeconds);
        }

        [Test]
        public void StyleSurvivesReloadAndNeverTouchesTheMatchingTime()
        {
            var g = Open();
            g.RecordRun("a", 17, true);
            double matched = g.SetupBestSeconds;
            g.EditStyle(c => { c.paint = "#1A4FB4"; c.finish = 2; c.plate = PlateText.Clean("jfm-27"); });
            g.SetFlag("do");
            Assert.IsFalse(g.OwnsWheels("turbine"));
            long before = g.Credits;
            Assert.IsTrue(g.TryBuyWheels("turbine", 700));
            Assert.IsFalse(g.TryBuyWheels("turbine", 700), "a design is paid once");
            g.EditStyle(c => c.wheels = "turbine");

            g = Open();
            Assert.AreEqual(before - 700, g.Credits);
            Assert.AreEqual(("#1A4FB4", 2, "JFM-27", "turbine", "do"), (g.Car.paint, g.Car.finish, g.Car.plate, g.Car.wheels, g.Data.flag));
            Assert.AreEqual(1, g.Car.wins);
            Assert.AreEqual(matched, g.SetupBestSeconds);

            g.SelectCar("kairo_r6");
            g.EditStyle(c => c.paint = "#0C0E12");
            Assert.AreEqual("", g.Car.paint, "a car that is not owned keeps its factory look");
            Assert.IsTrue(g.OwnsWheels("turbine"), "wheels fit every car");
        }

        [Test]
        public void InterHasEveryCharacterOfBothLanguages()
        {
            foreach (var weight in new[] { "Regular", "SemiBold", "Bold" })
            {
                var font = Resources.Load<TMPro.TMP_FontAsset>($"Fonts/Inter-{weight} SDF");
                Assert.NotNull(font, weight);
                foreach (var entry in Strings.All)
                    foreach (char c in entry.Value.en + entry.Value.es)
                        if (c != '\n') Assert.IsTrue(font.HasCharacter(c), $"{weight} lacks '{c}' of {entry.Key}");
            }
        }

        [Test]
        public void CupLocksTheSetupAndPaysOneTrophyToTheCar()
        {
            var g = Open();
            Assert.IsTrue(g.TryBuy(Part(UpgradeSlot.Tires, 1)));
            Assert.IsTrue(g.EnterCup(0, 1, 15.5, 42));
            Assert.IsFalse(g.EnterCup(0, 1, 15.5, 43), "one cup at a time");
            long before = g.Credits;
            g.Unequip(UpgradeSlot.Tires);
            g.SetFinalDrive(1.1);
            Assert.IsFalse(g.TryBuy(Part(UpgradeSlot.Turbo, 1)));
            Assert.AreEqual((1, 1f, before), (g.Equipped(UpgradeSlot.Tires).level, g.Car.finalDriveScale, g.Credits));

            string id = g.Data.cup.id;
            Assert.IsFalse(g.FinishCupRound(id, 0, true, 3, 1000));
            Assert.IsFalse(g.FinishCupRound(id, 0, true, 3, 1000), "a round counts once");
            g = Open();
            Assert.AreEqual((1, 42, 15.5), (g.Data.cup.round, g.Data.cup.seed, g.Data.cup.seconds));
            g.FinishCupRound(id, 1, true, 3, 1000);
            g.SelectCar("kairo_r6");
            Assert.IsFalse(g.SetupLocked);
            Assert.IsTrue(g.FinishCupRound(id, 2, true, 3, 1000));
            Assert.IsFalse(g.FinishCupRound(id, 2, true, 3, 1000));
            Assert.AreEqual(before + 1000, g.Credits);
            Assert.IsEmpty(g.Car.trophies, "the trophy belongs to the car that raced");

            g = Open();
            g.SelectCar("kairo_c1");
            Assert.AreEqual((0, 1, 1), (g.Car.trophies[0].raceClass, g.Car.trophies[0].tier, g.Car.trophies[0].count));
            Assert.IsTrue(g.WonCup(0, 1));
            Assert.IsFalse(g.WonCup(0, 2));
            Assert.IsFalse(g.InCup);
            g.EnterCup(0, 2, 14.5, 7);
            g.FinishCupRound(g.Data.cup.id, 0, false, 3, 1000);
            Assert.IsFalse(g.InCup, "a loss ends the cup");
            Assert.AreEqual(before + 1000, g.Credits);
        }

        [TestCase("jfm 27", "JFM 27")]
        [TestCase("  a--b  c ", "A--B C")]
        [TestCase("ñandú<b>!", "ANDB")]
        [TestCase("ABCDEFGHIJ", "ABCDEFGH")]
        [TestCase(null, "")]
        public void PlatesKeepOnlyPlainCharacters(string typed, string plate) => Assert.AreEqual(plate, PlateText.Clean(typed));

        [Test]
        public void EveryWheelDesignHasMeshesForBothSides()
        {
            Assert.AreEqual(5, WheelCatalog.Default.styles.Length);
            foreach (var w in WheelCatalog.Default.styles)
                foreach (var side in new[] { w.left, w.right })
                {
                    Assert.AreEqual(VehicleVisual.LodCount, side.Length);
                    foreach (var mesh in side) { Assert.NotNull(mesh); Assert.AreEqual(3, mesh.subMeshCount, mesh.name); }
                }
        }

        [Test]
        public void OnePartPerSlotAndRemovedPartsStayOwned()
        {
            var g = Open();
            g.TryBuy(Part(UpgradeSlot.Engine, 1));
            g.TryBuy(Part(UpgradeSlot.Engine, 2));
            Assert.AreEqual(2800, g.Credits);
            Assert.AreEqual(2, g.Installed().Single().level);
            g.Unequip(UpgradeSlot.Engine);
            Assert.IsEmpty(Open().Installed());
            Assert.IsTrue(g.Equip(Part(UpgradeSlot.Engine, 1)));
            Assert.AreEqual(2800, g.Credits);
        }

        [Test]
        public void SaveFromBeforeTheCatalogKeepsItsSportTires()
        {
            File.WriteAllText(_path, "{\"version\":1,\"ledger\":[{\"key\":\"starting-balance\",\"amount\":5000},{\"key\":\"buy:tire_sport\",\"amount\":-600}],\"ownedParts\":[\"tire_sport\"],\"equippedTire\":\"tire_sport\"}");
            Open();
            var g = Open();
            Assert.AreEqual(4400, g.Credits);
            Assert.AreEqual(UpgradeSlot.Tires, g.Installed().Single().slot);
        }

        [Test]
        public void EveryUpgradeHelpsAndTheFullBuildIsMuchFaster()
        {
            Assert.AreEqual(Parts.Length, Parts.Select(p => p.id).Distinct().Count());
            var stock = AssetDatabase.LoadAssetAtPath<VehicleDefinition>("Assets/_REVKORA/ScriptableObjects/KairoC1.asset").ToSpec();
            double Et(params PartSpec[] parts) => PerformanceEstimate.Run(new TuningSetup { FinalDriveScale = 1, Parts = parts }.Apply(stock)).ElapsedSeconds;
            double baseline = Et();
            foreach (UpgradeSlot slot in Enum.GetValues(typeof(UpgradeSlot)))
            {
                double one = Et(Part(slot, 1)), two = Et(Part(slot, 2));
                TestContext.WriteLine($"{slot}: {baseline:0.000} {one:0.000} {two:0.000}");
                Assert.Less(one, baseline, slot + " 1");
                Assert.Less(two, one, slot + " 2");
            }
            var full = Parts.Where(p => p.level == 2).ToArray();
            var spec = new TuningSetup { FinalDriveScale = 1, Parts = full }.Apply(stock);
            TestContext.WriteLine($"full: {Et(full):0.000} {spec.Torque.Peaks(900, 6600)} {spec.MassKg}");
            Assert.That(Et(full), Is.InRange(13.0, 15.0));
            Assert.That(spec.Torque.Peaks(900, 6600).hp, Is.InRange(190, 220));
            Assert.Less(spec.Torque.Evaluate(2000), stock.Torque.Evaluate(2000) * 1.0, "the full build trades low torque for power");
        }

        /// <summary>Also writes Logs/audio/shift.wav, so the sound can be reviewed without playing.</summary>
        [Test]
        public void GearChangeGlidesAndCutsTheEngineNote()
        {
            const int rate = 48000;
            var synth = new Revkora.Audio.EngineSynth(rate);
            var all = new List<float>();
            float[] Play(float rpm, float load, double seconds)
            {
                synth.Set(rpm, load, false, 1, 0.5f);
                var block = new float[(int)(rate * seconds)];
                synth.Render(block, 1);
                all.AddRange(block);
                return block;
            }
            double Loud(float[] x) => Math.Sqrt(x.Average(v => v * v));
            foreach (var (from, to) in new[] { (6500, 3700), (6500, 4530), (6500, 5020) })
            {
                float[] pulling = null;
                for (int rpm = to; rpm <= from; rpm += 50) pulling = Play(rpm, 1, 0.03);
                synth.Shift(0.25f);
                Play(to, 0, 0.05);
                Assert.Greater(synth.HeardRpm, to + 0.3 * (from - to), "pitch must not jump");
                Assert.Less(Loud(Play(to, 0, 0.1)), Loud(pulling), "the throttle is shut");
                Play(to, 0, 0.1);
                Assert.AreEqual(to, synth.HeardRpm, 0.1 * (from - to));
            }
            Play(5100, 1, 0.5);
            Assert.IsTrue(all.All(v => !float.IsNaN(v) && Math.Abs(v) <= 1));
            Directory.CreateDirectory("Logs/audio");
            using var file = new BinaryWriter(File.Create("Logs/audio/shift.wav"));
            file.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); file.Write(36 + all.Count * 2);
            file.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); file.Write(16); file.Write((short)1); file.Write((short)1);
            file.Write(rate); file.Write(rate * 2); file.Write((short)2); file.Write((short)16);
            file.Write(System.Text.Encoding.ASCII.GetBytes("data")); file.Write(all.Count * 2);
            foreach (var v in all) file.Write((short)(v * 32000));
        }

        [Test]
        public void RunRewardIsPaidOnce()
        {
            var g = Open();
            g.RecordRun("same", 17);
            g.RecordRun("same", 16);
            Assert.AreEqual(5100, g.Credits);
            Assert.AreEqual(17, g.Car.bestElapsedSeconds);
        }

        [Test]
        public void UnaffordableOrUnownedPartsAreRefused()
        {
            var g = Open();
            var gold = new PartSpec { id = "gold", priceCredits = 5001 };
            Assert.IsFalse(g.TryBuy(gold));
            Assert.IsFalse(g.Equip(gold));
            Assert.AreEqual(5000, g.Credits);
        }

        [Test]
        public void CorruptSaveRecoversFromBackup()
        {
            var g = Open();
            g.RecordRun("a", 17);
            g.RecordRun("b", 16);
            File.WriteAllText(_path, "{ broken");
            Assert.AreEqual(5100, Open().Credits);
        }

        [Test]
        public void InterruptedSaveRecoversTheFinishedTemporaryFile()
        {
            var g = Open();
            g.RecordRun("a", 17);
            File.Move(_path, _path + ".tmp");
            Assert.AreEqual(5100, Open().Credits);
            File.WriteAllText(_path + ".tmp", "{ half");
            Assert.DoesNotThrow(() => Open());
        }

        [Test]
        public void PhonesStartOnASafeLevelAndStepDownOnlyWhenSustained()
        {
            Assert.AreEqual(0, Revkora.Core.DeviceTier.StartLevel(1850, 4));
            Assert.AreEqual(0, Revkora.Core.DeviceTier.StartLevel(8000, 4));
            Assert.AreEqual(1, Revkora.Core.DeviceTier.StartLevel(5800, 8));
            var budget = new Revkora.Core.FrameBudget();
            for (int i = 0; i < 299; i++) budget.Add(i == 10 ? 3 : 1 / 60.0);
            for (int i = 0; i < 5; i++) budget.Add(0.05);
            Assert.IsFalse(budget.Exceeded);
            for (int i = 0; i < 600; i++) budget.Add(1 / 34.0);
            Assert.IsTrue(budget.Exceeded);
            budget.Reset();
            Assert.IsFalse(budget.Exceeded);
        }

        [Test]
        public void StrongDevicesStartHigherAndOnlyMeasuredSpareTimeStepsUp()
        {
            Assert.AreEqual(3, Revkora.Core.DeviceTier.StartLevel(7600, 6, apple: true), "iPhone 16 Pro Max");
            Assert.AreEqual(2, Revkora.Core.DeviceTier.StartLevel(11300, 8));
            Assert.AreEqual(1, Revkora.Core.DeviceTier.DesktopLevel(1024));
            Assert.AreEqual(3, Revkora.Core.DeviceTier.DesktopLevel(12000));
            CollectionAssert.AreEqual(new[] { "Low", "Medium", "High", "Ultra" }, QualitySettings.names);
            var budget = new Revkora.Core.FrameBudget();
            for (int i = 0; i < 300; i++) budget.Add(1 / 60.0);
            Assert.IsFalse(budget.Spare, "no GPU times, no step up");
            for (int i = 0; i < 300; i++) budget.Add(1 / 60.0, 0.012);
            Assert.IsFalse(budget.Spare);
            for (int i = 0; i < 300; i++) budget.Add(1 / 60.0, 0.004);
            Assert.IsTrue(budget.Spare);
            for (int i = 0; i < 300; i++) budget.Add(1 / 30.0, 0.004);
            Assert.IsFalse(budget.Spare);
        }

        [Test]
        public void WorkshopIsThreeCheapUnlitMeshes()
        {
            var meshes = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_REVKORA/Art/Garage/rvk_garage_workshop.fbx").GetComponentsInChildren<MeshFilter>();
            CollectionAssert.AreEquivalent(new[] { "rvk_garage_room", "rvk_garage_floor", "rvk_garage_props" }, meshes.Select(m => m.name));
            Assert.Less(meshes.Sum(m => m.sharedMesh.triangles.Length / 3), 30000);
            foreach (var mesh in meshes)
            {
                var baked = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_REVKORA/Art/Garage/{mesh.name}.mat");
                StringAssert.EndsWith("Unlit", baked.shader.name);
                Assert.AreEqual(mesh.name, baked.mainTexture.name);
            }
        }

        [Test]
        public void ControlArtIsAvailableAtRuntime()
        {
            foreach (var name in new[] { "button", "card", "frame", "lamp", "pedal_gas", "pedal_brake", "paddle_up", "paddle_down" })
                Assert.NotNull(Resources.Load<Sprite>("UI/" + name), name);
        }

        [Test]
        public void StripModulesAreCheapAndUnlit()
        {
            const string art = "Assets/_REVKORA/Art/Strip/";
            var meshes = AssetDatabase.LoadAssetAtPath<GameObject>(art + "rvk_strip_kit.fbx").GetComponentsInChildren<MeshFilter>();
            Assert.AreEqual(4, meshes.Length);
            Assert.Less(meshes.Sum(m => m.sharedMesh.triangles.Length / 3), 6000);
            var road = meshes.Single(m => m.name.EndsWith("road")).GetComponent<MeshRenderer>().bounds;
            Assert.AreEqual(50, road.size.z, 0.01f, "modules must meet every 50 m");
            Assert.AreEqual(0, road.max.y, 0.001f, "cars drive at y = 0");
            foreach (var part in new[] { "road", "verge", "yard", "sky" })
                Assert.NotNull(AssetDatabase.LoadAssetAtPath<Material>(art + $"rvk_strip_{part}.mat").mainTexture, part);
        }

        [Test]
        public void WinPaysTheWinReward()
        {
            var g = Open();
            g.RecordRun("a", 17, true);
            Assert.AreEqual(5150, g.Credits);
        }

        [Test]
        public void EngineSynthIsAudibleBoundedAndFollowsVolume()
        {
            var synth = new Revkora.Audio.EngineSynth(48000);
            synth.Set(6500, 1, true, 1);
            synth.Beep(660);
            synth.Shift();
            var data = new float[48000];
            synth.Render(data, 2);
            Assert.IsTrue(data.All(x => !float.IsNaN(x) && Math.Abs(x) <= 1));
            Assert.Greater(data.Max(x => Math.Abs(x)), 0.1f);
            synth.Set(6500, 1, true, 0);
            synth.Render(new float[48000], 2);
            var silent = new float[4800];
            synth.Render(silent, 2);
            Assert.Less(silent.Max(x => Math.Abs(x)), 1e-3f);
        }

        [Test]
        public void LedgerRejectsDuplicateKeysAndOverdraft()
        {
            var ledger = new CreditsLedger(new List<LedgerEntry>());
            Assert.IsTrue(ledger.TryApply("a", 10, ""));
            Assert.IsFalse(ledger.TryApply("a", 10, ""));
            Assert.IsFalse(ledger.TryApply("b", -11, ""));
            Assert.AreEqual(10, ledger.Balance);
        }

        [Test]
        public void MockOwnershipWorksAndOutageGrantsNothing()
        {
            var mock = new MockOwnershipProvider(new[] { new ChainAsset { AssetId = "car-1", OwnerId = "test-owner" } });
            Assert.IsTrue(mock.OwnsAsync("test-owner", "car-1").Result);
            Assert.IsFalse(mock.OwnsAsync("other", "car-1").Result);
            Assert.AreEqual(1, mock.GetInventoryAsync("test-owner").Result.Count);
            mock.IsAvailable = false;
            Assert.IsFalse(mock.OwnsAsync("test-owner", "car-1").Result);
            Assert.IsFalse(new DisabledOwnershipProvider().OwnsAsync("test-owner", "car-1").Result);
        }

        [Test]
        public void GameplayDoesNotDependOnBlockchain()
        {
            foreach (var type in new[] { typeof(GarageService), typeof(VehicleDefinition), typeof(Racing.RaceSession), typeof(Physics.DragSimulation) })
                Assert.IsFalse(type.Assembly.GetReferencedAssemblies().Any(a => a.Name == "Revkora.Blockchain"), type.Name);
        }

        [Test]
        public void EveryStringHasBothLanguages()
        {
            foreach (var s in Strings.All)
            {
                Assert.IsNotEmpty(s.Value.en, s.Key);
                Assert.IsNotEmpty(s.Value.es, s.Key);
            }
        }

        [Test]
        public void KairoPrefabHasSwappablePartsAndLods()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<VehicleDefinition>("Assets/_REVKORA/ScriptableObjects/KairoC1.asset").prefab;
            var car = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var visual = car.GetComponent<VehicleVisual>();
                var ids = visual.Slots.Select(s => s.slotId).ToArray();
                foreach (var id in new[] { "chassis", "hood", "bumper_front", "bumper_rear", "spoiler", "engine", "wheel_FL", "wheel_FR", "wheel_RL", "wheel_RR", "brake_FL" })
                    CollectionAssert.Contains(ids, id);
                foreach (var lod in car.GetComponent<LODGroup>().GetLODs())
                {
                    // One mesh per part, plus the contact shadow, plates and door flags shared by every level.
                    CollectionAssert.AreEquivalent(ids, lod.renderers.Select(r => r.GetComponentInParent<PartSlot>()).Where(s => s != null).Select(s => s.slotId));
                    CollectionAssert.AreEquivalent(new[] { "ground_shadow", "plate_front", "plate_rear", "plate_text", "plate_text", "flag_left", "flag_right" },
                        lod.renderers.Where(r => r.GetComponentInParent<PartSlot>() == null).Select(r => r.name));
                }
                var front = visual.Slots.First(s => s.slotId == "wheel_FL").transform.position;
                Assert.Greater(front.z, 1);
                Assert.Less(front.x, 0);
                Assert.AreEqual(0.3f, front.y, 0.01f);

                foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var material in r.sharedMaterials.Where(m => m.name == "rvk_paint_silver" || m.name == "rvk_rubber"))
                        Assert.NotNull(material.GetTexture("_BaseMap"), r.name);
                var paint = car.GetComponentsInChildren<MeshFilter>(true).First(f => f.name.EndsWith("hood_lod2")).sharedMesh;
                Assert.IsTrue(paint.uv.All(uv => uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1));

                string quality = File.ReadAllText("ProjectSettings/QualitySettings.asset");
                Assert.AreEqual(2, quality.Split(new[] { "maximumLODLevel: 1" }, StringSplitOptions.None).Length - 1, "phones must skip LOD0");

                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Assert.IsTrue(visual.FitPart("spoiler", part));
                Assert.IsFalse(visual.FitPart("missing", part));
                UnityEngine.Object.DestroyImmediate(part);
                Assert.AreEqual(1, visual.Slots.First(s => s.slotId == "spoiler").transform.childCount);
            }
            finally { UnityEngine.Object.DestroyImmediate(car); }
        }
    }
}
