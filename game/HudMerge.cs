using AllTheCircles.Sim;
using Godot;
using SVec3 = System.Numerics.Vector3;
using SQuat = System.Numerics.Quaternion;

namespace AllTheCircles.Game
{
    /// <summary>Which merge cue the HUD draws (experiment, branch experiment/merge-awareness). Key 4 cycles them in flight.</summary>
    public enum MergeCue { Off, OnJet, Panel, Callout }

    /// <summary>
    /// Merge awareness (experiment): inside <see cref="CueRange"/> of a bandit, show what he is doing so you can react.
    /// The bandit is the designated one (today the missile lock target; Tab designation when that lands), else the nearest.
    /// Three looks to compare: cues drawn on the jet itself, a top-down panel with both flight paths, and plain-word callouts.
    /// </summary>
    public partial class Hud
    {
        public static MergeCue Merge = MergeCue.OnJet;
        private const float CueRange = 2f * Conv.NauticalMile;

        private static readonly Color NoseOn = new Color(1f, 0.3f, 0.25f);
        private static readonly Color Cue = new Color(1f, 0.85f, 0.35f);

        /// <summary>The bandit the cues are about: the designated (locked) one inside the range, else the nearest known.</summary>
        private Aircraft MergeBandit(World w, Aircraft me)
        {
            var locked = w.Get(me.LockTargetId);
            if (locked != null && locked.Alive && SVec3.Distance(locked.Position, me.Position) < CueRange) return locked;
            Aircraft best = null;
            float bd = CueRange;
            foreach (var id in me.KnownContacts)
            {
                var a = w.Get(id);
                if (a == null || !a.Alive || a.Team == me.Team) continue;
                float d = SVec3.Distance(a.Position, me.Position);
                if (d < bd) { bd = d; best = a; }
            }
            return best;
        }

        /// <summary>What the bandit is doing, read from the sim (true values; the experiment does not model a sensor).</summary>
        private struct BanditRead
        {
            public float Range, HisNose, MyNose, G, TurnDegS, MyTurnDegS, DSpeedKt, DAltFt, SpeedKt, NosePitch;
            public float LiftOnMe; // -1..1: +1 his lift vector points straight at you (he is pulling into you)
        }

