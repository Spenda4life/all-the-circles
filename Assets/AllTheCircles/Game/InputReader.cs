using UnityEngine;
#if ATC_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AllTheCircles.Game
{
    public enum GameKey { W, S, A, D, Q, Tab, F, C, Space, H, R, T, Enter, Escape, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5 }

    /// <summary>
    /// Works with either the new Input System package or the legacy Input Manager, depending on the
    /// project's Active Input Handling setting. No input actions asset needed.
    /// </summary>
    public static class InputReader
    {
#if ATC_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private static Key Map(GameKey k)
        {
            switch (k)
            {
                case GameKey.W: return Key.W;
                case GameKey.S: return Key.S;
                case GameKey.A: return Key.A;
                case GameKey.D: return Key.D;
                case GameKey.Q: return Key.Q;
                case GameKey.Tab: return Key.Tab;
                case GameKey.F: return Key.F;
                case GameKey.C: return Key.C;
                case GameKey.Space: return Key.Space;
                case GameKey.H: return Key.H;
                case GameKey.R: return Key.R;
                case GameKey.T: return Key.T;
                case GameKey.Enter: return Key.Enter;
                case GameKey.Escape: return Key.Escape;
                case GameKey.Alpha1: return Key.Digit1;
                case GameKey.Alpha2: return Key.Digit2;
                case GameKey.Alpha3: return Key.Digit3;
                case GameKey.Alpha4: return Key.Digit4;
                default: return Key.Digit5;
            }
        }

        public static bool Held(GameKey k) => Keyboard.current != null && Keyboard.current[Map(k)].isPressed;
        public static bool Pressed(GameKey k) => Keyboard.current != null && Keyboard.current[Map(k)].wasPressedThisFrame;

        public static bool MouseHeld(int button)
        {
            var m = Mouse.current;
            if (m == null) return false;
            return button == 0 ? m.leftButton.isPressed : button == 1 ? m.rightButton.isPressed : m.middleButton.isPressed;
        }

        public static bool MousePressed(int button)
        {
            var m = Mouse.current;
            if (m == null) return false;
            return button == 0 ? m.leftButton.wasPressedThisFrame : button == 1 ? m.rightButton.wasPressedThisFrame : m.middleButton.wasPressedThisFrame;
        }

        /// <summary>Mouse movement this frame, roughly in "legacy axis" units.</summary>
        public static Vector2 MouseDelta() => Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.05f : Vector2.zero;

        public static float Scroll() => Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 120f : 0f;
#else
        private static KeyCode Map(GameKey k)
        {
            switch (k)
            {
                case GameKey.W: return KeyCode.W;
                case GameKey.S: return KeyCode.S;
                case GameKey.A: return KeyCode.A;
                case GameKey.D: return KeyCode.D;
                case GameKey.Q: return KeyCode.Q;
                case GameKey.Tab: return KeyCode.Tab;
                case GameKey.F: return KeyCode.F;
                case GameKey.C: return KeyCode.C;
                case GameKey.Space: return KeyCode.Space;
                case GameKey.H: return KeyCode.H;
                case GameKey.R: return KeyCode.R;
                case GameKey.T: return KeyCode.T;
                case GameKey.Enter: return KeyCode.Return;
                case GameKey.Escape: return KeyCode.Escape;
                case GameKey.Alpha1: return KeyCode.Alpha1;
                case GameKey.Alpha2: return KeyCode.Alpha2;
                case GameKey.Alpha3: return KeyCode.Alpha3;
                case GameKey.Alpha4: return KeyCode.Alpha4;
                default: return KeyCode.Alpha5;
            }
        }

        public static bool Held(GameKey k) => Input.GetKey(Map(k));
        public static bool Pressed(GameKey k) => Input.GetKeyDown(Map(k));
        public static bool MouseHeld(int button) => Input.GetMouseButton(button);
        public static bool MousePressed(int button) => Input.GetMouseButtonDown(button);
        public static Vector2 MouseDelta() => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        public static float Scroll() => Input.mouseScrollDelta.y;
#endif
    }
}
