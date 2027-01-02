using System;
using Revkora.Physics;

namespace Revkora.Tuning
{
    /// <summary>Player adjustments applied on top of an immutable base specification.</summary>
    public struct TuningSetup
    {
        public const double MinFinalDrive = 0.8;
        public const double MaxFinalDrive = 1.2;

        public double FinalDriveScale;
        /// <summary>Equipped tire grip; zero keeps the vehicle's stock grip.</summary>
        public double TireGrip;

        public static double ClampFinalDrive(double v) => Math.Max(MinFinalDrive, Math.Min(MaxFinalDrive, v));

        public VehicleSpec Apply(VehicleSpec s)
        {
            return new VehicleSpec
            {
                MassKg = s.MassKg, Torque = s.Torque, GearRatios = (double[])s.GearRatios.Clone(),
                FinalDrive = s.FinalDrive * ClampFinalDrive(FinalDriveScale),
                DrivetrainEfficiency = s.DrivetrainEfficiency, TireRadiusM = s.TireRadiusM,
                TireGrip = TireGrip > 0 ? TireGrip : s.TireGrip,
                SlidingGripFactor = s.SlidingGripFactor, DrivenAxleLoad = s.DrivenAxleLoad,
                LoadTransferSign = s.LoadTransferSign, CgHeightM = s.CgHeightM, WheelbaseM = s.WheelbaseM,
                DragAreaM2 = s.DragAreaM2, RollingResistance = s.RollingResistance,
                IdleRpm = s.IdleRpm, LaunchRpm = s.LaunchRpm, RedlineRpm = s.RedlineRpm, LimiterRpm = s.LimiterRpm,
                ShiftDelaySeconds = s.ShiftDelaySeconds, EngineInertiaKgM2 = s.EngineInertiaKgM2,
                ClutchReleaseSeconds = s.ClutchReleaseSeconds, ClutchSpoolSeconds = s.ClutchSpoolSeconds,
                SlipSensitivity = s.SlipSensitivity
            };
        }
    }
}
