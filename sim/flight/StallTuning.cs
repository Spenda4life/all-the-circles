namespace AllTheCircles.Sim.Flight
{
    /// <summary>
    /// How the stall comes on (owner's ask, 2026-12-23: "entering a stall seems pretty sudden"). At 0 it is the stall as it was:
    /// with the limiter off the nose runs from the 24° limit past the 27° stall angle in about 0.2 s, less than a reaction time.
    /// Gradual, there is a deep buffet between the two. It only matters past the alpha limit: a pull on the limiter flies the same.
    /// </summary>
    public static class StallTuning
    {
        public static float Gradual = 1f;     // 1 on, 0 the stall as it was
        public static float BreakAlpha = 0.61f; // rad (35°): the flow lets go here instead of at Airframe.StallAngle
        public static float Creep = 0.13f;    // rad/s (7.5°/s): how fast a full pull still moves the nose once past the alpha limit
        public static float Rock = 0.04f;     // roll moment coefficient of the wing rock, all of it just before the stall
        public static float RockRate = 1.1f;  // Hz
        public static float Ease = 0.2f;      // s: the stall itself (lift gone, wing drop, nose drop) sets in over this long
        /// <summary>s: after this the flow comes back at a small alpha whatever the speed. A gradual stall is often reached slower and
        /// nose up, where the jet would otherwise hang on its burner for many seconds, too slow to count as flying.</summary>
        public static float LongestHang = 3f;
        public static bool On => Gradual >= 0.5f;
    }
}
