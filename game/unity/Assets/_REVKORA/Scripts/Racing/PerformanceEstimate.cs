using Revkora.Physics;

namespace Revkora.Racing
{
    /// <summary>Quarter mile driven by the same rules with a clean, repeatable launch. Used to compare setups.</summary>
    public static class PerformanceEstimate
    {
        private const double StagingRpm = 2500, ShiftMarginRpm = 100;

        public static RaceResult Run(VehicleSpec spec)
        {
            var session = new RaceSession(spec);
            session.StartCountdown();
            double staged = (StagingRpm - spec.IdleRpm) / (spec.RedlineRpm - spec.IdleRpm);
            for (int i = 0; i < 60 * 120 && session.Result == null; i++)
            {
                bool running = session.Phase == RacePhase.Running;
                session.Tick(new DriveInput
                {
                    Throttle = running ? 1 : staged,
                    ShiftUp = running && session.Simulation.EngineRpm >= spec.RedlineRpm - ShiftMarginRpm
                }, !running);
            }
            return session.Result;
        }
    }
}
