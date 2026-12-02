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
        public AircraftType ChosenType = AircraftType.Dogfighter;
        public int TeamSize = 4;
        public float MouseSensitivity = 1f;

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

        public float Alpha => _alpha;

        public override void _Ready()
        {
            Engine.MaxFps = 120;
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
            _hud = new Hud { Name = "Hud", Root = this };
            hudLayer.AddChild(_hud);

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

            foreach (var a in World.Aircraft)
            {
                var view = Visuals.BuildAircraft(a);
                _worldRoot.AddChild(view);
                view.Position = a.Position.G();
                view.Quaternion = a.Rotation.G();
                _aircraftViews[a.Id] = view;
            }

            var fwd = Player.Forward.G();
            _aimRot = Conv.Look(fwd);
            AimDirection = fwd;
            Pilot.Throttle = 0.85f;
            TimeScale = 1f;
            SpectateTarget = null;
            _accumulator = 0f;
            Phase = Phase.Playing;
            LockCursor(true);
        }

        /// <summary>Random fill up to team size, max one AWACS per team.</summary>
        private void FillTeam(List<AircraftType> team, SimRandom rng)
        {
            var pool = new List<AircraftType> { AircraftType.Interceptor, AircraftType.Dogfighter, AircraftType.MissileTruck, AircraftType.Stealth };
            bool hasAwacs = team.Contains(AircraftType.Awacs);
            while (team.Count < TeamSize)
            {
                if (!hasAwacs && TeamSize >= 3 && rng.Chance(0.5f)) { team.Add(AircraftType.Awacs); hasAwacs = true; continue; }
                team.Add(pool[(int)(rng.Value() * pool.Count) % pool.Count]);
            }
        }

        public void ReturnToMenu()
        {
            ClearViews();
            World = null;
            Player = null;
            Phase = Phase.Menu;
            LockCursor(false);
        }

        public void Pause() { Phase = Phase.Paused; LockCursor(false); }
        public void Resume() { Phase = Phase.Playing; LockCursor(true); }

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
            InputReader.Poll();
            _hud.Tick();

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
            if (!Player.Alive && Phase == Phase.Playing)
            {
                if (InputReader.Pressed(GameKey.T)) TimeScale = TimeScale > 1f ? 1f : 4f;
                if (InputReader.Pressed(GameKey.Tab) || SpectateTarget == null || !SpectateTarget.Alive) CycleSpectate();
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
            // Free mouse aim: rotate the aim frame in its own axes so loops over the top work.
            // 0.22 degrees per pixel at sensitivity 1.
            Vector2 md = InputReader.MouseDelta() * 0.22f * MouseSensitivity;
            float yaw = -md.X, pitch = -md.Y; // mouse right turns right, mouse up pitches up
            _aimRot = (_aimRot * new Quaternion(Vector3.Up, Mathf.DegToRad(yaw)) * new Quaternion(Vector3.Right, Mathf.DegToRad(pitch))).Normalized();
            Vector3 aimFwd = _aimRot * Vector3.Forward;
            // Gently keep the horizon level, except near vertical where "level" is undefined.
            if (Mathf.Abs(aimFwd.Y) < 0.8f)
                _aimRot = _aimRot.Slerp(Conv.Look(aimFwd), Mathf.Min(1f, 2f * dt)).Normalized();
            AimDirection = _aimRot * Vector3.Forward;

            Pilot.AimDirection = AimDirection.S();
            float thr = Pilot.Throttle;
            if (InputReader.Held(GameKey.W)) thr += 0.6f * dt;
            if (InputReader.Held(GameKey.S)) thr -= 0.6f * dt;
            thr += InputReader.Scroll() * 0.05f;
            Pilot.Throttle = Mathf.Clamp(thr, 0f, 1f);
            Pilot.RollOverride = (InputReader.Held(GameKey.D) ? 1f : 0f) - (InputReader.Held(GameKey.A) ? 1f : 0f);
            Pilot.GunHeld = InputReader.MouseHeld(0);
            if (InputReader.MousePressed(1)) Pilot.FireMissilePressed = true;
            if (InputReader.Pressed(GameKey.Q)) Pilot.CycleMissilePressed = true;
            if (InputReader.Pressed(GameKey.Tab)) Pilot.CycleTargetPressed = true;
            if (InputReader.Pressed(GameKey.F)) Pilot.FlarePressed = true;
            if (InputReader.Pressed(GameKey.C)) Pilot.ChaffPressed = true;
            if (InputReader.Pressed(GameKey.Space)) Pilot.AbilityPressed = true;
        }

        private void StepSim(float frameDt)
        {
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
            foreach (var e in World.Events)
            {
                var pos = e.Position.G();
                var actor = World.Get(e.ActorId);
                switch (e.Type)
                {
                    case SimEventType.Kill:
                        _fx.Explosion(pos, 120f);
                        AddFeed(e.Text);
                        break;
                    case SimEventType.MissileHit:
                        _fx.Explosion(pos, 60f);
                        break;
                    case SimEventType.GunHit:
                        _fx.Spark(pos);
                        break;
                    case SimEventType.Flare:
                        if (actor != null) _fx.Flare(pos, actor.Velocity.G());
                        break;
                    case SimEventType.Chaff:
                        if (actor != null) _fx.Chaff(pos, actor.Velocity.G());
                        break;
                    case SimEventType.MissileLaunched:
                        if (actor == Player || World.Get(e.TargetId) == Player) AddFeed(e.Text);
                        break;
                    case SimEventType.MissileDefeated:
                        if (World.Get(e.TargetId) == Player && e.Text != "ran out of energy" && e.Text != "timed out" && e.Text != "hit the ground")
                            AddFeed($"Missile defeated: {e.Text}");
                        else if (actor == Player) AddFeed($"Your missile: {e.Text}");
                        break;
                    case SimEventType.Jam:
                        AddFeed(e.Text);
                        break;
                    case SimEventType.MatchOver:
                        AddFeed(e.Text);
                        Phase = Phase.Over;
                        LockCursor(false);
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
