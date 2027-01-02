namespace Revkora.Core
{
    /// <summary>Starting quality level and the rules for changing it. Indexes match QualitySettings: 0 Low, 1 Medium, 2 High, 3 Ultra.</summary>
    public static class DeviceTier
    {
        public const int Top = 3;

        /// <summary>
        /// A careful first guess, corrected later by measured times. Measured: a 2 GB, 4-core PowerVR GE8300 runs 62 fps on Low
        /// and 34 on Medium. The other limits are estimates until such devices are tested.
        /// </summary>
        public static int StartLevel(int memoryMb, int cores, bool apple = false)
        {
            // Apple reports less memory than other brands with the same speed: 8 GB models have an A17 Pro or later.
            if (apple) return memoryMb >= 7000 ? 3 : memoryMb >= 5300 ? 2 : memoryMb >= 3500 ? 1 : 0;
            return memoryMb < 3500 || cores <= 4 ? 0 : memoryMb >= 11000 ? 2 : 1;
        }

        public static int DesktopLevel(int graphicsMemoryMb) => graphicsMemoryMb >= 5500 ? 3 : graphicsMemoryMb >= 2500 ? 2 : 1;
    }

    /// <summary>Averages frame times over a window: too slow means one level down, plenty of spare GPU time means one up.</summary>
    public sealed class FrameBudget
    {
        public const int Window = 300;
        public const double LimitSeconds = 1.0 / 48;
        /// <summary>Under this GPU time at 60 fps the next level, which costs about twice as much, still fits.</summary>
        public const double SpareSeconds = 0.006;
        private const double HitchSeconds = 0.25;
        private double _sum, _gpu;
        private int _count, _timed;

        public bool Exceeded { get; private set; }
        public bool Spare { get; private set; }

        /// <summary>GPU time is zero on devices that do not report it; those never step up by themselves.</summary>
        public void Add(double frameSeconds, double gpuSeconds = 0)
        {
            if (frameSeconds > HitchSeconds) return;
            _sum += frameSeconds;
            if (gpuSeconds > 0) { _gpu += gpuSeconds; _timed++; }
            if (++_count < Window) return;
            Exceeded = _sum / _count > LimitSeconds;
            Spare = !Exceeded && _timed > Window / 2 && _gpu / _timed < SpareSeconds;
            _sum = _gpu = 0;
            _count = _timed = 0;
        }

        public void Reset()
        {
            _sum = _gpu = 0;
            _count = _timed = 0;
            Exceeded = Spare = false;
        }
    }
}
