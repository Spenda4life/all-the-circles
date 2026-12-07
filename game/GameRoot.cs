using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using Godot;

namespace AllTheCircles.Game
{
    public enum Phase { Menu, Playing, Paused, Over }

    /// <summary>
    /// Owns the match and everything that draws it. The sim ticks at a fixed 60 Hz (the jets fly at 240 Hz inside each tick)
    /// and drawing interpolates between ticks. The player flies with the flight test's controls through a
    /// <see cref="PlayerPilot"/>, the same kind of object a network peer would drive later. Main.tscn is just this node.
    /// </summary>
    public partial class GameRoot : Node3D
    {
        // ---- menu selections
        public int TeamSize = 4;
        /// <summary>What the player takes into the match, picked on the menu.</summary>
        public Loadout PlayerLoadout = Loadouts.Standard;
        public float MouseSensitivity = 1f; // mouse look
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
        /// Set when the match runs through the simulated network: <see cref="World"/> is then the client's picture
        /// (<see cref="NetSession.View"/>) and the authoritative world is <see cref="NetSession.Server"/>.
        /// </summary>
        public NetSession Net;

        public bool MapOpen;
        public bool DevOpen { get => _dev != null && _dev.Open; private set => _dev.Open = value; }

        // ---- HUD feedback (all based on World.Time)
        public string Toast;
        public Color ToastColor;
        public float ToastUntil, DeniedUntil, HitMarkerUntil;

        private static bool _flightArgUsed;
        private MapView _map;
        private DevMenu _dev;
        private Sfx _sfx;
        private FlightWorld _scenery;
        private FlightHud _flightHud;
        private readonly FlightControls _controls = new FlightControls();
        private readonly ChaseCamera _chase = new ChaseCamera();
        private Aircraft _following;
        private bool _gunBlocked; // the trigger must be released before the gun works again
        private float _accumulator;
        private float _alpha;
        private int _seed;
        private readonly Dictionary<int, Node3D> _aircraftViews = new Dictionary<int, Node3D>();
        private readonly Dictionary<int, JetModel> _jets = new Dictionary<int, JetModel>();
        private readonly Dictionary<int, Node3D> _missileViews = new Dictionary<int, Node3D>();
        private Node3D _worldRoot;
        private FxSystem _fx;
        private Hud _hud;

        public float Alpha => _alpha;
        public static Terrain Terrain => Terrain.Shared;

        public override void _Ready()
        {
            Engine.MaxFps = 0; // as fast as vsync allows
            var args = OS.GetCmdlineUserArgs();
            if (!_flightArgUsed && System.Array.IndexOf(args, "--flight") >= 0)
            {
                _flightArgUsed = true; // only on launch, not when coming back to the menu
                CallDeferred(MethodName.StartFlightTest);
            }
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            _scenery = new FlightWorld { Name = "Scenery", Terrain = Terrain };
            AddChild(_scenery);

            Cam = new Camera3D { Name = "Camera", Near = 0.3f, Far = 100000f, Fov = 62f, Current = true };
            AddChild(Cam);
            Cam.Position = new Vector3(0, 6000, 14000);
            Cam.RotationDegrees = new Vector3(-10f, 0f, 0f);

            _worldRoot = new Node3D { Name = "MatchObjects" };
            AddChild(_worldRoot);
            _fx = new FxSystem(_worldRoot);

            var hudLayer = new CanvasLayer { Name = "HudLayer" };
            AddChild(hudLayer);
            _flightHud = new FlightHud { Name = "Instruments", Cam = Cam, Visible = false };
            hudLayer.AddChild(_flightHud);
            _map = new MapView { Name = "Map", Root = this }; // below the HUD's overlays
            hudLayer.AddChild(_map);
            _hud = new Hud { Name = "Hud", Root = this };
            hudLayer.AddChild(_hud);
            _dev = new DevMenu { Name = "Dev", OnClose = CloseDev, Visible = false };
            hudLayer.AddChild(_dev);
            _sfx = new Sfx { Name = "Sfx", Root = this };
            AddChild(_sfx);

            DevMenu.Load();
            _seed = System.Environment.TickCount;

            foreach (string a in args) if (a.StartsWith("--shot=")) _shotDir = a.Substring(7);
            // `godot --path . -- --autostart` skips the menu (handy for quick tests).
            if (System.Array.IndexOf(args, "--autostart") >= 0) StartMatch();
        }

