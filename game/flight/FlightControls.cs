using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The flying controls, shared by the flight test and the match. Controller (owner's ask, 2026-12-15): right stick pitch and roll,
    /// left stick look, RT power and then burner; both swappable on the Keybinds page, as is every button. No yaw: the flight computer coordinates every turn. Keyboard (defaults,
    /// rebindable in <see cref="Keybinds"/>): WASD or arrows (the pull goes to the limit, as a full stick does), Space burner, C (X) slow down.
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

        public float Axis(JoyAxis a) => Pad >= 0 ? Input.GetJoyAxis(Pad, a) : 0f;
        /// <summary>The action's keys, or its controller button.</summary>
        public bool On(Bind b) => Keybinds.Held(b) || (Keybinds.PadHeld(b, Pad) && !InputReader.Stale(Keybinds.PadOf(b)));
        private float Pair(Bind plus, Bind minus) => (On(plus) ? 1f : 0f) - (On(minus) ? 1f : 0f);

        /// <summary>Round dead zone, rescaled so movement starts from zero at its edge.</summary>
        public static Vector2 DeadZone(Vector2 s, float zone)
        {
            float len = s.Length();
            return len <= zone ? Vector2.Zero : s / len * Mathf.Min(1f, (len - zone) / (0.97f - zone));
        }

        private static float Trigger(float v) => Mathf.Clamp((v - 0.06f) / 0.9f, 0f, 1f);

        /// <summary>Trial: a normal pull finds the best held turn (<see cref="HeldTurn"/>); false: today's fixed limit. F2 swaps them in the air.</summary>
        public static bool HoldTurn = true;
        private static bool _f2;

        /// <summary>
        /// The pilot's stick. There is one normal pull, the same from the pull key and from a full gamepad stick: to the jet's own
        /// limit (<see cref="FlightBody.PullLimit"/>; owner, 2026-12-30).
        /// Limiter off (Shift) or LB held turns the limiter off: fast, the pull goes past the g limit and bleeds speed; slow, into the stall.
        /// </summary>
        public PilotInput Read()
        {
            bool f2 = Input.IsPhysicalKeyPressed(Key.F2);
            if (f2 && !_f2) HoldTurn = !HoldTurn;
            _f2 = f2;
            Vector2 stick = DeadZone(new Vector2(Axis(Keybinds.FlyX), Axis(Keybinds.FlyY)), 0.08f);
            float keys = Pair(Bind.PitchUp, Bind.PitchDown);
            bool over = On(Bind.LimiterOff);
            float pitch = stick.Y + keys;
            float roll = stick.X + Pair(Bind.RollRight, Bind.RollLeft);
            return new PilotInput
            {
                Pitch = Mathf.Clamp(InvertPitch ? -pitch : pitch, -1f, 1f),
                Roll = Mathf.Clamp(roll, -1f, 1f),
                // Slow down wins over the burner: a trigger not quite let go must not keep the engine up.
                Throttle = On(Bind.SlowDown) ? PilotInput.SlowDown : Mathf.Max(Trigger(Axis(Keybinds.Throttle)), On(Bind.Burner) ? 1f : 0f),
                OverPull = over,
                HoldTurn = HoldTurn,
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
