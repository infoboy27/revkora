using System;

namespace Revkora.Physics
{
    public struct DriveInput
    {
        public double Throttle;
        public bool ShiftUp;
        public bool ShiftDown;
    }

    /// <summary>
    /// Single-axis, fixed-step longitudinal model. Identical inputs give identical results;
    /// rendering only reads the state. Balance-oriented, not a claim of physical fidelity.
    /// </summary>
    public sealed class DragSimulation
    {
        public const double TickSeconds = 1.0 / 60.0;

        private readonly VehicleSpec _spec;
        private double _shiftRemaining;
        private bool _clutchSlipping;

        public DragSimulation(VehicleSpec spec)
        {
            _spec = spec ?? throw new ArgumentNullException(nameof(spec));
            spec.Validate();
            Reset();
        }

        public double SpeedMps { get; private set; }
        public double DistanceM { get; private set; }
        public double AccelerationMps2 { get; private set; }
        public double EngineRpm { get; private set; }
        public double EngineTorqueNm { get; private set; }
        public int Gear { get; private set; }
        public bool IsShifting => _shiftRemaining > 0;
        public bool WheelSpin { get; private set; }

        public void Reset()
        {
            SpeedMps = DistanceM = AccelerationMps2 = EngineTorqueNm = _shiftRemaining = 0;
            EngineRpm = _spec.IdleRpm;
            Gear = 1;
            WheelSpin = false;
            _clutchSlipping = true;
        }

        /// <summary>Revs the engine while the car is held on the start line.</summary>
        public void StepStaged(double throttle)
        {
            double target = _spec.IdleRpm + Clamp01(throttle) * (_spec.RedlineRpm - _spec.IdleRpm);
            EngineRpm += (target - EngineRpm) * 0.15;
            EngineTorqueNm = 0;
        }

        public void Step(DriveInput input)
        {
            const double dt = TickSeconds;
            double throttle = Clamp01(input.Throttle);

            if (_shiftRemaining > 0) _shiftRemaining = Math.Max(0, _shiftRemaining - dt);
            else if (input.ShiftUp && Gear < _spec.GearRatios.Length) BeginShift(Gear + 1);
            else if (input.ShiftDown && Gear > 1 && CoupledRpm(Gear - 1) <= _spec.LimiterRpm) BeginShift(Gear - 1);

            double ratio = _spec.GearRatios[Gear - 1] * _spec.FinalDrive;
            double coupled = CoupledRpm(Gear);
            double slipping = _spec.IdleRpm + throttle * (_spec.LaunchRpm - _spec.IdleRpm);
            double target = Math.Max(coupled, slipping);
            // The launch starts from the engine speed chosen on the line. Until the wheels catch up the clutch
            // slips: excess revs release stored energy (wheelspin), missing revs absorb torque (bog).
            if (_clutchSlipping && coupled >= EngineRpm && coupled >= slipping) _clutchSlipping = false;
            double rpm = _clutchSlipping ? EngineRpm : target;

            bool cut = IsShifting || rpm >= _spec.LimiterRpm;
            EngineTorqueNm = cut ? 0 : _spec.Torque.Evaluate(rpm) * throttle;
            double clutchTorque = EngineTorqueNm;
            double nextRpm = target;
            if (_clutchSlipping)
            {
                double tau = rpm > target ? _spec.ClutchReleaseSeconds : _spec.ClutchSpoolSeconds;
                nextRpm = rpm + (target - rpm) * Math.Min(1, dt / tau);
                // The clutch is open during a shift, so stored engine energy must not reach the wheels.
                clutchTorque = IsShifting ? 0 : Math.Max(0, EngineTorqueNm
                    - _spec.EngineInertiaKgM2 * (nextRpm - rpm) * Units.RpmToRadPerSec / dt);
            }
            double demand = clutchTorque * ratio * _spec.DrivetrainEfficiency / _spec.TireRadiusM;

            double weight = _spec.MassKg * Units.Gravity;
            double transfer = _spec.LoadTransferSign * _spec.MassKg * AccelerationMps2 * _spec.CgHeightM / _spec.WheelbaseM;
            double load = Math.Max(0, Math.Min(weight, weight * _spec.DrivenAxleLoad + transfer));
            double grip = load * _spec.TireGrip;
            WheelSpin = demand > grip;
            double drive = !WheelSpin ? demand : grip <= 0 ? 0
                : grip * Math.Max(_spec.SlidingGripFactor, 1 - _spec.SlipSensitivity * (demand / grip - 1));

            double resist = 0.5 * 1.225 * _spec.DragAreaM2 * SpeedMps * SpeedMps;
            if (SpeedMps > 0 || drive > 0) resist += weight * _spec.RollingResistance;

            double previous = SpeedMps;
            SpeedMps = Math.Max(0, previous + (drive - resist) / _spec.MassKg * dt);
            AccelerationMps2 = (SpeedMps - previous) / dt;
            DistanceM += 0.5 * (previous + SpeedMps) * dt;
            EngineRpm = Math.Min(_spec.LimiterRpm, _clutchSlipping ? nextRpm : Math.Max(CoupledRpm(Gear), slipping));
        }

        private void BeginShift(int gear)
        {
            Gear = gear;
            _shiftRemaining = _spec.ShiftDelaySeconds;
        }

        private double CoupledRpm(int gear) =>
            SpeedMps / _spec.TireRadiusM * _spec.GearRatios[gear - 1] * _spec.FinalDrive / Units.RpmToRadPerSec;

        private static double Clamp01(double v) => v > 0 ? (v < 1 ? v : 1) : 0;
    }
}
