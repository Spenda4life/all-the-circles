using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using Godot;

namespace AllTheCircles.Game
{
    public enum Phase { Menu, Join, Lobby, Playing, Paused, Over, Debrief }

    /// <summary>
    /// Owns the match and everything that draws it. The sim ticks at a fixed 60 Hz (the jets fly at 240 Hz inside each tick)
    /// and drawing interpolates between ticks. The player flies with the flight test's controls through a
    /// <see cref="PlayerPilot"/>, the same kind of object a network peer drives. Main.tscn is just this node.
    /// Online, the host ticks the world as offline and a <see cref="OnlineHost"/> feeds remote players in and snapshots out;
    /// a client draws the mirror world its <see cref="OnlineClient"/> keeps (docs/network.md).
    /// </summary>
    public partial class GameRoot : Node3D
    {
        // ---- menu selections
        public int TeamSize = 4;
        /// <summary>Jets in a free-for-all, every one for itself; 0: a team match of <see cref="TeamSize"/> a side.</summary>
        public int FreeForAll;
        /// <summary>Attack and defend: a team match over an airfield. Never with a free-for-all: picking one drops the other.</summary>
        public bool Airfield;
        /// <summary>The jet picked on the menu, the only choice before a match.</summary>
        public AircraftType PlayerJet = AircraftType.RateJet;
        /// <summary>How good the bots are (index in <see cref="BotLevels.All"/>): offline, and for everyone when hosting.</summary>
        public int BotLevel { get => _botsArg ?? PlayerSettings.BotLevel; set { _botsArg = null; PlayerSettings.BotLevel = value; } }
        private int? _botsArg; // --bots=LEVEL: this run only, so it never reaches settings.cfg
        public float MouseSensitivity { get => PlayerSettings.MouseSensitivity; set => PlayerSettings.MouseSensitivity = value; }
        public bool InvertStick { get => FlightControls.InvertPitch; set => FlightControls.InvertPitch = value; }
        /// <summary>The dev menu's Network test page: route the player through simulated links (issue #20).</summary>
        public static readonly LinkSettings NetPlaytest = new LinkSettings();

        // ---- runtime
        public Phase Phase = Phase.Menu;
        public World World;
        public Aircraft Player;
        /// <summary>The plan the enemy bots fly this match (shown after it).</summary>
        public TeamPlan EnemyPlan;
        public PlayerPilot Pilot;
        public Camera3D Cam;
        public float TimeScale = 1f;
        public readonly List<string> KillFeed = new List<string>();
        public Aircraft SpectateTarget;
        /// <summary>
        /// What the player has designated with Tab (-1: none): an enemy jet, or the airfield they attack (<see cref="World.IsGround"/>).
        /// The HUD frames it and points to it; V holds the view on it; missiles lock it and nothing else.
        /// </summary>
        public int DesignatedId = -1;
        /// <summary>The view is locked on the designated target (V): it stays there until V again, or the target is gone.</summary>
        public bool Padlock;
        /// <summary>Where the designated jet was when the team last saw it (sim units, World.Time), so a blink out of sight
        /// (the edge of the radar cone, a ridge) doesn't throw the designation and the view lock away.</summary>
        private System.Numerics.Vector3 _desigSeenPos, _desigSeenVel;
        private float _desigSeenAt;
        /// <summary>The designated jet is out of sight right now and is being held on its last known track.</summary>
        public bool DesignationLost { get; private set; }
        /// <summary>
        /// Set when the match runs through the simulated network: <see cref="World"/> is then the client's picture
        /// (<see cref="NetSession.View"/>) and the authoritative world is <see cref="NetSession.Server"/>.
        /// </summary>
        public NetSession Net;

        /// <summary>The TSD is enlarged over most of the screen. The player keeps flying; the cursor (mouse, or the look stick) picks bandits on it. Shot down, it shows the team's picture round the jet being watched and is only looked at.</summary>
        public bool TsdLarge { get; private set; }

        // ---- online play
        public OnlineHost Server;
        public OnlineClient Client;
        public LanFinder Finder;
        public bool Online => Server != null || Client != null;
        public bool IsClient => Client != null;
        /// <summary>Why we're back at the menu (a refused join, a lost host), or a hosting problem.</summary>
        public string NetMessage;
        /// <summary>With <see cref="NetMessage"/>: we were refused for being on an older build (or nobody could tell), so offer the update.</summary>
        public bool NetOfferUpdate;
        /// <summary>Joins, leaves, drop-outs: shown in the lobby.</summary>
        public readonly List<string> NetNotes = new List<string>();
        public string PlayerName = LobbyPlayer.CleanName(System.Environment.UserName, "Pilot");
        public string JoinAddress = "";
        public int Port = NetConfig.DefaultPort;
        /// <summary>
        /// The socket whose public address is looked up (docs/network.md): the host's own, or that of a player joining without
        /// port forwarding, from before they know their host until they leave. Null otherwise.
        /// </summary>
        public UdpTransport DirectSocket { get; private set; }
        /// <summary>That panel is open, in the host's lobby or on the join screen.</summary>
        public bool DirectOpen { get; private set; }
        /// <summary>What is typed as the friend's address there, and why it (or the last try) didn't work.</summary>
        public string FriendAddress = "", DirectNote;
        private bool _directJoin;
        private string _directArg, _lastDirectState;
        private string[] _stunServers;
        /// <summary>Opens the host's port on the router by UPnP, on its own thread (docs/network.md, "Opening the port by itself").</summary>
        private readonly PortMapper _portMapper = new PortMapper(new UpnpGateway());
        /// <summary>The <see cref="PortMapper.Start"/> this hosting made, or 0.</summary>
        private int _portMapId;
        /// <summary>The host lobby asks whether to open the port (until answered).</summary>
        public bool PortMapAsk;
        private bool _noPortMap, _forcePortMap;
        private PortMapSession.State? _lastPortState;
        /// <summary>Holds "yes" once the host said open it automatically, so later hostings don't ask again.</summary>
        private const string PortMapPath = "user://open-port.txt";
        /// <summary>A host looks up the address friends type (not in a test run).</summary>
        private bool _askAddress;
        private float _netLag, _netLoss;
        private bool _botSeat, _netStats;
        private ulong _tokenOverride;
        private const string TokenPath = "user://player-token.txt";
        private int _autoLaunchPlayers;
        private float _quitAfter;
        /// <summary>--quit: how long after launch a copy waits in the lobby (or to connect) for a match, in seconds.</summary>
        private const double QuitWait = 60.0;
        private double _nextStats, _overSince;
        private bool _quitArmed; // --quit: a match has started, so leaving it (e.g. the host quit first) also quits
        /// <summary>--fetchdebrief (a client): watch the host's debrief, quit at its end.</summary>
        private bool _fetchDebrief;
        /// <summary>--hostdebrief (the host): open the match's debrief at 8x a few seconds after it ends, quit after its end.</summary>
        private bool _hostDebrief;
        private double _hostDebriefEnd = -1;
        /// <summary>A client is in the host's debrief, watching it (online, the host drives the debrief).</summary>
        private bool _watching;
        /// <summary>A client left the host's debrief (Esc): it doesn't open again until the host closes and reopens it.</summary>
        private bool _stopWatching;
        private int _mirrored = -1;
        private bool _fetchReported;
        /// <summary>The host's debrief of this match is shown to everyone in the session.</summary>
        private bool _sharingDebrief;
        public bool DevOpen { get => _dev != null && _dev.Open; private set => _dev.Open = value; }

        // ---- HUD feedback (all based on World.Time)
        public string Toast;
        public Color ToastColor;
        public float ToastUntil, DeniedUntil, HitMarkerUntil;

        private static bool _flightArgUsed;
        private DevMenu _dev;
        private MasterMenu _menu;
        private Sfx _sfx;
        public Music Music { get; private set; }
        private FlightWorld _scenery;
        private FlightHud _flightHud;
        private DebriefScreen _debrief;
        /// <summary>Where the debrief was opened from (the results screen or the menu): leaving it goes back there.</summary>
        private Phase _debriefFrom;
        /// <summary>--debrief=FILE: play it at 8x and quit at the end (or after --quit=S seconds of real time, exit 1).</summary>
        private string _debriefArg;
        private double _debriefSince;
        private string _lastReplayFile;
        private double _lastReplayChecked = -10.0;
        private readonly FlightControls _controls = new FlightControls();
        private readonly ChaseCamera _chase = new ChaseCamera();
        private Aircraft _following;
        private bool _gunBlocked; // the trigger must be released before the gun works again
        private float _accumulator;
        private float _alpha;
        private int _seed;
        private int _matchLevel; // this match's bots (BotLevels.All): online, the host's pick
        private readonly Dictionary<int, Node3D> _aircraftViews = new Dictionary<int, Node3D>();
        private readonly Dictionary<int, JetModel> _jets = new Dictionary<int, JetModel>();
        private readonly Dictionary<int, Node3D> _missileViews = new Dictionary<int, Node3D>();
        private Node3D _worldRoot;
        private readonly SamTrucks _samTrucks = new SamTrucks();
        private readonly CarrierShips _ships = new CarrierShips();
        private FxSystem _fx;
        private AirfieldView _field;
        private bool _fieldFell; // heard from the sim: a client's picture of its health can come a moment later
        private Hud _hud;
        /// <summary>Replays and net logs of every match (issue #94).</summary>
        private readonly PlaytestRecorder _evidence = new PlaytestRecorder();

        public static Terrain Terrain => Terrain.Shared;

        public override void _Ready()
        {
            Engine.MaxFps = 0; // as fast as vsync allows
            GD.Print($"[build] {BuildInfo.Label}"); // so a headless run's output says which build ran
            var args = OS.GetCmdlineUserArgs();
            JetStyle.ReadArgs();
            if (System.Array.IndexOf(args, "--jetshow") >= 0 || System.Array.Exists(args, a => a.StartsWith("--vapourclip=") || a.StartsWith("--scenery=") || a.StartsWith("--riverclip="))) { CallDeferred(MethodName.StartJetShow); ProcessMode = ProcessModeEnum.Disabled; return; }
            if (!_flightArgUsed && System.Array.IndexOf(args, "--flight") >= 0)
            {
                _flightArgUsed = true; // only on launch, not when coming back to the menu
                CallDeferred(MethodName.StartFlightTest);
            }
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            System.Threading.Tasks.Task.Run(() => FlightWorld.Prepare(Terrain.Island)); // made ahead: a client that stops to make it at the start falls behind
            _scenery = new FlightWorld { Name = "Scenery", Terrain = Terrain };
            AddChild(_scenery);

            Cam = new Camera3D { Name = "Camera", Near = 0.3f, Far = 100000f, Fov = 62f, Current = true };
            AddChild(Cam);
            Cam.Position = new Vector3(0, 6000, 14000);
            Cam.RotationDegrees = new Vector3(-10f, 0f, 0f);

            _worldRoot = new Node3D { Name = "MatchObjects" };
            AddChild(_worldRoot);
            _fx = new FxSystem(_worldRoot);
            _worldRoot.AddChild(_samTrucks);
            _worldRoot.AddChild(_ships);

            var hudLayer = new CanvasLayer { Name = "HudLayer" };
            AddChild(hudLayer);
            _flightHud = new FlightHud { Name = "Instruments", Cam = Cam, Visible = false };
            hudLayer.AddChild(_flightHud);
            _hud = new Hud { Name = "Hud", Root = this };
            hudLayer.AddChild(_hud);
            _menu = new MasterMenu { Name = "EscMenu", Content = MenuContent, Situation = Situation, Visible = false };
            hudLayer.AddChild(_menu);
            _dev = new DevMenu { Name = "Dev", OnClose = CloseDev, Visible = false };
            hudLayer.AddChild(_dev);
            _sfx = new Sfx { Name = "Sfx", Root = this };
            AddChild(_sfx);
            AddChild(Music = new Music { Name = "Music", Root = this });
            _debrief = new DebriefScreen { Name = "Debrief", Cam = Cam, Scenery = _scenery };
            AddChild(_debrief);

            DevMenu.Load();
            PlayerSettings.Load();
            _seed = System.Environment.TickCount;
            foreach (string a in args) if (a.StartsWith("--seed=") && int.TryParse(a.Substring(7), out int seed)) _seed = seed - 1; // the first match's; it also draws the start spot

            foreach (string a in args) if (a.StartsWith("--shot=")) _shotDir = a.Substring(7);
            foreach (string a in args) if (a.StartsWith("--debrief=")) _debriefArg = a.Substring(10);
            foreach (string a in args) if (a.StartsWith("--shotat=")) float.TryParse(a.Substring(9), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _shotAt);
            foreach (string a in args) if (a.StartsWith("--shotjet=")) int.TryParse(a.Substring(10), out _shotJet);
            ReadNetArgs(args);
            Updater.Check(_quitAfter > 0f || _shotDir != null, System.Array.IndexOf(args, "--noupdatecheck") >= 0 || _debriefArg != null);
            if (_debriefArg != null) { OpenDebriefArg(); return; }
            // --menu-dump[=DIR]: open and close the Esc menu on every screen, list the buttons, save pictures to DIR, quit (MenuCheck).
            foreach (string a in args)
                if ((a == "--menu-dump" || a.StartsWith("--menu-dump=")) && !Online && !MenuCheck.Ran)
                { GetTree().Root.CallDeferred(Node.MethodName.AddChild, new MenuCheck { Game = this, Dir = a.Contains('=') ? a[12..] : null }); return; }
            ReadKillShotArgs(args);
            // `godot --path . -- --autostart` skips the menu (handy for quick tests).
            if (System.Array.IndexOf(args, "--autostart") >= 0 && !Online) StartMatch();
        }

