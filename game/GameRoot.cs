using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    public enum Phase { Menu, Playing, Paused, Over }

    /// <summary>
    /// Owns the simulation and everything that draws it. Runs the sim at a fixed 60 Hz and draws
    /// with interpolation. Input is fed to a <see cref="MouseAimPilot"/>, the same kind of object a network peer would drive later.
    /// The whole sandbox (arena, camera, HUD) is built from code here; Main.tscn is just this node.
    /// </summary>
    public partial class GameRoot : Node3D
    {
        // ---- menu selections
        public AircraftType ChosenType = AircraftType.Fighter;
        public int TeamSize = 4;
        public float MouseSensitivity = 1f;
        public bool InvertStick; // stick forward = nose down

        // ---- runtime
        public Phase Phase = Phase.Menu;
        public World World;
        public Aircraft Player;
        public MouseAimPilot Pilot;
        public Camera3D Cam;
        public Vector3 AimDirection = Vector3.Forward;
        public float TimeScale = 1f;
        public readonly List<string> KillFeed = new List<string>();
        public Aircraft SpectateTarget;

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
        private bool _gunBlocked; // the trigger must be released before the gun works again
        private float _accumulator;
        private float _alpha;
        private int _seed;
        private readonly Dictionary<int, Node3D> _aircraftViews = new Dictionary<int, Node3D>();
        private readonly Dictionary<int, Node3D> _missileViews = new Dictionary<int, Node3D>();
        private Node3D _worldRoot;
        private FxSystem _fx;
        private Hud _hud;
        private Quaternion _aimRot = Quaternion.Identity;
        private Vector3 _camVelocity;
        private Vector2 _padCursor;
        private bool _padCursorActive;

        public float Alpha => _alpha;

        public override void _Ready()
        {
            Engine.MaxFps = 120;
            if (!_flightArgUsed && System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--flight") >= 0)
            {
                _flightArgUsed = true; // only on launch, not when coming back to the menu
                CallDeferred(MethodName.StartFlightTest);
            }
            Visuals.BuildEnvironment(this);

            Cam = new Camera3D { Name = "Camera", Near = 1f, Far = 80000f, Fov = 65f, Current = true };
            AddChild(Cam);
            Cam.Position = new Vector3(0, 6000, 14000);
            Cam.RotationDegrees = new Vector3(-10f, 0f, 0f);

            _worldRoot = new Node3D { Name = "MatchObjects" };
            AddChild(_worldRoot);
            _fx = new FxSystem(_worldRoot);

            var hudLayer = new CanvasLayer { Name = "HudLayer" };
            AddChild(hudLayer);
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

            // `godot --path . -- --autostart` skips the menu (handy for quick tests).
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--autostart") >= 0) StartMatch();
        }

        public override void _Input(InputEvent e) => InputReader.Feed(e);

        // ------------------------------------------------------------------ match lifecycle

        public void StartMatch()
        {
            ClearViews();
            KillFeed.Clear();
            _seed++;
            var rng = new SimRandom(_seed);

            var team0 = new List<AircraftType> { ChosenType };
            var team1 = new List<AircraftType>();
            FillTeam(team0, rng);
            FillTeam(team1, rng);

            World = World.CreateMatch(team0, team1, _seed);
            Player = World.Aircraft[0]; // our chosen plane is spawned first
            Pilot = new MouseAimPilot();
            Player.Pilot = Pilot;
            Player.IsPlayer = true;
            Player.Name = "You";
            foreach (var a in World.Aircraft) if (!a.IsPlayer) a.Name = $"{a.Def.Name}";
            foreach (var a in World.Aircraft) if (!a.IsPlayer && a.Team == Player.Team) a.Order = Order.Follow(Player.Id);

            foreach (var a in World.Aircraft)
            {
                var view = Visuals.BuildAircraft(a);
                _worldRoot.AddChild(view);
                view.Position = a.Position.G();
                view.Quaternion = a.Rotation.G();
                _aircraftViews[a.Id] = view;
            }

            TimeScale = 1f;
            SpectateTarget = null;
            _accumulator = 0f;
            _camVelocity = Vector3.Zero;
            Toast = null;
            ToastUntil = DeniedUntil = HitMarkerUntil = 0f;
            ResetAim();
            Phase = Phase.Playing;
            SetMapOpen(true);
        }

        private void FillTeam(List<AircraftType> team, SimRandom rng)
        {
            while (team.Count < TeamSize) team.Add((AircraftType)((int)(rng.Value() * 3) % 3));
        }

        /// <summary>The new flight model, on its own: one jet, no combat.</summary>
        public void StartFlightTest() => GetTree().ChangeSceneToFile("res://game/flight/FlightLab.tscn");

        public void ReturnToMenu()
        {
            ClearViews();
            MapOpen = false;
            World = null;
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
            if (!open && Player != null) { ResetAim(); _gunBlocked = true; }
            UpdateCursor();
        }

        private void ResetAim()
        {
            var fwd = Player.Forward.G();
            _aimRot = Conv.Look(fwd);
            AimDirection = fwd;
            if (Pilot != null) Pilot.AimDirection = Player.Forward;
        }

        private void UpdateCursor()
        {
            bool capture = Phase == Phase.Playing && !MapOpen;
            LockCursor(capture);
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
            _missileViews.Clear();
            _fx?.Clear();
        }

        private static void LockCursor(bool locked) =>
            Input.MouseMode = locked ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;

        // ------------------------------------------------------------------ frame

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            Frame(dt);
            _sfx.Tick(dt);
        }

        private void Frame(float dt)
        {
            InputReader.Poll(CurrentPadMode(), GetWindow().HasFocus());
            MoveCursorWithStick(dt);
            bool dev = DevOpen;
            if (InputReader.Pressed(GameKey.F1)) { if (DevOpen) CloseDev(); else OpenDev(); }
            else if (DevOpen && InputReader.Pressed(GameKey.Escape)) CloseDev();
            _dev.Tick();
            if (dev || DevOpen) // modal: nothing underneath sees this frame's input
            {
                _hud.Visible = !DevOpen;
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
                return;
            }

            HandleGlobalKeys();
            if (World == null) return; // returned to menu this frame
            if (Phase == Phase.Playing || Phase == Phase.Over)
            {
                if (Player.Alive && Phase == Phase.Playing) ReadPlayerInput(dt);
                StepSim(dt);
            }
            SyncViews();
            _fx.Update(Phase == Phase.Paused ? 0f : dt);
            UpdateCamera(dt);
        }

        private PadMode CurrentPadMode()
        {
            if (Phase == Phase.Over) return PadMode.Over;
            if (Phase != Phase.Playing || Player == null) return PadMode.Menu;
            if (MapOpen) return PadMode.Map;
            return Player.Alive ? PadMode.Fly : PadMode.Dead;
        }

        /// <summary>In menus and on the map, the left stick drives the mouse cursor.</summary>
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

        private void ReadPlayerInput(float dt)
        {
            Pilot.BurnerHeld = InputReader.Held(GameKey.Shift);
            Pilot.BrakeHeld = InputReader.Held(GameKey.S);
            if (InputReader.Pressed(GameKey.Space)) Pilot.CountermeasurePressed = true;
            if (MapOpen) { Pilot.GunHeld = false; ResetAim(); return; } // the camera tracks the nose behind the map

            if (InputReader.UsingPad) StickAim(dt);
            else MouseAim(dt);

            Pilot.AimDirection = AimDirection.S();
            if (!InputReader.MouseHeld(0)) _gunBlocked = false;
            Pilot.GunHeld = InputReader.MouseHeld(0) && !_gunBlocked;
            if (InputReader.MousePressed(1))
            {
                Pilot.FireMissilePressed = true;
                if (Player.MissileCooldown > 0f || World.ShotBlocker(Player) != null) DeniedUntil = World.Time + 0.4f;
            }
        }

        private void MouseAim(float dt)
        {
            // Free mouse aim: rotate the aim frame in its own axes so loops over the top work.
            // 0.22 degrees per pixel at sensitivity 1.
            Vector2 md = InputReader.MouseDelta() * 0.22f * MouseSensitivity;
            float yaw = -md.X, pitch = -md.Y; // mouse right turns right, mouse up pitches up
            _aimRot = (_aimRot * new Quaternion(Vector3.Up, Mathf.DegToRad(yaw)) * new Quaternion(Vector3.Right, Mathf.DegToRad(pitch))).Normalized();
            Vector3 aimFwd = _aimRot * Vector3.Forward;
            // Gently keep the horizon level, except near vertical where "level" is undefined.
            if (Mathf.Abs(aimFwd.Y) < 0.8f)
                _aimRot = _aimRot.Slerp(Conv.Look(aimFwd), Mathf.Min(1f, 2f * dt)).Normalized();
            // The aim can't run far ahead of the nose, so when the mouse stops the turn ends soon after and the wings level.
            Vector3 nose = Player.Forward.G();
            aimFwd = _aimRot * Vector3.Forward;
            float over = nose.AngleTo(aimFwd) - Mathf.DegToRad(SimConfig.MaxAimLead);
            if (over > 0f)
            {
                Vector3 axis = aimFwd.Cross(nose);
                if (axis.LengthSquared() > 1e-6f) _aimRot = (new Quaternion(axis.Normalized(), over) * _aimRot).Normalized();
            }
            AimDirection = _aimRot * Vector3.Forward;
        }

        /// <summary>
        /// The stick says how far to lead the nose, so holding it turns and letting go stops the turn and levels the wings.
        /// </summary>
        private void StickAim(float dt)
        {
            Vector2 stick = InputReader.Stick;
            Vector3 nose = InterpRotation(Player) * Vector3.Forward;
            // Carry the view frame round with the nose, so holding the stick back flies a whole loop.
            Vector3 fwd = _aimRot * Vector3.Forward;
            Vector3 axis = fwd.Cross(nose);
            Quaternion frame = axis.LengthSquared() > 1e-10f
                ? (new Quaternion(axis.Normalized(), fwd.AngleTo(nose)) * _aimRot).Normalized() : _aimRot;
            bool upright = (frame * Vector3.Up).Y > 0f;
            if (Mathf.Abs(nose.Y) < 0.8f && (upright || stick == Vector2.Zero))
                frame = frame.Slerp(Conv.Look(nose), Mathf.Min(1f, 2f * dt)).Normalized();

            float lead = Mathf.DegToRad(SimConfig.MaxAimLead) * stick.Length(); // scaled again by the stick below: fine control near the centre
            var aim = frame * new Quaternion(Vector3.Up, -stick.X * lead) * new Quaternion(Vector3.Right, (InvertStick ? -stick.Y : stick.Y) * lead);
            AimDirection = aim * Vector3.Forward;
            _aimRot = _aimRot.Slerp(frame, 1f - Mathf.Exp(-8f * dt)).Normalized(); // the camera eases after the nose
        }

        private void StepSim(float frameDt)
        {
            if (World.State == MatchState.Over) { _alpha = 1f; return; } // hold the last frame still
            const float dt = SimConfig.Dt;
            _accumulator += Mathf.Min(frameDt, 0.1f) * TimeScale;
            while (_accumulator >= dt)
            {
                _accumulator -= dt;
                World.Tick(dt);
                ProcessEvents();
            }
            _alpha = _accumulator / dt;
        }

        private void ProcessEvents()
        {
            bool fooledForMe = false; // the sim reports the fooled missile before the countermeasure itself
            foreach (var e in World.Events)
            {
                _sfx.OnEvent(e);
                var pos = e.Position.G();
                var actor = World.Get(e.ActorId);
                var target = World.Get(e.TargetId);
                switch (e.Type)
                {
                    case SimEventType.Kill:
                        _fx.Explosion(pos, 120f);
                        AddFeed(e.Text);
                        if (target == Player) SetMapOpen(false);
                        else if (actor == Player) ShowToast("KILL", Hud.HudGreen);
                        break;
                    case SimEventType.MissileHit:
                        _fx.Explosion(pos, 60f);
                        break;
                    case SimEventType.GunHit:
                        _fx.Spark(pos);
                        if (actor == Player) HitMarkerUntil = World.Time + 0.2f;
                        if (target == Player) ShowToast("TAKING GUNFIRE", Hud.Warn, 1f);
                        break;
                    case SimEventType.MissileLaunched:
                        if (actor == Player || (target == Player && Player.KnownContacts.Contains(e.ActorId))) AddFeed(e.Text);
                        break;
                    case SimEventType.MissileDefeated:
                        // A defeated missile emits a second event when it finally dies; ignore that one.
                        bool fooled = e.Text == "fooled by countermeasures";
                        if (!fooled && e.Text != "overshot" && e.Text != "shaken by the turn") break;
                        if (target == Player)
                        {
                            ShowToast("MISSILE DEFEATED", Hud.HudGreen);
                            AddFeed($"Missile defeated: {e.Text}");
                            if (fooled) fooledForMe = true;
                        }
                        else if (actor == Player) AddFeed($"Your missile: {e.Text}");
                        break;
                    case SimEventType.Countermeasure:
                        if (actor != null) _fx.Countermeasure(pos, actor.Velocity.G());
                        if (actor == Player && !fooledForMe) ShowToast("NO MISSILE IN THE AIR", Hud.Amber);
                        break;
                    case SimEventType.CountermeasureWasted:
                        if (actor != null) _fx.Countermeasure(pos, actor.Velocity.G());
                        if (actor == Player) ShowToast($"WASTED: {e.Text}", Hud.Warn);
                        break;
                    case SimEventType.CountermeasureEmpty:
                        if (actor == Player) ShowToast("NO COUNTERMEASURES LEFT", Hud.Warn);
                        break;
                    case SimEventType.Flameout:
                        AddFeed(e.Text);
                        if (actor == Player) ShowToast("FLAMEOUT", Hud.Warn, 3f);
                        break;
                    case SimEventType.Sweep:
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
        public Quaternion InterpRotation(Aircraft a) => a.PrevRotation.G().Slerp(a.Rotation.G(), _alpha);

        private void SyncViews()
        {
            foreach (var a in World.Aircraft)
            {
                if (!_aircraftViews.TryGetValue(a.Id, out var view)) continue;
                if (!a.Alive) { view.Visible = false; continue; }
                view.Position = InterpPosition(a);
                view.Quaternion = InterpRotation(a);
                var burner = view.GetNodeOrNull<Node3D>("Burner");
                if (burner != null)
                {
                    burner.Visible = a.Engine == EngineState.Burner;
                    float f = 0.85f + 0.15f * Mathf.Sin(Time.GetTicksMsec() * 0.04f + a.Id);
                    burner.Scale = new Vector3(1f, 1f, f) * Visuals.ModelScale;
                }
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
                mv.Quaternion = Conv.Look(m.Direction.G());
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
        }

        private void UpdateCamera(float dt)
        {
            Aircraft follow = Player.Alive ? Player : SpectateTarget;
            if (follow == null) return;
            Vector3 pos = InterpPosition(follow);
            Quaternion camRot = follow == Player
                ? _aimRot
                : Conv.Look(InterpRotation(follow) * Vector3.Forward);
            Vector3 desired = pos + camRot * new Vector3(0f, 14f, 75f);
            Cam.Position = SmoothDamp(Cam.Position, desired, ref _camVelocity, 0.05f, dt);
            Cam.Quaternion = camRot;
        }

        /// <summary>Critically damped spring toward a target (same curve as Unity's SmoothDamp).</summary>
        private static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 velocity, float smoothTime, float dt)
        {
            smoothTime = Mathf.Max(0.0001f, smoothTime);
            float omega = 2f / smoothTime;
            float x = omega * dt;
            float exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
            Vector3 change = current - target;
            Vector3 temp = (velocity + omega * change) * dt;
            velocity = (velocity - omega * temp) * exp;
            return target + (change + temp) * exp;
        }
    }
}
