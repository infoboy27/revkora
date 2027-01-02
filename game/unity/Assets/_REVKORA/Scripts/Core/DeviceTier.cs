namespace Revkora.Core
{
    /// <summary>Starting quality level for phones and the rule for stepping down. Indexes match QualitySettings: 0 Low, 1 Medium.</summary>
    public static class DeviceTier
    {
        /// <summary>Entry-level phones start on Low. Measured: a 2 GB, 4-core PowerVR GE8300 runs 62 fps on Low and 34 on Medium.</summary>
        public static int StartLevel(int memoryMb, int cores) => memoryMb < 3500 || cores <= 4 ? 0 : 1;
    }

    /// <summary>Averages frame time over a window and reports when the device cannot hold the target.</summary>
    public sealed class FrameBudget
    {
        public const int Window = 300;
        public const double LimitSeconds = 1.0 / 48;
        private const double HitchSeconds = 0.25;
        private double _sum;
        private int _count;

        public bool Exceeded { get; private set; }

        public void Add(double frameSeconds)
        {
            if (frameSeconds > HitchSeconds) return;
            _sum += frameSeconds;
            if (++_count < Window) return;
            Exceeded = _sum / _count > LimitSeconds;
            _sum = _count = 0;
        }

        public void Reset()
        {
            _sum = _count = 0;
            Exceeded = false;
        }
    }
}
