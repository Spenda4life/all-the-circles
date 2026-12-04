using AllTheCircles.Sim;
using System.Collections.Generic;
using AllTheCircles.Sim.Flight;
using Godot;
using SVec3 = System.Numerics.Vector3;
using SQuat = System.Numerics.Quaternion;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Flight slice: one jet on the real flight model, the new controls and a chase camera. No weapons, no enemies.
    /// Physics runs at a fixed 240 Hz; drawing interpolates between the last two steps at whatever rate the screen runs.
    /// </summary>
    public partial class FlightLab : Node3D
    {
        public readonly FlightBody Body = new FlightBody { Frame = FlightDefaults.Frame, Fbw = FlightDefaults.Fbw };
        public Camera3D Cam;
        public bool Paused { get; private set; }
        public bool ShowHelp = true, ShowData;
        public bool DevOpen => _dev.Open;
        public string Message;
        public double MessageUntil;

        private static bool _invertPitch; // false: pull back to climb, as in flight sims
        /// <summary>Built once per run; it takes a second or two.</summary>
        public static Terrain Terrain;
        private Node3D _view;
        private JetModel _jet;
        private FlightWorld _world;
        private FlightHud _hud;
        private DevMenu _dev;
        private float _accumulator, _alpha;
        private SVec3 _prevPos;
        private SQuat _prevRot;

        // Camera
        private Quaternion _camRot = Quaternion.Identity;
        private Vector2 _look, _mouseLook;
        private float _fov = 62f, _shakeTime;
        private double _mouseIdle;
        private readonly FastNoiseLite _noise = new FastNoiseLite { Frequency = 1f };

        // Buttons
        private readonly System.Collections.Generic.HashSet<int> _wasDown = new System.Collections.Generic.HashSet<int>();

        public override void _Ready()
        {
            Engine.MaxFps = 0; // as fast as vsync allows: smoothness matters more here than a frame cap
            DevMenu.Load();
            Terrain ??= new Terrain();
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            _world = new FlightWorld { Terrain = Terrain };
            AddChild(_world);
            Cam = new Camera3D { Near = 0.3f, Far = 100000f, Fov = _fov, Current = true };
            AddChild(Cam);

            _view = new Node3D { Name = "Jet" };
            AddChild(_view);
            _jet = new JetModel();
            _view.AddChild(_jet);

            var layer = new CanvasLayer();
            AddChild(layer);
            _hud = new FlightHud { Lab = this };
            layer.AddChild(_hud);
            _dev = new DevMenu { Visible = false, OnClose = CloseDev };
            layer.AddChild(_dev);

            // `godot --path . -- --flight --devmenu` opens on the sliders (for quick checks).
            ResetFlight();
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--devmenu") >= 0) OpenDev();
            foreach (string a in OS.GetCmdlineUserArgs())
                if (a.StartsWith("--shot=")) { _shotDir = a.Substring(7); ShowHelp = false; }
                else if (a.StartsWith("--hide=")) foreach (string n in a.Substring(7).Split(',')) _world.GetNodeOrNull<Node3D>(n)?.Hide();
        }

        public override void _Input(InputEvent e)
        {
            InputReader.Feed(e);
            if (e is InputEventMouseMotion m && Input.MouseMode == Input.MouseModeEnum.Captured)
            {
                _mouseLook += m.ScreenRelative * 0.2f;
                _mouseIdle = 0;
            }
        }

        private void ResetFlight() => Place(new SVec3(0, 3700, 0), SimMath.Forward, 210f, 0f);

        /// <summary>Puts the jet somewhere, trimmed for level flight, with the camera settled behind it.</summary>
        private void Place(SVec3 pos, SVec3 forward, float speed, float bankDegrees)
        {
            Body.Reset(pos, forward, speed);
            if (bankDegrees != 0f)
                Body.Rotation = SimMath.RotateLocal(Body.Rotation, SQuat.CreateFromAxisAngle(SimMath.Forward, -bankDegrees * SimMath.Deg2Rad));
            _prevPos = Body.Position;
            _prevRot = Body.Rotation;
            _accumulator = 0f;
            _alpha = 1f;
            _look = _mouseLook = Vector2.Zero;
            _camRot = Body.Rotation.G();
            _jet?.ClearTrails();
            SetPaused(false);
        }

        private void SetPaused(bool p)
        {
            Paused = p;
            if (_shotDir == null) Input.MouseMode = p ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        }

        private void OpenDev() { SetPaused(true); _dev.Open = true; }
        private void CloseDev() { _dev.Open = false; _dev.Save(); SetPaused(false); }

        private void Quit()
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
            GetTree().ChangeSceneToFile("res://game/Main.tscn");
        }

        // ------------------------------------------------------------------ input

        private int _pad = -1;

        private bool Edge(int id, bool down)
        {
            bool was = _wasDown.Contains(id);
            if (down) _wasDown.Add(id); else _wasDown.Remove(id);
            return down && !was;
        }

        private bool Pad(JoyButton b) => _pad >= 0 && Input.IsJoyButtonPressed(_pad, b);
        private float Axis(JoyAxis a) => _pad >= 0 ? Input.GetJoyAxis(_pad, a) : 0f;
        private static bool Key(Key k) => Input.IsPhysicalKeyPressed(k);
        private static float Pair(Key plus, Key minus) => (Key(plus) ? 1f : 0f) - (Key(minus) ? 1f : 0f);

        /// <summary>Round dead zone, rescaled so movement starts from zero at its edge.</summary>
        private static Vector2 DeadZone(Vector2 s, float zone)
        {
            float len = s.Length();
            return len <= zone ? Vector2.Zero : s / len * Mathf.Min(1f, (len - zone) / (0.97f - zone));
        }

        private static float Trigger(float v) => Mathf.Clamp((v - 0.06f) / 0.9f, 0f, 1f);

        private void ReadButtons()
        {
            _pad = -1;
            if (GetWindow().HasFocus())
                foreach (int id in Input.GetConnectedJoypads())
                {
                    _pad = id;
                    if (Axis(JoyAxis.LeftX) != 0f || Axis(JoyAxis.LeftY) != 0f) break; // prefer a live one
                }

            if (Edge(1, Key(Godot.Key.F1) || Pad(JoyButton.LeftStick))) { if (_dev.Open) CloseDev(); else OpenDev(); }
            bool esc = Edge(2, Key(Godot.Key.Escape) || Pad(JoyButton.Start));
            if (esc) { if (_dev.Open) CloseDev(); else SetPaused(!Paused); }
            bool quit = Edge(3, Key(Godot.Key.Enter) || Pad(JoyButton.B));
            if (quit && Paused && !_dev.Open) { Quit(); return; }
            if (Edge(4, Key(Godot.Key.R) || Pad(JoyButton.Back))) ResetFlight();
            if (Edge(5, Key(Godot.Key.H) || Pad(JoyButton.DpadUp))) ShowHelp = !ShowHelp;
            if (Edge(6, Key(Godot.Key.F3) || Pad(JoyButton.DpadDown))) ShowData = !ShowData;
            if (Edge(7, Key(Godot.Key.I) || Pad(JoyButton.DpadRight)))
            {
                _invertPitch = !_invertPitch;
                Say(_invertPitch ? "Pitch inverted: stick forward climbs" : "Pitch normal: stick back climbs");
            }
            if (Edge(8, Key(Godot.Key.V))) // quick look centre
                _mouseLook = Vector2.Zero;
        }

        public void Say(string s) { Message = s; MessageUntil = Time.GetTicksMsec() / 1000.0 + 2.5; }

        private PilotInput ReadPilot()
        {
            Vector2 stick = DeadZone(new Vector2(Axis(JoyAxis.LeftX), Axis(JoyAxis.LeftY)), 0.08f);
            float pitch = stick.Y + Pair(Godot.Key.S, Godot.Key.W) + Pair(Godot.Key.Down, Godot.Key.Up);
            float roll = stick.X + Pair(Godot.Key.D, Godot.Key.A) + Pair(Godot.Key.Right, Godot.Key.Left);
            float yaw = Pair(Godot.Key.E, Godot.Key.Q)
                + (Pad(JoyButton.RightShoulder) ? 1f : 0f) - (Pad(JoyButton.LeftShoulder) ? 1f : 0f);
            return new PilotInput
            {
                Pitch = Mathf.Clamp(_invertPitch ? -pitch : pitch, -1f, 1f),
                Roll = Mathf.Clamp(roll, -1f, 1f),
                Yaw = Mathf.Clamp(yaw, -1f, 1f),
                Throttle = Mathf.Max(Trigger(Axis(JoyAxis.TriggerRight)), Key(Godot.Key.Shift) ? 1f : 0f),
                Brake = Mathf.Max(Trigger(Axis(JoyAxis.TriggerLeft)), Key(Godot.Key.Ctrl) ? 1f : 0f),
            };
        }

        // ------------------------------------------------------------------ screenshots

        // `godot --path . -- --flight --shot=C:/somewhere` flies a few set pieces, saves a picture of each, and quits.
        private string _shotDir;
        private int _shot = -1;
        private double _shotClock, _shotTime;
        private int _shotFrames;
        private PilotInput? _scriptInput;
        private Vector2 _scriptLook;

        private List<(string name, float settle, System.Action setup)> Shots()
        {
            // A mountain to fly past: the highest sample in a coarse search near the start.
            int bi = 0, bj = 0;
            for (int j = 0; j < 400; j += 4)
            for (int i = 0; i < 400; i += 4)
                if (Terrain.Sample(i, j) > Terrain.Sample(bi, bj)) { bi = i; bj = j; }
            var peak = new SVec3(bi * Terrain.Cell, Terrain.Sample(bi, bj), bj * Terrain.Cell);
            var sun = FlightWorld.SunDirection;
            var toSun = SVec3.Normalize(new SVec3(sun.X, 0f, -sun.Z));
            return new List<(string, float, System.Action)>
            {
                ("cruise", 1.5f, () => { Place(new SVec3(0, 3700, 0), SimMath.Forward, 210f, 0f); _scriptInput = new PilotInput(); }),
                ("mountain", 1.5f, () => { Place(peak + new SVec3(-1200, 250, -3200), SimMath.Forward, 230f, 20f); _scriptInput = new PilotInput { Throttle = 0.5f }; }),
                ("pull", 1.3f, () => { Place(new SVec3(4000, 2700, 4000), SimMath.Forward, 240f, 75f); _scriptInput = new PilotInput { Pitch = 1f, Throttle = 1f }; }),
                ("sun", 1.5f, () => { Place(new SVec3(0, 3000, 9000), toSun, 210f, 0f); _scriptInput = new PilotInput(); _scriptLook = new Vector2(0f, -12f); }),
                ("mach", 1.2f, () => { Place(new SVec3(0, 6000, 0), SimMath.Forward, 313f, 0f); _scriptInput = new PilotInput { Throttle = 1f }; _scriptLook = Vector2.Zero; }),
                ("side", 1.5f, () => { Place(peak + new SVec3(2500, 900, -5000), SimMath.Forward, 260f, 0f); _scriptInput = new PilotInput { Throttle = 1f }; _scriptLook = new Vector2(110f, -8f); }),
            };
        }

        private List<(string name, float settle, System.Action setup)> _shots;

        private void RunShots(float dt)
        {
            _shots ??= Shots();
            _shotClock += dt;
            if (_shot < 0) { if (_shotClock < 3.0) return; _shot = 0; _shotClock = 0; _shots[0].setup(); return; }
            if (_shotClock > 0.4) { _shotFrames++; _shotTime += dt; }
            if (_shotClock < _shots[_shot].settle + 1.0) return;
            DirAccess.MakeDirRecursiveAbsolute(_shotDir);
            if (!_shotDir.EndsWith("-")) GetViewport().GetTexture().GetImage().SavePng($"{_shotDir}/{_shot}-{_shots[_shot].name}.png");
            GD.Print($"shot {_shots[_shot].name}: {_shotFrames / _shotTime:0} fps");
            _shotFrames = 0; _shotTime = 0;
            _shot++;
            _shotClock = 0;
            if (_shot >= _shots.Count) { GetTree().Quit(); return; }
            _shots[_shot].setup();
        }

        // ------------------------------------------------------------------ frame

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            InputReader.Poll(PadMode.Menu, GetWindow().HasFocus()); // only the dev menu's mouse uses this here
            ReadButtons();
            if (!IsInsideTree() || GetTree() == null) return;
            _dev.Tick();

            if (_shotDir != null) RunShots(dt);
            if (!Paused)
            {
                Body.Input = _scriptInput ?? ReadPilot();
                _accumulator += dt;
                while (_accumulator >= FlightBody.StepTime)
                {
                    _accumulator -= FlightBody.StepTime;
                    _prevPos = Body.Position;
                    _prevRot = Body.Rotation;
                    Body.Step();
                }
                _alpha = _accumulator / FlightBody.StepTime;
                if (Body.Position.Y < Terrain.Surface(Body.Position.X, Body.Position.Z) + 2f) { ResetFlight(); Say("You hit the ground"); }
            }

            _view.Position = _prevPos.G().Lerp(Body.Position.G(), _alpha);
            _view.Quaternion = _prevRot.G().Slerp(Body.Rotation.G(), _alpha).Normalized();
            _jet.Show(Body, dt, Paused);
            MoveCamera(dt);
            _world.Follow(Cam, Body.Velocity.G());
            _hud.Visible = !_dev.Open;
            _hud.QueueRedraw();
        }

        /// <summary>
        /// Chase camera. Eases after the jet, leads a little along the flight path so you see where you are going, and
        /// swings round it with the right stick (or mouse), easing back when released.
        /// </summary>
        private void MoveCamera(float dt)
        {
            Vector3 pos = _view.Position;
            Quaternion jet = _view.Quaternion;

            // Aim between the nose and the flight path, with the jet's own roll.
            Vector3 vel = Body.Velocity.G();
            Vector3 nose = jet * Vector3.Forward;
            Vector3 path = vel.LengthSquared() > 25f ? vel.Normalized() : nose;
            Vector3 ahead = nose.Dot(path) > 0f ? (nose + path).Normalized() : nose;
            Vector3 axis = nose.Cross(ahead);
            Quaternion want = axis.LengthSquared() > 1e-10f ? new Quaternion(axis.Normalized(), nose.AngleTo(ahead)) * jet : jet;
            _camRot = _camRot.Slerp(want.Normalized(), 1f - Mathf.Exp(-CameraTuning.Follow * dt)).Normalized();

            // Look: the stick's position is the view direction. The mouse accumulates, then drifts home.
            Vector2 right = DeadZone(new Vector2(Axis(JoyAxis.RightX), Axis(JoyAxis.RightY)), 0.1f);
            Vector2 lookWant = new Vector2(right.X * 160f, right.Y * 75f) + _scriptLook;
            if (!Paused)
            {
                _mouseIdle += dt;
                _mouseLook = new Vector2(Mathf.Clamp(_mouseLook.X, -170f, 170f), Mathf.Clamp(_mouseLook.Y, -75f, 75f));
                if (_mouseIdle > 0.8) _mouseLook *= Mathf.Exp(-3f * dt);
                lookWant += _mouseLook;
            }
            _look = _look.Lerp(lookWant, 1f - Mathf.Exp(-CameraTuning.Look * dt));
            var look = new Quaternion(Vector3.Up, Mathf.DegToRad(-_look.X)) * new Quaternion(Vector3.Right, Mathf.DegToRad(-_look.Y));

            Quaternion rot = (_camRot * look).Normalized();
            float speed = Body.Speed;
            float back = CameraTuning.Distance + Mathf.Clamp((speed - 150f) * 0.008f, -1f, 3f);
            Vector3 offset = rot * new Vector3(0f, CameraTuning.Distance * 0.2f, back);

            // Buffet: a light, smooth shake as the wing nears its limit, plus a rumble on the burner.
            _shakeTime += dt * 22f;
            float shake = Body.Buffet * 0.15f + (Body.Burner ? 0.02f : 0f);
            if (Paused) shake = 0f;
            offset += rot * new Vector3(_noise.GetNoise2D(_shakeTime, 0f), _noise.GetNoise2D(0f, _shakeTime), 0f) * shake;

            Vector3 cam = pos + offset;
            float floor = Terrain.Surface(cam.X, -cam.Z) + 3f;
            if (cam.Y < floor) cam.Y = floor;
            Cam.Position = cam;
            Cam.Quaternion = rot;
            float fov = 60f + Mathf.Clamp((speed - 120f) * 0.045f, -2f, 16f) + (Body.Burner ? 3f : 0f);
            _fov = Mathf.Lerp(_fov, fov, 1f - Mathf.Exp(-2.5f * dt));
            Cam.Fov = _fov;
        }
    }

    /// <summary>Camera feel, adjustable in the dev menu.</summary>
    public static class CameraTuning
    {
        public static float Follow = 7f;     // 1/s: how tightly the view follows the jet's turns
        public static float Look = 9f;       // 1/s
        public static float Distance = 24f;  // m
    }
}