        public override void _Input(InputEvent e)
        {
            InputReader.Feed(e);
            if (e is InputEventMouseMotion m && Input.MouseMode == Input.MouseModeEnum.Captured) _chase.AddMouse(m.ScreenRelative * MouseSensitivity);
        }

        // ------------------------------------------------------------------ match lifecycle

        public void StartMatch()
        {
            ClearViews();
            KillFeed.Clear();
            _seed++;

            var team = new List<AircraftType>();
            for (int i = 0; i < TeamSize; i++) team.Add(AircraftType.Fighter);
            World = World.CreateMatch(team, team, _seed, Terrain);
            Player = World.Aircraft[0]; // our jet is spawned first
            Pilot = new PlayerPilot();
            Player.Pilot = _shotDir != null ? new BotBrain(1) : (IPilot)Pilot; // the screenshot run lets a bot fly
            Player.IsPlayer = true;
            Player.Apply(PlayerLoadout);
            Player.Name = "You";
            int n = 1;
            foreach (var a in World.Aircraft) if (!a.IsPlayer) a.Name = $"{(a.Team == Player.Team ? "Wing" : "Bandit")} {n++}";
            foreach (var a in World.Aircraft) if (!a.IsPlayer && a.Team == Player.Team) a.Order = Order.Follow(Player.Id);
            EnemyPlan = Plans.All[(int)(World.Random.NextUInt() % (uint)Plans.All.Count)];
            EnemyPlan.Assign(World, 1 - Player.Team);
            Net = null;
            if (NetPlaytest.On && _shotDir == null)
            {
                // The world set up above becomes the server; the player flies, sees and hears a client's copy of it.
                Net = new NetSession(World, World.CreateMatch(team, team, _seed, Terrain), Player.Id, Pilot,
                    NetPlaytest.Latency, NetPlaytest.Jitter, NetPlaytest.Loss, _seed);
                World = Net.View;
                Player = World.Get(Player.Id);
            }

            foreach (var a in World.Aircraft)
            {
                var view = new Node3D { Name = $"Jet {a.Id}" };
                var jet = new JetModel { Tint = Visuals.TeamColor(a.Team) };
                view.AddChild(jet);
                _worldRoot.AddChild(view);
                view.Position = a.Position.G();
                view.Quaternion = a.Rotation.G();
                _aircraftViews[a.Id] = view;
                _jets[a.Id] = jet;
            }

            TimeScale = 1f;
            SpectateTarget = null;
            _following = null;
            _accumulator = 0f;
            Toast = null;
            ToastUntil = DeniedUntil = HitMarkerUntil = 0f;
            _chase.Reset(Player.Rotation.G());
            Phase = Phase.Playing;
            SetMapOpen(_shotDir == null);
        }

        /// <summary>The flight model on its own: one jet, no combat.</summary>
        public void StartFlightTest() => GetTree().ChangeSceneToFile("res://game/flight/FlightLab.tscn");

        public void ReturnToMenu()
        {
            ClearViews();
            MapOpen = false;
            World = null;
            Net = null;
            Player = null;
            Pilot = null;
            SpectateTarget = null;
            Phase = Phase.Menu;
            UpdateCursor();
        }

        public void OpenDev()
        {
            if (Phase == Phase.Over) return;
            if (Phase == Phase.Playing) Pause();
            DevOpen = true;
        }

        public void CloseDev()
        {
            DevOpen = false;
            _dev.Save();
        }

        public void Pause() { Phase = Phase.Paused; UpdateCursor(); }
        public void Resume() { Phase = Phase.Playing; _gunBlocked = true; UpdateCursor(); }

