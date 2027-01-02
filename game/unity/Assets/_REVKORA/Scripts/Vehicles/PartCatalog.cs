using System;
using Revkora.Tuning;
using UnityEngine;

namespace Revkora.Vehicles
{
    /// <summary>All upgrades on sale. Provisional balance: edit the asset, not code.</summary>
    [CreateAssetMenu(menuName = "REVKORA/Part Catalog")]
    public sealed class PartCatalog : ScriptableObject
    {
        public PartSpec[] parts;

        public PartSpec Find(UpgradeSlot slot, int level) => Array.Find(parts, p => p.slot == slot && p.level == level);

        private static PartCatalog _default;
        public static PartCatalog Default => _default != null ? _default : _default = Resources.Load<PartCatalog>("PartCatalog");
    }
}
