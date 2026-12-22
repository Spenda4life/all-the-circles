using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The flying controls, shared by the flight test and the match. Controller (owner's ask, 2026-12-15): right stick pitch and roll,
    /// left stick look, RT power and then burner; both swappable on the Keybinds page, as is every button. No yaw: the flight computer coordinates every turn. Keyboard (defaults,
    /// rebindable in <see cref="Keybinds"/>): WASD or arrows (the pull stops at the buffet; Ctrl for the limit), Space burner, C (D-pad left) slow down.
    /// Limiter off (pull past the g limit; slow, into the stall): Shift or LB, held.
    /// </summary>
    public sealed class FlightControls
    {
        /// <summary>False: pull back to climb, as in flight sims.</summary>
        public static bool InvertPitch;

        public int Pad { get; private set; } = -1;

        /// <summary>Picks the controller to read: the first connected, or one whose flying stick is moving.</summary>
        public void Refresh(bool focused)
        {
            Pad = -1;
            if (!focused) return;
            foreach (int id in Input.GetConnectedJoypads())
            {
                Pad = id;
                if (Input.GetJoyAxis(id, Keybinds.FlyX) != 0f || Input.GetJoyAxis(id, Keybinds.FlyY) != 0f) break; // prefer a live one
            }
        }

        public bool Button(JoyButton b) => Pad >= 0 && Input.IsJoyButtonPressed(Pad, b);
        public float Axis(JoyAxis a) => Pad >= 0 ? Input.GetJoyAxis(Pad, a) : 0f;
        public static bool Key(Key k) => Input.IsPhysicalKeyPressed(k);
        /// <summary>The action's keys, or its controller button.</summary>
        public bool On(Bind b) => Keybinds.Held(b) || Keybinds.PadHeld(b, Pad);
        private float Pair(Bind plus, Bind minus) => (On(plus) ? 1f : 0f) - (On(minus) ? 1f : 0f);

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
        /// Limiter off (Shift) or LB held turns the limiter off: fast, the pull goes past the g limit and bleeds speed; slow, into the stall.
        /// </summary>
        public PilotInput Read(FlightBody body = null)
        {
            Vector2 stick = DeadZone(new Vector2(Axis(Keybinds.FlyX), Axis(Keybinds.FlyY)), 0.08f);
            float keys = Pair(Bind.PitchUp, Bind.PitchDown);
            bool pulling = InvertPitch ? keys < 0f : keys > 0f;
            bool over = On(Bind.LimiterOff);
            if (pulling && body != null && !On(Bind.PullToLimit) && !over) keys = Mathf.Sign(keys) * body.BuffetStick();
            float pitch = stick.Y + keys;
            float roll = stick.X + Pair(Bind.RollRight, Bind.RollLeft);
            return new PilotInput
            {
                Pitch = Mathf.Clamp(InvertPitch ? -pitch : pitch, -1f, 1f),
                Roll = Mathf.Clamp(roll, -1f, 1f),
                // Slow down wins over the burner: a trigger not quite let go must not keep the engine up.
                Throttle = On(Bind.SlowDown) ? PilotInput.SlowDown : Mathf.Max(Trigger(Axis(Keybinds.Throttle)), On(Bind.Burner) ? 1f : 0f),
                OverPull = over,
            };
        }

        /// <summary>The look stick (left by default), dead zone removed, plus any look keys: +X right, +Y down.</summary>
        public Vector2 Look()
        {
            // The keys say where to look, so they skip the stick's invert (ChaseCamera inverts what it is given).
            var keys = new Vector2(Pair(Bind.LookRight, Bind.LookLeft) * (ChaseCamera.InvertLookX ? -1f : 1f),
                Pair(Bind.LookDown, Bind.LookUp) * (ChaseCamera.InvertLookY ? -1f : 1f));
            Vector2 v = DeadZone(new Vector2(Axis(Keybinds.LookX), Axis(Keybinds.LookY)), 0.1f) + keys;
            return v.LengthSquared() > 1f ? v.Normalized() : v;
        }
    }
}
