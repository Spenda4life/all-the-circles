using System;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>The keyboard and mouse actions a player can rebind on the Keybinds page. The controller layout is fixed.</summary>
    public enum Bind { PitchUp, PitchDown, RollLeft, RollRight, Burner, PullToLimit, LimiterOff, Gun, Missile, NextTarget, LookAtTarget, Map, Help, NextJet, TimeWarp, Flares }

    /// <summary>
    /// What each <see cref="Bind"/> is on: two slots, each a physical key (layout-proof, like the rest of the input) or a mouse
    /// button. Saved to user://keybinds.cfg; a key sits on one action at most, so binding it takes it off any other.
    /// Esc, Enter and F1 are fixed (menus and the dev menu need them), and so are the debrief's keys.
    /// </summary>
    public static class Keybinds
    {
        public const int Slots = 2;
        private const string SavePath = "user://keybinds.cfg";

        /// <summary>One binding: a key, a mouse button, or nothing.</summary>
        public readonly struct Binding : IEquatable<Binding>
        {
            public readonly Key Key;
            public readonly MouseButton Mouse;
            public Binding(Key key) { Key = key; Mouse = MouseButton.None; }
            public Binding(MouseButton mouse) { Key = Key.None; Mouse = mouse; }
            public bool IsNone => Key == Key.None && Mouse == MouseButton.None;
            public bool Equals(Binding o) => Key == o.Key && Mouse == o.Mouse;
            public override bool Equals(object o) => o is Binding i && Equals(i);
            public override int GetHashCode() => (int)Key * 31 + (int)Mouse;
        }

        public static readonly int Count = Enum.GetValues<Bind>().Length;

        private static Binding[,] Defaults()
        {
            var d = new Binding[Count, Slots];
            void Def(Bind b, Binding a, Binding c = default) { d[(int)b, 0] = a; d[(int)b, 1] = c; }
            Def(Bind.PitchUp, new Binding(Key.S), new Binding(Key.Down));
            Def(Bind.PitchDown, new Binding(Key.W), new Binding(Key.Up));
            Def(Bind.RollLeft, new Binding(Key.A), new Binding(Key.Left));
            Def(Bind.RollRight, new Binding(Key.D), new Binding(Key.Right));
            Def(Bind.Burner, new Binding(Key.Space));
            Def(Bind.PullToLimit, new Binding(Key.Ctrl));
            Def(Bind.LimiterOff, new Binding(Key.Shift));
            Def(Bind.Gun, new Binding(MouseButton.Left));
            Def(Bind.Missile, new Binding(MouseButton.Right));
            Def(Bind.NextTarget, new Binding(Key.Tab));
            Def(Bind.LookAtTarget, new Binding(Key.V));
            Def(Bind.Map, new Binding(Key.M));
            Def(Bind.Help, new Binding(Key.H));
            Def(Bind.NextJet, new Binding(Key.F));
            Def(Bind.TimeWarp, new Binding(Key.T));
            Def(Bind.Flares, new Binding(Key.E));
            return d;
        }

        private static Binding[,] _binds;
        private static Binding[,] Binds => _binds ??= Load();

        public static string Name(Bind b) => b switch
        {
            Bind.PitchUp => "Pitch up (pull)",
            Bind.PitchDown => "Pitch down (push)",
            Bind.RollLeft => "Roll left",
            Bind.RollRight => "Roll right",
            Bind.Burner => "Afterburner",
            Bind.PullToLimit => "Pull to the limit (past the buffet)",
            Bind.LimiterOff => "Limiter off (cobra)",
            Bind.Gun => "Gun",
            Bind.Missile => "Missile",
            Bind.NextTarget => "Designate the next target",
            Bind.LookAtTarget => "Lock the view on the target",
            Bind.Map => "Map / fly",
            Bind.Help => "Tips on or off",
            Bind.NextJet => "Spectate: next jet",
            Bind.TimeWarp => "Spectate: ×4 speed",
            Bind.Flares => "Flares (cartoon theme; otherwise automatic)",
            _ => b.ToString(),
        };

        public static Binding Get(Bind b, int slot) => Binds[(int)b, slot];

        /// <summary>Held right now, on either slot. Reads the device directly, so it works outside <see cref="InputReader"/> too.</summary>
        public static bool Held(Bind b)
        {
            for (int s = 0; s < Slots; s++)
            {
                var i = Binds[(int)b, s];
                if (i.Key != Key.None && Godot.Input.IsPhysicalKeyPressed(i.Key)) return true;
                if (i.Mouse != MouseButton.None && Godot.Input.IsMouseButtonPressed(i.Mouse)) return true;
            }
            return false;
        }

        /// <summary>The first slot's name for prompts ("Space", "LMB"); "unbound" when both are empty.</summary>
        public static string Label(Bind b)
        {
            for (int s = 0; s < Slots; s++) if (!Binds[(int)b, s].IsNone) return Label(Binds[(int)b, s]);
            return "unbound";
        }

        private static bool? _headless;

        public static string Label(Binding i)
        {
            if (i.Mouse != MouseButton.None)
                return i.Mouse switch
                {
                    MouseButton.Left => "LMB",
                    MouseButton.Right => "RMB",
                    MouseButton.Middle => "MMB",
                    MouseButton.Xbutton1 => "Mouse 4",
                    MouseButton.Xbutton2 => "Mouse 5",
                    _ => $"Mouse {(int)i.Mouse}",
                };
            if (i.Key == Key.None) return "";
            // The name of the key in that position on this keyboard's layout (Z on AZERTY where QWERTY has W).
            // (A headless run has no keyboard layout to ask, and says so on every call.)
            _headless ??= DisplayServer.GetName() == "headless";
            Key shown = _headless.Value ? Key.None : DisplayServer.KeyboardGetKeycodeFromPhysical(i.Key);
            string name = OS.GetKeycodeString(shown == Key.None ? i.Key : shown);
            return string.IsNullOrEmpty(name) ? i.Key.ToString() : name;
        }

        // ------------------------------------------------------------------ changing them

        /// <summary>The action and slot waiting for a key, or null.</summary>
        public static (Bind bind, int slot)? Capturing { get; private set; }
        private static ulong _capturedFrame;

        /// <summary>What the last change did, for the page to show (e.g. that the key came off another action).</summary>
        public static string LastNote { get; private set; }

        /// <summary>A capture is on, or ended this frame or the last: the key that ended it must not also act on the page.</summary>
        public static bool Busy => Capturing != null || Engine.GetProcessFrames() - _capturedFrame < 2;

        public static void BeginCapture(Bind b, int slot) { Capturing = (b, slot); LastNote = null; }

        /// <summary>Called with every input event (from <see cref="InputReader.Feed"/>); true when it was taken as a binding.</summary>
        public static bool TryCapture(InputEvent e)
        {
            if (Capturing is not { } cap) return false;
            var (bind, slot) = cap;
            Binding got;
            if (e is InputEventKey k && k.Pressed && !k.Echo)
            {
                Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                if (key == Key.Escape) { EndCapture(); LastNote = "Cancelled."; return true; }
                if (key == Key.Enter || key == Key.KpEnter || key == Key.F1) { LastNote = $"{OS.GetKeycodeString(key)} is fixed; pick another key, or Esc to cancel."; return true; }
                if (key == Key.Delete || key == Key.Backspace) { Set(bind, slot, default); EndCapture(); LastNote = $"{Name(bind)}: slot cleared."; return true; }
                got = new Binding(key);
            }
            else if (e is InputEventMouseButton m && m.Pressed && m.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight))
                got = new Binding(m.ButtonIndex);
            else return false;

            Set(bind, slot, got);
            EndCapture();
            return true;
        }

        private static void EndCapture() { Capturing = null; _capturedFrame = Engine.GetProcessFrames(); }

        public static void CancelCapture() { if (Capturing != null) EndCapture(); }

        /// <summary>Puts <paramref name="input"/> on one slot, takes it off everything else, and saves.</summary>
        public static void Set(Bind bind, int slot, Binding input)
        {
            if (!input.IsNone)
                for (int b = 0; b < Count; b++)
                    for (int s = 0; s < Slots; s++)
                        if ((b != (int)bind || s != slot) && Binds[b, s].Equals(input))
                        {
                            Binds[b, s] = default;
                            if (b != (int)bind) LastNote = $"{Label(input)} was on {Name((Bind)b)}; it is now on {Name(bind)} only.";
                        }
            Binds[(int)bind, slot] = input;
            Save();
        }

        public static void ResetAll()
        {
            _binds = Defaults();
            Save();
            LastNote = "Back to the defaults.";
        }

        // ------------------------------------------------------------------ the file

        // One line per action: "Burner=Key:Space,", each slot "Key:<Godot.Key name>", "Mouse:<MouseButton name>" or empty.
        private static Binding[,] Load()
        {
            var d = Defaults();
            if (!FileAccess.FileExists(SavePath)) return d;
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            if (f == null) return d;
            var saved = new bool[Count];
            while (!f.EofReached())
            {
                string line = f.GetLine().Trim();
                int eq = line.IndexOf('=');
                if (eq < 0 || !Enum.TryParse(line[..eq], out Bind b)) continue; // unknown or renamed actions keep their defaults
                string[] parts = line[(eq + 1)..].Split(',');
                for (int s = 0; s < Slots && s < parts.Length; s++) d[(int)b, s] = Parse(parts[s]);
                saved[(int)b] = true;
            }
            // An action newer than the file keeps its default only where no saved action already has that key
            // (a file from before Tab designated targets still has the map on Tab).
            for (int n = 0; n < Count; n++)
            {
                if (saved[n]) continue;
                for (int s = 0; s < Slots; s++)
                    for (int o = 0; o < Count; o++)
                        if (saved[o] && !d[n, s].IsNone && (d[o, 0].Equals(d[n, s]) || d[o, 1].Equals(d[n, s]))) d[n, s] = default;
            }
            return d;
        }

        private static Binding Parse(string s)
        {
            if (s.StartsWith("Key:") && Enum.TryParse(s[4..], out Key k)) return new Binding(k);
            if (s.StartsWith("Mouse:") && Enum.TryParse(s[6..], out MouseButton m)) return new Binding(m);
            return default;
        }

        private static string Format(Binding i) => i.Mouse != MouseButton.None ? $"Mouse:{i.Mouse}" : i.Key != Key.None ? $"Key:{i.Key}" : "";

        private static void Save()
        {
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            if (f == null) { GD.PushWarning($"Could not save {SavePath}: {FileAccess.GetOpenError()}"); return; }
            for (int b = 0; b < Count; b++)
            {
                var parts = new string[Slots];
                for (int s = 0; s < Slots; s++) parts[s] = Format(Binds[b, s]);
                f.StoreLine($"{(Bind)b}={string.Join(",", parts)}");
            }
        }
    }
}
