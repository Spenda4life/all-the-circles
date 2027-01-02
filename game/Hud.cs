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

        /// <summary>The menu shows its Settings page instead of the front page (over the online pages too: a hosted game stays open under it).</summary>
        public bool SettingsOpen;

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
                if (_addressEdit.HasFocus()) { _addressTyped |= _addressEdit.Text != Root.JoinAddress; Root.JoinAddress = _addressEdit.Text; }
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

            if (!OnFrontPage) SettingsOpen = false; // a return to the menu lands on the front page
            if (Root.Phase != Phase.Join) _addressTyped = false;

            if (OnFrontPage && SettingsOpen)
            {
                // Enter does nothing here. Back (Backspace, B) goes back; Esc and Start open the menu (GameRoot.OpenMenu).
                if (InputReader.ActPressed(Bind.Back)) _pending = () => SettingsOpen = false;
            }
            else if (Root.Phase == Phase.Menu)
            {
                if (InputReader.ActPressed(Bind.Confirm)) Root.StartMatch();
            }
            else if ((_nameEdit?.HasFocus() ?? false) && InputReader.ActPressed(Bind.Confirm)) _nameEdit.ReleaseFocus(); // done typing: the next one flies
            else if (Root.DirectOpen && (_friendEdit?.HasFocus() ?? false) && InputReader.ActPressed(Bind.Confirm)) _pending = Root.ConnectDirect;
            else if (Root.Phase == Phase.Join)
            {
                if (InputReader.ActPressed(Bind.Confirm)) _pending = (_addressEdit?.HasFocus() ?? false) ? () => Root.JoinGame(Root.JoinAddress) : JoinPicked;
                else if (InputReader.ActPressed(Bind.Back) && (!Typing || InputReader.UsingPad)) _pending = Root.DirectOpen ? Root.OpenJoin : () => Root.LeaveOnline();
            }
            else if (Root.Phase == Phase.Lobby)
            {
                if (InputReader.ActPressed(Bind.Confirm) && Root.Server != null) _pending = Root.LaunchOnline;
            }
            else if (InputReader.ActPressed(Bind.Help)) _showHelp = !_showHelp;

            TickTsd();
            TickEdits();
            TickWidgets();
        }

        /// <summary>What the front menu is showing, for the --menu-dump check.</summary>
        public string MenuPageName => SettingsOpen ? "settings" : Root.Phase == Phase.Menu ? "front" : Root.Phase.ToString();

        /// <summary>The buttons of the last frame drawn (the --menu-dump check).</summary>
        public System.Collections.Generic.List<string> ButtonsDrawn => ButtonLog ??= new System.Collections.Generic.List<string>();

        private int Px(float size) => Mathf.RoundToInt(size * _scale);

        private void EnsureStyles()
        {
            // The front page is laid out for 1920x1080 and shrinks as a whole to fit a smaller window.
            _scale = OnFrontPage && !SettingsOpen ? Mathf.Max(0.3f, Mathf.Min(W / PageW, H / PageH)) : Mathf.Max(1f, H / 1080f);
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
                case Phase.Menu:
                case Phase.Join:
                case Phase.Lobby: if (SettingsOpen) DrawSettings(); else DrawFrontPage(); break;
                case Phase.Debrief: DrawDebrief(); break;
                default:
                    if (Root.World == null) return;
                    if (Root.KillCamPlaying) { DrawKillCam(); return; }
                    DrawFlightHud(Root.LiveView());
                    if (Root.Phase == Phase.Over && !Root.KillCamOn) DrawOver();
                    break;
            }
            if (OnFrontPage)
            {
                // A newer release is out: beside the Menu button, a click installs it (Updater).
                if (Updater.Line != null && !Updater.Busy) // while it downloads, the progress is beside the version instead
                {
                    var r = R(W - 702 * _scale, 28 * _scale, 460 * _scale, 48 * _scale);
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

        /// <summary>Settings: controls, the flight test, the dev menu, the build, and how to play (issue #154).</summary>
        private void DrawSettings()
        {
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
                $"<color=white>Lock</color>  Missiles lock only your designated target ({InputReader.Prompt(Bind.NextTarget)}). Holding your nose on them builds lock: fastest close in, with it dead ahead of you, seen from behind, on its burner; slowly from the side, from ahead or from far off. When the growl turns to a clear tone you can fire, not before. Past 4 NM it only growls. " +
                "The missile carries that lock and chases its target until the lock runs out. You keep yours for the next one.\n\n" +
                $"<color=white>Getting away</color>  A missile loses its lock by having to pull hard to follow you, so turn across its path when it is close. Flares take lock too: hold {InputReader.Prompt(Bind.Flares)} late, when it is about 1.5 s out, and pull hard while you do: flying straight they do little, with the override held twice as much. Hold it: the burst builds up while you do and ends when you let go, and each missile needs its own. " +
                "The arc under your own tail is red with the lock an enemy has on you. The orange line round it is your heat: the burner raises it, and it makes locks on you build faster and feeds missiles on their way.\n\n" +
                "<color=white>Hiding</color>  The ground radar looks 10 seconds in and every 45 seconds after. It misses you under 5,000 ft, and jets flying close together show as one.\n\n" +
                (InputReader.UsingPad
                    ? $"<color=white>Controls</color>  {Keybinds.FlyStickName}: pitch and roll · {Keybinds.ThrottleName}: power, then burner · {P(Bind.SlowDown)}: slow down · {Keybinds.LookStickName.ToLower()}: look · {P(Bind.ZoomIn)}/{P(Bind.ZoomOut)}: zoom · {P(Bind.LimiterOff)}: override (pull past the G limit) · {P(Bind.Gun)}: gun · {P(Bind.Missile)}: missile · {P(Bind.Flares)}: flares · {P(Bind.NextTarget)}: next target · {P(Bind.LookAtTarget)}: lock view on it · {P(Bind.Map)}: large TSD · {P(Bind.Pause)}: menu\n"
                    : $"<color=white>Controls</color>  {K(Bind.PitchDown)}/{K(Bind.PitchUp)}: pitch · {K(Bind.RollLeft)}/{K(Bind.RollRight)}: roll · {K(Bind.Burner)}: burner · {K(Bind.SlowDown)}: slow down · " +
                      $"{K(Bind.LimiterOff)}: override (pull past the G limit) · {(Keybinds.MouseLook ? "mouse" : "mouse look off")}: look · wheel: zoom · {K(Bind.Gun)}: gun · {K(Bind.Missile)}: missile · {K(Bind.Flares)}: flares · {K(Bind.NextTarget)}: next target · {K(Bind.LookAtTarget)}: lock view on it · " +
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
            float hw = bw / 2f - 4 * _scale;
            if (Button(R(rx, ry, hw, 40 * _scale), Root.InvertStick ? "Pitch: inverted" : "Pitch: pull back = climb", _buttonCenter, Root.InvertStick))
                Root.InvertStick = !Root.InvertStick;
            if (Button(R(rx + hw + 8 * _scale, ry, hw, 40 * _scale), $"Voice warnings: {VoiceClips.Names[VoiceClips.Choice]}", _buttonCenter, VoiceClips.Choice > 0))
                VoiceClips.Choice = (VoiceClips.Choice + 1) % VoiceClips.Names.Length;
            ry += 48 * _scale;
            if (Button(R(rx, ry, hw, 40 * _scale), ChaseCamera.InvertLookY ? "Look up/down: inverted" : "Look up/down: normal", _buttonCenter, ChaseCamera.InvertLookY))
                ChaseCamera.InvertLookY = !ChaseCamera.InvertLookY;
            if (Button(R(rx + hw + 8 * _scale, ry, hw, 40 * _scale), ChaseCamera.InvertLookX ? "Look left/right: inverted" : "Look left/right: normal", _buttonCenter, ChaseCamera.InvertLookX))
                ChaseCamera.InvertLookX = !ChaseCamera.InvertLookX;
            ry += 48 * _scale;
            bool simple = PlayerSettings.SimpleGraphics || Graphics.NoNormal, restart = Graphics.RestartNeeded && !Root.Online;
            string graphics = Graphics.NoNormal ? "Graphics: Simple (all this PC can run)" : simple ? "Graphics: Simple (for older PCs)" : "Graphics: Normal";
            if (Graphics.RestartNeeded && !restart) graphics += ", from the next start"; // a restart would close the game being hosted
            if (Button(R(rx, ry, restart ? hw : bw, 40 * _scale), graphics, _buttonCenter, simple) && !Graphics.NoNormal)
                PlayerSettings.SimpleGraphics = !PlayerSettings.SimpleGraphics;
            if (restart && Button(R(rx + hw + 8 * _scale, ry, hw, 40 * _scale), "<b>Restart now to apply</b>", _buttonCenter))
                _pending = () => Graphics.Restart(Root.GetTree());
            ry += 48 * _scale;
            if (Button(R(rx, ry, bw, 40 * _scale), "<b>Keybinds</b>", _buttonCenter)) _pending = Root.OpenKeybinds;
            ry += 56 * _scale;
            if (!Root.Online) // it is another scene: it would close the game being hosted
            {
                if (Button(R(rx, ry, bw, 40 * _scale), "<b>Flight test</b>", _buttonCenter)) _pending = Root.StartFlightTest;
                ry += 48 * _scale;
            }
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
                Text(R(0, H - 90 * _scale, W, 30 * _scale), $"<color=#ff8866>Shot down{(me.DeathCause != null ? $": {me.DeathCause}" : "")}</color>{(w.ComesBack(me) ? $"<color=white> · back in {Mathf.CeilToInt(Mathf.Max(me.RespawnAt - w.Time, 0f))}</color>" : "")}", _labelCenter);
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
            var gun = WeaponDefs.Gun;
            bool field = false;
            float good = gun.FarRange, off = Mathf.DegToRad(0.6f); // near enough, and close enough on, for the pip to go green
            if (HudView.GunField(w, me, _view.DesignatedId, out float best) is { } g)
            {
                aim = Gunnery.Aim(me.Position + me.Forward * 8f, me.Velocity, g.AimPoint, g.Velocity, SVec3.Zero, out _);
                good = 1800f;
                field = true;
                off = Mathf.Atan(0.6f * g.Radius / Mathf.Max(best, 1f));
            }
            else if (me.GunLock > 0f && w.Get(me.GunLockId) is { Alive: true } held)
            {
                aim = Gunnery.Aim(me, held, out _);
                best = SVec3.Distance(me.Position, held.Position);
            }
            else if (HudView.GunTarget(w, me, out best) is { } t) aim = Gunnery.Aim(me, t, out _);
            else return;
            if (!field)
            {
                off = Mathf.Max(off, me.GunLock * gun.AimHelp); // the auto aim takes the rounds the rest of the way
                good = Mathf.Min(good, 6f / Mathf.Max(gun.SpreadAt(me.GunLock), 1e-4f)); // green only where the cone is no wider than a jet, half a span each way
            }
            if (Project(mePos + aim.G() * _view.AimRange, out var pp))
            {
                bool on = SimMath.Angle(me.Forward, aim) < off && best < good;
                Color c = me.GunOverheated || me.Rounds == 0 ? Colors.Gray : on ? HudGreen : Amber;
                Circle(pp, 10 * _scale, c, 2);
                Fill(R(pp.X - 1, pp.Y - 1, 3, 3), c);
                if (field || me.GunLock <= 0f) return;
                // Brackets close in on the pip as the auto aim locks (owner's pick, 2026-12-30).
                bool locked = me.GunLock >= 1f && on;
                float half = Mathf.Lerp(44f, 15f, me.GunLock) * _scale, arm = half * 0.45f, wide = (locked ? 4f : 2.5f) * _scale;
                foreach (var k in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
                {
                    var corner = pp + k * half;
                    DrawLine(corner, corner - new Vector2(k.X * arm, 0), c, wide, true);
                    DrawLine(corner, corner - new Vector2(0, k.Y * arm), c, wide, true);
                }
                if (locked) DrawCircle(pp, 4 * _scale, c);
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
            // First, though, that nobody comes back any more: a site in the middle comes up the same moment.
            if (w.FreeForAll && w.Time >= SimConfig.RespawnsEnd && w.Time < SimConfig.RespawnsEnd + 4f) Text(R(0, cy, W, 26 * _scale), "No more respawns", _labelCenter.With(Amber));
            else if (SamSites.JustUp(w, me.Position, 2.5f)) Text(R(0, cy, W, 26 * _scale), "SAM site detected", _labelCenter.With(Amber));
        }

        private void DrawTeamStatus(World w)
        {
            int b = w.AliveCount(0), r = w.AliveCount(1);
            float t = w.Airfield != null ? Mathf.Max(0f, Mathf.Ceil(w.TimeLimit - w.Time)) : w.Time; // down to the carrier group; any other match has no time limit and counts up
            if (w.FreeForAll)
            {
                var me = _view.Me;
                Aircraft best = null; // of the others
                foreach (var a in w.Aircraft) if (a != me && (best == null || a.Kills > best.Kills)) best = a;
                string goal = w.Time < SimConfig.RespawnsEnd ? $"FIRST TO {SimConfig.KillsToWin}" : $"{w.Aircraft.FindAll(a => a.Alive || w.ComesBack(a)).Count} LEFT";
                Text(R(0, 10 * _scale, W, 26 * _scale),
                    $"<color=white>YOU: {me.Kills}   {(int)t / 60}:{(int)t % 60:00}   {goal}</color>   <color=#{Visuals.TeamColor(best.Team).Lightened(0.35f).ToHtml(false)}>{best.Name}: {best.Kills}</color>", _labelCenter);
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
