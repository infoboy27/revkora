using System.Collections.Generic;
using UnityEngine;

namespace Revkora.Vehicles
{
    /// <summary>Presentation only: wheel rotation and swappable parts. Never feeds the simulation.</summary>
    [RequireComponent(typeof(LODGroup))]
    public sealed class VehicleVisual : MonoBehaviour
    {
        public const int LodCount = 3;
        private static readonly float[] ScreenHeights = { 0.15f, 0.05f, 0.005f };

        [SerializeField] private float wheelRadius = 0.3f;
        private readonly List<Transform> _front = new List<Transform>(), _rear = new List<Transform>();

        public float WheelRadius { set => wheelRadius = value; }
        public PartSlot[] Slots => GetComponentsInChildren<PartSlot>(true);

        private void Awake()
        {
            foreach (var slot in Slots)
                if (slot.slotId.StartsWith("wheel_")) (slot.slotId[6] == 'F' ? _front : _rear).Add(slot.transform);
        }

        /// <summary>Turns the wheels of the chosen axles; on the dyno only the driven ones move.</summary>
        public void SetDistance(float meters, bool front = true, bool rear = true)
        {
            var spin = Quaternion.Euler(meters / wheelRadius * Mathf.Rad2Deg % 360f, 0, 0);
            if (front) foreach (var w in _front) w.localRotation = spin;
            if (rear) foreach (var w in _rear) w.localRotation = spin;
        }

        /// <summary>Fits a part whose root sits at the slot pivot. Returns false for an unknown slot.</summary>
        public bool FitPart(string slotId, GameObject partPrefab)
        {
            var slot = System.Array.Find(Slots, s => s.slotId == slotId);
            if (slot == null) return false;
            for (int i = slot.transform.childCount - 1; i >= 0; i--)
            {
                var old = slot.transform.GetChild(i);
                old.SetParent(null);
                if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            }
            if (partPrefab != null) Instantiate(partPrefab, slot.transform, false);
            RebuildLods();
            return true;
        }

        public void RebuildLods()
        {
            var byLevel = new List<Renderer>[LodCount];
            for (int i = 0; i < LodCount; i++) byLevel[i] = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                int level = System.Array.FindIndex(new[] { "_lod0", "_lod1", "_lod2" }, s => r.name.EndsWith(s));
                if (level >= 0) byLevel[level].Add(r);
                else foreach (var list in byLevel) list.Add(r);
            }
            var lods = new LOD[LodCount];
            for (int i = 0; i < LodCount; i++) lods[i] = new LOD(ScreenHeights[i], byLevel[i].ToArray());
            var group = GetComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();
        }
    }
}
