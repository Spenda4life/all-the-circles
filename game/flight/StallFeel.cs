using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The stall-tests branch: what the pilot sees, hears and feels as the wing nears its limit, and the switch between the
    /// versions under test (<see cref="Bind.StallVersion"/>). The two halves of the buffet: light from where the wing starts
    /// losing its suction (12°) to the alpha limit (24°), deep from there to the stall, which only the limiter off reaches.
    /// </summary>
    public static class StallFeel
    {
        /// <summary>The new shake, sound, controller rumble and vapour build-up; false: as on main.</summary>
        public static bool New = true;
        public static float Shake = 1f, Volume = 1f, Rumble = 1f; // shares, on the F1 page

        public const int Versions = 3;
        public static int Version
        {
            get => StallTuning.On ? 3 : New ? 2 : 1;
            set { New = value >= 2; StallTuning.Gradual = value >= 3 ? 1f : 0f; _noticeUntil = Now + 4.0; }
        }

        public static void Next() => Version = Version % Versions + 1;

        private static double _noticeUntil;
        private static double Now => Time.GetTicksMsec() / 1000.0;
        /// <summary>The line on the HUD for a few seconds after a switch; null when there is none.</summary>
        public static string Notice => Now > _noticeUntil ? null : Version switch
        {
            1 => "Stall 1 of 3: as it was",
            2 => "Stall 2 of 3: new buffet, old stall",
            _ => "Stall 3 of 3: new buffet, gradual stall",
        };

        /// <summary>0..1: the light buffet, on the limiter. Squared, so it creeps in.</summary>
        public static float Light(FlightBody b) => b.InStall ? 0f : b.Buffet * b.Buffet;

        /// <summary>0..1: past the limit, toward the stall; the stall itself shudders on while the flow is torn.</summary>
        public static float Deep(FlightBody b) =>
            (b.InStall ? Mathf.Max(0.55f, b.Stall) : b.PastLimit > 0f ? 0.25f + 0.75f * b.PastLimit : 0f)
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
