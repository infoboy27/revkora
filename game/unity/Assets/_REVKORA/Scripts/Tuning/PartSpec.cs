using System;
using System.Collections.Generic;

namespace Revkora.Tuning
{
    public enum UpgradeSlot { Engine, Intake, Exhaust, Turbo, Transmission, Weight, Tires }

    /// <summary>One upgrade. Each slot holds at most one part; an empty slot is the stock component.</summary>
    [Serializable]
    public sealed class PartSpec
    {
        public string id;
        public UpgradeSlot slot;
        public int level = 1;
        public int priceCredits;
        /// <summary>Torque multipliers at low and high engine speed, blended between LowRpm and HighRpm.</summary>
        public float torqueLow = 1, torqueHigh = 1;
        public float massKg;
        public float shiftDelayScale = 1;
        public float efficiencyBonus;
        /// <summary>Zero keeps the tire grip of the vehicle.</summary>
        public float tireGrip;

        public const double LowRpm = 2000, HighRpm = 6200;

        public double TorqueFactor(double rpm)
        {
            double t = Math.Max(0, Math.Min(1, (rpm - LowRpm) / (HighRpm - LowRpm)));
            return torqueLow + t * (torqueHigh - torqueLow);
        }
    }
}
