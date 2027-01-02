using System;
using System.Collections.Generic;
using Revkora.Physics;

namespace Revkora.Tuning
{
    /// <summary>Player adjustments applied on top of an immutable base specification.</summary>
    public struct TuningSetup
    {
        public const double MinFinalDrive = 0.8;
        public const double MaxFinalDrive = 1.2;

        public double FinalDriveScale;
        /// <summary>Installed parts, at most one per slot. Null is a stock car.</summary>
        public IReadOnlyList<PartSpec> Parts;

        public static double ClampFinalDrive(double v) => Math.Max(MinFinalDrive, Math.Min(MaxFinalDrive, v));

        public VehicleSpec Apply(VehicleSpec s)
        {
            var parts = Parts ?? Array.Empty<PartSpec>();
            double mass = s.MassKg, efficiency = s.DrivetrainEfficiency, shift = s.ShiftDelaySeconds, grip = s.TireGrip;
            foreach (var p in parts)
            {
                mass += p.massKg;
                efficiency += p.efficiencyBonus;
                shift *= p.shiftDelayScale;
                if (p.tireGrip > 0) grip = p.tireGrip;
            }
            var tuned = new VehicleSpec
            {
                MassKg = mass, Torque = s.Torque.Scale(rpm =>
                {
                    double factor = 1;
                    foreach (var p in parts) factor *= p.TorqueFactor(rpm);
                    return factor;
                }), GearRatios = (double[])s.GearRatios.Clone(),
                FinalDrive = s.FinalDrive * ClampFinalDrive(FinalDriveScale),
                DrivetrainEfficiency = Math.Min(1, efficiency), TireRadiusM = s.TireRadiusM,
                TireGrip = grip,
                SlidingGripFactor = s.SlidingGripFactor, DrivenAxleLoad = s.DrivenAxleLoad,
                LoadTransferSign = s.LoadTransferSign, CgHeightM = s.CgHeightM, WheelbaseM = s.WheelbaseM,
                DragAreaM2 = s.DragAreaM2, RollingResistance = s.RollingResistance,
                IdleRpm = s.IdleRpm, LaunchRpm = s.LaunchRpm, RedlineRpm = s.RedlineRpm, LimiterRpm = s.LimiterRpm,
                ShiftDelaySeconds = shift, EngineInertiaKgM2 = s.EngineInertiaKgM2,
                ClutchReleaseSeconds = s.ClutchReleaseSeconds, ClutchSpoolSeconds = s.ClutchSpoolSeconds,
                SlipSensitivity = s.SlipSensitivity
            };
            tuned.Validate();
            return tuned;
        }
    }
}
