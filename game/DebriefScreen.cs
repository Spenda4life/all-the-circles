using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The debrief viewer (issues #137 and #138, parts 2 and 3 of #131): plays a match's <see cref="Debrief"/> back over the
    /// terrain. Two cameras: follow shows what the followed jet's player saw, HUD and all (DebriefScreen.Hud.cs); top-down is
    /// fitted to everyone, with pan and zoom, no haze and no clouds. There jets are the game's jet models in team colours with
    /// their names beside them (and, switched on, their speed, height, g and energy), each leaving a fading flight path;
    /// missiles are small marks with their tracks. Play and pause, 0.25x to 8x and seeking. Online a friend only watches:
    /// <see cref="Watching"/> turns its input off and the host's viewer is mirrored into <see cref="Player"/>. The events
    /// play as small animations when the playhead passes them: a burst's tracers, flare puffs,
    /// a flash for a hit, a mid-air or a kill, and a kill's marker that stays. The clock, the camera choice and the geometry
    /// are <see cref="DebriefPlayer"/>, the events <see cref="DebriefMarks"/> (both engine-free, tested); this
    /// node only reads input and draws (the HUD draws the timeline's markers, the jet list, the EM diagram and the log). The debrief is built off the main thread from a replay's bytes while a "preparing" line shows.
    /// </summary>
    public partial class DebriefScreen : Node3D
    {
        public enum Status { Closed, Preparing, Failed, Ready }

        public Camera3D Cam;
        public FlightWorld Scenery;
        public Status State { get; private set; } = Status.Closed;
        /// <summary>The viewer's state once <see cref="State"/> is Ready.</summary>
        public DebriefPlayer Player { get; private set; }
        /// <summary>Why the debrief could not be built (State Failed).</summary>
        public string Error { get; private set; }
        /// <summary>Real seconds since <see cref="Open"/> (the preparing line shows it).</summary>
        public float Waited { get; private set; }
        /// <summary>Real seconds the build took.</summary>
        public float BuildSeconds { get; private set; }
        /// <summary>The picture now, as drawn (the HUD reads names from it).</summary>
        public DebriefPicture Picture { get; private set; }
        /// <summary>The markers and the log (State Ready).</summary>
        public DebriefMarks Marks { get; private set; }
        /// <summary>The HUD sets this while the mouse is over its event log, so the wheel scrolls the log, not the camera.</summary>
        public bool WheelTaken;
        /// <summary>The HUD sets this while the mouse is over any of its panels, so a drag there doesn't pan the top-down view.</summary>
        public bool PointerTaken;
        /// <summary>A friend watching the host's debrief online: no input, the host's viewer is mirrored in.</summary>
        public bool Watching;

        /// <summary>What the followed player heard; <see cref="Sfx"/> plays it. Null unless <see cref="State"/> is Ready.</summary>
        public DebriefEars Ears { get; private set; }

        /// <summary>The dev menu holds the recording's shared values for now, not the player's: they must not be edited or saved.</summary>
        public bool HoldsTuning => _restoreTuning != null;

        private Task<(Debrief Debrief, string Error)> _building;
        private string _restoreTuning;
        private Replay _replay;
        private int _followJet;
        private bool _autoplay;
        private float _autoSpeed = 1f;

        // views
        private Node3D _root;
        private readonly List<Node3D> _jetViews = new List<Node3D>();
        private readonly List<Node3D> _jetModels = new List<Node3D>();
        private readonly List<Label3D> _labels = new List<Label3D>();
        private readonly List<Label3D> _values = new List<Label3D>();
        private SamTrucks _samTrucks;
        private CarrierShips _ships;
        private readonly Dictionary<MissileTrack, Node3D> _missiles = new Dictionary<MissileTrack, Node3D>();
        private ImmediateMesh _paths;
        private StandardMaterial3D _pathMaterial;
        private readonly List<(SVec3 Position, float Time)> _path = new List<(SVec3, float)>();
        private readonly List<DebriefEvent> _showing = new List<DebriefEvent>();
        private readonly Dictionary<DebriefEvent, Label3D> _killMarks = new Dictionary<DebriefEvent, Label3D>();

        // cameras
        private float _heading;
        private bool _headingSet;
        private Vector3 _topCentre;
        private float _topHeight = 6000f;
        private bool _topSet, _panning;
        private DebriefCamera _lastCamera;
        private int _lastFollow = -1;

        /// <summary>The ground at the match's start spot; the map as it is until a debrief is open.</summary>
        private Terrain Terrain => Player?.Debrief.Terrain ?? Terrain.Shared;

        /// <summary>
        /// Starts building the debrief of a replay's <paramref name="bytes"/> off the main thread; the follow camera starts on
        /// jet <paramref name="followJet"/> (-1: the recording's own player). A recording made with other shared tuning is built with its own (the dev menu's
        /// values are put back when the build is done). <paramref name="autoplaySpeed"/> &gt; 0 starts playing at that speed.
        /// </summary>
        public void Open(byte[] bytes, int followJet, float autoplaySpeed = 0f)
        {
            Close();
            State = Status.Preparing;
            Error = null;
            Waited = 0f;
            _followJet = followJet;
            _autoplay = autoplaySpeed > 0f;
            _autoSpeed = autoplaySpeed;
            Replay replay;
            try { replay = Replay.FromBytes(bytes); }
            catch (ReplayException e) { Fail(e.Message); return; }
            catch (Exception e) { Fail("the file is not a replay: " + e.Message); return; }
            if (followJet < 0) _followJet = Math.Max(0, replay.Start.SlotOf(0)); // the recording's own player
            _replay = replay;
            UseRecordingsTuning();
            var terrain = Terrain.Shared;
            _building = Task.Run(() =>
            {
                Debrief.TryBuild(replay, terrain, out var d, out var error);
                return (d, error);
            });
        }

        public void Close()
        {
            if (_building != null && !_building.IsCompleted) _building.Wait(); // never leave a build running on swapped tuning
            Finish();
            _building = null;
            _replay = null;
            ClearViews();
            LeaveHud();
            Cam.SetPerspective(62f, Near, Far); // top-down's near plane is far out
            if (Scenery?.Env != null) { Scenery.Env.FogEnabled = true; Scenery.CloudsVisible = true; }
            _world = null;
            Ears = null;
            Player = null;
            Picture = null;
            Marks = null;
            State = Status.Closed;
        }

        private void Fail(string error)
        {
            Error = error;
            State = Status.Failed;
        }

        /// <summary>
        /// The match is played through, and its HUDs drawn, on the shared values it was flown with. Checked every frame: a
        /// friend's own values come back when they leave the host's game with the debrief still open.
        /// </summary>
        private void UseRecordingsTuning()
        {
            if (_replay.TuningInPlace) return;
            _restoreTuning = Tuning.ExportShared();
            _replay.UseItsTuning();
        }

        /// <summary>The debrief is closed (or could not be built): put the dev menu's tuning back.</summary>
        private void Finish()
        {
            if (_restoreTuning == null) return;
            Tuning.ImportShared(_restoreTuning);
            _restoreTuning = null;
        }

        /// <summary>Every frame while the debrief is open. True on the frame playback arrives at the end.</summary>
        public bool Tick(float dt)
        {
            if (State == Status.Preparing)
            {
                Waited += dt;
                if (!_building.IsCompleted) { OrbitWhileWaiting(dt); return false; }
                BuildSeconds = Waited;
                Debrief debrief = null;
                string error;
                if (_building.IsFaulted) error = _building.Exception?.GetBaseException().Message;
                else (debrief, error) = _building.Result;
                _building = null;
                if (debrief == null) { Finish(); Fail(error ?? "could not build the debrief"); return false; }
                Begin(debrief);
            }
            if (State != Status.Ready) { OrbitWhileWaiting(dt); return false; }

            UseRecordingsTuning();
            if (!Watching) HandleKeys();
            Player.Advance(dt);
            Picture = Player.Debrief.At(Player.Time, Picture);
            _world?.Show(Player.Time);
            Ears.Tick(Player, _world, dt, Watching);
            if (HudJet >= 0) HudTick();
            else
            {
                LeaveHud();
                UpdateCamera(dt);
            }
            Draw(dt);
            return Player.TakeEndReached();
        }

        private void OrbitWhileWaiting(float dt)
        {
            var orbit = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(2f * dt)), Vector3.Zero);
            Cam.GlobalTransform = orbit * Cam.GlobalTransform;
            Scenery.Follow(Cam, Vector3.Zero);
        }

        private void Begin(Debrief debrief)
        {
            Player = new DebriefPlayer(debrief, _followJet);
            Marks = new DebriefMarks(debrief);
            if (_autoplay) { Player.SetSpeed(_autoSpeed); Player.Play(); }
            Picture = debrief.At(0f);
            _world = DebriefWorld.Can(debrief) ? new DebriefWorld(debrief) : null;
            Scenery.Show(debrief.Terrain, _world?.World.Airfield);
            Ears = new DebriefEars();
            BuildViews(debrief);
            _headingSet = _topSet = false;
            _lastCamera = Player.Camera;
            _lastFollow = Player.FollowJet;
            State = Status.Ready;
        }

        // ------------------------------------------------------------------ input

        private void HandleKeys()
        {
            var p = Player;
            if (InputReader.ActPressed(Bind.Play)) p.TogglePlay();
            if (InputReader.ActPressed(Bind.StepBack)) p.Step(-DebriefPlayer.StepSeconds);
            if (InputReader.ActPressed(Bind.StepForward)) p.Step(DebriefPlayer.StepSeconds);
            if (InputReader.ActPressed(Bind.Slower)) p.Slower();
            if (InputReader.ActPressed(Bind.Faster)) p.Faster();
            if (InputReader.ActPressed(Bind.Camera)) p.NextCamera();
            if (InputReader.ActPressed(Bind.ReplayJet)) p.CycleJet(InputReader.Held(GameKey.Shift) ? -1 : 1);
            if (InputReader.ActPressed(Bind.TopDown)) { p.Camera = DebriefCamera.TopDown; p.FitTopDown(); }
            if (InputReader.ActPressed(Bind.ShowValues)) p.ShowValues = !p.ShowValues;
            if (InputReader.ActPressed(Bind.ShowLog)) p.ShowLog = !p.ShowLog;
            if (InputReader.ActPressed(Bind.ShowEm)) p.ShowEm = !p.ShowEm;
        }

        // ------------------------------------------------------------------ cameras

        private void UpdateCamera(float dt)
        {
            bool input = !Watching;
            Vector2 look = input && InputReader.MouseHeld(1) ? InputReader.MouseDelta() * 0.15f : Vector2.Zero;
            float scroll = input && !WheelTaken ? InputReader.Scroll() : 0f;
            if (Player.Camera != _lastCamera)
            {
                if (Player.Camera == DebriefCamera.TopDown) _topSet = false;
                if (Player.Camera == DebriefCamera.Follow) _headingSet = false;
                _lastCamera = Player.Camera;
            }
            if (Player.FollowJet != _lastFollow) { _headingSet = false; _lastFollow = Player.FollowJet; }
            bool top = !(Player.Camera == DebriefCamera.Follow && Player.FollowJet >= 0);
            if (top) TopCamera(dt, scroll, input);
            else FollowCamera(dt, look, scroll);
            // Looking straight down from kilometres up, the haze washes the ground and the labels out: off while top-down.
            // The clouds go too: they hide the jets under them.
            if (Scenery.Env != null) Scenery.Env.FogEnabled = !top;
            Scenery.CloudsVisible = !top;
            Vector3 c = Cam.GlobalPosition;
            float floor = Terrain.Surface(c.X, -c.Z) + 5f;
            if (c.Y < floor) Cam.GlobalPosition = new Vector3(c.X, floor, c.Z);
            Scenery.Follow(Cam, Vector3.Zero);
        }

        /// <summary>
        /// A followed jet that is down has no HUD: from outside, on its last heading, level with the horizon; right mouse
        /// orbits, the wheel zooms.
        /// </summary>
        private void FollowCamera(float dt, Vector2 look, float scroll)
        {
            var p = Player;
            var s = Picture.Jets[p.FollowJet];
            Vector3 pos = s.Position.G();
            Vector3 nose = s.Rotation.G() * Vector3.Forward;
            float want = new Vector2(nose.X, nose.Z).LengthSquared() > 1e-4f ? Mathf.Atan2(-nose.X, -nose.Z) : _heading;
            if (!_headingSet) { _heading = want; _headingSet = true; }
            _heading = Mathf.LerpAngle(_heading, want, 1f - Mathf.Exp(-3f * dt));
            p.OrbitYaw -= look.X;
            p.OrbitPitch = Mathf.Clamp(p.OrbitPitch + look.Y, -80f, 80f);
            if (scroll != 0f) p.FollowDistance = Mathf.Clamp(p.FollowDistance * Mathf.Pow(0.85f, scroll), 20f, 5000f);
            var rot = new Quaternion(Vector3.Up, _heading + Mathf.DegToRad(p.OrbitYaw)) * new Quaternion(Vector3.Right, Mathf.DegToRad(-p.OrbitPitch));
            Cam.GlobalPosition = pos + rot * new Vector3(0f, 0f, p.FollowDistance);
            Cam.Quaternion = rot.Normalized();
            Cam.SetPerspective(62f, Near, Far);
        }

        /// <summary>
        /// Straight down, north up, framed on every jet still flying (it follows them as they move); dragging with either
        /// mouse button pans from there, the wheel zooms about the point under the mouse, T or the Fit button go back.
        /// </summary>
        private void TopCamera(float dt, float scroll, bool input)
        {
            var p = Player;
            DebriefPlayer.Framing(Picture, out var centre, out float radius);
            float tan = Mathf.Tan(Mathf.DegToRad(Cam.Fov * 0.5f));
            // The HUD covers the top 4% and bottom 17% of the screen: fit the jets in what is left, and centre them on it.
            float fitHeight = radius * 2.2f / tan;
            float screenH = Mathf.Max(1f, GetViewport().GetVisibleRect().Size.Y);
            if (input)
            {
                bool drag = InputReader.MouseHeld(0) || InputReader.MouseHeld(1);
                if (!drag) _panning = false;
                else if (!_panning && !PointerTaken) _panning = true;
                if (_panning)
                {
                    // The ground under the mouse moves with it.
                    float perPixel = 2f * fitHeight * p.TopZoom * tan / screenH;
                    Vector2 d = InputReader.MouseDelta();
                    p.PanX -= d.X * perPixel;
                    p.PanZ -= d.Y * perPixel; // screen down is south, +Z in Godot
                }
                if (scroll != 0f)
                {
                    // Zoom about the point under the mouse, so it stays under the mouse.
                    var vp = GetViewport();
                    Vector2 off = vp.GetMousePosition() - vp.GetVisibleRect().Size / 2f;
                    float before = 2f * fitHeight * p.TopZoom * tan / screenH;
                    p.ZoomTopDown(Mathf.Pow(0.85f, scroll));
                    float after = 2f * fitHeight * p.TopZoom * tan / screenH;
                    p.PanX += off.X * (before - after);
                    p.PanZ += off.Y * (before - after);
                }
            }
            float height = centre.Y + fitHeight * p.TopZoom;
            Vector3 c = centre.G() + new Vector3(p.PanX, 0f, p.PanZ + 0.13f * fitHeight * p.TopZoom * tan);
            if (!_topSet) { _topCentre = c; _topHeight = height; _topSet = true; }
            // Pans and zooms land at once; the framing's own drift (the jets moving) is smoothed.
            float k = _panning || scroll != 0f ? 1f : 1f - Mathf.Exp(-4f * dt);
            _topCentre = _topCentre.Lerp(c, k);
            _topHeight = Mathf.Lerp(_topHeight, height, k);
            Cam.GlobalPosition = new Vector3(_topCentre.X, _topHeight, _topCentre.Z);
            Cam.Quaternion = new Quaternion(Vector3.Right, -Mathf.Pi / 2f); // -Z (the view) points down, north up
            // Nothing is near the camera up here, and the match's 0.3 m near plane leaves the depth buffer too coarse at this
            // range (tens of metres in the OpenGL renderer) to tell the beach from the sea: the coast broke up into streaks.
            Cam.SetPerspective(62f, Mathf.Max(Near, 0.02f * (_topHeight - centre.Y)), Far);
        }

        // ------------------------------------------------------------------ drawing

        private void BuildViews(Debrief d)
        {
            ClearViews();
            _root = new Node3D { Name = "DebriefObjects" };
            AddChild(_root);
            _pathMaterial ??= new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            _fx = new FxSystem(_root);
            if (_world?.World.Airfield is { } field) _field = new AirfieldView(_root, Scenery, field);
            _root.AddChild(_samTrucks = new SamTrucks());
            _root.AddChild(_ships = new CarrierShips());
            _paths = new ImmediateMesh();
            _root.AddChild(new MeshInstance3D { Name = "Paths", Mesh = _paths, MaterialOverride = _pathMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            foreach (var j in d.Jets)
            {
                var view = new Node3D { Name = $"Jet {j.Id}" };
                var model = new Node3D { Name = "Model" };
                var jet = new JetModel { Tint = Visuals.TeamColor(j.Team), Look = AircraftDefs.Get(j.Type).Look };
                model.AddChild(jet);
                _jets.Add(jet);
                view.AddChild(model);
                var label = new Label3D
                {
                    Text = j.Name, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0012f,
                    FontSize = 28, OutlineSize = 8, NoDepthTest = true, Modulate = Visuals.TeamColor(j.Team).Lightened(0.35f),
                    VerticalAlignment = VerticalAlignment.Bottom,
                };
                view.AddChild(label);
                // The values go under the jet, smaller, so a group of jets keeps its names readable above them.
                var values = new Label3D
                {
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0012f,
                    FontSize = 17, OutlineSize = 6, NoDepthTest = true, Modulate = new Color(Visuals.TeamColor(j.Team).Lightened(0.6f), 0.9f),
                    VerticalAlignment = VerticalAlignment.Top,
                };
                view.AddChild(values);
                _values.Add(values);
                _root.AddChild(view);
                _jetViews.Add(view);
                _jetModels.Add(model);
                _labels.Add(label);
            }
            // A kill's marker stays where the jet went down: a red X with the jet's name under it.
            _killMarks.Clear();
            foreach (var e in d.Events)
            {
                if (e.Kind != DebriefEventKind.Kill || e.TargetId < 0 || e.TargetId >= d.Jets.Count) continue;
                var mark = new Label3D
                {
                    Name = $"Kill {e.TargetId}", Text = $"X\n{d.Jets[e.TargetId].Name}",
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0012f,
                    FontSize = 26, OutlineSize = 8, NoDepthTest = true, Modulate = KillColour, Visible = false,
                    Position = e.Position.G(),
                };
                _root.AddChild(mark);
                _killMarks[e] = mark;
            }
        }

        private static readonly Color KillColour = new Color(1f, 0.32f, 0.25f);
        private static readonly Color TracerColour = new Color(1f, 0.85f, 0.35f);
        private static readonly Color HitColour = new Color(1f, 0.6f, 0.2f);

        private void ClearViews()
        {
            if (_root != null && IsInstanceValid(_root)) _root.QueueFree();
            _root = null;
            _paths = null;
            _fx = null;
            _field = null;
            _jets.Clear();
            _jetViews.Clear();
            _jetModels.Clear();
            _labels.Clear();
            _values.Clear();
            _missiles.Clear();
            _killMarks.Clear();
        }

        /// <summary>How much bigger than life a thing far from the camera is drawn, so a jet a few km off is still a shape.</summary>
        private float Enlarge(Vector3 at, float perMetre) => Mathf.Max(1f, Cam.GlobalPosition.DistanceTo(at) * perMetre);

        private void Draw(float dt)
        {
            bool hud = HudNow != null;
            var p = Picture;
            float now = Player.Time;
            var camPos = Cam.GlobalPosition;
            _paths.ClearSurfaces();
            _field?.Update(_world.World.Airfield.Share, Player.Playing ? Mathf.Min(dt * Player.Speed, 0.5f) : 0f, Cam);
            bool begun = false;
            void Begin() { if (!begun) { _paths.SurfaceBegin(Mesh.PrimitiveType.Triangles); begun = true; } }

            for (int i = 0; i < p.Jets.Length; i++)
            {
                var s = p.Jets[i];
                var view = _jetViews[i];
                bool alive = Player.AliveAt(i, now);
                view.Visible = alive;
                Vector3 pos = s.Position.G();
                view.Position = pos;
                float scale = hud ? 1f : Enlarge(pos, 0.004f);
                if (_world != null && alive)
                {
                    _jets[i].Show(_world.World.Aircraft[i].Body, dt, !Player.Playing);
                    _jets[i].Missiles = _world.World.Aircraft[i].Missiles;
                    if (!hud || HudNow.Jumped) _jets[i].ClearTrails(); // the wingtip threads belong to a jet at its own size, flying on
                }
                _labels[i].Visible = !hud || Player.ShowValues; // the player's own HUD names who he could see
                _jetModels[i].Quaternion = s.Rotation.G();
                _jetModels[i].Scale = Vector3.One * scale;
                _labels[i].Position = new Vector3(0f, 6f * scale, 0f);
                _values[i].Visible = Player.ShowValues;
                if (Player.ShowValues)
                {
                    _values[i].Position = new Vector3(0f, -4f * scale, 0f);
                    _values[i].Text = Values(s);
                }

                if (hud) continue;
                Player.JetPath(i, now - DebriefPlayer.TrailSeconds, now, _path);
                if (_path.Count >= 2) { Begin(); Ribbon(_path, now, Visuals.TeamColor(Player.Debrief.Jets[i].Team), camPos, 0.004f, 2f); }
            }

            if (_world != null) { _samTrucks.Show(_world.World, now); _ships.Show(_world.World, now); }
            var seen = new HashSet<MissileTrack>();
            foreach (var (m, at) in p.Missiles)
            {
                seen.Add(m);
                if (!_missiles.TryGetValue(m, out var mv))
                {
                    mv = m.Bomb ? Visuals.BuildBomb(m.Id) : Visuals.BuildMissile(m.Id);
                    _root.AddChild(mv);
                    _missiles[m] = mv;
                }
                Vector3 pos = at.G();
                Vector3 ahead = Debrief.MissileAt(m, now * SimConfig.TickRate + 1).G() - pos;
                mv.Position = pos;
                mv.Quaternion = Conv.Look(ahead);
                mv.Scale = Vector3.One * (hud ? 1f : Enlarge(pos, 0.006f));
                if (m.Bomb) Visuals.ShowBrake(mv, (float)now - m.LaunchTick / SimConfig.TickRate); 
                else if (hud && _world.World.Missiles.Find(x => x.Id == m.Id) is { } live) // as the match drew it; Effects lays its smoke
                    MissileLaunch.Show(mv, live, pos, live.Age, _world.World.Get(m.ShooterId), m.ShooterId >= 0 && m.ShooterId < _jets.Count && Player.AliveAt(m.ShooterId, now) ? _jets[m.ShooterId] : null, camPos, null, 0f);
                else Visuals.ShowFlame(mv, Burning(m, now), pos, 99f);
                mv.Visible = true;
            }
            foreach (var kv in _missiles) if (!seen.Contains(kv.Key)) kv.Value.Visible = false;
            if (hud)
            {
                foreach (var mark in _killMarks.Values) mark.Visible = false;
                if (begun) _paths.SurfaceEnd();
                return;
            }
            // Missile tracks fade like the jets' paths, so one that burst a moment ago still shows where it went.
            foreach (var m in Player.Debrief.MissileTracks)
            {
                if (m.LaunchTick > now * SimConfig.TickRate || m.EndTick < (now - DebriefPlayer.TrailSeconds) * SimConfig.TickRate) continue;
                DebriefPlayer.MissilePath(m, now - DebriefPlayer.TrailSeconds, now, _path);
                if (_path.Count >= 2) { Begin(); Ribbon(_path, now, new Color(0.95f, 0.95f, 0.95f), camPos, 0.0015f, 1f); }
            }
            DrawEffects(now, camPos, Begin);
            if (begun) _paths.SurfaceEnd();
        }

        /// <summary>A jet's speed, height, g and energy height, in the HUD's units (kt, ft).</summary>
        public static string Values(JetSample s) => $"{s.Speed * Conv.Knots:0} kt  {Conv.Ft(s.Height)}\n{s.G:0.0} g  E {Conv.Ft(s.Energy)}";

        /// <summary>The events' animations at <paramref name="now"/> (issue #138): what <see cref="DebriefMarks.Showing(float, List{DebriefEvent})"/> lists.</summary>
        private void DrawEffects(float now, Vector3 camPos, Action begin)
        {
            Marks.Showing(now, _showing);
            foreach (var mark in _killMarks.Values) mark.Visible = false;
            var camBasis = Cam.GlobalBasis;
            foreach (var e in _showing)
            {
                DebriefMarks.Showing(e, now, out float age);
                Vector3 at = e.Position.G();
                switch (e.Kind)
                {
                    case DebriefEventKind.GunBurst:
                    {
                        if (e.ActorId < 0 || !Player.AliveAt(e.ActorId, now)) break;
                        var s = Picture.Jets[e.ActorId];
                        Vector3 nose = s.Rotation.G() * Vector3.Forward, from = s.Position.G();
                        // Dashes running out along the nose at about the rounds' speed, to 1.2 km, fading after the last round.
                        const float reach = 1200f, gap = 150f, dash = 45f;
                        float run = (now * 1000f) % gap;
                        begin();
                        for (float d0 = 15f + run; d0 < reach; d0 += gap)
                            Strip(from + nose * d0, from + nose * Mathf.Min(reach, d0 + dash), new Color(TracerColour, 0.9f * (1f - age) * (1f - d0 / reach * 0.5f)), camPos, 0.0025f, 0.8f);
                        break;
                    }
                    case DebriefEventKind.MissileHit:
                        begin(); Disc(at, Mathf.Lerp(8f, 40f, age), new Color(HitColour, 0.9f * (1f - age)), camPos, camBasis, 0.012f);
                        break;
                    case DebriefEventKind.BombBurst:
                        begin(); Disc(at, Mathf.Lerp(20f, AirfieldDef.BombReach, age), new Color(HitColour, 0.9f * (1f - age)), camPos, camBasis, 0.015f);
                        break;
                    case DebriefEventKind.Collision:
                        begin(); Disc(at, Mathf.Lerp(10f, 60f, age), new Color(1f, 0.95f, 0.8f, 0.9f * (1f - age)), camPos, camBasis, 0.015f);
                        break;
                    case DebriefEventKind.MissileDefeated:
                        begin(); Disc(at, Mathf.Lerp(4f, 16f, age), new Color(0.75f, 0.75f, 0.75f, 0.6f * (1f - age)), camPos, camBasis, 0.006f);
                        break;
                    case DebriefEventKind.Flares:
                    {
                        // Four puffs falling away behind where they were dropped.
                        float t = (now - e.Time);
                        begin();
                        for (int k = 0; k < 4; k++)
                        {
                            var off = new Vector3((k - 1.5f) * 6f * (1f + t), -12f * t * (1f + 0.3f * k), 4f * t * k);
                            Disc(at + off, 2.5f + 2f * t, new Color(1f, 0.97f, 0.85f, 0.85f * (1f - age)), camPos, camBasis, 0.004f);
                        }
                        break;
                    }
                    case DebriefEventKind.Kill:
                        if (age < 1f) { begin(); Disc(at, Mathf.Lerp(10f, 70f, age), new Color(KillColour, 0.9f * (1f - age)), camPos, camBasis, 0.018f); }
                        if (_killMarks.TryGetValue(e, out var mark)) mark.Visible = true;
                        break;
                }
            }
        }

        /// <summary>A camera-facing segment from <paramref name="a"/> to <paramref name="b"/>, as wide as it needs to be seen.</summary>
        private void Strip(Vector3 a, Vector3 b, Color c, Vector3 camPos, float perMetre, float minWidth)
        {
            Vector3 along = b - a;
            Vector3 mid = (a + b) * 0.5f;
            Vector3 side = along.Cross(camPos - mid);
            if (side.LengthSquared() < 1e-6f) return;
            side = side.Normalized() * Mathf.Max(minWidth, camPos.DistanceTo(mid) * perMetre) * 0.5f;
            Tri(a + side, c, a - side, c, b + side, c);
            Tri(a - side, c, b - side, c, b + side, c);
        }

        /// <summary>A camera-facing disc, at least <paramref name="perMetre"/> of its distance across so a far one still shows.</summary>
        private void Disc(Vector3 at, float radius, Color c, Vector3 camPos, Basis camBasis, float perMetre)
        {
            float r = Mathf.Max(radius, camPos.DistanceTo(at) * perMetre * 0.5f);
            Vector3 right = camBasis.X * r, up = camBasis.Y * r;
            var edge = new Color(c, 0f);
            const int n = 14;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.Tau * i / n, a1 = Mathf.Tau * (i + 1) / n;
                Tri(at, c, at + right * Mathf.Cos(a0) + up * Mathf.Sin(a0), edge, at + right * Mathf.Cos(a1) + up * Mathf.Sin(a1), edge);
            }
        }

        /// <summary>A camera-facing strip through the points, fading with age, as wide as it needs to be seen from the camera.</summary>
        private void Ribbon(List<(SVec3 Position, float Time)> pts, float now, Color colour, Vector3 camPos, float perMetre, float minWidth, float life = DebriefPlayer.TrailSeconds)
        {
            Vector3 prevL = default, prevR = default;
            Color prevC = default;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p = pts[i].Position.G();
                Vector3 along = pts[Math.Min(i + 1, pts.Count - 1)].Position.G() - pts[Math.Max(i - 1, 0)].Position.G();
                if (along.LengthSquared() < 1e-6f) along = Vector3.Forward;
                float w = Mathf.Max(minWidth, camPos.DistanceTo(p) * perMetre) * 0.5f;
                Vector3 side = along.Cross(camPos - p);
                side = side.LengthSquared() > 1e-6f ? side.Normalized() * w : Vector3.Zero;
                float age = Mathf.Clamp((now - pts[i].Time) / life, 0f, 1f);
                var c = new Color(colour, 0.85f * (1f - age));
                Vector3 l = p + side, r = p - side;
                if (i > 0)
                {
                    Tri(prevL, prevC, prevR, prevC, l, c);
                    Tri(prevR, prevC, r, c, l, c);
                }
                prevL = l; prevR = r; prevC = c;
            }
        }

        private void Tri(Vector3 a, Color ca, Vector3 b, Color cb, Vector3 c, Color cc)
        {
            _paths.SurfaceSetColor(ca); _paths.SurfaceAddVertex(a);
            _paths.SurfaceSetColor(cb); _paths.SurfaceAddVertex(b);
            _paths.SurfaceSetColor(cc); _paths.SurfaceAddVertex(c);
        }
    }
}