        /// <summary>Switch between flying and the command map. The jet flies its standing order while the map is open.</summary>
        public void SetMapOpen(bool open)
        {
            MapOpen = open;
            if (Pilot != null)
            {
                Pilot.FollowOrder = open;
                Pilot.GunHeld = false;
                Pilot.FireMissilePressed = false;
            }
            if (!open) _gunBlocked = true;
            UpdateCursor();
        }

        private void UpdateCursor()
        {
            bool capture = Phase == Phase.Playing && !MapOpen && _shotDir == null;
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
            foreach (var v in _aircraftViews.Values) if (IsInstanceValid(v)) v.QueueFree();
            foreach (var v in _missileViews.Values) if (IsInstanceValid(v)) v.QueueFree();
            _aircraftViews.Clear();
            _jets.Clear();
            _missileViews.Clear();
            _fx?.Clear();
        }

        // ------------------------------------------------------------------ frame

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            Frame(dt);
            _sfx.Tick(dt);
        }

        private void Frame(float dt)
        {
            InputReader.Poll(CurrentPadMode(), GetWindow().HasFocus());
            _controls.Refresh(GetWindow().HasFocus());
            MoveCursorWithStick(dt);
            bool dev = DevOpen;
            if (InputReader.Pressed(GameKey.F1)) { if (DevOpen) CloseDev(); else OpenDev(); }
            else if (DevOpen && InputReader.Pressed(GameKey.Escape)) CloseDev();
            _dev.Tick();
            if (dev || DevOpen) // modal: nothing underneath sees this frame's input
            {
                _hud.Visible = _flightHud.Visible = false;
                return;
            }
            _hud.Visible = true;
            _hud.Tick();
            _map.Tick();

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

            HandleGlobalKeys();
            if (World == null) return; // returned to menu this frame
            if (Phase == Phase.Playing || Phase == Phase.Over)
            {
                if (Player.Alive && Phase == Phase.Playing) ReadPlayerInput();
                StepSim(dt);
            }
            SyncViews(dt);
            _fx.Update(Phase == Phase.Paused ? 0f : dt);
            UpdateCamera(dt);
            if (_shotDir != null) RunShots(dt);
        }

        private PadMode CurrentPadMode()
        {
            if (Phase == Phase.Over) return PadMode.Over;
            if (Phase != Phase.Playing || Player == null) return PadMode.Menu;
            if (MapOpen) return PadMode.Map;
            return Player.Alive ? PadMode.Fly : PadMode.Dead;
        }

        /// <summary>In menus and on the map, the left stick drives the mouse cursor.</summary>
        private Vector2 _padCursor;
        private bool _padCursorActive;

        private void MoveCursorWithStick(float dt)
        {
            Vector2 stick = InputReader.Stick;
            if (stick == Vector2.Zero || Input.MouseMode != Input.MouseModeEnum.Visible)
            {
                _padCursorActive = false;
                return;
            }
            var vp = GetViewport();
            Vector2 size = vp.GetVisibleRect().Size;
            if (!_padCursorActive) _padCursor = vp.GetMousePosition();
            _padCursorActive = true;
            // Gentle near the centre for precise picks; crosses the screen in about a second at full tilt.
            _padCursor += new Vector2(stick.X, -stick.Y) * stick.Length() * size.Y * 1.1f * dt;
            _padCursor = _padCursor.Clamp(Vector2.Zero, size - Vector2.One);
            InputReader.NoteWarp();
            vp.WarpMouse(_padCursor);
        }

