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
            TutorialRequested = false;
        }

        public static VehicleDefinition Vehicle => VehicleCatalog.Default.Find(Garage.Data.selectedCar);

        public static RaceCar Entry(VehicleDefinition v) => new RaceCar
        {
            Id = v.id, Stock = v.ToSpec(), FactoryTurbo = v.factoryTurbo, Liters = v.displacementLiters,
            RearDrive = v.layout == DriveLayout.RearWheelDrive
        };

        public static bool Allowed(RaceClass c) => RaceRules.Allows(c, Entry(Vehicle), Garage.Installed());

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
