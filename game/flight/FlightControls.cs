using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The flying controls, shared by the flight test and the match. As in MSFS and FlightGear: left stick pitch and roll,
    /// right stick look, L1/R1 a ramped yaw, R2 power and then burner, L2 brake. Keyboard: WASD or arrows, Q/E, Shift, Ctrl.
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
        private static float Pair(Key plus, Key minus) => (Key(plus) ? 1f : 0f) - (Key(minus) ? 1f : 0f);

        /// <summary>Round dead zone, rescaled so movement starts from zero at its edge.</summary>
        public static Vector2 DeadZone(Vector2 s, float zone)
        {
            float len = s.Length();
            return len <= zone ? Vector2.Zero : s / len * Mathf.Min(1f, (len - zone) / (0.97f - zone));
        }

        private static float Trigger(float v) => Mathf.Clamp((v - 0.06f) / 0.9f, 0f, 1f);

        public PilotInput Read()
        {
            Vector2 stick = DeadZone(new Vector2(Axis(JoyAxis.LeftX), Axis(JoyAxis.LeftY)), 0.08f);
            float pitch = stick.Y + Pair(Godot.Key.S, Godot.Key.W) + Pair(Godot.Key.Down, Godot.Key.Up);
            float roll = stick.X + Pair(Godot.Key.D, Godot.Key.A) + Pair(Godot.Key.Right, Godot.Key.Left);
            float yaw = Pair(Godot.Key.E, Godot.Key.Q) + (Button(JoyButton.RightShoulder) ? 1f : 0f) - (Button(JoyButton.LeftShoulder) ? 1f : 0f);
            return new PilotInput
            {
                Pitch = Mathf.Clamp(InvertPitch ? -pitch : pitch, -1f, 1f),
                Roll = Mathf.Clamp(roll, -1f, 1f),
                Yaw = Mathf.Clamp(yaw, -1f, 1f),
                Throttle = Mathf.Max(Trigger(Axis(JoyAxis.TriggerRight)), Key(Godot.Key.Shift) ? 1f : 0f),
                Brake = Mathf.Max(Trigger(Axis(JoyAxis.TriggerLeft)), Key(Godot.Key.Ctrl) ? 1f : 0f),
            };
        }

        /// <summary>Right stick, dead zone removed: +X right, +Y down.</summary>
        public Vector2 Look() => DeadZone(new Vector2(Axis(JoyAxis.RightX), Axis(JoyAxis.RightY)), 0.1f);
    }
}
