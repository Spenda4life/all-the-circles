using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;
using SQuat = System.Numerics.Quaternion;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Films a hard turn frame by frame, for judging the wing vapour in motion:
    /// <c>godot --path . --fixed-fps 25 --resolution 640x360 -- --vapourclip=DIR --view=chase --jet=0</c>.
    /// The jet really flies: level, then a full pull, then let go. Views: chase (the player's own camera), close, front, far, above, below.
    /// <c>--launch</c> films two missile launches instead (views side, under and wing are for them).
    /// <c>--crossing</c> with it films one missile at a jet crossing 30 degrees off the nose (views chase, behind and missile), to the hit; <c>--nophase</c> without its launch phase.
    /// <c>--jet=1</c> the radius jet, <c>--overpull</c> a slow limiter-off pull into the stall.
    /// </summary>
    public partial class VapourClip : Node3D
    {
        private const float WarmUp = 0.6f, PullAt = 1.0f, LetGoAt = 3.2f, End = 4.2f; // s

        private readonly ChaseCamera _chase = new ChaseCamera();
        private FlightWorld _world;
        private Camera3D _cam;
        private readonly Node3D _jet = new Node3D(); // carries the model, which shudders about it
        private JetModel _model;
        private FlightBody _body;
        private string _dir = "/tmp/vapour", _view = "chase";
        private bool _overPull, _launch, _crossing, _done;
        private Node3D _target;
        private SVec3 _targetAt, _targetVel;
        private BlastFx _blast;
        private Vector3 _eye, _look;
        private float _fov;
        private Aircraft _shooter;
        private readonly List<(Missile M, Node3D View)> _shots = new List<(Missile, Node3D)>();
        private SmokeFx _smoke;
        private float _time, _acc;
        private int _frame;

        public override void _Ready()
        {
            JetStyle.ReadArgs();
            int type = 0;
            foreach (string a in OS.GetCmdlineUserArgs())
            {
                if (a.StartsWith("--vapourclip=")) _dir = a.Substring(13);
                if (a.StartsWith("--view=")) _view = a.Substring(7);
                if (a.StartsWith("--jet=")) type = int.Parse(a.Substring(6));
                if (a == "--overpull") _overPull = true;
                if (a == "--launch") _launch = true;
                if (a == "--crossing") _crossing = true;
                if (a == "--nophase") WeaponDefs.Missile.LaunchG = WeaponDefs.Missile.LaunchTime = 0f;
            }
            Graphics.Setup(GetViewport());
            _world = new FlightWorld { Terrain = Terrain.Shared };
            AddChild(_world);
            var def = type == 0 ? AircraftDefs.RateJet : AircraftDefs.RadiusJet;
            _model = new JetModel { Tint = Visuals.TeamColor(type), Look = def.Look };
            AddChild(_jet);
            _jet.AddChild(_model);
            _cam = new Camera3D { Near = 0.2f, Far = 100000f, Current = true };
            AddChild(_cam);
            _shooter = new Aircraft(0, 0, def);
            _body = _shooter.Body;
            _body.StoresMass = 900f;
            _body.Reset(new SVec3(0f, 1500f, 0f), SimMath.Forward, _overPull ? 125f : 235f);
            _body.Rotation = SimMath.RotateLocal(_body.Rotation, SQuat.CreateFromAxisAngle(SimMath.Forward, _overPull ? -0.5f : -1.2f));
            if (_crossing)
            {
                _body.Reset(new SVec3(0f, 3500f, 0f), SimMath.Forward, 180f);
                _targetVel = SimMath.Right * 230f;
                _targetAt = _body.Position + SimMath.Forward * 180f * PullAt + SimMath.Yaw(SimMath.Forward, 30f * SimMath.Deg2Rad) * 914f - _targetVel * PullAt;
                _target = new Node3D();
                AddChild(_target);
                _target.AddChild(new JetModel { Tint = Visuals.TeamColor(1 - type), Look = (type == 0 ? AircraftDefs.RadiusJet : AircraftDefs.RateJet).Look });
            }
            _chase.Reset(_body.Rotation.G());
            DirAccess.MakeDirRecursiveAbsolute(_dir);
        }

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            _time += dt;
            bool pull = !_launch && _time > PullAt && _time < LetGoAt;
            _body.Input = new PilotInput { Pitch = pull ? 1f : 0f, Throttle = 1f, OverPull = _overPull && pull };
            for (_acc += dt; _acc >= FlightBody.StepTime; _acc -= FlightBody.StepTime) _body.Step();

            if (_crossing)
            {
                _targetAt += _targetVel * dt;
                _target.Visible = !_done;
                _target.Position = _targetAt.G();
                _target.Quaternion = Conv.Look(_targetVel.G());
            }
            _jet.Position = _body.Position.G();
            _jet.Quaternion = _body.Rotation.G();
            _model.Show(_body, dt, false);
            if (_launch) Launches(dt);
            if (_view == "chase")
                _chase.Update(_cam, _jet.Position, _jet.Quaternion, _body, Vector2.Zero, dt, false, _world.Terrain.Height);
            else if (_view is "missile" or "behind") // turned with neither jet nor missile: its swing, its smoke and its target in one picture
            {
                bool behind = _view == "behind"; // from over the shooter, or along with the missile
                Vector3 from = _shots.Count == 0 ? _jet.Position : _shots[0].View.Position;
                _eye = behind ? _jet.Position + new Vector3(-14f, 15f, 34f) : _done ? _eye : from + new Vector3(-9f, 9f, 24f);
                Vector3 toShot = (from - _eye).Normalized(), toTarget = (_target.Position - _eye).Normalized();
                _look = _look == Vector3.Zero ? (toShot + toTarget).Normalized() : _look.Lerp((toShot + toTarget * 0.9f).Normalized(), 1f - Mathf.Exp(-dt * 4f)).Normalized();
                _cam.Fov = behind ? Mathf.Clamp(Mathf.RadToDeg(toShot.AngleTo(toTarget)) * 1.5f, 26f, 58f) : 55f;
                if (behind && _fov > 0f) _cam.Fov = Mathf.Lerp(_fov, _cam.Fov, 1f - Mathf.Exp(-dt * 2.5f));
                _fov = _cam.Fov;
                _cam.Position = _eye;
                _cam.LookAt(_eye + _look, Vector3.Up);
                Vector2 on = _cam.IsPositionBehind(_target.Position) ? new Vector2(-99f, -99f) : _cam.UnprojectPosition(_target.Position);
                GD.Print($"[mark] {_frame} {_time:0.00} {on.X:0} {on.Y:0} {(_target.Position - from).Length():0} {(_done ? 1 : 0)}");
            }
            else
            {
                var (at, to, fov) = _view switch
                {
                    "front" => (new Vector3(-12f, 7f, -13f), new Vector3(0f, 0f, 2f), 50f),
                    "below" => (new Vector3(3f, -5f, 26f), new Vector3(0f, 0f, 2f), 40f),
                    "above" => (new Vector3(17f, 25f, -7f), new Vector3(0f, 0f, 0.5f), 36f),
                    "side" => (new Vector3(-24f, 1f, 3f), new Vector3(0f, -1f, -7f), 50f),
                    "under" => (new Vector3(-9f, -6f, 13f), new Vector3(0f, -1f, -6f), 60f),
                    "wing" => (new Vector3(-3.5f, 2.2f, -5f), new Vector3(-3.6f, -0.8f, 1.5f), 65f),
                    "far" => (new Vector3(35f, 60f, 70f), new Vector3(0f, 0f, 6f), 34f),
                    _ => (new Vector3(9f, 9f, 16f), new Vector3(0f, 0.5f, 2f), 52f),
                };
                _cam.Fov = fov;
                _cam.Position = _jet.Transform * at;
                _cam.LookAt(_jet.Transform * to, _jet.Quaternion * Vector3.Up);
            }
            _smoke?.Draw(_cam);
            _blast?.Draw(dt, _cam);
            _world.Follow(_cam, _body.Velocity.G());

            // The screen still holds the frame before this one; close enough, and the warm-up hides the first.
            if (_time > WarmUp) GetViewport().GetTexture().GetImage().SaveJpg($"{_dir}/{_frame++:000}.jpg", 0.95f);
            if (_time < (_crossing ? 7f : End)) return;
            GD.Print($"[vapourclip] {_view}: {_frame} frames");
            GetTree().Quit();
        }

        /// <summary>Two missiles, let go as the match does and drawn by the same code.</summary>
        private void Launches(float dt)
        {
            _smoke ??= new SmokeFx(this);
            if (_shots.Count < (_crossing ? 1 : 2) && _time > PullAt + 1.5f * _shots.Count)
            {
                var d = WeaponDefs.Missile;
                SVec3 nose = SVec3.Transform(SimMath.Forward, _body.Rotation), up = SVec3.Transform(SVec3.UnitY, _body.Rotation);
                var m = new Missile { Id = _shots.Count, Def = d, ShooterId = 0, Position = _body.Position + nose * 4f - up * 2.5f, Velocity = _body.Velocity + nose * 15f, Mass = d.LaunchMass };
                _shooter.Missiles--;
                var view = Visuals.BuildMissile(m.Id);
                AddChild(view);
                _shots.Add((m, view));
            }
            _model.Missiles = _shooter.Missiles;
            foreach (var (m, view) in _shots)
            {
                if (_done) break;
                for (int i = 0; i < 4; i++) // the sim's own short step
                {
                    SVec3 want = _crossing ? MissileFlight.Guidance(m.Def, m.Age, m.Position, m.Velocity, _targetAt - _targetVel * (dt * (3 - i) / 4f), _targetVel) : new SVec3(0f, SimMath.G, 0f);
                    SVec3 before = m.Position;
                    MissileFlight.Step(m.Def, ref m.Position, ref m.Velocity, ref m.Mass, m.Age, want, dt / 4f);
                    m.Age += dt / 4f;
                    if (_crossing && SimMath.ClosestApproach(before, m.Position, _targetAt - _targetVel * dt, _targetAt) < m.Def.FuseRadius) _done = true;
                }
                if (_done)
                {
                    view.Visible = false;
                    _smoke.LayRocket(m.Id, false, Vector3.Zero, 0f);
                    (_blast ??= new BlastFx(this)).Burst(_targetAt.G(), _targetVel.G() * 0.3f, 2f);
                    GD.Print($"[vapourclip] hit after {m.Age:0.0} s");
                    break;
                }
                MissileLaunch.Show(view, m, m.Position.G(), m.Age, _shooter, _model, _cam.Position, _smoke, dt);
            }
            _smoke.Age(dt);
        }
    }
}
