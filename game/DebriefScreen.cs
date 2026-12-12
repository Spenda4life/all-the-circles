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
    /// terrain. Jets are the game's jet models in team colours with their names beside them, each leaving a fading flight
    /// path; missiles are small marks with their tracks. Three cameras (free, follow a jet, top-down), play and pause, 0.25x
    /// to 8x and seeking. The events play as small animations when the playhead passes them: a burst's tracers, flare puffs,
    /// a flash for a hit, a mid-air or a kill, and a kill's marker that stays. The clock, the camera choice and the geometry
    /// are <see cref="DebriefPlayer"/>, the events and graphs <see cref="DebriefMarks"/> (both engine-free, tested); this
    /// node only reads input and draws (the HUD draws the timeline's markers, the graphs and the log). The debrief is built off the main thread from a replay's bytes while a "preparing" line shows.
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
        /// <summary>The markers, the log and the graphs' sums (State Ready).</summary>
        public DebriefMarks Marks { get; private set; }
        /// <summary>The followed jet's speed, height, g and energy over the match, one value per graph column (by <see cref="DebriefQuantity"/>).</summary>
        public readonly List<float>[] Graphs = { new List<float>(), new List<float>(), new List<float>(), new List<float>() };
        /// <summary>The compared jet's energy over the match (empty when none is compared).</summary>
        public readonly List<float> CompareEnergy = new List<float>();
        /// <summary>The energy graph's scale, holding both jets.</summary>
        public (float Min, float Max, float Step) EnergyRange { get; private set; }
        /// <summary>The scales of the other three graphs (by <see cref="DebriefQuantity"/>; the energy entry unused).</summary>
        public readonly (float Min, float Max, float Step)[] Ranges = new (float, float, float)[4];
        /// <summary>The HUD sets this while the mouse is over its event log, so the wheel scrolls the log, not the camera.</summary>
        public bool WheelTaken;
        /// <summary>Columns each graph is sampled at.</summary>
        public const int GraphColumns = 300;

        private Task<(Debrief Debrief, string Error)> _building;
        private string _restoreTuning;
        private int _followJet;
        private bool _autoplay;
        private float _autoSpeed = 1f;

        // views
        private Node3D _root;
        private readonly List<Node3D> _jetViews = new List<Node3D>();
        private readonly List<Node3D> _jetModels = new List<Node3D>();
        private readonly List<Label3D> _labels = new List<Label3D>();
        private readonly Dictionary<MissileTrack, Node3D> _missiles = new Dictionary<MissileTrack, Node3D>();
        private ImmediateMesh _paths;
        private StandardMaterial3D _pathMaterial;
        private readonly List<(SVec3 Position, float Time)> _path = new List<(SVec3, float)>();
        private readonly List<DebriefEvent> _showing = new List<DebriefEvent>();
        private readonly Dictionary<DebriefEvent, Label3D> _killMarks = new Dictionary<DebriefEvent, Label3D>();
        private int _graphFollow = -2, _graphCompare = -2;

        // cameras
        private Vector3 _freePos;
        private float _freeYaw, _freePitch = -20f, _freeSpeed = 300f;
        private float _orbitYaw, _orbitPitch = 12f, _followDistance = 70f, _heading;
        private bool _headingSet;
        private Vector3 _topCentre;
        private float _topHeight = 6000f, _topZoom = 1f;
        private bool _topSet;
        private DebriefCamera _lastCamera;
        private int _lastFollow = -1;

        public static Terrain Terrain => Terrain.Shared;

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
            if (replay.Fingerprint != Replay.TuningFingerprint())
            {
                _restoreTuning = Tuning.ExportShared();
                replay.UseItsTuning();
            }
            var terrain = Terrain;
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
            ClearViews();
            Player = null;
            Picture = null;
            Marks = null;
            _graphFollow = _graphCompare = -2;
            State = Status.Closed;
        }

        private void Fail(string error)
        {
            Error = error;
            State = Status.Failed;
        }

        /// <summary>The build is done: put the dev menu's tuning back.</summary>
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
                Finish();
                BuildSeconds = Waited;
                Debrief debrief = null;
                string error;
                if (_building.IsFaulted) error = _building.Exception?.GetBaseException().Message;
                else (debrief, error) = _building.Result;
                _building = null;
                if (debrief == null) { Fail(error ?? "could not build the debrief"); return false; }
                Begin(debrief);
            }
            if (State != Status.Ready) { OrbitWhileWaiting(dt); return false; }

            HandleKeys();
            Player.Advance(dt);
            Picture = Player.Debrief.At(Player.Time, Picture);
            UpdateGraphs();
            UpdateCamera(dt);
            Draw();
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
            BuildViews(debrief);
            _headingSet = _topSet = false;
            _freePos = Cam.GlobalPosition;
            _lastCamera = Player.Camera;
            _lastFollow = Player.FollowJet;
            State = Status.Ready;
        }

        // ------------------------------------------------------------------ input

        private void HandleKeys()
        {
            var p = Player;
            if (InputReader.Pressed(GameKey.Space)) p.TogglePlay();
            if (InputReader.Pressed(GameKey.Left)) p.Step(-DebriefPlayer.StepSeconds);
            if (InputReader.Pressed(GameKey.Right)) p.Step(DebriefPlayer.StepSeconds);
            if (InputReader.Pressed(GameKey.BracketLeft)) p.Slower();
            if (InputReader.Pressed(GameKey.BracketRight)) p.Faster();
            if (InputReader.Pressed(GameKey.C)) p.NextCamera();
            if (InputReader.Pressed(GameKey.F)) p.CycleJet(InputReader.Held(GameKey.Shift) ? -1 : 1);
            if (InputReader.DpadStep != 0) p.Step(InputReader.DpadStep * DebriefPlayer.StepSeconds);
            if (InputReader.Pressed(GameKey.T)) p.CycleCompare();
            if (InputReader.Pressed(GameKey.Alpha1)) p.ShowMarkers = !p.ShowMarkers;
            if (InputReader.Pressed(GameKey.Alpha2)) p.ShowGraphs = !p.ShowGraphs;
            if (InputReader.Pressed(GameKey.Alpha3)) p.ShowLog = !p.ShowLog;
            if (InputReader.Pressed(GameKey.Alpha4)) p.ShowEm = !p.ShowEm;
        }

        /// <summary>The graphs' columns, again when the followed or the compared jet changes.</summary>
        private void UpdateGraphs()
        {
            var p = Player;
            if (p.FollowJet == _graphFollow && p.CompareJet == _graphCompare) return;
            _graphFollow = p.FollowJet;
            _graphCompare = p.CompareJet;
            foreach (var g in Graphs) g.Clear();
            CompareEnergy.Clear();
            if (p.FollowJet < 0) return;
            for (int q = 0; q < Graphs.Length; q++)
            {
                Marks.Graph(p.FollowJet, (DebriefQuantity)q, GraphColumns, Graphs[q]);
                Ranges[q] = Marks.Range((DebriefQuantity)q, p.FollowJet);
            }
            if (p.CompareJet >= 0)
            {
                Marks.Graph(p.CompareJet, DebriefQuantity.Energy, GraphColumns, CompareEnergy);
                EnergyRange = Marks.Range(DebriefQuantity.Energy, p.FollowJet, p.CompareJet);
            }
            else EnergyRange = Ranges[(int)DebriefQuantity.Energy];
        }

        // ------------------------------------------------------------------ cameras

        private void UpdateCamera(float dt)
        {
            Vector2 look = InputReader.MouseHeld(1) ? InputReader.MouseDelta() * 0.15f : Vector2.Zero;
            float scroll = WheelTaken ? 0f : InputReader.Scroll();
            if (Player.Camera != _lastCamera)
            {
                // The free camera starts where the last one was, looking the same way.
                if (Player.Camera == DebriefCamera.Free)
                {
                    _freePos = Cam.GlobalPosition;
                    Vector3 view = Cam.GlobalBasis * Vector3.Forward;
                    _freeYaw = Mathf.RadToDeg(Mathf.Atan2(-view.X, -view.Z));
                    _freePitch = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(view.Y, -1f, 1f)));
                }
                if (Player.Camera == DebriefCamera.TopDown) _topSet = false;
                if (Player.Camera == DebriefCamera.Follow) _headingSet = false;
                _lastCamera = Player.Camera;
            }
            if (Player.FollowJet != _lastFollow) { _headingSet = false; _lastFollow = Player.FollowJet; }
            switch (Player.Camera)
            {
                case DebriefCamera.Free: FreeCamera(dt, look, scroll); break;
                case DebriefCamera.Follow: FollowCamera(dt, look, scroll); break;
                default: TopCamera(dt, scroll); break;
            }
            Vector3 c = Cam.GlobalPosition;
            float floor = Terrain.Surface(c.X, -c.Z) + 5f;
            if (c.Y < floor) Cam.GlobalPosition = new Vector3(c.X, floor, c.Z);
            Scenery.Follow(Cam, Vector3.Zero);
        }

        /// <summary>WASD to move along the view, Q and E down and up, Shift four times faster, right mouse to look, wheel for speed.</summary>
        private void FreeCamera(float dt, Vector2 look, float scroll)
        {
            _freeYaw -= look.X;
            _freePitch = Mathf.Clamp(_freePitch - look.Y, -89f, 89f);
            if (scroll != 0f) _freeSpeed = Mathf.Clamp(_freeSpeed * Mathf.Pow(1.25f, scroll), 20f, 5000f);
            var rot = new Quaternion(Vector3.Up, Mathf.DegToRad(_freeYaw)) * new Quaternion(Vector3.Right, Mathf.DegToRad(_freePitch));
            Vector3 move = Vector3.Zero;
            if (InputReader.Held(GameKey.W)) move += Vector3.Forward;
            if (InputReader.Held(GameKey.S)) move += Vector3.Back;
            if (InputReader.Held(GameKey.A)) move += Vector3.Left;
            if (InputReader.Held(GameKey.D)) move += Vector3.Right;
            Vector3 world = rot * move;
            if (InputReader.Held(GameKey.E)) world += Vector3.Up;
            if (InputReader.Held(GameKey.Q)) world += Vector3.Down;
            float speed = _freeSpeed * (InputReader.Held(GameKey.Shift) ? 4f : 1f);
            _freePos += world.LengthSquared() > 0f ? world.Normalized() * speed * dt : Vector3.Zero;
            Cam.GlobalPosition = _freePos;
            Cam.Quaternion = rot.Normalized();
            Cam.Fov = 62f;
        }

        /// <summary>Behind the followed jet on its heading, level with the horizon; right mouse orbits, the wheel zooms.</summary>
        private void FollowCamera(float dt, Vector2 look, float scroll)
        {
            if (Player.FollowJet < 0) { TopCamera(dt, scroll); return; }
            var s = Picture.Jets[Player.FollowJet];
            Vector3 pos = s.Position.G();
            Vector3 nose = s.Rotation.G() * Vector3.Forward;
            float want = new Vector2(nose.X, nose.Z).LengthSquared() > 1e-4f ? Mathf.Atan2(-nose.X, -nose.Z) : _heading;
            if (!_headingSet) { _heading = want; _headingSet = true; }
            _heading = Mathf.LerpAngle(_heading, want, 1f - Mathf.Exp(-3f * dt));
            _orbitYaw -= look.X;
            _orbitPitch = Mathf.Clamp(_orbitPitch + look.Y, -80f, 80f);
            if (scroll != 0f) _followDistance = Mathf.Clamp(_followDistance * Mathf.Pow(0.85f, scroll), 20f, 5000f);
            var rot = new Quaternion(Vector3.Up, _heading + Mathf.DegToRad(_orbitYaw)) * new Quaternion(Vector3.Right, Mathf.DegToRad(-_orbitPitch));
            Cam.GlobalPosition = pos + rot * new Vector3(0f, 0f, _followDistance);
            Cam.Quaternion = rot.Normalized();
            Cam.Fov = 62f;
        }

        /// <summary>Straight down over the jets still flying, high enough to hold them all; the wheel zooms.</summary>
        private void TopCamera(float dt, float scroll)
        {
            DebriefPlayer.Framing(Picture, out var centre, out float radius);
            if (scroll != 0f) _topZoom = Mathf.Clamp(_topZoom * Mathf.Pow(0.85f, scroll), 0.2f, 5f);
            float half = Mathf.DegToRad(Cam.Fov * 0.5f);
            // The HUD covers the top 4% and bottom 17% of the screen: fit the jets in what is left, and centre them on it.
            float height = centre.Y + radius * 2.2f * _topZoom / Mathf.Tan(half);
            Vector3 c = centre.G() + new Vector3(0f, 0f, 0.13f * (height - centre.Y) * Mathf.Tan(half));
            if (!_topSet) { _topCentre = c; _topHeight = height; _topSet = true; }
            float k = 1f - Mathf.Exp(-2f * dt);
            _topCentre = _topCentre.Lerp(c, k);
            _topHeight = Mathf.Lerp(_topHeight, height, k);
            Cam.GlobalPosition = new Vector3(_topCentre.X, _topHeight, _topCentre.Z);
            Cam.Quaternion = new Quaternion(Vector3.Right, -Mathf.Pi / 2f); // -Z (the view) points down, north up
            Cam.Fov = 62f;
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
            _paths = new ImmediateMesh();
            _root.AddChild(new MeshInstance3D { Name = "Paths", Mesh = _paths, MaterialOverride = _pathMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            foreach (var j in d.Jets)
            {
                var view = new Node3D { Name = $"Jet {j.Id}" };
                var model = new Node3D { Name = "Model" };
                model.AddChild(new JetModel { Tint = Visuals.TeamColor(j.Team), Look = AircraftDefs.Get(j.Type).Look });
                view.AddChild(model);
                var label = new Label3D
                {
                    Text = j.Name, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0012f,
                    FontSize = 28, OutlineSize = 8, NoDepthTest = true, Modulate = Visuals.TeamColor(j.Team).Lightened(0.35f),
                    VerticalAlignment = VerticalAlignment.Bottom,
                };
                view.AddChild(label);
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
            _jetViews.Clear();
            _jetModels.Clear();
            _labels.Clear();
            _missiles.Clear();
            _killMarks.Clear();
        }

        /// <summary>How much bigger than life a thing far from the camera is drawn, so a jet a few km off is still a shape.</summary>
        private float Enlarge(Vector3 at, float perMetre) => Mathf.Max(1f, Cam.GlobalPosition.DistanceTo(at) * perMetre);

        private void Draw()
        {
            var p = Picture;
            float now = Player.Time;
            var camPos = Cam.GlobalPosition;
            _paths.ClearSurfaces();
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
                float scale = Enlarge(pos, 0.004f);
                _jetModels[i].Quaternion = s.Rotation.G();
                _jetModels[i].Scale = Vector3.One * scale;
                _labels[i].Position = new Vector3(0f, 6f * scale, 0f);

                Player.JetPath(i, now - DebriefPlayer.TrailSeconds, now, _path);
                if (_path.Count >= 2) { Begin(); Ribbon(_path, now, Visuals.TeamColor(Player.Debrief.Jets[i].Team), camPos, 0.004f, 2f); }
            }

            var seen = new HashSet<MissileTrack>();
            foreach (var (m, at) in p.Missiles)
            {
                seen.Add(m);
                if (!_missiles.TryGetValue(m, out var mv))
                {
                    mv = new Node3D { Name = $"Missile {m.Id}" };
                    Visuals.Part(Shape.Cube, mv, Vector3.Zero, new Vector3(0.4f, 0.4f, 3f), Colors.White, unshaded: true);
                    _root.AddChild(mv);
                    _missiles[m] = mv;
                }
                Vector3 pos = at.G();
                Vector3 ahead = Debrief.MissileAt(m, now * SimConfig.TickRate + 1).G() - pos;
                mv.Position = pos;
                mv.Quaternion = Conv.Look(ahead);
                mv.Scale = Vector3.One * Enlarge(pos, 0.006f);
                mv.Visible = true;
            }
            foreach (var kv in _missiles) if (!seen.Contains(kv.Key)) kv.Value.Visible = false;
            // Missile tracks fade like the jets' paths, so one that burst a moment ago still shows where it went.
            foreach (var m in Player.Debrief.MissileTracks)
            {
                if (m.LaunchTick > now * SimConfig.TickRate || m.EndTick < (now - DebriefPlayer.TrailSeconds) * SimConfig.TickRate) continue;
                DebriefPlayer.MissilePath(m, now - DebriefPlayer.TrailSeconds, now, _path);
                if (_path.Count >= 2) { Begin(); Ribbon(_path, now, new Color(0.95f, 0.95f, 0.95f), camPos, 0.0015f, 1f); }
            }
            if (Player.ShowMarkers) DrawEffects(now, camPos, Begin);
            else foreach (var mark in _killMarks.Values) mark.Visible = false;
            if (begun) _paths.SurfaceEnd();
        }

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
                    case DebriefEventKind.Flameout:
                    {
                        if (e.TargetId < 0 && e.ActorId < 0) break;
                        int j = e.ActorId >= 0 ? e.ActorId : e.TargetId;
                        if (j >= Picture.Jets.Length) break;
                        begin(); Disc(Picture.Jets[j].Position.G(), 6f + 10f * age, new Color(0.45f, 0.45f, 0.45f, 0.7f * (1f - age)), camPos, camBasis, 0.006f);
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
        private void Ribbon(List<(SVec3 Position, float Time)> pts, float now, Color colour, Vector3 camPos, float perMetre, float minWidth)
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
                float age = Mathf.Clamp((now - pts[i].Time) / DebriefPlayer.TrailSeconds, 0f, 1f);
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
