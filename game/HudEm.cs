using System;
using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The energy-maneuverability diagram (<see cref="EmDiagram"/>): turn rate against airspeed with the lift limit, the g
    /// limit, the sustained turn (Ps = 0), the corner and, in the background, lines of constant g and constant radius. On the
    /// menu for the picked jet; in the debrief for the followed jet, with a mark where it is now.
    /// </summary>
    public partial class Hud
    {
        private const float Knots = 1.94384f;
        private static readonly float[] EmRadii = { 0.15f * Conv.NauticalMile, 0.25f * Conv.NauticalMile, 0.5f * Conv.NauticalMile, Conv.NauticalMile }; // dashed radius lines
        private static readonly float[] EmGs = { 2f, 4f, 6f, 8f }; // solid background g lines
        private static readonly Color LiftColour = new Color(0.45f, 0.75f, 1f);
        private static readonly Color GColour = new Color(1f, 0.45f, 0.35f);
        private readonly List<Vector2> _emLine = new List<Vector2>();
        private readonly EmDiagram _menuEm = new EmDiagram();
        private readonly EmDiagram _debriefEm = new EmDiagram();
        private readonly List<Vector2> _emTrail = new List<Vector2>();

        /// <summary>A jet's place on its diagram: speed (m/s), level-turn rate (rad/s) from its g, the last few seconds behind it.</summary>
        private struct EmMark
        {
            public float Speed, Rate, G, Ps;
            public Color Colour;
            public List<Vector2> Trail; // (speed, rate) pairs, oldest first
        }

        private const float JetTileHeight = 152f;

        /// <summary>The jet buttons, one per jet type: its shape from above, both to one scale, over its name.</summary>
        private void DrawJetButtons(float x, float y, float w)
        {
            float gap = 8 * _scale, tw = (w - gap) / AircraftDefs.All.Count, h = JetTileHeight * _scale;
            for (int i = 0; i < AircraftDefs.All.Count; i++)
            {
                var def = AircraftDefs.All[i];
                var r = R(x + i * (tw + gap), y, tw, h);
                bool picked = Root.PlayerJet == def.Type;
                if (Button(r, "", _buttonCenter, picked)) Root.PlayerJet = def.Type;
                DrawJetOutline(def.Look == JetLook.F16Model ? JetOutlines.F16 : JetOutlines.SuperHornet,
                    new Vector2(r.GetCenter().X, r.Position.Y + 64 * _scale), 6.2f * _scale, picked ? Colors.White : new Color(0.75f, 0.8f, 0.85f));
                Text(R(r.Position.X, r.End.Y - 28 * _scale, tw, 24 * _scale), $"<b>{def.Name}</b>", _buttonCenter);
            }
        }

        /// <summary>A jet from above, nose up, its middle at <paramref name="at"/>.</summary>
        private void DrawJetOutline(int[][] loops, Vector2 at, float pixelsPerMetre, Color c)
        {
            for (int n = 0; n < loops.Length; n++)
            {
                var pts = new Vector2[loops[n].Length / 2 + 1];
                for (int i = 0; i < pts.Length - 1; i++) pts[i] = at + new Vector2(loops[n][i * 2], loops[n][i * 2 + 1]) * (pixelsPerMetre / 100f);
                pts[^1] = pts[0];
                if (n == 0) DrawColoredPolygon(pts[..^1], new Color(c, 0.16f));
                DrawPolyline(pts, n == 0 ? c : new Color(c, 0.45f), (n == 0 ? 1.6f : 1f) * _scale, true);
            }
        }

        /// <summary>The picked jet's diagram, as it starts a match.</summary>
        private void DrawMenuEm(Rect2 r)
        {
            var picked = AircraftDefs.Get(Root.PlayerJet);
            var jet = new Aircraft(0, 0, picked); // a scratch one, at the start height with full weapons
            jet.UpdateStores();
            jet.Body.Position = new System.Numerics.Vector3(0f, SimConfig.SpawnAltitude, 0f);
            EmDiagram.For(jet.Body, _menuEm);
            DrawEmDiagram(r, _menuEm, $"<color=white>{picked.Name}</color>  <color=#aaaaaa>EM diagram</color>", null);
        }

        /// <summary>The lobby's: the jet buttons with the picked jet's diagram under them.</summary>
        private void DrawJetChoice(float x, float y, float w, float diagramHeight)
        {
            DrawJetButtons(x, y, w);
            y += (JetTileHeight + 8) * _scale;
            DrawMenuEm(R(x, y, w, diagramHeight));
        }

        /// <summary>The followed jet's diagram, with where it is now and its last seconds. Returns the box drawn (empty: none).</summary>
        private Rect2 DrawDebriefEm(DebriefScreen screen, DebriefPlayer p, Rect2 area)
        {
            if (p.FollowJet < 0 || screen.Picture == null) return new Rect2();
            var d = p.Debrief;
            int jet = p.FollowJet;
            var track = d.Jets[jet];
            var now = screen.Picture.Jets[jet];
            if (track.Frame == null) return new Rect2();
            var em = track.EmAt(now, _debriefEm);
            var colour = HudGreen;
            // The last 5 s behind the mark, on this moment's diagram.
            var trail = new List<Vector2>();
            double tick = p.Time * SimConfig.TickRate;
            for (int i = 25; i >= 1; i--)
            {
                double t = tick - i * 0.2 * SimConfig.TickRate;
                if (t < 0) continue;
                var s = d.JetAt(jet, t);
                if (s.Alive) trail.Add(new Vector2(s.Speed, EmDiagram.TurnRate(s.G, s.Speed)));
            }
            var mark = new EmMark
            {
                Speed = now.Speed, G = now.G, Rate = EmDiagram.TurnRate(now.G, now.Speed), Ps = em.ExcessPower(now.Speed, now.G),
                Colour = colour, Trail = trail,
            };
            string title = $"<color=#{colour.ToHtml(false)}>{track.Name}</color>{(now.Alive ? "" : " <color=#aaaaaa>(down)</color>")}";
            float pw = Mathf.Min(area.Size.X, 380 * _scale), ph = Mathf.Min(area.Size.Y, 290 * _scale);
            var r = R(area.Position.X, area.End.Y - ph, pw, ph);
            DrawEmDiagram(r, em, title, now.Alive ? mark : (EmMark?)null);
            return r;
        }

        /// <summary>One diagram in <paramref name="r"/>: axes in knots and deg/s, the lines, the corner, and a mark if given.</summary>
        private void DrawEmDiagram(Rect2 r, EmDiagram em, string title, EmMark? mark)
        {
            Fill(r, new Color(0, 0, 0, 0.5f));
            float pad = 8 * _scale;
            Text(R(r.Position.X + pad, r.Position.Y + 4 * _scale, r.Size.X - 2 * pad, 20 * _scale),
                $"{title}  <color=#888888>{Conv.Ft(em.Height)} · {em.Mass:#,0} kg</color>", _small);
            var plot = R(r.Position.X + 44 * _scale, r.Position.Y + 28 * _scale, r.Size.X - 56 * _scale, r.Size.Y - 82 * _scale);
            float maxKt = 900f, maxDeg = Mathf.Max(40f, Mathf.Ceil((em.CornerRate * SimMath.Rad2Deg + 4f) / 10f) * 10f);
            Vector2 P(float speed, float rate) => new Vector2(plot.Position.X + speed * Knots / maxKt * plot.Size.X,
                                                              plot.End.Y - rate * SimMath.Rad2Deg / maxDeg * plot.Size.Y);
            bool Inside(Vector2 v) => v.Y >= plot.Position.Y - 0.5f && v.X <= plot.End.X + 0.5f;

            // Grid and scales.
            var grid = new Color(1, 1, 1, 0.07f);
            for (float kt = 0f; kt <= maxKt; kt += 100f)
            {
                float gx = plot.Position.X + kt / maxKt * plot.Size.X;
                DrawLine(new Vector2(gx, plot.Position.Y), new Vector2(gx, plot.End.Y), grid, 1f);
                if ((int)kt % 200 == 0) Text(R(gx - 30 * _scale, plot.End.Y + 2 * _scale, 60 * _scale, 14 * _scale), $"<color=#888888>{kt:0}{(kt + 200f > maxKt ? " kt" : "")}</color>", _small.Centered());
            }
            for (float deg = 0f; deg <= maxDeg; deg += 10f)
            {
                float gy = plot.End.Y - deg / maxDeg * plot.Size.Y;
                DrawLine(new Vector2(plot.Position.X, gy), new Vector2(plot.End.X, gy), grid, 1f);
                Text(R(r.Position.X + 4 * _scale, gy - 7 * _scale, 40 * _scale, 14 * _scale), $"<color=#888888>{deg:0}{(deg + 10f > maxDeg ? "°/s" : "")}</color>", _small);
            }

            // Radius: straight lines through the origin, rate = speed / radius, labelled where they leave the plot.
            var faint = new Color(1, 1, 1, 0.22f);
            foreach (float radius in EmRadii)
            {
                float topSpeed = maxDeg * SimMath.Deg2Rad * radius, endSpeed = Mathf.Min(topSpeed, maxKt / Knots);
                var end = P(endSpeed, endSpeed / radius);
                DrawDashedLine(P(0f, 0f), end, faint, 1f, 4f * _scale);
                string label = Conv.Nm(radius);
                Text(R(end.X - 56 * _scale, end.Y + (topSpeed <= endSpeed ? 0f : -14f * _scale), 56 * _scale, 14 * _scale), $"<color=#999999>{label}</color>", _small);
            }

            // Constant g: solid, to tell them from the dashed radius lines, labelled where they come in at the top.
            var gLine = new Color(1, 1, 1, 0.16f);
            foreach (float g in EmGs)
            {
                EmCurve(em, p => EmDiagram.TurnRate(g, p.Speed), P, Inside, gLine, 1f, s => true);
                float topSpeed = EmDiagram.TurnRate(g, 100f) * 100f / (maxDeg * SimMath.Deg2Rad); // rate x speed is the same all along the line
                var top = P(topSpeed, maxDeg * SimMath.Deg2Rad);
                Text(R(top.X - 21 * _scale, top.Y, 20 * _scale, 14 * _scale), $"<color=#999999>{g:0} g</color>", _small);
            }

            // The lines. Lift and g limits are solid where they bound the envelope and faint past the corner.
            float corner = em.CornerSpeed;
            EmCurve(em, p => p.GLimit, P, Inside, new Color(GColour, 0.3f), 1f, s => s < corner);
            EmCurve(em, p => p.GLimit, P, Inside, GColour, 2f, s => s >= corner);
            EmCurve(em, p => p.Lift, P, Inside, new Color(LiftColour, 0.3f), 1f, s => s > corner);
            EmCurve(em, p => p.Lift, P, Inside, LiftColour, 2f, s => s <= corner);
            EmCurve(em, p => p.Sustained, P, Inside, HudGreen, 2f, s => true);

            var c = P(corner, em.CornerRate);
            if (Inside(c))
            {
                DrawCircle(c, 3.5f * _scale, Colors.White);
                Text(R(c.X + 6 * _scale, c.Y - 16 * _scale, 160 * _scale, 14 * _scale),
                    $"<color=white>corner {corner * Knots:0} kt · {em.CornerRate * SimMath.Rad2Deg:0.0}°/s</color>", _small);
            }
            if (em.SustainedRate > 0f)
            {
                var s = P(em.SustainedSpeed, em.SustainedRate);
                DrawCircle(s, 3f * _scale, HudGreen);
            }

            if (mark is EmMark m)
            {
                _emTrail.Clear();
                if (m.Trail != null) foreach (var t in m.Trail) { var q = P(t.X, t.Y); if (Inside(q)) _emTrail.Add(q); }
                var at = P(m.Speed, m.Rate);
                if (Inside(at)) _emTrail.Add(at);
                for (int i = 1; i < _emTrail.Count; i++)
                    DrawLine(_emTrail[i - 1], _emTrail[i], new Color(m.Colour, 0.15f + 0.65f * i / _emTrail.Count), 2f * _scale, true);
                at = new Vector2(Mathf.Min(at.X, plot.End.X), Mathf.Max(at.Y, plot.Position.Y)); // off the chart: pinned to its edge
                DrawCircle(at, 5f * _scale, m.Colour);
                Circle(at, 7f * _scale, Colors.Black, 1.5f);
                string ps = m.Ps >= 0f ? $"<color=#{HudGreen.ToHtml(false)}>Ps +{m.Ps:0}</color>" : $"<color=#{GColour.ToHtml(false)}>Ps {m.Ps:0}</color>";
                Text(R(r.Position.X + pad, r.End.Y - 38 * _scale, r.Size.X - 2 * pad, 14 * _scale),
                    $"<color=#{m.Colour.ToHtml(false)}>{m.Speed * Knots:0} kt · {m.G:0.0} g · {m.Rate * SimMath.Rad2Deg:0.0}°/s · " +
                    $"{(m.Rate > 1e-3f && m.Speed / m.Rate < 20000f ? $"radius {Conv.Nm(m.Speed / m.Rate)}" : "straight")}</color>  {ps} <color=#888888>m/s</color>", _small);
            }
            else
                Text(R(r.Position.X + pad, r.End.Y - 38 * _scale, r.Size.X - 2 * pad, 14 * _scale),
                    $"<color=#888888>best sustained {em.SustainedRate * SimMath.Rad2Deg:0.0}°/s at {em.SustainedSpeed * Knots:0} kt · top {em.TopSpeed * Knots:0} kt · stall {em.StallSpeed * Knots:0} kt</color>", _small);
            Text(R(r.Position.X + pad, r.End.Y - 20 * _scale, r.Size.X - 2 * pad, 14 * _scale),
                $"<color=#{LiftColour.ToHtml(false)}>lift limit</color>  <color=#{GColour.ToHtml(false)}>{em.MaxG:0.#} g limit</color>  " +
                $"<color=#{HudGreen.ToHtml(false)}>sustained</color>  <color=#999999>g and radius</color>", _small);
        }

        /// <summary>One line of the diagram over the speeds <paramref name="where"/> allows, broken where it is NaN or off the plot.</summary>
        private void EmCurve(EmDiagram em, Func<EmDiagram.Point, float> rate, Func<float, float, Vector2> at, Func<Vector2, bool> inside,
                             Color colour, float width, Func<float, bool> where)
        {
            _emLine.Clear();
            void Flush()
            {
                if (_emLine.Count >= 2)
                {
                    // Segment by segment: a polyline this dense drew nothing in testing.
                    for (int i = 1; i < _emLine.Count; i++)
                        DrawLine(_emLine[i - 1], _emLine[i], colour, width * _scale, true);
                }
                _emLine.Clear();
            }
            foreach (var p in em.Points)
            {
                float v = rate(p);
                if (!where(p.Speed) || float.IsNaN(v)) { Flush(); continue; }
                var q = at(p.Speed, v);
                if (!inside(q)) { Flush(); continue; }
                _emLine.Add(q);
            }
            Flush();
        }
    }
}
