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
        public readonly FlightBody Body = new FlightBody { Frame = AircraftDefs.RateJet.Frame, Fbw = AircraftDefs.RateJet.Fbw };
        private AircraftDef _flying = AircraftDefs.RateJet;
        private AircraftDef Other => _flying == AircraftDefs.RateJet ? AircraftDefs.RadiusJet : AircraftDefs.RateJet;
        public Camera3D Cam;
        public bool Paused { get; private set; }
        public bool ShowHelp = true, ShowData;
        public string Message;
        public double MessageUntil;

        public static Terrain Terrain => Terrain.Shared;
        private Node3D _view;
        private JetModel _jet;
        private FlightWorld _world;
        private FlightHud _hud;
        private DevMenu _dev;
        private MasterMenu _menu;
        private float _accumulator, _alpha;
        private SVec3 _prevPos;
        private SQuat _prevRot;

        private readonly ChaseCamera _chase = new ChaseCamera();
        private readonly FlightControls _controls = new FlightControls();

        // Buttons
        private readonly System.Collections.Generic.HashSet<int> _wasDown = new System.Collections.Generic.HashSet<int>();

        public override void _Ready()
        {
            Engine.MaxFps = 0; // as fast as vsync allows: smoothness matters more here than a frame cap
            DevMenu.Load();
            PlayerSettings.Load();
            JetStyle.ReadArgs();
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            _world = new FlightWorld { Terrain = Terrain };
            AddChild(_world);
            Cam = new Camera3D { Near = 0.3f, Far = 100000f, Fov = 62f, Current = true };
            AddChild(Cam);

            _view = new Node3D { Name = "Jet" };
            AddChild(_view);
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--radius") >= 0) Fly(AircraftDefs.RadiusJet); else Fly(_flying);

            var layer = new CanvasLayer();
            AddChild(layer);
            _hud = new FlightHud { Lab = this, Body = Body, Cam = Cam };
            layer.AddChild(_hud);
            _menu = new MasterMenu { Visible = false, Content = MenuContent, Situation = () => $"{BuildInfo.Label}, flight test, {Engine.GetFramesPerSecond():0} fps" };
            layer.AddChild(_menu);
            _dev = new DevMenu { Visible = false, OnClose = CloseDev };
            layer.AddChild(_dev);

            // `godot --path . -- --flight --devmenu` opens on the sliders (for quick checks).
            ResetFlight();
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--devmenu") >= 0) OpenDev();
            foreach (string a in OS.GetCmdlineUserArgs())
                if (a.StartsWith("--shot=")) { _shotDir = a.Substring(7); ShowHelp = false; }
                else if (a == "--stallchase") _clipChase = true;
                else if (a == "--stallclip") { _clip = 0.0; ShowHelp = false; }
                else if (a.StartsWith("--hide=")) foreach (string n in a.Substring(7).Split(',')) _world.GetNodeOrNull<Node3D>(n)?.Hide();
        }

        public override void _Input(InputEvent e)
        {
            InputReader.Feed(e);
            if (e is InputEventMouseMotion m && Input.MouseMode == Input.MouseModeEnum.Captured && Keybinds.MouseLook) _chase.AddMouse(m.ScreenRelative);
        }

        /// <summary>Changes to this jet, with its own numbers and looks.</summary>
        private void Fly(AircraftDef def)
        {
            _flying = def;
            Body.Frame = def.Frame;
            Body.Fbw = def.Fbw;
            _jet?.QueueFree();
            _jet = new JetModel { Look = def.Look };
            _view.AddChild(_jet);
        }

        private void ResetFlight()
        {
            if (_gorge < 0) Place(new SVec3(0, 3700, 0), SimMath.Forward, 210f, 0f);
            else PlaceInGorge(_gorge, Mathf.Max(-3000f, 900f - Terrain.Gorges[_gorge].CavernFrom), 250f);
        }

        private int _gorge = -1; // the gorge each restart begins in, 3 km or so before its cavern; -1: high over the map

        /// <summary>Starts in the next of the map's gorges, and stays with it for restarts and crashes.</summary>
        private void NextGorge()
        {
            _gorge = (_gorge + 1) % Terrain.Gorges.Count;
            ResetFlight();
            Say($"Gorge {_gorge + 1} of {Terrain.Gorges.Count}: the cavern is ahead");
        }

        /// <summary>Level down the middle of a gorge, this far (m) past where its cavern starts and this high.</summary>
        private void PlaceInGorge(int which, float past, float height)
        {
            var g = Terrain.Gorges[which];
            var at = g.At(g.CavernFrom + past);
            var way = g.Heading(g.CavernFrom + past + 150f);
            Place(new SVec3(at.X, height, at.Y), new SVec3(way.X, 0f, way.Y), 200f, 0f);
        }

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
            _chase.Reset(Body.Rotation.G());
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

        /// <summary>The Esc menu is up (it pauses the flight).</summary>
        public bool MenuOpen => Paused && !_dev.Open;

        private (string, string, List<MenuItem>) MenuContent() => ("PAUSED", null, new List<MenuItem>
        {
            new MenuItem($"Resume ({InputReader.Prompt(Bind.Pause)})", () => SetPaused(false)),
            new MenuItem("Restart the flight", ResetFlight),
            new MenuItem("Fly down the next gorge", NextGorge),
            new MenuItem($"Fly the {Other.Name.ToLowerInvariant()}", () => { Fly(Other); ResetFlight(); }),
            new MenuItem("Main menu", Quit),
            new MenuItem($"Sliders ({InputReader.Prompt(Bind.DevMenu)})", OpenDev),
            new MenuItem("Quit game", () => GetTree().Quit()),
        });

        private void Quit()
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
            GetTree().ChangeSceneToFile("res://game/Main.tscn");
        }

        // ------------------------------------------------------------------ input

        private bool Edge(int id, bool down)
        {
            bool was = _wasDown.Contains(id);
            if (down) _wasDown.Add(id); else _wasDown.Remove(id);
            return down && !was;
        }

        private bool On(Bind b) => _controls.On(b);

        private void ReadButtons()
        {
            _controls.Refresh(GetWindow().HasFocus());
            if (Edge(1, On(Bind.DevMenu)) && !Keybinds.Busy) { if (_dev.Open) CloseDev(); else OpenDev(); }
            bool esc = Edge(2, On(Bind.Pause)) && !Keybinds.Busy;
            if (esc && MenuOpen && _menu.ClosePage()) { }
            else if (esc) { if (_dev.Open) { CloseDev(); SetPaused(true); } else SetPaused(!Paused); } // from the sliders too, to the menu
            else if (_dev.Open && InputReader.ActPressed(Bind.Back)) CloseDev();
            bool Now(int id, Bind b) => Edge(id, On(b)) && !Paused; // under a menu the keys are the menu's
            if (Now(4, Bind.TestReset)) ResetFlight();
            if (Now(5, Bind.TestHelp)) ShowHelp = !ShowHelp;
            if (Now(6, Bind.TestData)) ShowData = !ShowData;
            if (Now(7, Bind.TestInvert))
            {
                FlightControls.InvertPitch = !FlightControls.InvertPitch;
                Say(FlightControls.InvertPitch ? "Pitch inverted: stick forward climbs" : "Pitch normal: stick back climbs");
            }
            if (Now(8, Bind.TestCentre)) _chase.CentreLook();
        }

        public void Say(string s) { Message = s; MessageUntil = Time.GetTicksMsec() / 1000.0 + 2.5; }

        private System.Func<float, float, float> CameraFloor()
        {
            var floor = Terrain.CameraFloor(Body.Position);
            return (x, z) => floor(x, -z);
        }

        private PilotInput ReadPilot() => _controls.Read();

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
                ("over-g", 0.6f, () => { Place(new SVec3(4000, 5000, 4000), SimMath.Forward, 350f, 75f); _scriptInput = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true }; }),
                ("over-g-later", 1.4f, () => { Place(new SVec3(4000, 5000, 4000), SimMath.Forward, 350f, 75f); _scriptInput = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true }; }),
                ("sun", 1.5f, () => { Place(new SVec3(0, 3000, 9000), toSun, 210f, 0f); _scriptInput = new PilotInput(); _scriptLook = new Vector2(0f, -12f); }),
                ("mach", 1.2f, () => { Place(new SVec3(0, 6000, 0), SimMath.Forward, 313f, 0f); _scriptInput = new PilotInput { Throttle = 1f }; _scriptLook = Vector2.Zero; }),
                ("side", 1.5f, () => { Place(peak + new SVec3(2500, 900, -5000), SimMath.Forward, 260f, 0f); _scriptInput = new PilotInput { Throttle = 1f }; _scriptLook = new Vector2(110f, -8f); }),
                ("gorge-start", 0.6f, () => { NextGorge(); _scriptInput = new PilotInput(); }),
                ("gorge", 0.6f, () => InGorge(0, -2600f, 260f)),
                ("gorge-high", 0.6f, () => InGorge(0, -3200f, 900f, 15f)),
                ("gorge-above", 0.6f, () => InGorge(0, -4200f, 2600f, 28f)),
                ("gorge-fall", 0.6f, () => InGorge(5, 1700f, 200f)),
                ("gorge-low", 0.6f, () => InGorge(3, 2200f, 90f)),
                ("cavern-mouth", 0.6f, () => InGorge(0, -430f, 65f)),
                ("cavern-near", 0.6f, () => InGorge(0, -230f, 55f)),
                ("cavern-inside", 0.6f, () => InGorge(0, 130f, 45f)),
                ("cavern-way-out", 0.6f, () => InGorge(0, 640f, 45f)),
                ("cavern-far-end", 0.6f, () => InGorge(1, 1500f, 80f)),
            };
        }

        private void InGorge(int which, float past, float height, float look = 0f)
        {
            PlaceInGorge(which, past, height);
            _scriptInput = new PilotInput();
            _scriptLook = new Vector2(0f, look);
        }

        private List<(string name, float settle, System.Action setup)> _shots;

        private void RunShots(float dt)
        {
            if (_shots == null)
            {
                _shots = Shots();
                foreach (string a in OS.GetCmdlineUserArgs()) // --only=gorge,cavern: just the ones whose names start so
                    if (a.StartsWith("--only=")) _shots.RemoveAll(s => !System.Array.Exists(a.Substring(7).Split(','), n => s.name.StartsWith(n)));
            }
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

        // `godot --path . -- --flight --stallclip` flies a scripted stall and quits (with `--write-movie x.avi --fixed-fps 30`
        // before the `--`, a video): a banked pull on the limiter, limiter off (the horn) into the stall and 0.4 s more,
        // then hands off while the wing and the nose drop and it flies again.
        // --stallchase films it from the pilot's own view behind the jet.
        private bool _clipChase;
        private double _clip = -1.0, _stalledAt = -1.0, _clipOut = -1.0;
        private void StallClip(float dt)
        {
            if (_clip == 0.0) { Place(new SVec3(0, 3500, 0), SimMath.Forward, 125f, 70f); _scriptLook = new Vector2(75f, -6f); }
            _clip += dt;
            double t = _clip;
            if (Body.InStall && _stalledAt < 0) _stalledAt = t;
            if (_stalledAt > 0 && !Body.InStall && _clipOut < 0) _clipOut = t;
            _scriptInput = t < 1.5 ? new PilotInput { Throttle = 0.6f }
                : t < 4.5 ? new PilotInput { Pitch = 1f, Throttle = 1f }
                : _stalledAt < 0 || t < _stalledAt + 0.4 ? new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true }
                : new PilotInput { Throttle = 1f };
            if (_stalledAt > 0) _scriptLook = new Vector2(Mathf.Lerp(75f, 25f, Mathf.Clamp((float)(t - _stalledAt) / 3f, 0f, 1f)), -6f);
            if (_clipChase) _scriptLook = Vector2.Zero;
            if (_clipOut > 0 && t > _clipOut + (_clipChase ? 1.5 : 3.0)) GetTree().Quit();
        }

        // ------------------------------------------------------------------ frame

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            InputReader.Poll(PadMode.Menu, GetWindow().HasFocus()); // only the menus use this here
            InputReader.MoveCursor(GetViewport(), dt);
            ReadButtons();
            _menu.Tick(MenuOpen);
            if (!IsInsideTree() || GetTree() == null) return;
            _dev.Tick();
            if (!Paused && !InputReader.UsingPad) CameraTuning.Zoom(InputReader.Scroll()); // the D-pad has other jobs here
            PlayerSettings.Tick(dt);

            if (_shotDir != null) RunShots(dt);
            if (_clip >= 0.0) StallClip(dt);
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
                if (Body.Position.Y < Terrain.Under(Body.Position) + 2f) { ResetFlight(); Say("You hit the ground"); }
            }

            _view.Position = _prevPos.G().Lerp(Body.Position.G(), _alpha);
            _view.Quaternion = _prevRot.G().Slerp(Body.Rotation.G(), _alpha).Normalized();
            _jet.Show(Body, dt, Paused);
            StallFeel.RumblePad(Body, !Paused && _scriptInput == null);
            MoveCamera(dt);
            _world.Follow(Cam, Body.Velocity.G());
            _hud.Visible = !_dev.Open;
            _hud.Dark = _chase.Dark;
            _hud.QueueRedraw();
        }

        private void MoveCamera(float dt) =>
            _chase.Update(Cam, _view.Position, _view.Quaternion, Body, Paused ? Vector2.Zero : _controls.Look(), dt, Paused, CameraFloor(), _scriptLook);
    }

}
