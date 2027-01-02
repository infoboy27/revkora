using System;

namespace Revkora.Physics
{
    /// <summary>Immutable simulation input in SI units. No Unity types, so a server port can share it.</summary>
    public sealed class VehicleSpec
    {
        public double MassKg;
        public TorqueCurve Torque;
        public double[] GearRatios;
        public double FinalDrive;
        public double DrivetrainEfficiency;
        public double TireRadiusM;
        public double TireGrip;
        /// <summary>Share of peak grip that remains while the driven tires spin.</summary>
        public double SlidingGripFactor;
        /// <summary>Static share of weight on the driven axle.</summary>
        public double DrivenAxleLoad;
        /// <summary>-1 for front drive (unloads under acceleration), +1 for rear drive, 0 for all-wheel drive.</summary>
        public int LoadTransferSign;
        public double CgHeightM;
        public double WheelbaseM;
        public double DragAreaM2;
        public double RollingResistance;
        public double IdleRpm;
        public double LaunchRpm;
        public double RedlineRpm;
        public double LimiterRpm;
        public double ShiftDelaySeconds;

        public void Validate()
        {
            if (Torque == null) throw new ArgumentException("Torque curve is required.");
            if (GearRatios == null || GearRatios.Length == 0) throw new ArgumentException("Gear ratios are required.");
            for (int i = 0; i < GearRatios.Length; i++)
                if (!(GearRatios[i] > 0) || (i > 0 && GearRatios[i] >= GearRatios[i - 1]))
                    throw new ArgumentException("Gear ratios must be positive and decreasing.");
            Positive(MassKg, nameof(MassKg));
            Positive(FinalDrive, nameof(FinalDrive));
            Positive(TireRadiusM, nameof(TireRadiusM));
            Positive(TireGrip, nameof(TireGrip));
            Positive(WheelbaseM, nameof(WheelbaseM));
            Positive(IdleRpm, nameof(IdleRpm));
            Fraction(DrivetrainEfficiency, nameof(DrivetrainEfficiency));
            Fraction(SlidingGripFactor, nameof(SlidingGripFactor));
            Fraction(DrivenAxleLoad, nameof(DrivenAxleLoad));
            if (!(CgHeightM >= 0) || !(DragAreaM2 >= 0) || !(RollingResistance >= 0) || !(ShiftDelaySeconds >= 0))
                throw new ArgumentException("Height, drag, rolling resistance and shift delay must not be negative.");
            if (!(IdleRpm < LaunchRpm && LaunchRpm < RedlineRpm && RedlineRpm <= LimiterRpm))
                throw new ArgumentException("RPM limits must satisfy idle < launch < redline <= limiter.");
        }

        private static void Positive(double v, string name)
        {
            if (!(v > 0) || double.IsInfinity(v)) throw new ArgumentException(name + " must be positive.");
        }

        private static void Fraction(double v, string name)
        {
            if (!(v > 0 && v <= 1)) throw new ArgumentException(name + " must be in (0, 1].");
        }
    }
}
