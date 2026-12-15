using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The flying controls, shared by the flight test and the match. As in MSFS and FlightGear: left stick pitch and roll,
    /// right stick look, R2 power and then burner. No yaw: the flight computer coordinates every turn. Keyboard (defaults,
    /// rebindable in <see cref="Keybinds"/>): WASD or arrows (the pull stops at the buffet; Ctrl for the limit), Space burner.
    /// Limiter off (pull past the limit into the stall): Shift or LB, held.
    /// </summary>
    public sealed class FlightControls
    {
        /// <summary>False: pull back to climb, as in flight sims.</summary>
        public static bool InvertPitch;

        public int Pad { get; private set; } = -1;

        /// <summary>Picks the controller to read: the first connected, or one whose left stick is moving.</summary>
        public void Refresh(bool focused)
        {
            Pad = -1;
            if (!focused) return;
            foreach (int id in Input.GetConnectedJoypads())
            {
                Pad = id;
                if (Input.GetJoyAxis(id, JoyAxis.LeftX) != 0f || Input.GetJoyAxis(id, JoyAxis.LeftY) != 0f) break; // prefer a live one
            }
        }

        public bool Button(JoyButton b) => Pad >= 0 && Input.IsJoyButtonPressed(Pad, b);
        public float Axis(JoyAxis a) => Pad >= 0 ? Input.GetJoyAxis(Pad, a) : 0f;
        public static bool Key(Key k) => Input.IsPhysicalKeyPressed(k);
        private static float Pair(Bind plus, Bind minus) => (Keybinds.Held(plus) ? 1f : 0f) - (Keybinds.Held(minus) ? 1f : 0f);

        /// <summary>Round dead zone, rescaled so movement starts from zero at its edge.</summary>
        public static Vector2 DeadZone(Vector2 s, float zone)
        {
            float len = s.Length();
            return len <= zone ? Vector2.Zero : s / len * Mathf.Min(1f, (len - zone) / (0.97f - zone));
        }

        private static float Trigger(float v) => Mathf.Clamp((v - 0.06f) / 0.9f, 0f, 1f);

        /// <summary>
        /// The pilot's stick. A key is all or nothing, so the keyboard's pull goes only as far as the buffet onset
        /// (<see cref="FlightBody.BuffetStick"/> of <paramref name="body"/>): the hardest turn that doesn't bleed the speed.
        /// With Ctrl held it goes to the limit, the over-pull that trades speed for turn (issue #116). The gamepad stick is as it was.
        /// Limiter off (Shift) or LB held turns the alpha limiter off: the pull goes past the limit into the stall (a cobra when slow).
        /// </summary>
        public PilotInput Read(FlightBody body = null)
        {
            Vector2 stick = DeadZone(new Vector2(Axis(JoyAxis.LeftX), Axis(JoyAxis.LeftY)), 0.08f);
            float keys = Pair(Bind.PitchUp, Bind.PitchDown);
            bool pulling = InvertPitch ? keys < 0f : keys > 0f;
            bool over = Keybinds.Held(Bind.LimiterOff) || Button(JoyButton.LeftShoulder);
            if (pulling && body != null && !Keybinds.Held(Bind.PullToLimit) && !over) keys = Mathf.Sign(keys) * body.BuffetStick();
            float pitch = stick.Y + keys;
            float roll = stick.X + Pair(Bind.RollRight, Bind.RollLeft);
            return new PilotInput
            {
                Pitch = Mathf.Clamp(InvertPitch ? -pitch : pitch, -1f, 1f),
                Roll = Mathf.Clamp(roll, -1f, 1f),
                Throttle = Mathf.Max(Trigger(Axis(JoyAxis.TriggerRight)), Keybinds.Held(Bind.Burner) ? 1f : 0f),
                OverPull = over,
            };
        }

        /// <summary>
        /// Point to fly (cartoon theme): how fast to swing the aim, +X right, +Y up, from the left stick and the pitch and roll
        /// keys. Pulling back swings it up, as pulling climbs (the mouse swings it directly, <see cref="AimCamera"/>).
        /// </summary>
        public Vector2 AimRate()
        {
            Vector2 stick = DeadZone(new Vector2(Axis(JoyAxis.LeftX), Axis(JoyAxis.LeftY)), 0.08f);
            float up = stick.Y + Pair(Bind.PitchUp, Bind.PitchDown);
            return new Vector2(Mathf.Clamp(stick.X + Pair(Bind.RollRight, Bind.RollLeft), -1f, 1f), Mathf.Clamp(InvertPitch ? -up : up, -1f, 1f));
        }

        /// <summary>Point to fly: the radius turn (pull to the limit, bleeding speed) while Ctrl or LB is held; otherwise the rate turn.</summary>
        public bool RadiusTurn() => Keybinds.Held(Bind.PullToLimit) || Button(JoyButton.LeftShoulder);

        /// <summary>Right stick, dead zone removed: +X right, +Y down.</summary>
        public Vector2 Look() => DeadZone(new Vector2(Axis(JoyAxis.RightX), Axis(JoyAxis.RightY)), 0.1f);
    }
}
