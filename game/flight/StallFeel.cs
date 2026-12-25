using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// What the pilot sees, hears and feels as the wing nears its limit (owner's asks, 2026-12-23 and 25). The shake is separated
    /// flow and nothing else: light while it comes off the leading edge (from 12°) and starts to leave the wing, up to the alpha
    /// limit; deep past it, as more of the wing goes, to the stall, which only the limiter off reaches.
    /// </summary>
    public static class StallFeel
    {
        /// <summary>The new shake, sound, controller rumble and vapour build-up; false: as it was before.</summary>
        public static bool New = true;
        public static float Shake = 1f, Volume = 1f, Rumble = 1f; // shares, on the F1 page

        /// <summary>0..1: the light buffet, on the limiter. Squared, so it creeps in.</summary>
        public static float Light(FlightBody b) => b.InStall ? 0f : b.Buffet * b.Buffet;

        /// <summary>0..1: past the limit, toward the stall; the stall itself shudders on while the flow is torn.</summary>
        public static float Deep(FlightBody b) =>
            (b.InStall ? Mathf.Max(0.55f, b.Separated) : b.PastLimit > 0f ? 0.25f + 0.75f * b.PastLimit : 0f)
            * Mathf.Clamp(0.5f * Atmosphere.Density(b.Position.Y) * b.Speed * b.Speed / 5000f, 0.35f, 1f);

        /// <summary>The controller's rumble for the jet being flown, every frame.</summary>
        public static void RumblePad(FlightBody b, bool flying)
        {
            float light = 0f, deep = 0f;
            if (flying && New && b != null) { light = Light(b); deep = Deep(b); }
            InputReader.Rumble((0.35f * light + 0.5f * deep) * Rumble, 0.9f * deep * Rumble);
        }
    }
}
