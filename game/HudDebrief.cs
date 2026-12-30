using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The debrief viewer's controls (issue #137): the timeline, play and pause, the speeds, the cameras, the jet list and
    /// the way back; and what happened (issue #138): the events' markers on the timeline (always on), the event log and the
    /// followed jet's EM diagram (each jet's speed, height, g and energy are by the jet itself, DebriefScreen). A friend
    /// watching the host's debrief online sees it all but has no controls.
    /// </summary>
    public partial class Hud
    {
        private static readonly string[] CameraNames = { "Follow", "Top-down" };
        private TextStyle _jetRow => new TextStyle { Size = _label.Size, Color = Colors.White, VCenter = true };
        private readonly List<DebriefEvent> _under = new List<DebriefEvent>();
        private int _logScroll;

        private void DrawDebrief()
        {
            DrawDebriefScreen();
            // Between the rounds of attack and defend: on to the second while the debrief is being prepared or won't open; once it is up, the button is beside Back.
            if (!Root.CanStartRound) return;
            if (Root.DebriefView.State != DebriefScreen.Status.Ready) RoundButton(R(W / 2f - 150 * _scale, H / 2f + 100 * _scale, 300 * _scale, 40 * _scale));
            if (Root.RoundStartsIn is { } left && left < 30.0) Text(R(0, H - 210 * _scale, W, 30 * _scale), RoundBreakNote(), _labelCenter);
        }

        private void RoundButton(Rect2 r)
        {
            if (Button(r, $"<b>Start round 2 ({InputReader.Prompt(Bind.NextRound)})</b>", _buttonCenter)) _pending = Root.NextRound;
        }

        private void DrawDebriefScreen()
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
                if (Button(R(cx - 100 * _scale, cy + 40 * _scale, 200 * _scale, 40 * _scale), $"Back ({InputReader.Prompt(Bind.Back)})", _buttonCenter)) _pending = Root.CloseDebrief;
                return;
            }
            var p = screen.Player;
            if (p == null) return;
            var d = p.Debrief;

            // The follow view is the player's own screen, HUD and all, in a frame; the controls go round it.
            var hud = screen.HudNow;
            if (hud != null)
            {
                var fr = screen.HudFrame;
                DrawInto(fr);
                DrawFlightHud(hud);
                DrawInto(null);
                Fill(R(0, 0, fr.Position.X, H), new Color(0, 0, 0, 0.6f));
                DrawLine(fr.Position, new Vector2(fr.Position.X, fr.End.Y), new Color(1, 1, 1, 0.35f), 1.5f);
            }

            // Top: what is on screen.
            Fill(R(0, 0, W, DebriefScreen.HudTop * _scale), new Color(0, 0, 0, hud != null ? 0.85f : 0.45f));
            string winner = d.Winner < 0 ? "no winner" : d.FreeForAll ? $"{d.Jets[d.Winner].Name} won" : $"{World.TeamName(d.Winner)} team won";
            Text(R(12 * _scale, 8 * _scale, W / 2f, 26 * _scale), $"<color=white>DEBRIEF</color>  <color=#cccccc>{(d.FreeForAll ? $"Free for all, {d.Jets.Count} jets" : $"{d.Jets.Count / 2}v{d.Jets.Count / 2}")} · {DebriefPlayer.Clock(d.Duration)} · {winner}{(d.Ground.Count > 0 ? $", round {d.Round + 1} · airbase {Mathf.Ceil(100f * d.Ground[0].HealthAt(p.Time * SimConfig.TickRate) / d.Ground[0].MaxHealth):0}%" : "")}</color>", _label);
            var marks = screen.Marks;
            bool watching = Root.WatchingHostDebrief;
            screen.WheelTaken = false;
            bool overHud = false;
            string cam = CameraNames[(int)p.Camera];
            if (p.Camera == DebriefCamera.Follow && p.FollowJet >= 0)
            {
                var j = d.Jets[p.FollowJet];
                string colour = Visuals.TeamColor(j.Team).Lightened(0.35f).ToHtml(false);
                cam += $": <color=#{colour}>{j.Name}</color>{(!p.AliveAt(p.FollowJet, p.Time) ? " (down)" : hud == null ? "" : screen.HudOfPerson ? " · HUD" : " · HUD (a bot: straight ahead, no target picked)")}";
            }
            Text(R(W * 0.4f, 8 * _scale, W * 0.3f, 26 * _scale), $"<color=white>Camera {cam}</color>", _label);
            if (Hover(R(0, 0, W, 40 * _scale), out _)) overHud = true;
            // The overlays' switches, top right (the host's alone when friends watch).
            float tx = W - 12 * _scale;
            bool Toggle(float width, string text, bool on)
            {
                tx -= width * _scale;
                var r = R(tx, 5 * _scale, width * _scale, 30 * _scale);
                tx -= 6 * _scale;
                return Button(r, text, _buttonCenter, on) && !watching;
            }
            if (Toggle(70, "EM (3)", p.ShowEm)) p.ShowEm = !p.ShowEm;
            if (Toggle(84, "Log (2)", p.ShowLog)) p.ShowLog = !p.ShowLog;
            if (Toggle(104, "Values (1)", p.ShowValues)) p.ShowValues = !p.ShowValues;
            float below = 48 * _scale;
            if (!d.Held) { Text(R(12 * _scale, 44 * _scale, W, 22 * _scale), "<color=#ffcc66>This replay stopped matching the match partway: what follows may differ from what happened.</color>", _small); below += 24 * _scale; }

            // Left: the jets, by team; a click follows one.
            float panel = (hud != null ? DebriefScreen.HudBottom : 172) * _scale;
            float top = H - panel;
            var list = DrawDebriefJets(p, watching, R(12 * _scale, below, 220 * _scale, top - below - 8 * _scale));
            if (Hover(list, out _)) overHud = true;
            if (p.ShowEm)
            {
                float right = p.ShowLog ? W - 464 * _scale : W - 12 * _scale;
                float left = list.End.X + 12 * _scale;
                // Bottom left, under the jet list when there is room, so the middle stays clear for the jets.
                var em = top - list.End.Y - 16 * _scale >= 240 * _scale
                    ? R(12 * _scale, list.End.Y + 8 * _scale, right - 12 * _scale, top - list.End.Y - 16 * _scale)
                    : R(left, below, right - left, top - below - 8 * _scale);
                var drawn = DrawDebriefEm(screen, p, em);
                if (Hover(drawn, out _)) overHud = true;
            }
            if (p.ShowLog && marks != null)
            {
                var logArea = R(W - 12 * _scale - 440 * _scale, below, 440 * _scale, top - below - 8 * _scale);
                if (DrawDebriefLog(marks, p, logArea, watching)) overHud = true;
            }

            // Bottom: the markers over the timeline (always shown), then the buttons, then the keys.
            Fill(R(0, top, W, panel), new Color(0, 0, 0, hud != null ? 0.85f : 0.55f));
            if (Hover(R(0, top, W, panel), out _)) overHud = true;
            float x = 20 * _scale, w = W - 40 * _scale;
            float barY = top + 30 * _scale;
            Text(R(x, barY - 4 * _scale, 140 * _scale, 24 * _scale), $"<color=white>{DebriefPlayer.Clock(p.Time)} / {DebriefPlayer.Clock(p.Duration)}</color>", _label);
            var bar = R(x + 150 * _scale, barY, w - 150 * _scale, 18 * _scale);
            Fill(R(bar.Position.X, bar.Position.Y + bar.Size.Y / 2f - 2, bar.Size.X * p.Fraction, 4), HudGreen);
            float f = Slider("debrief-time", bar, p.Fraction, 0f, 1f, out bool dragging);
            if (dragging && !watching) p.SeekFraction(f);
            if (marks != null) DrawDebriefMarkers(marks, p, R(bar.Position.X, top + 6 * _scale, bar.Size.X, 16 * _scale), watching);
            screen.PointerTaken = overHud;

            float by = top + 62 * _scale, bh = 36 * _scale;
            float bx = x;
            bool Btn(float width, string text, bool selected = false)
            {
                var r = R(bx, by, width * _scale, bh);
                bx += (width + 8) * _scale;
                return Button(r, text, _buttonCenter, selected) && !watching;
            }
            if (watching)
            {
                // A friend watches the host's debrief: the host has the controls.
                string speed = $"{DebriefPlayer.Speeds[p.SpeedIndex]:0.##}x";
                Text(R(x, by + 6 * _scale, w - 200 * _scale, 26 * _scale),
                    $"<color=white>Watching {Root.HostDisplayName}'s debrief</color>  <color=#cccccc>· {(p.Playing ? "playing at " + speed : "paused")} · the host has the controls{(Root.AwaitingRound ? " and starts round 2" : "")}</color>", _label);
                bx = W - 20 * _scale - 200 * _scale;
                if (Button(R(bx, by, 200 * _scale, bh), $"Stop watching ({InputReader.Prompt(Bind.Back)})", _buttonCenter)) _pending = Root.CloseDebrief;
                Text(R(x, top + 104 * _scale, w, 50 * _scale), $"<color=#cccccc>The host plays, pauses, picks the camera and the jet for everyone in the game · {InputReader.Prompt(Bind.Back)}: stop watching (it opens again when the host next opens it) · {InputReader.Prompt(Bind.Pause)}: menu</color>", _desc);
                return;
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
                if (Btn(110, CameraNames[i], (int)p.Camera == i)) { if ((DebriefCamera)i != p.Camera) p.NextCamera(); }
            if (p.Camera == DebriefCamera.TopDown && Btn(70, "Fit (T)")) p.FitTopDown();
            if (Root.CanStartRound) RoundButton(R(Mathf.Max(bx + 16 * _scale, W - 20 * _scale - 160 * _scale - 16 * _scale - 260 * _scale), by, 260 * _scale, bh));
            bx = Mathf.Max(bx + 16 * _scale, W - 20 * _scale - 160 * _scale);
            if (Btn(160, $"Back ({InputReader.Prompt(Bind.Back)})")) _pending = Root.CloseDebrief;

            string shared = Root.DebriefIsShared ? " · everyone in the game watches what you show" : "";
            if (hud != null)
            {
                Text(R(x, top + 104 * _scale, w, 22 * _scale), $"<color=#cccccc>Space: play, pause · C: top-down · F, Shift+F or a name on the left: another jet's view · 1 2 3: values, log, EM diagram · {InputReader.Prompt(Bind.Back)}: back{shared}</color>", _desc);
                return;
            }
            Text(R(x, top + 112 * _scale, w, 50 * _scale),
                "<color=#cccccc>Space: play, pause · Left, Right: 5 s back, on · [ ]: slower, faster · C: follow or top-down · F, Shift+F or a name on the left: follow a jet · " +
                "1 2 3: values by the jets, log, EM diagram · click a marker or a log line to go there · " +
                $"top-down: drag to pan, wheel to zoom, T to fit everyone · {InputReader.Prompt(Bind.Back)}: back · {InputReader.Prompt(Bind.Pause)}: menu{shared}</color>", _desc);
        }

        /// <summary>The jets by team, each a button that follows it (dimmed once down); the followed one lit. Returns the list's box.</summary>
        private Rect2 DrawDebriefJets(DebriefPlayer p, bool watching, Rect2 area)
        {
            var d = p.Debrief;
            float rh = 26 * _scale, head = 28 * _scale, gap = 6 * _scale;
            var box = R(area.Position.X, area.Position.Y, area.Size.X, Mathf.Min(area.Size.Y, head + d.Jets.Count * rh + gap + 6 * _scale));
            Fill(box, new Color(0, 0, 0, 0.5f));
            Text(R(box.Position.X + 8 * _scale, box.Position.Y + 4 * _scale, box.Size.X, 22 * _scale), "<color=white>Jets</color> <color=#aaaaaa>click to follow</color>", _label);
            float y = box.Position.Y + head;
            int lastTeam = -1;
            for (int i = 0; i < d.Jets.Count; i++)
            {
                var j = d.Jets[i];
                if (!d.FreeForAll && lastTeam >= 0 && j.Team != lastTeam) y += gap;
                lastTeam = j.Team;
                if (y + rh > box.End.Y) break;
                bool alive = p.AliveAt(i, p.Time);
                var c = Visuals.TeamColor(j.Team).Lightened(0.35f);
                if (!alive) c = c.Darkened(0.45f);
                bool on = p.Camera == DebriefCamera.Follow && p.FollowJet == i;
                string label = $"<color=#{c.ToHtml(false)}>{j.Name}</color>{(alive ? "" : " <color=#777777>down</color>")}";
                if (Button(R(box.Position.X + 4 * _scale, y, box.Size.X - 8 * _scale, rh - 2 * _scale), label, _jetRow, on, padded: true) && !watching) p.Follow(i);
                y += rh;
            }
            return box;
        }

        private Color MarkColour(DebriefMarks marks, DebriefEvent e)
        {
            int team = marks.TeamOf(e);
            return team < 0 ? Colors.White : Visuals.TeamColor(team).Lightened(0.3f);
        }

        /// <summary>A mark per event over the timeline, its shape by kind and colour by team; hovering lists what is under the mouse, a click goes there.</summary>
        private void DrawDebriefMarkers(DebriefMarks marks, DebriefPlayer p, Rect2 lane, bool watching)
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
            if (Clicked(hit, out _) && !watching) marks.Go(p, _under[0]);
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
                case MarkShape.DownTriangle: DrawColoredPolygon(new[] { c + new Vector2(-s, -s), c + new Vector2(s, -s), c + new Vector2(0, s) }, col); break; // a bomb falls
                case MarkShape.Burst: Circle(c, s, col, t); DrawCircle(c, s * 0.45f, col); break; // and goes off
                case MarkShape.Block: Fill(new Rect2(c - new Vector2(s, s), new Vector2(2f * s, 2f * s)), col); break; // the airfield gone
                default: DrawLine(c + new Vector2(0, -s * 1.6f), c + new Vector2(0, s * 1.6f), col, t * 1.5f); break;
            }
        }

        /// <summary>The event log: time, who, what; it follows the playhead while playing, the wheel scrolls it, a click goes there.</summary>
        /// <returns>Whether the mouse is over it.</returns>
        private bool DrawDebriefLog(DebriefMarks marks, DebriefPlayer p, Rect2 area, bool watching)
        {
            float rh = 22 * _scale, head = 28 * _scale;
            int rows = Mathf.Max(1, (int)((area.Size.Y - head - 6 * _scale) / rh));
            rows = Mathf.Min(rows, Mathf.Max(1, marks.Markers.Count));
            var panel = R(area.Position.X, area.Position.Y, area.Size.X, head + rows * rh + 6 * _scale);
            Fill(panel, new Color(0, 0, 0, 0.5f));
            Text(R(panel.Position.X + 8 * _scale, panel.Position.Y + 4 * _scale, panel.Size.X, 22 * _scale), $"<color=white>Events</color> <color=#aaaaaa>{marks.Markers.Count}</color>", _label);
            bool over = Hover(panel, out _);
            if (marks.Markers.Count == 0) return over;
            if (p.Playing) _logScroll = 0;
            if (over)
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
                if (Clicked(r, out _) && !watching) { marks.Go(p, e); _logScroll = 0; }
            }
            return over;
        }
    }
}
