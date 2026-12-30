using Godot;

namespace AllTheCircles.Game
{
    public enum GameKey { Shift, Enter, Escape, Up, Down }

    /// <summary>What the controller's buttons mean right now.</summary>
    public enum PadMode { Fly, Dead, Tsd, Menu, Over }

    /// <summary>
    /// Polled input with "pressed this frame" edges, so game code reads like a per-frame update.
    /// Uses physical key positions (WASD stays put on AZERTY etc.). No Input Map setup needed.
    /// Call <see cref="Feed"/> from _Input and <see cref="Poll"/> once at the start of each frame.
    /// </summary>
    public static class InputReader
    {
        /// <summary>The key of each <see cref="GameKey"/>, in its order. Everything else is a <see cref="Bind"/>.</summary>
        private static readonly Key[] Map = { Key.Shift, Key.Enter, Key.Escape, Key.Up, Key.Down };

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
        private static readonly bool[] _stale = new bool[(int)PadButton.RT + 1]; // held since before the mode changed
        private static bool _dpadLeftPrev, _dpadRightPrev, _dpadUpPrev, _dpadDownPrev;

        /// <summary>True when the last thing touched was the controller. Decides how to steer and which prompts to show.</summary>
        public static bool UsingPad { get; private set; }

        /// <summary>The cursor stick, +X right and +Y up, with the dead zone removed (length 0 to 1).</summary>
        public static Vector2 Stick { get; private set; }

        /// <summary>D-pad left (-1) or right (+1), on the frame it is pressed (the dev menu's pages).</summary>
        public static int DpadStep { get; private set; }

        /// <summary>Up (-1) or down (+1) a list, on the frame the arrow key or D-pad is pressed (the Esc menu).</summary>
        public static int MenuStep { get; private set; }

        /// <summary>The prompt for a control: the controller's when that is in use, otherwise the keyboard's.</summary>
        public static string Prompt(string keyboard, string pad) => UsingPad ? pad : keyboard;

        /// <summary>The prompt for a rebindable action: its controller button or its first key, as bound now.</summary>
        public static string Prompt(Bind b) => UsingPad ? Keybinds.PadLabel(b) : Keybinds.Label(b);

        /// <summary>The controller is moving the cursor itself, so ignore the mouse motion that causes.</summary>
        public static void NoteWarp() => _warpedAt = Time.GetTicksMsec() / 1000f;

        private static Vector2 _padCursor;
        private static bool _padCursorActive;

        /// <summary>In menus either stick drives the mouse cursor; on the large TSD only the look stick, as the other one flies.</summary>
        public static void MoveCursor(Viewport vp, float dt)
        {
            Vector2 stick = Stick;
            if (stick == Vector2.Zero || Input.MouseMode != Input.MouseModeEnum.Visible)
            {
                _padCursorActive = false;
                return;
            }
            Vector2 size = vp.GetVisibleRect().Size;
            if (!_padCursorActive) _padCursor = vp.GetMousePosition();
            _padCursorActive = true;
            // Gentle near the centre for precise picks; crosses the screen in about a second at full tilt.
            _padCursor += new Vector2(stick.X, -stick.Y) * stick.Length() * size.Y * 1.1f * dt;
            _padCursor = _padCursor.Clamp(Vector2.Zero, size - Vector2.One);
            NoteWarp();
            vp.WarpMouse(_padCursor);
        }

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

        private static bool _rumbling;
        /// <summary>Shakes the controller in use, for this frame and a little on; 0 and 0 stops it.</summary>
        public static void Rumble(float weak, float strong)
        {
            bool on = _pad >= 0 && UsingPad && (weak > 0.02f || strong > 0.02f);
            if (on) Input.StartJoyVibration(_pad, Mathf.Clamp(weak, 0f, 1f), Mathf.Clamp(strong, 0f, 1f), 0.15f);
            else if (_rumbling && _pad >= 0) Input.StopJoyVibration(_pad);
            _rumbling = on;
        }

