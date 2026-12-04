using Godot;

namespace AllTheCircles.Game
{
    public enum GameKey { S, Tab, F, Space, Shift, Ctrl, H, R, T, Enter, Escape, Alpha1, Alpha2, Alpha3 }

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
            Key.Enter, Key.Escape, Key.Key1, Key.Key2, Key.Key3,
        };

        private static readonly bool[] _held = new bool[Map.Length];
        private static readonly bool[] _prev = new bool[Map.Length];
        private static readonly bool[] _mouseHeld = new bool[3];
        private static readonly bool[] _mousePrev = new bool[3];
        private static Vector2 _mouseAcc, _mouseFrame;
        private static float _scrollAcc, _scrollFrame;

        public static void Feed(InputEvent e)
        {
            if (e is InputEventMouseMotion motion)
                _mouseAcc += motion.ScreenRelative;
            else if (e is InputEventMouseButton button && button.Pressed)
            {
                if (button.ButtonIndex == MouseButton.WheelUp) _scrollAcc += 1f;
                else if (button.ButtonIndex == MouseButton.WheelDown) _scrollAcc -= 1f;
            }
        }

        public static void Poll()
        {
            for (int i = 0; i < Map.Length; i++)
            {
                _prev[i] = _held[i];
                _held[i] = Input.IsPhysicalKeyPressed(Map[i]);
            }
            _held[(int)GameKey.Enter] |= Input.IsPhysicalKeyPressed(Key.KpEnter);

            for (int i = 0; i < 3; i++)
            {
                _mousePrev[i] = _mouseHeld[i];
                _mouseHeld[i] = Input.IsMouseButtonPressed(i == 0 ? MouseButton.Left : i == 1 ? MouseButton.Right : MouseButton.Middle);
            }

            _mouseFrame = _mouseAcc;
            _mouseAcc = Vector2.Zero;
            _scrollFrame = _scrollAcc;
            _scrollAcc = 0f;
        }

        public static bool Held(GameKey k) => _held[(int)k];
        public static bool Pressed(GameKey k) => _held[(int)k] && !_prev[(int)k];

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
