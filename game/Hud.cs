using System;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using Godot;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// HUD and menus. Over the flight instruments (<see cref="FlightHud"/>) it adds the fight: contacts, the seeker's tone, the gun's lead pip, missile warnings with what to do, and stores.
    /// </summary>
    public partial class Hud : HudCanvas
    {
        public GameRoot Root;

        private TextStyle _label, _labelCenter, _big, _small, _count, _title, _buttonText, _buttonCenter, _desc;
        private bool _showHelp = true;
        private float _scale = 1f;
        private Action _pending;

        /// <summary>The menu shows its Settings page instead of the front page (a page of <see cref="Phase.Menu"/>, issue #154).</summary>
        public bool SettingsOpen;

        /// <summary>Settings shows its Keybinds page instead.</summary>
        public bool KeybindsOpen;

        public static readonly Color HudGreen = new Color(0.45f, 1f, 0.55f);
        public static readonly Color Warn = new Color(1f, 0.35f, 0.25f);
        public static readonly Color Amber = new Color(1f, 0.8f, 0.3f);

        private static float Now => Time.GetTicksMsec() / 1000f;

        // Text boxes for the online screens (a Godot LineEdit each, placed where the screen was drawn last frame).
        private LineEdit _nameEdit, _addressEdit;
        private Rect2? _nameRect, _addressRect;

        private LineEdit MakeEdit(string placeholder, int maxLength)
        {
            var e = new LineEdit { PlaceholderText = placeholder, MaxLength = maxLength, Visible = false, CaretBlink = true };
            AddChild(e);
            return e;
        }

        /// <summary>Shows the text boxes the current screen asked for, and reads what was typed.</summary>
        private void TickEdits()
        {
            _nameEdit ??= MakeEdit("Your name", NetConfig.MaxNameLength);
            _addressEdit ??= MakeEdit("Host address, e.g. 192.168.1.20", 64);
            Place(_nameEdit, _nameRect);
            Place(_addressEdit, _addressRect);
            if (_nameEdit.Visible)
            {
                if (_nameEdit.HasFocus()) Root.PlayerName = LobbyPlayer.CleanName(_nameEdit.Text, Root.PlayerName);
                else if (_nameEdit.Text != Root.PlayerName) _nameEdit.Text = Root.PlayerName;
            }
            if (_addressEdit.Visible)
            {
                if (_addressEdit.HasFocus()) Root.JoinAddress = _addressEdit.Text;
                else if (_addressEdit.Text != Root.JoinAddress) _addressEdit.Text = Root.JoinAddress;
            }
            _nameRect = _addressRect = null; // the screens set them again while drawing
        }

        private void Place(LineEdit e, Rect2? r)
        {
            bool show = r.HasValue;
            if (e.Visible != show)
            {
                e.Visible = show;
                if (!show) e.ReleaseFocus();
            }
            if (!show) return;
            e.Position = r.Value.Position;
            e.Size = r.Value.Size;
            e.AddThemeFontSizeOverride("font_size", Px(15));
        }

        /// <summary>Called by <see cref="GameRoot"/> every frame after input is polled.</summary>
        public void Tick()
        {
            if (Root == null) return;
            if (MenuDump) StepMenuDump();
            var act = _pending;
            _pending = null;
            act?.Invoke();

            if (Root.Phase != Phase.Menu) SettingsOpen = false; // a return to the menu lands on the front page
            if (!SettingsOpen) KeybindsOpen = false;
            if (!KeybindsOpen) Keybinds.CancelCapture();
            Keybinds.Tick();

            if (Root.Phase == Phase.Menu && SettingsOpen)
            {
                // Enter does nothing here. Back (Esc, B) or Pause (Start) goes back through _pending, so the Start press that
                // leaves Settings is not also the one that launches a match from the front page.
                // Back while a keyboard slot is being bound only cancels that (Keybinds.Busy); on Keybinds it goes back to Settings.
                bool back = InputReader.ActPressed(Bind.Back) || InputReader.ActPressed(Bind.Pause);
                if (Keybinds.Capturing is { slot: < Keybinds.PadSlot } && back) Keybinds.CancelCapture(); // the controller's B
                else if (back && !Keybinds.Busy)
                    _pending = KeybindsOpen ? () => KeybindsOpen = false : () => SettingsOpen = false;
            }
            else if (Root.Phase == Phase.Menu)
            {
                if (InputReader.ActPressed(Bind.Confirm)) Root.StartMatch();
            }
            else if (Root.Phase == Phase.Join)
            {
                if (InputReader.ActPressed(Bind.Confirm) && _addressEdit != null && _addressEdit.HasFocus()) _pending = () => Root.JoinGame(Root.JoinAddress);
                else if (InputReader.ActPressed(Bind.Back)) _pending = () => Root.LeaveOnline();
            }
            else if (Root.Phase == Phase.Lobby)
            {
                if (InputReader.ActPressed(Bind.Confirm) && Root.Server != null && !(_nameEdit?.HasFocus() ?? false)) _pending = Root.LaunchOnline;
            }
            else if (InputReader.ActPressed(Bind.Help)) _showHelp = !_showHelp;

            TickEdits();
            TickWidgets();
        }

        // ------------------------------------------------------------------ --menu-dump (issue #154)

        /// <summary>--menu-dump: print the buttons on the front page and Settings, check Enter and Escape on Settings, quit.</summary>
        public bool MenuDump;
        private int _dumpFrame;
        private string _dumpFail;

        private string MenuPageName => Root.Phase != Phase.Menu ? Root.Phase.ToString() : KeybindsOpen ? "keybinds" : SettingsOpen ? "settings" : "front";
        private bool MatchStarted => Root.World != null || (Root.Phase != Phase.Menu);

        private static void InjectKey(Key key, bool pressed) =>
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed });

        /// <summary>
        /// One step a frame, before this frame's input is acted on. Each page is drawn a few frames before its buttons are read
        /// (drawing runs after the frame's update), and an injected key reaches <see cref="InputReader"/> on a later frame.
        /// </summary>
        private void StepMenuDump()
        {
            int f = _dumpFrame++;
            if (f == 0) { SettingsOpen = false; ButtonLog = new System.Collections.Generic.List<string>(); }
            else if (f == 6)
            {
                GD.Print($"[menu] front: {string.Join(" | ", ButtonLog)}");
                if (ButtonLog.Count == 0) _dumpFail = "nothing drawn on the front page";
                SettingsOpen = true;
            }
            else if (f == 12)
            {
                GD.Print($"[menu] settings: {string.Join(" | ", ButtonLog)}");
                if (ButtonLog.Count == 0) _dumpFail ??= "nothing drawn on Settings";
                InjectKey(Key.Enter, true);
            }
            else if (f == 15)
            {
                bool seen = InputReader.Held(GameKey.Enter);
                GD.Print($"[menu] enter on settings -> {MenuPageName}{(seen ? "" : " (the injected Enter was not seen)")}");
                if (!seen) _dumpFail ??= "the injected Enter never reached the input";
                if (MenuPageName != "settings") _dumpFail ??= "Enter on Settings left it";
                InjectKey(Key.Enter, false);
            }
            else if (f == 16) InjectKey(Key.Escape, true);
            else if (f == 20)
            {
                bool seen = InputReader.Held(GameKey.Escape);
                GD.Print($"[menu] escape on settings -> {MenuPageName}{(seen ? "" : " (the injected Escape was not seen)")}");
                if (!seen) _dumpFail ??= "the injected Escape never reached the input";
                if (MenuPageName != "front") _dumpFail ??= "Escape on Settings did not go back to the front page";
                InjectKey(Key.Escape, false);
            }
            else if (f == 24)
            {
                if (MatchStarted) _dumpFail ??= "a match started";
                MenuDump = false;
                ButtonLog = null;
                if (_dumpFail != null) { GD.Print($"[menu] FAIL: {_dumpFail}"); Root.GetTree().Quit(1); }
                else { GD.Print("[menu] ok"); Root.GetTree().Quit(); }
            }
        }

        private int Px(float size) => Mathf.RoundToInt(size * _scale);

        private void EnsureStyles()
        {
            _scale = Mathf.Max(1f, H / 1080f);
            _label = new TextStyle { Size = Px(15), Color = HudGreen, Bold = true };
            _labelCenter = _label.Centered();
            _small = new TextStyle { Size = Px(12), Color = HudGreen };
            _big = new TextStyle { Size = Px(30), Color = HudGreen, Bold = true }.Centered();
            _count = new TextStyle { Size = Px(34), Color = HudGreen, Bold = true }.Centered();
            _title = new TextStyle { Size = Px(44), Color = Colors.White, Bold = true }.Centered();
            _buttonText = new TextStyle { Size = Px(15), Color = Colors.White, Wrap = true };
            _buttonCenter = new TextStyle { Size = Px(15), Color = Colors.White }.Centered();
            _desc = new TextStyle { Size = Px(14), Color = Colors.White, Wrap = true };
        }

        protected override void DrawUi()
        {
            if (Root == null) return;
            ButtonLog?.Clear(); // the dump reads the buttons of the last frame drawn
            EnsureStyles();
            switch (Root.Phase)
            {
                case Phase.Menu: DrawMenu(); break;
                case Phase.Join: DrawJoin(); break;
                case Phase.Lobby: DrawLobby(); break;
                case Phase.Debrief: DrawDebrief(); break;
                default:
                    if (Root.World == null) return;
                    if (!Root.MapOpen) DrawFlightHud();
                    if (Root.Phase == Phase.Paused) DrawPause();
                    if (Root.Phase == Phase.Over) DrawOver();
                    break;
            }
            // Which build this is, where players gather (a host on another build is missing from the LAN list); on the menu it
            // is on Settings, not the front page (issue #154).
            if (Root.Phase == Phase.Join || Root.Phase == Phase.Lobby)
                Text(R(W - 320 * _scale, H - 26 * _scale, 310 * _scale, 20 * _scale), $"<color=#888888>{BuildInfo.Label}</color>", _small);
            if (Root.Phase == Phase.Menu || Root.Phase == Phase.Join || Root.Phase == Phase.Lobby)
            {
                // A newer release is out: beside the build label, a click installs it (Updater).
                if (Updater.Line != null)
                {
                    var r = R(W - 470 * _scale, H - 66 * _scale, 460 * _scale, 36 * _scale);
                    string line = $"<color=#ffcc66><b>{Updater.Line}</b></color>";
                    if (Updater.Busy) { Fill(r, new Color(0, 0, 0, 0.5f)); Text(R(r.Position.X, r.Position.Y + 8 * _scale, r.Size.X, 24 * _scale), line, _buttonCenter); }
                    else if (Button(r, line, _buttonCenter)) _pending = Updater.Click;
                }
            }
        }

        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);

        // ------------------------------------------------------------------ menu

        /// <summary>
        /// The front page: only what a player needs to start or join a match (issue #154). Everything else is on Settings.
        /// </summary>
        private void DrawMenu()
        {
            if (SettingsOpen) { DrawSettings(); return; }
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.45f));
            float w = Mathf.Min(860 * _scale, W - 40);
            float x = (W - w) / 2f;
            float y = 40 * _scale;
            Text(R(x, y, w, 60 * _scale), "ALL THE CIRCLES", _title);
            y += 100 * _scale;

            // Left: the pre-game choice. Right: the ways in and out.
            float lx = x, ly = y;
            Text(R(lx, ly, w / 2f, 24 * _scale), "<color=white>Match size</color>", _label);
            ly += 28 * _scale;
            for (int n = 1; n <= 4; n++)
            {
                var r = R(lx + (n - 1) * 80 * _scale, ly, 72 * _scale, 32 * _scale);
                if (Button(r, $"{n}v{n}", _buttonCenter, Root.TeamSize == n)) Root.TeamSize = n;
            }
            ly += 44 * _scale;
            DrawJetChoice(lx, ly, w / 2f - 20 * _scale, Mathf.Min(300 * _scale, H - ly - 100 * _scale));

            float rx = x + w / 2f + 20 * _scale, ry = y, bw = w / 2f - 20 * _scale;
            if (Button(R(rx, ry, bw, 56 * _scale), $"<b>FLY  ({InputReader.Prompt(Bind.Confirm)})</b>", _buttonCenter))
                _pending = Root.StartMatch;
            ry += 68 * _scale;
            if (Button(R(rx, ry, bw, 40 * _scale), "<b>Host online game</b>", _buttonCenter)) _pending = Root.HostGame;
            ry += 48 * _scale;
            if (Button(R(rx, ry, bw, 40 * _scale), "<b>Join online game</b>", _buttonCenter)) _pending = Root.OpenJoin;
            ry += 48 * _scale;
            if (Root.LastReplayFile != null)
            {
                if (Button(R(rx, ry, bw, 40 * _scale), "<b>Debrief last match</b>", _buttonCenter)) _pending = Root.OpenLastDebrief;
                ry += 48 * _scale;
            }
            if (Button(R(rx, ry, bw, 40 * _scale), "Settings", _buttonCenter)) _pending = () => SettingsOpen = true;
            ry += 48 * _scale;
            if (Button(R(rx, ry, bw, 40 * _scale), "Quit", _buttonCenter)) _pending = () => Root.GetTree().Quit();
            ry += 56 * _scale;

            if (!string.IsNullOrEmpty(Root.NetMessage))
            {
                Text(R(rx, ry, bw, 60 * _scale), $"<color=#ffcc66>{Root.NetMessage}</color>", _desc);
                if (Root.NetOfferUpdate && Button(R(rx, ry + 64 * _scale, bw, 32 * _scale), "<b>Get the latest release</b>", _buttonCenter))
                    _pending = Updater.Click;
            }
        }

        /// <summary>Settings: controls, the flight test, the dev menu, the build, and how to play (issue #154).</summary>
        private void DrawSettings()
        {
            if (KeybindsOpen) { DrawKeybinds(); return; }
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.55f));
            float w = Mathf.Min(1100 * _scale, W - 40);
            float x = (W - w) / 2f;
            float y = 30 * _scale;
            Text(R(x, y, w, 60 * _scale), "SETTINGS", _title);
            y += 90 * _scale;

            float lx = x, lw = w / 2f - 20 * _scale;
            Text(R(lx, y, lw, 24 * _scale), "<color=white>How to play</color>", _label);
            Text(R(lx, y + 30 * _scale, lw, 420 * _scale),
                $"<color=white><b>Light fighter</b></color>\n<size={Px(13)}>Everyone flies the same jet. It flies like the flight test: pull for g, " +
                $"roll to point the lift, and keep your speed near the best-turn mark on the speed tape.\n\n" +
                $"Heat-seeking missiles, flares and a 30 mm gun. Pick a loadout: everything you carry is weight the wing has to lift.\n\n" +
                "Missiles chase heat. The burner and your tailpipe are the hottest things in the sky; a cold jet seen from the front is hard to lock. " +
                "A missile is a rocket: it burns for a few seconds, then coasts and slows. Make it turn and it runs out of energy. " +
                $"Flares: hold {InputReader.Prompt(Bind.Flares)} for a stream of them, late, when the missile is about 1.5 s out. They only fool it if they outshine you: throttle back and put it on your beam.\n\n" +
                (InputReader.UsingPad
                    ? $"<color=white>Controls</color>  {Keybinds.FlyStickName}: pitch and roll · {Keybinds.ThrottleName}: power, then burner · {Keybinds.LookStickName.ToLower()}: look · {P(Bind.LimiterOff)}: limiter off (cobra) · {P(Bind.Gun)}: gun · {P(Bind.Missile)}: missile · {P(Bind.Flares)}: flares · {P(Bind.NextTarget)}: next target · {P(Bind.LookAtTarget)}: lock view on it · {P(Bind.Map)}: map · {P(Bind.Pause)}: pause\n"
                    : $"<color=white>Controls</color>  {K(Bind.PitchDown)}/{K(Bind.PitchUp)}: pitch · {K(Bind.RollLeft)}/{K(Bind.RollRight)}: roll · {K(Bind.Burner)}: burner · " +
                      $"{K(Bind.PullToLimit)}: pull to the limit · {K(Bind.LimiterOff)}: limiter off (cobra) · {(Keybinds.MouseLook ? "mouse" : "mouse look off")}: look · {K(Bind.Gun)}: gun · {K(Bind.Missile)}: missile · {K(Bind.Flares)}: flares · {K(Bind.NextTarget)}: next target · {K(Bind.LookAtTarget)}: lock view on it · " +
                      $"{K(Bind.Map)}: map · {K(Bind.Help)}: help · {K(Bind.Pause)}: pause\n") +
                "<color=white>The fight</color>  Missiles see heat: off the burner and on the beam you are hard to hit · a missile that has to turn runs out of energy · guns need lead: put the nose on the pip</size>",
                _desc);

            float rx = x + w / 2f + 20 * _scale, ry = y, bw = w / 2f - 20 * _scale;
            Text(R(rx, ry, 200 * _scale, 24 * _scale), $"<color=white>Mouse look {Root.MouseSensitivity:0.0}</color>", _small);
            Root.MouseSensitivity = Slider("sens", R(rx + 200 * _scale, ry + 4 * _scale, 200 * _scale, 16 * _scale), Root.MouseSensitivity, 0.2f, 3f);
            ry += 34 * _scale;
            if (Button(R(rx, ry, bw, 40 * _scale), Root.InvertStick ? "Pitch: inverted" : "Pitch: pull back = climb", _buttonCenter, Root.InvertStick))
                Root.InvertStick = !Root.InvertStick;
            ry += 48 * _scale;
            float hw = bw / 2f - 4 * _scale;
            if (Button(R(rx, ry, hw, 40 * _scale), ChaseCamera.InvertLookY ? "Look up/down: inverted" : "Look up/down: normal", _buttonCenter, ChaseCamera.InvertLookY))
                ChaseCamera.InvertLookY = !ChaseCamera.InvertLookY;
            if (Button(R(rx + hw + 8 * _scale, ry, hw, 40 * _scale), ChaseCamera.InvertLookX ? "Look left/right: inverted" : "Look left/right: normal", _buttonCenter, ChaseCamera.InvertLookX))
                ChaseCamera.InvertLookX = !ChaseCamera.InvertLookX;
            ry += 48 * _scale;
            if (Button(R(rx, ry, bw, 40 * _scale), "<b>Keybinds</b>", _buttonCenter)) _pending = () => KeybindsOpen = true;
            ry += 56 * _scale;
            if (Button(R(rx, ry, bw, 40 * _scale), "<b>Flight test</b>", _buttonCenter)) _pending = Root.StartFlightTest;
            ry += 48 * _scale;
            if (Button(R(rx, ry, bw, 40 * _scale), Tuning.ChangedCount > 0 ? $"Dev mode (F1) · {Tuning.ChangedCount} changed" : "Dev mode (F1)", _buttonCenter))
                _pending = Root.OpenDev;
            ry += 56 * _scale;
            Text(R(rx, ry, bw, 20 * _scale), $"<color=#888888>Build {BuildInfo.Label}</color>", _small);
            ry += 40 * _scale;
            if (Button(R(rx, ry, 200 * _scale, 40 * _scale), $"Back ({InputReader.Prompt(Bind.Back)})", _buttonCenter))
                _pending = () => SettingsOpen = false;
        }

        private static string K(Bind b) => Keybinds.Label(b);
        private static string P(Bind b) => Keybinds.PadLabel(b);

        /// <summary>
        /// Keybinds: every action, grouped by where it is used, with two keyboard/mouse slots and a controller slot each.
        /// Click a slot, then press the input (Esc cancels, Delete clears it, a capture gives up after a few seconds).
        /// An input moves off whatever else used it on the same screens. Above them: which stick flies, the throttle trigger,
        /// mouse look. Saved at once.
        /// </summary>
        private void DrawKeybinds()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.7f));
            float w = Mathf.Min(1840 * _scale, W - 30);
            float x = (W - w) / 2f;
            float y = 14 * _scale;
            Text(R(x, y, w, 50 * _scale), "KEYBINDS", _title);
            y += 52 * _scale;
            var cap = Keybinds.Capturing;
            bool live = !Keybinds.Busy; // the click or key that ends a capture must not also press a button here
            string help = cap == null
                ? "Click a slot, then press a key, mouse button or controller button. Esc cancels, Delete clears the slot. Saved as you go."
                : $"<color=#ffcc66>Press {(cap.Value.slot == Keybinds.PadSlot ? "a controller button" : "a key or mouse button")} for {Keybinds.Name(cap.Value.bind)} · Esc cancels · gives up in {Keybinds.CaptureLeft:0} s</color>";
            Text(R(x, y, w, 24 * _scale), $"<color=#cccccc>{help}</color>", _desc);
            y += 30 * _scale;

            // The controller's sticks and throttle, and mouse look.
            float tw = (w - 3 * 12 * _scale) / 4f, th = 36 * _scale;
            if (Button(R(x, y, tw, th), $"Flying: <b>{Keybinds.FlyStickName}</b> · look: {Keybinds.LookStickName.ToLower()}", _buttonCenter) && live)
                _pending = () => Keybinds.FlyRightStick = !Keybinds.FlyRightStick;
            if (Button(R(x + (tw + 12 * _scale), y, tw, th), $"Power and burner: <b>{Keybinds.ThrottleName}</b>", _buttonCenter) && live)
                _pending = () => Keybinds.ThrottleRight = !Keybinds.ThrottleRight;
            if (Button(R(x + 2 * (tw + 12 * _scale), y, tw, th), Keybinds.MouseLook ? "Mouse look: <b>on</b>" : "Mouse look: <b>off</b>", _buttonCenter, !Keybinds.MouseLook) && live)
                _pending = () => Keybinds.MouseLook = !Keybinds.MouseLook;
            if (Button(R(x + 3 * (tw + 12 * _scale), y, tw, th), "Reset everything to defaults", _buttonCenter) && live) _pending = Keybinds.ResetAll;
            y += th + 10 * _scale;

            // Three columns of sections, each section kept whole.
            const int cols = 3;
            float gap = 24 * _scale, colW = (w - (cols - 1) * gap) / cols;
            float rowH = 25 * _scale, headH = 30 * _scale;
            float slotW = Mathf.Min(112 * _scale, colW * 0.19f), slotGap = 4 * _scale, nameW = colW - 3 * (slotW + slotGap);
            float total = 0f;
            string last = null;
            for (int i = 0; i < Keybinds.Count; i++)
            {
                string sec = Keybinds.Section((Bind)i);
                if (sec != last) { total += headH; last = sec; }
                total += rowH;
            }
            float perCol = total / cols, top = y, cy = y, cx = x;
            int col = 0;
            last = null;
            for (int i = 0; i < Keybinds.Count; i++)
            {
                var b = (Bind)i;
                string sec = Keybinds.Section(b);
                if (sec != last)
                {
                    float secH = headH;
                    for (int j = i; j < Keybinds.Count && Keybinds.Section((Bind)j) == sec; j++) secH += rowH;
                    // Move on when this column is past its share, or the section would overflow it badly.
                    if (last != null && col < cols - 1 && (cy - top >= perCol || cy - top + secH * 0.5f > perCol))
                    {
                        col++;
                        cx = x + col * (colW + gap);
                        cy = top;
                    }
                    Text(R(cx, cy + 6 * _scale, nameW, headH), $"<color=#88ccff><b>{sec.ToUpper()}</b></color>", _small);
                    if (last == null || cy == top)
                    {
                        Text(R(cx + nameW, cy + 8 * _scale, 2 * (slotW + slotGap), headH), "<color=#888888>keyboard / mouse</color>", _small);
                        Text(R(cx + nameW + 2 * (slotW + slotGap), cy + 8 * _scale, slotW, headH), "<color=#888888>controller</color>", _small);
                    }
                    cy += headH;
                    last = sec;
                }
                Text(R(cx, cy + 3 * _scale, nameW - 6 * _scale, rowH), $"<color=white>{Keybinds.Name(b)}</color>", _small);
                for (int s = 0; s < Keybinds.Slots; s++)
                {
                    bool waiting = cap.HasValue && cap.Value.bind == b && cap.Value.slot == s;
                    string text = waiting ? "<color=#ffcc66>press…</color>" : Keybinds.Label(Keybinds.Get(b, s));
                    if (text == "") text = "<color=#666666>-</color>";
                    var r = R(cx + nameW + s * (slotW + slotGap), cy, slotW, rowH - 3 * _scale);
                    if (Button(r, $"<size={Px(12)}>{text}</size>", _buttonCenter, waiting) && live) { int slot = s; _pending = () => Keybinds.BeginCapture(b, slot); }
                }
                cy += rowH;
            }

            y = H - 54 * _scale;
            if (Keybinds.LastNote != null) Text(R(x, y + 8 * _scale, w - 230 * _scale, 24 * _scale), $"<color=#ffcc66>{Keybinds.LastNote}</color>", _desc);
            if (Button(R(x + w - 200 * _scale, y, 200 * _scale, 40 * _scale), $"Back ({InputReader.Prompt(Bind.Back)})", _buttonCenter) && live)
                _pending = () => KeybindsOpen = false;
        }

        // ------------------------------------------------------------------ online screens

        private void DrawJoin()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.55f));
            float w = Mathf.Min(760 * _scale, W - 40);
            float x = (W - w) / 2f, y = 40 * _scale;
            Text(R(x, y, w, 60 * _scale), "JOIN A GAME", _title);
            y += 80 * _scale;

            Text(R(x, y + 6 * _scale, 140 * _scale, 24 * _scale), "<color=white>Your name</color>", _label);
            _nameRect = R(x + 150 * _scale, y, 300 * _scale, 34 * _scale);
            y += 56 * _scale;

            Text(R(x, y, w, 24 * _scale), "<color=white>Games on your network</color>", _label);
            y += 30 * _scale;
            var games = Root.Finder?.Games;
            if (games == null || games.Count == 0)
            {
                Text(R(x, y, w, 24 * _scale), "<color=#aaaaaa>Looking… (the host picks Host online game on their menu)</color>", _small);
                y += 34 * _scale;
            }
            else
            {
                foreach (var g in games)
                {
                    if (!g.SameBuild)
                    {
                        // Same build only (issue #128): listed so nobody wonders where the host is, but not a button.
                        Fill(R(x, y, w, 40 * _scale), new Color(0.2f, 0.2f, 0.2f, 0.6f));
                        string why = SameBuild.LanReason(g.Build, Root.Finder.Build);
                        Text(R(x, y + 10 * _scale, w, 24 * _scale), $"<color=#aaaaaa><b>{g.HostName}</b></color>   <color=#ffcc66>{why}</color>", _buttonCenter);
                        y += 46 * _scale;
                        if (BuildId.Newer(g.Build, Root.Finder.Build) >= 0 && Button(R(x, y, 300 * _scale, 32 * _scale), "<b>Get the latest release</b>", _buttonCenter))
                            _pending = Updater.Click;
                        if (BuildId.Newer(g.Build, Root.Finder.Build) >= 0) y += 40 * _scale;
                        continue;
                    }
                    string label = $"<b>{g.HostName}</b>   {g.Players} in the lobby · {g.TeamSize}v{g.TeamSize}{(g.InMatch ? " · match on, you'll join the next" : "")}   <color=#aaaaaa>{g.Address}</color>";
                    string addr = g.Address;
                    if (Button(R(x, y, w, 40 * _scale), label, _buttonCenter)) _pending = () => Root.JoinGame(addr);
                    y += 46 * _scale;
                }
            }
            var other = Root.Finder?.OtherVersion(Time.GetTicksMsec() / 1000.0) ?? LanFinder.VersionNotice.None;
            if (other != LanFinder.VersionNotice.None)
            {
                Text(R(x, y, w, 24 * _scale), $"<color=#ffcc66>A game on your network is on {(other == LanFinder.VersionNotice.Newer ? "a newer" : "an older")} version of the game: everyone plays from the same build.</color>", _small);
                y += 22 * _scale;
                // Its own line: the notice above already fills the column. Only copies built after #127 show it.
                if (other == LanFinder.VersionNotice.Newer)
                {
                    Text(R(x, y, w, 24 * _scale), $"<color=#ffcc66>Get it: {UpdateCheck.ReleasesUrl}</color>", _small);
                    y += 22 * _scale;
                }
                y += 12 * _scale;
            }
            y += 16 * _scale;

            Text(R(x, y, w, 24 * _scale), "<color=white>Or type the host's address</color>", _label);
            y += 30 * _scale;
            _addressRect = R(x, y, 420 * _scale, 36 * _scale);
            if (Button(R(x + 430 * _scale, y, 160 * _scale, 36 * _scale), "<b>Connect</b>", _buttonCenter)) _pending = () => Root.JoinGame(Root.JoinAddress);
            y += 46 * _scale;
            Text(R(x, y, w, 60 * _scale),
                $"<color=#aaaaaa><size={Px(12)}>Over the internet type the address the host's lobby shows (their game can open the port on their router, or they forward UDP port {NetConfig.DefaultPort} to their PC by hand). " +
                "A port other than the usual: add it after a colon (1.2.3.4:5000).</size></color>", _desc);
            y += 64 * _scale;
            if (!string.IsNullOrEmpty(Root.NetMessage)) { Text(R(x, y, w, 60 * _scale), $"<color=#ffcc66>{Root.NetMessage}</color>", _desc); y += 64 * _scale; }
            if (Root.NetOfferUpdate && !string.IsNullOrEmpty(Root.NetMessage))
            {
                if (Button(R(x, y, 300 * _scale, 32 * _scale), "<b>Get the latest release</b>", _buttonCenter)) _pending = Updater.Click;
                y += 40 * _scale;
            }
            if (Button(R(x, y, 200 * _scale, 40 * _scale), $"Back ({InputReader.Prompt(Bind.Back)})", _buttonCenter)) _pending = () => Root.LeaveOnline();
        }

        private void DrawLobby()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.55f));
            var server = Root.Server;
            var client = Root.Client;
            float w = Mathf.Min(1100 * _scale, W - 40);
            float x = (W - w) / 2f, y = 30 * _scale;
            Text(R(x, y, w, 60 * _scale), server != null ? "HOSTING" : "ONLINE LOBBY", _title);
            y += 64 * _scale;

            if (client != null && client.State == OnlineClient.Status.Connecting)
            {
                Text(R(x, y, w, 30 * _scale), $"<color=white>Connecting to {Root.JoinAddress}…</color>", _labelCenter);
                if (Button(R(W / 2f - 100 * _scale, y + 50 * _scale, 200 * _scale, 40 * _scale), "Cancel", _buttonCenter)) _pending = () => Root.LeaveOnline();
                return;
            }

            // Players by team, the lobby as the host has it.
            var players = server != null ? server.Players : client.Players;
            int myId = server != null ? 0 : client.MyId;
            int size = server != null ? Root.TeamSize : client.TeamSize;
            float colW = w / 4f;
            for (int t = 0; t < 2; t++)
            {
                float cx = x + t * (colW + 10 * _scale);
                int count = 0;
                Text(R(cx, y, colW, 24 * _scale), t == 0 ? "<color=#7fa8ff><b>BLUE</b></color>" : "<color=#ff7766><b>RED</b></color>", _label);
                float py = y + 30 * _scale;
                foreach (var p in players)
                {
                    if (p.Team != t) continue;
                    count++;
                    string me = p.Id == myId ? " <color=#66ff88>(you)</color>" : "";
                    string host = p.Id == 0 ? " <color=#aaaaaa>host</color>" : "";
                    Text(R(cx, py, colW, 40 * _scale), $"<color=white>{p.Name}</color>{me}{host}\n<color=#aaaaaa><size={Px(11)}>{AircraftDefs.Get(p.Jet).Name}</size></color>", _small);
                    py += 40 * _scale;
                }
                int bots = Math.Max(0, Math.Max(size, MaxTeam(players)) - count);
                if (bots > 0) Text(R(cx, py, colW, 20 * _scale), $"<color=#aaaaaa>+ {bots} bot{(bots > 1 ? "s" : "")}</color>", _small);
            }
            // Your jet under the teams (four a side at most), with the pylons you pick on the right.
            float jy = y + 30 * _scale + 5 * 40 * _scale + 10 * _scale;
            DrawJetChoice(x, jy, w / 2f - 20 * _scale, Mathf.Min(300 * _scale, H - jy - 110 * _scale));

            // Your choices.
            float rx = x + w / 2f + 20, ry = y;
            Text(R(rx, ry + 6 * _scale, 120 * _scale, 24 * _scale), "<color=white>Your name</color>", _label);
            _nameRect = R(rx + 120 * _scale, ry, 260 * _scale, 34 * _scale);
            ry += 46 * _scale;
            Text(R(rx, ry + 6 * _scale, 120 * _scale, 24 * _scale), "<color=white>Team</color>", _label);
            int myTeam = server != null ? server.HostPlayer.Team : (client.Me?.Team ?? 0);
            for (int t = 0; t < 2; t++)
            {
                int team = t;
                if (Button(R(rx + (120 + t * 110) * _scale, ry, 100 * _scale, 32 * _scale), t == 0 ? "Blue" : "Red", _buttonCenter, myTeam == t))
                {
                    if (server != null) server.SetTeam(server.HostPlayer, team);
                    else client.WantTeam = team;
                }
            }
            ry += 44 * _scale;

            if (server != null)
            {
                Text(R(rx, ry, w / 2f, 24 * _scale), "<color=white>Match size</color> <color=#aaaaaa>(bots fill empty seats)</color>", _label);
                ry += 28 * _scale;
                for (int n = 1; n <= 4; n++)
                    if (Button(R(rx + (n - 1) * 80 * _scale, ry, 72 * _scale, 32 * _scale), $"{n}v{n}", _buttonCenter, Root.TeamSize == n)) Root.TeamSize = n;
                ry += 48 * _scale;
                if (Button(R(rx, ry, 300 * _scale, 50 * _scale), $"<b>LAUNCH  ({InputReader.Prompt(Bind.Confirm)})</b>", _buttonCenter)) _pending = Root.LaunchOnline;
                if (Button(R(rx + 310 * _scale, ry, 190 * _scale, 50 * _scale), "Stop hosting", _buttonCenter)) _pending = () => Root.LeaveOnline();
                ry += 64 * _scale;
                string addrs = Root.HostAddresses.Count > 0 ? string.Join("   ", Root.HostAddresses) : "unknown";
                Text(R(rx, ry, w / 2f, 44 * _scale),
                    $"<color=white>Friends on your network</color> pick Join online game and see you in the list (or type <b>{addrs}</b>).", _desc);
                ry += 48 * _scale;
                DrawInternetLine(rx, ry, w / 2f);
            }
            else
            {
                string status = client.HostInMatch ? "A match is on. You'll be in the next one." : $"Waiting for {client.HostName} to launch.";
                Text(R(rx, ry, w / 2f, 24 * _scale), $"<color=white>{status}</color>", _label);
                ry += 36 * _scale;
                if (Button(R(rx, ry, 200 * _scale, 44 * _scale), "Leave", _buttonCenter)) _pending = () => Root.LeaveOnline();
            }

            float ny = H - 30 * _scale - Root.NetNotes.Count * 20 * _scale;
            // A friend was refused for being on a newer build: the host is the one behind (issue #128).
            if (server?.NewerBuildSeen != null && Button(R(x, ny - 40 * _scale, 560 * _scale, 32 * _scale),
                    $"<b>A friend is on a newer build ({server.NewerBuildSeen}): get the latest release</b>", _buttonCenter))
                _pending = Updater.Click;
            foreach (var n in Root.NetNotes)
            {
                Text(R(x, ny, w, 20 * _scale), $"<color=#cccccc>{n}</color>", _small);
                ny += 20 * _scale;
            }
        }

        /// <summary>
        /// The host lobby's internet part: first the question whether to open the port by UPnP, then what the router said
        /// (docs/network.md, "Opening the port by itself").
        /// </summary>
        private void DrawInternetLine(float rx, float ry, float w)
        {
            int port = Root.Port;
            if (Root.PortMapAsk)
            {
                Text(R(rx, ry, w, 66 * _scale),
                    $"<color=white>Over the internet:</color> open UDP port {port} on your router automatically? The game asks the router (UPnP) " +
                    "to let friends reach this PC on that one port, only while you host, and closes it when you stop.", _desc);
                ry += 70 * _scale;
                if (Button(R(rx, ry, 150 * _scale, 36 * _scale), "<b>Open it</b>", _buttonCenter)) _pending = () => Root.OpenPort(false);
                if (Button(R(rx + 160 * _scale, ry, 150 * _scale, 36 * _scale), "Always open it", _buttonCenter)) _pending = () => Root.OpenPort(true);
                if (Button(R(rx + 320 * _scale, ry, 150 * _scale, 36 * _scale), "No thanks", _buttonCenter)) _pending = Root.DeclinePort;
                return;
            }
            var pm = Root.PortMapStatus;
            if (pm == null)
            {
                Text(R(rx, ry, w, 44 * _scale),
                    $"<color=white>Over the internet</color> forward UDP port {port} on your router to this PC, and give friends your public address.", _desc);
                if (Button(R(rx, ry + 48 * _scale, 240 * _scale, 32 * _scale), "Open the port automatically", _buttonCenter)) _pending = () => Root.OpenPort(false);
                return;
            }
            bool good = pm.State == PortMapSession.State.Opened;
            bool open = good || pm.State == PortMapSession.State.OpenedNoAddress || pm.State == PortMapSession.State.DoubleNat || pm.State == PortMapSession.State.SharedAddress;
            string colour = good ? "#66ff88" : pm.State == PortMapSession.State.Working ? "#cccccc" : "#ffcc66";
            Text(R(rx, ry, w, 66 * _scale),
                $"<color=white>Over the internet:</color> <color={colour}>{PortMapSession.Text(pm.State, pm.Address, pm.Port)}</color>", _desc);
            if (open)
            {
                if (Button(R(rx, ry + 70 * _scale, 150 * _scale, 32 * _scale), "Close the port", _buttonCenter)) _pending = Root.ClosePort;
            }
            else if (pm.State != PortMapSession.State.Working && Button(R(rx, ry + 70 * _scale, 150 * _scale, 32 * _scale), "Try again", _buttonCenter))
                _pending = () => Root.OpenPort(false);
        }

        private static int MaxTeam(System.Collections.Generic.List<LobbyPlayer> players)
        {
            int a = 0, b = 0;
            foreach (var p in players) if (p.Team == 0) a++; else b++;
            return Math.Max(a, b);
        }

        private void DrawPause()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.5f));
            float cx = W / 2f, cy = H / 2f;
            Text(R(cx - 200, cy - 120 * _scale, 400, 50 * _scale), Root.Online ? "MENU" : "PAUSED", _big);
            if (Root.Online) Text(R(cx - 300 * _scale, cy - 76 * _scale, 600 * _scale, 30 * _scale), "<color=#cccccc>The match goes on: your jet flies its map order.</color>", _labelCenter);
            if (Button(R(cx - 150 * _scale, cy - 40 * _scale, 300 * _scale, 44 * _scale), $"Resume ({InputReader.Prompt(Bind.Pause)})", _buttonCenter)) _pending = Root.Resume;
            if (!Root.IsClient && Button(R(cx - 150 * _scale, cy + 14 * _scale, 300 * _scale, 44 * _scale), "Restart", _buttonCenter)) _pending = Root.Restart;
            string quit = Root.Server != null ? "End match, back to lobby" : Root.IsClient ? "Leave the game" : "Quit to menu";
            if (Button(R(cx - 150 * _scale, cy + 68 * _scale, 300 * _scale, 44 * _scale), quit, _buttonCenter)) _pending = Root.ReturnToMenu;
            if (Button(R(cx - 150 * _scale, cy + 122 * _scale, 300 * _scale, 44 * _scale), "Dev mode (F1)", _buttonCenter)) _pending = Root.OpenDev;
        }

        private void DrawOver()
        {
            var w = Root.World;
            Fill(R(0, H * 0.3f, W, 170 * _scale), new Color(0, 0, 0, 0.6f));
            string result = w.Winner < 0 ? "DRAW" : w.Winner == Root.Player.Team ? "<color=#66ff88>VICTORY</color>" : "<color=#ff6655>DEFEAT</color>";
            Text(R(0, H * 0.3f + 10, W, 60 * _scale), result, _title);
            Text(R(0, H * 0.3f + 80 * _scale, W, 30 * _scale),
                $"<color=white>{(w.Winner < 0 ? "Draw" : World.TeamName(w.Winner) + " team wins")} · {w.Time:0}s · your kills: {Root.Player.Kills}{(Root.EnemyPlan != null ? $" · they flew {Root.EnemyPlan.Name}" : "")}</color>", _labelCenter);
            string next = (Root.IsClient ? $"Waiting for {Root.Client.HostName} to start the next match · {InputReader.Prompt(Bind.ToMenu)}: leave the game"
                : $"{InputReader.Prompt(Bind.Restart)}: fly again · {InputReader.Prompt(Bind.ToMenu)}: {(Root.Server != null ? "lobby" : "menu")}") +
                  (Root.CanDebriefMatch ? $" · {InputReader.Prompt(Bind.OpenDebrief)}: debrief" : "");
            Text(R(0, H * 0.3f + 115 * _scale, W, 30 * _scale), $"<color=#cccccc>{next}</color>", _labelCenter);
            if (!Root.CanDebriefMatch) return;
            // On a client the button shows the download of the host's replay (issue #139); the host's debrief opens for
            // everyone once they have it, and the host drives it.
            if (Button(R(W / 2f - 180 * _scale, H * 0.3f + 180 * _scale, 360 * _scale, 40 * _scale), Root.DebriefButtonLabel, _buttonCenter))
                _pending = Root.OpenMatchDebrief;
            var d = Root.DebriefDownload;
            string note = d != null && d.State == ReplayDownload.Status.Failed ? $"<color=#ffcc66>Couldn't get the replay: {d.Error}</color>"
                : Root.IsClient ? $"<color=#cccccc>When {Root.Client.HostName} opens the debrief it opens here too, and {Root.Client.HostName} drives it.</color>"
                : Root.DebriefIsShared ? "<color=#cccccc>Everyone in the game watches the debrief with you: you drive it.</color>" : null;
            if (note != null) Text(R(0, H * 0.3f + 226 * _scale, W, 30 * _scale), note, _labelCenter);
        }

        // ------------------------------------------------------------------ flight HUD

        private void DrawFlightHud()
        {
            var w = Root.World;
            var me = Root.Player;

            DrawTeamStatus(w);
            DrawFeed();
            if (Root.Client != null && Root.Client.State == OnlineClient.Status.Reconnecting)
                Text(R(0, H * 0.3f, W, 40 * _scale), $"<color=#ffcc66>Lost the host, reconnecting… {Root.Client.ReconnectSecondsLeft:0} s</color>", _labelCenter);
            if (Root.Net != null)
                Text(R(0, H - 26 * _scale, W, 22 * _scale), // bottom edge: the top is the score and the feed
                    $"{GameRoot.NetPlaytest.Label} · round trip {Root.Net.RoundTrip * 1000f:0} ms", _small.With(Amber).Centered());

            if (!me.Alive)
            {
                var st = Root.SpectateTarget;
                Text(R(0, H - 90 * _scale, W, 30 * _scale), $"<color=#ff8866>Shot down: {me.DeathCause}</color>", _labelCenter);
                Text(R(0, H - 60 * _scale, W, 30 * _scale),
                    $"<color=white>Spectating {(st != null ? $"{World.TeamName(st.Team)} {st.Name}" : "-")} · {InputReader.Prompt(Bind.NextJet)}: next · {InputReader.Prompt(Bind.Map)}: map · {InputReader.Prompt(Bind.TimeWarp)}: speed ×{(Root.TimeScale > 1 ? 1 : 4)}</color>", _labelCenter);
                DrawContactsFor(st ?? me);
                return;
            }

            Vector3 mePos = Root.InterpPosition(me);
            Quaternion meRot = Root.InterpRotation(me);

            Vector3 nose = mePos + meRot * Vector3.Forward * 3000f;
            bool noseOn = Project(nose, out var nosePt);
            if (noseOn && w.Time < Root.HitMarkerUntil) Circle(nosePt, 20 * _scale, Colors.White, 3);

            DrawContactsFor(me);
            DrawDesignationArrow(w, me, mePos);
            DrawLockRing(w, me, noseOn ? nosePt : new Vector2(W, H) / 2f);
            DrawGunPipper(w, me, mePos);
            DrawStores(me);
            DrawTsd(w, me);
            DrawWarnings(w, me);
            if (w.Time < Root.ToastUntil) Text(R(0, H * 0.62f, W, 40 * _scale), Root.Toast, _big.With(Root.ToastColor));
            if (_showHelp) DrawHelp(me);
        }

        private void DrawContactsFor(Aircraft viewer)
        {
            var w = Root.World;
            var cam = Root.Cam;
            int designated = viewer == Root.Player ? Root.DesignatedId : -1;
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == viewer) continue;
                bool friendly = a.Team == viewer.Team;
                bool known = friendly || viewer.KnownContacts.Contains(a.Id);
                if (!known) continue;
                Vector3 p = Root.InterpPosition(a);
                float dist = p.DistanceTo(Root.InterpPosition(viewer));
                bool locked = viewer.LockTargetId == a.Id;
                bool onScreen = Project(p, out var sp);
                Color col = Visuals.TeamColor(a.Team);

                if (a.Id == designated)
                {
                    if (onScreen) DrawDesignatorBox(a, sp, dist);
                    continue; // off screen, the arrow round the nose points to it (DrawDesignationArrow)
                }
                if (onScreen)
                {
                    // An enemy reads only range and airspeed: kept simple to read at a glance (owner's ask, 2026-12-12).
                    string tag = friendly ? a.Name : $"{Conv.Nm(dist)}  {a.Speed * Conv.Knots:0} kt";
                    float s = 14 * _scale;
                    if (friendly) Diamond(sp, 7 * _scale, col);
                    else
                    {
                        if (dist < 600f) s = Mathf.Max(s, 30f * _scale); // close in, frame the jet itself
                        Box(R(sp.X - s, sp.Y - s, s * 2, s * 2), col, 1);
                    }
                    Text(R(sp.X + 18 * _scale, sp.Y - 8 * _scale, 260 * _scale, 20 * _scale), locked ? $"<b>{tag}</b>" : tag, _small.With(col));
                }
                else if (!friendly)
                {
                    // Edge arrow toward off-screen enemies.
                    Vector3 local = cam.GlobalTransform.AffineInverse() * p;
                    Vector2 dir = new Vector2(local.X, -local.Y).Normalized();
                    var center = new Vector2(W / 2f, H / 2f);
                    float r = Mathf.Min(W, H) * 0.42f;
                    var ep = center + dir * r;
                    Diamond(ep, (locked ? 9 : 6) * _scale, col);
                    Text(R(ep.X - 60 * _scale, ep.Y + 8 * _scale, 120 * _scale, 20 * _scale), Conv.Nm(dist), _small.With(col).Centered());
                }
            }
        }

        /// <summary>
        /// The target designator box on the designated enemy: Mach on the left, altitude on top, range on the right
        /// (owner's layout, 2026-12-13). Brighter and heavier than the other contacts' boxes, so it is the one you track.
        /// </summary>
        private void DrawDesignatorBox(Aircraft a, Vector2 sp, float dist)
        {
            float s = (dist < 600f ? 32f : 20f) * _scale;
            var box = R(sp.X - s, sp.Y - s, s * 2, s * 2);
            Box(box.Grow(1), new Color(0, 0, 0, 0.5f), 4); // a dark rim keeps it readable against bright sky
            Box(box, Designator, 2);
            float mach = a.Speed / Atmosphere.SpeedOfSound(a.Position.Y);
            var st = _label.With(Designator);
            Text(R(sp.X - s - 108 * _scale, sp.Y - 12 * _scale, 100 * _scale, 24 * _scale), $"M {mach:0.00}", st with { Center = false });
            Text(R(sp.X - 100 * _scale, sp.Y - s - 28 * _scale, 200 * _scale, 24 * _scale), Conv.Ft(a.Position.Y), st.Centered());
            Text(R(sp.X + s + 8 * _scale, sp.Y - 12 * _scale, 120 * _scale, 24 * _scale), Conv.Nm(dist), st);
        }

        /// <summary>The designation's colour: white, apart from the team colours and the seeker's amber.</summary>
        public static readonly Color Designator = new Color(1f, 1f, 1f, 0.95f);

        /// <summary>
        /// An arrow on a ring round the middle of the screen pointing to the designated enemy, with how far off the nose
        /// it is, whenever it is off screen or more than <see cref="ArrowFromDeg"/> off the nose. The way to turn to find it.
        /// </summary>
        private void DrawDesignationArrow(World w, Aircraft me, Vector3 mePos)
        {
            if (Root.DesignatedPoint() is not { } p) return;
            float off = Mathf.RadToDeg(SimMath.Angle(me.Forward, p.S() - me.Position));
            bool onScreen = Project(p, out _);
            var c = new Vector2(W / 2f, H / 2f);
            float r = 190 * _scale, size = 16 * _scale;
            string lost = Root.DesignationLost ? " · LOST" : "";
            if (Root.Padlock && onScreen)
            {
                // The view is on it, so an arrow from the middle means nothing: say how far the nose has to come round.
                Text(R(c.X - 180 * _scale, c.Y + r, 360 * _scale, 22 * _scale), $"VIEW LOCKED · {off:0}° OFF THE NOSE{lost}", _small.With(Designator).Centered());
                return;
            }
            if (onScreen && off < ArrowFromDeg && !Root.DesignationLost) return;
            Vector3 local = Root.Cam.GlobalTransform.AffineInverse() * p;
            var dir = new Vector2(local.X, -local.Y);
            dir = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector2.Down; // dead astern: point down, "pull"
            var n = new Vector2(-dir.Y, dir.X);
            var tip = c + dir * (r + size);
            var bas = c + dir * r;
            DrawColoredPolygon(new[] { tip, bas + n * size * 0.7f, bas - n * size * 0.7f }, Designator);
            DrawLine(c + dir * (r - 28 * _scale), bas, new Color(Designator, 0.6f), 2f, true);
            var label = c + dir * (r + size + 22 * _scale);
            Text(R(label.X - 60 * _scale, label.Y - 11 * _scale, 120 * _scale, 22 * _scale),
                $"{off:0}°  {Conv.Nm(p.DistanceTo(mePos))}{lost}", _small.With(Designator).Centered());
        }

        private const float ArrowFromDeg = 30f;

        /// <summary>
        /// The seeker's tone: a box that closes on the jet it hears, solid once locked. Under it: SHOOT, how far it is
        /// from a good shot, or what's stopping it.
        /// </summary>
        private void DrawLockRing(World w, Aircraft me, Vector2 nosePt)
        {
            bool denied = w.Time < Root.DeniedUntil;
            string block = w.ShotBlocker(me);
            var t = w.Get(me.LockTargetId);
            if (t == null || !t.Alive || !Project(Root.InterpPosition(t), out var p))
            {
                // Nothing to draw the box on, but a refused shot still needs its reason.
                if (denied && block != null) Text(R(nosePt.X - 200 * _scale, nosePt.Y + 30 * _scale, 400 * _scale, 36 * _scale), block, _big.With(Warn));
                return;
            }
            bool full = me.LockProgress >= 1f;
            float r = Mathf.Lerp(60f, 18f, Mathf.Min(me.LockProgress, 1f)) * _scale;
            Color c = full ? (me.LockInRange ? Warn : Amber) : Amber;
            var box = R(p.X - r, p.Y - r, r * 2, r * 2);
            if (full) Box(box, c, 3);
            else
            {
                float k = r * 0.35f;
                foreach (var corner in new[] { box.Position, new Vector2(box.End.X, box.Position.Y), box.End, new Vector2(box.Position.X, box.End.Y) })
                {
                    var toward = (p - corner).Sign();
                    DrawLine(corner, corner + new Vector2(toward.X * k, 0), c, 2f, true);
                    DrawLine(corner, corner + new Vector2(0, toward.Y * k), c, 2f, true);
                }
            }
            string text = block != null ? block : !full ? "GROWL" : me.LockInRange ? "SHOOT" : "TONE · OUT OF RANGE";
            Color tc = block == null && full && me.LockInRange ? Warn : c;
            Text(R(p.X - 200 * _scale, p.Y + r + 6, 400 * _scale, 36 * _scale), text, denied ? _big.With(Warn) : _labelCenter.With(tc));
            DrawShotThreat(me, t, new Vector2(p.X, p.Y + r + 40 * _scale));
        }

        /// <summary>
        /// The threat a shot fired now would carry: the target's own burner threat (red) and what we have built (amber, green
        /// past the line), with a white mark at the good-shot line.
        /// </summary>
        private void DrawShotThreat(Aircraft me, Aircraft t, Vector2 at)
        {
            var th = WeaponDefs.Threat;
            float full = th.MaxBuilt + th.MaxBase, bw = 120 * _scale, bh = 7 * _scale;
            var bar = R(at.X - bw / 2f, at.Y, bw, bh);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            float baseT = Mathf.Min(t.BaseThreat, me.LockThreat), built = me.LockThreat - baseT;
            float x = bar.Position.X;
            Fill(R(x, bar.Position.Y, bw * Mathf.Clamp(baseT / full, 0f, 1f), bh), Warn);
            x += bw * Mathf.Clamp(baseT / full, 0f, 1f);
            Fill(R(x, bar.Position.Y, bw * Mathf.Clamp(built / full, 0f, 1f - (x - bar.Position.X) / bw), bh), me.LockProgress >= 1f ? HudGreen : Amber);
            Fill(R(bar.Position.X + bw * th.ShotLine / full - 1, bar.Position.Y - 3, 2, bh + 6), Colors.White);
            string note = t.BaseThreat >= 1f ? $"THREAT {me.LockThreat:0} · BURNER +{t.BaseThreat:0}" : $"THREAT {me.LockThreat:0}";
            Text(R(at.X - 200 * _scale, at.Y + bh + 2, 400 * _scale, 20 * _scale), note, _small.With(t.BaseThreat >= 1f ? Warn : Amber).Centered());
        }

        /// <summary>
        /// Lead pip on the nearest enemy in gun range: where the nose has to point for rounds fired now to meet it.
        /// It allows for drag, drop and the target's turn.
        /// </summary>
        private void DrawGunPipper(World w, Aircraft me, Vector3 mePos)
        {
            Aircraft t = null;
            float best = 1800f;
            foreach (var id in me.KnownContacts)
            {
                var a = w.Get(id);
                if (a == null || !a.Alive) continue;
                float d = SVec3.Distance(me.Position, a.Position);
                if (d > best || SimMath.Angle(me.Forward, a.Position - me.Position) > Mathf.DegToRad(40f)) continue;
                best = d;
                t = a;
            }
            if (t == null) return;
            var aim = Gunnery.Aim(me, t, out _);
            if (Project(mePos + aim.G() * 3000f, out var pp))
            {
                bool on = SimMath.Angle(me.Forward, aim) < Mathf.DegToRad(0.6f) && best < 1200f;
                Color c = me.GunOverheated || me.Rounds == 0 ? Colors.Gray : on ? HudGreen : Amber;
                Circle(pp, 10 * _scale, c, 2);
                Fill(R(pp.X - 1, pp.Y - 1, 3, 3), c);
                Text(R(pp.X + 14 * _scale, pp.Y - 8 * _scale, 80 * _scale, 18 * _scale), Conv.Nm(best), _small.With(c));
            }
        }

        /// <summary>Bottom left: weapons, flares, hull.</summary>
        private void DrawStores(Aircraft me)
        {
            float bw = 330 * _scale, x = 20 * _scale, y = H - 128 * _scale, col = bw / 3f;
            Fill(R(x, y, bw, 108 * _scale), new Color(0, 0, 0, 0.35f));

            void Count(int i, int n, string label, Color c)
            {
                Text(R(x + i * col, y + 4 * _scale, col, 42 * _scale), n.ToString(), _count.With(c));
                Text(R(x + i * col, y + 46 * _scale, col, 18 * _scale), label, _small.With(c).Centered());
            }
            Count(0, me.Missiles, "MISSILES", me.Missiles <= 0 ? Warn : HudGreen);
            Count(1, me.Flares, "FLARES", me.Flares <= 0 ? Warn : me.Flares <= 20 ? Amber : HudGreen);
            Color gun = me.GunOverheated || me.Rounds == 0 ? Warn : me.GunHeat > 0.7f ? Amber : HudGreen;
            string gunText = me.Rounds == 0 ? "EMPTY" : me.GunOverheated ? "HOT" : me.Rounds > 0 ? $"GUN {me.Rounds}" : "GUN";
            Text(R(x + 2 * col, y + 4 * _scale, col, 42 * _scale), gunText, _labelCenter.With(gun));
            Bar(R(x + 2 * col + 12 * _scale, y + 48 * _scale, col - 24 * _scale, 10 * _scale), me.GunHeat, gun);

            Text(R(x + 10 * _scale, y + 74 * _scale, 60 * _scale, 20 * _scale), "HULL", _label);
            float hull = me.Health / me.Def.Health;
            Bar(R(x + 70 * _scale, y + 80 * _scale, bw - 84 * _scale, 10 * _scale), hull, hull < 0.35f ? Warn : HudGreen);
        }

        /// <summary>What to do about the incoming missile right now: everything that takes threat off, the burner feeds it.</summary>
        private string MissileCue(Aircraft me, out bool good)
        {
            good = false;
            if (me.Engine == EngineState.Burner) return "BURNER OFF: IT FEEDS THE MISSILE";
            if (me.Flares <= 0) return "NO FLARES: BREAK HARD";
            string key = InputReader.Prompt(Bind.Flares);
            if (me.ThreatTime > WeaponDefs.Threat.FlareFar * 0.5f) return $"BREAK HARD · FLARES ({key}) HIT HARDER LATE";
            good = true;
            return $"FLARES ({key}) · KEEP PULLING";
        }

        /// <summary>What the bar of each missile on us last showed, and the chunks breaking off it (for the white blocks).</summary>
        private sealed class MissileBarState
        {
            public float Last = -1f, Pending, Seen;
            public readonly System.Collections.Generic.List<(float From, float To, float Born)> Chunks = new();
        }
        private readonly System.Collections.Generic.Dictionary<int, MissileBarState> _missileBars = new();

        /// <summary>
        /// One missile's threat bar: the fill is its threat now, each chunk taken off breaks away white with its size and
        /// fades, the burner's feed shows as a red edge, and a marker runs from launch to impact with the seconds left.
        /// </summary>
        private void DrawMissileThreat(Missile m, Aircraft me, Rect2 bar)
        {
            var th = WeaponDefs.Threat;
            float full = th.MaxBuilt + th.MaxBase, now = Now;
            if (!_missileBars.TryGetValue(m.Id, out var st)) _missileBars[m.Id] = st = new MissileBarState();
            st.Seen = now;
            float cur = Mathf.Max(m.Threat, 0f);
            if (st.Last >= 0f && cur < st.Last) st.Pending += st.Last - cur;
            // A sudden drop (a flare pair) breaks off at once; a turn's steady drain breaks off every 5 points.
            if (st.Pending >= 5f || (st.Last - cur >= 0.75f && st.Pending > 0f))
            {
                st.Chunks.Add((cur, cur + st.Pending, now));
                st.Pending = 0f;
            }
            st.Last = cur;
            st.Chunks.RemoveAll(c => now - c.Born > 1.2f);

            float X(float v) => bar.Position.X + bar.Size.X * Mathf.Clamp(v / full, 0f, 1f);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(R(bar.Position.X, bar.Position.Y, X(cur) - bar.Position.X, bar.Size.Y), Warn);
            if (me.BaseThreat >= 1f)
            {
                float feed = th.BurnerFeed * me.BaseThreat / Mathf.Max(th.MaxBase, 1f); // a second's worth
                Fill(R(X(cur), bar.Position.Y - 2, X(cur + feed) - X(cur), bar.Size.Y + 4), new Color(1f, 0.2f, 0.1f, 0.6f + 0.4f * Mathf.Sin(now * 12f)));
            }
            foreach (var c in st.Chunks)
            {
                float age = (now - c.Born) / 1.2f, a = 1f - age;
                var r = R(X(c.From), bar.Position.Y - 4 * age * _scale, Mathf.Max(X(c.To) - X(c.From), 2f), bar.Size.Y);
                Fill(r, new Color(1, 1, 1, 0.9f * a));
                Text(R(r.Position.X, r.Position.Y - 16 * _scale, Mathf.Max(r.Size.X, 30 * _scale), 14 * _scale), $"-{c.To - c.From:0}", _small.With(new Color(1, 1, 1, a)));
            }
            // The clock: from launch at the left to impact at the right.
            float tti = m.TimeToImpact(me);
            if (tti < 99f)
            {
                float k = Mathf.Clamp(m.Age / Mathf.Max(m.Age + tti, 0.01f), 0f, 1f);
                float mx = bar.Position.X + bar.Size.X * k;
                Fill(R(mx - 1.5f, bar.Position.Y - 5 * _scale, 3, bar.Size.Y + 10 * _scale), Colors.White);
                Text(R(mx - 20 * _scale, bar.End.Y + 4 * _scale, 40 * _scale, 16 * _scale), $"{Mathf.CeilToInt(tti)}", _small.With(Colors.White).Centered());
            }
        }

        private void DrawWarnings(World w, Aircraft me)
        {
            float merge = Root.NearestKnownRange();
            if (merge <= SimConfig.MergeRange)
                Text(R(0, FlightHud.TapeBottom * _scale, W, 26 * _scale), $"MERGE {Conv.Nm(merge)}", _labelCenter.With(Amber));

            bool flash = Mathf.PosMod(Now, 0.5f) < 0.3f;
            if (_missileBars.Count > 0)
            {
                var gone = new System.Collections.Generic.List<int>();
                foreach (var kv in _missileBars) if (Now - kv.Value.Seen > 2f) gone.Add(kv.Key);
                foreach (int id in gone) _missileBars.Remove(id);
            }
            float cy = (FlightHud.TapeBottom + 34f) * _scale; // under the heading tape and the merge line
            if (me.Threat != null)
            {
                float t = me.ThreatTime;
                if (flash)
                    Text(R(0, cy, W, 40 * _scale), $"MISSILE {ClockHour(me, me.ThreatDirection)} O'CLOCK{(t < 99f ? $"  {t:0.0}s" : "")}", _big.With(Warn));
                Chevron(me.ThreatDirection, Warn, 26 * _scale);
                // One threat bar per missile homing on us, most urgent on top: get it to zero before the marker reaches the end.
                const int maxBars = 4;
                float barY = cy + 62 * _scale;
                for (int i = 0; i < Mathf.Min(me.Threats.Count, maxBars); i++)
                {
                    var m = me.Threats[i];
                    if (Project(m.Position.G(), out var mp)) Diamond(mp, 9 * _scale, Warn);
                    var bar = R((W - 360 * _scale) / 2f, barY, 360 * _scale, 12 * _scale);
                    DrawMissileThreat(m, me, bar);
                    var from = SimMath.SafeNormalize(m.Position - me.Position, SimMath.Forward);
                    Text(R(bar.Position.X - 70 * _scale, barY - 4 * _scale, 64 * _scale, 20 * _scale), $"{ClockHour(me, from)} o'clock", _small.With(Warn));
                    Text(R(bar.End.X + 8 * _scale, barY - 4 * _scale, 70 * _scale, 20 * _scale), $"{Mathf.Max(m.Threat, 0f):0}", _small.With(Warn));
                    barY += 46 * _scale;
                }
                if (me.Threats.Count > maxBars)
                {
                    Text(R(0, barY - 4 * _scale, W, 20 * _scale), $"+{me.Threats.Count - maxBars} more", _labelCenter.With(Warn));
                    barY += 20 * _scale;
                }
                string cue = MissileCue(me, out bool good);
                Text(R(0, barY, W, 40 * _scale), cue, _big.With(good ? HudGreen : Amber));
                cy = barY + 44 * _scale;
            }
            if (me.Fuel <= 0f)
            {
                Text(R(0, cy, W, 40 * _scale), "FLAMEOUT: GLIDE", _big.With(Warn));
                cy += 44 * _scale;
            }
            else if (me.FuelFraction < SimConfig.BingoFraction)
            {
                if (flash) Text(R(0, cy, W, 40 * _scale), "BINGO FUEL", _big.With(Amber));
                cy += 44 * _scale;
            }
            float vy = me.Velocity.Y;
            if (me.Clearance < 300f && vy < 0 || (vy < -1f && me.Clearance / -vy < 6f))
            {
                Text(R(0, cy, W, 40 * _scale), "PULL UP", _big.With(Warn));
                cy += 44 * _scale;
            }
            if (me.Speed < 85f)
            {
                Text(R(0, cy, W, 40 * _scale), "LOW SPEED: nose down, power up", _big.With(Amber));
                cy += 44 * _scale;
            }
            if (me.OutOfBoundsTime > 0)
            {
                Text(R(0, cy, W, 40 * _scale), $"SAM: GET INSIDE THE RING  {SimConfig.OutOfBoundsKillTime - me.OutOfBoundsTime:0}s", _big.With(Warn));
                return;
            }
            // The SAM ring (#113): one quiet line, only when it is close in time or distance.
            float toStart = SimConfig.RingStart - w.Time;
            float gap = SimConfig.ArenaRadiusAt(w.Time) - Mathf.Sqrt(me.Position.X * me.Position.X + me.Position.Z * me.Position.Z);
            if (SimConfig.RingStart < w.TimeLimit && toStart > 0f && toStart < 30f)
                Text(R(0, cy, W, 26 * _scale), $"SAM ring closes in {toStart:0}s", _labelCenter.With(Amber));
            else if (gap < 3000f)
                Text(R(0, cy, W, 26 * _scale), $"SAM ring {Conv.Nm(gap)}", _labelCenter.With(Amber));
        }

        private void DrawTeamStatus(World w)
        {
            int b = w.AliveCount(0), r = w.AliveCount(1);
            float t = Mathf.Max(0, w.TimeLimit - w.Time);
            Text(R(0, 10 * _scale, W, 26 * _scale),
                $"<color=#7fa8ff>BLUE {b}</color>   <color=white>{(int)t / 60}:{(int)t % 60:00}</color>   <color=#ff7766>{r} RED</color>", _labelCenter);
        }

        private void DrawFeed()
        {
            float y = 10 * _scale;
            foreach (var line in Root.KillFeed)
            {
                Text(R(20 * _scale, y, 700 * _scale, 20 * _scale), $"<color=white>{line}</color>", _small);
                y += 18 * _scale;
            }
        }

        private void DrawHelp(Aircraft me)
        {
            string role = me.Missiles > 0 ? "Get behind them for a hot shot: wait for SHOOT. Close in, put the nose on the pip and gun them."
                                          : "Out of missiles: close in and gun them. Keep your speed near the green mark.";
            float w = 520 * _scale;
            var style = _desc;
            style.Center = true;
            Text(R(W / 2f - w / 2f, H - 200 * _scale, w, 50 * _scale),
                $"<color=#dddddd><size={Px(12)}>{role}\n({InputReader.Prompt(Bind.Help)} hides this · {InputReader.Prompt(Bind.NextTarget)}: next target · {InputReader.Prompt(Bind.LookAtTarget)}: lock view on it · {InputReader.Prompt(Bind.Map)}: map)</size></color>", style);
        }

        private static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

        /// <summary>Flat offset split into ahead and right of the nose.</summary>
        private static void Relative(Aircraft me, SVec3 rel, out float fwd, out float right)
        {
            var f = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            fwd = SVec3.Dot(rel, f);
            right = rel.X * f.Z - rel.Z * f.X;
        }

        private static int ClockHour(Aircraft me, SVec3 rel)
        {
            Relative(me, rel, out var f, out var r);
            int h = Mathf.PosMod(Mathf.RoundToInt(Mathf.Atan2(r, f) / (Mathf.Pi / 6f)), 12);
            return h == 0 ? 12 : h;
        }

        private Vector2 ScreenDir(SVec3 dir)
        {
            Vector3 v = Root.Cam.GlobalTransform.Basis.Inverse() * dir.G();
            var d = new Vector2(v.X, -v.Y);
            return d.Length() > 0.05f ? d.Normalized() : new Vector2(0, v.Z > 0 ? 1 : -1);
        }

        private void Chevron(SVec3 dir, Color c, float size)
        {
            var d = ScreenDir(dir);
            var n = new Vector2(-d.Y, d.X);
            var tip = new Vector2(W / 2f, H / 2f) + d * (H * 0.30f);
            DrawPolyline(new[] { tip - d * size + n * size, tip, tip - d * size - n * size }, c, 4f, true);
        }

        private void Bar(Rect2 r, float v, Color c)
        {
            Fill(r, new Color(1, 1, 1, 0.15f));
            Fill(R(r.Position.X, r.Position.Y, r.Size.X * Mathf.Clamp(v, 0f, 1f), r.Size.Y), c);
        }

        private bool Project(Vector3 world, out Vector2 screen)
        {
            var cam = Root.Cam;
            screen = cam.UnprojectPosition(world);
            return !cam.IsPositionBehind(world) && screen.X >= 0 && screen.X <= W && screen.Y >= 0 && screen.Y <= H;
        }
    }
}
