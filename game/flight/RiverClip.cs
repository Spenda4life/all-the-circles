using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;
using GVec3 = Godot.Vector3;
using GVec2 = Godot.Vector2;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Films the river gorge frame by frame:
    /// <c>godot --path . --fixed-fps 30 --resolution 960x540 -- --riverclip=DIR --view=chase --from=0.2 --for=12</c>.
    /// The jet really flies down the river. From: where it starts, as a share of the river (the gorge is about 0.35 to 0.75).
    /// Views: chase (the player's own camera) and over (the camera alone, high above the river and looking down along it).
    /// <c>--speed=200</c> (m/s), <c>--jet=1</c> the radius jet, <c>--height=100</c> (m over the water).
    /// </summary>
    public partial class RiverClip : Node3D, IPilot
    {
        private const float WarmUp = 2.5f; // s: the jet settles and the shaders load before the first picture

        private readonly ChaseCamera _chase = new ChaseCamera();
        private readonly Node3D _jet = new Node3D();
        private FlightWorld _world;
        private Camera3D _cam;
        private JetModel _model;
        private World _sim;
        private Aircraft _me;
        private string _dir = "/tmp/river", _view = "chase";
        private float _speed = 200f, _height = 100f, _for = 12f, _time, _acc;
        private int _along, _frame;

        public override void _Ready()
        {
            JetStyle.ReadArgs();
            int type = 0;
            float from = 0.35f;
            foreach (string a in OS.GetCmdlineUserArgs())
            {
                if (a.StartsWith("--riverclip=")) _dir = a.Substring(12);
                if (a.StartsWith("--view=")) _view = a.Substring(7);
                if (a.StartsWith("--jet=")) type = int.Parse(a.Substring(6));
                if (a.StartsWith("--from=")) from = a.Substring(7).ToFloat();
                if (a.StartsWith("--for=")) _for = a.Substring(6).ToFloat();
                if (a.StartsWith("--speed=")) _speed = a.Substring(8).ToFloat();
                if (a.StartsWith("--height=")) _height = a.Substring(9).ToFloat();
            }
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            _world = new FlightWorld { Terrain = Terrain.Shared };
            AddChild(_world);
            _sim = new World(1, Terrain.Shared) { TimeLimit = float.PositiveInfinity };
            _along = (int)(from * (Terrain.Shared.River.Count - 1));
            Vector3 start = Point(_along), way = SimMath.Flat(Point(_along + 2) - start);
            _me = _sim.Spawn(type == 0 ? AircraftType.RateJet : AircraftType.RadiusJet, 0, start, Vector3.Normalize(way), _speed, this);
            // Somebody on the other side, far off: a match with one team is over, and stands still.
            _sim.Spawn(AircraftType.RateJet, 1, new Vector3(0f, 9000f, 45000f), SimMath.Forward, 200f, null).Frozen = true;
            _model = new JetModel { Tint = Visuals.TeamColor(type), Look = _me.Def.Look };
            AddChild(_jet);
            _jet.AddChild(_model);
            _jet.Visible = _view == "chase";
            _world.CloudsVisible = _view == "chase"; // the camera above would fly through them
            _cam = new Camera3D { Near = 0.2f, Far = 100000f, Current = true };
            AddChild(_cam);
            _chase.Reset(_me.Body.Rotation.G());
            DirAccess.MakeDirRecursiveAbsolute(_dir);
        }

        /// <summary>The place to fly at this point of the river.</summary>
        private Vector3 Point(int k)
        {
            var p = Terrain.Shared.River[System.Math.Min(k, Terrain.Shared.River.Count - 1)];
            return new Vector3(p.Position.X, p.Level + _height, p.Position.Y);
        }

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            while (_along < Terrain.Shared.River.Count - 1 && SimMath.Flat(me.Position - Point(_along + 1)).Length() < SimMath.Flat(me.Position - Point(_along)).Length()) _along++;
            Autopilot.Steer(me, Point(_along + (int)(me.Speed * 1.3f / 50f)) - me.Position, ref input);
            Autopilot.HoldSpeed(me, _speed, ref input, true);
        }

        public override void _Process(double delta)
        {
            RenderingServer.RenderLoopEnabled = _world.Painted && _time > WarmUp - 0.3f; // drawing is slow without a graphics card
            if (!_world.Painted) { _world.Follow(_cam, GVec3.Zero); return; }
            float dt = Mathf.Min((float)delta, 0.1f);
            _time += dt;
            for (_acc += dt; _acc >= SimConfig.Dt - 1e-5f; _acc -= SimConfig.Dt) _sim.Tick(SimConfig.Dt);
            _jet.Position = _me.Position.G();
            _jet.Quaternion = _me.Body.Rotation.G();
            _model.Show(_me.Body, dt, _me.Body.Burner);
            if (_view == "chase")
                _chase.Update(_cam, _jet.Position, _jet.Quaternion, _me.Body, GVec2.Zero, dt, false, (x, z) => Terrain.Shared.Surface(x, -z));
            else
            {
                // Smoothed over the bends: the middle of a long stretch of the river, seen from behind and above.
                GVec3 at = Middle(_me.Position, -20), to = Middle(_me.Position, 50);
                _cam.Fov = 60f;
                _cam.Position = at + GVec3.Up * 1100f;
                _cam.LookAt(to, GVec3.Up);
            }
            _world.Follow(_cam, _me.Body.Velocity.G());
            if (_time > WarmUp) GetViewport().GetTexture().GetImage().SaveJpg($"{_dir}/{_frame++:0000}.jpg", 0.95f);
            if (_me.Alive && _time < WarmUp + _for) return;
            GD.Print($"[riverclip] {_view}: {_frame} frames, {(_me.Alive ? "still flying" : "crashed")} at {_along / (float)Terrain.Shared.River.Count:0.00}");
            GetTree().Quit();
        }

        private GVec3 Middle(Vector3 jet, int ahead)
        {
            const int each = 40;
            var sum = Vector3.Zero;
            // The jet's own place between two points keeps it moving smoothly.
            float past = Vector3.Dot(SimMath.Flat(jet - Point(_along)), SimMath.Flat(Point(_along + 1) - Point(_along))) / 2500f;
            for (int k = -each; k < each; k++)
            {
                int i = System.Math.Max(_along + ahead + k, 0);
                sum += Vector3.Lerp(Point(i), Point(i + 1), past);
            }
            return (sum / (2 * each)).G();
        }
    }
}
