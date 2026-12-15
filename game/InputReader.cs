using Godot;

namespace AllTheCircles.Game
{
    public enum GameKey { S, Tab, F, Space, Shift, Ctrl, H, R, T, Enter, Escape, Alpha1, Alpha2, Alpha3, F1, W, A, D, Q, E, C, Left, Right, BracketLeft, BracketRight, Alpha4 }

    /// <summary>What the controller's buttons mean right now.</summary>
    public enum PadMode { Fly, Dead, Map, Menu, Over }

    /// <summary>
    /// Polled input with "pressed this frame" edges, so game code reads like a per-frame update.
    /// Uses physical key positions (WASD stays put on AZERTY etc.). No Input Map setup needed.
    /// Call <see cref="Feed"/> from _Input and <see cref="Poll"/> once at the start of each frame.
    /// </summary>
    public static class InputReader
    {
        private static readonly Key[] Map =
        {
            Key.S, Key.Tab, Key.F, Key.Space, Key.Shift, Key.Ctrl, Key.H, Key.R, Key.T,
            Key.Enter, Key.Escape, Key.Key1, Key.Key2, Key.Key3, Key.F1,
            Key.W, Key.A, Key.D, Key.Q, Key.E, Key.C, Key.Left, Key.Right, Key.Bracketleft, Key.Bracketright, Key.Key4,
        };

        private static readonly bool[] _held = new bool[Map.Length];
        private static readonly bool[] _prev = new bool[Map.Length];
        private static readonly bool[] _actHeld = new bool[Keybinds.Count];
        private static readonly bool[] _actPrev = new bool[Keybinds.Count];
        private static readonly bool[] _mouseHeld = new bool[3];
        private static readonly bool[] _mousePrev = new bool[3];
        private static Vector2 _mouseAcc, _mouseFrame;
        private static float _scrollAcc, _scrollFrame;

        // ---- controller (Xbox layout)
        private const float DeadZone = 0.15f;
        private static float _warpedAt = -1f;
        private static int _pad = -1;
        private static PadMode _mode;
        private static readonly bool[] _stale = new bool[(int)JoyButton.DpadRight + 1]; // held since before the mode changed
        private static bool _dpadLeftPrev, _dpadRightPrev, _dpadUpPrev, _dpadDownPrev;

        /// <summary>True when the last thing touched was the controller. Decides how to steer and which prompts to show.</summary>
        public static bool UsingPad { get; private set; }

        /// <summary>Left stick, +X right and +Y up, with the dead zone removed (length 0 to 1).</summary>
        public static Vector2 Stick { get; private set; }

        /// <summary>D-pad left (-1) or right (+1), on the frame it is pressed.</summary>
        public static int DpadStep { get; private set; }

        /// <summary>The prompt for a control: the controller's when that is in use, otherwise the keyboard's.</summary>
        public static string Prompt(string keyboard, string pad) => UsingPad ? pad : keyboard;

        /// <summary>The controller is moving the cursor itself, so ignore the mouse motion that causes.</summary>
        public static void NoteWarp() => _warpedAt = Time.GetTicksMsec() / 1000f;

        public static void Feed(InputEvent e)
        {
            if (Keybinds.TryCapture(e)) return; // the Keybinds page took it
            if (e is InputEventMouseMotion motion)
            {
                if (Time.GetTicksMsec() / 1000f - _warpedAt < 0.15f) return;
                _mouseAcc += motion.ScreenRelative;
                if (motion.ScreenRelative.Length() > 3f) UsingPad = false;
            }
            else if (e is InputEventKey) UsingPad = false;
            else if (e is InputEventMouseButton button && button.Pressed)
            {
                if (button.ButtonIndex == MouseButton.WheelUp) _scrollAcc += 1f;
                else if (button.ButtonIndex == MouseButton.WheelDown) _scrollAcc -= 1f;
                UsingPad = false;
            }
        }

        /// <param name="focused">Controllers report even when another window is in front; ignore them then.</param>
        public static void Poll(PadMode mode, bool focused)
        {
            for (int i = 0; i < Map.Length; i++)
            {
                _prev[i] = _held[i];
                _held[i] = Input.IsPhysicalKeyPressed(Map[i]);
            }
            _held[(int)GameKey.Enter] |= Input.IsPhysicalKeyPressed(Key.KpEnter);
            for (int i = 0; i < _actHeld.Length; i++)
            {
                _actPrev[i] = _actHeld[i];
                _actHeld[i] = Keybinds.Held((Bind)i);
            }

            for (int i = 0; i < 3; i++)
            {
                _mousePrev[i] = _mouseHeld[i];
                _mouseHeld[i] = Input.IsMouseButtonPressed(i == 0 ? MouseButton.Left : i == 1 ? MouseButton.Right : MouseButton.Middle);
            }

            PollPad(mode, focused);

            _mouseFrame = _mouseAcc;
            _mouseAcc = Vector2.Zero;
            _scrollFrame = _scrollAcc;
            _scrollAcc = 0f;
        }

