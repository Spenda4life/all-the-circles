using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Jet showcase for checking looks: both jets flying through the real world with set camera angles, one picture each.
    /// <c>godot --path . -- --jetshow --shot=/tmp/shots</c> (add <c>--ortho</c> for plan/side/front views, <c>--only=radius</c> for some of the shots,
    /// <c>--jetstyle=classic</c>). Jet 0 is the rate jet, jet 1 the radius jet. The jets and camera move together at flying
    /// speed so trails, vapour and the ground behave as in a match; the flight model runs for the surfaces, power and g.
    /// </summary>
    public partial class JetShow : Node3D
    {
        private FlightWorld _world;
        private Camera3D _cam;
        private Node3D _rig;
        private readonly JetModel[] _jets = new JetModel[2];
        private readonly FlightBody[] _bodies = { new FlightBody { Frame = AircraftDefs.RateJet.Frame, Fbw = AircraftDefs.RateJet.Fbw }, new FlightBody { Frame = AircraftDefs.RadiusJet.Frame, Fbw = AircraftDefs.RadiusJet.Fbw } };
        private readonly PilotInput[] _input = new PilotInput[2];
        private string _dir = "/tmp/shots";
        private int _shot = -1;
        private double _clock;
        private float _acc;
        private Vector3 _camLocal, _camTarget;
        private int _camJet;
        private const float Speed = 210f;

        private sealed class Shot
        {
            public string Name;
            public float Alt;
            public bool ShowA = true, ShowB = true;
            public Vector3 PosA = Vector3.Zero, RotA, PosB = new Vector3(-16f, -3f, 12f), RotB;
            public PilotInput InA, InB;
            public int CamJet;
            public Vector3 Cam, Target;
            public float Fov = 40f;
            public float Ortho; // > 0: orthographic, this many metres tall
        }

        private List<Shot> _shots;

        public override void _Ready()
        {
            JetStyle.ReadArgs();
            foreach (string a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--shot=")) _dir = a.Substring(7);
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            _world = new FlightWorld { Terrain = Terrain.Shared };
            AddChild(_world);
            _rig = new Node3D();
            AddChild(_rig);
            for (int i = 0; i < 2; i++)
            {
                _jets[i] = new JetModel { Tint = Visuals.TeamColor(i), Look = i == 0 ? AircraftDefs.RateJet.Look : AircraftDefs.RadiusJet.Look };
                _rig.AddChild(_jets[i]);
            }
            _cam = new Camera3D { Near = 0.2f, Far = 100000f, Current = true };
            AddChild(_cam);

            var cruise = new PilotInput { Throttle = 0.2f };
            var burner = new PilotInput { Throttle = 1f };
            _shots = new List<Shot>
            {
                new Shot { Name = "hero", Alt = 3900f, ShowB = false, RotA = new Vector3(4f, 0f, -22f), InA = cruise, CamJet = 0, Cam = new Vector3(-9.5f, 2.2f, -9.5f), Target = new Vector3(0f, 0f, 0.6f), Fov = 42f },
                new Shot { Name = "pair", Alt = 3600f, RotA = new Vector3(0f, 0f, 12f), RotB = new Vector3(0f, 0f, 12f), InA = burner, InB = burner, CamJet = 0, Cam = new Vector3(10f, 6f, 36f), Target = new Vector3(-8f, -1.5f, 4f), Fov = 38f },
                new Shot { Name = "pull", Alt = 1500f, ShowA = false, PosB = Vector3.Zero, RotB = new Vector3(6f, 0f, 70f), InB = new PilotInput { Pitch = 1f, Throttle = 1f }, CamJet = 1, Cam = new Vector3(9f, 9f, 15f), Target = new Vector3(0f, 0f, 1f), Fov = 46f },
                new Shot { Name = "chase", Alt = 3700f, ShowB = false, RotA = new Vector3(0f, 0f, -8f), InA = burner, CamJet = 0, Cam = new Vector3(0f, 3.2f, 21f), Target = new Vector3(0f, 1.2f, -25f), Fov = 62f },
                new Shot { Name = "close", Alt = 3900f, ShowB = false, RotA = new Vector3(3f, 0f, -10f), InA = cruise, CamJet = 0, Cam = new Vector3(-3.6f, 1.5f, -8.2f), Target = new Vector3(0f, 0.45f, -4f), Fov = 36f },
                new Shot { Name = "merge", Alt = 3500f, ShowA = false, PosB = Vector3.Zero, RotB = new Vector3(2f, 0f, -35f), InB = cruise, CamJet = 1, Cam = new Vector3(5f, 1.5f, -34f), Target = new Vector3(0f, 0f, 0f), Fov = 22f },
            };
            // `--ortho`: plan, side and front views of each jet, for checking shapes against references.
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--ortho") >= 0)
            {
                _shots.Clear();
                for (int j = 0; j < 2; j++)
                {
                    string n = j == 0 ? "rate" : "radius";
                    _shots.Add(new Shot { Name = n + "-top", Alt = 3900f, ShowA = j == 0, ShowB = j == 1, PosB = Vector3.Zero, InA = cruise, InB = cruise, CamJet = j, Cam = new Vector3(0f, 40f, 0.01f), Target = Vector3.Zero, Ortho = 20f });
                    _shots.Add(new Shot { Name = n + "-side", Alt = 3900f, ShowA = j == 0, ShowB = j == 1, PosB = Vector3.Zero, InA = cruise, InB = cruise, CamJet = j, Cam = new Vector3(-40f, 0f, 0f), Target = Vector3.Zero, Ortho = 12f });
                    _shots.Add(new Shot { Name = n + "-front", Alt = 3900f, ShowA = j == 0, ShowB = j == 1, PosB = Vector3.Zero, InA = cruise, InB = cruise, CamJet = j, Cam = new Vector3(0f, 0f, -40f), Target = Vector3.Zero, Ortho = 9f });
                    _shots.Add(new Shot { Name = n + "-canopy", Alt = 3900f, ShowA = j == 0, ShowB = j == 1, PosB = Vector3.Zero, InA = cruise, InB = cruise, CamJet = j, Cam = new Vector3(-3.4f, 1.9f, -6.6f), Target = new Vector3(0f, 0.6f, -3.6f), Fov = 40f });
                    _shots.Add(new Shot { Name = n + "-model", Alt = 3900f, ShowA = j == 0, ShowB = j == 1, PosB = Vector3.Zero, InA = cruise, InB = cruise, CamJet = j, Cam = new Vector3(-14f, 15f, 14f), Target = new Vector3(0f, 0f, 0.5f), Fov = 40f });
                }
                // The angle of the owner's Super Hornet reference picture (2026-12-23): from above and behind, for laying one over the other.
                _shots.Add(new Shot { Name = "radius-outline", Alt = 3900f, ShowA = false, PosB = Vector3.Zero, InA = cruise, InB = cruise, CamJet = 1, Cam = new Vector3(0f, 21.5f, 12.2f), Target = Vector3.Zero, Fov = 43.9f });
            }
            // `--only=radius`: just the shots whose name contains it.
            foreach (string a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--only=")) _shots.RemoveAll(s => !s.Name.Contains(a.Substring(7)));
        }

        private void Begin(Shot s)
        {
            _rig.Position = new Vector3(0f, s.Alt, 0f);
            _jets[0].Position = s.PosA; _jets[0].RotationDegrees = s.RotA; _jets[0].Visible = s.ShowA;
            _jets[1].Position = s.PosB; _jets[1].RotationDegrees = s.RotB; _jets[1].Visible = s.ShowB;
            _input[0] = s.InA; _input[1] = s.InB;
            for (int i = 0; i < 2; i++)
            {
                _bodies[i].Reset(new SVec3(0f, s.Alt, 0f), SimMath.Forward, Speed);
                _jets[i].ClearTrails();
            }
            _camJet = s.CamJet; _camLocal = s.Cam; _camTarget = s.Target;
            _cam.Fov = s.Fov;
            _cam.Projection = s.Ortho > 0f ? Camera3D.ProjectionType.Orthogonal : Camera3D.ProjectionType.Perspective;
            _cam.Size = s.Ortho > 0f ? s.Ortho : 1f;
            _clock = 0;
        }

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            if (_shot < 0)
            {
                _clock += dt;
                if (_clock < 2.0) return;
                _shot = 0;
                Begin(_shots[0]);
            }

            // Fly: the rig moves at flying speed along -Z (world), the flight model gives surfaces, power and g.
            _rig.Position += Vector3.Forward * Speed * dt;
            _acc += dt;
            while (_acc >= FlightBody.StepTime)
            {
                _acc -= FlightBody.StepTime;
                for (int i = 0; i < 2; i++) { _bodies[i].Input = _input[i]; _bodies[i].Step(); }
            }
            var focus = _jets[_camJet].GlobalTransform;
            _cam.GlobalPosition = focus * _camLocal;
            _cam.LookAt(focus * _camTarget, Vector3.Up);
            for (int i = 0; i < 2; i++) _jets[i].Show(_bodies[i], dt, false);
            _world.Follow(_cam, Vector3.Forward * Speed);

            _clock += dt;
            if (_clock < 2.5) return;
            DirAccess.MakeDirRecursiveAbsolute(_dir);
            GetViewport().GetTexture().GetImage().SavePng($"{_dir}/{JetStyle.Name}-{_shot}-{_shots[_shot].Name}.png");
            GD.Print($"[jetshow] {JetStyle.Name} {_shots[_shot].Name}");
            _shot++;
            if (_shot >= _shots.Count) { GetTree().Quit(); return; }
            Begin(_shots[_shot]);
        }
    }
}
