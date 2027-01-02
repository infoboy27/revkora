using System;
using System.Collections.Generic;
using Revkora.Physics;

namespace Revkora.Racing
{
    /// <summary>
    /// Timestamped driver input. Each simulation tick reads the controls as they were at that tick, so a slow frame
    /// never applies a press or release to moments before it happened.
    /// </summary>
    public sealed class InputTimeline
    {
        private enum Kind { Throttle, Brake, ShiftUp, ShiftDown }
        private readonly Queue<(double time, Kind kind, double value)> _events = new Queue<(double, Kind, double)>();
        private double _throttle, _last = double.NegativeInfinity;
        private bool _brake;

        public void Throttle(double time, double value) => Add(time, Kind.Throttle, value);
        public void Brake(double time, bool pressed) => Add(time, Kind.Brake, pressed ? 1 : 0);
        public void Shift(double time, bool up) => Add(time, up ? Kind.ShiftUp : Kind.ShiftDown, 1);

        private void Add(double time, Kind kind, double value)
        {
            // Devices can report slightly out of order; arrival order wins over their clocks.
            _last = Math.Max(_last, time);
            _events.Enqueue((_last, kind, value));
        }

        /// <summary>Controls in effect at the end of a tick. At most one shift is consumed per tick.</summary>
        public (DriveInput drive, bool brake) Sample(double tickTime)
        {
            var drive = new DriveInput();
            while (_events.Count > 0 && _events.Peek().time <= tickTime)
            {
                var kind = _events.Peek().kind;
                bool shift = kind == Kind.ShiftUp || kind == Kind.ShiftDown;
                if (shift && (drive.ShiftUp || drive.ShiftDown)) break;
                Apply(_events.Dequeue());
                drive.ShiftUp |= kind == Kind.ShiftUp;
                drive.ShiftDown |= kind == Kind.ShiftDown;
            }
            drive.Throttle = _throttle;
            return (drive, _brake);
        }

        /// <summary>Keeps the current pedal state but drops queued shifts, for pauses and new runs.</summary>
        public void Flush()
        {
            while (_events.Count > 0) Apply(_events.Dequeue());
        }

        private void Apply((double time, Kind kind, double value) e)
        {
            if (e.kind == Kind.Throttle) _throttle = e.value;
            else if (e.kind == Kind.Brake) _brake = e.value > 0;
        }
    }
}
