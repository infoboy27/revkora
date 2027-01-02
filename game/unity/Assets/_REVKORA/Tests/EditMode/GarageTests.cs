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

        private GarageService Open() => new GarageService(new SaveStore(_path));

        [Test]
        public void PurchaseTuningAndBestTimeSurviveReload()
        {
            var g = Open();
            Assert.AreEqual(5000, g.Credits);
            Assert.IsTrue(g.TryBuyTire("sport", 600));
            Assert.IsFalse(g.TryBuyTire("sport", 600));
            g.SetFinalDrive(1.1);
            Assert.IsTrue(g.RecordRun("a", 17));
            Assert.IsFalse(g.RecordRun("b", 18));

            g = Open();
            Assert.AreEqual(4600, g.Credits);
            Assert.AreEqual("sport", g.Data.equippedTire);
            Assert.AreEqual(1.1f, g.Data.finalDriveScale);
            Assert.AreEqual(17, g.Data.bestElapsedSeconds);
        }

        [Test]
        public void RunRewardIsPaidOnce()
        {
            var g = Open();
            g.RecordRun("same", 17);
            g.RecordRun("same", 16);
            Assert.AreEqual(5100, g.Credits);
            Assert.AreEqual(17, g.Data.bestElapsedSeconds);
        }

        [Test]
        public void UnaffordableOrUnownedPartsAreRefused()
        {
            var g = Open();
            Assert.IsFalse(g.TryBuyTire("gold", 5001));
            Assert.IsFalse(g.EquipTire("gold"));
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
                    // One mesh per part, plus the contact shadow shared by every level.
                    CollectionAssert.AreEquivalent(ids, lod.renderers.Where(r => r.name != "ground_shadow").Select(r => r.GetComponentInParent<PartSlot>().slotId));
                    Assert.AreEqual(1, lod.renderers.Count(r => r.name == "ground_shadow"));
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
