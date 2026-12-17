using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>Top-down command map. North (+Z) is up. Everyone gives orders only to themselves and their own bots.</summary>
    public partial class MapView : HudCanvas
    {
        public GameRoot Root;

        private World _world;
        private readonly List<Aircraft> _selected = new List<Aircraft>();
        private readonly List<Aircraft> _team = new List<Aircraft>();
        private readonly List<Vector2> _labels = new List<Vector2>();
        private Aircraft _primaryLast;
        private bool _wasOpen, _zoomed;
        private float _altitude = SimConfig.AltMid, _noteUntil;
        private string _note;

        private float _s = 1f, _ppm;
        private Rect2 _map, _panel, _zoomBtn;
        private readonly Rect2[] _altBtn = new Rect2[3];
        private Vector2 _centre; // world X, Z
        private TextStyle _label, _small, _big, _btn;

        private static readonly Color Friend = new Color(0.45f, 0.8f, 1f), Self = new Color(0.45f, 1f, 0.55f),
            Enemy = new Color(1f, 0.4f, 0.3f), Amber = new Color(1f, 0.8f, 0.3f), Grey = new Color(0.65f, 0.7f, 0.72f);
        private static readonly float[] Alts = { SimConfig.AltLow, SimConfig.AltMid, SimConfig.AltHigh };
        private static readonly string[] AltNames = { "LOW", "MID", "HIGH" };
        private const float GridStep = 5f * Conv.NauticalMile; // grid lines every 5 NM
        private const float AltStep = 500f / Conv.Feet; // the wheel's altitude step: 500 ft, as the map shows feet

        private static float Now => Time.GetTicksMsec() / 1000f;
        private static bool Flash => Now * 5f % 2f < 1f;
        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);
        private bool Open => Root != null && Root.World != null && Root.Player != null && Root.MapOpen && Root.Phase == Phase.Playing;
        private World Sim => Root.World;
        private Aircraft Me => Root.Player;
        private bool CanOrder(Aircraft a) => a != null && a.Alive && (a == Me || (a.Team == Me.Team && !a.IsPlayer));

        // -------------------------------------------------------------- input

        public void Tick()
        {
            bool open = Open;
            Visible = open;
            if (!open) { _wasOpen = false; return; }
            Refresh();
            Layout();
            if (_wasOpen && Input.MouseMode == Input.MouseModeEnum.Visible) HandleInput();
            _wasOpen = true;
            Refresh();
            TickWidgets();
        }

        private void Refresh()
        {
            if (_world != Sim) { _world = Sim; _selected.Clear(); _primaryLast = null; _zoomed = false; _note = null; }
            _team.Clear();
            foreach (var a in Sim.Aircraft) if (a.Team == Me.Team) _team.Add(a);
            _selected.RemoveAll(a => !CanOrder(a));
            if (_selected.Count == 0)
            {
                if (Me.Alive) _selected.Add(Me);
                else foreach (var a in _team) if (CanOrder(a)) { _selected.Add(a); break; }
            }
            var primary = _selected.Count > 0 ? _selected[0] : null;
            if (primary != null && (primary != _primaryLast || !_wasOpen))
                _altitude = primary.Order.Kind == OrderKind.MoveTo ? primary.Order.Point.Y
                    : Mathf.Clamp(Mathf.Round(primary.Altitude / AltStep) * AltStep, Order.MinAltitude, Order.MaxAltitude);
            _primaryLast = primary;
        }

        private void Layout()
        {
            _s = Mathf.Max(1f, H / 1080f);
            float top = 58 * _s, bottom = 34 * _s, pw = 320 * _s;
            _map = R(0, top, W - pw, H - top - bottom);
            _panel = R(W - pw, top, pw, H - top - bottom);
            _ppm = Mathf.Min(_map.Size.X, _map.Size.Y) * 0.5f / (SimConfig.ArenaRadius * 1.04f) * (_zoomed ? 3f : 1f);
            var f = _selected.Count > 0 ? _selected[0] : null;
            _centre = _zoomed && f != null ? new Vector2(f.Position.X, f.Position.Z) : Vector2.Zero;
            float x = _panel.Position.X + 10 * _s, y = _panel.Position.Y + 34 * _s, bw = (pw - 32 * _s) / 3f;
            for (int i = 0; i < 3; i++) _altBtn[i] = R(x + i * (bw + 6 * _s), y, bw, 40 * _s);
            _zoomBtn = R(x, y + 46 * _s, pw - 20 * _s, 28 * _s);
        }

        private Rect2 Row(int i) => R(_panel.Position.X + 8 * _s, _panel.Position.Y + (178 + i * 88) * _s, _panel.Size.X - 16 * _s, 82 * _s);
        private Vector2 ToMap(SVec3 p) => _map.GetCenter() + new Vector2(p.X - _centre.X, -(p.Z - _centre.Y)) * _ppm;
        private SVec3 ToWorld(Vector2 s)
        {
            var d = (s - _map.GetCenter()) / _ppm;
            return new SVec3(_centre.X + d.X, 0, _centre.Y - d.Y);
        }
        private static Vector2 Dir(SVec3 v) { var d = new Vector2(v.X, -v.Z); return d.LengthSquared() > 1e-6f ? d.Normalized() : Vector2.Up; }

        private void HandleInput()
        {
            float wheel = InputReader.Scroll();
            if (wheel != 0f) SetAltitude(Mathf.Round(_altitude / AltStep + wheel) * AltStep);
            if (InputReader.ActPressed(Bind.MapZoom)) { _zoomed = !_zoomed; Layout(); }
            if (!InputReader.MousePressed(0)) return;

            var mouse = GetLocalMousePosition();
            for (int i = 0; i < 3; i++) if (_altBtn[i].HasPoint(mouse)) { SetAltitude(Alts[i]); return; }
            if (_zoomBtn.HasPoint(mouse)) { _zoomed = !_zoomed; return; }

            Aircraft hit = null;
            if (_panel.HasPoint(mouse))
            {
                for (int i = 0; i < _team.Count; i++) if (_team[i].Alive && Row(i).HasPoint(mouse)) hit = _team[i];
                if (hit == null) return;
            }
            else if (!_map.HasPoint(mouse)) return;
            else
            {
                float best = 16 * _s;
                foreach (var a in _team)
                {
                    float d = ToMap(a.Position).DistanceTo(mouse);
                    if (a.Alive && d < best) { best = d; hit = a; }
                }
            }

            if (InputReader.ActHeld(Bind.MapSelect)) Select(hit);
            else if (hit != null) FollowAll(hit);
            else
            {
                var p = ToWorld(mouse);
                foreach (var a in _selected) Give(a, Order.MoveTo(p, _altitude));
            }
        }

        private void Select(Aircraft a)
        {
            if (a == null) { _selected.Clear(); return; } // Refresh() falls back to self
            if (!CanOrder(a)) { Note(a.Name + " takes no orders"); return; }
            if (_selected.Count == 1 && _selected[0] == Me && a != Me) _selected.Clear();
            if (!_selected.Remove(a)) _selected.Add(a);
        }

        private void FollowAll(Aircraft leader)
        {
            foreach (var a in _selected)
            {
                if (a == leader) { if (_selected.Count == 1) Note($"Can't follow itself. {InputReader.Prompt(Keybinds.Label(Bind.MapSelect) + "+click", Keybinds.PadLabel(Bind.MapSelect))} selects a jet."); continue; }
                if (OrderPilot.WouldCycle(Sim, a, leader.Id, out var link))
                {
                    // Hand over the lead: whoever follows this jet takes its waypoint.
                    if (!CanOrder(link)) { Note(link?.Name + " is following you"); continue; }
                    Give(link, a.Order.Kind == OrderKind.MoveTo ? a.Order : default);
                    if (OrderPilot.WouldCycle(Sim, a, leader.Id, out _)) continue;
                }
                Give(a, Order.Follow(leader.Id));
            }
        }

        private void SetAltitude(float alt)
        {
            _altitude = Mathf.Clamp(alt, Order.MinAltitude, Order.MaxAltitude);
            foreach (var a in _selected)
                if (a.Order.Kind == OrderKind.MoveTo) Give(a, Order.MoveTo(a.Order.Point, _altitude));
        }

        /// <summary>The only place orders change (a network client would send a request here).</summary>
        private void Give(Aircraft a, Order o) { if (CanOrder(a)) Root.GiveOrder(a, o); }
        private void Note(string s) { _note = s; _noteUntil = Now + 3f; }

        // ------------------------------------------------------------ drawing

        protected override void DrawUi()
        {
            if (!Open) return;
            Layout();
            int px(float v) => Mathf.RoundToInt(v * _s);
            _label = new TextStyle { Size = px(14), Color = Colors.White, Bold = true };
            _small = new TextStyle { Size = px(13), Color = Grey };
            _big = new TextStyle { Size = px(27), Color = Colors.White, Bold = true }.Centered();
            _btn = new TextStyle { Size = px(14), Color = Colors.White }.Centered();
            _labels.Clear();

            Fill(R(0, 0, W, H), new Color(0.02f, 0.05f, 0.07f, 0.97f));
            DrawGrid();
            foreach (var a in _team) if (a.Alive) DrawCone(a);
            foreach (var a in _team) if (a.Alive) DrawOrder(a);
            DrawEnemies();
            DrawMissiles();
            foreach (var a in _team) if (a.Alive) DrawFriend(a);
            DrawPanel();
            DrawTop();
            Fill(R(0, _map.End.Y, W, H - _map.End.Y), new Color(0.03f, 0.04f, 0.05f, 1f));
            Text(R(12 * _s, _map.End.Y + 7 * _s, W, 20 * _s),
                _note != null && Now < _noteUntil ? $"<color=#ffcc4d><b>{_note}</b></color>"
                : InputReader.UsingPad ? $"<b>Stick</b> cursor · <b>{Keybinds.PadLabel(Bind.Click)}</b> go there, or follow a teammate · <b>{Keybinds.PadLabel(Bind.MapSelect)}</b> select jet (empty = you) · <b>{Keybinds.PadLabel(Bind.ZoomIn)}/{Keybinds.PadLabel(Bind.ZoomOut)}</b> altitude · <b>{Keybinds.PadLabel(Bind.MapZoom)}</b> zoom · <b>{Keybinds.PadLabel(Bind.Map)}</b> fly"
                : $"<b>Click</b> go there · <b>click teammate</b> follow · <b>{Keybinds.Label(Bind.MapSelect)}+click</b> select jet (empty = you) · <b>Wheel</b> altitude · <b>{Keybinds.Label(Bind.MapZoom)}</b> zoom · <b>{Keybinds.Label(Bind.Map)}</b> fly", _small);
        }

        private void DrawGrid()
        {
            var o = ToMap(SVec3.Zero);
            var c = new Color(1, 1, 1, 0.07f);
            for (float g = -Mathf.Floor(SimConfig.ArenaRadius / GridStep) * GridStep; g <= SimConfig.ArenaRadius; g += GridStep)
            {
                DrawLine(ToMap(new SVec3(g, 0, -SimConfig.ArenaRadius)), ToMap(new SVec3(g, 0, SimConfig.ArenaRadius)), c, 1f);
                DrawLine(ToMap(new SVec3(-SimConfig.ArenaRadius, 0, g)), ToMap(new SVec3(SimConfig.ArenaRadius, 0, g)), c, 1f);
            }
            // The SAM ring (#113) at its radius now, and once it moves a faint circle where it stops.
            float ring = SimConfig.ArenaRadiusAt(Sim.Time);
            DrawArc(o, ring * _ppm, 0, Mathf.Tau, 128, new Color(1f, 0.35f, 0.25f, 0.6f), 2f, true);
            if (ring < SimConfig.ArenaRadius)
                DrawArc(o, SimConfig.ArenaRadiusAt(float.MaxValue) * _ppm, 0, Mathf.Tau, 96, new Color(1f, 0.35f, 0.25f, 0.2f), 1f, true);
            Text(R(_map.GetCenter().X - 30, _map.Position.Y + 2 * _s, 60, 18 * _s), "N", _btn);
            Text(R(_map.Position.X + 8 * _s, _map.Position.Y + 6 * _s, 200, 18 * _s), "grid 5 NM", _small);
        }

        private Color ColorOf(Aircraft a) => a == Me ? Self : Friend;

        private void DrawCone(Aircraft a)
        {
            const int n = 16;
            var pts = new Vector2[n + 2];
            pts[0] = ToMap(a.Position);
            float mid = Dir(a.Forward).Angle(), half = Mathf.DegToRad(SimConfig.RadarHalfAngle);
            for (int i = 0; i <= n; i++)
                pts[i + 1] = pts[0] + Vector2.FromAngle(mid + Mathf.Lerp(-half, half, i / (float)n)) * SimConfig.RadarRange * _ppm;
            var c = ColorOf(a);
            DrawColoredPolygon(pts, new Color(c, 0.05f));
            DrawPolyline(pts, new Color(c, 0.2f), 1f, true);
            if (_selected.Contains(a)) Circle(pts[0], SimConfig.VisualRange * _ppm, new Color(c, 0.2f), 1f);
        }

        private void DrawOrder(Aircraft a)
        {
            var c = new Color(ColorOf(a), _selected.Contains(a) ? 0.9f : 0.4f);
            var from = ToMap(a.Position);
            if (a.Order.Kind == OrderKind.MoveTo)
            {
                var to = ToMap(a.Order.Point);
                DrawDashedLine(from, to, c, 1.5f, 8 * _s);
                Diamond(to, 5 * _s, c);
                Circle(to, OrderPilot.OrbitRadius * _ppm, new Color(c, c.A * 0.4f), 1f);
                if (_selected.Contains(a)) Text(R(to.X + 10 * _s, to.Y - 8 * _s, 200, 18 * _s), Conv.Ft(a.Order.Point.Y), _small.With(c));
            }
            else if (a.Order.Kind == OrderKind.Follow && Sim.Get(a.Order.LeaderId) is { Alive: true } l)
                DrawDashedLine(from, ToMap(l.Position), c, 1.5f, 3 * _s);
        }

        /// <summary>Stacks labels of jets that are nearly on top of each other.</summary>
        private void Tag(Vector2 p, string text, Color c)
        {
            int k = 0;
            foreach (var q in _labels) if (q.DistanceTo(p) < 48 * _s) k++;
            _labels.Add(p);
            Text(R(p.X + 14 * _s, p.Y + (k * 17 - 9) * _s, 300, 18 * _s), text, _small.With(c));
        }

        private void Arrow(Vector2 p, Vector2 d, Color c, float size)
        {
            var n = new Vector2(-d.Y, d.X);
            DrawColoredPolygon(new[] { p + d * size, p - d * size * 0.8f + n * size * 0.7f, p - d * size * 0.8f - n * size * 0.7f }, c);
            DrawLine(p, p + d * size * 2.6f, c, 2f);
        }

        private void DrawFriend(Aircraft a)
        {
            var p = ToMap(a.Position);
            var c = ColorOf(a);
            Arrow(p, Dir(a.Forward), c, 9 * _s);
            if (_selected.Contains(a)) Circle(p, 15 * _s, Colors.White, 2f);
            string warn = "";
            if (a.Threat != null) { Circle(p, 21 * _s, Enemy, Flash ? 4f : 2f); warn = $" <color=#ff5540><b>MISSILE {Mathf.Min(a.ThreatTime, 99f):0}s</b></color>"; }
            Tag(p, $"{(a == Me ? "YOU" : a.Name)} {Conv.Ft(a.Altitude)} F{a.FuelFraction * 100f:0}%{warn}", c);
        }

        private void DrawEnemies()
        {
            HashSet<int> live = null;
            foreach (var a in _team) if (a.Alive) { live = a.KnownContacts; break; }
            foreach (var e in Sim.Aircraft)
            {
                if (!e.Alive || e.Team == Me.Team) continue;
                if (live != null && live.Contains(e.Id))
                {
                    var p = ToMap(e.Position);
                    Arrow(p, Dir(e.Forward), Enemy, 9 * _s);
                    Tag(p, $"{e.Def.Name} {Conv.Ft(e.Altitude)}", Enemy);
                }
                else if (Sim.Sweep[Me.Team].TryGetValue(e.Id, out var b))
                {
                    var c = new Color(Enemy, Mathf.Lerp(0.95f, 0.2f, Mathf.Clamp((Sim.Time - b.Time) / SimConfig.SweepMemory, 0f, 1f)));
                    var p = ToMap(b.Position);
                    Circle(p, 6 * _s, c, 2f);
                    DrawLine(p, p + Dir(b.Heading) * 24 * _s, c, 2f);
                    Tag(p, $"? {Sim.Time - b.Time:0}s", c);
                }
            }
        }

        private void DrawMissiles()
        {
            foreach (var m in Sim.Missiles)
            {
                var t = Sim.Get(m.TargetId);
                bool ours = m.Team == Me.Team;
                if (!m.Alive || (!ours && !m.Detected)) continue;
                var p = ToMap(m.Position);
                Color c = ours ? Colors.White : Enemy;
                DrawCircle(p, 3.5f * _s, m.Tracking ? c : new Color(c, 0.35f));
                if (!ours && m.Tracking && t != null) DrawLine(p, ToMap(t.Position), new Color(Enemy, 0.8f), 2f);
                else DrawLine(p, p - Dir(m.Direction) * 12 * _s, new Color(c, m.Tracking ? 0.6f : 0.25f), 1.5f);
            }
        }

        private string OrderText(Aircraft a)
        {
            switch (a.Order.Kind)
            {
                case OrderKind.MoveTo:
                    float d = SimMath.Flat(a.Order.Point - a.Position).Length();
                    return d < OrderPilot.OrbitRadius * 1.3f ? $"HOLDING, {Conv.Ft(a.Order.Point.Y)}"
                        : $"MOVE {Conv.Ft(a.Order.Point.Y)}, {(d - OrderPilot.OrbitRadius) / Mathf.Max(a.Speed, 50f):0} s";
                case OrderKind.Follow:
                    var l = Sim.Get(a.Order.LeaderId);
                    return l == null ? "FOLLOW" : $"FOLLOW {(l == Me ? "YOU" : l.Name)}, {Conv.Nm((l.Position - a.Position).Length())}";
            }
            return a == Me ? "NO ORDER: holding heading" : "FREE: hunting";
        }

        private void DrawPanel()
        {
            Fill(_panel, new Color(0.03f, 0.04f, 0.05f, 1f));
            float x = _panel.Position.X + 10 * _s, y = _panel.Position.Y;
            Text(R(x, y + 8 * _s, 280 * _s, 20 * _s), $"ALTITUDE  <color=#73ff8c>{Conv.Ft(_altitude)}</color>{(_altitude < SimConfig.SweepFloor ? "  hidden" : "")}", _label);
            for (int i = 0; i < 3; i++) Button(_altBtn[i], $"{AltNames[i]}\n{Conv.Ft(Alts[i])}", _btn, Mathf.Abs(_altitude - Alts[i]) < 1f);
            Button(_zoomBtn, _zoomed ? "Zoom 3x" : "Zoom 1x", _btn, _zoomed);
            Text(R(x, y + 116 * _s, 280 * _s, 20 * _s), $"Ground radar sweep in {Mathf.Max(0f, Sim.NextSweep - Sim.Time):0.0} s", _label);
            if (Me.Alive)
            {
                bool low = Me.Altitude < SimConfig.SweepFloor;
                Text(R(x, y + 138 * _s, 290 * _s, 20 * _s), low ? "YOU: hidden from ground radar" : $"YOU: visible to ground radar (over {Conv.Ft(SimConfig.SweepFloor)})", _small.With(low ? Self : Amber));
            }
            for (int i = 0; i < _team.Count; i++)
            {
                var a = _team[i];
                var r = Row(i);
                bool sel = _selected.Contains(a);
                Fill(r, sel ? new Color(0.12f, 0.24f, 0.18f) : new Color(0.08f, 0.09f, 0.11f));
                Box(r, sel ? Self : new Color(1, 1, 1, 0.15f), sel ? 2f : 1f);
                string who = a == Me ? "YOU" : a.Name;
                var t = R(r.Position.X + 8 * _s, r.Position.Y + 5 * _s, r.Size.X, r.Size.Y);
                if (!a.Alive) { Text(t, $"{who}  DOWN", _label.With(Grey)); continue; }
                string fuel = a.FuelFraction < SimConfig.BingoFraction ? "#ff5540" : "#ffffff";
                string hidden = a.Altitude < SimConfig.SweepFloor ? " <color=#73ff8c>hidden</color>" : "";
                Text(t, $"<color=#{ColorOf(a).ToHtml(false)}><b>{who}</b></color>\n{Conv.Ft(a.Altitude)} · {a.Speed * Conv.Knots:0} kt · <color={fuel}>fuel {a.FuelFraction * 100f:0}%</color>{hidden}\nmissiles {a.Missiles} · flares {a.Flares}\n<color=#ffcc4d>{OrderText(a)}</color>", _small);
            }
        }

        private void DrawTop()
        {
            var r = R(0, 0, W, _map.Position.Y);
            string text = "MAP"; Color bg = new Color(0.03f, 0.04f, 0.05f, 1f);
            float near = float.MaxValue;
            foreach (var id in Me.KnownContacts)
                if (Sim.Get(id) is { Alive: true } e) near = Mathf.Min(near, (e.Position - Me.Position).Length());

            if (!Me.Alive) text = "YOU ARE DOWN: you can still command your team";
            else if (Me.Threat != null)
            {
                text = $"MISSILE {Mathf.Min(Me.ThreatTime, 99f):0.0} s   {InputReader.Prompt(Bind.Map)}: fly, beam it, burner off, hold {InputReader.Prompt(Bind.Flares)} for flares";
                bg = Flash ? new Color(0.85f, 0.08f, 0.05f) : new Color(0.4f, 0f, 0f);
                Box(R(0, 0, W, H), bg, 10 * _s);
            }
            else if (Me.OutOfBoundsTime > 0f) { text = $"SAM: GET INSIDE THE RING  {SimConfig.OutOfBoundsKillTime - Me.OutOfBoundsTime:0}s"; bg = new Color(0.6f, 0.1f, 0f); }
            else if (near < SimConfig.MergeRange) { text = $"MERGE {Conv.Nm(near)}   {InputReader.Prompt(Bind.Map)}: fly"; bg = new Color(0.45f, 0.35f, 0f); }
            else if (Me.Fuel <= 0f) { text = "OUT OF FUEL"; bg = new Color(0.5f, 0.1f, 0f); }
            else if (Me.FuelFraction < SimConfig.BingoFraction) text = "BINGO FUEL";
            Fill(r, bg);
            Text(r, text, _big);
        }
    }
}