        private static BanditRead Read(Aircraft me, Aircraft b)
        {
            var rel = b.Position - me.Position;
            var toMe = SimMath.SafeNormalize(-rel, SimMath.Forward);
            var r = new BanditRead
            {
                Range = rel.Length(),
                HisNose = Mathf.RadToDeg(SimMath.Angle(b.Forward, -rel)),
                MyNose = Mathf.RadToDeg(SimMath.Angle(me.Forward, rel)),
                G = b.LoadFactor,
                TurnDegS = Mathf.RadToDeg(b.TurnRate),
                MyTurnDegS = Mathf.RadToDeg(me.TurnRate),
                SpeedKt = b.Speed * Conv.Knots,
                DSpeedKt = (b.Speed - me.Speed) * Conv.Knots,
                DAltFt = (b.Position.Y - me.Position.Y) * Conv.Feet,
                NosePitch = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(b.Forward.Y, -1f, 1f))),
            };
            // The lift vector: the part of his up axis across his flight path, i.e. which way he is pulling.
            var dir = SimMath.SafeNormalize(b.Velocity, b.Forward);
            var up = b.Body.Up;
            var lift = SimMath.SafeNormalize(up - dir * SVec3.Dot(up, dir), up);
            var across = SimMath.SafeNormalize(toMe - dir * SVec3.Dot(toMe, dir), toMe); // toward me, across his path
            r.LiftOnMe = SVec3.Dot(lift, across);
            return r;
        }

        /// <summary>A world direction as a screen direction (y down), ignoring perspective.</summary>
        private Vector2 ScreenDir(Vector3 v)
        {
            var basis = Root.Cam.GlobalTransform.Basis;
            var d = new Vector2(v.Dot(basis.X), -v.Dot(basis.Y));
            return d.LengthSquared() > 1e-6f ? d.Normalized() : Vector2.Zero;
        }

        /// <summary>Where the bandit is on screen, or on the edge ring when he is off it.</summary>
        private Vector2 BanditPoint(Aircraft b, out bool onScreen)
        {
            var p = Root.InterpPosition(b);
            onScreen = Project(p, out var sp);
            if (onScreen) return sp;
            Vector3 local = Root.Cam.GlobalTransform.AffineInverse() * p;
            Vector2 dir = new Vector2(local.X, -local.Y).Normalized();
            return new Vector2(W / 2f, H / 2f) + dir * Mathf.Min(W, H) * 0.42f;
        }

        private static string TurnWord(BanditRead r)
        {
            string hard = r.G > 5.5f ? "HARD" : r.G > 3f ? "" : "EASY";
            if (r.G < 1.6f) return "STRAIGHT";
            string way = r.LiftOnMe > 0.35f ? "INTO YOU" : r.LiftOnMe < -0.35f ? "AWAY" : "ACROSS";
            return $"{hard} {way}".Trim();
        }

        private void Arrow(Vector2 from, Vector2 to, Color c, float width)
        {
            DrawLine(from, to, c, width, true);
            var d = (to - from).Normalized();
            if (d == Vector2.Zero) return;
            var n = new Vector2(-d.Y, d.X);
            float k = 7 * _scale;
            DrawLine(to, to - d * k + n * k * 0.6f, c, width, true);
            DrawLine(to, to - d * k - n * k * 0.6f, c, width, true);
        }

        private void DrawMergeCues(World w, Aircraft me)
        {
            if (Merge == MergeCue.Off) return;
            var b = MergeBandit(w, me);
            if (b == null) return;
            var r = Read(me, b);
            switch (Merge)
            {
                case MergeCue.OnJet: DrawCueOnJet(b, r); break;
                case MergeCue.Panel: DrawCuePanel(me, b, r); break;
                case MergeCue.Callout: DrawCueCallout(b, r); break;
            }
        }

        // ---------------------------------------------------------------- A: on the jet

        /// <summary>
        /// On the bandit: his lift vector as an arrow (length grows with g, red when he pulls into you), a stub where his nose
        /// points, and two short lines under him: is his nose on you, and his energy against yours.
        /// </summary>
        private void DrawCueOnJet(Aircraft b, BanditRead r)
        {
            var at = BanditPoint(b, out bool on);
            var rot = Root.InterpRotation(b);
            bool noseOn = r.HisNose < 30f;
            Color lc = r.LiftOnMe > 0.35f ? NoseOn : Cue;

            var liftDir = ScreenDir(rot * Vector3.Up);
            float len = (22f + 8f * Mathf.Clamp(r.G, 1f, 9f)) * _scale;
            var tip = at + liftDir * len;
            Arrow(at + liftDir * 16 * _scale, tip, lc, 3f);
            Text(R(tip.X - 30 * _scale, tip.Y - (liftDir.Y > 0 ? -4 : 22) * _scale, 60 * _scale, 18 * _scale), $"{r.G:0.0}G", _small.With(lc).Centered());

            var noseDir = ScreenDir(rot * Vector3.Forward);
            var n0 = at + noseDir * 16 * _scale;
            DrawDashedLine(n0, n0 + noseDir * 34 * _scale, new Color(1, 1, 1, 0.8f), 2f, 5f * _scale);

            float y = at.Y - (on ? 72 : 60) * _scale; // above him: the lock ring writes under him
            Fill(R(at.X - 80 * _scale, y - 2 * _scale, 160 * _scale, 36 * _scale), new Color(0, 0, 0, 0.45f));
            string nose = noseOn ? "NOSE ON YOU" : $"NOSE {r.HisNose:0}° OFF";
            Text(R(at.X - 120 * _scale, y, 240 * _scale, 18 * _scale), $"<b>{nose}</b>", _small.With(noseOn ? NoseOn : Cue).Centered());
            Text(R(at.X - 120 * _scale, y + 16 * _scale, 240 * _scale, 18 * _scale),
                $"{Signed(r.DSpeedKt, "kt")}   {Signed(r.DAltFt, "ft", 100)}", _small.With(Cue).Centered());
        }

        private static string Signed(float v, string unit, float round = 5f)
        {
            float q = Mathf.Round(v / round) * round;
            return $"{(q >= 0 ? "+" : "−")}{Mathf.Abs(q):#,0} {unit}";
        }

        // ---------------------------------------------------------------- B: top-down panel

        /// <summary>
        /// A heading-up plan view of the fight at the bottom centre: both jets with their paths for the next few seconds if
        /// each keeps the turn it is in, and the numbers that decide who wins the turn.
        /// </summary>
        private void DrawCuePanel(Aircraft me, Aircraft b, BanditRead r)
        {
            float pw = 390 * _scale, ph = 220 * _scale;
            var rect = R(20 * _scale, H - ph - 160 * _scale, pw, ph); // left, above the stores box
            Fill(rect, new Color(0, 0.06f, 0, 0.6f));
            Box(rect, new Color(Cue, 0.7f), 1);
            float pr = ph / 2f - 14 * _scale;
            var c = new Vector2(rect.Position.X + 14 * _scale + pr, rect.GetCenter().Y);
            float span = Mathf.Max(0.5f * Conv.NauticalMile, r.Range * 1.5f); // zooms in as the range closes
            var ring = new Color(Cue, 0.25f);
            Circle(c, pr, ring, 1);
            Circle(c, pr * 0.5f, ring, 1);
            Text(R(rect.Position.X + 6 * _scale, rect.Position.Y + 3 * _scale, 200 * _scale, 16 * _scale), $"MERGE  ring {Conv.Nm(span * 0.5f)}", _small.With(Cue));

            Vector2 Plot(SVec3 world) { Relative(me, SimMath.Flat(world - me.Position), out var f, out var rt); var v = new Vector2(rt, -f) / span * pr; return v.Length() > pr ? v.Normalized() * pr : v; }

            DrawPath(me, c, Plot, HudGreen);
            DrawPath(b, c, Plot, r.LiftOnMe > 0.35f ? NoseOn : Cue);

            // Right column: the numbers, his against yours.
            float x = c.X + pr + 18 * _scale, y = rect.Position.Y + 22 * _scale, lh = 22 * _scale, cw = rect.End.X - x - 8 * _scale;
            var head = _small.With(new Color(1, 1, 1, 0.6f));
            Text(R(x + cw * 0.38f, y, cw * 0.3f, lh), "HIM", head);
            Text(R(x + cw * 0.70f, y, cw * 0.3f, lh), "YOU", head);
            void Row(string label, string his, string mine, Color hc)
            {
                y += lh;
                Text(R(x, y, cw * 0.4f, lh), label, _small.With(new Color(1, 1, 1, 0.75f)));
                Text(R(x + cw * 0.38f, y, cw * 0.34f, lh), $"<b>{his}</b>", _small.With(hc));
                Text(R(x + cw * 0.70f, y, cw * 0.3f, lh), mine, _small.With(HudGreen));
            }
            Row("NOSE", $"{r.HisNose:0}°", $"{r.MyNose:0}°", r.HisNose < 30f ? NoseOn : Cue);
            Row("TURN", $"{r.TurnDegS:0} °/s", $"{r.MyTurnDegS:0} °/s", r.TurnDegS > r.MyTurnDegS + 1f ? NoseOn : Cue);
            Row("G", $"{r.G:0.0}", $"{me.LoadFactor:0.0}", Cue);
            Row("SPEED", $"{r.SpeedKt:0} kt", $"{me.Speed * Conv.Knots:0} kt", Cue);
            Row("ALT", Signed(r.DAltFt, "ft", 100), "", Cue);
            y += lh * 1.2f;
            Text(R(x, y, cw, lh), $"<b>{TurnWord(r)}</b>", _label.With(r.LiftOnMe > 0.35f ? NoseOn : Cue));
        }

        /// <summary>A jet's symbol and its next 8 s if it holds its turn (velocity swung at its turn rate about its pull).</summary>
        private void DrawPath(Aircraft a, Vector2 c, System.Func<SVec3, Vector2> plot, Color col)
        {
            var pos = a.Position;
            var v = a.Velocity;
            var dir = SimMath.SafeNormalize(v, a.Forward);
            var up = a.Body.Up;
            var lift = SimMath.SafeNormalize(up - dir * SVec3.Dot(up, dir), up);
            var axis = SimMath.SafeNormalize(SVec3.Cross(dir, lift), SimMath.Up); // swings v toward the lift vector
            const float dt = 0.25f;
            var step = SQuat.CreateFromAxisAngle(axis, a.TurnRate * dt);
            for (int i = 1; i <= 32; i++)
            {
                v = SVec3.Transform(v, step);
                pos += v * dt;
                var p = c + plot(pos);
                if (i % 2 == 0) Fill(R(p.X - 1.5f, p.Y - 1.5f, 3, 3), new Color(col, 1f - i / 40f));
            }
            // The jet: a small arrow along its flat heading.
            var at = c + plot(a.Position);
            var hd = plot(a.Position + SimMath.Flat(dir) * 200f) - plot(a.Position);
            hd = hd.LengthSquared() > 1e-6f ? hd.Normalized() : Vector2.Up;
            var n = new Vector2(-hd.Y, hd.X);
            float s = 8 * _scale;
            DrawColoredPolygon(new[] { at + hd * s, at - hd * s * 0.7f + n * s * 0.6f, at - hd * s * 0.7f - n * s * 0.6f }, col);
        }

        // ---------------------------------------------------------------- C: callouts

        /// <summary>
        /// Plain words, like a wingman's call: one line under the gun cross that says what the bandit is doing, and a small
        /// arrow on him showing which way he turns as you see it.
        /// </summary>
        private void DrawCueCallout(Aircraft b, BanditRead r)
        {
            var at = BanditPoint(b, out _);
            var rot = Root.InterpRotation(b);
            bool threat = r.HisNose < 30f || r.LiftOnMe > 0.35f;
            Color col = threat ? NoseOn : Cue;
            if (r.G >= 1.6f) Arrow(at, at + ScreenDir(rot * Vector3.Up) * 40 * _scale, col, 3f);

            string nose = r.HisNose < 30f ? "NOSE ON YOU" : r.NosePitch > 20f ? "NOSE HIGH" : r.NosePitch < -20f ? "NOSE LOW" : "NOSE LEVEL";
            string energy = r.DSpeedKt > 25f ? "FASTER" : r.DSpeedKt < -25f ? "SLOWER" : "SAME SPEED";
            string alt = Mathf.Abs(r.DAltFt) < 500f ? "CO-ALT" : r.DAltFt > 0 ? "ABOVE" : "BELOW";
            float y = H * 0.22f; // under the heading tape and warnings, clear of your own jet
            Fill(R(W / 2f - 330 * _scale, y - 4 * _scale, 660 * _scale, 56 * _scale), new Color(0, 0, 0, 0.5f));
            Text(R(0, y, W, 30 * _scale), $"<b>BANDIT {TurnWord(r)} · {nose}</b>", _label.With(col).Centered());
            Text(R(0, y + 26 * _scale, W, 24 * _scale),
                $"{energy} {Signed(r.DSpeedKt, "kt")} · {alt} {Signed(r.DAltFt, "ft", 100)} · {r.G:0.0} G · {r.TurnDegS:0}°/s vs your {r.MyTurnDegS:0}°/s",
                _small.With(Cue).Centered());
        }
    }
}