        private void HandleGlobalKeys()
        {
            if (InputReader.Pressed(GameKey.Escape))
            {
                if (Phase == Phase.Playing) Pause();
                else if (Phase == Phase.Paused) Resume();
            }
            if (Phase == Phase.Over)
            {
                if (InputReader.Pressed(GameKey.R)) StartMatch();
                else if (InputReader.Pressed(GameKey.Enter)) { ReturnToMenu(); return; }
            }
            if (Phase == Phase.Playing && InputReader.Pressed(GameKey.Tab)) SetMapOpen(!MapOpen);
            if (!Player.Alive && Phase == Phase.Playing)
            {
                if (InputReader.Pressed(GameKey.T)) TimeScale = TimeScale > 1f ? 1f : 4f;
                if ((!MapOpen && InputReader.Pressed(GameKey.F)) || SpectateTarget == null || !SpectateTarget.Alive) CycleSpectate();
            }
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
        /// Stick and throttle go straight to the flight computer. Weapons: A or left mouse guns, B or right mouse missile,
        /// Flares are automatic. While the map is open the autopilot flies.
        /// </summary>
        private void ReadPlayerInput()
        {
            var s = _controls.Read();
            Pilot.Stick = new ControlInput { Pitch = s.Pitch, Roll = s.Roll, Yaw = s.Yaw, Throttle = s.Throttle };
            if (MapOpen) { Pilot.GunHeld = false; return; }

            if (!InputReader.MouseHeld(0)) _gunBlocked = false;
            Pilot.GunHeld = InputReader.MouseHeld(0) && !_gunBlocked;
            if (InputReader.MousePressed(1))
            {
                Pilot.FireMissilePressed = true;
                if (Player.MissileCooldown > 0f || World.ShotBlocker(Player) != null) DeniedUntil = World.Time + 0.6f;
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
                else World.Tick(dt);
                ProcessEvents();
            }
            _alpha = _accumulator / dt;
        }

        private void ProcessEvents()
        {
            foreach (var e in World.Events)
            {
                _sfx.OnEvent(e);
                var pos = e.Position.G();
                var actor = World.Get(e.ActorId);
                var target = World.Get(e.TargetId);
                switch (e.Type)
                {
                    case SimEventType.Kill:
                        _fx.Explosion(pos, 40f);
                        AddFeed(e.Text);
                        if (target == Player) SetMapOpen(false);
                        else if (actor == Player) ShowToast("KILL", Hud.HudGreen);
                        break;
                    case SimEventType.MissileHit:
                        _fx.Explosion(pos, 25f);
                        if (actor == Player && target != null && target.Alive) ShowToast("HIT", Hud.HudGreen);
                        break;
                    case SimEventType.GunHit:
                        _fx.Spark(pos);
                        if (actor == Player) HitMarkerUntil = World.Time + 0.2f;
                        if (target == Player) ShowToast("TAKING GUNFIRE", Hud.Warn, 1f);
                        break;
                    case SimEventType.MissileLaunched:
                        if (actor == Player) AddFeed(e.Text);
                        break;
                    case SimEventType.MissileDefeated:
                        if (target == Player)
                        {
                            ShowToast("MISSILE DEFEATED", Hud.HudGreen);
                            AddFeed($"Missile on you: {e.Text}");
                        }
                        else if (actor == Player) AddFeed($"Your missile: {e.Text}");
                        break;
                    case SimEventType.FlaresEmpty:
                        if (actor == Player) ShowToast("NO FLARES LEFT", Hud.Warn);
                        break;
                    case SimEventType.Flameout:
                        AddFeed(e.Text);
                        if (actor == Player) ShowToast("FLAMEOUT", Hud.Warn, 3f);
                        break;
                    case SimEventType.MatchOver:
                        AddFeed(e.Text);
                        Phase = Phase.Over;
                        UpdateCursor();
                        break;
                }
            }
            World.Events.Clear();
        }

        private void AddFeed(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            KillFeed.Add($"{World.Time:000}  {text}");
            if (KillFeed.Count > 8) KillFeed.RemoveAt(0);
        }

        // ------------------------------------------------------------------ drawing

        public Vector3 InterpPosition(Aircraft a) => a.PrevPosition.G().Lerp(a.Position.G(), _alpha);
        public Quaternion InterpRotation(Aircraft a) => a.PrevRotation.G().Slerp(a.Rotation.G(), _alpha).Normalized();

        private void SyncViews(float dt)
        {
            bool frozen = Phase == Phase.Paused || World.State == MatchState.Over;
            foreach (var a in World.Aircraft)
            {
                if (!_aircraftViews.TryGetValue(a.Id, out var view)) continue;
                if (!a.Alive) { view.Visible = false; continue; }
                view.Position = InterpPosition(a);
                view.Quaternion = InterpRotation(a);
                _jets[a.Id].Show(a.Body, dt, frozen);
            }

            var seen = new HashSet<int>();
            foreach (var m in World.Missiles)
            {
                seen.Add(m.Id);
                if (!_missileViews.TryGetValue(m.Id, out var mv))
                {
                    mv = Visuals.BuildMissile(m);
                    _worldRoot.AddChild(mv);
                    _missileViews[m.Id] = mv;
                }
                mv.Position = m.PrevPosition.G().Lerp(m.Position.G(), _alpha);
                mv.Quaternion = Conv.Look(m.Velocity.G());
                var trail = mv.GetNodeOrNull<Trail>("Trail");
                if (trail != null) trail.Emitting = m.MotorBurning;
            }
            var dead = new List<int>();
            foreach (var kv in _missileViews) if (!seen.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead)
            {
                var node = _missileViews[id];
                _missileViews.Remove(id);
                // Let the smoke trail linger.
                node.GetNodeOrNull<Node3D>("Body")?.QueueFree();
                var trail = node.GetNodeOrNull<Trail>("Trail");
                if (trail != null) trail.Emitting = false;
                GetTree().CreateTimer(8.0).Timeout += () => { if (IsInstanceValid(node)) node.QueueFree(); };
            }

            _fx.SyncBullets(World.Bullets);
            _fx.SyncFlares(World.Flares, _alpha, frozen ? 0f : dt);
        }

        private void UpdateCamera(float dt)
        {
            Aircraft follow = Player.Alive ? Player : SpectateTarget;
            if (follow == null) return;
            if (follow != _following) { _chase.Reset(InterpRotation(follow)); _following = follow; }
            Vector2 look = MapOpen ? Vector2.Zero : _controls.Look();
            _chase.Update(Cam, InterpPosition(follow), InterpRotation(follow), follow.Body, look, dt, Phase == Phase.Paused,
                (x, z) => Terrain.Surface(x, -z));
            _scenery.Follow(Cam, follow.Velocity.G());

            _flightHud.Body = follow.Body;
            _flightHud.Visible = !MapOpen && Player.Alive && Phase != Phase.Menu;
            _flightHud.QueueRedraw();
        }

        // ------------------------------------------------------------------ screenshots

        // `godot --path . -- --shot=C:/somewhere` saves the menu, then starts a match with a bot in your seat and saves the start,
        // the first merge and the first missile in the air, then quits. For checking the look without playing.
        private string _shotDir;
        private int _shot;
        private double _shotClock;

        private void RunShots(float dt)
        {
            _shotClock += dt;
            void Save(string name)
            {
                DirAccess.MakeDirRecursiveAbsolute(_shotDir);
                GetViewport().GetTexture().GetImage().SavePng($"{_shotDir}/{_shot}-{name}.png");
                GD.Print($"shot {name} at {World?.Time ?? 0:0} s, {Engine.GetFramesPerSecond():0} fps");
                _shot++;
                _shotClock = 0;
            }
            switch (_shot)
            {
                case 0: if (_shotClock > 1.5) { Save("menu"); StartMatch(); } break;
                case 1: if (_shotClock > 3.0) { Save("start"); TimeScale = 6f; } break;
                case 2:
                    if (NearestKnownRange() < 3000f || World.Time > 240f) { TimeScale = 1f; if (_shotClock > 1.5) Save("merge"); }
                    else _shotClock = 0;
                    break;
                case 3:
                    if (World.Missiles.Count > 0 && _shotClock > 1.0 || _shotClock > 60.0) Save("fight");
                    break;
                default: GetTree().Quit(); break;
            }
        }
    }
}