        /// <param name="focused">Controllers report even when another window is in front; ignore them then.</param>
        public static void Poll(PadMode mode, bool focused)
        {
            for (int i = 0; i < Map.Length; i++)
            {
                _prev[i] = _held[i];
                _held[i] = (!Keybinds.Typing || Map[i] == Key.Escape) && Input.IsPhysicalKeyPressed(Map[i]);
            }
            _held[(int)GameKey.Enter] |= !Keybinds.Typing && Input.IsPhysicalKeyPressed(Key.KpEnter);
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

            MenuStep = (Pressed(GameKey.Down) ? 1 : 0) - (Pressed(GameKey.Up) ? 1 : 0);
            PollPad(mode, focused);
            if (ActPressed(Bind.ZoomIn)) _scrollAcc += 2f; // large TSD range, debrief zoom
            if (ActPressed(Bind.ZoomOut)) _scrollAcc -= 2f;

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

            // The cursor: in menus either stick, whichever is pushed further; on the large TSD the look stick, as the other one is flying.
            var left = new Vector2(Input.GetJoyAxis(_pad, JoyAxis.LeftX), -Input.GetJoyAxis(_pad, JoyAxis.LeftY));
            var right = new Vector2(Input.GetJoyAxis(_pad, JoyAxis.RightX), -Input.GetJoyAxis(_pad, JoyAxis.RightY));
            var raw = mode == PadMode.Tsd ? (Keybinds.FlyRightStick ? left : right) : right.Length() > left.Length() ? right : left;
            float len = raw.Length();
            if (len > DeadZone) Stick = raw / len * Mathf.Min(1f, (len - DeadZone) / (0.95f - DeadZone));

            // A button held through a mode change must be released before it means something else
            // (so the press that ends one screen never acts on the next).
            // Held flares, and the flying controls, carry on through the TSD growing or shrinking.
            bool flying = (mode is PadMode.Fly or PadMode.Tsd) && (_mode is PadMode.Fly or PadMode.Tsd);
            for (int i = 0; i < _stale.Length; i++)
                _stale[i] = Keybinds.PadDown(_pad, (PadButton)i) && (_stale[i] || (mode != _mode && !(flying && Flies((PadButton)i))));
            _mode = mode;

            // Each action's controller button counts on the screens it is read on (Keybinds.Screens).
            Screen on = mode switch
            {
                PadMode.Fly => Screen.Fly,
                PadMode.Dead => Screen.Dead,
                PadMode.Tsd => Screen.Tsd,
                PadMode.Over => Screen.Over,
                _ => Screen.Menu | Screen.Debrief,
            };
            for (int i = 0; i < Keybinds.Count; i++)
            {
                var b = (Bind)i;
                if ((Keybinds.Screens(b) & on) != 0) OrAct(b, Down(Keybinds.PadOf(b)));
            }
            if (mode is PadMode.Menu or PadMode.Over)
                _mouseHeld[0] |= _actHeld[(int)Bind.Click];

            bool dl = Down(PadButton.DpadLeft), dr = Down(PadButton.DpadRight);
            if (dl && !_dpadLeftPrev) DpadStep = -1; // dev menu pages
            if (dr && !_dpadRightPrev) DpadStep = 1;
            _dpadLeftPrev = dl; _dpadRightPrev = dr;
            bool du = Down(PadButton.DpadUp), dd = Down(PadButton.DpadDown);
            if (du && !_dpadUpPrev) MenuStep = -1;
            if (dd && !_dpadDownPrev) MenuStep = 1;
            _dpadUpPrev = du; _dpadDownPrev = dd;
        }

        private static bool Flies(PadButton p)
        {
            if (p == Keybinds.PadOf(Bind.Flares)) return true;
            for (var b = Bind.PitchUp; b <= Bind.LimiterOff; b++) if (p == Keybinds.PadOf(b)) return true;
            return false;
        }

        /// <summary>Held since before this screen came up (the X that started the match): it means nothing until let go.</summary>
        public static bool Stale(PadButton b) => _stale[(int)b];

        private static bool Down(PadButton b) => b != PadButton.None && Keybinds.PadDown(_pad, b) && !_stale[(int)b];
        private static void OrAct(Bind b, bool down) => _actHeld[(int)b] |= down;

        private static bool Touched(int id)
        {
            for (var b = JoyButton.A; b <= JoyButton.DpadRight; b++) if (Input.IsJoyButtonPressed(id, b)) return true;
            return new Vector2(Input.GetJoyAxis(id, JoyAxis.LeftX), Input.GetJoyAxis(id, JoyAxis.LeftY)).Length() > 0.3f
                || new Vector2(Input.GetJoyAxis(id, JoyAxis.RightX), Input.GetJoyAxis(id, JoyAxis.RightY)).Length() > 0.3f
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