        private static void PollPad(PadMode mode, bool focused)
        {
            Stick = Vector2.Zero;
            DpadStep = 0;
            var pads = Input.GetConnectedJoypads();
            if (pads.Count == 0) { UsingPad = false; _pad = -1; return; }
            if (!focused) return;
            if (!pads.Contains(_pad)) _pad = pads[0];
            foreach (int id in pads) if (Touched(id)) { _pad = id; UsingPad = true; break; } // whichever pad is in use

            var raw = new Vector2(Input.GetJoyAxis(_pad, JoyAxis.LeftX), -Input.GetJoyAxis(_pad, JoyAxis.LeftY));
            float len = raw.Length();
            if (len > DeadZone) Stick = raw / len * Mathf.Min(1f, (len - DeadZone) / (0.95f - DeadZone));

            // A button held through a mode change must be released before it means something else
            // (so the press that ends one screen never acts on the next).
            for (int i = 0; i < _stale.Length; i++)
                _stale[i] = Input.IsJoyButtonPressed(_pad, (JoyButton)i) && (_stale[i] || mode != _mode);
            _mode = mode;

            bool a = Down(JoyButton.A), b = Down(JoyButton.B), x = Down(JoyButton.X), start = Down(JoyButton.Start), back = Down(JoyButton.Back);
            Or(GameKey.Shift, Input.GetJoyAxis(_pad, JoyAxis.TriggerRight) > 0.35f);
            Or(GameKey.S, Input.GetJoyAxis(_pad, JoyAxis.TriggerLeft) > 0.35f);
            OrAct(Bind.Map, Down(JoyButton.Y));
            switch (mode)
            {
                case PadMode.Fly:
                    OrAct(Bind.Gun, a);
                    OrAct(Bind.Missile, b);
                    Or(GameKey.Space, x);
                    OrAct(Bind.NextTarget, Down(JoyButton.RightShoulder));
                    OrAct(Bind.PullToLimit, Down(JoyButton.LeftShoulder)); // the cartoon theme's cash-in hold
                    OrAct(Bind.Flares, Input.GetJoyAxis(_pad, JoyAxis.TriggerLeft) > 0.35f);
                    OrAct(Bind.LookAtTarget, Down(JoyButton.RightStick));
                    OrAct(Bind.Help, back);
                    Or(GameKey.Escape, start);
                    break;
                case PadMode.Dead:
                    OrAct(Bind.NextJet, a);
                    OrAct(Bind.TimeWarp, x);
                    Or(GameKey.Escape, start);
                    break;
                case PadMode.Map: // A clicks, B is Ctrl+click
                    _mouseHeld[0] |= a || b;
                    Or(GameKey.Ctrl, b);
                    Or(GameKey.Space, x);
                    _mouseHeld[2] |= Down(JoyButton.RightShoulder);
                    Or(GameKey.Escape, start);
                    break;
                case PadMode.Menu:
                    _mouseHeld[0] |= a;
                    Or(GameKey.Enter, start); // Launch on the start menu
                    Or(GameKey.Escape, start || b); // Resume when paused, or leave the dev menu
                    break;
                case PadMode.Over:
                    Or(GameKey.R, start);
                    Or(GameKey.Enter, back);
                    break;
            }

            bool up = Down(JoyButton.DpadUp), down = Down(JoyButton.DpadDown), left = Down(JoyButton.DpadLeft), right = Down(JoyButton.DpadRight);
            if (up && !_dpadUpPrev) _scrollAcc += 2f;
            if (down && !_dpadDownPrev) _scrollAcc -= 2f;
            if (left && !_dpadLeftPrev) DpadStep = -1;
            if (right && !_dpadRightPrev) DpadStep = 1;
            _dpadUpPrev = up; _dpadDownPrev = down; _dpadLeftPrev = left; _dpadRightPrev = right;
        }

        private static bool Down(JoyButton b) => Input.IsJoyButtonPressed(_pad, b) && !_stale[(int)b];
        private static void Or(GameKey k, bool down) => _held[(int)k] |= down;
        private static void OrAct(Bind b, bool down) => _actHeld[(int)b] |= down;

        private static bool Touched(int id)
        {
            for (var b = JoyButton.A; b <= JoyButton.DpadRight; b++) if (Input.IsJoyButtonPressed(id, b)) return true;
            return new Vector2(Input.GetJoyAxis(id, JoyAxis.LeftX), Input.GetJoyAxis(id, JoyAxis.LeftY)).Length() > 0.3f
                || Input.GetJoyAxis(id, JoyAxis.TriggerLeft) > 0.35f || Input.GetJoyAxis(id, JoyAxis.TriggerRight) > 0.35f;
        }

        public static bool Held(GameKey k) => _held[(int)k];
        public static bool Pressed(GameKey k) => _held[(int)k] && !_prev[(int)k];

        /// <summary>A rebindable action (<see cref="Keybinds"/>), with its controller button folded in.</summary>
        public static bool ActHeld(Bind b) => _actHeld[(int)b];
        public static bool ActPressed(Bind b) => _actHeld[(int)b] && !_actPrev[(int)b];

        /// <summary>0 = left, 1 = right, 2 = middle.</summary>
        public static bool MouseHeld(int button) => _mouseHeld[button];
        public static bool MousePressed(int button) => _mouseHeld[button] && !_mousePrev[button];

        /// <summary>Mouse movement this frame in screen pixels (+X right, +Y down).</summary>
        public static Vector2 MouseDelta() => _mouseFrame;

        /// <summary>Forget mouse movement (call when the cursor is captured, so the aim doesn't jump).</summary>
        public static void FlushMouse() { _mouseAcc = _mouseFrame = Vector2.Zero; }

        /// <summary>Wheel notches this frame, + is up.</summary>
        public static float Scroll() => _scrollFrame;
    }
}
