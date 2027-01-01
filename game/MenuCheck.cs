using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// --menu-dump[=DIR]: a scripted walk over every screen with injected keys (tools/smoke-menu.sh). On each, Esc must open
    /// the menu, with Quit game on it, and Esc again must close it with the screen as it was. It also uses the menu to
    /// restart, to leave and, last, to quit. Prints what each page offers, saves a picture of each menu to DIR (not with
    /// --headless), and exits 1 on the first thing wrong. It sits beside the game's scene, as the flight test replaces that.
    /// </summary>
    public partial class MenuCheck : Node
    {
        public static bool Ran;
        public GameRoot Game;
        public string Dir;
        private Hud _hud;
        private int _shot;

        private sealed class Failed : Exception { public Failed(string m) : base(m) { } }

        public override async void _Ready()
        {
            Ran = true;
            try { await Walk(); }
            catch (Exception e) { GD.Print($"[menu] FAIL: {(e is Failed ? e.Message : e.ToString())}"); GetTree().Quit(1); }
        }

        private static void Need(bool ok, string what) { if (!ok) throw new Failed(what); }

        private async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

        private async Task Press(Key key)
        {
            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
                await Frames(4);
            }
        }

        private async Task Until(Func<bool> ready, string what, double seconds = 30)
        {
            double end = Time.GetTicksMsec() / 1000.0 + seconds;
            while (!ready()) { Need(Time.GetTicksMsec() / 1000.0 < end, $"timed out: {what}"); await Frames(1); }
        }

        private void Save(string name)
        {
            if (string.IsNullOrEmpty(Dir)) return;
            DirAccess.MakeDirRecursiveAbsolute(Dir);
            GetViewport().GetTexture().GetImage().SavePng($"{Dir}/{_shot++:00}-{name}.png");
        }

        private static MasterMenu MenuOf(Node scene) => scene.FindChildren("*", "", true, false).OfType<MasterMenu>().First();
        private MasterMenu Menu => MenuOf(Game);

        /// <summary>Esc opens the menu on this screen and closes it again, leaving the screen as it was.</summary>
        private async Task Screen(string name, params string[] lines)
        {
            string page = _hud.MenuPageName;
            bool large = Game.TsdLarge;
            await Press(Key.Escape);
            Need(Game.MenuOpen && Menu.Visible, $"Esc on {name} did not open the menu");
            string on = string.Join(" | ", Menu.Items.Select(i => i.Label));
            GD.Print($"[menu] Esc on {name}: {on}");
            foreach (string l in lines.Append("Keybinds").Append("Quit game")) Need(on.Contains(l), $"no '{l}' on the menu over {name}");
            Save(name);
            await Press(Key.Escape);
            Need(!Game.MenuOpen && !Menu.Visible, $"Esc did not close the menu over {name}");
            Need(_hud.MenuPageName == page && Game.TsdLarge == large, $"the menu over {name} left it on {_hud.MenuPageName}");
        }

        /// <summary>Opens the menu and picks the line starting with <paramref name="label"/>, by Down and Enter.</summary>
        private async Task Pick(string label)
        {
            await Press(Key.Escape);
            int at = Menu.Items.ToList().FindIndex(i => i.Label.StartsWith(label));
            Need(at >= 0, $"no '{label}' to pick on {_hud.MenuPageName}");
            for (int i = 0; i < at; i++) await Press(Key.Down);
            await Press(Key.Enter);
        }

        private async Task Wheel(MouseButton way)
        {
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = way, Pressed = true });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = way, Pressed = false });
            await Frames(4);
        }

        /// <summary>The wheel moves the camera in flight, not under the large TSD, and the distance is saved. Put back after.</summary>
        private async Task Zoom()
        {
            float was = CameraTuning.Distance;
            await Wheel(MouseButton.WheelDown);
            Need(CameraTuning.Distance > was, "the wheel did not move the camera back");
            float set = CameraTuning.Distance;
            Game.SetTsdLarge(true);
            await Wheel(MouseButton.WheelDown);
            Need(CameraTuning.Distance == set, "the wheel moved the camera under the large TSD");
            Game.SetTsdLarge(false);
            float Saved()
            {
                var f = new ConfigFile();
                return f.Load("user://settings.cfg") == Error.Ok ? f.GetValue("settings", "camera_distance", 0f).AsSingle() : 0f;
            }
            await Until(() => Mathf.IsEqualApprox(Saved(), set), "the camera distance to be saved");
            CameraTuning.SetDistance(was);
            GD.Print($"[menu] wheel: camera {was:0.0} m to {set:0.0} m, saved");
        }

        private async Task Type(string text)
        {
            foreach (char c in text)
            {
                var key = c == '\n' ? Key.Enter : (Key)char.ToUpperInvariant(c);
                foreach (bool down in new[] { true, false })
                {
                    Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Unicode = c == '\n' ? 0 : c, Pressed = down });
                    await Frames(2);
                }
            }
        }

        private async Task CtrlEnter()
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.Enter, PhysicalKeycode = Key.Enter, CtrlPressed = true, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.Enter, PhysicalKeycode = Key.Enter, CtrlPressed = true, Pressed = false });
            await Frames(4);
        }

        /// <summary>
        /// "Send feedback" over a match: letters that are controls only type, a note outlives a refusal and the box closing, and
        /// it arrives with what was happening. The relay is one made here, or --feedbackurl's.
        /// </summary>
        private async Task SendFeedback()
        {
            Feedback.RelayUrl = "http://127.0.0.1:9/"; // nobody there
            string given = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--feedbackurl="))?[14..];
            using var relay = new System.Net.HttpListener();
            float t = Game.World.Time;
            await Pick("Send feedback");
            var box = Menu.Feedback;
            Need(box.IsOpen, "Send feedback did not open the box");
            const string note = "map mission\nrecording is fun";
            await Type(note);
            await Press(Key.F1);
            await Press(Key.Up);
            await Press(Key.Tab);
            await Press(Key.Backspace);
            Need(box.IsOpen && Game.MenuOpen && !Game.DevOpen && !Game.TsdLarge, "a key typed in the note did something else");
            await CtrlEnter();
            await Until(() => !FeedbackBox.Sending, "the note to fail");
            Need(box.Status.StartsWith("Not sent"), $"a note nobody took says '{box.Status}'");
            Save("feedback-not-sent");
            await Press(Key.Escape);
            Need(!box.IsOpen && Game.MenuOpen && Menu.Visible, "Esc in the box did not go back to the menu");
            await Press(Key.Escape);
            Need(!Game.MenuOpen, "Esc did not close the menu after the box");

            Task<System.Net.HttpListenerContext> arrives = null;
            if (given != null) Feedback.RelayUrl = given;
            else
            {
                Feedback.RelayUrl = $"http://127.0.0.1:{48100 + System.Environment.ProcessId % 1000}/";
                relay.Prefixes.Add(Feedback.RelayUrl);
                relay.Start();
                arrives = relay.GetContextAsync();
            }
            await Pick("Send feedback");
            Save("feedback");
            await CtrlEnter();
            if (arrives != null)
            {
                await Until(() => arrives.IsCompleted, "the note to arrive");
                string got = new System.IO.StreamReader(arrives.Result.Request.InputStream).ReadToEnd();
                arrives.Result.Response.StatusCode = 201;
                arrives.Result.Response.Close();
                using var json = System.Text.Json.JsonDocument.Parse(got);
                string text = json.RootElement.GetProperty("note").GetString(), details = json.RootElement.GetProperty("details").GetString();
                Need(text.Replace("\n", "") == note.Replace("\n", "") && text.Contains('\n'), $"the note arrived as '{text}'");
                Need(details.Contains("flying") && details.Contains("4v4, 7 medium bots"), $"the details were '{details}'");
                GD.Print($"[menu] feedback arrived: {details}");
            }
            await Until(() => !FeedbackBox.Sending, "the note to be sent");
            await Frames(10);
            Need(box.Status.StartsWith("Sent") && box.Note == "", $"after sending the box says '{box.Status}' over '{box.Note}'");
            Save("feedback-sent");
            await Press(Key.Escape);
            await Press(Key.Escape);
            Need(!Game.MenuOpen && Game.World.Time - t < 5f, "the match went on under the box");
            Feedback.RelayUrl = "";
        }

        private void Buttons(string page)
        {
            GD.Print($"[menu] {page}: {string.Join(" | ", _hud.ButtonsDrawn)}");
            Need(_hud.ButtonsDrawn.Count > 0, $"nothing drawn on {page}");
        }

        /// <summary>Connecting without port forwarding, on the join screen or in the host's lobby: it takes no home-network address.</summary>
        private async Task Direct(string name, string line)
        {
            Game.OpenDirect();
            await Frames(60); // the lookup answers, when --stun names a server that does
            Save(name);
            Buttons(name);
            Need(Game.DirectOpen && _hud.ButtonsDrawn.Contains("Connect"), $"no Connect on {name}");
            Game.FriendAddress = "192.168.1.5:47800";
            Game.ConnectDirect();
            Need(Game.DirectNote != null && Game.Client == null && Game.DirectSocket.Punch == null, $"{name} took a home-network address");
            await Screen(name, line);
            Need(Game.DirectOpen, $"the menu closed {name}");
        }

        private async Task Hold(Key key, bool down)
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
            await Frames(4);
        }

        /// <summary>In a match that goes on under the menu: the pull and the burner stay, and nothing pressed there reaches the jet.</summary>
        private async Task HandsOff()
        {
            var p = Game.Pilot;
            foreach (var k in new[] { Key.S, Key.Space, Key.A, Key.E }) await Hold(k, true);
            Need(p.Stick.Pitch == 1f && p.Stick.Throttle == 1f && p.Stick.Roll == -1f && p.FlaresHeld, "the keys did not fly the jet");
            await Press(Key.Escape);
            foreach (var k in new[] { Key.S, Key.Space, Key.A, Key.E }) await Hold(k, false);
            void Same(string when) => Need(p.Stick.Pitch == 1f && p.Stick.Throttle == 1f && p.Stick.Roll == 0f && !p.FlaresHeld && !p.GunHeld && !p.FireMissilePressed && (p.FlyOn || p.HoldCourse),
                $"{when}: pitch {p.Stick.Pitch} throttle {p.Stick.Throttle} roll {p.Stick.Roll} flares {p.FlaresHeld} fly on {p.FlyOn}");
            Same("under the menu");
            foreach (var k in new[] { Key.W, Key.D, Key.C, Key.E, Key.Shift, Key.Tab, Key.V, Key.M }) { await Hold(k, true); Same($"{k} under the menu"); await Hold(k, false); }
            Need(!Game.TsdLarge && Game.DesignatedId < 0, "a key under the menu did something in the fight");
            await Press(Key.Escape);
            await Pick("Keybinds");
            foreach (var k in new[] { Key.F1, Key.R, Key.G })
            {
                Keybinds.BeginCapture(Bind.Missile, 1);
                await Press(k);
                Need(Keybinds.Get(Bind.Missile, 1).Key == k && Menu.Binds.IsOpen && !Game.DevOpen && !Game.Pilot.FireMissilePressed, $"binding {k} in a match did something else");
            }
            Save("hosting-keybinds");
            await Press(Key.Escape);
            Need(Game.MenuOpen && !Menu.Binds.IsOpen, "Esc on Keybinds did not go back to the menu");
            await Press(Key.Escape);
            await Frames(4);
            Need(Game.Phase == Phase.Playing && !p.FlyOn && !p.HoldCourse && p.Stick.Pitch == 0f, "the player did not get the jet back");
            Keybinds.ResetAll();
            GD.Print("[menu] hands off: the jet flies on under the menu, and keys bound there do nothing else");
        }

        /// <summary>A keybinds file from when Slow down was on D-pad left, or put on LB, gets it on X; another button stays.</summary>
        private static void OldBrake()
        {
            const string path = "user://keybinds.cfg";
            void Is(string file, PadButton brake, PadButton limiter)
            {
                using (var f = FileAccess.Open(path, FileAccess.ModeFlags.Write)) f.StoreString(file);
                Keybinds.Reload();
                var (b, l) = (Keybinds.PadOf(Bind.SlowDown), Keybinds.PadOf(Bind.LimiterOff));
                Need(b == brake && l == limiter, $"'{file.Replace('\n', ' ')}' gave slow down {b}, limiter off {l}");
            }
            Is("SlowDown=Key:C,,Pad:DpadLeft\nLimiterOff=Key:Shift,,Pad:LB\n", PadButton.X, PadButton.LB);
            Is("SlowDown=Key:C,,Pad:LB\nLimiterOff=Key:Shift,,\n", PadButton.X, PadButton.LB);
            Is("SlowDown=Key:C,,Pad:R3\n", PadButton.R3, PadButton.LB);
            Is("SlowDown=Key:C,,Pad:DpadLeft\nMissile=Mouse:Right,,Pad:X\n", PadButton.DpadLeft, PadButton.LB);
            Is("SlowDown=Key:C,,Pad:LB\nLimiterOff=Key:Shift,,\n~BrakeOnX=Yes\n", PadButton.LB, PadButton.None);
            Keybinds.ResetAll();
            Need(Keybinds.PadOf(Bind.SlowDown) == PadButton.X, "slow down is not on X by default");
        }

        private async Task Walk()
        {
            _hud = Game.FindChildren("*", "", true, false).OfType<Hud>().First();
            _ = _hud.ButtonsDrawn;
            await Frames(10);

            Buttons("front");
            Need(Game.Music.Current == Music.Track.Menu, "no menu music on the front page");
            foreach (string b in new[] { "Local", "Host", "Join", "Dogfight", "Attack and Defend", "Free for All", "FLY  (Enter)" }) Need(_hud.ButtonsDrawn.Contains(b), $"no '{b}' on the front page");
            Need(!_hud.ButtonsDrawn.Contains("Settings") && !_hud.ButtonsDrawn.Contains("Quit"), "Settings and Quit are the Esc menu's");
            Save("front-page");
            await Screen("front", "Settings", "Send feedback");
            Game.FreeForAll = 6;
            await Frames(4);
            Need(_hud.ButtonsDrawn.Contains("8") && !_hud.ButtonsDrawn.Contains("4v4"), "the free-for-all must swap the team sizes for its own");
            Save("front-page-free-for-all");
            Game.FreeForAll = 0;
            await Pick("Settings");
            await Frames(4);
            Buttons("settings");
            await Press(Key.Enter);
            Need(_hud.MenuPageName == "settings", "Enter on Settings left it");
            await Screen("settings", "Main menu");
            foreach (var close in new[] { Key.Backspace, Key.Escape })
            {
                Game.OpenKeybinds();
                await Frames(4);
                Keybinds.BeginCapture(Bind.Gun, 1);
                await Press(Key.Escape);
                Need(Keybinds.Capturing == null && Menu.Binds.IsOpen, "Esc while binding a key must only cancel that");
                await Press(close);
                Need(!Menu.Binds.IsOpen && !Game.MenuOpen && _hud.MenuPageName == "settings", $"{close} on Keybinds did not go back to Settings");
            }
            OldBrake();
            await Press(Key.Backspace);
            Need(_hud.MenuPageName == "front", "Backspace on Settings did not go back to the front page");
            Need(Game.World == null, "a match started");

            Game.OpenJoin();
            await Frames(10);
            Buttons("join");
            Save("join-page");
            await Screen("join", "Settings");
            await Direct("join-direct", "Settings");
            Game.HostGame();
            Need(Game.Phase == Phase.Lobby, $"could not host: {Game.NetMessage}");
            await Frames(10);
            Buttons("lobby");
            Need(_hud.ButtonsDrawn.Contains("FLY  (Enter)"), "no FLY in the host's lobby");
            Save("host-page");
            await Screen("lobby", "Stop hosting", "Settings");
            await Pick("Settings");
            Need(_hud.MenuPageName == "settings" && Game.Server != null, "Settings over the lobby");
            await Press(Key.Enter);
            Need(Game.Phase == Phase.Lobby, "Enter on Settings launched the match");
            await Press(Key.Backspace);
            Need(_hud.MenuPageName == "Lobby" && Game.Server != null, "Backspace on Settings did not go back to the lobby");
            await Direct("lobby-direct", "Stop hosting");
            Game.CloseDirect();
            await Pick("Keybinds");
            Need(Menu.Binds.IsOpen, "no Keybinds page in the lobby");
            Save("lobby-keybinds");
            Game.LaunchOnline();
            await Frames(10);
            Need(Menu.Binds.IsOpen && Game.Phase == Phase.Paused && Game.Pilot.FlyOn, "a launch must not take the Keybinds page away");
            await Press(Key.Backspace);
            await Press(Key.Escape);
            Need(Game.Phase == Phase.Playing, "the match did not take over after the Keybinds page");
            await HandsOff();
            await Press(Key.Escape);
            float t = Game.World.Time;
            await Until(() => Game.World.Time > t, "a hosted match must go on under the menu");
            Save("hosting");
            await Press(Key.Escape);
            await Pick("End match");
            Need(Game.Phase == Phase.Lobby, "End match did not go back to the lobby");
            await Pick("Stop hosting");
            Need(Game.Phase == Phase.Menu && !Game.Online, "Stop hosting did not go back to the menu");

            Game.StartMatch();
            await Until(() => Game.World.Time > 1f, "the match to run");
            Need(Game.Music.Current == Music.Track.None, "music during a match");
            await Zoom();
            await Screen("flying", "Resume", "Restart match", "Main menu");
            await Press(Key.Escape);
            t = Game.World.Time;
            await Frames(10);
            Need(Game.World.Time == t, "the match did not stop under the menu");
            await Press(Key.F1);
            Need(Game.DevOpen, "F1 did not open the sliders from the menu");
            await Press(Key.Escape);
            Need(!Game.DevOpen && Game.MenuOpen, "Esc on the sliders did not lead to the menu");
            await Press(Key.Escape);
            await SendFeedback();
            var before = Game.World;
            await Pick("Restart match");
            Need(Game.Phase == Phase.Playing && Game.World != before, "Restart did not start a new match");
            Game.SetTsdLarge(true);
            await Screen("large-tsd", "Restart match");
            Game.SetTsdLarge(false);
            Game.Player.Alive = false;
            await Frames(4);
            await Screen("spectating", "Restart match", "Main menu");
            await Pick("Restart match");
            Need(Game.Phase == Phase.Playing && Game.Player.Alive, "Restart did not put a dead player back in a match");
            await Until(() => Game.World.Time > 3f, "the next match to run");

            Game.World.TimeLimit = Game.World.Time;
            await Until(() => Game.Phase == Phase.Over, "the match to end");
            await Screen("results", "Restart match", "Main menu");
            Game.OpenMatchDebrief();
            await Until(() => Game.DebriefView.State == DebriefScreen.Status.Ready, "the debrief");
            await Frames(10);
            var p = Game.DebriefView.Player;
            Need(!p.ShowValues && !p.ShowLog && !p.ShowEm, "the debrief must open with its panels off");
            Need(Game.Music.Current == Music.Track.None, "music over the debrief");
            Save("debrief-opens");
            p.Seek(0f);
            p.Play();
            await Screen("debrief", "Restart match", "Leave the debrief", "Main menu");
            Need(p.Playing || p.AtEnd, "the debrief did not play on after the menu");
            await Press(Key.Backspace);
            Need(Game.Phase == Phase.Over, "Backspace did not leave the debrief");
            Game.OpenMatchDebrief();
            await Until(() => Game.DebriefView.State == DebriefScreen.Status.Ready, "the debrief again");
            await Pick("Restart match");
            Need(Game.Phase == Phase.Playing && Game.Player.Alive, "Restart from the debrief did not start a match");
            await Pick("Main menu");
            Need(Game.Phase == Phase.Menu && Game.World == null, "Main menu did not leave the match");
            Need(Game.Music.Current == Music.Track.Menu, "no menu music after a match");

            Game.StartFlightTest();
            await Until(() => GetTree().CurrentScene is FlightLab { Body: not null }, "the flight test");
            await Frames(10);
            var lab = (FlightLab)GetTree().CurrentScene;
            await Press(Key.Escape);
            Need(lab.MenuOpen, "Esc in the flight test did not open the menu");
            GD.Print($"[menu] Esc in the flight test: {string.Join(" | ", MenuOf(lab).Items.Select(i => i.Label))}");
            Save("flight-test");
            await Press(Key.Escape);
            Need(!lab.MenuOpen, "Esc did not close the menu in the flight test");
            await Press(Key.Escape);
            await Press(Key.Down);
            await Press(Key.Enter);
            Need(MenuOf(lab).Binds.IsOpen, "no Keybinds page in the flight test");
            Save("flight-test-keybinds");
            await Press(Key.Escape);
            Need(lab.MenuOpen && !MenuOf(lab).Binds.IsOpen, "Esc on Keybinds in the flight test did not go back to the menu");
            await Press(Key.Escape);
            await Press(Key.Escape);
            GD.Print("[menu] ok: quitting from the menu");
            await Press(Key.Up); // round to the last line
            await Press(Key.Enter);
            await Frames(30);
            throw new Failed("Quit game did not quit");
        }
    }
}
