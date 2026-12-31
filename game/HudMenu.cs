using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The front page (owner's layout, 2026-12-31): on the left what a player picks, the same for Local, Host and Join, down to
    /// the FLY button; on the right how the game works (<see cref="DrawHowTo"/>), or online the players and how friends get in.
    /// Settings, the last debrief and quitting are on the Esc menu. Laid out in units of a 1920x1080 page.
    /// </summary>
    public partial class Hud
    {
        private const float PageW = 1920f, PageH = 1080f, LeftX = 40f, LeftW = 620f, RightX = 690f, Top = 92f, FlyH = 72f;

        private static readonly Color Panel = new Color(0.03f, 0.06f, 0.09f, 0.84f), Soft = new Color(0.78f, 0.84f, 0.88f);

        /// <summary>The menu, or one of its online pages.</summary>
        private bool OnFrontPage => Root.Phase is Phase.Menu or Phase.Join or Phase.Lobby;

        private int _jets = 5;           // the free-for-all's size, kept while another mode is picked
        private bool _addressTyped;      // on Join: FLY goes to what was typed, not to the first game in the list
        private int _dropTab = -1;       // Local or Join clicked while friends are in the hosted game: once more to leave them
        private float _dropUntil, _copiedUntil;

        // ---- drawing in page units

        private Rect2 U(float x, float y, float w, float h) => R(x * _scale, y * _scale, w * _scale, h * _scale);
        private float PageRight => W / _scale - 40f;
        private float PageBottom => H / _scale - 32f;

        private TextStyle Style(float size, bool bold = false) => new TextStyle { Size = Px(size), Color = Colors.White, Bold = bold };

        private void Label(float x, float y, string text, float size = 18f, bool bold = true) => Text(U(x, y, 400, 30), text, Style(size, bold));

        /// <summary>Wrapped text; returns where the next thing under it can start.</summary>
        private float Para(float x, float y, float w, string text, float size = 17f)
        {
            var st = Style(size);
            st.Color = new Color(0.88f, 0.92f, 0.95f);
            st.Wrap = true;
            var r = U(x, y, w, 0);
            Text(r, text, st);
            return y + TextHeight(text, st, r.Size.X) / _scale + 12f;
        }

        private void Card(float x, float y, float w, float h, string head = null)
        {
            var r = U(x, y, w, h);
            Fill(r, Panel);
            Box(r, new Color(1f, 1f, 1f, 0.16f), 1);
            if (head != null) Text(U(x, y + 14, w, 36), head, Style(23, true).Centered());
        }

        private bool Press(float x, float y, float w, float h, string text, bool picked = false, float size = 17f, bool enabled = true)
        {
            var r = U(x, y, w, h);
            if (enabled) return Button(r, text, Style(size).Centered(), picked);
            Fill(r, picked ? new Color(0.18f, 0.33f, 0.23f, 0.9f) : new Color(0.18f, 0.18f, 0.21f, 0.4f));
            Box(r, picked ? new Color(0.6f, 1f, 0.7f, 0.45f) : new Color(1f, 1f, 1f, 0.14f), picked ? 2f : 1f);
            Text(r, text, Style(size).With(new Color(1f, 1f, 1f, 0.5f)).Centered());
            return false;
        }

        /// <summary>A row of choices of one width; returns the one clicked, or -1.</summary>
        private int Choices(float x, float y, float w, float h, string[] names, int picked, float size, bool bold, bool enabled)
        {
            const float gap = 8f;
            float each = (w - gap * (names.Length - 1)) / names.Length;
            int clicked = -1;
            for (int i = 0; i < names.Length; i++)
                if (Press(x + i * (each + gap), y, each, h, bold ? $"<b>{names[i]}</b>" : names[i], i == picked, size, enabled)) clicked = i;
            return clicked;
        }

        // ---- the page

        private void DrawFrontPage()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.45f));
            var title = Style(52, true).Centered();
            Text(U(LeftX, 12, LeftW, 62), "ALL THE CIRCLES", title);
            DrawVersion(LeftX * _scale, 76 * _scale, LeftW * _scale);

            var client = Root.Client;
            bool joined = client != null && client.State != OnlineClient.Status.Connecting;
            DrawMatchChoices(joined ? client : null);
            DrawJetButtons(LeftX * _scale, 400 * _scale, LeftW * _scale);
            float flyY = PageBottom - FlyH;
            DrawMenuEm(U(LeftX, 582, LeftW, flyY - 12 - 582));
            DrawFly(flyY);

            DrawMenuButton();
            DrawNetMessage();
            float w = PageRight - RightX, h = PageBottom - Top;
            DrawHowTo(U(RightX, Top, w, h), Root.Phase == Phase.Menu);
            h -= 92 + 14; // over the controls
            if (Root.Phase == Phase.Join) DrawJoin(RightX, Top, w, h);
            else if (Root.Phase == Phase.Lobby) DrawLobby(RightX, Top, w, h);
        }

        private void DrawMenuButton()
        {
            float x = PageRight - 192;
            if (Press(x, 28, 192, 48, $"      Menu  ({InputReader.Prompt(Bind.Pause)})", size: 18)) _pending = Root.OpenMenu;
            for (int i = 0; i < 3; i++) Fill(U(x + 26, 45 + i * 6, 18, 2), Colors.White);
        }

        /// <summary>Why the last try to host or join did not work, over the right side.</summary>
        private void DrawNetMessage()
        {
            if (string.IsNullOrEmpty(Root.NetMessage)) return;
            float right = PageRight - 192 - 20 - (Updater.Line != null && !Updater.Busy ? 480 : 0), button = Root.NetOfferUpdate ? 220 : 0;
            var st = Style(16).With(new Color(1f, 0.8f, 0.4f));
            st.Wrap = st.VCenter = true;
            Text(U(RightX, 16, right - RightX - button - 12, 68), Root.NetMessage, st);
            if (Root.NetOfferUpdate && Press(right - button, 28, button, 48, "<b>Get the latest release</b>", size: 16)) _pending = Updater.Click;
        }

        /// <summary>
        /// Local, Host or Join, then the mode, with the row under it following the mode, then the bots. In a friend's lobby
        /// (<paramref name="host"/>) they show the host's picks: the host's settings are everyone's.
        /// </summary>
        private void DrawMatchChoices(OnlineClient host)
        {
            Card(LeftX, 112, LeftW, 278);
            const float x = LeftX + 16, w = LeftW - 32, rx = LeftX + 140, rw = LeftW - 156;
            DrawTabs(x, 128, w);

            bool mine = host == null;
            int ffa = mine ? Root.FreeForAll : host.FreeForAll, size = mine ? Root.TeamSize : host.TeamSize, level = mine ? Root.BotLevel : host.Level;
            bool field = mine ? Root.Airfield : host.Airfield;
            int mode = Choices(x, 186, w, 50, new[] { "Dogfight", "Attack and Defend", "Free for All" }, ffa > 0 ? 2 : field ? 1 : 0, 17, true, mine);
            if (mode >= 0) { Root.FreeForAll = mode == 2 ? _jets : 0; Root.Airfield = mode == 1; }

            Label(x + 4, 255, ffa > 0 ? "Jets" : "Teams");
            if (ffa > 0)
            {
                var sizes = Enumerable.Range(NetConfig.MinFreeForAll, NetConfig.MaxFreeForAll - NetConfig.MinFreeForAll + 1).Select(n => $"{n}").ToArray();
                int n = Choices(rx, 246, rw, 44, sizes, ffa - NetConfig.MinFreeForAll, 17, false, mine);
                if (n >= 0) _jets = Root.FreeForAll = n + NetConfig.MinFreeForAll;
                else if (mine) _jets = ffa;
            }
            else
            {
                int n = Choices(rx, 246, rw, 44, new[] { "1v1", "2v2", "3v3", "4v4" }, size - 1, 17, false, mine);
                if (n >= 0) Root.TeamSize = n + 1;
            }

            Label(x + 4, 309, "Bots");
            int bots = Choices(rx, 300, rw, 44, BotLevels.All.Select(l => l.Name).ToArray(), level, 17, false, mine);
            if (bots >= 0) Root.BotLevel = bots;

            string note = !mine ? $"{host.HostName} picked these" : Root.Phase == Phase.Menu ? "Fly here, against bots"
                : Root.Phase == Phase.Join || Root.IsClient ? "The host picks the mode, teams and bots" : "Friends join you; bots fill the empty seats";
            Text(U(x, 351, w, 30), note, Style(15).With(Soft).Centered());
        }

        private void DrawTabs(float x, float y, float w)
        {
            int at = Root.Phase == Phase.Menu ? 0 : Root.Server != null ? 1 : 2;
            if (Now > _dropUntil || Root.Server == null) _dropTab = -1;
            var names = new[] { "Local", "Host", "Join" };
            if (_dropTab >= 0) names[_dropTab] = "Stop hosting?";
            int to = Choices(x, y, w, 48, names, at, 19, true, true);
            if (to < 0 || to == at) return;
            if (Root.Server != null && Root.Server.RemoteCount > 0 && to != _dropTab) { _dropTab = to; _dropUntil = Now + 4f; return; } // one slip would throw everyone out
            _dropTab = -1;
            _pending = () =>
            {
                Root.NetMessage = null;
                Root.NetOfferUpdate = false;
                if (to == 0) Root.LeaveOnline();
                else if (to == 1) Root.HostGame();
                else Root.OpenJoin();
            };
        }

        /// <summary>One button for all: start a match here, launch the hosted one, or go into the picked game (owner: it says FLY everywhere).</summary>
        private void DrawFly(float y)
        {
            Action fly = null;
            string why = null;
            var client = Root.Client;
            if (Root.Phase == Phase.Menu) fly = Root.StartMatch;
            else if (Root.Server != null) fly = Root.LaunchOnline;
            else if (client != null) why = client.State == OnlineClient.Status.Connecting ? "connecting…" : client.HostInMatch ? "a match is on, you'll be in the next one" : $"waiting for {client.HostName}";
            else if (CanJoinPicked) fly = JoinPicked;
            else why = "pick a game or type an address";

            var r = U(LeftX, y, LeftW, FlyH);
            if (fly == null)
            {
                Fill(r, new Color(0.18f, 0.18f, 0.21f, 0.88f));
                Box(r, new Color(1f, 1f, 1f, 0.2f), 1);
                Text(r, $"<color=#8a939b><b>FLY</b></color>  <size={Px(17)}><color=#c3cfd8>{why}</color></size>", Style(25).Centered());
                return;
            }
            string label = $"<b>FLY  ({InputReader.Prompt(Bind.Confirm)})</b>";
            ButtonLog?.Add(Plain(label));
            Fill(r, Hover(r, out _) ? new Color(0.23f, 0.59f, 0.35f) : new Color(0.18f, 0.49f, 0.29f));
            Box(r, new Color(0.56f, 1f, 0.67f), 1);
            Text(r, label, Style(25).Centered());
            if (Clicked(r, out _)) _pending = fly;
        }

        // ---- Join

        /// <summary>The first game in the list that can be joined, or -1.</summary>
        private int FirstGame => Root.Finder?.Games.FindIndex(g => g.SameBuild) ?? -1;
        private bool ToTyped => !string.IsNullOrWhiteSpace(Root.JoinAddress) && (_addressTyped || FirstGame < 0);
        private bool CanJoinPicked => Root.DirectOpen ? !string.IsNullOrWhiteSpace(Root.FriendAddress) : ToTyped || FirstGame >= 0;

        /// <summary>FLY on the join page: the address just typed, else the first game on this network (the lit one).</summary>
        private void JoinPicked()
        {
            if (!CanJoinPicked) return;
            if (Root.DirectOpen) Root.ConnectDirect();
            else Root.JoinGame(ToTyped ? Root.JoinAddress : Root.Finder.Games[FirstGame].Address);
        }

        private void DrawJoin(float x, float y, float w, float h)
        {
            Card(x, y, w, 96);
            NameBox(x + 24, y + 24, 420);

            float gy = y + 110, gh = 326, ix = x + 24, iw = w - 48;
            Card(x, gy, w, gh, "GAMES ON YOUR NETWORK");
            float ry = gy + 60;
            var games = Root.Finder?.Games;
            const int most = 4;
            const float rowH = 54;
            for (int i = 0; games != null && i < Math.Min(games.Count, most); i++, ry += rowH + 8)
            {
                var g = games[i];
                if (!g.SameBuild)
                {
                    // Same build only (issue #128): listed so nobody wonders where the host is, but not to be joined.
                    bool offer = BuildId.Newer(g.Build, Root.Finder.Build) >= 0;
                    Fill(U(ix, ry, iw, rowH), new Color(0.2f, 0.2f, 0.2f, 0.6f));
                    Text(U(ix + 20, ry, iw, rowH), $"<color=#aaaaaa><b>{g.HostName}</b></color>   <color=#ffcc66>{SameBuild.LanReason(g.Build, Root.Finder.Build)}</color>", Middle(16));
                    if (offer && Press(ix + iw - 250, ry + 6, 240, rowH - 12, "<b>Get the latest release</b>", size: 15)) _pending = Updater.Click;
                    continue;
                }
                string address = g.Address;
                if (Press(ix, ry, iw, rowH, "", !Root.DirectOpen && !ToTyped && i == FirstGame)) _pending = () => Root.JoinGame(address);
                ButtonLog?.Add($"game of {g.HostName}");
                string match = g.FreeForAll > 0 ? $"Free for All · {g.FreeForAll} jets" : $"{(g.Airfield ? "Attack and Defend" : "Dogfight")} · {g.TeamSize}v{g.TeamSize}";
                Text(U(ix + 20, ry, 280, rowH), $"<b>{g.HostName}</b>", Middle(18));
                Text(U(ix + 300, ry, 400, rowH), match, Middle(18));
                Text(U(ix + iw - 440, ry, 420, rowH), g.InMatch ? "match on, you join the next" : $"{g.Players} player{(g.Players == 1 ? "" : "s")} in", Middle(18));
            }
            if (games == null || games.Count == 0) ry = Para(ix, ry, iw, "Looking… a friend in the same house shows up here once they pick <b>Host</b>.");
            else if (games.Count > most) Para(ix, ry - 4, iw, $"and {games.Count - most} more", 14);
            else if (games.Count < most) ry = Para(ix, ry + 4, iw, "<color=#b9c4cc>Click a game to go in. Your jet is yours to pick; the rest is up to the host.</color>");
            var other = Root.Finder?.OtherVersion(Time.GetTicksMsec() / 1000.0) ?? LanFinder.VersionNotice.None;
            if (other != LanFinder.VersionNotice.None && ry < gy + gh - 60)
                Para(ix, ry, iw, $"<color=#ffcc66>A game on your network is on {(other == LanFinder.VersionNotice.Newer ? "a newer" : "an older")} version: everyone plays from the same build.{(other == LanFinder.VersionNotice.Newer ? $" Get it: {UpdateCheck.ReleasesUrl}" : "")}</color>", 15);

            float by = gy + gh + 14, bh = y + h - by, half = (w - 14) / 2f, bw = half - 48;
            Card(x, by, half, bh, "TYPE THE HOST'S ADDRESS");
            _addressRect = U(ix, by + 66, bw - 160, 48);
            if (Press(ix + bw - 150, by + 66, 150, 48, "<b>Connect</b>")) _pending = () => Root.JoinGame(Root.JoinAddress);
            Para(ix, by + 134, bw, "For a friend on the internet: their Host page shows the address to send you.\n\n" +
                $"<color=#aaaaaa>A port other than {NetConfig.DefaultPort} goes after a colon (1.2.3.4:5000).</color>");

            float dx = x + half + 14;
            Card(dx, by, half, bh, "CONNECT DIRECTLY (TEST)");
            if (Root.DirectOpen) { DrawDirect(dx + 24, by + 58, bw, false); return; }
            float py = Para(dx + 24, by + 66, bw, "For when the host can't open a port: you send each other your addresses, then both press Connect within a minute. The host picks this same button.");
            if (Press(dx + 24, py + 6, bw, 48, "Connect directly (test)")) _pending = Root.OpenDirect;
        }

        private TextStyle Middle(float size) { var st = Style(size); st.VCenter = true; return st; }

        private void NameBox(float x, float y, float w)
        {
            Label(x, y + 11, "Your name");
            _nameRect = U(x + 126, y, w, 48);
        }

        // ---- the lobby, hosted here or a friend's

        private void DrawLobby(float x, float y, float w, float h)
        {
            float half = (w - 14) / 2f, rx = x + half + 14, inner = half - 48;
            var client = Root.Client;
            if (client != null && client.State == OnlineClient.Status.Connecting)
            {
                Card(x, y, w, h, "CONNECTING");
                float cy = Para(x + 24, y + 70, w - 48, Root.DirectOpen ? "Trying to reach your friend. They have to type your address and press Connect too. This gives up after a minute."
                    : $"Trying to reach {Root.JoinAddress}…");
                if (Root.DirectOpen) { AddressRow(x + 24, cy + 8, inner, Root.DirectSocket?.Lookup?.Address?.ToString(), Root.FindingAddress); cy += 70; }
                if (Press(x + 24, cy + 16, 240, 48, "Cancel")) _pending = () => Root.LeaveOnline();
                return;
            }

            DrawPlayers(x, y, half, h);
            if (Root.Server != null) DrawInvite(rx, y, half, h);
            else
            {
                Card(rx, y, half, h, $"{client.HostName.ToUpperInvariant()}'S GAME");
                bool ffa = client.FreeForAll > 0;
                var facts = new (string, string)[]
                {
                    ("Mode", ffa ? "Free for All" : client.Airfield ? "Attack and Defend" : "Dogfight"),
                    ffa ? ("Jets", $"{client.FreeForAll}") : ("Teams", $"{client.TeamSize}v{client.TeamSize}"),
                    ("Bots", BotLevels.All[client.Level].Name),
                };
                float fy = y + 76;
                foreach (var (what, value) in facts)
                {
                    Text(U(rx + 24, fy, 120, 30), what, Style(19).With(Soft));
                    Text(U(rx + 148, fy, 300, 30), value, Style(19, true));
                    fy += 42;
                }
                Para(rx + 24, fy + 20, inner, client.HostInMatch ? "A match is on. You'll be in the next one."
                    : $"You can change your jet{(ffa ? " and your name" : ", your name and your team")} until {client.HostName} presses FLY.");
                if (Press(rx + 24, y + h - 72, inner, 48, "Leave the game")) _pending = () => Root.LeaveOnline();
            }
        }

        /// <summary>Everyone in the lobby under their team, with the seats bots will take.</summary>
        private void DrawPlayers(float x, float y, float w, float h)
        {
            var server = Root.Server;
            var client = Root.Client;
            var players = new List<LobbyPlayer>(server != null ? server.Players : client.Players);
            int myId = server != null ? 0 : client.MyId, ffa = server != null ? Root.FreeForAll : client.FreeForAll, size = server != null ? Root.TeamSize : client.TeamSize;
            float ix = x + 24, iw = w - 48, col = (iw - 24) / 2f, top = y + 178;
            Card(x, y, w, h, "PLAYERS");
            NameBox(ix, y + 62, iw - 126);

            int rows;
            float step = 74;
            if (ffa > 0)
            {
                Text(U(ix, y + 138, iw, 30), $"<b>FREE FOR ALL</b>  <color=#c3cfd8><size={Px(16)}>first to {SimConfig.KillsToWin} kills wins</size></color>", Style(20));
                players.Sort((a, b) => a.Id.CompareTo(b.Id)); // the order OnlineHost.CreateMatch seats them in
                int seats = Math.Max(ffa, players.Count);
                rows = (seats + 1) / 2;
                for (int i = 0; i < seats; i++)
                    Seat(i < players.Count ? players[i] : null, Visuals.TeamColor(i).Lightened(0.35f), ix + i % 2 * (col + 24), top + i / 2 * step, col, step - 10, myId);
            }
            else
            {
                rows = Math.Max(size, Math.Max(players.Count(p => p.Team == 0), players.Count(p => p.Team == 1)));
                step = Math.Min(step, 440f / rows); // everyone on one side
                for (int t = 0; t < 2; t++)
                {
                    float cx = ix + t * (col + 24);
                    var colour = Visuals.TeamColor(t).Lightened(0.25f);
                    Text(U(cx, y + 138, col, 30), t == 0 ? "BLUE" : "RED", Style(20, true).With(colour));
                    var team = players.FindAll(p => p.Team == t);
                    for (int i = 0; i < rows; i++) Seat(i < team.Count ? team[i] : null, Colors.White, cx, top + i * step, col, step - 10, myId);
                }
            }

            float by = top + rows * step + 8;
            if (ffa == 0)
            {
                int to = 1 - (server != null ? server.HostPlayer.Team : client.Me?.Team ?? 0);
                if (Press(ix, by, iw, 48, to == 0 ? "Switch to Blue" : "Switch to Red"))
                {
                    if (server != null) server.SetTeam(server.HostPlayer, to);
                    else client.WantTeam = to;
                }
                by += 64;
            }

            // Who came and went, newest last, at the foot of the card.
            float room = y + h - 16 - by;
            // A friend was refused for being on a newer build: the host is the one behind (issue #128).
            if (server?.NewerBuildSeen != null)
            {
                if (Press(ix, y + h - 60, iw, 44, $"<b>A friend is on a newer build ({server.NewerBuildSeen}): update</b>", size: 14)) _pending = Updater.Click;
                room -= 56;
            }
            int show = Math.Min(Root.NetNotes.Count, Math.Max(0, (int)(room / 24)));
            for (int i = 0; i < show; i++)
                Text(U(ix, by + room - (show - i) * 24, iw, 24), $"<color=#cccccc>{Root.NetNotes[Root.NetNotes.Count - show + i]}</color>", Style(14));
        }

        private void Seat(LobbyPlayer p, Color colour, float x, float y, float w, float h, int myId)
        {
            var r = U(x, y, w, h);
            bool me = p != null && p.Id == myId;
            Fill(r, p == null ? new Color(1f, 1f, 1f, 0.03f) : new Color(0.17f, 0.17f, 0.2f, 0.95f));
            Box(r, me ? new Color(0.6f, 1f, 0.7f, 0.9f) : new Color(1f, 1f, 1f, p == null ? 0.12f : 0.2f), me ? 2f : 1f);
            if (p == null) { Text(U(x + 14, y, w - 14, h), "<color=#a0a8b0>Bot</color>", Middle(16)); return; }
            var def = AircraftDefs.Get(p.Jet);
            DrawJetOutline(def.Look == JetLook.F16Model ? JetOutlines.F16 : JetOutlines.SuperHornet, U(x + 30, y + h / 2f, 0, 0).Position, Math.Min(2.4f, h / 24f) * _scale, Colors.White);
            string role = (me ? "you · " : "") + (p.Id == 0 ? "host · " : "");
            Text(U(x + 58, y, w - 62, h), $"<b>{p.Name}</b>\n<size={Px(13)}><color=#c3cfd8>{role}{def.Name}</color></size>", Middle(17).With(colour));
        }

        /// <summary>The host's side of getting friends in: the address to send, the port on the router, or connecting directly.</summary>
        private void DrawInvite(float x, float y, float w, float h)
        {
            Card(x, y, w, h, "INVITE FRIENDS");
            float ix = x + 24, iw = w - 48, ty = y + 66;
            if (Root.DirectOpen) DrawDirect(ix, ty, iw, true);
            else
            {
                // Behind a provider's shared address no forward reaches this PC, so there is no address to give.
                bool address = Root.PortMapStatus?.State != PortMapSession.State.SharedAddress && (Root.FriendsType != null || Root.CanFindAddress);
                ty = Para(ix, ty, iw, (address ? "Send them your address. They pick <b>Join</b> and type it in. " : "") + "On your own network they just see your game in the list.");
                if (address) { AddressRow(ix, ty + 4, iw, Root.FriendsType, Root.FindingAddress); ty += 72; }
                ty = DrawPort(ix, ty, iw) + 20;
                Fill(U(ix, ty, iw, 1), new Color(1, 1, 1, 0.2f));
                ty = Para(ix, ty + 20, iw, "<b>Can't open the port?</b> Swap addresses with your friend, then both press Connect.");
                if (Press(ix, ty, iw, 48, "Connect directly (test)")) _pending = Root.OpenDirect;
            }
            if (Press(ix, y + h - 72, iw, 48, "Stop hosting")) _pending = () => Root.LeaveOnline();
        }

        /// <summary>One address with Copy, Hide or Try again. Every place an address is shown goes through here, so Hide covers them all.</summary>
        private void AddressRow(float x, float y, float w, string address, bool finding)
        {
            var box = U(x, y, w - 220, 48);
            Fill(box, new Color(0.04f, 0.06f, 0.08f));
            Box(box, new Color(1f, 1f, 1f, 0.35f), 1);
            string shown = address != null ? (PlayerSettings.HideAddress ? "<color=#aaaaaa>hidden</color>" : $"<b>{address}</b>")
                : finding ? "<color=#cccccc>looking it up…</color>" : "<color=#ffcc66>couldn't find it</color>";
            Text(U(x + 14, y, w - 234, 48), shown, Middle(18));
            float bx = x + w - 210;
            if (address != null)
            {
                if (Press(bx, y, 100, 48, Now < _copiedUntil ? "Copied" : "Copy"))
                {
                    DisplayServer.ClipboardSet(address);
                    _copiedUntil = Now + 2f;
                }
                if (Press(bx + 110, y, 100, 48, PlayerSettings.HideAddress ? "Show" : "Hide")) PlayerSettings.HideAddress = !PlayerSettings.HideAddress;
            }
            else if (!finding && Press(bx, y, 210, 48, "Try again")) _pending = Root.FindAddress;
        }

        /// <summary>
        /// The router's port: first the question whether to open it by UPnP, then what the router said (docs/network.md,
        /// "Opening the port by itself"). Returns where it ends.
        /// </summary>
        private float DrawPort(float x, float y, float w)
        {
            int port = Root.Port;
            if (Root.PortMapAsk)
            {
                y = Para(x, y, w, $"Friends on the internet need UDP port {port} open on your router. Open it automatically? The game asks the router (UPnP) for that one port, only while you host.");
                int pick = Choices(x, y, w, 46, new[] { "<b>Open it</b>", "Always open it", "No thanks" }, -1, 16, false, true);
                if (pick >= 0) _pending = pick == 2 ? Root.DeclinePort : () => Root.OpenPort(pick == 1);
                return y + 46;
            }
            var pm = Root.PortMapStatus;
            if (pm == null)
            {
                y = Para(x, y, w, $"Friends on the internet need UDP port {port} forwarded on your router to this PC.");
                if (Press(x, y, 280, 46, "Open the port automatically", size: 16)) _pending = () => Root.OpenPort(false);
                return y + 46;
            }
            bool good = pm.State == PortMapSession.State.Opened;
            bool open = good || pm.State is PortMapSession.State.OpenedNoAddress or PortMapSession.State.DoubleNat or PortMapSession.State.SharedAddress;
            string colour = good ? "#66ff88" : pm.State == PortMapSession.State.Working ? "#cccccc" : "#ffcc66";
            y = Para(x, y, w, $"<color={colour}>{PortMapSession.Text(pm.State, pm.Address, pm.Port)}</color>");
            if (open) { if (Press(x, y, 200, 46, "Close the port", size: 16)) _pending = Root.ClosePort; }
            else if (pm.State == PortMapSession.State.Working) return y;
            else if (Press(x, y, 200, 46, "Try again", size: 16)) _pending = () => Root.OpenPort(false);
            return y + 46;
        }

        /// <summary>
        /// Connecting without port forwarding (docs/network.md): our public address to read out, the friend's to type, and how
        /// it is going. On the host's page or on Join.
        /// </summary>
        private void DrawDirect(float x, float y, float w, bool host)
        {
            var look = Root.DirectSocket?.Lookup;
            y = Para(x, y, w, (host ? "Your friend picks <b>Connect directly</b> on Join. " : "Your friend picks <b>Connect directly</b> on Host. ") + "Send each other your addresses, then both press Connect within a minute.", 16);
            Label(x, y + 11, "Yours");
            AddressRow(x + 80, y, w - 80, look?.Address?.ToString(), Root.FindingAddress);
            y += 56;
            Label(x, y + 11, "Theirs");
            _friendRect = U(x + 80, y, w - 300, 48);
            if (Press(x + w - 210, y, 100, 48, "<b>Connect</b>", size: 16)) _pending = Root.ConnectDirect;
            if (Press(x + w - 100, y, 100, 48, "Cancel", size: 16)) _pending = host ? Root.CloseDirect : Root.OpenJoin;
            y += 60;
            string status = DirectStatus(look, host);
            if (status != "") Para(x, y, w, status, 15);
        }

        private string DirectStatus(AddressLookup look, bool host)
        {
            if (Root.DirectNote != null) return $"<color=#ffcc66>{Root.DirectNote}</color>";
            switch (Root.DirectSocket?.Punch?.Status)
            {
                case HolePunch.State.Trying: return "<color=#cccccc>Trying to reach your friend… They have to press Connect too.</color>";
                case HolePunch.State.Reached: return "<color=#66ff88>Your friend got through.</color> To add another friend, send them the same address and type theirs here.";
                case HolePunch.State.NoAnswer:
                    return "<color=#ffcc66>Nothing from your friend in a minute. Check both addresses and press Connect again, both of you. If it keeps failing, your routers don't allow it: " +
                        "try with your friend hosting, or use port forwarding (Cancel).</color>";
            }
            if (look?.PortVaries == true)
                return "<color=#ffcc66>Your router uses a different port for every connection, so this will probably fail. " +
                    (host ? "Try with your friend hosting, or use port forwarding (Cancel).</color>" : "The host can use port forwarding instead.</color>");
            if (look?.Status == AddressLookup.State.NoAnswer) return "<color=#ffcc66>No answer from the internet. A firewall may be blocking the game. It keeps trying.</color>";
            if (look?.Changed == true) return "<color=#ffcc66>Your address just changed: send your friend the new one.</color>";
            return "";
        }
    }
}
