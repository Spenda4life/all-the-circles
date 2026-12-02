using System.Collections.Generic;
using AllTheCircles.Sim;
using UnityEngine;

namespace AllTheCircles.Game
{
    public enum Phase { Menu, Playing, Paused, Over }

    /// <summary>
    /// Owns the simulation and everything that draws it. Runs the sim at a fixed 60 Hz and draws
    /// with interpolation. Input is fed to a <see cref="MouseAimPilot"/>, the same kind of object a network peer would drive later.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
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
        public Camera Cam;
        public Vector3 AimDirection = Vector3.forward;
        public float TimeScale = 1f;
        public readonly List<string> KillFeed = new List<string>();
        public Aircraft SpectateTarget;

        private float _accumulator;
        private float _alpha;
        private int _seed;
        private readonly Dictionary<int, GameObject> _aircraftViews = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _missileViews = new Dictionary<int, GameObject>();
        private Transform _worldRoot;
        private FxSystem _fx;
        private Quaternion _aimRot = Quaternion.identity;
        private Vector3 _camVelocity;

        public float Alpha => _alpha;

        private void Awake()
        {
            Application.targetFrameRate = 120;
            Visuals.BuildEnvironment();
            Cam = Camera.main;
            if (Cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                Cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Visuals.Sky;
            Cam.nearClipPlane = 1f;
            Cam.farClipPlane = 80000f;
            Cam.fieldOfView = 65f;
            Cam.transform.position = new Vector3(0, 6000, -14000);
            Cam.transform.rotation = Quaternion.Euler(10f, 0f, 0f);

            gameObject.AddComponent<Hud>().Root = this;
            _worldRoot = new GameObject("MatchObjects").transform;
            _fx = new FxSystem(_worldRoot);
            _seed = System.Environment.TickCount;
        }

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

            foreach (var a in World.Aircraft) _aircraftViews[a.Id] = Visuals.BuildAircraft(a);
            foreach (var kv in _aircraftViews) kv.Value.transform.SetParent(_worldRoot, true);

            var fwd = Player.Forward.U();
            _aimRot = Quaternion.LookRotation(fwd, Vector3.up);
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

        private void ClearViews()
        {
            foreach (var v in _aircraftViews.Values) if (v != null) Destroy(v);
            foreach (var v in _missileViews.Values) if (v != null) Destroy(v);
            _aircraftViews.Clear();
            _missileViews.Clear();
            _fx?.Clear();
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (Phase == Phase.Menu || World == null)
            {
                // Slow orbit over the arena behind the menu.
                Cam.transform.RotateAround(new Vector3(0, 0, 0), Vector3.up, 2f * Time.deltaTime);
                return;
            }

            HandleGlobalKeys();
            if (Phase == Phase.Playing || Phase == Phase.Over)
            {
                if (Player.Alive && Phase == Phase.Playing) ReadPlayerInput();
                StepSim(Time.deltaTime);
            }
            SyncViews();
            _fx.Update(Time.deltaTime * (Phase == Phase.Paused ? 0f : 1f));
        }

        private void LateUpdate()
        {
            if (World != null) UpdateCamera();
        }

        private void HandleGlobalKeys()
        {
            if (InputReader.Pressed(GameKey.Escape))
            {
                if (Phase == Phase.Playing) { Phase = Phase.Paused; LockCursor(false); }
                else if (Phase == Phase.Paused) { Phase = Phase.Playing; LockCursor(true); }
            }
            if (Phase == Phase.Over)
            {
                if (InputReader.Pressed(GameKey.R)) StartMatch();
                else if (InputReader.Pressed(GameKey.Enter)) ReturnToMenu();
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

        private void ReadPlayerInput()
        {
            // Free mouse aim: rotate the aim frame in its own axes so loops over the top work.
            Vector2 md = InputReader.MouseDelta() * MouseSensitivity * 2.2f;
            _aimRot = _aimRot * Quaternion.Euler(-md.y, md.x, 0f);
            Vector3 aimFwd = _aimRot * Vector3.forward;
            // Gently keep the horizon level, except near vertical where "level" is undefined.
            if (Mathf.Abs(aimFwd.y) < 0.8f)
                _aimRot = Quaternion.Slerp(_aimRot, Quaternion.LookRotation(aimFwd, Vector3.up), 2f * Time.deltaTime);
            AimDirection = _aimRot * Vector3.forward;

            Pilot.AimDirection = AimDirection.S();
            float thr = Pilot.Throttle;
            if (InputReader.Held(GameKey.W)) thr += 0.6f * Time.deltaTime;
            if (InputReader.Held(GameKey.S)) thr -= 0.6f * Time.deltaTime;
            thr += InputReader.Scroll() * 0.05f;
            Pilot.Throttle = Mathf.Clamp01(thr);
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
                var pos = e.Position.U();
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
                        if (actor != null) _fx.Flare(pos, actor.Velocity.U());
                        break;
                    case SimEventType.Chaff:
                        if (actor != null) _fx.Chaff(pos, actor.Velocity.U());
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

        public Vector3 InterpPosition(Aircraft a) => Vector3.Lerp(a.PrevPosition.U(), a.Position.U(), _alpha);
        public Quaternion InterpRotation(Aircraft a) => Quaternion.Slerp(a.PrevRotation.U(), a.Rotation.U(), _alpha);

        private void SyncViews()
        {
            foreach (var a in World.Aircraft)
            {
                if (!_aircraftViews.TryGetValue(a.Id, out var view) || view == null) continue;
                if (!a.Alive) { if (view.activeSelf) view.SetActive(false); continue; }
                view.transform.SetPositionAndRotation(InterpPosition(a), InterpRotation(a));
            }

            var seen = new HashSet<int>();
            foreach (var m in World.Missiles)
            {
                seen.Add(m.Id);
                if (!_missileViews.TryGetValue(m.Id, out var mv))
                {
                    mv = Visuals.BuildMissile(m);
                    mv.transform.SetParent(_worldRoot, true);
                    mv.transform.position = m.Position.U();
                    _missileViews[m.Id] = mv;
                }
                mv.transform.position = Vector3.Lerp(m.PrevPosition.U(), m.Position.U(), _alpha);
                mv.transform.rotation = Quaternion.LookRotation(m.Direction.U());
            }
            var dead = new List<int>();
            foreach (var kv in _missileViews) if (!seen.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead)
            {
                var go = _missileViews[id];
                _missileViews.Remove(id);
                // Let the smoke trail linger.
                var body = go.transform.Find("Body");
                if (body != null) Destroy(body.gameObject);
                Destroy(go, 8f);
            }

            _fx.SyncBullets(World.Bullets);
        }

        private void UpdateCamera()
        {
            Aircraft follow = Player.Alive ? Player : SpectateTarget;
            if (follow == null) return;
            Vector3 pos = InterpPosition(follow);
            Quaternion camRot = follow == Player
                ? _aimRot
                : Quaternion.LookRotation(InterpRotation(follow) * Vector3.forward, Vector3.up);
            Vector3 desired = pos + camRot * new Vector3(0f, 14f, -75f);
            Cam.transform.position = Vector3.SmoothDamp(Cam.transform.position, desired, ref _camVelocity, 0.05f, Mathf.Infinity, Time.unscaledDeltaTime);
            Cam.transform.rotation = camRot;
        }
    }
}
