using System;
using UnityEngine;

namespace Revkora.Vehicles
{
    /// <summary>Every car in the game, in showroom order. The first one is free.</summary>
    [CreateAssetMenu(menuName = "REVKORA/Vehicle Catalog")]
    public sealed class VehicleCatalog : ScriptableObject
    {
        public VehicleDefinition[] vehicles;

        public VehicleDefinition Find(string id) => Array.Find(vehicles, v => v.id == id) ?? vehicles[0];

        private static VehicleCatalog _default;
        public static VehicleCatalog Default => _default != null ? _default : _default = Resources.Load<VehicleCatalog>("VehicleCatalog");
    }
}
