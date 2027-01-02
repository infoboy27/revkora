using Revkora.Vehicles;
using UnityEngine;

namespace Revkora.UI
{
    /// <summary>
    /// Puts a car on the workshop rollers: the driven wheels rest in the cradle, the others stay on the floor and straps
    /// hold the body. Presentation only. Positions match dyno() in tools/blender/build_garage.py.
    /// </summary>
    public sealed class DynoBay : MonoBehaviour
    {
        private const float RollerRadius = 0.17f, HalfSpacing = 0.24f;

        /// <summary>Second set of rollers, rolled in only for all-wheel drive.</summary>
        [SerializeField] private GameObject secondRollers;
        [SerializeField] private Transform[] straps;
        /// <summary>Height of the workshop floor and of the roller axles.</summary>
        [SerializeField] private float floor, axle;

        private VehicleVisual _car;
        private Transform _home;
        private Vector3 _position;
        private Quaternion _rotation;
        private bool _front, _rear;

        public bool Mounted => _car != null;

        public void Mount(VehicleVisual car, VehicleDefinition vehicle)
        {
            Unmount();
            _car = car;
            _home = car.transform.parent;
            _front = vehicle.layout != DriveLayout.RearWheelDrive;
            _rear = vehicle.layout != DriveLayout.FrontWheelDrive;
            bool all = _front && _rear;
            float radius = vehicle.tireRadiusM, half = vehicle.wheelbaseM / 2;
            // Wheel centre resting between two rollers, above a wheel standing on the floor.
            float reach = RollerRadius + radius;
            float lift = axle + Mathf.Sqrt(reach * reach - HalfSpacing * HalfSpacing) - (floor + radius);

            // Front drive faces the monitor and rear drive faces the room, so the free axle always has floor under it.
            bool facesRoom = _rear;
            float pitch = all ? 0 : Mathf.Asin(lift / vehicle.wheelbaseM) * Mathf.Rad2Deg * (_rear ? 1 : -1);
            _rotation = Quaternion.Euler(0, facesRoom ? 0 : 180, 0) * Quaternion.Euler(pitch, 0, 0);
            var driven = new Vector3(0, radius, facesRoom ? -half : half);
            _position = transform.position + Vector3.up * (floor + lift + radius) - _rotation * driven;
            car.transform.SetParent(transform, true);
            secondRollers.SetActive(all);
            if (all) secondRollers.transform.position = transform.position + Vector3.forward * vehicle.wheelbaseM;
            Shake(0, 0);

            float end = facesRoom ? half + 0.72f : -half - 0.62f;
            for (int i = 0; i < straps.Length; i++)
            {
                float side = i == 0 ? -1 : 1;
                var hook = _position + _rotation * new Vector3(side * 0.42f, 0.32f, end);
                var anchor = new Vector3(hook.x + (_rotation * Vector3.right).x * side * 0.42f, floor, hook.z + 0.75f);
                straps[i].gameObject.SetActive(true);
                straps[i].position = (hook + anchor) / 2;
                straps[i].rotation = Quaternion.LookRotation(anchor - hook);
                straps[i].localScale = new Vector3(0.038f, 0.008f, (anchor - hook).magnitude);
            }
        }

        /// <summary>Turns only the driven wheels and lets the body squat and tremble with the engine.</summary>
        public void Run(float meters, float load, float revs)
        {
            _car.SetDistance(meters, _front, _rear);
            Shake(load, revs);
        }

        private void Shake(float load, float revs)
        {
            float t = Time.time * 60, size = 0.0035f * revs * load;
            var tremble = new Vector3(Mathf.PerlinNoise(t, 0) - 0.5f, Mathf.PerlinNoise(0, t) - 0.5f, 0) * size;
            float squat = (_rear && !_front ? -0.5f : 0.35f) * load;
            _car.transform.SetPositionAndRotation(_position + tremble, _rotation * Quaternion.Euler(squat, 0, tremble.x * 60));
        }

        public void Unmount()
        {
            secondRollers.SetActive(false);
            foreach (var strap in straps) strap.gameObject.SetActive(false);
            if (_car == null) { _car = null; return; }
            _car.transform.SetParent(_home, false);
            _car.transform.localPosition = Vector3.zero;
            _car.transform.localRotation = Quaternion.identity;
            _car = null;
        }
    }
}
