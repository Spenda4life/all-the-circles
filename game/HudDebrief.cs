using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The debrief viewer's controls (issue #137): the timeline, play and pause, the speeds, the cameras and the way back;
    /// and what happened (issue #138): the events' markers on the timeline, the followed jet's speed, height, g and energy
    /// as readouts and graphs (a second jet's energy beside it), and the event log.
    /// </summary>
    public partial class Hud
    {
        private static readonly string[] CameraNames = { "Free", "Follow", "Top-down" };
        private static readonly string[] GraphNames = { "Speed", "Height", "G", "Energy" };
        private static readonly Color CompareColour = new Color(1f, 0.8f, 0.3f);
        private readonly List<DebriefEvent> _under = new List<DebriefEvent>();
        private readonly List<Vector2> _graphLine = new List<Vector2>();
        private int _logScroll;

        private void DrawDebrief()
        {
            var screen = Root.DebriefView;
            float cx = W / 2f, cy = H / 2f;
            if (screen.State == DebriefScreen.Status.Preparing)
            {
                Fill(R(0, cy - 50 * _scale, W, 100 * _scale), new Color(0, 0, 0, 0.55f));
                Text(R(0, cy - 40 * _scale, W, 44 * _scale), "DEBRIEF", _big);
                Text(R(0, cy + 8 * _scale, W, 30 * _scale), $"<color=#cccccc>Preparing the debrief: playing the match through once · {screen.Waited:0.0} s</color>", _labelCenter);
                return;
            }
            if (screen.State == DebriefScreen.Status.Failed)
            {
                Fill(R(0, cy - 90 * _scale, W, 180 * _scale), new Color(0, 0, 0, 0.6f));
                Text(R(0, cy - 80 * _scale, W, 44 * _scale), "DEBRIEF", _big);
                Text(R(cx - 400 * _scale, cy - 30 * _scale, 800 * _scale, 60 * _scale), $"<color=#ffcc66>Couldn't open it: {screen.Error}</color>", _desc);
                if (Button(R(cx - 100 * _scale, cy + 40 * _scale, 200 * _scale, 40 * _scale), $"Back ({InputReader.Prompt("Esc", "Back")})", _buttonCenter)) _pending = Root.CloseDebrief;
                return;
            }
            var p = screen.Player;
            if (p == null) return;
            var d = p.Debrief;

            // Top: what is on screen.
            Fill(R(0, 0, W, 40 * _scale), new Color(0, 0, 0, 0.45f));
            string winner = d.Winner < 0 ? "no winner" : $"{World.TeamName(d.Winner)} team won";
            Text(R(12 * _scale, 8 * _scale, W / 2f, 26 * _scale), $"<color=white>DEBRIEF</color>  <color=#cccccc>{d.Jets.Count / 2}v{d.Jets.Count / 2} · {DebriefPlayer.Clock(d.Duration)} · {winner}</color>", _label);
            var marks = screen.Marks;
            screen.WheelTaken = false;
            string cam = CameraNames[(int)p.Camera];
            if (p.Camera == DebriefCamera.Follow && p.FollowJet >= 0)
            {
                var j = d.Jets[p.FollowJet];
                string colour = Visuals.TeamColor(j.Team).Lightened(0.35f).ToHtml(false);
                cam += $": <color=#{colour}>{j.Name}</color>{(p.AliveAt(p.FollowJet, p.Time) ? "" : " (down)")}";
            }
            Text(R(W * 0.4f, 8 * _scale, W * 0.3f, 26 * _scale), $"<color=white>Camera {cam}</color>", _label);
            // The overlays' switches, top right.
            float tx = W - 12 * _scale;
            bool Toggle(float width, string text, bool on)
            {
                tx -= width * _scale;
                var r = R(tx, 5 * _scale, width * _scale, 30 * _scale);
                tx -= 6 * _scale;
                return Button(r, text, _buttonCenter, on);
            }
            if (Toggle(70, "EM (4)", p.ShowEm)) p.ShowEm = !p.ShowEm;
            if (Toggle(84, "Log (3)", p.ShowLog)) p.ShowLog = !p.ShowLog;
            if (Toggle(104, "Graphs (2)", p.ShowGraphs)) p.ShowGraphs = !p.ShowGraphs;
            if (Toggle(116, "Markers (1)", p.ShowMarkers)) p.ShowMarkers = !p.ShowMarkers;
            float below = 48 * _scale;
            if (!d.Held) { Text(R(12 * _scale, 44 * _scale, W, 22 * _scale), "<color=#ffcc66>This replay stopped matching the match partway: what follows may differ from what happened.</color>", _small); below += 24 * _scale; }

            // Bottom: the markers over the timeline, then the buttons, then the keys.
            float panel = 172 * _scale;
            float top = H - panel;
            if (p.ShowGraphs && marks != null) DrawDebriefGraphs(screen, p, R(12 * _scale, below, 360 * _scale, top - below - 8 * _scale));
            if (p.ShowEm)
            {
                // Under the graphs when there is room (the middle stays clear for the jets), else beside them.
                float graphs = p.ShowGraphs ? Mathf.Min((top - below - 8 * _scale) / 4f, 96 * _scale) * 4f + 40 * _scale : 0f;
                float right = p.ShowLog ? W - 464 * _scale : W - 12 * _scale;
                if (top - below - graphs - 8 * _scale >= 240 * _scale)
                    DrawDebriefEm(screen, p, R(12 * _scale, below + graphs, right - 12 * _scale, top - below - graphs - 8 * _scale));
                else
                    DrawDebriefEm(screen, p, R(p.ShowGraphs ? 384 * _scale : 12 * _scale, below, right - (p.ShowGraphs ? 384 * _scale : 12 * _scale), top - below - 8 * _scale));
            }
            if (p.ShowLog && marks != null) DrawDebriefLog(marks, p, R(W - 12 * _scale - 440 * _scale, below, 440 * _scale, top - below - 8 * _scale));
            Fill(R(0, top, W, panel), new Color(0, 0, 0, 0.55f));
            float x = 20 * _scale, w = W - 40 * _scale;
            float barY = top + 30 * _scale;
            Text(R(x, barY - 4 * _scale, 140 * _scale, 24 * _scale), $"<color=white>{DebriefPlayer.Clock(p.Time)} / {DebriefPlayer.Clock(p.Duration)}</color>", _label);
            var bar = R(x + 150 * _scale, barY, w - 150 * _scale, 18 * _scale);
            Fill(R(bar.Position.X, bar.Position.Y + bar.Size.Y / 2f - 2, bar.Size.X * p.Fraction, 4), HudGreen);
            float f = Slider("debrief-time", bar, p.Fraction, 0f, 1f, out bool dragging);
            if (dragging) p.SeekFraction(f);
            if (p.ShowMarkers && marks != null) DrawDebriefMarkers(marks, p, R(bar.Position.X, top + 6 * _scale, bar.Size.X, 16 * _scale));

            float by = top + 62 * _scale, bh = 36 * _scale;
            float bx = x;
            bool Btn(float width, string text, bool selected = false)
            {
                var r = R(bx, by, width * _scale, bh);
                bx += (width + 8) * _scale;
                return Button(r, text, _buttonCenter, selected);
            }
            if (Btn(56, "|<")) p.Seek(0f);
            if (Btn(70, "-5 s")) p.Step(-DebriefPlayer.StepSeconds);
            if (Btn(110, p.Playing ? "<b>Pause</b>" : "<b>Play</b>", p.Playing)) p.TogglePlay();
            if (Btn(70, "+5 s")) p.Step(DebriefPlayer.StepSeconds);
            bx += 16 * _scale;
            for (int i = 0; i < DebriefPlayer.Speeds.Length; i++)
                if (Btn(58, $"{DebriefPlayer.Speeds[i]:0.##}x", p.SpeedIndex == i)) p.SetSpeed(i);
            bx += 16 * _scale;
            for (int i = 0; i < CameraNames.Length; i++)
                if (Btn(96, CameraNames[i], (int)p.Camera == i)) p.Camera = (DebriefCamera)i;
            if (Btn(44, "<")) p.CycleJet(-1);
            if (Btn(44, ">")) p.CycleJet(1);
            bx = Mathf.Max(bx + 16 * _scale, W - 20 * _scale - 160 * _scale);
            if (Btn(160, $"Back ({InputReader.Prompt("Esc", "Back")})")) _pending = Root.CloseDebrief;

            Text(R(x, top + 112 * _scale, w, 50 * _scale),
                "<color=#cccccc>Space: play, pause · Left, Right: 5 s back, on · [ ]: slower, faster · C: camera · F, Shift+F: next, previous jet · " +
                "T: compare a second jet · 1 2 3 4: markers, graphs, log, EM diagrams · click a marker or a log line to go there · " +
                "right mouse: look or orbit · wheel: zoom (free camera: speed) · W A S D, Q E: move the free camera, Shift: faster · Esc: back</color>", _desc);
        }

        private Color MarkColour(DebriefMarks marks, DebriefEvent e)
        {
            int team = marks.TeamOf(e);
            return team < 0 ? Colors.White : Visuals.TeamColor(team).Lightened(0.3f);
        }

        /// <summary>A mark per event over the timeline, its shape by kind and colour by team; hovering lists what is under the mouse, a click goes there.</summary>
        private void DrawDebriefMarkers(DebriefMarks marks, DebriefPlayer p, Rect2 lane)
        {
            float s = 5f * _scale, cy = lane.Position.Y + lane.Size.Y / 2f, x0 = lane.Position.X, width = lane.Size.X;
            foreach (var e in marks.Markers)
            {
                var c = MarkColour(marks, e);
                if (e.Time > p.Time) c = new Color(c, 0.55f); // still to come
                var at = new Vector2(x0 + DebriefMarks.MarkerX(e.Time, p.Duration, width), cy);
                DrawMark(DebriefMarks.ShapeOf(e.Kind), at, s, c);
            }
            var hit = lane.GrowIndividual(0, 4 * _scale, 0, 2 * _scale);
            if (!Hover(hit, out var mouse)) return;
            marks.Under(mouse.X - x0, width, 4f * _scale, _under);
            if (_under.Count == 0) return;
            if (Clicked(hit, out _)) marks.Go(p, _under[0]);
            // The tooltip: what is under the mouse, nearest first, above the timeline.
            int rows = Mathf.Min(_under.Count, 6);
            float rh = 20 * _scale, tw = 460 * _scale;
            float tx = Mathf.Clamp(mouse.X - tw / 2f, 8 * _scale, W - tw - 8 * _scale);
            var box = R(tx, lane.Position.Y - 10 * _scale - rows * rh - (_under.Count > rows ? rh : 0), tw, rows * rh + (_under.Count > rows ? rh : 0) + 6 * _scale);
            Fill(box, new Color(0, 0, 0, 0.82f));
            Box(box, new Color(1, 1, 1, 0.25f), 1f);
            for (int i = 0; i < rows; i++)
            {
                var line = marks.LogLine(_under[i]);
                string colour = MarkColour(marks, _under[i]).ToHtml(false);
                Text(R(box.Position.X + 8 * _scale, box.Position.Y + 3 * _scale + i * rh, tw - 16 * _scale, rh), $"<color=#aaaaaa>{line.Time}</color>  <color=#{colour}>{line.Who}</color> <color=white>{line.What}</color>", _small);
            }
            if (_under.Count > rows) Text(R(box.Position.X + 8 * _scale, box.Position.Y + 3 * _scale + rows * rh, tw, rh), $"<color=#aaaaaa>and {_under.Count - rows} more</color>", _small);
        }

        private void DrawMark(MarkShape shape, Vector2 c, float s, Color col)
        {
            float t = 1.6f * _scale;
            switch (shape)
            {
                case MarkShape.Tick: DrawLine(c + new Vector2(0, -s * 1.3f), c + new Vector2(0, s * 1.3f), col, t); break;
                case MarkShape.Triangle: DrawColoredPolygon(new[] { c + new Vector2(0, -s), c + new Vector2(s, s), c + new Vector2(-s, s) }, col); break;
                case MarkShape.Diamond: DrawColoredPolygon(new[] { c + new Vector2(0, -s), c + new Vector2(s, 0), c + new Vector2(0, s), c + new Vector2(-s, 0) }, col); break;
                case MarkShape.Ring: Circle(c, s * 0.8f, col, t); break;
                case MarkShape.Dot: DrawCircle(c, s * 0.5f, col); break;
                case MarkShape.Square: Box(new Rect2(c - new Vector2(s * 0.7f, s * 0.7f), new Vector2(s * 1.4f, s * 1.4f)), col, t); break;
                case MarkShape.Cross:
                    DrawLine(c + new Vector2(-s, -s), c + new Vector2(s, s), col, t * 1.5f);
                    DrawLine(c + new Vector2(-s, s), c + new Vector2(s, -s), col, t * 1.5f);
                    break;
                case MarkShape.Star:
                    DrawLine(c + new Vector2(-s, -s), c + new Vector2(s, s), col, t * 1.5f);
                    DrawLine(c + new Vector2(-s, s), c + new Vector2(s, -s), col, t * 1.5f);
                    DrawLine(c + new Vector2(0, -s * 1.3f), c + new Vector2(0, s * 1.3f), col, t * 1.5f);
                    break;
                case MarkShape.Flame: DrawPolyline(new[] { c + new Vector2(-s, s), c + new Vector2(0, -s), c + new Vector2(s, s) }, col, t, true); break;
                case MarkShape.Break: // a gap in the line: the player is out of the seat
                    DrawLine(c + new Vector2(-s * 0.45f, -s), c + new Vector2(-s * 0.45f, s), col, t);
                    DrawLine(c + new Vector2(s * 0.45f, -s), c + new Vector2(s * 0.45f, s), col, t);
                    break;
                case MarkShape.HollowDiamond:
                    DrawPolyline(new[] { c + new Vector2(0, -s), c + new Vector2(s, 0), c + new Vector2(0, s), c + new Vector2(-s, 0), c + new Vector2(0, -s) }, col, t, true);
                    break;
                case MarkShape.Plus:
                    DrawLine(c + new Vector2(-s, 0), c + new Vector2(s, 0), col, t * 1.5f);
                    DrawLine(c + new Vector2(0, -s), c + new Vector2(0, s), col, t * 1.5f);
                    break;
                case MarkShape.Arrow: // up: the player has the stick again
                    DrawLine(c + new Vector2(0, -s), c + new Vector2(0, s * 1.2f), col, t);
                    DrawPolyline(new[] { c + new Vector2(-s * 0.7f, -s * 0.2f), c + new Vector2(0, -s), c + new Vector2(s * 0.7f, -s * 0.2f) }, col, t, true);
                    break;
                default: DrawLine(c + new Vector2(0, -s * 1.6f), c + new Vector2(0, s * 1.6f), col, t * 1.5f); break;
            }
        }

        /// <summary>The followed jet's speed, height, g and energy: the value at the playhead and a graph over the match with the playhead on it.</summary>
        private void DrawDebriefGraphs(DebriefScreen screen, DebriefPlayer p, Rect2 area)
        {
            if (p.FollowJet < 0 || screen.Graphs[0].Count == 0) return;
            var d = p.Debrief;
            var j = d.Jets[p.FollowJet];
            var now = screen.Picture.Jets[p.FollowJet];
            bool compare = p.CompareJet >= 0 && screen.CompareEnergy.Count > 0;
            float pad = 8 * _scale, rowH = Mathf.Min(area.Size.Y / 4f, 96 * _scale);
            var panel = R(area.Position.X, area.Position.Y, area.Size.X, rowH * 4f + 30 * _scale);
            Fill(panel, new Color(0, 0, 0, 0.5f));
            string follow = HudGreen.ToHtml(false), other = CompareColour.ToHtml(false);
            string title = $"<color=#{follow}>{j.Name}</color>{(p.AliveAt(p.FollowJet, p.Time) ? "" : " <color=#aaaaaa>(down)</color>")}";
            if (compare) title += $"  <color=#aaaaaa>vs</color>  <color=#{other}>{d.Jets[p.CompareJet].Name}</color>";
            Text(R(panel.Position.X + pad, panel.Position.Y + 4 * _scale, panel.Size.X - 110 * _scale, 22 * _scale), title, _label);
            if (Button(R(panel.End.X - pad - 96 * _scale, panel.Position.Y + 3 * _scale, 96 * _scale, 22 * _scale), "Compare (T)", _small.Centered(), compare)) p.CycleCompare();

            for (int q = 0; q < 4; q++)
            {
                float y = panel.Position.Y + 30 * _scale + q * rowH;
                var quantity = (DebriefQuantity)q;
                var range = quantity == DebriefQuantity.Energy ? screen.EnergyRange : screen.Ranges[q];
                string read = $"<color=#cccccc>{GraphNames[q]}</color>  <color=#{follow}>{DebriefMarks.Readout(DebriefMarks.Value(now, quantity), quantity)}</color>";
                if (quantity == DebriefQuantity.Energy && compare)
                {
                    var them = screen.Picture.Jets[p.CompareJet];
                    float diff = now.Energy - them.Energy;
                    read += $"  <color=#{other}>{DebriefMarks.Readout(them.Energy, quantity)}</color>  <color=#cccccc>({(diff >= 0 ? "+" : "-")}{DebriefMarks.Readout(System.Math.Abs(diff), quantity)})</color>";
                }
                Text(R(panel.Position.X + pad, y, panel.Size.X - 2 * pad, 20 * _scale), read, _small);
                var g = R(panel.Position.X + pad + 46 * _scale, y + 20 * _scale, panel.Size.X - 2 * pad - 46 * _scale, rowH - 26 * _scale);
                Fill(g, new Color(1, 1, 1, 0.05f));
                // Scale: the top and bottom values, and a faint line per step.
                var (unit, k) = DebriefMarks.UnitOf(quantity);
                for (float v = range.Min; v <= range.Max + range.Step * 0.01f; v += range.Step)
                {
                    float gy = g.End.Y - DebriefMarks.GraphY(v, range.Min, range.Max, g.Size.Y);
                    DrawLine(new Vector2(g.Position.X, gy), new Vector2(g.End.X, gy), new Color(1, 1, 1, 0.08f), 1f);
                }
                Text(R(g.Position.X - 46 * _scale, g.Position.Y - 6 * _scale, 42 * _scale, 14 * _scale), $"<color=#888888>{Short(range.Max * k)}</color>", _small);
                Text(R(g.Position.X - 46 * _scale, g.End.Y - 10 * _scale, 42 * _scale, 14 * _scale), $"<color=#888888>{Short(range.Min * k)}</color>", _small);
                if (quantity == DebriefQuantity.Energy && compare) GraphLine(screen.CompareEnergy, range, g, CompareColour);
                GraphLine(screen.Graphs[q], range, g, HudGreen);
                float px = g.Position.X + p.Fraction * g.Size.X;
                DrawLine(new Vector2(px, g.Position.Y), new Vector2(px, g.End.Y), new Color(1, 1, 1, 0.8f), 1.5f);
            }
        }

        private static string Short(float v) => System.Math.Abs(v) >= 10000f ? $"{v / 1000f:0}k" : System.Math.Abs(v) >= 1000f ? $"{v / 1000f:0.#}k" : $"{v:0.#}";

        /// <summary>A graph's line, broken where the jet is down.</summary>
        private void GraphLine(List<float> values, (float Min, float Max, float Step) range, Rect2 g, Color c)
        {
            _graphLine.Clear();
            for (int i = 0; i < values.Count; i++)
            {
                if (float.IsNaN(values[i])) break;
                float gx = g.Position.X + g.Size.X * i / (values.Count - 1);
                _graphLine.Add(new Vector2(gx, g.End.Y - DebriefMarks.GraphY(values[i], range.Min, range.Max, g.Size.Y)));
            }
            if (_graphLine.Count >= 2) DrawPolyline(_graphLine.ToArray(), c, 1.5f * _scale, true);
        }

        /// <summary>The event log: time, who, what; it follows the playhead while playing, the wheel scrolls it, a click goes there.</summary>
        private void DrawDebriefLog(DebriefMarks marks, DebriefPlayer p, Rect2 area)
        {
            float rh = 22 * _scale, head = 28 * _scale;
            int rows = Mathf.Max(1, (int)((area.Size.Y - head - 6 * _scale) / rh));
            rows = Mathf.Min(rows, Mathf.Max(1, marks.Markers.Count));
            var panel = R(area.Position.X, area.Position.Y, area.Size.X, head + rows * rh + 6 * _scale);
            Fill(panel, new Color(0, 0, 0, 0.5f));
            Text(R(panel.Position.X + 8 * _scale, panel.Position.Y + 4 * _scale, panel.Size.X, 22 * _scale), $"<color=white>Events</color> <color=#aaaaaa>{marks.Markers.Count}</color>", _label);
            if (marks.Markers.Count == 0) return;
            if (p.Playing) _logScroll = 0;
            if (Hover(panel, out _))
            {
                Root.DebriefView.WheelTaken = true;
                float wheel = InputReader.Scroll();
                if (wheel != 0f) _logScroll -= (int)Mathf.Sign(wheel) * 3;
            }
            int auto = marks.LogTop(p.Time, rows);
            int first = Mathf.Clamp(auto + _logScroll, 0, Mathf.Max(0, marks.Markers.Count - rows));
            _logScroll = first - auto;
            int at = marks.IndexAt(p.Time);
            for (int i = 0; i < rows && first + i < marks.Markers.Count; i++)
            {
                var e = marks.Markers[first + i];
                var line = marks.LogLine(e);
                var r = R(panel.Position.X + 4 * _scale, panel.Position.Y + head + i * rh, panel.Size.X - 8 * _scale, rh - 2 * _scale);
                bool current = first + i == at;
                if (current) Fill(r, new Color(0.30f, 0.55f, 0.38f, 0.45f));
                else if (Hover(r, out _)) Fill(r, new Color(1, 1, 1, 0.08f));
                bool toCome = e.Time > p.Time; // still to come: dimmed
                var mc = MarkColour(marks, e);
                if (toCome) mc = mc.Darkened(0.45f);
                string colour = mc.ToHtml(false), what = toCome ? "#777777" : "white";
                DrawMark(DebriefMarks.ShapeOf(e.Kind), r.Position + new Vector2(50 * _scale, rh / 2f - 1), 4f * _scale, mc);
                Text(r.GrowIndividual(-4 * _scale, -1, 0, 0), $"<color={(toCome ? "#777777" : "#aaaaaa")}>{line.Time}</color>", _small);
                Text(R(r.Position.X + 62 * _scale, r.Position.Y + 1, r.Size.X - 62 * _scale, rh), $"<color=#{colour}>{line.Who}</color> <color={what}>{line.What}</color>", _small);
                if (Clicked(r, out _)) { marks.Go(p, e); _logScroll = 0; }
            }
        }
    }
}
