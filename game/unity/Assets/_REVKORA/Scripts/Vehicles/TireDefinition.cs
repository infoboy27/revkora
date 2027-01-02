using UnityEngine;

namespace Revkora.Vehicles
{
    [CreateAssetMenu(menuName = "REVKORA/Tire Definition")]
    public sealed class TireDefinition : ScriptableObject
    {
        public string id;
        public float grip;
        public int priceCredits;
    }
}
