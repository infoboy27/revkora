using System;

namespace Revkora.Physics
{
    /// <summary>Piecewise-linear engine torque curve: RPM to N·m.</summary>
    public sealed class TorqueCurve
    {
        private readonly double[] _rpm;
        private readonly double[] _torque;

        public TorqueCurve(double[] rpm, double[] torqueNm)
        {
            if (rpm == null || torqueNm == null || rpm.Length < 2 || rpm.Length != torqueNm.Length)
                throw new ArgumentException("Torque curve needs at least two matching RPM/torque points.");
            for (int i = 0; i < rpm.Length; i++)
            {
                if (torqueNm[i] < 0) throw new ArgumentException("Torque must not be negative.");
                if (i > 0 && rpm[i] <= rpm[i - 1]) throw new ArgumentException("RPM points must increase.");
            }
            _rpm = (double[])rpm.Clone();
            _torque = (double[])torqueNm.Clone();
        }

        public double Evaluate(double rpm)
        {
            if (rpm <= _rpm[0]) return _torque[0];
            for (int i = 1; i < _rpm.Length; i++)
            {
                if (rpm > _rpm[i]) continue;
                double t = (rpm - _rpm[i - 1]) / (_rpm[i] - _rpm[i - 1]);
                return _torque[i - 1] + t * (_torque[i] - _torque[i - 1]);
            }
            return _torque[_torque.Length - 1];
        }

        public double PowerHp(double rpm) => Evaluate(rpm) * rpm * Units.RpmToRadPerSec / Units.WattsPerHp;
    }

    public static class Units
    {
        public const double QuarterMileMeters = 402.336;
        public const double Gravity = 9.80665;
        public const double WattsPerHp = 745.699872;
        public const double RpmToRadPerSec = Math.PI / 30.0;
        public const double MpsToKmh = 3.6;
    }
}
