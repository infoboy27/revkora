using System.Collections.Generic;
using Revkora.Core;
using Revkora.Garage;
using Revkora.Persistence;
using Revkora.Physics;
using Revkora.Racing;
using Revkora.Tuning;
using Revkora.Vehicles;
using UnityEngine;

namespace Revkora.UI
{
    public static class SceneNames
    {
        public const string Boot = "Boot";
        public const string Garage = "Garage";
        public const string Strip = "Strip";
    }

    /// <summary>Holds the local garage between scenes.</summary>
    public static class GameSession
    {
        /// <summary>Tests set this before loading a scene so they never touch the player's save.</summary>
        public static string SavePathOverride;
        /// <summary>Set by the garage; the strip consumes it when it opens.</summary>
        public static bool TutorialRequested;
        /// <summary>Set by the garage to race the next cup round; the strip consumes it when it opens.</summary>
        public static bool CupRequested;
        private static Cup _cup;
        private static GarageService _garage;

        public static GarageService Garage
        {
            get
            {
                if (_garage != null) return _garage;
                _garage = new GarageService(new SaveStore(SavePathOverride ?? SaveStore.DefaultPath), PartCatalog.Default.parts);
                Strings.Spanish = _garage.Data.spanish;
                return _garage;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            _garage = null;
            TutorialRequested = CupRequested = false;
            _cup = null;
        }

        private static RaceCar[] Entries => System.Array.ConvertAll(VehicleCatalog.Default.vehicles, Entry);

        /// <summary>The cup in progress, rebuilt from the save when needed, or null.</summary>
        public static Cup Cup
        {
            get
            {
                var s = Garage.Data.cup;
                if (!Garage.InCup) return _cup = null;
                if (_cup == null || _cup.Seed != s.seed || _cup.PlayerSeconds != s.seconds || (int)_cup.Class != s.raceClass)
                    _cup = new Cup((RaceClass)s.raceClass, s.seconds, Entries, PartCatalog.Default.parts, s.seed);
                return _cup;
            }
        }

        /// <summary>Enters the selected car in the cup of its class and time category.</summary>
        public static bool EnterCup(int seed)
        {
            double time = MatchSeconds();
            return Allowed(ChosenClass) && Garage.EnterCup((int)ChosenClass, TimeCategory.For(time), time, seed);
        }

        public const int DriverNames = 8;
        public static string DriverName(Cup cup, int slot) => Strings.Get("driver_" + (cup.Seed % DriverNames + slot) % DriverNames);

        public static VehicleDefinition Vehicle => VehicleCatalog.Default.Find(Garage.Data.selectedCar);

        public static RaceCar Entry(VehicleDefinition v) => new RaceCar
        {
            Id = v.id, Stock = v.ToSpec(), FactoryTurbo = v.factoryTurbo, Liters = v.displacementLiters,
            RearDrive = v.layout == DriveLayout.RearWheelDrive
        };

        public static bool Allowed(RaceClass c) => RaceRules.Allows(c, Entry(Vehicle), Garage.Installed());

        /// <summary>The class shown in the garage, legal for the car or not.</summary>
        public static RaceClass ChosenClass => (RaceClass)Mathf.Clamp(Garage.Data.raceClass, 0, System.Enum.GetValues(typeof(RaceClass)).Length - 1);

        /// <summary>The saved class, or Open when the current car is not legal for it.</summary>
        public static RaceClass Class
        {
            get
            {
                var c = (RaceClass)Garage.Data.raceClass;
                return System.Enum.IsDefined(typeof(RaceClass), c) && Allowed(c) ? c : RaceClass.Open;
            }
        }

        /// <summary>Time used for matching: the predicted clean run or a better recorded one with the same setup.</summary>
        public static double MatchSeconds()
        {
            double estimate = PerformanceEstimate.Run(TunedSpec(Vehicle)).ElapsedSeconds, best = Garage.SetupBestSeconds;
            return best > 0 && best < estimate ? best : estimate;
        }

        /// <summary>Dial-in written on the window: matching time, rounded down to hundredths, plus the driver's margin.</summary>
        public static double DialIn(double matchSeconds) => System.Math.Round(System.Math.Floor(matchSeconds * 100) / 100 + Garage.Car.dialOffset, 2);

        public static VehicleSpec TunedSpec(VehicleDefinition vehicle) => TunedSpec(vehicle, Garage.Installed());

        public static VehicleSpec TunedSpec(VehicleDefinition vehicle, IReadOnlyList<PartSpec> parts) =>
            new TuningSetup { FinalDriveScale = Garage.Car.finalDriveScale, Parts = parts }.Apply(vehicle.ToSpec());

        /// <summary>Turbo whistle and blow-off strength for the installed parts.</summary>
        public static float Boost => Mathf.Max(Vehicle.factoryTurbo ? 0.5f : 0, (Garage.Equipped(UpgradeSlot.Turbo)?.level ?? 0) * 0.5f);
    }
}
