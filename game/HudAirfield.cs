using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The airfield of attack and defend on the HUD: its mark out in the world and on the TSD, the one line with what it has
    /// left, how the match ended, and the front page's picture of it. No range anywhere: it is read off the TSD's rings.
    /// </summary>
    public partial class Hud
    {
        private float _fieldTrail = 1f; // the health line's white part: what it just lost

        /// <summary>One line right of the score: the airfield's health, in the colour of the side that holds it.</summary>
        private void DrawFieldStatus(World w)
        {
            var g = w.Airfield;
            if (g == null) return;
            float share = _view.Live ? Root.FieldShare : g.Share;
            if (share > _fieldTrail || _view.Jumped) _fieldTrail = share;
            _fieldTrail = Mathf.MoveToward(_fieldTrail, share, (float)GetProcessDeltaTime() * 0.12f);
            Color c = Visuals.TeamColor(g.Team).Lightened(0.25f);
            float x = W / 2f + 150 * _scale, y = 10 * _scale, len = 110 * _scale;
            var word = _label.With(c);
            word.VCenter = true;
            Text(R(x, y, 90 * _scale, 26 * _scale), "AIRBASE", word);
            var bar = R(x + 84 * _scale, y + 8 * _scale, len, 9 * _scale);
            Fill(bar.Grow(1.5f * _scale), new Color(0, 0, 0, 0.45f));
            Fill(R(bar.Position.X, bar.Position.Y, len * _fieldTrail, bar.Size.Y), Colors.White);
            Bar(bar, share, c);
            Text(R(bar.End.X + 8 * _scale, y, 60 * _scale, 26 * _scale), $"{Mathf.Ceil(share * 100f):0}%", word);
            // Which side we are on, for the first seconds, clear of the jet and the marks round the nose.
            if (_view.Live && w.Time < 8f && _view.Me.Alive && !_view.TsdLarge)
            {
                bool defend = g.Team == _view.Me.Team;
                Text(R(0, H * 0.25f, W, 40 * _scale), $"ROUND {w.Round + 1}: {(defend ? "DEFEND THE AIRBASE" : "ATTACK THE AIRBASE")}", _big);
                Text(R(0, H * 0.25f + 40 * _scale, W, 28 * _scale), w.TimeToBeat is float took
                    ? defend ? $"You took theirs in {Clock(took)}. Hold yours longer than that to win, or until the carrier group arrives in {Clock(w.TimeLimit)}." : $"They took yours in {Clock(took)}. Take theirs sooner to win the match."
                    : defend ? $"A carrier group comes to help in {Clock(w.TimeLimit)}. Hold until then." : $"Destroy it before the carrier group arrives in {Clock(w.TimeLimit)}.", _labelCenter);
                if (!defend) Text(R(0, H * 0.25f + 66 * _scale, W, 28 * _scale), $"Pick the base ({InputReader.Prompt(Bind.NextTarget)}), fly the bomb mark onto it, drop ({InputReader.Prompt(Bind.Missile)}).", _labelCenter);
            }
        }

        private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        /// <summary>Left of the score: the round, and what the clock runs to.</summary>
        private void DrawRound(World w) => Text(R(W / 2f - 430 * _scale, 10 * _scale, 310 * _scale, 26 * _scale), $"<color=#cccccc>ROUND {w.Round + 1} OF 2 · CARRIER GROUP ARRIVES IN</color>", _small.Centered());

        /// <summary>The carrier group on the TSD, on its side's colour: a ship's outline with its bow the way it sails.</summary>
        private void DrawTsdShips(World w, Aircraft me, float z, TextStyle text, bool large)
        {
            if (w.Airfield == null || !TsdPoint(me, CarrierGroup.Position(w, 0, w.Time), out var p)) return;
            Color c = w.DefendingTeam == me.Team ? TsdFriend : TsdEnemy;
            Relative(me, CarrierGroup.Course(w), out float along, out float right);
            var bow = new Vector2(right, -along).Normalized() * 8f * z * _scale;
            var side = bow.Orthogonal() * 0.4f;
            DrawPolyline(new[] { p + bow, p + bow * 0.3f + side, p - bow + side, p - bow - side, p + bow * 0.3f - side, p + bow }, c, 1.5f * z * _scale, true);
            if (large) Text(R(p.X + 12 * z * _scale, p.Y - 7 * z * _scale, 110 * z * _scale, 14 * z * _scale), "Carrier group", text.With(c));
        }

        /// <summary>What decided a match of two rounds, for the results screen.</summary>
        private static string RoundsSummary(World w)
        {
            RoundResult a = w.FirstRound, b = RoundResult.Of(w);
            int attackedFirst = w.DefendingTeam;
            string One(in RoundResult r, int attackers) => r.Winner == attackers ? $"{World.TeamName(attackers)} took the base in {Clock(r.Ticks / SimConfig.TickRate)}"
                : $"{World.TeamName(attackers)} left it at {Mathf.Ceil(r.Left / 655.35f):0}%";
            return $"{One(a, attackedFirst)} · {One(b, 1 - attackedFirst)}";
        }

        /// <summary>Where the airfield is on the screen, and how far its marks stand off its middle.</summary>
        private bool FieldOnScreen(World w, out Vector2 at, out float off)
        {
            at = default;
            off = 0f;
            var g = w.Airfield;
            if (g == null || !g.Alive) return false;
            Vector3 p = g.AimPoint.G();
            if (!Project(p, out at)) return false;
            float round = g.Radius / Mathf.Max(Root.Cam.Position.DistanceTo(p), 1f) * H / (2f * Mathf.Tan(Mathf.DegToRad(Root.Cam.Fov * 0.5f)));
            off = Mathf.Clamp(round, 15 * _scale, H * 0.22f);
            return true;
        }

        /// <summary>
        /// Its mark out in the world, in its side's colour: over the field once that is bigger than the mark, so the buildings
        /// stay clear to aim at. Designated, it wears the same corner brackets as a jet.
        /// </summary>
        private void DrawFieldMark(World w, Aircraft me)
        {
            if (!FieldOnScreen(w, out var p, out float off)) return;
            var g = w.Airfield;
            float r = 8 * _scale, up = Mathf.Max(0f, off - 15 * _scale);
            var at = up > 0f ? p - new Vector2(0, Mathf.Min(up * 1.2f, off) + 9 * _scale) : p;
            AirfieldMark(at, r, Mathf.Pi / 4f, Visuals.TeamColor(g.Team), 2.2f * _scale);
            if (_view.DesignatedId == g.Id) TsdBrackets(p, off, Designator);
        }

        /// <summary>
        /// Where a bomb dropped now would land, while the base is what we have designated and there is one to drop: a cross in a
        /// ring on the ground, on a line down from where the jet is going. Green with DROP by it when it would hurt the base.
        /// The bomb falls steeply, so from high level flight that is under the screen: then an arrow at the bottom edge.
        /// </summary>
        private void DrawBombMark(World w, Aircraft me, Vector3 mePos)
        {
            var g = w.GetGround(_view.DesignatedId);
            if (me.Bombs <= 0 || !World.Hostile(g, me.Team) || !Bombing.Impact(w, me, out var land, out _)) return;
            bool seen = Project(land.G(), out var p);
            if (!seen && (Root.Cam.IsPositionBehind(land.G()) || p.Y < H)) return;
            bool on = SimMath.Flat(land - g.Position).Length() <= AirfieldDef.BombReach;
            Color c = on ? HudGreen : Amber;
            float r = 13 * _scale;
            if (!seen)
            {
                p = new Vector2(Mathf.Clamp(p.X, W * 0.3f, W * 0.7f), H - 60 * _scale);
                DrawPolyline(new[] { p + new Vector2(-r, -r * 0.6f), p + new Vector2(0f, r * 0.6f), p + new Vector2(r, -r * 0.6f) }, c, 3f * _scale, true);
                Text(R(p.X + r + 8 * _scale, p.Y - 14 * _scale, 160 * _scale, 28 * _scale), on ? "DROP" : "BOMB", _label.With(c));
                return;
            }
            if (Project(mePos + me.Velocity.G().Normalized() * _view.AimRange, out var from) && from.DistanceTo(p) > r) DrawLine(from, p + (from - p).Normalized() * r, new Color(c, 0.6f), 2f * _scale, true);
            Circle(p, r, c, 2.5f * _scale);
            DrawLine(p - new Vector2(r * 0.6f, 0f), p + new Vector2(r * 0.6f, 0f), c, 2f * _scale, true);
            DrawLine(p - new Vector2(0f, r * 0.6f), p + new Vector2(0f, r * 0.6f), c, 2f * _scale, true);
            if (on) Text(R(p.X + r + 8 * _scale, p.Y - 14 * _scale, 120 * _scale, 28 * _scale), "DROP", _label.With(c));
        }

        /// <summary>The chart maker's airfield: a ring with its runway through it.</summary>
        private void AirfieldMark(Vector2 at, float r, float lie, Color c, float width)
        {
            var d = Vector2.FromAngle(lie) * r * 1.7f;
            var ink = new Color(0, 0, 0, 0.5f);
            Circle(at, r, ink, width + 3f);
            DrawLine(at - d, at + d, ink, width * 1.6f + 3f, true);
            Circle(at, r, c, width);
            DrawLine(at - d, at + d, c, width * 1.6f, true);
        }

        /// <summary>On the TSD: friend or enemy coloured, its runway lying as it does from here; off the display, on its edge like a jet.</summary>
        private void DrawTsdField(World w, Aircraft me, float z, TextStyle text, bool large)
        {
            var g = w.Airfield;
            if (g == null) return;
            bool friend = g.Team == me.Team, alive = g.Alive;
            Color c = !alive ? Colors.Gray : friend ? TsdFriend : TsdEnemy;
            bool inside = TsdPoint(me, g.Position, out var p);
            bool picked = _view.DesignatedId == g.Id, hover = _tsdHover == g.Id;
            if (large && World.Hostile(g, me.Team)) _tsdPicks.Add((g.Id, p));
            if (picked || hover) TsdBrackets(p, 14 * z * _scale, picked ? Designator : new Color(Designator, 0.45f));
            Relative(me, SimMath.Yaw(SimMath.Forward, g.Heading), out float along, out float right);
            AirfieldMark(p, (inside ? 6f : 4f) * z * _scale, new Vector2(right, -along).Angle(), c, 1.6f * z * _scale);
            if (me.LockTargetId == g.Id) Box(R(p.X - 11 * z * _scale, p.Y - 11 * z * _scale, 22 * z * _scale, 22 * z * _scale), Colors.White, 1);
            if (!inside) { if (alive) _tsdOff.Add((p, SimMath.Flat(g.Position - me.Position).Length(), picked, c)); return; }
            if (!large) return; // the health line says the rest
            var tag = R(p.X + 18 * z * _scale, p.Y - 7 * z * _scale, 80 * z * _scale, 14 * z * _scale);
            if (tag.End.X > _tsdPlot.End.X) tag.Position = new Vector2(p.X - 98 * z * _scale, tag.Position.Y);
            _tsdTags.Add(tag);
            Text(tag, g.Name, text.With(c));
        }

        /// <summary>How an attack and defend match ended, in the order the rules look (World.CheckAirfield).</summary>
        private string FieldOutcome(World w)
        {
            if (Root.FieldShare <= 0f) return "The airbase was destroyed";
            if (w.AliveCount(1 - w.DefendingTeam) == 0) return "The attackers are all down: the airbase held";
            if (w.Time >= w.TimeLimit) return "The carrier group arrived: the airbase held";
            return "The defenders are all down";
        }

        /// <summary>Rules card: red jets run in on blue's field, one is met on the way, and a missile and the guns take their share of it.</summary>
        private void PicField()
        {
            float t = Loop(7f);
            var c = new Vector2(150f, 112f);
            // The field from above.
            DrawRect(new Rect2(c.X - 112, c.Y - 62, 224, 124), new Color(0.3f, 0.45f, 0.2f, 0.35f));
            DrawRect(new Rect2(c.X - 104, c.Y + 26, 208, 18), new Color(0.16f, 0.17f, 0.19f));
            for (int i = 0; i < 9; i++) DrawRect(new Rect2(c.X - 92 + i * 21, c.Y + 34, 12, 2), Colors.White);
            DrawRect(new Rect2(c.X - 40, c.Y - 34, 80, 48), new Color(0.45f, 0.45f, 0.43f));
            float hit = Step(3.1f, 3.3f, t), guns = Step(4.6f, 5.6f, t);
            for (int i = 0; i < 3; i++) DrawRect(new Rect2(c.X - 34 + i * 25, c.Y - 30, 18, 22), i == 1 && hit > 0f ? new Color(0.14f, 0.12f, 0.11f) : BlueJet.Darkened(0.15f));
            var aim = c + new Vector2(0, -19);
            // A red jet drops a bomb and turns away; another comes in on the guns; blue meets a third.
            var a = new Vector2(400f - 62f * Mathf.Min(t, 2f), 40f);
            if (t > 2f) a += new Vector2(-20f, -34f) * (t - 2f) * 1.4f;
            if (a.Y > -6f) Dart(a, t > 2f ? -2.1f : 2.9f, RedJet, 11f);
            float fly = Step(1.6f, 3.1f, t);
            if (fly is > 0f and < 1f)
            {
                var from = new Vector2(300f, 42f);
                DrawCircle(from.Lerp(aim, fly), Mathf.Lerp(7f, 4f, fly), new Color(0.75f, 0.78f, 0.6f)); // smaller as it falls away
            }
            if (t is > 3.1f and < 4f) DrawCircle(aim, 10f + 22f * (t - 3.1f), new Color(1f, 0.6f, 0.2f, 0.9f * (4f - t)));
            else if (t >= 4f) for (int i = 0; i < 5; i++) { float s = (Loop(2f) / 2f + i / 5f) % 1f; DrawCircle(aim + new Vector2(16f * s, -44f * s), 5f + 9f * s, new Color(0.1f, 0.1f, 0.1f, 0.6f * (1f - s))); }
            if (t > 3.4f)
            {
                var b = new Vector2(430f - 62f * (t - 3.4f), 160f - 14f * (t - 3.4f));
                Dart(b, Mathf.Pi + 0.22f, RedJet, 11f);
                if (guns is > 0f and < 1f)
                    for (int i = 0; i < 4; i++) { float f = (Loop(0.4f) / 0.4f + i) / 4f; var q = c + new Vector2(38f, -4f); DrawLine(b.Lerp(q, f), b.Lerp(q, Mathf.Min(1f, f + 0.12f)), new Color(1f, 0.85f, 0.4f), 2.5f, true); }
            }
            float r = t * 0.9f + 0.5f;
            Dart(c + new Vector2(Mathf.Cos(r) * 122f, Mathf.Sin(r) * 72f), Mathf.Atan2(Mathf.Cos(r) * 72f, -Mathf.Sin(r) * 122f), BlueJet, 11f);
            // What it has left, as on the HUD.
            float left = 1f - 0.3f * hit - 0.25f * guns;
            Word(66f, 204f, "AIRBASE", BlueJet.Lightened(0.25f), 14f);
            var bar = new Rect2(112f, 198f, 220f, 12f);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(new Rect2(bar.Position, new Vector2(bar.Size.X * left, bar.Size.Y)), BlueJet.Lightened(0.25f));
        }
    }
}
