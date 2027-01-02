using System;
using Revkora.Physics;

namespace Revkora.Racing
{
    /// <summary>
    /// Turns frame time into simulation ticks. Slow frames are simulated in full, so the race clock follows real time.
    /// A gap longer than MaxGapSeconds is a suspension, not a slow frame: it adds no ticks and the caller must pause.
    /// </summary>
    public sealed class FixedTickClock
    {
        public const double MaxGapSeconds = 2;
        private double _accumulator;

        /// <summary>Progress towards the next tick in [0, 1), for interpolation only.</summary>
        public double Alpha => _accumulator / DragSimulation.TickSeconds;
        public void Reset() => _accumulator = 0;

        /// <returns>Ticks to run now, or -1 when the gap is a suspension.</returns>
        public int Advance(double frameSeconds)
        {
            if (!(frameSeconds >= 0)) throw new ArgumentOutOfRangeException(nameof(frameSeconds));
            if (frameSeconds > MaxGapSeconds) return -1;
            _accumulator += frameSeconds;
            int ticks = (int)(_accumulator / DragSimulation.TickSeconds);
            _accumulator = Math.Max(0, _accumulator - ticks * DragSimulation.TickSeconds);
            return ticks;
        }
    }
}
