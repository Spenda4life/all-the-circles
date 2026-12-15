using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The cartoon theme's missile cues (<see cref="ShotQuality"/>, <see cref="MissileDef.Grip"/>), read like hit points.
    /// Attacking: the lock a shot would start with, built from its aspect, its charge and the target's heat, against a mark for
    /// what their best defence takes off. Defending: a master caution at the launch, then the missile's lock on you as a bar
    /// the target's heat feeds and your turning and flares drain, each rate shown, a mark where it will be when the missile
    /// arrives, and which effort is enough.
    /// </summary>
    public partial class Hud
    {
        private const float RateEvery = 0.12f; // s between shot fly-outs: cheap, but not every frame

        private float _rateAt = -1f;
        private ShotQuality.Read _read;
        private int _rateTarget = -1;
        private int _gripId = -1;
        private float _trail, _trailAt, _planAt = -1f;
        private ShotQuality.Plan _plan;

        /// <summary>Red through yellow to green.</summary>
        private static Color Odds(float p) => p < 0.5f ? new Color(1f, 0.35f, 0.25f).Lerp(new Color(1f, 0.85f, 0.3f), p * 2f)
                                                       : new Color(1f, 0.85f, 0.3f).Lerp(new Color(0.45f, 1f, 0.55f), (p - 0.5f) * 2f);

        /// <summary>The lock box and, under it, the shot: a bar of how much of their best defence it takes, and a word.</summary>
        private void DrawShot(World w, Aircraft me)
        {
            var t = w.Get(me.LockTargetId);
            if (t == null || !t.Alive) t = w.Get(Root.DesignatedId);
            bool denied = w.Time < Root.DeniedUntil;
            string block = w.ShotBlocker(me);
            if (t == null || !t.Alive || me.Missiles <= 0 || !Project(Root.InterpPosition(t), out var p))
            {
                if (denied && block != null) Text(R(0, H / 2f + 30 * _scale, W, 36 * _scale), block, _big.With(Warn).Centered());
                return;
            }
            if (t.Id != _rateTarget || w.Time - _rateAt > RateEvery || w.Time < _rateAt)
            {
                _read = ShotQuality.Shot(me, t);
                _rateTarget = t.Id;
                _rateAt = w.Time;
            }
            float work = _read.Work;
            var parts = ShotQuality.StartLock(me, t); // live: the charge grows by the frame
            if (_read.Reaches) work = _read.Best <= 0f ? 99f : parts.Total / _read.Best;
            bool locked = me.LockTargetId == t.Id;
            bool tone = locked && me.LockProgress >= 1f;
            float range = System.Numerics.Vector3.Distance(me.Position, t.Position);
            Color c = work <= 0f ? new Color(0.65f, 0.65f, 0.65f) : Odds(Mathf.Min(work, 1f));
            if (!tone) c.A = 0.6f; // no tone yet: the rating is what the shot would be

            float r = (locked ? Mathf.Lerp(60f, 22f, Mathf.Min(me.LockProgress, 1f)) : 26f) * _scale;
            var box = R(p.X - r, p.Y - r, r * 2, r * 2);
            if (tone) Box(box, c, 3);
            else if (locked)
            {
                float k = r * 0.35f;
                foreach (var corner in new[] { box.Position, new Vector2(box.End.X, box.Position.Y), box.End, new Vector2(box.Position.X, box.End.Y) })
                {
                    var toward = (p - corner).Sign();
                    DrawLine(corner, corner + new Vector2(toward.X * k, 0), c, 2f, true);
                    DrawLine(corner, corner + new Vector2(0, toward.Y * k), c, 2f, true);
                }
            }

            // The lock it would start with, in its parts, on a scale of the most a lock can hold; the green mark is what their
            // best defence takes off by impact: past it, no escape.
            var d = me.MissileKind;
            float bw = 200 * _scale, bh = 10 * _scale, by = p.Y + r + 8 * _scale, bx = p.X - bw / 2f, px = bw / d.GripMax;
            Fill(R(bx, by, bw, bh), new Color(0f, 0f, 0f, 0.45f));
            float x = bx;
            void Part(float v, Color col) { if (v <= 0f) return; Fill(R(x, by, v * px, bh), col); x += v * px; }
            Part(parts.Base, new Color(0.6f, 0.65f, 0.75f));
            Part(parts.Aspect, new Color(1f, 0.85f, 0.3f));
            Part(parts.Charge, tone && me.LockCharge < 1f && Mathf.PosMod(Now, 0.3f) < 0.15f ? new Color(1f, 1f, 1f, 0.6f) : Colors.White);
            Part(parts.Heat, new Color(1f, 0.5f, 0.15f));
            Box(R(bx, by, bw, bh), new Color(1f, 1f, 1f, 0.5f), 1);
            if (_read.Reaches && _read.Best > 0f)
            {
                float mx = bx + Mathf.Min(_read.Best, d.GripMax) * px;
                Fill(R(mx - 1.5f * _scale, by - 5 * _scale, 3 * _scale, bh + 10 * _scale), Sweet);
            }
            string word = work <= 0f ? (range < 1200f ? "TOO CLOSE: GUNS" : "OUT OF REACH")
                : work < 0.35f ? "HOPE AND PRAY" : work < 0.7f ? "A CHANCE" : work < 1f ? "GOOD SHOT" : "NO ESCAPE";
            Text(R(p.X - 200 * _scale, by + bh + 2 * _scale, 400 * _scale, 30 * _scale), word, (tone && work >= 1f ? _big : _labelCenter).With(c).Centered());
            string why = work <= 0f ? "" : $"lock {parts.Total:0}  ·  aspect +{parts.Aspect:0}  charge +{parts.Charge:0}  heat +{parts.Heat:0}";
            if (!tone) why += locked ? "  · tone..." : "  · no tone";
            else if (me.LockCharge < 1f && work > 0f) why += "  · hold to charge";
            Text(R(p.X - 200 * _scale, by + bh + 30 * _scale, 400 * _scale, 20 * _scale), why, _small.With(new Color(c, 0.8f)).Centered());
            if (denied && block != null && block != "LOCKING")
                Text(R(p.X - 200 * _scale, by + bh + 52 * _scale, 400 * _scale, 36 * _scale), block, _big.With(Warn).Centered());
        }

        /// <summary>
        /// A missile on you: the master caution at launch, a red edge while it holds you, and the lock bar. Turning drains it
        /// (the hardest turn several times faster), each flare pair takes a visible chunk; empty, it is shaken off.
        /// </summary>
        private void DrawThreat(World w, Aircraft me)
        {
            bool caution = w.Time < Root.CautionUntil;
            bool flash = Mathf.PosMod(Now, 0.4f) < 0.22f;
            var m = ShotQuality.MostUrgent(w, me, out _);
            if (m == null && !caution) { _gripId = -1; return; }

            // The red edge: the whole screen says you are being shot at; thick and flashing at the launch.
            float edge = (caution ? 18f : 10f) * _scale;
            float pulse = caution ? (flash ? 0.9f : 0.45f) : 0.4f + 0.2f * Mathf.Sin(Now * 6f);
            Color red = new Color(Warn, pulse);
            Fill(R(0, 0, W, edge), red); Fill(R(0, H - edge, W, edge), red);
            Fill(R(0, 0, edge, H), red); Fill(R(W - edge, 0, edge, H), red);

            float y = 92 * _scale;
            if (caution) // solid for its whole time, its fill flashing: it must not be missed
            {
                var banner = R(W / 2f - 330 * _scale, y - 4 * _scale, 660 * _scale, 44 * _scale);
                Fill(banner, flash ? Warn : new Color(0.55f, 0.08f, 0.05f, 0.95f));
                Box(banner, Colors.White, 2);
                Text(R(banner.Position.X, banner.Position.Y + 6 * _scale, banner.Size.X, 34 * _scale), "MASTER CAUTION · MISSILE LAUNCH", _big.With(Colors.White).Centered());
            }
            if (m == null) return;

            if (m.Id != _gripId || w.Time - _planAt > RateEvery || w.Time < _planAt) { _plan = ShotQuality.Defence(m, me); _planAt = w.Time; }
            var plan = _plan;
            plan.Grip = m.Grip; // the bar itself is live
            if (Project(m.Position.G(), out var sp)) Diamond(sp, 10 * _scale, Warn);
            else Chevron(m.Position - me.Position, Warn, 26 * _scale);

            // Its effects now: the heat it sees feeds it, your turn and burning flares drain it. Like a hit-point bar, what you
            // have just taken off lingers in white before it falls away.
            ShotQuality.Rates(w, m, me, out float dot, out float heal);
            float turnHeal = ShotQuality.TurnHeal(m.Def, me), flareHeal = Mathf.Max(heal - turnHeal, 0f);
            if (m.Id != _gripId) { _gripId = m.Id; _trail = m.Grip; _trailAt = w.Time; }
            if (m.Grip >= _trail) { _trail = m.Grip; _trailAt = w.Time; }
            else if (w.Time - _trailAt > 0.5f) _trail = Mathf.Max(m.Grip, _trail - 60f * (float)GetProcessDeltaTime());

            var pilot = Root.Pilot;
            bool breaking = pilot != null && pilot.Defending;
            if (!caution)
                Text(R(0, y, W, 40 * _scale), $"{(breaking ? "BREAKING" : "MISSILE")}  {Mathf.Min(plan.ToGo, 99f):0.0}s", _big.With(breaking ? Spend : Warn).Centered());

            // The lock bar: its points left, on a scale of the most a lock can hold. The tick is where it will be when the missile
            // arrives at today's rates: at the left end, you will shake it.
            float max = m.Def.GripMax, net = heal - dot;
            float bw = 460 * _scale, bh = 22 * _scale, bx = (W - bw) / 2f, by = y + 46 * _scale, px = bw / max;
            Fill(R(bx, by, bw, bh), new Color(0.05f, 0.07f, 0.12f, 0.75f));
            Fill(R(bx, by, _trail * px, bh), Colors.White);
            Fill(R(bx, by, m.Grip * px, bh), net < 0f && Mathf.PosMod(Now, 0.5f) < 0.25f ? new Color(1f, 0.55f, 0.2f) : Warn);
            Box(R(bx, by, bw, bh), new Color(1f, 1f, 1f, 0.7f), 2);
            Text(R(bx - 70 * _scale, by + 1 * _scale, 64 * _scale, 20 * _scale), "LOCK", _labelCenter.With(Warn));
            Text(R(bx + 6 * _scale, by + 1 * _scale, 80 * _scale, 20 * _scale), $"{m.Grip:0}", _small.With(Colors.White));
            float atImpact = m.Grip - net * Mathf.Min(plan.ToGo, 30f);
            bool winning = atImpact <= 0f;
            float tx = bx + px * Mathf.Clamp(atImpact, 0f, max);
            Fill(R(tx - 2 * _scale, by - 6 * _scale, 4 * _scale, bh + 12 * _scale), winning ? Sweet : Colors.White);
            // Its effects, as a buff and a debuff would read: your heat feeding it, your turn and flares draining it.
            Fill(R(bx + bw + 4 * _scale, by - 9 * _scale, 250 * _scale, 40 * _scale), new Color(0.05f, 0.07f, 0.12f, 0.7f));
            Text(R(bx + bw + 8 * _scale, by - 8 * _scale, 240 * _scale, 18 * _scale), $"HEAT  +{dot:0}/s", _small.With(new Color(1f, 0.55f, 0.2f)));
            Text(R(bx + bw + 8 * _scale, by + 10 * _scale, 240 * _scale, 18 * _scale),
                $"TURN  -{turnHeal:0}/s{(flareHeal > 0.5f ? $"   FLARES  -{flareHeal:0}/s" : "")}", _small.With(Sweet));

            // What is enough: the cheapest effort that empties the bar before it arrives is lit.
            string Key(Bind b, string pad) => InputReader.Prompt(K(b), pad);
            string[] names = { "SUSTAINED TURN", $"MAX TURN  hold {Key(Bind.PullToLimit, "LB")}", $"MAX TURN + FLARES  {Key(Bind.Flares, "LT")}" };
            float[] drains = { plan.Sustained, plan.MaxTurn, plan.MaxTurnAndFlares };
            int need = 0;
            while (need < drains.Length - 1 && !plan.Beats(drains[need])) need++;
            float cw = 200 * _scale, ch = 40 * _scale, cg = 10 * _scale;
            float cx = (W - (3 * cw + 2 * cg)) / 2f, cy = by + bh + 14 * _scale;
            for (int i = 0; i < names.Length; i++)
            {
                bool enough = plan.Beats(drains[i]), lit = i == need;
                Color c = enough ? Sweet : Warn;
                if (!lit) c.A = 0.8f;
                var rr = R(cx + i * (cw + cg), cy, cw, ch);
                Fill(rr, new Color(0.05f, 0.07f, 0.12f, lit ? 0.85f : 0.7f));
                Fill(R(rr.Position.X, rr.End.Y - 5 * _scale, cw * Mathf.Clamp(drains[i] / Mathf.Max(plan.Grip, 0.01f), 0f, 1f), 5 * _scale), c);
                Box(rr, c, lit ? 3 : 1);
                Text(R(rr.Position.X, rr.Position.Y + 3 * _scale, cw, 18 * _scale), names[i], _small.With(c).Centered());
                Text(R(rr.Position.X, rr.Position.Y + 17 * _scale, cw, 18 * _scale), enough ? "enough" : "not enough", _small.With(c).Centered());
            }
            string verdict = winning ? "keep it up: you will shake it"
                : plan.Beats(drains[need]) ? (need == 0 ? "keep turning: it beats it and keeps your energy"
                    : need == 1 ? $"cash in: hold {Key(Bind.PullToLimit, "LB")}, it costs speed" : $"everything: hold {Key(Bind.PullToLimit, "LB")} and pump flares")
                : "nothing is enough: everything you have, and pray";
            Text(R(0, cy + ch + 6 * _scale, W, 22 * _scale), verdict, _labelCenter.With(winning || plan.Beats(drains[need]) ? Ink : Warn));
            float chunk = ShotQuality.FlarePair(m.Def, me, m.Position);
            string flares = me.Flares <= 0 ? "no flares left: only the turn"
                : $"{me.Flares} flares · a pair takes {chunk:0}" + (me.Temperature > 1.3f ? " · you run hot: flares weak, and it feeds on you" : chunk >= m.Def.GripFlare * 0.95f ? " · on the beam: flares at their best" : " · turn to the beam: less heat, better flares");
            Text(R(0, cy + ch + 28 * _scale, W, 22 * _scale), flares, _small.With(new Color(Ink, 0.85f)).Centered());
        }
    }
}