        /// <summary>--tuning=FILE: shared values (the dev menu's export format) for this run only; tuning.txt is not touched. Put
        /// in as tuning.txt is at launch, so a smoke test's host starts with the values a player's does.</summary>
        private static void ReadTuningArg(string file)
        {
            string path = file.StartsWith("user://") || file.StartsWith("res://") ? ProjectSettings.GlobalizePath(file) : file;
            try { Tuning.Import(System.IO.File.ReadAllText(path)); GD.Print($"[tuning] {path}: {Tuning.ExportShared().Replace('\n', ';')}"); }
            catch (System.Exception e) { GD.Print($"[tuning] could not read {path}: {e.Message}"); }
        }

        /// <summary>
        /// Online launch options: --host, --join=ADDRESS, --port=N, --name=NAME, --netlag=MS, --netloss=PERCENT, --botseat,
        /// --netstats, --autostart=N (host: launch once N people are in), --quit=S (quit S seconds into a match; exit 1 if none starts), --token=HEX
        /// (this copy's seat key instead of the install's, so two copies on one PC can each rejoin), --norecord (no replays or
        /// net logs, issue #94), --portmap (open the port by UPnP without asking), --noportmap (never ask), --noupdatecheck (don't
        /// ask GitHub whether a newer release is out, issue #127), --fetchdebrief (a client: at the results screen fetch the host's
        /// replay, play its debrief at 8x and quit at its end; issue #139). Offline too: --botseat (a bot flies your jet, for
        /// headless matches), --bots=easy|medium|hard (the bots' level for this run, not saved), --debrief=FILE (open a replay's debrief, play it at 8x, quit at its end; issue #137) and
        /// --tuning=FILE (shared dev-menu values for this run only, e.g. a short match for a smoke test) and --feedbackurl=URL
        /// (where "Send feedback" goes, for trying a relay). Without port forwarding, by hole punching: --host --direct=ADDRESS (the
        /// friend's; several with commas), --direct=ADDRESS alone (the host's), and --stun=SERVER,SERVER (ask these for our
        /// public address; without it --quit and --shot runs ask nobody).
        /// </summary>
        private void ReadNetArgs(string[] args)
        {
            string join = null;
            bool host = false;
            foreach (string a in args)
            {
                string v = a.Contains('=') ? a.Substring(a.IndexOf('=') + 1) : "";
                if (a == "--host") host = true;
                else if (a.StartsWith("--join=")) join = v;
                else if (a.StartsWith("--port=") && int.TryParse(v, out int port)) Port = port;
                else if (a.StartsWith("--name=")) PlayerName = LobbyPlayer.CleanName(v, PlayerName);
                else if (a.StartsWith("--netlag=") && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float lag)) _netLag = lag / 1000f;
                else if (a.StartsWith("--netloss=") && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float loss)) _netLoss = loss / 100f;
                else if (a == "--botseat") _botSeat = true;
                else if (a.StartsWith("--ffa=") && int.TryParse(v, out int ffa)) FreeForAll = Mathf.Clamp(ffa, NetConfig.MinFreeForAll, NetConfig.MaxFreeForAll);
                else if (a == "--airfield") Airfield = true;
                else if (a == "--jet=radius") PlayerJet = AircraftType.RadiusJet; // the smoke test flies one of each
                else if (a == "--jet=rate") PlayerJet = AircraftType.RateJet;
                else if (a.StartsWith("--bots=")) { for (int i = 0; i < BotLevels.All.Count; i++) if (BotLevels.All[i].Name.Equals(v, System.StringComparison.OrdinalIgnoreCase)) _botsArg = i; }
                else if (a == "--netstats") _netStats = true;
                else if (a == "--norecord") PlaytestRecorder.Enabled = false;
                else if (a == "--portmap") _forcePortMap = true;
                else if (a == "--noportmap") _noPortMap = true;
                else if (a.StartsWith("--token=") && ulong.TryParse(v, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out ulong token)) _tokenOverride = token;
                else if (a.StartsWith("--autostart=") && int.TryParse(v, out int n)) _autoLaunchPlayers = n;
                else if (a.StartsWith("--quit=") && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float q)) _quitAfter = q;
                else if (a == "--fetchdebrief") _fetchDebrief = true;
                else if (a == "--hostdebrief") _hostDebrief = true;
                else if (a.StartsWith("--tuning=")) ReadTuningArg(v);
                else if (a.StartsWith("--feedbackurl=")) Feedback.RelayUrl = v;
                else if (a.StartsWith("--direct=")) _directArg = v;
                else if (a.StartsWith("--stun=")) { _stunServers = v.Split(','); _askAddress = true; }
            }
            if (FreeForAll > 0) Airfield = false;
            _askAddress |= _quitAfter <= 0f && _shotDir == null;
            if (host) HostGame();
            if (_directArg != null) OpenDirect();
            else if (!host && join != null) JoinGame(join);
        }

        /// <summary>Closing the game writes the match being recorded and the net logs (issue #94).</summary>
        public override void _ExitTree()
        {
            PlayerSettings.Save();
            _evidence.EndMatch();
            _evidence.EndClient();
            // Close the router's port before the process goes: at most a second, and only when one is held.
            if (_portMapId != 0) { _portMapper.Stop(); _portMapId = 0; _portMapper.WaitIdle(1000); }
        }

        public override void _Input(InputEvent e)
        {
            InputReader.Feed(e);
            if (e is not InputEventJoypadMotion axis || Mathf.Abs(axis.AxisValue) > 0.3f) _breakTouched = Now; // a resting stick drifts
            if (e is InputEventMouseMotion m && Input.MouseMode == Input.MouseModeEnum.Captured && Keybinds.MouseLook) _chase.AddMouse(m.ScreenRelative * MouseSensitivity);
        }

        // ------------------------------------------------------------------ match lifecycle

        public void StartMatch()
        {
            _seed++;

            // Built from a match start as online, so a replay can build it again (issue #94): our jet first, our wingmen
            // in formation on it, the enemy on a plan.
            var start = new MatchStart { Seed = _seed, TeamSize = TeamSize, FreeForAll = FreeForAll, Airfield = Airfield && FreeForAll == 0, Level = BotLevel, Tuning = Tuning.ShareForMatch() };
            start.Humans.Add(new MatchHuman { PlayerId = 0, Slot = 0, Name = "You", Jet = PlayerJet });
            if (FreeForAll == 0 && !start.Airfield) start.Plan[1] = (int)(new SimRandom(_seed ^ 0x5bd1e995).NextUInt() % (uint)Plans.All.Count);
            FlyOffline(start);
        }

        private void FlyOffline(MatchStart start)
        {
            ClearViews();
            KillFeed.Clear();
            World = MatchSetup.Create(start, Terrain);
            Player = World.Aircraft[0];
            Pilot = new PlayerPilot();
            Player.Pilot = _shotDir != null ? _shotPilot = new ShotPilot(new BotBrain(1)) : _botSeat ? new BotBrain(1) { Level = BotLevels.All[BotLevel] } : (IPilot)Pilot; // the screenshot run and --botseat let a bot fly
            int n = 1;
            foreach (var a in World.Aircraft) if (!a.IsPlayer) a.Name = $"{(a.Team == Player.Team ? "Wing" : "Bandit")} {n++}";
            EnemyPlan = PlanOf(start, 1);
            Net = null;
            if (!NetPlaytest.On || _shotDir != null) _evidence.BeginMatch(start, World, null);
            else
            {
                _evidence.EndMatch(); // the network test session isn't recorded
                // The world set up above becomes the server; the player flies, sees and hears a client's copy of it.
                Net = new NetSession(World, MatchSetup.Build(start, Terrain), Player.Id, Pilot,
                    NetPlaytest.Latency, NetPlaytest.Jitter, NetPlaytest.Loss, _seed);
                World = Net.View;
                Player = World.Get(Player.Id);
            }
            BeginMatchViews(start);
        }

        /// <summary>Builds the views for <see cref="World"/> and starts flying: shared by offline, host and client.</summary>
        private void BeginMatchViews(MatchStart start)
        {
            _matchLevel = start.Level;
            _scenery.Show(World.Terrain, World.Airfield);
            _fieldFell = false;
            _breakDebriefed = false;
            if (_netStats && World.Airfield != null) GD.Print($"[round] {World.Round + 1} begins");
            if (World.Airfield != null) _field = new AirfieldView(_worldRoot, _scenery, World.Airfield);
            foreach (var a in World.Aircraft)
            {
                var view = new Node3D { Name = $"Jet {a.Id}" };
                var jet = new JetModel { Tint = Visuals.TeamColor(a.Team), Look = a.Def.Look };
                view.AddChild(jet);
                _worldRoot.AddChild(view);
                view.Position = a.Position.G();
                view.Quaternion = a.Rotation.G();
                _aircraftViews[a.Id] = view;
                _jets[a.Id] = jet;
            }

            TimeScale = 1f;
            SpectateTarget = null;
            DesignatedId = -1;
            DesignationLost = false;
            Padlock = false;
            _following = null;
            _accumulator = 0f;
            Toast = null;
            ToastUntil = DeniedUntil = HitMarkerUntil = 0f;
            _chase.Reset(Player.Rotation.G());
            Phase = Phase.Playing;
            SetTsdLarge(false);
            BeginTape(start);
        }

        /// <summary>Attack and defend's first round is over, and the second is about to begin with the sides changed over.</summary>
        public bool RoundBreak => Phase == Phase.Over && World != null && World.RoundToCome;
        /// <summary>Seconds the first round's result is up before its debrief opens (owner, 2026-12-30: a debrief between the rounds).</summary>
        private const double RoundBreakSeconds = 4.0;
        /// <summary>
        /// Online the host starts the second round. Seconds without the host touching anything after which it starts by itself, so
        /// a host who walked off holds nobody up; a copy flown by a bot (--botseat) has nobody to wait for.
        /// </summary>
        private double BreakIdleSeconds => _botSeat ? 12.0 : 120.0;
        private bool _breakDebriefed; // the debrief between the rounds has opened by itself: once is enough
        private double _breakTouched; // when a key, button, stick or the mouse last moved

        /// <summary>Between the rounds with the second one ours to start, whether on the first one's results or in its debrief.</summary>
        public bool CanStartRound => !IsClient && World != null && World.RoundToCome && (RoundBreak || (Phase == Phase.Debrief && _debriefFrom == Phase.Over));

        /// <summary>A friend between the rounds: the host starts the second.</summary>
        public bool AwaitingRound => IsClient && World != null && World.RoundToCome;

        /// <summary>Hosting, seconds until the second round starts by itself unless the host does something. Null offline: nobody waits there.</summary>
        public double? RoundStartsIn => CanStartRound && Server != null && _breakDebriefed ? System.Math.Max(0.0, BreakIdleSeconds - (Now - _breakTouched)) : null;

        /// <summary>Every frame between the rounds: the debrief opens once by itself; without a recording to show, the second round follows.</summary>
        private void RoundBreakFrame()
        {
            if (!CanStartRound || KillCamOn) return;
            if (RoundStartsIn is 0.0) { NextRound(); return; }
            if (_breakDebriefed || Phase != Phase.Over || (!Online && MenuOpen) || Now - _overSince <= RoundBreakSeconds) return;
            _breakDebriefed = true;
            _breakTouched = Now;
            if (_netStats) GD.Print($"[round] over: {(CanDebriefMatch ? "its debrief opens" : "no recording to debrief")}");
            if (CanDebriefMatch) OpenMatchDebrief();
            else NextRound();
        }

        /// <summary>The second round, straight away: offline here, online the host begins it for everyone. Closes the debrief first.</summary>
        public void NextRound()
        {
            if (!CanStartRound) return;
            EndDebrief();
            if (Server != null) FlyHosted(Server.CreateRound(World));
            else if (!IsClient)
            {
                var start = _matchStart.NextRound(World);
                start.Tuning = Tuning.ShareForMatch(); // F1 may have changed it since: the replay needs what is flown
                FlyOffline(start);
            }
        }

        /// <summary>Fly again: offline a new match, online the host launches the next one for everyone.</summary>
        public void Restart()
        {
            if (Server != null) LaunchOnline();
            else if (!IsClient) StartMatch();
        }

        // ------------------------------------------------------------------ online

        private ITransport Wrap(ITransport t) => _netLag > 0f || _netLoss > 0f ? new LaggyTransport(t, _netLag, _netLoss, System.Environment.TickCount, _netLag * 0.2f) : t;
        private static double Now => Time.GetTicksMsec() / 1000.0;

        /// <summary>Become the server: open the port and show the lobby.</summary>
        public void HostGame()
        {
            LeaveOnline();
            try
            {
                DirectSocket = UdpTransport.Host(Port);
                Server = new OnlineHost(Wrap(DirectSocket), PlayerName) { TeamSize = TeamSize, FreeForAll = FreeForAll, Airfield = Airfield, Level = BotLevel };
            }
            catch (System.Exception e)
            {
                NetMessage = $"Couldn't host on port {Port}: {e.Message}";
                return;
            }
            FindAddress();
            NetOfferUpdate = false;
            if (_forcePortMap || (!_noPortMap && FileAccess.FileExists(PortMapPath))) OpenPort(false);
            else PortMapAsk = !_noPortMap;
            NetNotes.Clear();
            NetMessage = null;
            Phase = Phase.Lobby;
            UpdateCursor();
        }

        /// <summary>The host said yes: ask the router to open <see cref="Port"/> while hosting; <paramref name="remember"/> skips the question next time.</summary>
        public void OpenPort(bool remember)
        {
            PortMapAsk = false;
            if (Server == null) return;
            _portMapId = _portMapper.Start(Port);
            _lastPortState = null;
            if (remember)
            {
                using var f = FileAccess.Open(PortMapPath, FileAccess.ModeFlags.Write);
                f?.StoreString("yes");
            }
        }

        /// <summary>Close the port now and ask again next time.</summary>
        public void ClosePort()
        {
            PortMapAsk = false;
            if (_portMapId != 0) _portMapper.Stop();
            _portMapId = 0;
            if (FileAccess.FileExists(PortMapPath)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(PortMapPath));
        }

        public void DeclinePort() => PortMapAsk = false;

        /// <summary>Ask which address this PC has on the internet. Hosting goes on whatever comes of it.</summary>
        public void FindAddress() { if (_askAddress && DirectSocket != null) DirectSocket.Lookup = new AddressLookup(_stunServers); }
        public bool CanFindAddress => DirectSocket?.Lookup != null;
        public bool FindingAddress => DirectSocket?.Lookup?.Status == AddressLookup.State.Asking;

        /// <summary>
        /// What friends on the internet type, or null when not known. A router that has the public address itself is believed
        /// first: with a VPN on this PC, a server outside would see the VPN's.
        /// </summary>
        public string FriendsType
        {
            get
            {
                string address = PortMapStatus is { State: PortMapSession.State.Opened } pm ? pm.Address
                    : DirectSocket?.Lookup?.Address?.Address.ToString();
                return address == null || Port == NetConfig.DefaultPort ? address : $"{address}:{Port}";
            }
        }

        /// <summary>This hosting's port mapping, or null when it didn't ask for one.</summary>
        public PortMapper.Snapshot PortMapStatus => _portMapId != 0 && _portMapper.Status.Id == _portMapId ? _portMapper.Status : null;

        /// <summary>The join screen: games on the LAN, or type an address.</summary>
        public void OpenJoin()
        {
            LeaveOnline();
            try { Finder = new LanFinder(Port); } catch (System.Exception) { Finder = null; }
            Phase = Phase.Join;
            UpdateCursor();
        }

        /// <summary>
        /// Connect without port forwarding: find this copy's public address, to swap with the friend's. The host does it on the
        /// socket it already hosts on; from the join screen a new socket is made, which then plays the match.
        /// </summary>
        public void OpenDirect()
        {
            if (Server == null)
            {
                var finder = Finder; // the games on this network stay listed beside it
                Finder = null;
                LeaveOnline();
                Finder = finder;
                try { DirectSocket = UdpTransport.JoinLater(Port); }
                catch (System.Exception e) { NetMessage = "Couldn't open a connection: " + e.Message; return; }
                NetMessage = null;
                Phase = Phase.Join;
                UpdateCursor();
            }
            DirectSocket.Lookup ??= new AddressLookup(_stunServers);
            DirectOpen = true;
            DirectNote = null;
        }

        /// <summary>Host: hide the panel. A friend already connected stays.</summary>
        public void CloseDirect()
        {
            DirectOpen = false;
            if (DirectSocket != null) DirectSocket.Punch = null;
        }

        /// <summary>Both sides press this within <see cref="HolePunch.Window"/> of each other, each with the other's address.</summary>
        public void ConnectDirect()
        {
            if (DirectSocket == null || Client != null) return;
            var friend = HolePunch.ReadAddress(FriendAddress, DirectSocket.Lookup?.Address, out DirectNote);
            if (friend == null) return;
            if (Server != null) { DirectSocket.Punch = new HolePunch(friend); return; }
            DirectSocket.SetHost(friend);
            _directJoin = true;
            Finder?.Dispose();
            Finder = null;
            BeginClient(DirectSocket);
            Client.ConnectWindow = HolePunch.Window;
            Client.NoAnswer = "No answer from your friend in a minute. Check both addresses and that you both pressed Connect, then try again. " +
                "If it keeps failing, your routers don't allow it: try with the other one of you hosting, or use port forwarding.";
        }

        private void PollDirect(double now)
        {
            // Until it has a host the socket is nobody's: this sends the lookup's questions and takes the answers.
            if (DirectSocket != null && Server == null && Client == null)
            {
                DirectSocket.Update(now);
                DirectSocket.Receive(out _, out _, out _);
            }
            var look = DirectSocket?.Lookup;
            if (look == null) return;
            // No addresses in the log: players send it in with their reports.
            string state = $"lookup {look.Status}, port varies {look.PortVaries?.ToString() ?? "unknown"}, changed {look.Changed}, friend {(Client != null ? Client.State.ToString() : DirectSocket.Punch?.Status.ToString() ?? "not tried")}";
            if (state != _lastDirectState) GD.Print("[direct] " + state);
            _lastDirectState = state;
            if (_directArg != null && look.Status == AddressLookup.State.Found && DirectSocket.Punch?.Status != HolePunch.State.Trying)
            {
                int comma = _directArg.IndexOf(','); // the next friend once this one is through
                FriendAddress = comma < 0 ? _directArg : _directArg.Substring(0, comma);
                _directArg = comma < 0 ? null : _directArg.Substring(comma + 1);
                ConnectDirect();
                if (DirectNote != null) GD.Print("[direct] " + DirectNote);
            }
        }

        /// <summary>
        /// This install's seat key (docs/network.md, "A friend who drops out"): a random 64-bit number made once and kept in
        /// <see cref="TokenPath"/>, or --token. Not a password: it only lets the same player take their jet back after a drop.
        /// </summary>
        private ulong PlayerToken()
        {
            if (_tokenOverride != 0) return _tokenOverride;
            if (FileAccess.FileExists(TokenPath))
            {
                using var r = FileAccess.Open(TokenPath, FileAccess.ModeFlags.Read);
                if (r != null && ulong.TryParse(r.GetAsText().Trim(), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out ulong kept) && kept != 0) return kept;
            }
            ulong token = 0;
            while (token == 0) token = System.BitConverter.ToUInt64(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8), 0);
            using var w = FileAccess.Open(TokenPath, FileAccess.ModeFlags.Write);
            if (w != null) w.StoreString(token.ToString("x16"));
            else GD.PushWarning("Could not save the player token: " + FileAccess.GetOpenError());
            return token;
        }

        public void JoinGame(string address)
        {
            address = (address ?? "").Trim();
            if (address.Length == 0) { NetMessage = "Type the host's address first"; return; }
            LeaveOnline();
            JoinAddress = address;
            try
            {
                BeginClient(UdpTransport.Join(address, Port));
            }
            catch (System.Exception e)
            {
                NetMessage = $"Couldn't reach {address}: {e.Message}";
                Phase = Phase.Join;
            }
        }

        private void BeginClient(ITransport transport)
        {
            Client = new OnlineClient(Wrap(transport), PlayerName, Terrain, PlayerToken()) { BotSeat = _botSeat };
            NetNotes.Clear();
            NetMessage = null;
            NetOfferUpdate = false;
            _evidence.BeginClient(Client);
            Phase = Phase.Lobby;
            UpdateCursor();
        }

        /// <summary>Host: start the match for everyone in the lobby.</summary>
        public void LaunchOnline()
        {
            if (Server == null) return;
            Server.TeamSize = TeamSize;
            Server.FreeForAll = FreeForAll;
            Server.Airfield = Airfield;
            Server.Level = BotLevel;
            FlyHosted(Server.CreateMatch(++_seed));
        }

        private void FlyHosted(MatchStart s)
        {
            ClearViews();
            KillFeed.Clear();
            World = MatchSetup.Create(s, Terrain);
            Player = World.Get(s.SlotOf(0));
            Pilot = Player.Pilot as PlayerPilot ?? new PlayerPilot();
            Player.Pilot = _botSeat ? new BotBrain(1) { Level = BotLevels.All[BotLevel] } : (IPilot)Pilot;
            Server.BeginMatch(World, s);
            _evidence.BeginMatch(s, World, Server);
            EnemyPlan = s.FreeForAll > 0 || s.Airfield ? null : PlanOf(s, 1 - Player.Team);
            BeginMatchViews(s);
        }

        /// <summary>The plan a bot team flew, if it flew one: Hard bots make their own way in (sim/bots/Team.cs) whatever the draw says.</summary>
        private static TeamPlan PlanOf(MatchStart s, int team) => BotLevels.All[s.Level] != BotLevels.Hard && s.Plan[team] >= 0 && s.Plan[team] < Plans.All.Count ? Plans.All[s.Plan[team]] : null;

        /// <summary>Client: the host launched and our mirror of the match is ready.</summary>
        private void StartClientMatch()
        {
            ClearViews();
            KillFeed.Clear();
            World = Client.World;
            Player = Client.Jet;
            Pilot = Client.Pilot;
            EnemyPlan = Client.Match.FreeForAll > 0 || Client.Match.Airfield ? null : PlanOf(Client.Match, 1 - Player.Team);
            BeginMatchViews(Client.Match);
        }

        /// <summary>Back to the lobby after a match (the host takes everyone; a client follows the host).</summary>
        public void BackToLobby()
        {
            _evidence.EndMatch();
            if (Server != null) Server.EndMatch();
            ClearViews();
            TsdLarge = false;
            World = null;
            Player = null;
            Pilot = null;
            SpectateTarget = null;
            var to = Online ? Phase.Lobby : Phase.Menu;
            if (!KeepDebrief(to)) Phase = to;
            UpdateCursor();
        }

        /// <summary>Stop hosting or leave the game, and go back to the menu.</summary>
        public void LeaveOnline(string message = null, bool offerUpdate = false)
        {
            bool was = Online || Finder != null || DirectSocket != null;
            _evidence.EndMatch();
            _evidence.EndClient();
            Server?.Dispose();
            Server = null;
            Client?.Dispose();
            Client = null;
            Finder?.Dispose();
            Finder = null;
            DirectSocket?.Dispose();
            DirectSocket = null;
            DirectOpen = _directJoin = false;
            DirectNote = null;
            if (_portMapId != 0) _portMapper.Stop();
            _portMapId = 0;
            PortMapAsk = false;
            if (message != null) { NetMessage = message; NetOfferUpdate = offerUpdate; }
            if (was) ReturnToMenu();
        }

        private void PollNetwork()
        {
            double now = Now;
            Finder?.Poll(now);
            PollDirect(now);
            if (Server != null)
            {
                Server.HostPlayer.Name = PlayerName;
                Server.HostPlayer.Jet = PlayerJet;
                if (Phase == Phase.Lobby) { Server.TeamSize = TeamSize; Server.FreeForAll = FreeForAll; Server.Airfield = Airfield; Server.Level = BotLevel; }
                Server.Poll(now);
                foreach (var n in Server.Notices) Note(n);
                Server.Notices.Clear();
                if (Phase == Phase.Lobby && _autoLaunchPlayers > 0 && Server.Players.Count >= _autoLaunchPlayers) { _autoLaunchPlayers = 0; LaunchOnline(); }
            }
            if (Client != null)
            {
                Client.Name = PlayerName;
                Client.JetType = PlayerJet;
                Client.Poll(now);
                if (Client.State == OnlineClient.Status.Closed)
                {
                    _evidence.Poll(now);
                    // Never got through without port forwarding: back to that panel for another try, not to the menu.
                    if (_directJoin && Client.MyId < 0 && Client.RefusedBy == null)
                    {
                        string why = Client.CloseReason;
                        OpenDirect();
                        DirectNote = why;
                        return;
                    }
                    LeaveOnline(Client.CloseReason, Client.ShouldUpdate); // refused for an older build: the update button too
                    // A lagging client's world runs behind the host's, so the host can reach --quit and close first. A debrief
                    // already open stays (its replay is all here); --fetchdebrief quits at its end.
                    if (_quitArmed && Phase != Phase.Debrief) GetTree().Quit();
                    return;
                }
                foreach (var n in Client.Notices) Note(n);
                Client.Notices.Clear();
                // The host started the next match: a debrief still open closes first (before the host's values go in).
                if (Client.MatchWaiting && Phase == Phase.Debrief) ForceCloseDebrief();
                if (Client.MatchWaiting && DevOpen) CloseDev(); // saves our own values before the host's go in
                if (Client.TakeMatch()) StartClientMatch();
                // While reconnecting the last picture of the match stays on screen (the client's own world is gone until the start).
                else if (World != null && Client.State != OnlineClient.Status.InMatch && Client.State != OnlineClient.Status.Reconnecting) BackToLobby();
            }
            FollowHostDebrief();
            _evidence.Poll(now);
            if (Server != null && !_evidence.LogsHost) Server.LogEvents.Clear(); // in the lobby nobody takes them
            var pm = PortMapStatus;
            if (_netStats && pm != null && pm.State != _lastPortState)
            {
                _lastPortState = pm.State;
                GD.Print($"[net] port map: {pm.State} {pm.Address} port {pm.Port} lease {pm.Lease} s");
            }
            if (_netStats && now >= _nextStats)
            {
                _nextStats = now + 5.0;
                if (Server != null) GD.Print($"[net] host: {Server.RemoteCount} remote, snapshot {Server.LastPacketBytes} B (mean {Server.MeanPacketBytes:0}, largest {Server.MaxPacketBytes}, {Server.LeftOut} left out), phase {Phase}, t={World?.Time ?? 0:0}");
                if (Client != null) GD.Print($"[net] client: {Client.State}, round trip {Client.RoundTrip * 1000:0} ms, correction {Client.LastCorrection:0.00} m (max {Client.MaxCorrection:0.00}), snapshot {Client.LastSnapshotBytes} B (mean {Client.MeanSnapshotBytes:0}, largest {Client.MaxSnapshotBytes}), {Client.Snapshots} received, t={World?.Time ?? 0:0}");
            }
            if (Phase != Phase.Over || KillCamOn) _overSince = now;
            if (_quitAfter > 0f && World != null) _quitArmed = true;
            // --quit 5 s after the match ends, but not while a friend is fetching the replay or ours is downloading.
            bool sharing = Server != null && now - Server.LastReplayAsk < 3.0;
            if (_quitAfter > 0f && World != null && (World.Time >= _quitAfter || (now - _overSince > 5.0 && !RoundBreak && !sharing && !_hostDebrief && (!IsClient || !_fetchDebrief))))
            { LeaveOnline(); GetTree().Quit(); }
            // No match, so the clock above never runs (e.g. the port was taken): don't leave the copy running for good.
            else if (_quitAfter > 0f && !_quitArmed && _debriefArg == null && ((Phase == Phase.Menu && !Online && _shotDir == null) || now > QuitWait))
            {
                GD.Print($"[quit] no match started ({Phase}): {NetMessage ?? DirectNote ?? "nobody launched one"}");
                LeaveOnline();
                GetTree().Quit(1);
            }
        }

        private void Note(string text)
        {
            NetNotes.Add(text);
            if (NetNotes.Count > 6) NetNotes.RemoveAt(0);
            if (World != null) AddFeed(text);
        }

        public void StartJetShow()
        {
            var args = OS.GetCmdlineUserArgs();
            Node3D show = System.Array.IndexOf(args, "--jetshow") >= 0 ? new JetShow() : System.Array.Exists(args, a => a.StartsWith("--scenery=")) ? new SceneryShots()
                : System.Array.Exists(args, a => a.StartsWith("--riverclip=")) ? new RiverClip() : new VapourClip();
            GetTree().Root.AddChild(show);
            GetTree().CurrentScene = show;
            QueueFree();
        }

        /// <summary>The flight model on its own: one jet, no combat.</summary>
        public void StartFlightTest() => GetTree().ChangeSceneToFile("res://game/flight/FlightLab.tscn");

        public void ReturnToMenu()
        {
            if (Online && Phase != Phase.Lobby && Phase != Phase.Menu)
            {
                // From a match: the host takes everyone back to the lobby; a client leaves the game.
                if (Server != null) { BackToLobby(); return; }
                LeaveOnline();
                return;
            }
            _evidence.EndMatch();
            ClearViews();
            TsdLarge = false;
            World = null;
            Net = null;
            Player = null;
            Pilot = null;
            SpectateTarget = null;
            if (!KeepDebrief(Phase.Menu))
            {
                Phase = Phase.Menu;
                _scenery.Show(_scenery.Terrain); // no runway or scorch marks left behind the menu
            }
            _lastReplayChecked = -10.0; // the match just left may have written one
            UpdateCursor();
        }

        // ------------------------------------------------------------------ debrief (issue #137)

        /// <summary>
        /// The results screen can open this match's debrief: offline or hosted here and recorded, or on a client the host's
        /// (issue #139): a client fetches the host's replay as soon as the match ends, and watches the host's debrief.
        /// </summary>
        public bool CanDebriefMatch => Phase == Phase.Over && !KillCamOn && Net == null && (IsClient ? Client.LastMatchId >= 0 : _evidence.LastBytes != null);

        /// <summary>On a client: the download of this match's replay from the host, once asked for (null otherwise).</summary>
        public ReplayDownload DebriefDownload => IsClient && Client.Replay != null && Client.Replay.MatchId == Client.LastMatchId ? Client.Replay : null;

        /// <summary>On a client: the host has this match's debrief open.</summary>
        public bool HostDebriefOpen => IsClient && Client.HostDebrief != null && Client.HostDebrief.Open;

        /// <summary>The player's own HUD, now.</summary>
        public HudView LiveView()
        {
            var v = _liveView;
            v.World = World;
            v.Me = Player;
            v.Live = true;
            v.DesignatedId = DesignatedId;
            v.DesignatedPoint = DesignatedPoint();
            v.DesignationLost = DesignationLost;
            v.Padlock = Padlock;
            v.TsdLarge = TsdLarge;
            v.TsdZoom = _hud.TsdZoom;
            v.Feed = KillFeed;
            v.Toast = World.Time < ToastUntil ? Toast : null;
            v.ToastColor = ToastColor;
            v.HitMarker = World.Time < HitMarkerUntil;
            v.ShotRefused = World.Time < DeniedUntil;
            v.AimRange = _aimRange;
            return v;
        }
        private readonly HudView _liveView = new HudView();

        /// <summary>A client is watching the host's debrief (no controls).</summary>
        public bool WatchingHostDebrief => _watching && Phase == Phase.Debrief;

        /// <summary>The host's name, as a client knows it.</summary>
        public string HostDisplayName => IsClient && !string.IsNullOrEmpty(Client.HostName) ? Client.HostName : "the host";

        /// <summary>Online, the host's debrief is everyone's: the host's results screen says so.</summary>
        public bool DebriefIsShared => Server != null && Server.RemoteCount > 0;

        /// <summary>The results screen's Debrief button: on a client it shows the download and whether the host has it open.</summary>
        public string DebriefButtonLabel
        {
            get
            {
                if (!IsClient) return "<b>Debrief (D)</b>";
                var d = DebriefDownload;
                if (d != null && d.State == ReplayDownload.Status.Failed) return "<b>Debrief (D)</b>: try again";
                if (d != null && d.State == ReplayDownload.Status.Fetching) return $"Debrief: downloading {d.Progress * 100f:0}%";
                if (d == null || d.State != ReplayDownload.Status.Done) return d != null && d.HostNotReady ? "Debrief: the host is finishing" : "Debrief: asking the host";
                return HostDebriefOpen ? "<b>Watch the host's debrief (D)</b>" : "Debrief: waiting for the host";
            }
        }

        /// <summary>
        /// The match under an open debrief went away (the host went back to the lobby, the game left the session): the
        /// debrief stays open, and leaving it goes to <paramref name="to"/>. False if no debrief is open.
        /// </summary>
        private bool KeepDebrief(Phase to)
        {
            if (Phase != Phase.Debrief) return false;
            _debriefFrom = to;
            return true;
        }

        /// <summary>Closes the debrief even while it is being built (the host started the next match).</summary>
        private void ForceCloseDebrief()
        {
            if (Phase != Phase.Debrief) return;
            _debrief.Close(); // waits for a build under way, then puts the dev menu's values back
            _watching = false;
            _worldRoot.Visible = true;
            Phase = _debriefFrom == Phase.Lobby && Online ? Phase.Lobby : Phase.Menu;
            Cam.Position = new Vector3(0, 6000, 14000);
            Cam.RotationDegrees = new Vector3(-10f, 0f, 0f);
            UpdateCursor();
        }

        /// <summary>
        /// Online, the host drives the debrief and everyone else watches (docs/network.md, "The debrief online"). A client
        /// fetches the host's replay when the match ends; once it has it, its debrief opens when the host's does, follows
        /// the host's playhead, camera and switches, and closes when the host's does. --hostdebrief and --fetchdebrief are
        /// the smoke test's two sides of it.
        /// </summary>
        private void FollowHostDebrief()
        {
            if (Server != null && _hostDebrief && Phase == Phase.Over && !RoundBreak && CanDebriefMatch && Now - _overSince > 4.0) OpenMatchDebrief();
            if (!IsClient) return;
            var d = DebriefDownload;
            if (Phase == Phase.Over && Client.LastMatchId >= 0 && d == null) { Client.FetchReplay(); d = DebriefDownload; }
            if (_fetchDebrief && d != null && !_fetchReported && !d.Active)
            {
                _fetchReported = true;
                if (d.State == ReplayDownload.Status.Failed) { GD.Print($"[debrief] could not fetch the host's replay: {d.Error}"); LeaveOnline(); GetTree().Quit(1); return; }
                GD.Print($"[debrief] fetched the host's replay: {d.Size} bytes in {d.Finished - d.Started:0.0} s, {d.ChunkCount} chunks, " +
                         $"{d.Duplicates} repeats, {d.Restarts} restarts, hash ok");
            }
            var host = Client.HostDebrief;
            bool open = host != null && host.Open;
            if (!open) _stopWatching = false;
            if (Phase == Phase.Over && !KillCamOn && open && !_stopWatching && d != null && d.State == ReplayDownload.Status.Done)
            {
                BeginDebrief(d.Bytes, host.FollowJet, 0f);
                _watching = true;
                _mirrored = -1;
                if (_netStats && AwaitingRound) GD.Print("[round] over: watching the host's debrief of it");
            }
            else if (Phase == Phase.Debrief && _watching && !open && !_fetchDebrief) CloseDebrief();
            if (Phase == Phase.Debrief && _watching && open && _debrief.State == DebriefScreen.Status.Ready && Client.HostDebriefCount != _mirrored)
            {
                _debrief.Player.Mirror(host);
                _mirrored = Client.HostDebriefCount;
            }
        }

        /// <summary>The newest replay on disk, for the menu's "Debrief last match" (looked up at most once a second), or null.</summary>
        public string LastReplayFile
        {
            get
            {
                if (Now - _lastReplayChecked > 1.0) { _lastReplayFile = PlaytestRecorder.Newest(); _lastReplayChecked = Now; }
                return _lastReplayFile;
            }
        }

        /// <summary>The debrief viewer (the HUD draws its controls).</summary>
        public DebriefScreen DebriefView => _debrief;

        /// <summary>
        /// The results screen's Debrief: this match, following our jet. On the host, everyone in the session watches it; on
        /// a client it is the host's debrief (it opens when the host's is open and the replay is in), or a failed download
        /// tried again.
        /// </summary>
        public void OpenMatchDebrief()
        {
            if (!CanDebriefMatch) return;
            if (IsClient)
            {
                _stopWatching = false;
                if (DebriefDownload?.State == ReplayDownload.Status.Failed) Client.FetchReplay();
                return;
            }
            _sharingDebrief = Server != null;
            BeginDebrief(_evidence.LastBytes, Player?.Id ?? -1, _hostDebrief ? 8f : 0f);
        }

        /// <summary>The menu's "Debrief last match": the newest file in user://replays/.</summary>
        public void OpenLastDebrief()
        {
            if (Phase != Phase.Menu) return;
            string file = PlaytestRecorder.Newest();
            if (file == null) { NetMessage = "No match recorded yet"; return; }
            byte[] bytes;
            try { bytes = System.IO.File.ReadAllBytes(file); }
            catch (System.Exception e) { NetMessage = $"Couldn't read {System.IO.Path.GetFileName(file)}: {e.Message}"; return; }
            BeginDebrief(bytes, -1, 0f);
        }

        private void BeginDebrief(byte[] bytes, int followJet, float autoplay)
        {
            _debriefFrom = Phase;
            NetMessage = null;
            _worldRoot.Visible = false;
            _flightHud.Visible = false;
            TsdLarge = false;
            Phase = Phase.Debrief;
            _debrief.Open(bytes, followJet, autoplay);
            _debrief.Watching = false;
            _debriefSince = Now;
            UpdateCursor();
        }

        /// <summary>Leave the debrief: back to the results screen or the menu it was opened from.</summary>
        public void CloseDebrief()
        {
            if (Phase != Phase.Debrief || _debrief.State == DebriefScreen.Status.Preparing) return;
            if (_watching && HostDebriefOpen) _stopWatching = true; // left the host's debrief: not reopened until the host's next
            _watching = false;
            ShareDebrief(false);
            _debrief.Close();
            if (World != null) _scenery.Show(World.Terrain, World.Airfield); // the debrief may have been of a match somewhere else
            _worldRoot.Visible = true;
            Phase = _debriefFrom == Phase.Over && World != null ? Phase.Over : _debriefFrom == Phase.Lobby && Online ? Phase.Lobby : Phase.Menu;
            if (Phase == Phase.Menu)
            {
                Cam.Position = new Vector3(0, 6000, 14000);
                Cam.RotationDegrees = new Vector3(-10f, 0f, 0f);
            }
            UpdateCursor();
        }

        private void OpenDebriefArg()
        {
            string path = _debriefArg.StartsWith("user://") || _debriefArg.StartsWith("res://") ? ProjectSettings.GlobalizePath(_debriefArg) : _debriefArg;
            byte[] bytes;
            try { bytes = System.IO.File.ReadAllBytes(path); }
            catch (System.Exception e) { GD.Print($"[debrief] could not read {path}: {e.Message}"); GetTree().Quit(1); return; }
            GD.Print($"[debrief] opening {path} ({bytes.Length} bytes)");
            BeginDebrief(bytes, -1, 8f);
        }

        /// <summary>The host's debrief to everyone in the session, or that it closed.</summary>
        private void ShareDebrief(bool open)
        {
            if (!_sharingDebrief || Server == null) return;
            Server.ShowDebrief(open && _debrief.State == DebriefScreen.Status.Ready ? _debrief.Player : null);
            if (!open) _sharingDebrief = false;
        }

        /// <summary>A frame of the debrief; with the Esc menu over it (<paramref name="covered"/>) it reads no input.</summary>
        private void DebriefFrame(float dt, bool covered)
        {
            _flightHud.Visible = false;
            if (!covered && InputReader.ActPressed(Bind.Back)) { CloseDebrief(); return; }
            if (!covered && CanStartRound && InputReader.ActPressed(Bind.NextRound)) { NextRound(); return; }
            _debrief.Watching = _watching || covered;
            bool end = _debrief.Tick(dt);
            if (_debrief.Ears != null) foreach (var e in _debrief.Ears.Heard) _sfx.OnEvent(e);
            if (_debrief.HudNow is { } hud)
            {
                _flightHud.Body = hud.Me.Body;
                _flightHud.Ground = hud.World.Terrain;
                _flightHud.UnderTsd = hud.TsdLarge;
                _flightHud.HoldInView(_debrief.HudCamera, hud.Padlock && hud.DesignatedPoint.HasValue, dt);
                _flightHud.Frame = _debrief.HudFrame;
                _flightHud.Dark = _debrief.HudDark;
                _flightHud.MarkRange = hud.AimRange;
                _flightHud.Visible = true;
                _flightHud.QueueRedraw();
            }
            ShareDebrief(true);
            if (_shotDir != null && CanStartRound && RoundBreakShot(dt)) return;
            if (_debriefArg == null && !_fetchDebrief && !_hostDebrief) return;
            // The headless runs (--debrief=FILE, and online --hostdebrief and --fetchdebrief): their lines are what the smoke tests read.
            var p = _debrief.Player;
            if (_shotDir != null && p != null && DebriefShots(p, dt)) return;
            if (_watching && p != null && p.AtEnd && _hostDebriefEnd < 0) end = true; // the host's playback took us there
            if (_debrief.State == DebriefScreen.Status.Failed) { GD.Print($"[debrief] could not open: {_debrief.Error}"); LeaveOnline(); GetTree().Quit(1); }
            else if (_hostDebriefEnd >= 0)
            {
                // The host stays a moment past the end, so friends watching reach it too before the session closes.
                if (Now - _hostDebriefEnd > 3.0) { LeaveOnline(); GetTree().Quit(0); }
            }
            else if (end)
            {
                var d = p.Debrief;
                GD.Print($"[debrief] reached the end: {p.Time:0.0} of {d.Duration:0.0} s at {p.Speed:0.##}x, {d.Jets.Count} jets, " +
                         $"{d.MissileTracks.Count} missiles, {d.Events.Count} events, held {(d.Held ? "yes" : "no")}, built in {_debrief.BuildSeconds:0.0} s" +
                         (_watching ? ", watching the host's" : _sharingDebrief ? ", shown to everyone" : ""));
                var m = _debrief.Marks;
                GD.Print($"[debrief] marked {m.Markers.Count} of {d.Events.Count} events; values {(p.ShowValues ? "on" : "off")} (jet {p.FollowJet}), " +
                         $"log {(p.ShowLog ? "on" : "off")} ({m.Markers.Count} lines, last: {(m.Markers.Count > 0 ? m.LogLine(m.Markers[m.Markers.Count - 1]).ToString() : "none")})");
                if (_hostDebrief && Server != null) { _hostDebriefEnd = Now; return; }
                LeaveOnline();
                GetTree().Quit(0);
            }
            else if (_quitAfter > 0f && Now - _debriefSince > _quitAfter)
            {
                GD.Print($"[debrief] did not reach the end in {_quitAfter:0} s ({_debrief.State}, {p?.Time ?? 0:0.0} of {p?.Duration ?? 0:0.0} s)");
                GetTree().Quit(1);
            }
        }

        /// <summary>--airfield with --shot: the debrief between the rounds, then on to the second.</summary>
        private bool RoundBreakShot(float dt)
        {
            RenderingServer.RenderLoopEnabled = true;
            if (_debrief.State != DebriefScreen.Status.Ready) { _shotClock = 0; return true; }
            _shotClock += dt;
            if (_shotClock < 2.0) return true;
            Save("debrief-between-rounds");
            NextRound();
            return true;
        }

        /// <summary>
        /// --debrief with --shot: a third of the way in (or at --shotat=SECONDS, following --shotjet=N), pause and save the
        /// follow and top-down cameras, then play on.
        /// </summary>
        private bool DebriefShots(DebriefPlayer p, float dt)
        {
            if (_shot >= 2 || (_shotAt < 0f && p.Time < p.Duration / 3f)) return false;
            p.Pause();
            if (_shotClock == 0.0) { if (_shotAt >= 0f) p.Seek(_shotAt); if (_shotJet >= 0) p.Follow(_shotJet); p.Camera = _shot == 0 ? DebriefCamera.Follow : DebriefCamera.TopDown; if (_shot == 1) p.FitTopDown(); }
            _shotClock += dt;
            if (_shotClock > 2.0)
            {
                Save(_shot == 0 ? "debrief-follow" : "debrief-top");
                if (_shot == 2) p.Play();
            }
            return true;
        }

        public void OpenDev()
        {
            // Online, everyone flies the host's values as the match started with them: nobody changes them under it.
            if (Online && World != null) { Note("Dev settings can't change during an online match: use the lobby"); return; }
            if (Phase == Phase.Over || _debrief.HoldsTuning) return; // a debrief of a match flown on other values: not the player's to edit or save
            if (Phase == Phase.Playing) Pause();
            DevOpen = true;
        }

        public void CloseDev()
        {
            DevOpen = false;
            _dev.Save();
        }

        // ------------------------------------------------------------------ the Esc menu

        private bool _menuOpen;      // over a screen other than flying (that is Phase.Paused)
        private Phase _menuAt;       // the screen it was opened on: when that goes (the host launches), so does the menu
        private bool _menuHeldReplay; // it paused the debrief's playback

        /// <summary>The Esc menu is up: nothing underneath reads input.</summary>
        public bool MenuOpen => Phase == Phase.Paused || (_menuOpen && Phase == _menuAt);

        public void OpenMenu()
        {
            if (MenuOpen) return;
            if (Phase == Phase.Playing) { Pause(); return; }
            _menuOpen = true;
            _menuAt = Phase;
            _menuHeldReplay = Phase == Phase.Debrief && !_watching && _debrief.Player is { Playing: true };
            if (_menuHeldReplay) _debrief.Player.Pause();
        }

        /// <summary>The Keybinds page straight away (Settings); closing it comes back to the screen under it.</summary>
        public void OpenKeybinds()
        {
            OpenMenu();
            _menu.OpenKeybinds(alone: true);
        }

        public void CloseMenu()
        {
            if (Phase == Phase.Paused) { Resume(); return; }
            if (MenuOpen && _menuHeldReplay) _debrief.Player?.Play();
            _menuOpen = _menuHeldReplay = false;
        }

        /// <summary>What the Esc menu offers on this screen: always back and quit; restart and leave where there is a match.</summary>
        private (string, string, List<MenuItem>) MenuContent()
        {
            bool flying = Phase == Phase.Paused;
            var items = new List<MenuItem> { new MenuItem($"{(flying ? "Resume" : "Back")} ({InputReader.Prompt(Bind.Pause)})", CloseMenu) };
            void Add(string label, System.Action act) => items.Add(new MenuItem(label, () => { _menuOpen = _menuHeldReplay = false; act(); }));
            if (World != null && !IsClient) Add(Server != null ? "Restart match for everyone" : "Restart match", RestartMatch);
            if (CanStartRound) Add("Start round 2", NextRound);
            if (Phase == Phase.Debrief) Add("Leave the debrief", CloseDebrief);
            bool front = Phase is Phase.Menu or Phase.Join or Phase.Lobby;
            if (front && _hud.SettingsOpen) Add("Main menu", () => _hud.SettingsOpen = false);
            else if (Phase is Phase.Menu or Phase.Join && LastReplayFile != null) Add("Debrief last match", () => { LeaveOnline(); OpenLastDebrief(); });
            if (front && !_hud.SettingsOpen) Add("Settings", () => _hud.SettingsOpen = true);
            if (Phase == Phase.Lobby) Add(Server != null ? "Stop hosting" : "Leave the lobby", () => LeaveOnline());
            if (World != null) Add(Server != null ? "End match, back to lobby" : IsClient ? "Leave the game" : "Main menu", LeaveMatch);
            if (flying && !Online) items.Add(new MenuItem($"Dev mode ({InputReader.Prompt(Bind.DevMenu)})", OpenDev));
            Add("Quit game", () => { LeaveOnline(); GetTree().Quit(); });
            string note = null;
            if (flying && Online) note = "The match goes on: your jet flies on as it was.";
            if (World != null && IsClient) note = (note == null ? "" : note + " ") + $"Only {HostDisplayName} can restart.";
            return (flying && !Online ? "PAUSED" : "MENU", note, items);
        }

        /// <summary>What goes with a note sent from the menu: the build, the screen and the match, and nobody's name.</summary>
        private string Situation()
        {
            string screen = Phase switch
            {
                Phase.Menu => _hud.MenuPageName == "front" ? "main menu" : _hud.MenuPageName,
                Phase.Paused => Player.Alive ? "flying" : World.ComesBack(Player) ? "shot down, back in a moment" : "shot down",
                Phase.Over => "results",
                _ => Phase.ToString().ToLowerInvariant(),
            };
            var s = new List<string> { BuildInfo.Label, screen };
            if (World != null)
            {
                int jets = World.Aircraft.Count, bots = World.Aircraft.FindAll(a => !a.IsPlayer).Count;
                s.Add(World.FreeForAll ? $"free-for-all of {jets}" : $"{jets / 2}v{jets / 2}{(World.Airfield != null ? " attack and defend" : "")}");
                s.Add(bots == 0 ? "no bots" : $"{bots} {BotLevels.All[_matchLevel].Name.ToLowerInvariant()} bots");
                s.Add(Player.Def.Name.ToLowerInvariant());
                s.Add($"{(int)World.Time / 60}:{(int)World.Time % 60:00} into the match");
            }
            s.Add(Server != null ? "hosting online" : IsClient ? "joined online" : "offline");
            s.Add($"{Engine.GetFramesPerSecond():0} fps");
            return string.Join(", ", s);
        }

        private void RestartMatch()
        {
            EndDebrief();
            Restart();
        }

        private void LeaveMatch()
        {
            if (EndDebrief()) Phase = Phase.Over; // ReturnToMenu then leaves the match under it
            ReturnToMenu();
        }

        /// <summary>Closes an open debrief at once, for friends watching it too.</summary>
        private bool EndDebrief()
        {
            if (Phase != Phase.Debrief) return false;
            ShareDebrief(false);
            ForceCloseDebrief();
            return true;
        }

        /// <summary>Offline the match stops. Online it can't: the jet flies on as it was while the menu is up (<see cref="PlayerPilot.LetGo"/>).</summary>
        public void Pause()
        {
            Phase = Phase.Paused;
            Pilot?.LetGo();
            UpdateCursor();
        }

        public void Resume() { Phase = Phase.Playing; _gunBlocked = true; SetTsdLarge(TsdLarge); }

        /// <summary>Enlarge the TSD or shrink it back to its corner. The player flies either way.</summary>
        public void SetTsdLarge(bool large)
        {
            TsdLarge = large;
            if (Pilot != null)
            {
                Pilot.HoldCourse = Pilot.FlyOn = false;
                Pilot.GunHeld = false;
                Pilot.FireMissilePressed = false;
            }
            if (!large) _gunBlocked = true; // the click that picked a bandit must not fire
            UpdateCursor();
        }

        private void UpdateCursor()
        {
            bool cursor = TsdLarge && Player is { Alive: true }; // to pick bandits; a spectator has none to pick and keeps the look
            bool capture = Phase == Phase.Playing && !cursor && _shotDir == null;
            Input.MouseMode = capture ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
            if (capture) InputReader.FlushMouse();
        }

        public void ShowToast(string text, Color c, float seconds = 1.8f) { Toast = text; ToastColor = c; ToastUntil = World.Time + seconds; }

        /// <summary>Range to the nearest enemy the player's team can see (MaxValue if none).</summary>
        public float NearestKnownRange()
        {
            float best = float.MaxValue;
            if (World == null || Player == null) return best;
            foreach (var id in Player.KnownContacts)
            {
                var t = World.Get(id);
                if (t != null && t.Alive) best = Mathf.Min(best, System.Numerics.Vector3.Distance(t.Position, Player.Position));
            }
            return best;
        }

        private void ClearViews()
        {
            StopKillCam();
            foreach (var v in _aircraftViews.Values) if (IsInstanceValid(v)) v.QueueFree();
            foreach (var v in _missileViews.Values) if (IsInstanceValid(v)) v.QueueFree();
            _aircraftViews.Clear();
            _jets.Clear();
            _missileViews.Clear();
            _fx?.Clear();
            _field?.Free();
            _field = null;
        }

        // ------------------------------------------------------------------ frame

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)(delta / Engine.TimeScale), 0.1f); // real time: only the final kill's replay slows the engine
            Frame(dt);
            if (_killShotDir != null) RunKillShots();
            PlayerSettings.Tick(dt);
            _sfx.Tick(dt);
            Music.Tick(dt);
        }

        private void Frame(float dt)
        {
            PollNetwork();
            // What comes up under the Keybinds page (the host launches, the match ends) must not take the keys being bound.
            if (_menu.Binds.IsOpen && !MenuOpen) OpenMenu();
            InputReader.Poll(CurrentPadMode(), GetWindow().HasFocus());
            StallFeel.RumblePad(Player?.Body, World != null && Phase == Phase.Playing && Player != null && Player.Alive && !DevOpen && !MenuOpen);
            if (Updater.Installing) { _hud.TickCovered(); return; } // the installer is about to close the game: nothing may begin
            _controls.Refresh(GetWindow().HasFocus());
            InputReader.MoveCursor(GetViewport(), dt);
            bool dev = DevOpen;
            if (InputReader.ActPressed(Bind.DevMenu) && !Keybinds.Busy) { if (DevOpen) CloseDev(); else OpenDev(); }
            else if (DevOpen && InputReader.ActPressed(Bind.Back)) CloseDev();
            else if (DevOpen && InputReader.ActPressed(Bind.Pause)) { CloseDev(); OpenMenu(); }
            _dev.Tick();
            if (dev || DevOpen) // modal: nothing underneath sees this frame's input
            {
                _hud.Visible = _flightHud.Visible = false;
                _menu.Tick(false);
                return;
            }
            _hud.Visible = true;
            bool covered = MenuOpen; // this frame's input is the menu's
            if (!covered) _menuOpen = false;
            // While a name or address is being typed only Esc itself opens it, not a letter it may be bound to.
            bool toggle = InputReader.ActPressed(Bind.Pause) && !Keybinds.Busy && (!_hud.Typing || InputReader.UsingPad || InputReader.Held(GameKey.Escape));
            if (toggle && covered) { if (!_menu.ClosePage()) CloseMenu(); }
            else if (toggle) { OpenMenu(); covered = true; }
            _menu.Tick(MenuOpen);
            if (covered) _hud.TickCovered();
            else _hud.Tick();
            RoundBreakFrame();
            if (Phase == Phase.Debrief) { DebriefFrame(dt, covered); return; }

            if (Phase == Phase.Menu || World == null)
            {
                // Slow orbit over the arena behind the menu.
                var orbit = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(2f * dt)), Vector3.Zero);
                Cam.GlobalTransform = orbit * Cam.GlobalTransform;
                Cam.Fov = 62f;
                _scenery.Follow(Cam, Vector3.Zero);
                _flightHud.Visible = false;
                if (_shotDir != null) RunShots(dt);
                return;
            }

            HandleGlobalKeys(covered || KillCamOn);
            if (World == null) return; // returned to menu this frame
            if (Phase == Phase.Playing || Phase == Phase.Over || (Online && Phase == Phase.Paused))
            {
                if (Player.Alive && Phase == Phase.Playing && !covered) ReadPlayerInput();
                if (IsClient) ClientStep(dt);
                else StepSim(dt);
            }
            if (KillCamFrame(dt, covered)) { if (_shotDir != null && Airfield) RunShots(dt); return; }
            SyncViews(World, dt, Phase == Phase.Paused || World.State == MatchState.Over);
            _fx.Update(Phase == Phase.Paused ? 0f : dt);
            UpdateCamera(dt);
            _field?.Update(FieldShare, Phase == Phase.Paused ? 0f : dt, Cam);
            _fx.Smoke.Draw(Cam); // after the camera has moved: it thins by where the camera is
            if (_shotDir != null) RunShots(dt);
        }

        private PadMode CurrentPadMode()
        {
            if (MenuOpen) return PadMode.Menu;
            if (Phase == Phase.Over) return PadMode.Over;
            if (Phase != Phase.Playing || Player == null) return PadMode.Menu;
            if (!Player.Alive) return PadMode.Dead;
            return TsdLarge ? PadMode.Tsd : PadMode.Fly;
        }

        private void HandleGlobalKeys(bool covered)
        {
            if (covered) { KeepDesignation(); return; }
            if (Phase == Phase.Over && IsClient && InputReader.ActPressed(Bind.ToMenu)) { LeaveOnline(); return; }
            if (Phase == Phase.Over && IsClient && InputReader.ActPressed(Bind.OpenDebrief) && CanDebriefMatch) OpenMatchDebrief();
            if (Phase == Phase.Over && !IsClient)
            {
                if (RoundBreak && (InputReader.ActPressed(Bind.NextRound) || InputReader.ActPressed(Bind.Restart))) NextRound();
                else if (InputReader.ActPressed(Bind.Restart)) Restart();
                else if (InputReader.ActPressed(Bind.ToMenu)) { ReturnToMenu(); return; }
                else if (InputReader.ActPressed(Bind.OpenDebrief) && CanDebriefMatch) { OpenMatchDebrief(); return; }
            }
            if (!Player.Alive) _wasDown = true;
            else if (_wasDown) BackFlying();
            bool watching = !Player.Alive && SpectateTarget != null;
            if (TsdLarge && !Player.Alive && !watching) SetTsdLarge(false); // just shot down
            else if (Phase == Phase.Playing && (Player.Alive || watching) && InputReader.ActPressed(Bind.Map)) SetTsdLarge(!TsdLarge);
            if (Phase == Phase.Playing && !TsdLarge) CameraTuning.Zoom(InputReader.Scroll()); // enlarged, the TSD takes the wheel
            KeepDesignation();
            if (Phase == Phase.Playing && Player.Alive)
            {
                if (InputReader.ActPressed(Bind.NextTarget)) CycleDesignation();
                if (!TsdLarge && InputReader.ActPressed(Bind.LookAtTarget))
                {
                    if (DesignatedId < 0) CycleDesignation(); // nothing designated: take the nearest, then hold on it
                    Padlock = !Padlock && DesignatedId >= 0;
                    if (!Padlock) _chase.CentreLook();
                }
            }
            if (!Player.Alive && Phase == Phase.Playing)
            {
                if (InputReader.ActPressed(Bind.TimeWarp) && !Online) TimeScale = TimeScale > 1f ? 1f : 4f;
                if (InputReader.ActPressed(Bind.NextJet) || SpectateTarget == null || !SpectateTarget.Alive) CycleSpectate();
            }
        }

        /// <summary>What the airfield has left, 0 to 1.</summary>
        public float FieldShare => _fieldFell || World?.Airfield == null ? 0f : World.Airfield.Share;

        /// <summary>What the player may designate: enemies they can see (own radar or a teammate's), nearest first, then the airfield they attack.</summary>
        private List<int> DesignationCandidates()
        {
            var list = new List<Aircraft>();
            foreach (var id in Player.KnownContacts)
            {
                var a = World.Get(id);
                if (a != null && a.Alive && a.Team != Player.Team) list.Add(a);
            }
            var at = Player.Position;
            list.Sort((x, y) => System.Numerics.Vector3.DistanceSquared(x.Position, at).CompareTo(System.Numerics.Vector3.DistanceSquared(y.Position, at)));
            var ids = list.ConvertAll(a => a.Id);
            foreach (var g in World.Ground) if (World.Hostile(g, Player.Team)) ids.Add(g.Id);
            return ids;
        }

        /// <summary>Tab: the next enemy out by range after the designated one, then the airfield, round to the nearest again.</summary>
        private void CycleDesignation()
        {
            var list = DesignationCandidates();
            if (list.Count == 0) { DesignatedId = -1; return; }
            int idx = list.IndexOf(DesignatedId);
            Designate(list[(idx + 1) % list.Count]);
        }

        /// <summary>Picked on the large TSD. Only an enemy the player can see, or the airfield they attack, can be designated.</summary>
        public void PickTarget(int id)
        {
            if (World != null && DesignationCandidates().Contains(id)) Designate(id);
        }

        private void Designate(int id)
        {
            DesignatedId = id;
            DesignationLost = false;
            var t = World.Get(id);
            if (t == null) return; // the airfield: it stays where it is, in plain sight
            _desigSeenPos = t.Position;
            _desigSeenVel = t.Velocity;
            _desigSeenAt = World.Time;
        }

        /// <summary>
        /// A designation lasts while the jet is alive and the team sees it, or saw it within <see cref="CameraTuning.LostHold"/>
        /// seconds: a bandit slipping off the radar is exactly when the locked view matters most.
        /// </summary>
        private void KeepDesignation()
        {
            if (DesignatedId < 0) return;
            if (World.IsGround(DesignatedId))
            {
                if (Player is { Alive: true } && World.Hostile(World?.GetGround(DesignatedId), Player.Team)) return;
            }
            else if (Player != null) DesignatedId = Player.ContactId(DesignatedId); // it closed up with others: the designation goes to their one contact
            var t = World?.Get(DesignatedId);
            if (Player != null && Player.Alive && t != null && t.Alive)
            {
                if (Player.KnownContacts.Contains(DesignatedId)) { Designate(DesignatedId); return; }
                DesignationLost = true;
                if (World.Time - _desigSeenAt <= CameraTuning.LostHold) return;
            }
            DesignatedId = -1;
            DesignationLost = false;
            if (Padlock) { Padlock = false; _chase.CentreLook(); }
        }

        /// <summary>
        /// Where the designated target is as far as the player knows (Godot space): where it is drawn while seen, else its last
        /// seen track run on, so the lock never shows what the team can't see. Null when nothing is designated.
        /// </summary>
        public Vector3? DesignatedPoint()
        {
            if (World?.GetGround(DesignatedId) is { } g) return g.AimPoint.G();
            var t = DesignatedId >= 0 ? World?.Get(DesignatedId) : null;
            if (t == null) return null;
            if (!DesignationLost) return InterpPosition(t);
            return (_desigSeenPos + _desigSeenVel * (World.Time - _desigSeenAt)).G();
        }

        private void CycleSpectate()
        {
            var list = World.Aircraft.FindAll(a => a.Alive);
            if (list.Count == 0) return;
            list.Sort((x, y) => (y.Team == Player.Team).CompareTo(x.Team == Player.Team)); // teammates first
            int idx = SpectateTarget != null ? list.IndexOf(SpectateTarget) : -1;
            SpectateTarget = list[(idx + 1) % list.Count];
        }

        /// <summary>
        /// Stick and throttle go straight to the flight computer. Weapons (rebindable, see Keybinds): A or left mouse guns, B or right mouse missile (a bomb with the enemy base designated),
        /// LT or E (held) flares. On the large TSD the gun is off, as its button picks bandits there; the rest works.
        /// </summary>
        private void ReadPlayerInput()
        {
            var s = _controls.Read();
            Pilot.Stick = new ControlInput { Pitch = s.Pitch, Roll = s.Roll, Throttle = s.Throttle, OverPull = s.OverPull, HoldTurn = s.HoldTurn };
            Pilot.DesignatedId = DesignatedId;
            Pilot.FlaresHeld = InputReader.ActHeld(Bind.Flares);
            if (!InputReader.ActHeld(Bind.Gun)) _gunBlocked = false;
            Pilot.GunHeld = InputReader.ActHeld(Bind.Gun) && !_gunBlocked && !TsdLarge;
            if (InputReader.ActPressed(Bind.Missile))
            {
                Pilot.FireMissilePressed = true;
                if (Player.MissileCooldown > 0f || World.ShotBlocker(Player) != null) DeniedUntil = World.Time + HudNews.DeniedSeconds;
            }
        }

        private void StepSim(float frameDt)
        {
            if (World.State == MatchState.Over) { _alpha = 1f; return; } // hold the last frame still
            const float dt = SimConfig.Dt;
            _accumulator += Mathf.Min(frameDt, 0.1f) * TimeScale;
            Net?.SetLink(NetPlaytest.Latency, NetPlaytest.Jitter, NetPlaytest.Loss); // the sliders apply at once
            while (_accumulator >= dt)
            {
                _accumulator -= dt;
                if (Net != null) Net.Step();
                else
                {
                    Server?.BeforeTick();
                    World.Tick(dt);
                    Server?.AfterTick();
                    _evidence.AfterTick();
                    _tape.Capture(World);
                }
                ProcessEvents();
            }
            _alpha = _accumulator / dt;
        }

        private bool _wasDown;

        /// <summary>Back in a fresh jet: nothing left over from watching.</summary>
        private void BackFlying()
        {
            _wasDown = false;
            TimeScale = 1f;
            SpectateTarget = null;
            SetTsdLarge(false);
        }

        /// <summary>A client doesn't tick the world: its mirror moves on and the host's events come in.</summary>
        private void ClientStep(float frameDt)
        {
            Client.Update(frameDt);
            ProcessEvents();
            _alpha = Client.Alpha;
        }

        private void ProcessEvents()
        {
            foreach (var e in World.Events)
            {
                _sfx.OnEvent(e);
                var pos = e.Position.G();
                var target = World.Get(e.TargetId);
                var ground = World.GetGround(e.TargetId);
                if (ground != null && _field != null && e.Type == SimEventType.GunHit) pos = _field.Struck(pos, World.Get(e.ActorId)?.Position.G());
                // What it says on the player's HUD: the same rule the debrief replays it by.
                var news = HudNews.Of(e, Player.Id, target != null ? target.Alive : ground != null && ground.Alive);
                AddFeed(news.Feed);
                if (news.Toast != null) ShowToast(news.Toast, news.Bad ? Hud.Warn : Hud.HudGreen, news.Seconds);
                if (news.Hit) HitMarkerUntil = World.Time + HudNews.HitSeconds;
                switch (e.Type)
                {
                    case SimEventType.Kill:
                        _fx.Explosion(pos, 40f);
                        if (target != Player) break;
                        SetTsdLarge(false);
                        // Watch who did it until we are back; a respawn in a free-for-all is only seconds away.
                        if (World.FreeForAll) SpectateTarget = World.Get(e.ActorId) is { Alive: true } killer ? killer : null;
                        break;
                    case SimEventType.GroundKill:
                        _fieldFell = true;
                        break;
                    case SimEventType.BombBurst:
                        _field?.BombBurst(pos);
                        break;
                    case SimEventType.GunHit when ground != null:
                        _field?.RoundHit(pos);
                        break;
                    case SimEventType.MissileHit:
                    case SimEventType.MissileBurst:
                        _fx.Explosion(pos, 25f);
                        break;
                    case SimEventType.GunHit:
                        _fx.Spark(pos);
                        break;
                    case SimEventType.Sweep:
                        if (_jets.TryGetValue(e.TargetId, out var swept)) swept.Sweep(); // the beam passed it
                        break;
                    case SimEventType.MatchOver:
                        if (!IsClient && Net == null)
                        {
                            _evidence.EndMatch(); // after this tick's capture: the whole match
                            // Friends' results screens fetch it from here for their debrief (issue #139); null: not recorded.
                            if (Server?.Match != null) Server.ShareReplay(Server.Match.MatchId, _evidence.LastBytes);
                        }
                        if (TsdLarge) SetTsdLarge(false);
                        Phase = Phase.Over;
                        MatchEnded();
                        UpdateCursor();
                        break;
                }
            }
            World.Events.Clear();
        }

        private void AddFeed(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            KillFeed.Add(HudNews.Line(World.Time, text));
            if (KillFeed.Count > HudNews.FeedLines) KillFeed.RemoveAt(0);
        }

        // ------------------------------------------------------------------ drawing

        public Vector3 InterpPosition(Aircraft a) => a.PrevPosition.G().Lerp(a.Position.G(), _alpha);
        public Quaternion InterpRotation(Aircraft a) => a.PrevRotation.G().Slerp(a.Rotation.G(), _alpha).Normalized();

        /// <summary>Puts the jets, missiles, rounds and flares of <paramref name="w"/> on screen: the live world, or the final kill's replay.</summary>
        private void SyncViews(World w, float dt, bool frozen)
        {
            foreach (var a in w.Aircraft)
            {
                if (!_aircraftViews.TryGetValue(a.Id, out var view)) continue;
                if (!a.Alive) { view.Visible = false; continue; }
                if (!view.Visible) _jets[a.Id].ClearTrails(); // back in a fresh jet, far from where it fell
                view.Visible = true;
                view.Position = InterpPosition(a);
                view.Quaternion = InterpRotation(a);
                _fx.Smoke.Lay(a, view.Position, view.Quaternion, frozen ? 0f : dt);
                _jets[a.Id].Show(a.Body, dt, frozen);
                _jets[a.Id].Missiles = a.Missiles;
            }

            var seen = new HashSet<int>();
            foreach (var m in w.Missiles)
            {
                seen.Add(m.Id);
                if (!_missileViews.TryGetValue(m.Id, out var mv))
                {
                    mv = m.IsBomb ? Visuals.BuildBomb(m.Id) : Visuals.BuildMissile(m.Id);
                    _worldRoot.AddChild(mv);
                    _missileViews[m.Id] = mv;
                }
                Vector3 at = m.PrevPosition.G().Lerp(m.Position.G(), _alpha);
                if (m.IsBomb)
                {
                    mv.Position = at;
                    mv.Quaternion = Conv.Look(m.Velocity.G());
                    Visuals.ShowBrake(mv, m.Age);
                    continue;
                }
                var from = w.Get(m.ShooterId);
                MissileLaunch.Show(mv, m, at, Mathf.Max(0f, m.Age + (_alpha - 1f) * SimConfig.Dt), from, from is { Alive: true } && _jets.TryGetValue(from.Id, out var rack) ? rack : null,
                    Cam.Position, _fx.Smoke, frozen ? 0f : dt);
            }
            var dead = new List<int>();
            foreach (var kv in _missileViews) if (!seen.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead)
            {
                _missileViews[id].QueueFree();
                _missileViews.Remove(id);
                _fx.Smoke.LayRocket(id, false, Vector3.Zero, 0f);
            }

            _samTrucks.Show(w, w.Time + (_alpha - 1f) * SimConfig.Dt);
            _ships.Show(w, w.Time + (_alpha - 1f) * SimConfig.Dt);
            _fx.SyncBullets(w.Bullets, w == World ? 0.6f : KillCamTracer);
            _fx.SyncFlares(w.Flares, _alpha, frozen ? 0f : dt);
            _fx.Smoke.Age(frozen ? 0f : dt);
        }

        /// <summary>How far out the player's nose mark, flight path mark and gun pip are drawn (<see cref="HudView.EaseMark"/>).</summary>
        private float _aimRange = HudView.FarMark;

        private void UpdateCamera(float dt)
        {
            _aimRange = HudView.EaseMark(World, Player, DesignatedId, _aimRange, dt);
            _flightHud.MarkRange = _aimRange;
            Aircraft follow = Player.Alive ? Player : SpectateTarget;
            if (follow == null) return;
            if (follow != _following) { _chase.Reset(InterpRotation(follow)); _following = follow; }
            Vector2 look = MenuOpen || (TsdLarge && Player.Alive) ? Vector2.Zero : _controls.Look();
            Vector3? held = Padlock && follow == Player ? DesignatedPoint() : null;
            _chase.Update(Cam, InterpPosition(follow), InterpRotation(follow), follow.Body, look, dt, Phase == Phase.Paused,
                (x, z) => World.Terrain.Surface(x, -z), _shotLook, lookAt: held);
            _scenery.Follow(Cam, follow.Velocity.G());
            // For the recording (online it goes to the host with the next input): the debrief shows this jet as we saw it.
            if (follow == Player)
                Player.PilotView = new PilotView
                {
                    Person = true, TsdLarge = TsdLarge, TsdZoom = _hud.TsdZoom, Padlock = Padlock, DesignatedId = DesignatedId,
                    Yaw = PilotView.Angle(_chase.View.X), Pitch = PilotView.Angle(_chase.View.Y),
                    Camera = PilotView.HalfMetres(CameraTuning.Distance),
                };

            _flightHud.Body = follow.Body;
            _flightHud.Ground = World.Terrain;
            _flightHud.UnderTsd = TsdLarge;
            _flightHud.HoldInView(_chase, held.HasValue, dt);
            _flightHud.Frame = null;
            _flightHud.Dark = World.State == MatchState.Over || !Player.Alive ? 0f : _chase.Dark; // over: the last tick's g would hold on for good; spectating: nobody here pulled it
            _flightHud.Visible = Player.Alive && Phase != Phase.Menu;
            _flightHud.QueueRedraw();
        }

        // ------------------------------------------------------------------ screenshots

        // `godot --path . -- --shot=C:/somewhere` saves the menu, then starts a match with a bot in your seat and saves the start,
        // a missile on us (its lock bar), the first merge, the enlarged TSD and the first missile in the air, the view held on the target, a held
        // flare button, then quits. For checking the look without playing.
        private string _shotDir;
        private ShotPilot _shotPilot;
        private Vector2 _shotLook; // the screenshot run's view off the nose, degrees
        private int _shot;
        private float _shotAt = -1f;
        private int _shotJet = -1;
        private double _shotClock;

        private void Save(string name)
        {
            DirAccess.MakeDirRecursiveAbsolute(_shotDir);
            GetViewport().GetTexture().GetImage().SavePng($"{_shotDir}/{_shot}-{name}.png");
            GD.Print($"shot {name} at {World?.Time ?? 0:0} s, {Engine.GetFramesPerSecond():0} fps");
            _shot++;
            _shotClock = 0;
        }

        /// <summary>Online with --shot (add --botseat): the lobby, then the match from this seat, then quit.</summary>
        private void RunNetShots(float dt)
        {
            _shotClock += dt;
            switch (_shot)
            {
                case 0: if ((Phase == Phase.Lobby && _shotClock > 1.0) || World != null) Save("lobby"); break;
                case 1: if (World != null && World.Time > 6f) Save("online-start"); break;
                case 2: if (World != null && (NearestKnownRange() < 3000f || World.Time > 90f) && _shotClock > 1.0) Save("online-merge"); break;
                case 3: if (World != null && (World.Missiles.Count > 0 || World.Bullets.Count > 0 || _shotClock > 30.0)) Save("online-fight"); break;
                default: LeaveOnline(); GetTree().Quit(); break;
            }
        }

        /// <summary>The screenshot run's bot, with a hand on the flare button.</summary>
        private sealed class ShotPilot : IPilot
        {
            private readonly IPilot _bot;
            public bool HoldFlares;
            public ShotPilot(IPilot bot) { _bot = bot; }
            public void Think(World world, Aircraft self, float dt, ref ControlInput input)
            {
                _bot.Think(world, self, dt, ref input);
                input.Flares |= HoldFlares;
            }
            public void Respawned(Aircraft self, Aircraft who) => _bot.Respawned(self, who);
        }

        private bool _shotMissile;
        private const int ShotMissileId = 60000;

        /// <summary>The screenshot run's missile: an enemy's shot from 3 km behind the player, carrying a strong lock.</summary>
        private void ShotMissileOnUs()
        {
            Aircraft from = null;
            foreach (var a in World.Aircraft) if (a.Alive && a.Team != Player.Team) { from = a; break; }
            if (from == null) return;
            var d = WeaponDefs.Missile;
            var pos = Player.Position - Player.Forward * 3000f;
            World.Missiles.Add(new Missile
            {
                Id = ShotMissileId, Def = d, ShooterId = from.Id, Team = from.Team, TargetId = Player.Id, TrackId = Player.Id,
                Position = pos, PrevPosition = pos, Velocity = Player.Velocity + Player.Forward * 450f, Mass = d.LaunchMass,
                Age = 0.5f, Lock = 90f,
            });
        }

        /// <summary>The screenshot run's pilot over the airfield: hands off, the gun if asked.</summary>
        private sealed class PosedPilot : IPilot
        {
            public bool Fire, Bomb;
            public int Pick = -1;
            public void Think(World world, Aircraft self, float dt, ref ControlInput input) =>
                input = new ControlInput { Throttle = 0.5f, FireGun = Fire, FireMissile = Bomb, Designated = Pick + 1 };
        }

        /// <summary>Puts our jet <paramref name="off"/> (m: along the runway, to its right; turned about the field if a hill is in the way) from the airfield and this high over it, nose on it.</summary>
        private void PoseOverField(float along, float right, float up, bool fire, float aimUp = 0f, float aimAlong = 0f)
        {
            var f = World.Airfield;
            var way = SimMath.Yaw(SimMath.Forward, f.Heading);
            var off = way * along + SimMath.Yaw(way, Mathf.Pi / 2f) * right;
            var at = f.Position;
            float best = float.MinValue;
            for (int k = 0; k < 12 && best < 60f; k++) // the first side with no hill in the way
            {
                var try_ = f.Position + SimMath.Yaw(off, k * Mathf.Pi / 6f) + SimMath.Up * up;
                float clear = float.MaxValue;
                for (float u = 0f; u < 0.8f; u += 0.02f) { var p = System.Numerics.Vector3.Lerp(try_, f.AimPoint, u); clear = Mathf.Min(clear, (p.Y - World.Surface(p)) / (1f - u)); }
                if (clear > best) { best = clear; at = try_; }
            }
            Player.Body.Reset(at, f.AimPoint + SimMath.Up * aimUp + way * aimAlong - at, 200f);
            Player.PrevPosition = at;
            Player.PrevRotation = Player.Rotation;
            Player.Pilot = new PosedPilot { Fire = fire, Pick = f.Id };
            Designate(f.Id);
            _chase.Reset(Player.Rotation.G());
            _shotClock = 0;
        }

        private int _posed = -1;
        private double _bombBurst;

        /// <summary>--shot with --airfield: the menu, the field from 2.5 km and in a gun run, a bomb going off, the TSD, the damage, its end and the results, then a defender's start.</summary>
        private void RunFieldShots(float dt)
        {
            _shotClock += dt;
            bool first = _posed != _shot;
            _posed = _shot;
            // Without a graphics card drawing is what takes the time: only the frames up to a picture are drawn.
            RenderingServer.RenderLoopEnabled = _shot switch
            {
                6 => _shotClock > 12.2, 7 => KillCamOfField && _killCamClock > 1f, 8 or 13 => Phase == Phase.Over && !KillCamOn && _shotClock > 0.7,
                1 or 10 => _shotClock > 1.7, 4 => _shotClock > 0.5, _ => _shotClock > 0.9,
            };
            switch (_shot)
            {
                case 0:
                    if (_shotClock < 1.5) break;
                    Save("menu");
                    while (World.DefenderOf(_seed + 1) == 0) _seed++; // blue, so us, attacks
                    StartMatch();
                    foreach (var a in World.Aircraft) if (a != Player) a.Pilot = null; // nobody comes for us while we pose
                    if (_shotAt > 0f) _shot = (int)_shotAt; // --shotat=N: from the Nth picture on
                    break;
                case 1: if (_shotClock > 2.0) Save("attack-start"); break;
                case 2:
                    if (first) PoseOverField(-1500f, -2000f, 700f, false, 470f);
                    if (_shotClock > 1.2) Save("field-designated");
                    break;
                case 3:
                    if (first) PoseOverField(-300f, -950f, 270f, true);
                    if (_shotClock > 1.4) Save("gun-run");
                    break;
                case 4:
                    if (first) { PoseOverField(-900f, -1000f, 450f, false, 250f); ((PosedPilot)Player.Pilot).Bomb = true; _bombBurst = -1.0; }
                    if (_bombBurst == -1.0 && World.Missiles.Count > 0 && World.Missiles[0].Position.Y < World.Airfield.Position.Y + 220f) { PoseOverField(-900f, -1000f, 450f, false, 0f, 550f); _bombBurst = -2.0; } // it goes off behind a jet that flies on: look back at it
                    if (_bombBurst == -2.0 && World.Missiles.Count == 0) _bombBurst = _shotClock;
                    if (_bombBurst > 0.0 && _shotClock > _bombBurst + 0.35) Save("bomb"); else if (_shotClock > 30.0) { GD.Print("[shot] no bomb went off"); GetTree().Quit(1); }
                    break;
                case 5:
                    if (first) { PoseOverField(-6000f, -7000f, 1500f, false); SetTsdLarge(true); }
                    if (_shotClock > 1.0) { Save("tsd-large"); SetTsdLarge(false); }
                    break;
                case 6:
                    if (first) { PoseOverField(-3500f, -4500f, 1300f, false); World.Airfield.Health = 0.42f * World.Airfield.MaxHealth; }
                    if (_shotClock > 12.0 && _shotClock < 12.0 + 1.01 * dt) { double t = _shotClock; PoseOverField(-250f, -650f, 130f, false, 130f, -150f); _shotClock = t; }
                    if (_shotClock > 12.5) Save("damaged");
                    break;
                case 7:
                    if (first) { PoseOverField(-200f, -700f, 200f, true); World.Airfield.Health = 0.3f; }
                    if (KillCamOfField && _killCamClock > 1.3f) Save("destroyed");
                    else if (_shotClock > 20.0) { GD.Print($"[shot] the field did not fall: {Phase}, health {World.Airfield.Health}, our jet {(Player.Alive ? "up" : Player.DeathCause)}, {World.Winner}"); GetTree().Quit(1); }
                    break;
                case 8: if (KillCamOn) _shotClock = 0; else if (Phase == Phase.Over && _shotClock > 1.0) Save("round-over"); break;
                case 9: break; // the debrief opens by itself: RoundBreakShot
                case 10:
                    if (_shotClock > 2.0) Save("defend-start");
                    break;
                case 11: // the carrier group, from low over its quarter
                    if (first)
                    {
                        Player.Pilot = new PosedPilot();
                        var sail = CarrierGroup.Course(World);
                        var at = CarrierGroup.Position(World, 0, World.Time);
                        Player.Body.Reset(at - sail * 900f + SimMath.Yaw(sail, 1.57f) * 500f + SimMath.Up * 260f, sail * 0.9f - SimMath.Yaw(sail, 1.57f) * 0.5f - SimMath.Up * 0.2f, 200f);
                        Player.PrevPosition = Player.Position;
                        Player.PrevRotation = Player.Rotation;
                        _chase.Reset(Player.Rotation.G());
                        _shotClock = 0;
                    }
                    if (_shotClock > 1.0) Save("carrier-group");
                    break;
                case 12: // the whole island chain
                    if (first)
                    {
                        Player.Body.Reset(new System.Numerics.Vector3(3800f, 2200f, -6200f), new System.Numerics.Vector3(-3800f, -1700f, 6200f), 200f);
                        Player.PrevPosition = Player.Position;
                        Player.PrevRotation = Player.Rotation;
                        _chase.Reset(Player.Rotation.G());
                        _shotClock = 0;
                    }
                    if (_shotClock > 1.0) { Save("island"); World.TimeLimit = World.Time; }
                    break;
                case 13: if (KillCamOn) _shotClock = 0; else if (Phase == Phase.Over && _shotClock > 1.0) Save("results"); break;
                default: GetTree().Quit(); break;
            }
        }

        private void RunShots(float dt)
        {
            if (Online) { RunNetShots(dt); return; }
            if (Airfield) { RunFieldShots(dt); return; }
            _shotClock += dt;
            switch (_shot)
            {
                case 0: if (_shotClock > 1.5) { Save("menu"); _hud.SettingsOpen = true; OpenKeybinds(); } break;
                case 1: if (_shotClock > 1.0) { Save("keybinds"); CloseMenu(); _hud.SettingsOpen = false; StartMatch(); } break;
                case 2: if (_shotClock > 3.0) Save("start"); break;
                case 3: // a missile on us: its lock bar, the flare chunks breaking off it, and the clock to impact
                    if (!_shotMissile) { _shotMissile = true; ShotMissileOnUs(); }
                    _shotPilot.HoldFlares = _shotClock > 0.5;
                    if (_shotClock > 0.9)
                    {
                        Save("missile");
                        _shotPilot.HoldFlares = false;
                        World.Missiles.RemoveAll(m => m.Id == ShotMissileId); // the run goes on to the merge
                        TimeScale = 6f;
                    }
                    break;
                case 4:
                    if (NearestKnownRange() < 3000f || World.Time > 240f)
                    {
                        TimeScale = 1f;
                        if (DesignatedId < 0 && Player.Alive) CycleDesignation(); // show the designator box and arrow
                        if (_shotClock > 1.5) Save("merge");
                    }
                    else _shotClock = 0;
                    break;
                case 5: // the enlarged TSD
                    if (!TsdLarge) SetTsdLarge(true);
                    if (_shotClock > 1.0) { Save("tsd-large"); SetTsdLarge(false); }
                    break;
                case 6:
                    if (World.Missiles.Count > 0 && _shotClock > 1.0 || _shotClock > 60.0) Save("fight");
                    break;
                case 7: // the view held on the designated jet
                    if (DesignatedId < 0 && Player.Alive) CycleDesignation();
                    Padlock = DesignatedId >= 0;
                    if (_shotClock > 2.0) { Save("padlock"); Padlock = false; }
                    break;
                case 8: // a held flare button: the stream fanning out behind the jet
                    if (!Player.Alive) { _shot = 10; break; }
                    _shotPilot.HoldFlares = true;
                    _shotLook = new Vector2(150f, 25f); // round in front, looking back at the jet and the fan behind it
                    if (_shotClock > 1.2) Save("flares");
                    break;
                case 9: // and a moment later, the smoke it leaves
                    if (_shotClock > 0.6) _shotPilot.HoldFlares = false;
                    if (_shotClock > 1.5) Save("flares-smoke");
                    break;
                default: GetTree().Quit(); break;
            }
        }
    }
}
