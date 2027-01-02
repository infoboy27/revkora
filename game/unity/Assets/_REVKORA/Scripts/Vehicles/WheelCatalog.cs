using System;
using UnityEngine;

namespace Revkora.Vehicles
{
    /// <summary>One wheel design: three levels of detail per side, drawn at 0.30 m and scaled to each car.</summary>
    [Serializable]
    public class WheelStyle
    {
        public string id;
        public int priceCredits;
        public Mesh[] left, right;
    }

    /// <summary>Wheel designs any car can fit. An empty id means the wheels the car came with.</summary>
    public sealed class WheelCatalog : ScriptableObject
    {
        public const float DrawnRadius = 0.3f;
        public WheelStyle[] styles;

        public WheelStyle Find(string id) => Array.Find(styles, s => s.id == id);

        private static WheelCatalog _default;
        public static WheelCatalog Default => _default != null ? _default : _default = Resources.Load<WheelCatalog>("WheelCatalog");
    }
}
