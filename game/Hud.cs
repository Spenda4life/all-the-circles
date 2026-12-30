using System;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using Godot;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// HUD and menus. Over the flight instruments (<see cref="FlightHud"/>) it adds the fight: contacts, the lock, the gun's lead pip, missile warnings with what to do, and stores.
    /// </summary>
    public partial class Hud : HudCanvas
    {
        public GameRoot Root;

        private TextStyle _label, _labelCenter, _big, _small, _count, _title, _buttonCenter, _desc;
        private bool _showHelp; // off by default (owner's ask, 2026-12-21); the Help key brings it up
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
        private LineEdit _nameEdit, _addressEdit, _friendEdit;
        private Rect2? _nameRect, _addressRect, _friendRect;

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
            _friendEdit ??= MakeEdit("The one their game shows", 32);
            Place(_nameEdit, _nameRect);
            Place(_friendEdit, _friendRect);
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
            if (_friendEdit.Visible)
            {
                _friendEdit.Secret = PlayerSettings.HideAddress;
                if (_friendEdit.HasFocus()) Root.FriendAddress = _friendEdit.Text;
                else if (_friendEdit.Text != Root.FriendAddress) _friendEdit.Text = Root.FriendAddress;
            }
            _nameRect = _addressRect = _friendRect = null; // the screens set them again while drawing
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

        /// <summary>A name or address is being typed.</summary>
        public bool Typing => (_nameEdit?.HasFocus() ?? false) || (_addressEdit?.HasFocus() ?? false) || (_friendEdit?.HasFocus() ?? false);

        /// <summary>In place of <see cref="Tick"/> while the Esc menu is over this screen: it is still drawn, but reads nothing.</summary>
        public void TickCovered()
        {
            Muted = true;
            _nameRect = _addressRect = _friendRect = null; // the text boxes would draw over the menu and take its keys
            TickEdits();
            QueueRedraw();
        }

        /// <summary>Called by <see cref="GameRoot"/> every frame after input is polled.</summary>
        public void Tick()
        {
            if (Root == null) return;
            Muted = false;
            var act = _pending;
            _pending = null;
            act?.Invoke();

            if (Root.Phase != Phase.Menu) SettingsOpen = false; // a return to the menu lands on the front page
            if (!SettingsOpen) KeybindsOpen = false;
            if (!KeybindsOpen) Keybinds.CancelCapture();
            Keybinds.Tick();

            if (Root.Phase == Phase.Menu && SettingsOpen)
            {
                // Enter does nothing here. Back (Backspace, B) goes back; Esc and Start open the menu (GameRoot.OpenMenu).
                // Back while a keyboard slot is being bound only cancels that (Keybinds.Busy); on Keybinds it goes back to Settings.
                bool back = InputReader.ActPressed(Bind.Back);
                if (Keybinds.Capturing is { slot: < Keybinds.PadSlot } && (back || InputReader.ActPressed(Bind.Pause))) Keybinds.CancelCapture(); // the controller's B or Start
                else if (back && !Keybinds.Busy)
                    _pending = KeybindsOpen ? () => KeybindsOpen = false : () => SettingsOpen = false;
            }
            else if (Root.Phase == Phase.Menu)
            {
                if (InputReader.ActPressed(Bind.Confirm)) Root.StartMatch();
            }
            else if (Root.DirectOpen && (_friendEdit?.HasFocus() ?? false) && InputReader.ActPressed(Bind.Confirm)) _pending = Root.ConnectDirect;
            else if (Root.Phase == Phase.Join)
            {
                if (InputReader.ActPressed(Bind.Confirm) && _addressEdit != null && _addressEdit.HasFocus()) _pending = () => Root.JoinGame(Root.JoinAddress);
                else if (InputReader.ActPressed(Bind.Back) && (!Typing || InputReader.UsingPad)) _pending = Root.DirectOpen ? Root.OpenJoin : () => Root.LeaveOnline();
            }
            else if (Root.Phase == Phase.Lobby)
            {
                if (InputReader.ActPressed(Bind.Confirm) && Root.Server != null && !(_nameEdit?.HasFocus() ?? false)) _pending = Root.LaunchOnline;
            }
            else if (InputReader.ActPressed(Bind.Help)) _showHelp = !_showHelp;

            TickTsd();
            TickEdits();
            TickWidgets();
        }

        /// <summary>What the front menu is showing, for the --menu-dump check.</summary>
        public string MenuPageName => Root.Phase != Phase.Menu ? Root.Phase.ToString() : KeybindsOpen ? "keybinds" : SettingsOpen ? "settings" : "front";

        /// <summary>The buttons of the last frame drawn (the --menu-dump check).</summary>
        public System.Collections.Generic.List<string> ButtonsDrawn => ButtonLog ??= new System.Collections.Generic.List<string>();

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
            _buttonCenter = new TextStyle { Size = Px(15), Color = Colors.White }.Centered();
            _desc = new TextStyle { Size = Px(14), Color = Colors.White, Wrap = true };
        }

        protected override void DrawUi()
        {
            if (Root == null) return;
            ButtonLog?.Clear(); // the dump reads the buttons of the last frame drawn
            EnsureStyles();
            if (Updater.Installing) { DrawInstalling(); return; }
            switch (Root.Phase)
            {
                case Phase.Menu: DrawMenu(); break;
                case Phase.Join: DrawJoin(); break;
                case Phase.Lobby: DrawLobby(); break;
                case Phase.Debrief: DrawDebrief(); break;
                default:
                    if (Root.World == null) return;
                    if (Root.KillCamPlaying) { DrawKillCam(); return; }
                    DrawFlightHud(Root.LiveView());
                    if (Root.Phase == Phase.Over && !Root.KillCamOn) DrawOver();
                    break;
            }
            if (Root.Phase == Phase.Menu || Root.Phase == Phase.Join || Root.Phase == Phase.Lobby)
            {
                // A newer release is out: in the corner, a click installs it (Updater).
                if (Updater.Line != null && !Updater.Busy) // while it downloads, the progress is beside the version instead
                {
                    var r = R(W - 470 * _scale, H - 66 * _scale, 460 * _scale, 36 * _scale);
                    string line = $"<color=#ffcc66><b>{Updater.Line}</b></color>";
                    if (Button(r, line, _buttonCenter)) _pending = Updater.Click;
                }
            }
        }

        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);

        // ------------------------------------------------------------------ menu

        /// <summary>All there is on screen while Windows asks for permission and the installer starts (<see cref="Updater.Installing"/>).</summary>
        private void DrawInstalling()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.7f));
            Text(R(0, H / 2f - 70 * _scale, W, 60 * _scale), $"UPDATING TO VERSION {Updater.NewVersion}", _title);
            Text(R(0, H / 2f + 4 * _scale, W, 30 * _scale), "<color=white>Windows asks for permission: choose Yes, and the game opens again by itself.</color>", _labelCenter);
            Text(R(0, H / 2f + 34 * _scale, W, 30 * _scale), "<color=#cccccc>Choose No to keep playing this version.</color>", _labelCenter);
        }

        /// <summary>Which version this copy is, under the title of every page where players compare (owner's ask).</summary>
        private void DrawVersion(float x, float y, float w, string after = "") =>
            Text(R(x, y, w, 24 * _scale), $"<color=white>{BuildInfo.Current.Title}{after}</color>" +
                (Updater.Busy ? $"<color=#ffcc66>   {Updater.Line}</color>" : ""), _labelCenter);

        /// <summary>
        /// The front page: only what a player needs to start or join a match (issue #154). Everything else is on Settings.
        /// </summary>
        private void DrawMenu()
        {
            if (SettingsOpen) { DrawSettings(); return; }
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.45f));
            float x = 40 * _scale, w = 388 * _scale, y = 24 * _scale;
            Text(R(x, y, w, 60 * _scale), "ALL THE CIRCLES", _title);
            DrawVersion(x, y + 60 * _scale, w);
            y += 104 * _scale;

            // Left: what a player picks, then the ways in and out. The rest of the screen says how the game works (HudHowTo).
            float gap = 8 * _scale, half = (w - gap) / 2f;
            Text(R(x, y + 5 * _scale, 104 * _scale, 24 * _scale), "<color=white>Teams</color>", _label);
            for (int n = 1; n <= 4; n++)
            {
                var r = R(x + (104 + (n - 1) * 72) * _scale, y, 68 * _scale, 32 * _scale);
                if (Button(r, $"{n}v{n}", _buttonCenter, Root.FreeForAll == 0 && Root.TeamSize == n)) { Root.TeamSize = n; Root.FreeForAll = 0; }
            }
            y += 40 * _scale;
            DrawModes(x, y);
            y += 40 * _scale;
            DrawFreeForAllSizes(x, y);
            y += 40 * _scale;
            DrawBotLevels(x, y);
            y += 40 * _scale;
            DrawJetButtons(x, y, w);
            y += (JetTileHeight + 10) * _scale;

            if (Button(R(x, y, w, 56 * _scale), $"<b>FLY  ({InputReader.Prompt(Bind.Confirm)})</b>", _buttonCenter))
                _pending = Root.StartMatch;
            y += 56 * _scale + gap;
            if (Button(R(x, y, half, 40 * _scale), "<b>Host online game</b>", _buttonCenter)) _pending = Root.HostGame;
            if (Button(R(x + half + gap, y, half, 40 * _scale), "<b>Join online game</b>", _buttonCenter)) _pending = Root.OpenJoin;
            y += 40 * _scale + gap;
            if (Root.LastReplayFile != null)
            {
                if (Button(R(x, y, w, 40 * _scale), "<b>Debrief last match</b>", _buttonCenter)) _pending = Root.OpenLastDebrief;
                y += 40 * _scale + gap;
            }
            if (Button(R(x, y, half, 40 * _scale), "Settings", _buttonCenter)) _pending = () => SettingsOpen = true;
            if (Button(R(x + half + gap, y, half, 40 * _scale), "Quit", _buttonCenter)) _pending = () => Root.GetTree().Quit();
            y += 40 * _scale + 2 * gap;

            if (!string.IsNullOrEmpty(Root.NetMessage))
            {
                Text(R(x, y, w, 60 * _scale), $"<color=#ffcc66>{Root.NetMessage}</color>", _desc);
                y += 64 * _scale;
                if (Root.NetOfferUpdate)
                {
                    if (Button(R(x, y, w, 32 * _scale), "<b>Get the latest release</b>", _buttonCenter)) _pending = Updater.Click;
                    y += 32 * _scale + 2 * gap;
                }
            }
            float left = H - y - 24 * _scale;
            if (left > 200 * _scale) DrawMenuEm(R(x, y, w, Mathf.Min(left, 330 * _scale)));

            float hx = x + w + 32 * _scale;
            DrawHowTo(R(hx, 30 * _scale, W - hx - 32 * _scale, H - (30 + 76) * _scale));
        }

        /// <summary>What a team match is about: the other team, or an airfield one side attacks and the other defends.</summary>
        private void DrawModes(float x, float y)
        {
            Text(R(x, y + 5 * _scale, 104 * _scale, 24 * _scale), "<color=white>Mode</color>", _label);
            for (int i = 0; i < 2; i++)
            {
                bool field = i == 1;
                if (Button(R(x + (104 + i * 106) * _scale, y, (i == 0 ? 102 : 178) * _scale, 32 * _scale), field ? "Attack and defend" : "Dogfight", _buttonCenter, Root.FreeForAll == 0 && Root.Airfield == field))
                { Root.Airfield = field; Root.FreeForAll = 0; }
            }
        }

        /// <summary>The free-for-all's sizes in a row under the team sizes: picking one of either row drops the other.</summary>
        private void DrawFreeForAllSizes(float x, float y)
        {
            Text(R(x, y + 5 * _scale, 104 * _scale, 24 * _scale), "<color=white>Free for all</color>", _label);
            for (int n = NetConfig.MinFreeForAll; n <= NetConfig.MaxFreeForAll; n++)
                if (Button(R(x + (104 + (n - NetConfig.MinFreeForAll) * 48) * _scale, y, 44 * _scale, 32 * _scale), $"{n}", _buttonCenter, Root.FreeForAll == n)) { Root.FreeForAll = n; Root.Airfield = false; }
        }

        /// <summary>How good the bots are: one choice for all of them, wingmen too. Hosting, it is everyone's.</summary>
        private void DrawBotLevels(float x, float y)
        {
            Text(R(x, y + 5 * _scale, 104 * _scale, 24 * _scale), "<color=white>Bots</color>", _label);
            for (int i = 0; i < BotLevels.All.Count; i++)
                if (Button(R(x + (104 + i * 96) * _scale, y, 92 * _scale, 32 * _scale), BotLevels.All[i].Name, _buttonCenter, Root.BotLevel == i)) Root.BotLevel = i;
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
                $"<size={Px(13)}>The pictures on the front page are the short version. A little more:\n\n" +
                $"<color=white>Lock</color>  Missiles lock only your designated target ({InputReader.Prompt(Bind.NextTarget)}). Holding your nose on them builds lock: fastest with it dead ahead of you, seen from behind, on its burner; slowly from the side or ahead. Distance makes no difference. When the growl turns to a clear tone the shot is good. " +
                "The missile carries that lock and chases its target until the lock runs out. You keep yours for the next one.\n\n" +
                $"<color=white>Getting away</color>  A missile loses its lock by having to pull hard to follow you, so turn across its path when it is close. Flares take lock too: hold {InputReader.Prompt(Bind.Flares)} late, when it is about 1.5 s out, for the biggest bites. " +
                "The arc under your own tail is red with the lock an enemy has on you. The orange line round it is your heat: the burner raises it, and it makes locks on you build faster and feeds missiles on their way.\n\n" +
                "<color=white>Hiding</color>  The ground radar looks 10 seconds in and every 45 seconds after. It misses you under 5,000 ft, and jets flying close together show as one.\n\n" +
                (InputReader.UsingPad
                    ? $"<color=white>Controls</color>  {Keybinds.FlyStickName}: pitch and roll · {Keybinds.ThrottleName}: power, then burner · {P(Bind.SlowDown)}: slow down · {Keybinds.LookStickName.ToLower()}: look · {P(Bind.ZoomIn)}/{P(Bind.ZoomOut)}: zoom · {P(Bind.LimiterOff)}: limiter off (past the G limit) · {P(Bind.Gun)}: gun · {P(Bind.Missile)}: missile · {P(Bind.Flares)}: flares · {P(Bind.NextTarget)}: next target · {P(Bind.LookAtTarget)}: lock view on it · {P(Bind.Map)}: large TSD · {P(Bind.Pause)}: menu\n"
                    : $"<color=white>Controls</color>  {K(Bind.PitchDown)}/{K(Bind.PitchUp)}: pitch · {K(Bind.RollLeft)}/{K(Bind.RollRight)}: roll · {K(Bind.Burner)}: burner · {K(Bind.SlowDown)}: slow down · " +
                      $"{K(Bind.EasePull)}: ease the pull, saves speed · {K(Bind.LimiterOff)}: limiter off (past the G limit) · {(Keybinds.MouseLook ? "mouse" : "mouse look off")}: look · wheel: zoom · {K(Bind.Gun)}: gun · {K(Bind.Missile)}: missile · {K(Bind.Flares)}: flares · {K(Bind.NextTarget)}: next target · {K(Bind.LookAtTarget)}: lock view on it · " +
                      $"{K(Bind.Map)}: large TSD · {K(Bind.Help)}: help · {K(Bind.Pause)}: menu") + "</size>",
                _desc);

            float rx = x + w / 2f + 20 * _scale, ry = y, bw = w / 2f - 20 * _scale;
            Text(R(rx, ry, 200 * _scale, 24 * _scale), $"<color=white>Camera distance {CameraTuning.Distance:0} m</color>", _small);
            float metres = Slider("camera", R(rx + 200 * _scale, ry + 4 * _scale, 200 * _scale, 16 * _scale), CameraTuning.Distance, CameraTuning.MinDistance, CameraTuning.MaxDistance, out bool zooming);
            if (zooming) CameraTuning.SetDistance(metres);
            Text(R(rx + 412 * _scale, ry, bw - 412 * _scale, 24 * _scale), "<color=#cccccc>wheel, in flight</color>", _small);
            ry += 34 * _scale;
            Text(R(rx, ry, 200 * _scale, 24 * _scale), $"<color=white>Mouse look {Root.MouseSensitivity:0.0}</color>", _small);
            Root.MouseSensitivity = Slider("sens", R(rx + 200 * _scale, ry + 4 * _scale, 200 * _scale, 16 * _scale), Root.MouseSensitivity, 0.2f, 3f);
            ry += 34 * _scale;
            Text(R(rx, ry, 200 * _scale, 24 * _scale), $"<color=white>Music {(Music.Volume < 0.01f ? "off" : $"{Music.Volume * 100f:0}%")}</color>", _small);
            Music.Volume = Slider("music", R(rx + 200 * _scale, ry + 4 * _scale, 200 * _scale, 16 * _scale), Music.Volume, 0f, 1f);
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
            DrawVersion(x, y + 60 * _scale, w);
            y += 100 * _scale;

            Text(R(x, y + 6 * _scale, 140 * _scale, 24 * _scale), "<color=white>Your name</color>", _label);
            _nameRect = R(x + 150 * _scale, y, 300 * _scale, 34 * _scale);
            y += 56 * _scale;
            if (Root.DirectOpen)
            {
                DrawDirect(x, y, w, false);
                return;
            }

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
                    string label = $"<b>{g.HostName}</b>   {g.Players} in the lobby · {(g.FreeForAll > 0 ? $"free for all, {g.FreeForAll} jets" : $"{g.TeamSize}v{g.TeamSize}{(g.Airfield ? ", attack and defend" : "")}")}{(g.InMatch ? " · match on, you'll join the next" : "")}   <color=#aaaaaa>{g.Address}</color>";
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
            y += 58 * _scale;
            if (Button(R(x, y, 420 * _scale, 36 * _scale), "No port forwarding? Connect directly (test)", _buttonCenter)) _pending = Root.OpenDirect;
            y += 50 * _scale;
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
            // The host lets in no other build (issue #128), so being in the lobby is being on the same version.
            DrawVersion(x, y + 60 * _scale, w, client == null || client.State != OnlineClient.Status.Connecting ? ": the same for everyone here" : "");
            y += 92 * _scale;

            if (client != null && client.State == OnlineClient.Status.Connecting)
            {
                Text(R(x, y, w, 30 * _scale), $"<color=white>Connecting to {(Root.DirectOpen ? "your friend" : Root.JoinAddress)}…</color>", _labelCenter);
                if (Root.DirectOpen)
                {
                    Text(R(x, y + 34 * _scale, w, 30 * _scale), "<color=#aaaaaa>They have to type your address and press Connect too. This gives up after a minute.</color>", _labelCenter);
                    DrawAddress(W / 2f - 280 * _scale, y + 76 * _scale, "Your address:", Root.DirectSocket?.Lookup?.Address?.ToString(), Root.FindingAddress);
                    y += 80 * _scale;
                }
                if (Button(R(W / 2f - 100 * _scale, y + 50 * _scale, 200 * _scale, 40 * _scale), "Cancel", _buttonCenter)) _pending = () => Root.LeaveOnline();
                return;
            }

            // Players by team, the lobby as the host has it.
            var players = server != null ? server.Players : client.Players;
            int myId = server != null ? 0 : client.MyId;
            int size = server != null ? Root.TeamSize : client.TeamSize;
            int ffa = server != null ? Root.FreeForAll : client.FreeForAll;
            float colW = w / 4f;
            if (ffa > 0) DrawFreeForAllLobby(players, myId, ffa, x, y, colW);
            else for (int t = 0; t < 2; t++)
            {
                float cx = x + t * (colW + 10 * _scale);
                int count = 0;
                Text(R(cx, y, colW, 24 * _scale), t == 0 ? "<color=#7fa8ff><b>BLUE</b></color>" : "<color=#ff7766><b>RED</b></color>", _label);
                float py = y + 30 * _scale;
                foreach (var p in players)
                {
                    if (p.Team != t) continue;
                    count++;
                    LobbyRow(p, myId, "white", cx, py, colW);
                    py += 40 * _scale;
                }
                int bots = Math.Max(0, Math.Max(size, MaxTeam(players)) - count);
                if (bots > 0) Text(R(cx, py, colW, 20 * _scale), $"<color=#aaaaaa>+ {bots} bot{(bots > 1 ? "s" : "")}</color>", _small);
            }
            // Your jet under the teams (four a side at most).
            float jy = y + 30 * _scale + 5 * 40 * _scale + 10 * _scale;
            DrawJetChoice(x, jy, w / 2f - 20 * _scale, Mathf.Min(300 * _scale, H - jy - 110 * _scale));

            // Your choices.
            float rx = x + w / 2f + 20, ry = y;
            Text(R(rx, ry + 6 * _scale, 120 * _scale, 24 * _scale), "<color=white>Your name</color>", _label);
            _nameRect = R(rx + 120 * _scale, ry, 260 * _scale, 34 * _scale);
            ry += 46 * _scale;
            Text(R(rx, ry + 6 * _scale, 120 * _scale, 24 * _scale), "<color=white>Team</color>", _label);
            int myTeam = server != null ? server.HostPlayer.Team : (client.Me?.Team ?? 0);
            if (ffa > 0) Text(R(rx + 120 * _scale, ry + 6 * _scale, w / 2f - 120 * _scale, 24 * _scale), "<color=#aaaaaa>none: everyone for themselves</color>", _label);
            else for (int t = 0; t < 2; t++)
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
                    if (Button(R(rx + (n - 1) * 80 * _scale, ry, 72 * _scale, 32 * _scale), $"{n}v{n}", _buttonCenter, Root.FreeForAll == 0 && Root.TeamSize == n)) { Root.TeamSize = n; Root.FreeForAll = 0; }
                ry += 40 * _scale;
                DrawModes(rx, ry);
                ry += 40 * _scale;
                DrawFreeForAllSizes(rx, ry);
                ry += 40 * _scale;
                DrawBotLevels(rx, ry);
                ry += 48 * _scale;
                if (Button(R(rx, ry, 300 * _scale, 50 * _scale), $"<b>LAUNCH  ({InputReader.Prompt(Bind.Confirm)})</b>", _buttonCenter)) _pending = Root.LaunchOnline;
                if (Button(R(rx + 310 * _scale, ry, 190 * _scale, 50 * _scale), "Stop hosting", _buttonCenter)) _pending = () => Root.LeaveOnline();
                ry += 64 * _scale;
                string addrs = Root.HostAddresses.Count > 0 ? string.Join("   ", Root.HostAddresses) : "unknown";
                Text(R(rx, ry, w / 2f, 44 * _scale),
                    $"<color=white>Friends on your network</color> pick Join online game and see you in the list (or type <b>{addrs}</b>).", _desc);
                ry += 48 * _scale;
                if (Root.DirectOpen) DrawDirect(rx, ry, w / 2f, true);
                else
                {
                    if (DrawPublicAddress(rx, ry)) ry += 42 * _scale;
                    DrawInternetLine(rx, ry, w / 2f);
                    if (Button(R(rx, ry + 116 * _scale, 420 * _scale, 32 * _scale), "No port forwarding? Connect directly (test)", _buttonCenter)) _pending = Root.OpenDirect;
                }
            }
            else
            {
                string status = client.HostInMatch ? "A match is on. You'll be in the next one." : $"Waiting for {client.HostName} to launch.";
                Text(R(rx, ry, w / 2f, 24 * _scale), $"<color=white>{status}</color>", _label);
                ry += 28 * _scale;
                Text(R(rx, ry, w / 2f, 24 * _scale), $"<color=white>Match</color> <color=#aaaaaa>{(ffa > 0 ? $"free for all, {ffa} jets" : client.Airfield ? $"{size}v{size}, attack and defend an airbase" : $"{size}v{size}")}</color>", _label);
                ry += 28 * _scale;
                Text(R(rx, ry, w / 2f, 24 * _scale), $"<color=white>Bots</color> <color=#aaaaaa>{BotLevels.All[client.Level].Name}, the host's pick</color>", _label);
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

        private float _copiedUntil;

        /// <summary>The address friends on the internet type, with a copy button; it can be covered (streams, screenshots). False when there is nothing to show.</summary>
        private bool DrawPublicAddress(float rx, float ry)
        {
            string address = Root.FriendsType;
            // Behind a provider's shared address no forward reaches this PC, so there is no address to give.
            if (Root.PortMapStatus?.State == PortMapSession.State.SharedAddress || (address == null && !Root.CanFindAddress)) return false;
            DrawAddress(rx, ry, "Your public address:", address, Root.FindingAddress);
            return true;
        }

        /// <summary>One address with Copy, Hide or Try again. Every place an address is shown goes through here, so Hide covers them all.</summary>
        private void DrawAddress(float rx, float ry, string label, string address, bool finding)
        {
            string shown = address != null ? (PlayerSettings.HideAddress ? "<color=#aaaaaa>hidden</color>" : $"<color=white><b>{address}</b></color>")
                : finding ? "<color=#cccccc>looking it up…</color>" : "<color=#ffcc66>couldn't find it</color>";
            Text(R(rx, ry + 6 * _scale, 370 * _scale, 24 * _scale), $"<color=white>{label}</color> {shown}", _label);
            float bx = rx + 380 * _scale;
            if (address != null)
            {
                bool copied = Time.GetTicksMsec() / 1000f < _copiedUntil;
                if (Button(R(bx, ry, 90 * _scale, 32 * _scale), copied ? "Copied" : "Copy", _buttonCenter))
                {
                    DisplayServer.ClipboardSet(address);
                    _copiedUntil = Time.GetTicksMsec() / 1000f + 2f;
                }
                if (Button(R(bx + 100 * _scale, ry, 80 * _scale, 32 * _scale), PlayerSettings.HideAddress ? "Show" : "Hide", _buttonCenter))
                    PlayerSettings.HideAddress = !PlayerSettings.HideAddress;
            }
            else if (!finding && Button(R(bx, ry, 120 * _scale, 32 * _scale), "Try again", _buttonCenter)) _pending = Root.FindAddress;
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
                    $"<color=white>Over the internet</color> forward UDP port {port} on your router to this PC, and give friends your public address. It only works once the port is open.", _desc);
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

        /// <summary>
        /// Connecting without port forwarding (docs/network.md): our public address to read out, the friend's to type, and how it
        /// is going. In the host's lobby under the match choices, or as the join screen.
        /// </summary>
        private void DrawDirect(float x, float y, float w, bool host)
        {
            var look = Root.DirectSocket?.Lookup;
            Text(R(x, y, w, 66 * _scale), "<color=white>Without port forwarding (test):</color> " + (host ? "your friend picks this same button under Join online game. " : "your friend hosts and picks this same button in their lobby. ") +
                "Send each other your addresses, then both press Connect within a minute.", _desc);
            y += 68 * _scale;

            DrawAddress(x, y, "Your address:", look?.Address?.ToString(), Root.FindingAddress);
            y += 42 * _scale;

            Text(R(x, y + 6 * _scale, 130 * _scale, 24 * _scale), "<color=white>Your friend's:</color>", _label);
            _friendRect = R(x + 130 * _scale, y, 240 * _scale, 34 * _scale);
            if (Button(R(x + 380 * _scale, y, 180 * _scale, 34 * _scale), "<b>Connect</b>", _buttonCenter)) _pending = Root.ConnectDirect;
            y += 42 * _scale;

            Text(R(x, y, w, 88 * _scale), DirectStatus(look, host), _desc);
            y += 92 * _scale;
            if (Button(R(x, y, 200 * _scale, 34 * _scale), "Back", _buttonCenter)) _pending = host ? Root.CloseDirect : Root.OpenJoin;
        }

        private string DirectStatus(AddressLookup look, bool host)
        {
            if (Root.DirectNote != null) return $"<color=#ffcc66>{Root.DirectNote}</color>";
            switch (Root.DirectSocket?.Punch?.Status)
            {
                case HolePunch.State.Trying: return $"<color=#cccccc>Trying to reach your friend… They have to press Connect too.</color>";
                case HolePunch.State.Reached: return "<color=#66ff88>Your friend got through.</color> To add another friend, send them the same address and type theirs here.";
                case HolePunch.State.NoAnswer:
                    return "<color=#ffcc66>Nothing from your friend in a minute. Check both addresses and press Connect again, both of you. If it keeps failing, your routers don't allow it: " +
                        "try with your friend hosting, or use port forwarding (Back).</color>";
            }
            if (look?.PortVaries == true)
                return "<color=#ffcc66>Your router uses a different port for every connection, so this will probably fail. " +
                    (host ? "Try with your friend hosting, or use port forwarding (Back).</color>" : "The host can use port forwarding instead.</color>");
            if (look?.Status == AddressLookup.State.NoAnswer) return "<color=#ffcc66>No answer from the internet. A firewall may be blocking the game. It keeps trying.</color>";
            if (look?.Changed == true) return "<color=#ffcc66>Your address just changed: send your friend the new one.</color>";
            return "";
        }

        /// <summary>The lobby of a free-for-all: everyone in one list, in the colours they will fly in, four to a column.</summary>
        private void DrawFreeForAllLobby(System.Collections.Generic.List<LobbyPlayer> players, int myId, int jets, float x, float y, float colW)
        {
            Text(R(x, y, colW * 2f, 24 * _scale), $"<color=white><b>FREE FOR ALL</b></color> <color=#aaaaaa>last one flying wins</color>", _label);
            var seats = new System.Collections.Generic.List<LobbyPlayer>(players);
            seats.Sort((a, b) => a.Id.CompareTo(b.Id)); // the order OnlineHost.CreateMatch seats them in
            float top = y + 30 * _scale;
            for (int i = 0; i < seats.Count; i++)
                LobbyRow(seats[i], myId, "#" + Visuals.TeamColor(i).Lightened(0.35f).ToHtml(false), x + i / 4 * (colW + 10 * _scale), top + i % 4 * 40 * _scale, colW);
            int bots = Math.Max(0, jets - seats.Count);
            if (bots > 0) Text(R(x, top + 4 * 40 * _scale, colW, 20 * _scale), $"<color=#aaaaaa>+ {bots} bot{(bots > 1 ? "s" : "")}</color>", _small);
        }

        /// <summary>One person in the lobby: name, whose copy this is, the host, and the jet under it.</summary>
        private void LobbyRow(LobbyPlayer p, int myId, string colour, float x, float y, float width)
        {
            string me = p.Id == myId ? " <color=#66ff88>(you)</color>" : "";
            string host = p.Id == 0 ? " <color=#aaaaaa>host</color>" : "";
            Text(R(x, y, width, 40 * _scale), $"<color={colour}>{p.Name}</color>{me}{host}\n<color=#aaaaaa><size={Px(11)}>{AircraftDefs.Get(p.Jet).Name}</size></color>", _small);
        }

        private static int MaxTeam(System.Collections.Generic.List<LobbyPlayer> players)
        {
            int a = 0, b = 0;
            foreach (var p in players) if (p.Team == 0) a++; else b++;
            return Math.Max(a, b);
        }

        /// <summary>All there is over the final kill's replay: who did it, since from a mile off he is only a dot, and how to skip it.</summary>
        private void DrawKillCam()
        {
            if (Root.KillCamShooter is (Aircraft killer, Vector3 at) && Project(at, out var p))
            {
                // Clear of the jet, however near it is: its half span on the screen, and a little.
                float jet = 9f / Root.Cam.Position.DistanceTo(at) * H / (2f * Mathf.Tan(Mathf.DegToRad(Root.Cam.Fov * 0.5f)));
                float x = p.X - 150 * _scale, y = p.Y - jet - 34 * _scale, w = 300 * _scale, h = 26 * _scale;
                Text(R(x + 1.5f * _scale, y + 1.5f * _scale, w, h), $"<color=#000000>{killer.Name}</color>", _labelCenter); // a shadow, to be read over a cloud
                Text(R(x, y, w, h), $"<color=#{Visuals.TeamColor(killer.Team).Lightened(0.35f).ToHtml(false)}>{killer.Name}</color>", _labelCenter);
            }
            if (Button(R(W / 2f - 110 * _scale, H - 54 * _scale, 220 * _scale, 34 * _scale), $"{(Root.KillCamOfField ? "Airbase destroyed" : "Final kill")} · {InputReader.Prompt(Bind.Confirm)}: skip", _buttonCenter))
                _pending = Root.EndKillCam;
        }

        private void DrawOver()
        {
            var w = Root.World;
            Fill(R(0, H * 0.3f, W, 170 * _scale), new Color(0, 0, 0, 0.6f));
            int winner = w.FinalWinner;
            bool won = winner == Root.Player.Team;
            string result = Root.RoundBreak ? won ? "<color=#66ff88>ROUND 1 WON</color>" : "<color=#ff6655>ROUND 1 LOST</color>"
                : winner < 0 ? "DRAW" : won ? "<color=#66ff88>VICTORY</color>" : "<color=#ff6655>DEFEAT</color>";
            Text(R(0, H * 0.3f + 10, W, 60 * _scale), result, _title);
            Text(R(0, H * 0.3f + 80 * _scale, W, 30 * _scale),
                $"<color=white>{(w.Airfield != null ? $"{FieldOutcome(w)} · " : "")}{(Root.RoundBreak ? "" : $"{World.WinnerText(w.FreeForAll, winner, id => w.Get(id).Name)} · ")}{w.Time:0}s · your kills: {Root.Player.Kills}{(Root.EnemyPlan != null ? $" · they flew {Root.EnemyPlan.Name}" : "")}</color>", _labelCenter);
            if (Root.RoundBreak)
            {
                bool defend = w.DefendingTeam != Root.Player.Team; // the sides change over
                Text(R(0, H * 0.3f + 115 * _scale, W, 30 * _scale), $"<color=white>Round 2 is next: you {(defend ? "defend" : "attack")} now</color>", _labelCenter);
                Text(R(0, H * 0.3f + 141 * _scale, W, 26 * _scale), $"<color=#cccccc>{RoundBreakNote()}</color>", _labelCenter);
                if (Root.CanStartRound && Button(R(W / 2f - 180 * _scale, H * 0.3f + 180 * _scale, 360 * _scale, 40 * _scale), $"<b>Start round 2 ({InputReader.Prompt(Bind.NextRound)})</b>", _buttonCenter)) _pending = Root.NextRound;
                if (Root.CanDebriefMatch && Button(R(W / 2f - 180 * _scale, H * 0.3f + 228 * _scale, 360 * _scale, 40 * _scale), Root.DebriefButtonLabel, _buttonCenter)) _pending = Root.OpenMatchDebrief;
                return;
            }
            string next = (Root.IsClient ? $"Waiting for {Root.Client.HostName} to start the next match · {InputReader.Prompt(Bind.ToMenu)}: leave the game"
                : $"{InputReader.Prompt(Bind.Restart)}: fly again · {InputReader.Prompt(Bind.ToMenu)}: {(Root.Server != null ? "lobby" : "menu")}") +
                  (Root.CanDebriefMatch ? $" · {InputReader.Prompt(Bind.OpenDebrief)}: debrief" : "");
            Text(R(0, H * 0.3f + 115 * _scale, W, 30 * _scale), $"<color=#cccccc>{next}</color>", _labelCenter);
            if (w.Airfield != null) Text(R(0, H * 0.3f + 141 * _scale, W, 26 * _scale), $"<color=#cccccc>{RoundsSummary(w)}</color>", _labelCenter);
            if (w.FreeForAll) Text(R(0, H * 0.3f + 141 * _scale, W, 26 * _scale), KillTable(w), _labelCenter);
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

        /// <summary>Between the rounds: who starts the second, and when it starts by itself.</summary>
        private string RoundBreakNote() =>
            Root.IsClient ? $"{Root.HostDisplayName} shows round 1's debrief, then starts round 2"
            : Root.RoundStartsIn is { } left && left < 30.0 ? $"<color=#ffcc66>Round 2 starts in {Mathf.CeilToInt((float)left)} s: move the mouse to wait</color>"
            : Root.DebriefIsShared ? "You start round 2 for everyone" : "Round 2 starts when you are ready";

        /// <summary>A free-for-all's scores on one line: everyone with a kill, the most first, in their colours.</summary>
        private static string KillTable(World w)
        {
            var list = w.Aircraft.FindAll(a => a.Kills > 0);
            if (list.Count == 0) return "";
            list.Sort((a, b) => a.Kills != b.Kills ? b.Kills.CompareTo(a.Kills) : a.Id.CompareTo(b.Id));
            return "<color=#cccccc>Kills:</color>  " + string.Join("   ", list.ConvertAll(a => $"<color=#{Visuals.TeamColor(a.Team).Lightened(0.35f).ToHtml(false)}>{a.Name}: {a.Kills}</color>"));
        }

        // ------------------------------------------------------------------ flight HUD

        private HudView _view = new HudView();

        /// <summary>The flight HUD of <paramref name="view"/>: the player's own, or in the debrief the followed jet's.</summary>
        private void DrawFlightHud(HudView view)
        {
            _view = view;
            if (view.Jumped)
            {
                _missileBars.Clear();
                _donutSpan.Clear();
                _lockOnMeShown = view.Me.LockOnMe;
            }
            var w = view.World;
            var me = view.Me;

            DrawTeamStatus(w);
            DrawFieldStatus(w);
            if (w.Airfield != null) DrawRound(w);
            DrawFeed();
            if (view.Live && Root.Client != null && Root.Client.State == OnlineClient.Status.Reconnecting)
                Text(R(0, H * 0.3f, W, 40 * _scale), $"<color=#ffcc66>Lost the host, reconnecting… {Root.Client.ReconnectSecondsLeft:0} s</color>", _labelCenter);
            if (view.Live && Root.Net != null)
                Text(R(0, H - 26 * _scale, W, 22 * _scale), // bottom edge: the top is the score and the feed
                    $"{GameRoot.NetPlaytest.Label} · round trip {Root.Net.RoundTrip * 1000f:0} ms", _small.With(Amber).Centered());

            if (!me.Alive)
            {
                var st = Root.SpectateTarget;
                Text(R(0, H - 90 * _scale, W, 30 * _scale), $"<color=#ff8866>Shot down: {me.DeathCause}</color>", _labelCenter);
                Text(R(0, H - 60 * _scale, W, 30 * _scale),
                    $"<color=white>Spectating {(st != null ? w.FreeForAll ? st.Name : $"{World.TeamName(st.Team)} {st.Name}" : "-")} · {InputReader.Prompt(Bind.NextJet)}: next · {InputReader.Prompt(Bind.Map)}: large TSD · {InputReader.Prompt(Bind.TimeWarp)}: speed ×{(Root.TimeScale > 1 ? 1 : 4)}</color>", _labelCenter);
                if (_view.TsdLarge && TsdSpectated(w) is { } centre) DrawTsd(w, centre);
                else DrawContactsFor(st ?? me);
                return;
            }

            Vector3 mePos = Root.InterpPosition(me);
            Quaternion meRot = Root.InterpRotation(me);

            Vector3 nose = mePos + meRot * Vector3.Forward * _view.AimRange;
            bool noseOn = Project(nose, out var nosePt);
            if (noseOn && !view.TsdLarge && view.HitMarker) Circle(nosePt, 20 * _scale, Colors.White, 3);

            if (!_view.TsdLarge) // enlarged, the TSD covers where these are drawn
            {
                DrawContactsFor(me);
                DrawFieldMark(w, me);
                DrawDesignationArrow(me);
                DrawLockMeter(w, me, noseOn ? nosePt : new Vector2(W, H) / 2f);
                DrawGunPipper(w, me, mePos);
                DrawBombMark(w, me, mePos);
            }
            DrawLockArc(me);
            DrawStores(me);
            DrawTsd(w, me);
            DrawWarnings(w, me);
            // Close enough to a teammate that the ground radar shows us as one (owner's ask, 2026-12-22), or tight enough that a jet's does too. A missile warning takes its place.
            if (me.FormationSize > 1 && me.Incoming == null)
                Text(R(0, (FlightHud.TapeBottom + 6f) * _scale, W, 24 * _scale), me.TightSize > 1 ? "IN TIGHT FORMATION" : "IN FORMATION", _labelCenter.With(TsdFriend));
            if (view.Toast != null) Text(R(0, H * 0.62f, W, 40 * _scale), view.Toast, _big.With(view.ToastColor));
            if (_showHelp && view.Live) DrawHelp(me);
        }

        /// <summary>Enemies off screen get a chevron out to this distance (NM; on the F1 menu's Speed donut page).</summary>
        public static float ChevronWithinNm = 2f;

        private void DrawContactsFor(Aircraft viewer)
        {
            var w = _view.World;
            var cam = Root.Cam;
            int designated = viewer == _view.Me ? _view.DesignatedId : -1;
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == viewer) continue;
                bool friendly = a.Team == viewer.Team;
                bool known = friendly || viewer.KnownContacts.Contains(a.Id);
                if (!known) continue;
                Vector3 p = Root.InterpPosition(a);
                float dist = p.DistanceTo(Root.InterpPosition(viewer));
                bool onScreen = Project(p, out var sp);
                Color col = Visuals.TeamColor(a.Team);

                if (a.Id == designated && !onScreen) continue; // the arrow round the nose points to it (DrawDesignationArrow)
                if (onScreen)
                {
                    if (friendly)
                    {
                        Diamond(sp, 7 * _scale, col);
                        Text(R(sp.X + 18 * _scale, sp.Y - 8 * _scale, 260 * _scale, 20 * _scale), a.Name, _small.With(col));
                    }
                    else DrawSpeedDonut(a, sp, dist, a.Id == designated, col); // speed as a ring, distance as its size, no numbers (owner's picks, 2026-12-19 to 23)
                }
                else if (!friendly && dist <= ChevronWithinNm * Conv.NauticalMile)
                {
                    // A chevron pointing toward the enemy, one size, and none for one too far off to matter (owner's ask, 2026-12-23).
                    Vector3 local = cam.GlobalTransform.AffineInverse() * p;
                    Vector2 dir = new Vector2(local.X, -local.Y).Normalized();
                    var center = new Vector2(W / 2f, H / 2f);
                    float r = Mathf.Min(W, H) * 0.42f;
                    float s = 11 * _scale;
                    Chevron(center + dir * (r + s / 2f), dir, col, s * 1.3f, s, 3.5f * _scale);
                }
            }
        }

        /// <summary>
        /// An arrow on a ring round the middle of the screen pointing to the designated enemy, whenever it is off screen or
        /// more than <see cref="ArrowFromDeg"/> off the nose. The way to turn to find it.
        /// </summary>
        private void DrawDesignationArrow(Aircraft me)
        {
            if (_view.DesignatedPoint is not { } p) return;
            float off = Mathf.RadToDeg(SimMath.Angle(me.Forward, p.S() - me.Position));
            bool onScreen = Project(p, out _);
            var c = new Vector2(W / 2f, H / 2f);
            float r = 190 * _scale, size = 16 * _scale;
            if (_view.Padlock && onScreen)
            {
                // The view is on it, so an arrow from the middle means nothing: say how far the nose has to come round.
                if (_view.DesignationLost) Text(R(c.X - 180 * _scale, c.Y + r, 360 * _scale, 22 * _scale), "LOST", _small.With(Designator).Centered());
                return;
            }
            if (onScreen && off < ArrowFromDeg && !_view.DesignationLost) return;
            Vector3 local = Root.Cam.GlobalTransform.AffineInverse() * p;
            var dir = new Vector2(local.X, -local.Y);
            dir = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector2.Down; // dead astern: point down, "pull"
            var n = new Vector2(-dir.Y, dir.X);
            var tip = c + dir * (r + size);
            var bas = c + dir * r;
            DrawColoredPolygon(new[] { tip, bas + n * size * 0.7f, bas - n * size * 0.7f }, Designator);
            DrawLine(c + dir * (r - 28 * _scale), bas, new Color(Designator, 0.6f), 2f, true);
            if (!_view.DesignationLost) return; // its range is on the TSD (owner's ask, 2026-12-22)
            var label = c + dir * (r + size + 22 * _scale);
            Text(R(label.X - 60 * _scale, label.Y - 11 * _scale, 120 * _scale, 22 * _scale), "LOST", _small.With(Designator).Centered());
        }

        private const float ArrowFromDeg = 30f;

        /// <summary>
        /// The lock meter, under the designated enemy's ring. No seeker box and no words about the lock (owner's ask,
        /// 2026-12-23): the meter and the tones carry it. Only an empty rail is worth a word, when a shot is refused.
        /// </summary>
        private void DrawLockMeter(World w, Aircraft me, Vector2 nosePt)
        {
            bool bombing = World.Hostile(w.GetGround(_view.DesignatedId), me.Team);
            if (_view.ShotRefused && (bombing ? me.Bombs : me.Missiles) <= 0)
                Text(R(nosePt.X - 200 * _scale, nosePt.Y + 30 * _scale, 400 * _scale, 36 * _scale), bombing ? "NO BOMBS" : "NO MISSILES", _big.With(Warn));
            var t = w.Get(me.LockTargetId);
            // On the contact that stands for its group: a meter beside it would give the others away.
            if (t == null || !t.Alive) return;
            var p3 = Root.InterpPosition(w.Get(me.ContactId(t.Id)));
            if (!Project(p3, out var p)) return;
            float ring = DonutSize.Radius(p3.DistanceTo(Root.InterpPosition(me)));
            DrawLockBar(me, new Vector2(p.X, p.Y + (Mathf.Max(ring + 11, 15) + 12) * _scale)); // clear of the ring's brackets
        }

        /// <summary>The lock we have on it, which a shot fired now would carry: plain red (owner, 2026-12-24).</summary>
        private void DrawLockBar(Aircraft me, Vector2 at) => Bar(R(at.X - 60 * _scale, at.Y, 120 * _scale, 7 * _scale), me.Lock / Mathf.Max(WeaponDefs.Lock.Max, 1f), Warn);

        /// <summary>
        /// Lead pip on the nearest enemy in gun range, or on the airfield when that is what is designated: where the nose has to point for rounds fired now to meet it.
        /// It allows for drag, drop and the target's turn.
        /// </summary>
        private void DrawGunPipper(World w, Aircraft me, Vector3 mePos)
        {
            SVec3 aim;
            float good = 1200f, off = Mathf.DegToRad(0.6f); // near enough, and close enough on, for the pip to go green
            if (HudView.GunField(w, me, _view.DesignatedId, out float best) is { } g)
            {
                aim = Gunnery.Aim(me.Position + me.Forward * 8f, me.Velocity, g.AimPoint, g.Velocity, SVec3.Zero, out _);
                good = 1800f;
                off = Mathf.Atan(0.6f * g.Radius / Mathf.Max(best, 1f));
            }
            else if (HudView.GunTarget(w, me, out best) is { } t) aim = Gunnery.Aim(me, t, out _);
            else return;
            if (Project(mePos + aim.G() * _view.AimRange, out var pp))
            {
                bool on = SimMath.Angle(me.Forward, aim) < off && best < good;
                Color c = me.GunOverheated || me.Rounds == 0 ? Colors.Gray : on ? HudGreen : Amber;
                Circle(pp, 10 * _scale, c, 2);
                Fill(R(pp.X - 1, pp.Y - 1, 3, 3), c);
            }
        }

        /// <summary>Bottom left: missiles, bombs for an attacker of the base, flares, gun. No hull bar (owner's ask, 2026-12-21).</summary>
        private void DrawStores(Aircraft me)
        {
            bool bomber = _view.World.Airfield is { } field && field.Team != me.Team;
            int cols = bomber ? 4 : 3, next = 1;
            float col = 110 * _scale, bw = cols * col, x = 20 * _scale, y = H - 92 * _scale;
            Fill(R(x, y, bw, 72 * _scale), new Color(0, 0, 0, 0.35f));

            void Count(int i, int n, string label, Color c)
            {
                Text(R(x + i * col, y + 4 * _scale, col, 42 * _scale), n.ToString(), _count.With(c));
                Text(R(x + i * col, y + 46 * _scale, col, 18 * _scale), label, _small.With(c).Centered());
            }
            Count(0, me.Missiles, "MISSILES", me.Missiles <= 0 ? Warn : HudGreen);
            if (bomber) Count(next++, me.Bombs, me.Bombs == 1 ? "BOMB" : "BOMBS", me.Bombs <= 0 ? Warn : HudGreen);
            Count(next++, me.Flares, "FLARES", me.Flares <= 0 ? Warn : me.Flares <= 40 ? Amber : HudGreen);
            Color gun = me.GunOverheated || me.Rounds == 0 ? Warn : me.GunHeat > 0.7f ? Amber : HudGreen;
            string gunText = me.Rounds == 0 ? "EMPTY" : me.GunOverheated ? "HOT" : me.Rounds > 0 ? $"GUN {me.Rounds}" : "GUN";
            Text(R(x + next * col, y + 4 * _scale, col, 42 * _scale), gunText, _labelCenter.With(gun));
            Bar(R(x + next * col + 12 * _scale, y + 48 * _scale, col - 24 * _scale, 10 * _scale), me.GunHeat, gun);
        }

        /// <summary>What the bar of each missile on us last showed, and the chunks breaking off it (for the white blocks).</summary>
        private sealed class MissileBarState
        {
            public float Last = -1f, Pending, Seen;
            public float ShownAge, ShownLock; // when the bar first showed: where the time marker starts
            public readonly System.Collections.Generic.List<(float From, float To, float Born)> Chunks = new();
        }
        private readonly System.Collections.Generic.Dictionary<int, MissileBarState> _missileBars = new();

        /// <summary>
        /// One missile's lock bar: the fill is its lock now, each chunk taken off breaks away white with its size and
        /// fades, what our heat feeds it shows as a red edge, and a white marker, the time left, runs down the bar
        /// with it, from the lock the missile first showed to 0 at impact: the fill short of the marker is on pace to be gone in time.
        /// </summary>
        private void DrawIncomingBar(Missile m, Aircraft me, Rect2 bar)
        {
            var th = WeaponDefs.Lock;
            float full = th.Max, now = Now;
            if (!_missileBars.TryGetValue(m.Id, out var st)) _missileBars[m.Id] = st = new MissileBarState { ShownAge = m.Age, ShownLock = m.Lock };
            st.Seen = now;
            if (m.Warned is { } warned) (st.ShownAge, st.ShownLock) = warned;
            float cur = Mathf.Max(m.Lock, 0f);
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
            if (me.Heat > 1.02f)
            {
                float feed = th.HeatFeed * (me.Heat - 1f); // a second's worth
                Fill(R(X(cur), bar.Position.Y - 2, X(cur + feed) - X(cur), bar.Size.Y + 4), new Color(1f, 0.2f, 0.1f, 0.35f + 0.2f * Mathf.Sin(now * 12f))); // never as solid as the lock: its edge is read against the marker
            }
            foreach (var c in st.Chunks)
            {
                float age = (now - c.Born) / 1.2f, a = 1f - age;
                var r = R(X(c.From), bar.Position.Y - 4 * age * _scale, Mathf.Max(X(c.To) - X(c.From), 2f), bar.Size.Y);
                Fill(r, new Color(1, 1, 1, 0.9f * a));
                Text(R(r.Position.X, r.Position.Y - 16 * _scale, Mathf.Max(r.Size.X, 30 * _scale), 14 * _scale), $"-{c.To - c.From:0}", _small.With(new Color(1, 1, 1, a)));
            }
            // The clock runs right to left like the lock (owner's ask, 2026-12-22): impact is the bar's left end.
            float tti = m.TimeToImpact(me);
            if (tti < 99f)
            {
                float mx = X(m.LockPace(tti, st.ShownAge, st.ShownLock));
                Fill(R(mx - 1.5f, bar.Position.Y - 5 * _scale, 3, bar.Size.Y + 10 * _scale), Colors.White);
            }
        }

        private void DrawWarnings(World w, Aircraft me)
        {
            bool flash = Mathf.PosMod(Now, 0.5f) < 0.3f;
            if (_missileBars.Count > 0)
            {
                var gone = new System.Collections.Generic.List<int>();
                foreach (var kv in _missileBars) if (Now - kv.Value.Seen > 2f) gone.Add(kv.Key);
                foreach (int id in gone) _missileBars.Remove(id);
            }
            float cy = (FlightHud.TapeBottom + 34f) * _scale; // under the heading tape
            if (me.Incoming != null)
            {
                if (flash) MasterWarning(R(W / 2f - 150 * _scale, cy + 2 * _scale, 300 * _scale, 46 * _scale));
                Chevron(me.IncomingDirection, Warn, 26 * _scale);
                // One lock bar per missile homing on us, most urgent on top: get it to zero before the marker gets there.
                const int maxBars = 4;
                float barY = cy + 74 * _scale;
                for (int i = 0; i < Mathf.Min(me.AllIncoming.Count, maxBars); i++)
                {
                    var m = me.AllIncoming[i];
                    if (!_view.TsdLarge && Project(m.Position.G(), out var mp)) Diamond(mp, 9 * _scale, Warn);
                    var bar = R((W - 360 * _scale) / 2f, barY, 360 * _scale, 12 * _scale);
                    DrawIncomingBar(m, me, bar);
                    // Which way it is flying at us, our nose up: from dead astern it points up, from off the right wing left (owner, 2026-12-24).
                    Relative(me, me.Position - m.Position, out float along, out float right);
                    MissileIcon(new Vector2(bar.Position.X - 24 * _scale, bar.GetCenter().Y), new Vector2(right, -along).Angle(), 13 * _scale);
                    barY += 36 * _scale;
                }
                if (me.AllIncoming.Count > maxBars)
                {
                    Text(R(0, barY - 4 * _scale, W, 20 * _scale), $"+{me.AllIncoming.Count - maxBars} more", _labelCenter.With(Warn));
                    barY += 20 * _scale;
                }
                cy = barY + 4 * _scale; // no "break hard / flares" line under the bars (owner's ask, 2026-12-21): the bars say it
            }
            float vy = me.Velocity.Y;
            if (me.Clearance < 300f && vy < 0 || (vy < -1f && me.Clearance / -vy < 6f))
            {
                Text(R(0, cy, W, 40 * _scale), "PULL UP", _big.With(Warn));
                cy += 44 * _scale;
            }
            if (me.Speed < 85f)
            {
                Text(R(0, cy, W, 40 * _scale), "LOW SPEED", _big.With(Amber));
                cy += 44 * _scale;
            }
            // Owner, 2026-12-29: no countdown, no distance and no order to turn back; only this, for a moment, when one comes up near enough to matter. The TSD has the rest.
            if (SamSites.JustUp(w, me.Position, 2.5f)) Text(R(0, cy, W, 26 * _scale), "SAM site detected", _labelCenter.With(Amber));
        }

        private void DrawTeamStatus(World w)
        {
            int b = w.AliveCount(0), r = w.AliveCount(1);
            float t = w.Airfield != null ? Mathf.Max(0f, Mathf.Ceil(w.TimeLimit - w.Time)) : w.Time; // down to the carrier group; any other match has no time limit and counts up
            if (w.FreeForAll)
            {
                Text(R(0, 10 * _scale, W, 26 * _scale),
                    $"<color=white>{w.Aircraft.FindAll(a => a.Alive).Count} OF {w.Aircraft.Count} LEFT   {(int)t / 60}:{(int)t % 60:00}   KILLS {_view.Me.Kills}</color>", _labelCenter);
                return;
            }
            Text(R(0, 10 * _scale, W, 26 * _scale),
                $"<color=#7fa8ff>BLUE {b}</color>   <color=white>{(int)t / 60}:{(int)t % 60:00}</color>   <color=#ff7766>{r} RED</color>", _labelCenter);
        }

        private void DrawFeed()
        {
            float y = 10 * _scale;
            foreach (var line in _view.Feed)
            {
                Text(R(20 * _scale, y, 700 * _scale, 20 * _scale), $"<color=white>{line}</color>", _small);
                y += 18 * _scale;
            }
        }

        private void DrawHelp(Aircraft me)
        {
            string role = me.Missiles > 0 ? "Designate one and put the nose on them: the lock builds fastest close behind. Close in, put the nose on the pip and gun them."
                                          : "Out of missiles: close in and gun them. Keep your speed near the green mark.";
            float w = 520 * _scale;
            var style = _desc;
            style.Center = true;
            Text(R(W / 2f - w / 2f, H - 200 * _scale, w, 50 * _scale),
                $"<color=#dddddd><size={Px(12)}>{role}\n({InputReader.Prompt(Bind.Help)} hides this · {InputReader.Prompt(Bind.NextTarget)}: next target · {InputReader.Prompt(Bind.LookAtTarget)}: lock view on it · {InputReader.Prompt(Bind.Map)}: large TSD)</size></color>", style);
        }

        /// <summary>Flat offset split into ahead and right of the nose.</summary>
        private static void Relative(Aircraft me, SVec3 rel, out float fwd, out float right)
        {
            var f = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            fwd = SVec3.Dot(rel, f);
            right = rel.X * f.Z - rel.Z * f.X;
        }

        /// <summary>The master warning: red words in a red box (the owner's pick), dark behind so it reads on cloud.</summary>
        private void MasterWarning(Rect2 r)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.45f));
            Box(r, Warn, 3 * _scale);
            Text(r, "MASTER WARNING", _big.With(Warn));
        }

        /// <summary>A missile from above: <paramref name="heading"/> in radians, 0 to the right, clockwise.</summary>
        private void MissileIcon(Vector2 at, float heading, float size)
        {
            Vector2 P(float x, float y) => at + new Vector2(x, y).Rotated(heading) * size;
            void Fins(float x, float chord, float span) => DrawColoredPolygon(new[] { P(x + chord, 0), P(x, span), P(x, -span) }, Warn);
            DrawLine(P(-1.05f, 0), P(1.05f, 0), new Color(0, 0, 0, 0.5f), 0.6f * size, true);
            DrawLine(P(-1f, 0), P(0.75f, 0), Warn, 0.3f * size, true);
            DrawColoredPolygon(new[] { P(1.2f, 0), P(0.7f, 0.2f), P(0.7f, -0.2f) }, Warn);
            Fins(-1f, 0.7f, 0.62f);
            Fins(0.2f, 0.4f, 0.42f);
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
            Chevron(new Vector2(W / 2f, H / 2f) + d * (H * 0.30f), d, c, size, size, 4f);
        }

        /// <summary>An open arrowhead with its point at <paramref name="tip"/>, pointing along <paramref name="d"/>.</summary>
        private void Chevron(Vector2 tip, Vector2 d, Color c, float length, float half, float width)
        {
            var n = new Vector2(-d.Y, d.X);
            DrawPolyline(new[] { tip - d * length + n * half, tip, tip - d * length - n * half }, c, width, true);
        }

        private void Bar(Rect2 r, float v, Color c)
        {
            Fill(r, new Color(1, 1, 1, 0.15f));
            Fill(R(r.Position.X, r.Position.Y, r.Size.X * Mathf.Clamp(v, 0f, 1f), r.Size.Y), c);
        }

        private bool Project(Vector3 world, out Vector2 screen)
        {
            var cam = Root.Cam;
            screen = FromScreen(cam.UnprojectPosition(world));
            return !cam.IsPositionBehind(world) && screen.X >= 0 && screen.X <= W && screen.Y >= 0 && screen.Y <= H;
        }
    }
}
