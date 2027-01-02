using System;
using Revkora.Physics;
using UnityEngine;

namespace Revkora.Vehicles
{
    public enum DriveLayout { FrontWheelDrive, RearWheelDrive, AllWheelDrive }

    [CreateAssetMenu(menuName = "REVKORA/Vehicle Definition")]
    public sealed class VehicleDefinition : ScriptableObject
    {
        [Serializable] public struct TorquePoint { public float rpm; public float torqueNm; }

        [Header("Identity")]
        public string id;
        public int definitionVersion = 1;
        public string displayName;
        public string performanceClass;
        public GameObject prefab;
        public int priceCredits;

        [Header("Engine (provisional balance)")]
        public float displacementLiters;
        public int cylinders = 4;
        public bool factoryTurbo;
        public TorquePoint[] torqueCurve;
        public float idleRpm, launchRpm, redlineRpm, limiterRpm;

        [Header("Transmission")]
        public DriveLayout layout;
        public float[] gearRatios;
        public float finalDrive;
        [Range(0.01f, 1)] public float drivetrainEfficiency;
        public float shiftDelaySeconds;
        public float engineInertiaKgM2 = 0.25f, clutchReleaseSeconds = 0.7f, clutchSpoolSeconds = 0.8f;

        [Header("Chassis and tires")]
        public float massKg;
        public float wheelbaseM, cgHeightM, tireRadiusM;
        [Range(0.01f, 1)] public float drivenAxleLoad;
        public float stockTireGrip;
        [Range(0.01f, 1)] public float slidingGripFactor;
        public float slipSensitivity = 0.25f;
        public float dragAreaM2, rollingResistance;

        public VehicleSpec ToSpec()
        {
            var spec = new VehicleSpec
            {
                MassKg = massKg,
                Torque = new TorqueCurve(Array.ConvertAll(torqueCurve, p => (double)p.rpm),
                                         Array.ConvertAll(torqueCurve, p => (double)p.torqueNm)),
                GearRatios = Array.ConvertAll(gearRatios, r => (double)r),
                FinalDrive = finalDrive, DrivetrainEfficiency = drivetrainEfficiency,
                TireRadiusM = tireRadiusM, TireGrip = stockTireGrip, SlidingGripFactor = slidingGripFactor,
                DrivenAxleLoad = layout == DriveLayout.AllWheelDrive ? 1 : drivenAxleLoad,
                LoadTransferSign = layout == DriveLayout.FrontWheelDrive ? -1 : layout == DriveLayout.RearWheelDrive ? 1 : 0,
                CgHeightM = cgHeightM, WheelbaseM = wheelbaseM, DragAreaM2 = dragAreaM2,
                RollingResistance = rollingResistance, IdleRpm = idleRpm, LaunchRpm = launchRpm,
                RedlineRpm = redlineRpm, LimiterRpm = limiterRpm, ShiftDelaySeconds = shiftDelaySeconds,
                EngineInertiaKgM2 = engineInertiaKgM2, ClutchReleaseSeconds = clutchReleaseSeconds,
                ClutchSpoolSeconds = clutchSpoolSeconds, SlipSensitivity = slipSensitivity
            };
            spec.Validate();
            return spec;
        }

        public double PeakPowerHp()
        {
            var curve = ToSpec().Torque;
            double peak = 0;
            for (double rpm = idleRpm; rpm <= redlineRpm; rpm += 10) peak = Math.Max(peak, curve.PowerHp(rpm));
            return peak;
        }
    }
}
