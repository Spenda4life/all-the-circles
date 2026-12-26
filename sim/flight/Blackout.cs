using System;

namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// How far the pilot's sight has gone from pulling past the g limit (owner, 2026-12-22): 0 clear, 1 black. It is measured
    /// against the jet's own limit, so a pull with the limiter on never dims the view, in either jet. Only what is drawn: it
    /// takes no control away and nothing in the match depends on it, so each player's screen works out its own.
    /// </summary>
    public static class Blackout
    {
        /// <summary>s from clear to black at the full limiter-off g (<see cref="FlyByWire.OverG"/>); a lighter over-pull takes longer.</summary>
        public static float FadeTime = 3f;
        /// <summary>s from black to clear once back under the limit: slow, so an over-pull is paid for well after it (owner, 2026-12-25).</summary>
        public static float ClearTime = 10f;
        /// <summary>x the g limit where it starts: past the little the flight computer overshoots by.</summary>
        public const float Onset = 1.05f;

        /// <summary><paramref name="dark"/> after another <paramref name="dt"/> s at <paramref name="g"/>.</summary>
        public static float Step(float dark, float g, FlyByWire fbw, float dt)
        {
            float over = (g / Math.Max(fbw.MaxG, 0.1f) - Onset) / Math.Max(fbw.OverG - Onset, 0.05f);
            return SimMath.Clamp01(dark + (over > 0f ? Math.Min(over, 1f) / Math.Max(FadeTime, 0.1f) : -1f / Math.Max(ClearTime, 0.1f)) * dt);
        }
    }
}
