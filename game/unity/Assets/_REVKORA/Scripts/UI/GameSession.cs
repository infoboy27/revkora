using System.Collections.Generic;
using Revkora.Core;
using Revkora.Garage;
using Revkora.Persistence;
using Revkora.Physics;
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

        public static VehicleSpec TunedSpec(VehicleDefinition vehicle) => TunedSpec(vehicle, Garage.Installed());

        public static VehicleSpec TunedSpec(VehicleDefinition vehicle, IReadOnlyList<PartSpec> parts) =>
            new TuningSetup { FinalDriveScale = Garage.Data.finalDriveScale, Parts = parts }.Apply(vehicle.ToSpec());

        /// <summary>Turbo whistle and blow-off strength for the installed parts.</summary>
        public static float Boost => (Garage.Equipped(UpgradeSlot.Turbo)?.level ?? 0) * 0.5f;
    }
}
