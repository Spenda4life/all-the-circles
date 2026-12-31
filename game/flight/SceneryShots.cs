using System.Globalization;
using System.IO;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Pictures of the scenery alone, for judging the ground, the water and the haze:
    /// <c>godot --path . --resolution 1920x1080 -- --scenery=DIR --views=FILE</c>. Each line of the file is a view: a name,
    /// metres east, north and up, the way it looks (compass degrees), up or down (degrees), and the zoom (degrees). An "agl" at the
    /// end counts the height from the ground, a "jets" puts four jets ahead of the camera.
    /// </summary>
    public partial class SceneryShots : Node3D
    {
        private const int Settle = 4; // frames for a view to come to rest

        private FlightWorld _world;
        private Camera3D _cam;
        private Node3D _jets;
        private readonly JetModel[] _models = new JetModel[4];
        private readonly FlightBody[] _bodies = new FlightBody[4];
        private string _dir = "/tmp/scenery", _views = "";
        private string[] _lines;
        private int _at, _frame;

        public override void _Ready()
        {
            JetStyle.ReadArgs();
            foreach (string a in OS.GetCmdlineUserArgs())
            {
                if (a.StartsWith("--scenery=")) _dir = a.Substring(10);
                if (a.StartsWith("--views=")) _views = a.Substring(8);
            }
            _lines = System.Array.FindAll(File.ReadAllLines(_views), l => l.Trim().Length > 0 && !l.StartsWith("#"));
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            _world = new FlightWorld { Terrain = Terrain.Shared };
            AddChild(_world);
            _cam = new Camera3D { Near = 0.3f, Far = 100000f, Current = true };
            AddChild(_cam);
            _jets = new Node3D();
            AddChild(_jets);
            for (int i = 0; i < 4; i++)
            {
                var jet = new JetModel { Tint = Visuals.TeamColor(i % 2), Look = (i < 2 ? AircraftDefs.RateJet : AircraftDefs.RadiusJet).Look };
                _jets.AddChild(jet);
                _models[i] = jet;
                _bodies[i] = new Aircraft(0, 0, i < 2 ? AircraftDefs.RateJet : AircraftDefs.RadiusJet).Body;
                _bodies[i].Reset(new System.Numerics.Vector3(0f, 1500f, 0f), SimMath.Forward, 220f);
                jet.Position = new Vector3(new[] { -14f, 30f, -120f, 260f }[i], new[] { -7f, 6f, 25f, -60f }[i], new[] { -42f, -110f, -420f, -900f }[i]);
                jet.Rotation = new Vector3(0.1f, 0.5f * i, 0.4f - 0.5f * i);
            }
            DirAccess.MakeDirRecursiveAbsolute(_dir);
        }

        public override void _Process(double delta)
        {
            var v = _lines[_at].Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            float N(int i) => float.Parse(v[i], CultureInfo.InvariantCulture);
            if (_frame == 0)
            {
                float up = N(3) + (System.Array.IndexOf(v, "agl") > 0 ? _world.Terrain.Surface(N(1), N(2)) : 0f);
                _cam.Position = new Vector3(N(1), up, -N(2));
                _cam.Rotation = new Vector3(Mathf.DegToRad(N(5)), -Mathf.DegToRad(N(4)), 0f);
                _cam.Fov = N(6);
                _jets.Visible = System.Array.IndexOf(v, "jets") > 0;
                _jets.Transform = _cam.Transform;
            }
            for (int i = 0; i < 4; i++) _models[i].Show(_bodies[i], (float)delta, false); // paint and lights
            _world.Follow(_cam, Vector3.Zero);
            if (!_world.Painted || _frame++ < Settle) return;
            GetViewport().GetTexture().GetImage().SaveJpg($"{_dir}/{v[0]}.jpg", 0.93f);
            GD.Print($"[scenery] {v[0]}");
            _frame = 0;
            if (++_at >= _lines.Length) { GetTree().Quit(); SetProcess(false); }
        }
    }
}
