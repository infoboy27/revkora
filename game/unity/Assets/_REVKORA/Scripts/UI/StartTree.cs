using Revkora.Racing;
using UnityEngine;

namespace Revkora.UI
{
    /// <summary>Trackside light tree. Each lane has three ambers, green and red, in that order from the top.</summary>
    public sealed class StartTree : MonoBehaviour
    {
        public const int LampsPerLane = RaceSession.CountdownLights + 2;

        [SerializeField] private Material off;
        [SerializeField] private Material[] lit;
        [SerializeField] private Renderer[] lamps;
        [SerializeField] private GameObject[] glows;

        /// <param name="lane">0 is the left lane.</param>
        public void Show(int lane, RaceSession session)
        {
            for (int i = 0; i < LampsPerLane; i++)
            {
                bool on = i < RaceSession.CountdownLights ? i < session.LightsLit
                    : i == RaceSession.CountdownLights ? session.Phase == RacePhase.Running || session.Phase == RacePhase.Finished
                    : session.Phase == RacePhase.FalseStart;
                int lamp = lane * LampsPerLane + i;
                if (glows[lamp].activeSelf == on) continue;
                glows[lamp].SetActive(on);
                lamps[lamp].sharedMaterial = on ? lit[Mathf.Max(0, i - RaceSession.CountdownLights + 1)] : off;
            }
        }
    }
}
