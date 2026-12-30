using System;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>Every action a player can rebind on the Keybinds page: two keyboard/mouse slots and one controller slot each.</summary>
    public enum Bind
    {
        // flying (also the flight test)
        PitchUp, PitchDown, RollLeft, RollRight, Burner, SlowDown, EasePull, LimiterOff,
        LookUp, LookDown, LookLeft, LookRight, ZoomIn, ZoomOut, // the view, the large TSD and the debrief
        // the fight
        Gun, Missile, Flares, NextTarget, LookAtTarget, Map, Help,
        // spectating
        NextJet, TimeWarp,
        // menus
        Pause, Click, Confirm, Back, DevMenu,
        // match over
        Restart, ToMenu, OpenDebrief, NextRound,
        // debrief
        Play, StepBack, StepForward, Slower, Faster, Camera, ReplayJet, TopDown, ShowValues, ShowLog, ShowEm,
        // flight test
        TestReset, TestHelp, TestData, TestInvert, TestCentre,
    }

    /// <summary>Where an action is read. Two actions may share an input only where they are never read on the same screen.</summary>
    [Flags]
    public enum Screen { Fly = 1, Dead = 2, Tsd = 4, Menu = 8, Over = 16, Debrief = 32, Test = 64, All = 127 }

    /// <summary>
    /// A controller button: Godot's <see cref="JoyButton"/> number plus one (so a default <see cref="Keybinds.Binding"/> is None);
    /// the triggers count as buttons when pressed past halfway.
    /// </summary>
    public enum PadButton
    {
        None, A, B, X, Y, Back, Guide, Start, L3, R3, LB, RB, DpadUp, DpadDown, DpadLeft, DpadRight,
        Misc, Paddle1, Paddle2, Paddle3, Paddle4, Touchpad, LT, RT,
    }

    /// <summary>
    /// What each <see cref="Bind"/> is on: two keyboard slots (a physical key, layout-proof like the rest of the input, or a mouse
    /// button) and a controller slot. Saved to user://keybinds.cfg with the stick layout and mouse look. An input sits on one action
    /// at most among those read on the same screen, so binding it takes it off the others. Esc cancels a capture and Delete clears a slot.
    /// </summary>
    public static class Keybinds
    {
        public const int KeySlots = 2, PadSlot = 2, Slots = 3;
        private const string SavePath = "user://keybinds.cfg";
        public const float CaptureSeconds = 6f;

        /// <summary>One binding: a key, a mouse button, a controller button, or nothing.</summary>
        public readonly struct Binding : IEquatable<Binding>
        {
            public readonly Key Key;
            public readonly MouseButton Mouse;
            public readonly PadButton Pad;
            public Binding(Key key) { Key = key; Mouse = MouseButton.None; Pad = PadButton.None; }
            public Binding(MouseButton mouse) { Key = Key.None; Mouse = mouse; Pad = PadButton.None; }
            public Binding(PadButton pad) { Key = Key.None; Mouse = MouseButton.None; Pad = pad; }
            public bool IsNone => Key == Key.None && Mouse == MouseButton.None && Pad == PadButton.None;
            public bool Equals(Binding o) => Key == o.Key && Mouse == o.Mouse && Pad == o.Pad;
            public override bool Equals(object o) => o is Binding i && Equals(i);
            public override int GetHashCode() => ((int)Key * 31 + (int)Mouse) * 31 + (int)Pad;
        }

        private readonly struct Info
        {
            public readonly string Name, Section;
            public readonly Screen Screens;
            public readonly Binding K1, K2;
            public readonly PadButton Pad;
            public Info(string section, string name, Screen screens, Binding k1, Binding k2, PadButton pad)
            { Section = section; Name = name; Screens = screens; K1 = k1; K2 = k2; Pad = pad; }
        }

        public static readonly int Count = Enum.GetValues<Bind>().Length;

        private static readonly Info[] Infos = BuildInfos();

        private static Info[] BuildInfos()
        {
            var d = new Info[Count];
            Binding K(Key k) => new Binding(k);
            Binding M(MouseButton m) => new Binding(m);
            Binding no = default;
            void Def(Bind b, string section, string name, Screen s, Binding k1, Binding k2, PadButton pad = PadButton.None) =>
                d[(int)b] = new Info(section, name, s, k1, k2, pad);
            const Screen flying = Screen.Fly | Screen.Tsd | Screen.Test;
            const string fly = "Flying", look = "Looking", fight = "The fight", spec = "Spectating",
                menu = "Menus", over = "Match over", deb = "Debrief", test = "Flight test";
            Def(Bind.PitchUp, fly, "Pitch up (pull)", flying, K(Key.S), K(Key.Down));
            Def(Bind.PitchDown, fly, "Pitch down (push)", flying, K(Key.W), K(Key.Up));
            Def(Bind.RollLeft, fly, "Roll left", flying, K(Key.A), K(Key.Left));
            Def(Bind.RollRight, fly, "Roll right", flying, K(Key.D), K(Key.Right));
            Def(Bind.Burner, fly, "Afterburner", flying, K(Key.Space), no);
            Def(Bind.SlowDown, fly, "Speed brake, engine to idle (hold)", flying, K(Key.C), no, PadButton.X); // Square on a PlayStation controller
            Def(Bind.EasePull, fly, "Ease the pull (saves speed)", flying, K(Key.Ctrl), no);
            Def(Bind.LimiterOff, fly, "Limiter off (pull past the G limit)", flying, K(Key.Shift), no, PadButton.LB);
            Def(Bind.LookUp, look, "Look up", flying, no, no);
            Def(Bind.LookDown, look, "Look down", flying, no, no);
            Def(Bind.LookLeft, look, "Look left", flying, no, no);
            Def(Bind.LookRight, look, "Look right", flying, no, no);
            Def(Bind.ZoomIn, look, "Zoom in (wheel too)", Screen.Fly | Screen.Tsd | Screen.Dead | Screen.Debrief, no, no, PadButton.DpadUp);
            Def(Bind.ZoomOut, look, "Zoom out (wheel too)", Screen.Fly | Screen.Tsd | Screen.Dead | Screen.Debrief, no, no, PadButton.DpadDown);
            Def(Bind.Gun, fight, "Gun (designates on the large TSD)", Screen.Fly | Screen.Tsd, M(MouseButton.Left), no, PadButton.A);
            Def(Bind.Missile, fight, "Missile / bomb", Screen.Fly | Screen.Tsd, M(MouseButton.Right), no, PadButton.B);
            Def(Bind.Flares, fight, "Flares (hold for a stream)", Screen.Fly | Screen.Tsd, K(Key.E), no, PadButton.LT);
            Def(Bind.NextTarget, fight, "Designate the next target", Screen.Fly | Screen.Tsd, K(Key.Tab), no, PadButton.RB);
            Def(Bind.LookAtTarget, fight, "Lock the view on the target", Screen.Fly, K(Key.V), no, PadButton.R3);
            Def(Bind.Map, fight, "Enlarge the TSD / shrink it", Screen.Fly | Screen.Tsd | Screen.Dead, /* named Map in saved keybinds */ K(Key.M), no, PadButton.Y);
            Def(Bind.Help, fight, "Tips on or off", Screen.Fly, K(Key.H), no, PadButton.Back);
            Def(Bind.Pause, menu, "Esc menu (every screen)", Screen.All, K(Key.Escape), no, PadButton.Start);
            Def(Bind.NextJet, spec, "Next jet", Screen.Dead, K(Key.F), no, PadButton.A);
            Def(Bind.TimeWarp, spec, "×4 speed", Screen.Dead, K(Key.T), no, PadButton.X);
            Def(Bind.Click, menu, "Click (controller cursor)", Screen.Menu | Screen.Over | Screen.Debrief, no, no, PadButton.A);
            Def(Bind.Confirm, menu, "Fly / launch / skip the final kill", Screen.Menu, K(Key.Enter), K(Key.KpEnter), PadButton.X);
            Def(Bind.Back, menu, "Back (and resume)", Screen.Menu | Screen.Debrief, K(Key.Backspace), no, PadButton.B);
            Def(Bind.DevMenu, menu, "Dev menu", Screen.All, K(Key.F1), no, PadButton.L3);
            Def(Bind.Restart, over, "Fly again", Screen.Over, K(Key.R), no, PadButton.X);
            Def(Bind.ToMenu, over, "Back to the menu / lobby", Screen.Over, K(Key.Enter), K(Key.KpEnter), PadButton.Back);
            Def(Bind.OpenDebrief, over, "Debrief the match", Screen.Over, K(Key.D), no);
            Def(Bind.NextRound, over, "Start round 2 (attack and defend)", Screen.Over | Screen.Debrief, K(Key.N), no, PadButton.Y);
            Def(Bind.Play, deb, "Play / pause", Screen.Debrief, K(Key.Space), no, PadButton.X);
            Def(Bind.StepBack, deb, "Back 5 s", Screen.Debrief, K(Key.Left), no, PadButton.DpadLeft);
            Def(Bind.StepForward, deb, "Forward 5 s", Screen.Debrief, K(Key.Right), no, PadButton.DpadRight);
            Def(Bind.Slower, deb, "Slower", Screen.Debrief, K(Key.Bracketleft), no);
            Def(Bind.Faster, deb, "Faster", Screen.Debrief, K(Key.Bracketright), no);
            Def(Bind.Camera, deb, "Next camera", Screen.Debrief, K(Key.C), no);
            Def(Bind.ReplayJet, deb, "Next jet (Shift: previous)", Screen.Debrief, K(Key.F), no);
            Def(Bind.TopDown, deb, "Top-down view", Screen.Debrief, K(Key.T), no);
            Def(Bind.ShowValues, deb, "Values on or off", Screen.Debrief, K(Key.Key1), no);
            Def(Bind.ShowLog, deb, "Log on or off", Screen.Debrief, K(Key.Key2), no);
            Def(Bind.ShowEm, deb, "EM diagram on or off", Screen.Debrief, K(Key.Key3), no);
            Def(Bind.TestReset, test, "Restart the flight", Screen.Test, K(Key.R), no, PadButton.Back);
            Def(Bind.TestHelp, test, "Help on or off", Screen.Test, K(Key.H), no, PadButton.DpadUp);
            Def(Bind.TestData, test, "Data on or off", Screen.Test, K(Key.F3), no, PadButton.DpadDown);
            Def(Bind.TestInvert, test, "Invert pitch", Screen.Test, K(Key.I), no, PadButton.DpadRight);
            Def(Bind.TestCentre, test, "Centre the view", Screen.Test, K(Key.V), no);
            return d;
        }

        private static Binding[,] Defaults()
        {
            var d = new Binding[Count, Slots];
            for (int b = 0; b < Count; b++)
            {
                d[b, 0] = Infos[b].K1;
                d[b, 1] = Infos[b].K2;
                d[b, PadSlot] = new Binding(Infos[b].Pad);
            }
            return d;
        }

        // ------------------------------------------------------------------ the controller's axes

        /// <summary>True (default): right stick flies (pitch and roll) and the left stick looks. False: the other way round.</summary>
        public static bool FlyRightStick { get { _ = Binds; return _flyRight; } set { _ = Binds; _flyRight = value; Save(); } }
        /// <summary>True (default): RT is power and burner. False: LT.</summary>
        public static bool ThrottleRight { get { _ = Binds; return _throttleRight; } set { _ = Binds; _throttleRight = value; Save(); } }
        /// <summary>The mouse moves the view while flying.</summary>
        public static bool MouseLook { get { _ = Binds; return _mouseLook; } set { _ = Binds; _mouseLook = value; Save(); } }
        private static bool _flyRight = true, _throttleRight = true, _mouseLook = true;

        public static JoyAxis FlyX => FlyRightStick ? JoyAxis.RightX : JoyAxis.LeftX;
        public static JoyAxis FlyY => FlyRightStick ? JoyAxis.RightY : JoyAxis.LeftY;
        public static JoyAxis LookX => FlyRightStick ? JoyAxis.LeftX : JoyAxis.RightX;
        public static JoyAxis LookY => FlyRightStick ? JoyAxis.LeftY : JoyAxis.RightY;
        public static JoyAxis Throttle => ThrottleRight ? JoyAxis.TriggerRight : JoyAxis.TriggerLeft;
        public static string FlyStickName => FlyRightStick ? "Right stick" : "Left stick";
        public static string LookStickName => FlyRightStick ? "Left stick" : "Right stick";
        public static string ThrottleName => ThrottleRight ? "RT" : "LT";

        // ------------------------------------------------------------------ reading

        /// <summary>A note is being typed (<see cref="FeedbackBox"/>): the keyboard and mouse do nothing else, except Esc, which leaves it.</summary>
        public static bool Typing;

        private static Binding[,] _binds;
        private static Binding[,] Binds => _binds ??= Load();
        /// <summary>Reads the file again (the --menu-dump check).</summary>
        public static void Reload() => _binds = null;

        public static string Name(Bind b) => Infos[(int)b].Name;
        public static string Section(Bind b) => Infos[(int)b].Section;
        public static Screen Screens(Bind b) => Infos[(int)b].Screens;

        public static Binding Get(Bind b, int slot) => Binds[(int)b, slot];
        public static PadButton PadOf(Bind b) => Binds[(int)b, PadSlot].Pad;

        /// <summary>A key or mouse slot is held right now. Reads the device directly, so it works outside <see cref="InputReader"/> too.</summary>
        public static bool Held(Bind b)
        {
            if (Typing) return b == Bind.Pause && Godot.Input.IsPhysicalKeyPressed(Key.Escape);
            for (int s = 0; s < KeySlots; s++)
            {
                var i = Binds[(int)b, s];
                if (i.Key != Key.None && Godot.Input.IsPhysicalKeyPressed(i.Key)) return true;
                if (i.Mouse != MouseButton.None && Godot.Input.IsMouseButtonPressed(i.Mouse)) return true;
            }
            return false;
        }

        /// <summary>The controller slot is held on <paramref name="pad"/> (-1: no controller).</summary>
        public static bool PadHeld(Bind b, int pad) => PadDown(pad, PadOf(b));

        /// <summary>The trigger set as the throttle is an axis, never a button, so it can't also fire what is bound to it.</summary>
        public static bool PadDown(int pad, PadButton p) => pad >= 0 && p != (ThrottleRight ? PadButton.RT : PadButton.LT) && p switch
        {
            PadButton.None => false,
            PadButton.LT => Godot.Input.GetJoyAxis(pad, JoyAxis.TriggerLeft) > 0.35f,
            PadButton.RT => Godot.Input.GetJoyAxis(pad, JoyAxis.TriggerRight) > 0.35f,
            _ => Godot.Input.IsJoyButtonPressed(pad, (JoyButton)((int)p - 1)),
        };

        /// <summary>The first keyboard slot's name for prompts ("Space", "LMB"); "unbound" when both are empty.</summary>
        public static string Label(Bind b)
        {
            for (int s = 0; s < KeySlots; s++) if (!Binds[(int)b, s].IsNone) return Label(Binds[(int)b, s]);
            return "unbound";
        }

        /// <summary>The controller slot's name for prompts ("A", "RB"); "unbound" when empty.</summary>
        public static string PadLabel(Bind b) => PadOf(b) == PadButton.None ? "unbound" : PadName(PadOf(b));

        public static string PadName(PadButton p) => p switch
        {
            PadButton.DpadUp => "D-pad up",
            PadButton.DpadDown => "D-pad down",
            PadButton.DpadLeft => "D-pad left",
            PadButton.DpadRight => "D-pad right",
            PadButton.None => "",
            _ => p.ToString(),
        };

        private static bool? _headless;

        public static string Label(Binding i)
        {
            if (i.Pad != PadButton.None) return PadName(i.Pad);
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
            Key named = shown == Key.None ? i.Key : shown;
            if (named == Key.Bracketleft) return "[";
            if (named == Key.Bracketright) return "]";
            if (named == Key.Escape) return "Esc";
            string name = OS.GetKeycodeString(named);
            return string.IsNullOrEmpty(name) ? i.Key.ToString() : name;
        }

        // ------------------------------------------------------------------ changing them

        /// <summary>The action and slot waiting for an input, or null.</summary>
        public static (Bind bind, int slot)? Capturing { get; private set; }
        private static ulong _capturedFrame;
        private static double _captureStart;

        /// <summary>What the last change did, for the page to show (e.g. that the key came off another action).</summary>
        public static string LastNote { get; private set; }

        /// <summary>A capture is on, or ended this frame or the last: the input that ended it must not also act on the page.</summary>
        public static bool Busy => Capturing != null || Engine.GetProcessFrames() - _capturedFrame < 2;

        /// <summary>Seconds left before the capture gives up (so a controller alone can always get out of one).</summary>
        public static float CaptureLeft => Capturing == null ? 0f : Mathf.Max(0f, CaptureSeconds - (float)(Time.GetTicksMsec() / 1000.0 - _captureStart));

        public static void BeginCapture(Bind b, int slot)
        {
            Capturing = (b, slot);
            _captureStart = Time.GetTicksMsec() / 1000.0;
            LastNote = null;
        }

        /// <summary>Once a frame while the page is open: a capture with no input times out.</summary>
        public static void Tick()
        {
            if (Capturing != null && CaptureLeft <= 0f) { EndCapture(); LastNote = "Nothing pressed; unchanged."; }
        }

        /// <summary>Called with every input event (from <see cref="InputReader.Feed"/>); true when it was taken as a binding.</summary>
        public static bool TryCapture(InputEvent e)
        {
            if (Capturing is not { } cap) return false;
            var (bind, slot) = cap;
            bool padSlot = slot == PadSlot;
            Binding got;
            if (e is InputEventKey k && k.Pressed && !k.Echo)
            {
                Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                if (key == Key.Escape) { EndCapture(); LastNote = "Cancelled."; return true; }
                if (key == Key.Delete || key == Key.Backspace) { Set(bind, slot, default); EndCapture(); LastNote = $"{Name(bind)}: slot cleared."; return true; }
                if (padSlot) { LastNote = "That slot takes a controller button; Esc cancels."; return true; }
                got = new Binding(key);
            }
            else if (!padSlot && e is InputEventMouseButton m && m.Pressed
                     && m.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight))
                got = new Binding(m.ButtonIndex);
            else if (padSlot && e is InputEventJoypadButton jb && jb.Pressed && (int)jb.ButtonIndex >= 0 && (int)jb.ButtonIndex < (int)PadButton.Touchpad)
                got = new Binding((PadButton)((int)jb.ButtonIndex + 1));
            else if (padSlot && e is InputEventJoypadMotion jm && jm.AxisValue > 0.5f && jm.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight)
                got = new Binding(jm.Axis == JoyAxis.TriggerLeft ? PadButton.LT : PadButton.RT);
            else return false;

            Set(bind, slot, got);
            EndCapture();
            return true;
        }

        private static void EndCapture() { Capturing = null; _capturedFrame = Engine.GetProcessFrames(); }

        public static void CancelCapture() { if (Capturing != null) EndCapture(); }

        private static bool Shared(int a, int b) => (Infos[a].Screens & Infos[b].Screens) != 0;

        /// <summary>Puts <paramref name="input"/> on one slot, takes it off every action read on the same screens, and saves.</summary>
        public static void Set(Bind bind, int slot, Binding input)
        {
            if (!input.IsNone)
                for (int b = 0; b < Count; b++)
                {
                    if (!Shared(b, (int)bind)) continue;
                    for (int s = 0; s < Slots; s++)
                        if ((b != (int)bind || s != slot) && Binds[b, s].Equals(input))
                        {
                            Binds[b, s] = default;
                            if (b != (int)bind) LastNote = $"{Label(input)} was on {Name((Bind)b)}; it is now on {Name(bind)} only.";
                        }
                }
            Binds[(int)bind, slot] = input;
            Save();
        }

        public static void ResetAll()
        {
            _binds = Defaults();
            _flyRight = _throttleRight = _mouseLook = true;
            Save();
            LastNote = "Back to the defaults.";
        }

        // ------------------------------------------------------------------ the file

        // One line per action: "Burner=Key:Space,,Pad:X", each slot "Key:<Godot.Key name>", "Mouse:<MouseButton name>",
        // "Pad:<PadButton name>" or empty. Then "~FlyStick=Right", "~Throttle=RT", "~MouseLook=On".
        private static Binding[,] Load()
        {
            var d = Defaults();
            if (!FileAccess.FileExists(SavePath)) return d;
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            if (f == null) return d;
            var saved = new bool[Count];
            bool brakeMoved = false;
            while (!f.EofReached())
            {
                string line = f.GetLine().Trim();
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line[..eq], value = line[(eq + 1)..];
                if (key == "~BrakeOnX") { brakeMoved = true; continue; }
                if (key == "~FlyStick") { _flyRight = value != "Left"; continue; }
                if (key == "~Throttle") { _throttleRight = value != "LT"; continue; }
                if (key == "~MouseLook") { _mouseLook = value != "Off"; continue; }
                if (key == "PullToLimit") key = nameof(Bind.EasePull); // the two pulls swapped 2026-12-28: a player's own key stays the modifier
                if (!Enum.TryParse(key, out Bind b)) continue; // unknown or renamed actions keep their defaults
                string[] parts = value.Split(',');
                for (int s = 0; s < Slots && s < parts.Length; s++) d[(int)b, s] = Parse(parts[s]);
                // A file from before controller slots keeps the default controller button.
                if (parts.Length <= PadSlot) d[(int)b, PadSlot] = new Binding(Infos[(int)b].Pad);
                saved[(int)b] = true;
            }
            // The Esc menu opens on every screen. A file from before that has Back on Esc, and Fly and Fly again on Start:
            // those move to their new defaults, or to nothing where the player already uses that for something else there.
            var fresh = Defaults();
            bool Has(int b, Binding i) { for (int s = 0; s < Slots; s++) if (d[b, s].Equals(i)) return true; return false; }
            for (int o = 0; o < Count; o++)
                for (int s = 0; s < Slots; s++)
                {
                    if (o == (int)Bind.Pause || d[o, s].IsNone || !Has((int)Bind.Pause, d[o, s])) continue;
                    var to = fresh[o, s];
                    for (int p = 0; p < Count && !to.IsNone; p++) if (Shared(p, o) && Has(p, to)) to = default;
                    d[o, s] = to;
                }
            // The TSD's keys work while spectating too since 2026-12-21, and its zoom in flight since 2026-12-22. A file from before may
            // have one on the input of an action read only there:
            // that one goes back to its own default, or takes the first of these actions' defaults that is free.
            foreach (var t in new[] { Bind.Map, Bind.ZoomIn, Bind.ZoomOut })
                foreach (var o in new[] { Bind.NextJet, Bind.TimeWarp, Bind.LookAtTarget, Bind.Help })
                    for (int s = 0; s < Slots; s++)
                    {
                        if (d[(int)o, s].IsNone || !Has((int)t, d[(int)o, s])) continue;
                        d[(int)o, s] = default;
                        foreach (var from in new[] { o, t, Bind.NextJet, Bind.TimeWarp, Bind.Map, Bind.ZoomIn, Bind.ZoomOut })
                        {
                            var to = fresh[(int)from, s];
                            bool used = to.IsNone;
                            for (int p = 0; p < Count && !used; p++) used = Shared(p, (int)o) && Has(p, to);
                            if (!used) { d[(int)o, s] = to; break; }
                        }
                    }
            // Slow down moved to X (Square) on 2026-12-30 (owner's ask: not the left bumper). A file from before has it on the old
            // default, D-pad left, or on LB: it moves once, unless X already does something in flight, and LB goes back to
            // limiter off. Any other button is the player's own choice and stays.
            if (!brakeMoved && saved[(int)Bind.SlowDown] && d[(int)Bind.SlowDown, PadSlot].Pad is PadButton.DpadLeft or PadButton.LB)
            {
                var x = fresh[(int)Bind.SlowDown, PadSlot];
                bool used = false;
                for (int p = 0; p < Count && !used; p++) used = Shared(p, (int)Bind.SlowDown) && Has(p, x);
                if (!used)
                {
                    bool bumper = d[(int)Bind.SlowDown, PadSlot].Pad == PadButton.LB;
                    d[(int)Bind.SlowDown, PadSlot] = x;
                    if (bumper && d[(int)Bind.LimiterOff, PadSlot].IsNone) d[(int)Bind.LimiterOff, PadSlot] = fresh[(int)Bind.LimiterOff, PadSlot];
                }
            }
            // An action newer than the file keeps its default only where no saved action on the same screens already has it
            // (a file from before Tab designated targets still has the map on Tab).
            for (int n = 0; n < Count; n++)
            {
                if (saved[n]) continue;
                for (int s = 0; s < Slots; s++)
                    for (int o = 0; o < Count; o++)
                    {
                        if (!saved[o] || d[n, s].IsNone || !Shared(n, o)) continue;
                        for (int os = 0; os < Slots; os++) if (d[o, os].Equals(d[n, s])) { d[n, s] = default; break; }
                    }
            }
            return d;
        }

        private static Binding Parse(string s)
        {
            if (s.StartsWith("Key:") && Enum.TryParse(s[4..], out Key k)) return new Binding(k);
            if (s.StartsWith("Mouse:") && Enum.TryParse(s[6..], out MouseButton m)) return new Binding(m);
            if (s.StartsWith("Pad:") && Enum.TryParse(s[4..], out PadButton p)) return new Binding(p);
            return default;
        }

        private static string Format(Binding i) =>
            i.Pad != PadButton.None ? $"Pad:{i.Pad}" : i.Mouse != MouseButton.None ? $"Mouse:{i.Mouse}" : i.Key != Key.None ? $"Key:{i.Key}" : "";

        private static void Save()
        {
            if (_binds == null) return;
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            if (f == null) { GD.PushWarning($"Could not save {SavePath}: {FileAccess.GetOpenError()}"); return; }
            for (int b = 0; b < Count; b++)
            {
                var parts = new string[Slots];
                for (int s = 0; s < Slots; s++) parts[s] = Format(Binds[b, s]);
                f.StoreLine($"{(Bind)b}={string.Join(",", parts)}");
            }
            f.StoreLine($"~FlyStick={(_flyRight ? "Right" : "Left")}");
            f.StoreLine($"~Throttle={(_throttleRight ? "RT" : "LT")}");
            f.StoreLine("~BrakeOnX=Yes"); // Load has moved it, or the player has put it elsewhere since
            f.StoreLine($"~MouseLook={(_mouseLook ? "On" : "Off")}");
        }
    }
}
