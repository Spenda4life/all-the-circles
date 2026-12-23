using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Tactical situation display (owner's ask, 2026-12-13): the panel bottom right, heading up, own ship 80% of the way
    /// down so it shows far ahead and only a little behind. Friendlies: everything. Enemies a teammate's or our own sensors
    /// hold: everything (filled = we hold them ourselves, outline = a teammate does). Enemies only the ground radar saw: a
    /// single ping that fades. Missiles as on the old scope. The map key enlarges it over most of the screen (owner's ask,
    /// 2026-12-21; it replaced the full-screen map): the player keeps flying, and the gun button on a bandit designates it.
    /// On trial (owner's ask, 2026-12-23): drawn in the plane of the jet's nose and wings (<see cref="TsdJetPlane"/>), not over the ground.
    /// </summary>
    public partial class Hud
    {
        // Auto range: the top edge is 20, 10, 5 or 2.5 NM ahead (behind is a quarter of it), the tightest that still holds the
        // nearest enemy we hold. Nothing held, it looks the full 20 NM, which covers the other team at the start.
        private static readonly float[] TsdRanges = { 2.5f * Conv.NauticalMile, 5f * Conv.NauticalMile, 10f * Conv.NauticalMile, 20f * Conv.NauticalMile };
        // Range rings on each scale: whole or half miles, few enough to read at a glance (owner's ask, 2026-12-22: range is read here, not on the HUD).
        private static readonly float[] TsdRings = { 0.5f * Conv.NauticalMile, 1f * Conv.NauticalMile, 2f * Conv.NauticalMile, 5f * Conv.NauticalMile };
        private int _tsdRange = 3;
        private readonly List<Rect2> _tsdTags = new List<Rect2>();
        private readonly List<(Vector2 At, float Range, bool Designated, Color C)> _tsdOff = new List<(Vector2, float, bool, Color)>(); // enemies off the display
        private static readonly Color TsdFriend = new Color(0.45f, 0.8f, 1f), TsdEnemy = new Color(1f, 0.4f, 0.3f);
        private readonly List<Vector2> _tsdLine = new List<Vector2>();
        private Rect2 _tsdPlot;
        private Vector2 _tsdOwn;
        private float _tsdPpm;

        // ---- the jet's own plane
        /// <summary>
        /// Up the display is the nose and right is the right wing, at any pitch and bank; a mark's distance from own ship is its
        /// true range, so the rings still read it. False: the map seen from above, heading up. The TSD view key swaps them.
        /// </summary>
        public static bool TsdJetPlane = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--tsd=map") < 0;
        private const float TsdOutOfPlane = 0.5f;  // sine of 30°: farther than this above the canopy or below the belly, a mark says which
        private const float TsdSwing = Mathf.Tau;  // rad/s at most round the display: one crossing overhead goes from ahead to behind in a blink
        private readonly Dictionary<int, (float Angle, ulong Frame)> _tsdAngles = new Dictionary<int, (float, ulong)>();
        private int _tsdCentre = -1;

        // ---- enlarged
        private const float TsdPickRadius = 45f; // px at 1080p from the cursor to a bandit: generous, for the controller's cursor
        private int _tsdZoom = -1;               // the scale the wheel picked, or -1: the tightest that holds every enemy we hold
        /// <summary><see cref="_tsdZoom"/>, for the recording.</summary>
        public int TsdZoom => _tsdZoom;
        private int _tsdHover = -1;              // the bandit under the cursor
        private bool _tsdClick;                  // the gun button (free here: the gun is off) was pressed
        private readonly List<(int Id, Vector2 At)> _tsdPicks = new List<(int, Vector2)>();

        /// <summary>The wheel or D-pad steps the large TSD's range. Closing it goes back to the automatic one.</summary>
        private void TickTsd()
        {
            // In the debrief the key alone: the controller's button steps forward there.
            if (InputReader.ActPressed(Bind.TsdView) && (Root.Phase == Phase.Playing || Root.Phase == Phase.Debrief && !InputReader.UsingPad)) { TsdJetPlane = !TsdJetPlane; _tsdAngles.Clear(); }
            if (!Root.TsdLarge) { _tsdZoom = _tsdHover = -1; _tsdClick = false; return; }
            float wheel = Root.Phase == Phase.Playing ? InputReader.Scroll() : 0f;
            _tsdClick = Root.Phase == Phase.Playing && InputReader.ActPressed(Bind.Gun);
            if (wheel != 0f) _tsdZoom = Mathf.Clamp(_tsdRange - Mathf.Sign(wheel), 0, TsdRanges.Length - 1);
        }

        /// <summary>The scale that holds every enemy we hold on the large display; steps in only when they fit with room to spare.</summary>
        private int TsdFitAll(World w, Aircraft me, float down)
        {
            for (int i = 0; i < TsdRanges.Length; i++)
            {
                float ppm = _tsdPlot.Size.Y * down / TsdRanges[i], room = i < _tsdRange ? 0.75f : 0.95f;
                bool any = false, fits = true;
                foreach (var id in me.KnownContacts)
                {
                    var e = w.Get(id);
                    if (e == null || !e.Alive) continue;
                    any = true;
                    var at = TsdPlace(me, e.Position - me.Position);
                    float fwd = -at.Y, right = at.X;
                    fits &= Mathf.Abs(right) * ppm < _tsdPlot.Size.X * 0.5f * room
                        && fwd * ppm < _tsdPlot.Size.Y * down * room && -fwd * ppm < _tsdPlot.Size.Y * (1f - down) * room;
                }
                if (any && fits) return i;
            }
            return TsdRanges.Length - 1;
        }

        /// <summary>
        /// The jet a spectator's TSD is centred on: the one watched, or while that is an enemy a team-mate still flying. Centred
        /// on an enemy it would tell someone shot down where he is, which his team may not know. Null with no team-mate left. In a
        /// free-for-all there is no team to tell, so it is the jet watched.
        /// </summary>
        private Aircraft TsdSpectated(World w)
        {
            var st = Root.SpectateTarget;
            int team = Root.Player.Team;
            return st == null || st.Team == team || w.FreeForAll ? st : w.Aircraft.Find(a => a.Alive && a.Team == team);
        }

        /// <summary>Centred on <paramref name="me"/>: the player's jet, or for a spectator one of his team (<see cref="TsdSpectated"/>).</summary>
        private void DrawTsd(World w, Aircraft me)
        {
            bool flying = me == _view.Me;
            bool large = _view.TsdLarge;
            // Large: under the heading tape and own numbers, above the weapon counts and the threat arc. Marks grow with it; own ship sits higher, so
            // there is more to see (and pick) behind.
            float z = large ? 1.6f : 1f, down = large ? 0.7f : 0.8f;
            var text = large ? _label : _small;
            float sw = large ? W * 0.8f : 340 * _scale, sh = large ? H - 240 * _scale : 430 * _scale, head = 22 * _scale, foot = 22 * _scale; // the foot holds the sweep or key line, so no mark hides under it
            var rect = large ? R((W - sw) / 2f, 142 * _scale, sw, sh) : R(W - sw - 20 * _scale, H - sh - 20 * _scale, sw, sh);
            var line = new Color(0.4f, 1f, 0.5f, 0.4f);
            Fill(rect, new Color(0, 0.06f, 0.02f, large ? 0.72f : 0.6f)); // the horizon still shows through
            Box(rect, new Color(0.4f, 1f, 0.5f, 0.6f), 1);
            _tsdPlot = R(rect.Position.X + 2, rect.Position.Y + head, sw - 4, sh - head - foot);
            _tsdOwn = new Vector2(_tsdPlot.GetCenter().X, _tsdPlot.Position.Y + _tsdPlot.Size.Y * down);
            if (_view.Jumped || me.Id != _tsdCentre) _tsdAngles.Clear();
            _tsdCentre = me.Id;
            float near = float.MaxValue;
            foreach (var id in me.KnownContacts)
            {
                var e = w.Get(id);
                if (e != null && e.Alive) near = Mathf.Min(near, TsdRange(e.Position - me.Position));
            }
            if (large) _tsdRange = _view.TsdZoom >= 0 ? _view.TsdZoom : TsdFitAll(w, me, down);
            // Hysteresis, so it doesn't flick between scales at a boundary: out at 85% of the range, in at 60% of the smaller one.
            while (!large && _tsdRange < TsdRanges.Length - 1 && near > TsdRanges[_tsdRange] * 0.85f) _tsdRange++;
            while (!large && _tsdRange > 0 && near < TsdRanges[_tsdRange - 1] * 0.6f) _tsdRange--;
            float ahead = TsdRanges[_tsdRange], ring = TsdRings[_tsdRange];
            _tsdPpm = _tsdPlot.Size.Y * down / ahead;
            _tsdTags.Clear();
            _tsdPicks.Clear();
            _tsdOff.Clear();

            Text(R(rect.Position.X + 6 * _scale, rect.Position.Y + 3 * _scale, sw, 18 * _scale), $"TSD  {ahead / Conv.NauticalMile:0.#} NM  ·  {(TsdJetPlane ? "JET" : "MAP")}{(flying ? "" : $"  ·  {me.Name}")}", _small);
            if (!me.RadarOn && SimConfig.RadarWarning)
                Text(R(rect.End.X - 90 * _scale, rect.Position.Y + 3 * _scale, 84 * _scale, 18 * _scale), "RDR OFF", _small.With(Amber));
            DrawSweepLine(w, me, large ? R(rect.End.X - 310 * _scale, rect.Position.Y + 3 * _scale, 300 * _scale, 18 * _scale) // clear of the warnings down the middle
                : R(rect.Position.X, rect.End.Y - 20 * _scale, sw, 18 * _scale));

            if (large && !flying)
                Text(R(rect.Position.X, rect.End.Y - 22 * _scale, sw, 18 * _scale), InputReader.UsingPad
                    ? $"{Keybinds.PadLabel(Bind.ZoomIn)}/{Keybinds.PadLabel(Bind.ZoomOut)}: zoom · {Keybinds.PadLabel(Bind.Map)}: close"
                    : $"Wheel: zoom · {Keybinds.Label(Bind.Map)}: close", _small.Centered());
            else if (large && _view.Live) // along the bottom: the warnings come down over the top
                Text(R(rect.Position.X, rect.End.Y - 22 * _scale, sw, 18 * _scale), InputReader.UsingPad
                    ? $"{Keybinds.LookStickName}: cursor · {Keybinds.PadLabel(Bind.Gun)}: designate · {Keybinds.PadLabel(Bind.NextTarget)}: next target · {Keybinds.PadLabel(Bind.ZoomIn)}/{Keybinds.PadLabel(Bind.ZoomOut)}: zoom · {Keybinds.PadLabel(Bind.Map)}: close"
                    : $"{Keybinds.Label(Bind.Gun)}: designate · {Keybinds.Label(Bind.NextTarget)}: next target · Wheel: zoom · {Keybinds.Label(Bind.Map)}: close", _small.Centered());

            // Range rings round own ship, each labelled ahead in the plain style the owner asked to keep (2026-12-22); the corner
            // gives the unit. Then the radar's cone and reach.
            int rings = Mathf.CeilToInt(ahead / ring - 0.01f) - 1; // not one on the top edge: no room for its label
            for (int i = 1; i <= rings; i++)
            {
                float r = ring * i;
                TsdRing(r, new Color(line, 0.3f));
                var at = _tsdOwn + new Vector2(0, -r * _tsdPpm);
                Text(R(at.X + 3 * _scale, at.Y - 15 * _scale, 60 * _scale, 14 * _scale), $"{r / Conv.NauticalMile:0.#}", text.With(new Color(HudGreen, 0.6f)));
            }
            float half = Mathf.DegToRad(SimConfig.RadarHalfAngle), reach = SimConfig.RadarRange * _tsdPpm;
            var radar = me.RadarOn || !SimConfig.RadarWarning ? line : new Color(line, 0.12f);
            // Sampled finely, sides too, so the clip to the display cuts it where it leaves.
            _tsdLine.Clear();
            Vector2 left = Vector2.FromAngle(-Mathf.Pi / 2f - half), rightEdge = Vector2.FromAngle(-Mathf.Pi / 2f + half);
            for (int i = 0; i < 32; i++) _tsdLine.Add(_tsdOwn + left * reach * i / 32f);
            for (int i = 0; i <= 32; i++) _tsdLine.Add(_tsdOwn + Vector2.FromAngle(-Mathf.Pi / 2f - half + 2f * half * i / 32) * reach);
            for (int i = 31; i >= 0; i--) _tsdLine.Add(_tsdOwn + rightEdge * reach * i / 32f);
            TsdPolyline(radar, 1f);

            // The arena edge (the SAM ring as it closes).
            TsdArena(me, SimConfig.ArenaRadiusAt(w.Time), new Color(Amber, 0.55f), 2f);

            // Enemies only the ground radar saw: a ping where it saw them, fading as it ages. No type, height or track.
            foreach (var e in w.Aircraft)
            {
                if (!e.Alive || e.Team == me.Team || me.KnownContacts.Contains(me.ContactId(e.Id))) continue;
                if (!w.Sweep[me.Team].TryGetValue(e.Id, out var b)) continue;
                float age = Mathf.Clamp((w.Time - b.Time) / SimConfig.SweepMemory, 0f, 1f);
                var c = new Color(w.FreeForAll ? Visuals.TeamColor(e.Team) : TsdEnemy, Mathf.Lerp(0.9f, 0.15f, age));
                var seen = new SVec3(b.Position.X, me.Position.Y, b.Position.Z); // the ground radar gives no height: taken as ours
                if (!TsdPoint(me, seen, e.Id, out var p)) { Circle(p, 4 * z * _scale, c, 1.5f); continue; } // off the display: on its edge
                DrawCircle(p, 4 * z * _scale, c);
                Circle(p, 8 * z * _scale, new Color(c, c.A * 0.5f), 1f);
                TsdAboveBelow(me, seen, p, z, c, 0f);
            }

            // Friendlies and the enemies we hold: type or name, height (thousands of feet), airspeed (kt) and a heading line.
            // Enemies first, so theirs are the tags that get the room when jets bunch up.
            for (int pass = 0; pass < 2; pass++)
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == me) continue;
                bool friend = a.Team == me.Team;
                if (friend != (pass == 1)) continue;
                if (!friend && !me.KnownContacts.Contains(a.Id)) continue;
                bool inside = TsdPoint(me, a.Position, a.Id, out var p);
                if (!friend && large) _tsdPicks.Add((a.Id, p));
                if (a.Id == _view.DesignatedId || a.Id == _tsdHover) TsdBrackets(p, 13 * z * _scale, a.Id == _view.DesignatedId ? Designator : new Color(Designator, 0.45f));
                Color c = friend ? TsdFriend : w.FreeForAll ? Visuals.TeamColor(a.Team) : TsdEnemy; // every jet its own colour: who is who
                if (!inside)
                {
                    // Off the display: a hollow mark on the edge toward them, so you always know where they are. No ring reads an
                    // enemy's range there, so it is written below (one right behind is soon off a close scale).
                    Circle(p, 4 * z * _scale, c, 1.5f);
                    if (!friend) TsdAboveBelow(me, a.Position, p, z, c, 0f);
                    if (!friend) _tsdOff.Add((p, TsdRange(a.Position - me.Position), a.Id == _view.DesignatedId, c));
                    continue;
                }
                var dir = TsdHeading(me, a.Forward, out float shown);
                float s = 5 * z * _scale;
                if (friend) Circle(p, s, c, 2f);
                else if (me.OwnContacts.Contains(a.Id)) TsdHostile(p, s, c, true);
                else TsdHostile(p, s, c, false);
                DrawLine(p + dir * s, p + dir * (s + 14 * shown * z * _scale), c, 2f, true);
                TsdAboveBelow(me, a.Position, p, z, c, dir.Y * shown);

                // Text only on the designated enemy, and the one under the cursor (owner's ask, 2026-12-21: the tags piled up in a fight); a teammate with a
                // missile on him still flashes MSL.
                bool designated = a.Id == _view.DesignatedId;
                bool msl = friend && a.Threat != null;
                bool full = designated || a.Id == _tsdHover;
                if (!full && !msl) continue;
                string alt = $"{a.Altitude * Conv.Feet / 1000f:0.0}k";
                string first = friend || w.FreeForAll ? a.Name : a.Def.Name;
                if (friend && a.Threat != null) first += Mathf.PosMod(Now, 0.5f) < 0.3f ? "  <color=#ff5540>MSL</color>" : "";
                // Tags sit right of the mark; near the right edge they move to its left.
                var tag = R(p.X + 16 * z * _scale, p.Y - 14 * z * _scale, 100 * z * _scale, 14 * z * _scale);
                if (tag.End.X > _tsdPlot.End.X) tag.Position = new Vector2(p.X - 116 * z * _scale, tag.Position.Y);
                // Jets close together (a formation, the merge): stack the tags rather than print over each other.
                tag.Size = new Vector2(tag.Size.X, 27 * z * _scale);
                float y0 = tag.Position.Y;
                for (int k = 0; k < 6 && _tsdTags.Exists(t => t.Intersects(tag.Grow(-1))); k++) tag.Position += new Vector2(0, 28 * z * _scale);
                if (tag.End.Y > _tsdPlot.End.Y) continue; // no room left for it: the mark alone
                if (tag.Position.Y != y0) DrawLine(p, new Vector2(tag.Position.X < p.X ? tag.End.X : tag.Position.X, tag.Position.Y + 7 * z * _scale), new Color(c, 0.4f), 1f, true);
                _tsdTags.Add(tag);
                var st = text.With(c);
                Text(tag, first, st);
                if (full) Text(R(tag.Position.X, tag.Position.Y + 13 * z * _scale, tag.Size.X, 14 * z * _scale), $"{alt}  {a.Speed * Conv.Knots:0}", st);
            }

            // The ranges of the enemies off the display, beside their marks, once every mark is down so none lands on a number.
            _tsdOff.Sort((x, y) => x.Designated != y.Designated ? (x.Designated ? -1 : 1) : x.Range.CompareTo(y.Range));
            foreach (var (at, range, designated, c) in _tsdOff)
            {
                float gap = 8 * z * _scale, tw = 50 * z * _scale, th = 16 * z * _scale;
                float side = at.X + gap * 3 + tw > _tsdPlot.End.X ? -1f : 1f, x = at.X;
                // Past the marks beside this one: a pair off the edge sits almost on one spot.
                for (int k = 0; k < _tsdOff.Count; k++)
                    foreach (var o2 in _tsdOff)
                        if (Mathf.Abs(o2.At.Y - at.Y) < gap * 1.5f && (o2.At.X - x) * side > 0f && (o2.At.X - x) * side < gap + tw) x = o2.At.X;
                var box = R(side > 0f ? x + gap : x - gap - tw, Mathf.Min(at.Y - th / 2f, _tsdPlot.End.Y - th), tw, th);
                if (!designated && _tsdTags.Exists(t => t.Intersects(box))) continue; // jets together off the edge: the nearest's does for all
                _tsdTags.Add(box);
                Text(box, Conv.Nm(range), text.With(designated ? Designator : c));
            }

            // Missiles: a dash pointing where it flies. One homing on us flashes, with a line to us; off the display it sits on the edge.
            foreach (var m in w.Missiles)
            {
                if (!m.Alive || (m.Team != me.Team && !m.Detected)) continue; // an unseen shot stays unseen
                bool onMe = m.Homing(me.Id);
                if (!TsdPoint(me, m.Position, -1 - m.Id, out var at) && !onMe) continue;
                var dir = TsdHeading(me, m.Direction, out _);
                Color c = onMe ? Warn : m.Team == me.Team ? Colors.White : Amber;
                if (!m.Tracking) c = new Color(c, 0.35f);
                if (onMe)
                {
                    DrawLine(_tsdOwn, at, new Color(Warn, 0.35f), 1f);
                    if (Mathf.PosMod(Now, 0.3f) < 0.2f) Circle(at, 7 * z * _scale, Warn, 2f);
                }
                DrawLine(at - dir * 5 * z * _scale, at + dir * 5 * z * _scale, c, 2.5f * z * _scale, true);
            }

            // Own ship last, on top.
            float o = 7 * z * _scale;
            DrawColoredPolygon(new[] { _tsdOwn + new Vector2(0, -o * 1.4f), _tsdOwn + new Vector2(o, o), _tsdOwn + new Vector2(0, o * 0.4f), _tsdOwn + new Vector2(-o, o) }, HudGreen);

            _tsdHover = -1;
            if (!large || !flying || !_view.Live || Root.Phase != Phase.Playing || !Hover(rect, out var mouse)) return;
            float best = TsdPickRadius * _scale;
            foreach (var (id, at) in _tsdPicks)
                if (at.DistanceTo(mouse) is var d && d < best) { best = d; _tsdHover = id; }
            if (_tsdHover >= 0 && _tsdClick) Root.PickTarget(_tsdHover);
            _tsdClick = false;
        }

        /// <summary>
        /// The ground radar's countdown, and whether it will show us: green under its floor, with the height to get under while
        /// above it (owner's ask, 2026-12-22: players must know whether to fly high or low).
        /// </summary>
        private void DrawSweepLine(World w, Aircraft me, Rect2 at)
        {
            string floor = $"{Mathf.Round(SimConfig.SweepFloor * Conv.Feet / 100f) * 100f:#,0} ft";
            bool seen = World.OnSweep(me);
            Text(at, $"SWEEP {Mathf.CeilToInt(w.UntilSweep)} s  ·  {(seen ? $"SEEN ABOVE {floor}" : "HIDDEN")}", _small.Centered().With(seen ? Amber : HudGreen));
        }

        /// <summary>Corner brackets, the designation's mark (as round its ring on the HUD).</summary>
        private void TsdBrackets(Vector2 p, float b, Color c)
        {
            float l = b * 0.45f;
            foreach (var (sx, sy) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
            {
                var corner = p + new Vector2(sx * b, sy * b);
                DrawPolyline(new[] { corner - new Vector2(0, sy * l), corner, corner - new Vector2(sx * l, 0) }, c, 2f * _scale);
            }
        }

        /// <summary>The range the rings read: the true one in the jet's plane, over the ground on the map.</summary>
        private static float TsdRange(SVec3 rel) => (TsdJetPlane ? rel : SimMath.Flat(rel)).Length();

        /// <summary>
        /// Metres from own ship on the display, y down. In the jet's plane: the direction as seen square onto the nose and wings, at the true
        /// range. Dropped straight onto the plane instead, a jet over the canopy (across the circle) would read as on top of us.
        /// </summary>
        private static Vector2 TsdPlace(Aircraft me, SVec3 rel)
        {
            if (!TsdJetPlane)
            {
                Relative(me, SimMath.Flat(rel), out var fwd, out var right);
                return new Vector2(right, -fwd);
            }
            var flat = new Vector2(SVec3.Dot(rel, me.Body.Right), -SVec3.Dot(rel, me.Forward));
            return flat.LengthSquared() > 1e-6f ? flat.Normalized() * rel.Length() : new Vector2(0, -rel.Length());
        }

        /// <summary>Which way something points on the display. <paramref name="shown"/>: how much of it lies in the plane, so a short line is a jet going up or down through it.</summary>
        private static Vector2 TsdHeading(Aircraft me, SVec3 forward, out float shown)
        {
            var d = TsdJetPlane ? new Vector2(SVec3.Dot(forward, me.Body.Right), -SVec3.Dot(forward, me.Forward)) : TsdPlace(me, forward);
            shown = TsdJetPlane ? Mathf.Min(d.Length(), 1f) : 1f;
            return d.LengthSquared() > 1e-6f ? d.Normalized() : Vector2.Up;
        }

        /// <summary>A small arrowhead over a mark well above the canopy, or under one well below the belly. Only in the jet's plane.
        /// <paramref name="line"/>: how far down the display (-1 to 1) the mark's heading line runs, which it stands clear of.</summary>
        private void TsdAboveBelow(Aircraft me, SVec3 world, Vector2 p, float z, Color c, float line)
        {
            if (!TsdJetPlane) return;
            var rel = world - me.Position;
            float up = SVec3.Dot(SimMath.SafeNormalize(rel, me.Forward), me.Body.Up);
            if (Mathf.Abs(up) < TsdOutOfPlane) return;
            float s = 4 * z * _scale, y = up > 0f ? -1f : 1f;
            var at = p + new Vector2(0, y * (10 + 14 * Mathf.Max(0f, line * y)) * z * _scale);
            DrawPolyline(new[] { at + new Vector2(-s, 0), at + new Vector2(0, y * s), at + new Vector2(s, 0) }, c, 2f * _scale, true);
        }

        /// <summary>
        /// Where a world point sits on the display. False when it is off it; then the point is clamped to the edge.
        /// <paramref name="key"/> is whose mark it is. In the jet's plane its direction means little when it is nearly straight above or
        /// below and flips as it crosses, so there it swings round at a limited rate, slower the nearer it is to straight up.
        /// </summary>
        private bool TsdPoint(Aircraft me, SVec3 world, int key, out Vector2 p)
        {
            var rel = world - me.Position;
            var place = TsdPlace(me, rel);
            if (TsdJetPlane)
            {
                float angle = place.Angle();
                ulong frame = Engine.GetProcessFrames();
                if (_tsdAngles.TryGetValue(key, out var was) && was.Frame + 1 >= frame)
                {
                    float up = SVec3.Dot(SimMath.SafeNormalize(rel, me.Forward), me.Body.Up), level = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                    float most = TsdSwing * Mathf.Clamp(level / 0.35f, 0.25f, 1f) * (float)GetProcessDeltaTime();
                    angle = was.Angle + Mathf.Clamp(Mathf.AngleDifference(was.Angle, angle), -most, most);
                }
                _tsdAngles[key] = (angle, frame);
                place = Vector2.FromAngle(angle) * place.Length();
            }
            p = _tsdOwn + place * _tsdPpm;
            var inner = _tsdPlot.Grow(-6 * _scale);
            if (inner.HasPoint(p)) return true;
            // Clamp along the line from own ship, so the edge mark points the right way.
            var d = p - _tsdOwn;
            float t = 1f;
            if (d.X > 0) t = Mathf.Min(t, (inner.End.X - _tsdOwn.X) / d.X);
            if (d.X < 0) t = Mathf.Min(t, (inner.Position.X - _tsdOwn.X) / d.X);
            if (d.Y > 0) t = Mathf.Min(t, (inner.End.Y - _tsdOwn.Y) / d.Y);
            if (d.Y < 0) t = Mathf.Min(t, (inner.Position.Y - _tsdOwn.Y) / d.Y);
            p = _tsdOwn + d * t;
            return false;
        }

        /// <summary>A range ring round own ship, drawn only where it is on the display.</summary>
        private void TsdRing(float radius, Color c)
        {
            const int n = 120;
            _tsdLine.Clear();
            for (int i = 0; i <= n; i++) _tsdLine.Add(_tsdOwn + Vector2.FromAngle(Mathf.Tau * i / n) * radius * _tsdPpm);
            TsdPolyline(c, 1f);
        }

        /// <summary>
        /// The arena's edge, a wall straight up and down round the middle of the map, drawn only where it is on the display. In the jet's
        /// plane it is the line where that plane cuts the wall, so it stands at the true distance to fly in each direction, and leaves
        /// the display when the nose points at the ground or the sky.
        /// </summary>
        private void TsdArena(Aircraft me, float radius, Color c, float width)
        {
            const int n = 360;
            var up = me.Body.Up;
            float tilt = Mathf.Abs(up.Y) < 1e-3f ? 1e-3f : up.Y; // wings vertical or nose straight down: the cut runs off to the far distance
            Vector2 last = default;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Tau * i / n;
                var rel = SimMath.Flat(new SVec3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius) - me.Position);
                if (TsdJetPlane) rel.Y = -(rel.X * up.X + rel.Z * up.Z) / tilt;
                var p = _tsdOwn + TsdPlace(me, rel) * _tsdPpm;
                if (i > 0 && TsdClip(ref last, p, out var end)) DrawLine(last, end, c, width, true);
                last = p;
            }
        }

        /// <summary>Cuts a line to the part on the display; false when none of it is.</summary>
        private bool TsdClip(ref Vector2 from, Vector2 to, out Vector2 end)
        {
            Vector2 d = to - from, lo = _tsdPlot.Position - from, hi = _tsdPlot.End - from;
            float t0 = 0f, t1 = 1f;
            end = to;
            for (int k = 0; k < 2; k++)
            {
                if (Mathf.Abs(d[k]) < 1e-6f) { if (lo[k] > 0f || hi[k] < 0f) return false; continue; }
                float a = lo[k] / d[k], b = hi[k] / d[k];
                t0 = Mathf.Max(t0, Mathf.Min(a, b));
                t1 = Mathf.Min(t1, Mathf.Max(a, b));
            }
            if (t0 >= t1) return false;
            end = from + d * t1;
            from += d * t0;
            return true;
        }

        /// <summary>Draws <see cref="_tsdLine"/> (screen points, finely spaced) only where it is on the display.</summary>
        private void TsdPolyline(Color c, float width)
        {
            var run = new List<Vector2>();
            foreach (var p in _tsdLine)
            {
                if (_tsdPlot.HasPoint(p)) { run.Add(p); continue; }
                if (run.Count > 1) DrawPolyline(run.ToArray(), c, width, true);
                run.Clear();
            }
            if (run.Count > 1) DrawPolyline(run.ToArray(), c, width, true);
        }

        /// <summary>Hostile mark (a diamond, as on a real TSD): filled when our own sensors hold it, outline when a teammate's do.</summary>
        private void TsdHostile(Vector2 p, float s, Color c, bool own)
        {
            float d = s * 1.3f;
            var pts = new[] { p + new Vector2(0, -d), p + new Vector2(d, 0), p + new Vector2(0, d), p + new Vector2(-d, 0) };
            if (own) DrawColoredPolygon(pts, c);
            else DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, c, 2f, true);
        }
    }
}
