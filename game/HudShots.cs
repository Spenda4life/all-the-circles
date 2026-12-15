using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The cartoon theme's missile cues (<see cref="ShotQuality"/>, <see cref="MissileDef.Grip"/>). Attacking: how much of the
    /// target's best defence a shot takes, so a hope-and-pray shot looks nothing like a sure one. Defending: a master caution
    /// at the launch, then the missile's lock on you as a bar that your turning and flares visibly drain, a mark where it will
    /// be when the missile arrives at the rate you are draining it, and which effort is enough.
    /// </summary>
    public partial class Hud
    {
        private const float RateEvery = 0.12f; // s between shot fly-outs: cheap, but not every frame

        private float _rateAt = -1f, _work;
        private int _rateTarget = -1;
        private int _gripId = -1;
        private float _gripPrev, _gripAt, _drain, _chunkUntil, _planAt = -1f;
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
                _work = ShotQuality.Work(me, t);
                _rateTarget = t.Id;
                _rateAt = w.Time;
            }
            bool locked = me.LockTargetId == t.Id;
            bool tone = locked && me.LockProgress >= 1f;
            float range = System.Numerics.Vector3.Distance(me.Position, t.Position);
            Color c = _work <= 0f ? new Color(0.65f, 0.65f, 0.65f) : Odds(Mathf.Min(_work, 1f));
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

            float bw = 110 * _scale, bh = 8 * _scale, by = p.Y + r + 8 * _scale;
            var bar = R(p.X - bw / 2f, by, bw, bh);
            Fill(bar, new Color(0f, 0f, 0f, 0.4f));
            Fill(R(bar.Position.X, by, bw * Mathf.Min(_work, 1f), bh), c);
            Box(bar, new Color(1f, 1f, 1f, 0.5f), 1);
            string word = _work <= 0f ? (range < 1200f ? "TOO CLOSE: GUNS" : "OUT OF REACH")
                : _work < 0.35f ? "HOPE AND PRAY" : _work < 0.7f ? "A CHANCE" : _work < 1f ? "GOOD SHOT" : "NO ESCAPE";
            Text(R(p.X - 200 * _scale, by + bh + 2 * _scale, 400 * _scale, 30 * _scale), word, (tone && _work >= 1f ? _big : _labelCenter).With(c).Centered());
            string why = _work <= 0f ? "" : _work >= 1f ? "more than their best defence can shake" : $"takes {_work * 100f:0}% of their best defence";
            if (!tone) why += locked ? "  · tone..." : "  · no tone";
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

            // How fast you are draining it, smoothed; a sudden drop is a flare pair taking its chunk.
            if (m.Id != _gripId) { _gripId = m.Id; _gripPrev = m.Grip; _gripAt = w.Time; _drain = 0f; }
            float dt = w.Time - _gripAt;
            if (dt > 0.05f)
            {
                float drop = _gripPrev - m.Grip;
                if (drop > 0.03f) _chunkUntil = w.Time + 0.3f;
                else _drain = Mathf.Lerp(_drain, Mathf.Max(drop / dt, 0f), 1f - Mathf.Exp(-dt / 0.3f));
                _gripPrev = m.Grip;
                _gripAt = w.Time;
            }

            var pilot = Root.Pilot;
            bool breaking = pilot != null && pilot.Defending;
            if (!caution)
                Text(R(0, y, W, 40 * _scale), $"{(breaking ? "BREAKING" : "MISSILE")}  {Mathf.Min(plan.ToGo, 99f):0.0}s", _big.With(breaking ? Spend : Warn).Centered());

            // The lock bar: what is left of its grip on you. The tick is where it will be when the missile arrives, at the rate
            // you are draining it now: at the left end, you will shake it.
            float bw = 460 * _scale, bh = 22 * _scale, bx = (W - bw) / 2f, by = y + 46 * _scale;
            Fill(R(bx, by, bw, bh), new Color(0.05f, 0.07f, 0.12f, 0.75f));
            Fill(R(bx, by, bw * m.Grip, bh), w.Time < _chunkUntil ? Colors.White : Warn);
            Box(R(bx, by, bw, bh), new Color(1f, 1f, 1f, 0.7f), 2);
            Text(R(bx - 70 * _scale, by + 1 * _scale, 64 * _scale, 20 * _scale), "LOCK", _labelCenter.With(Warn));
            float atImpact = m.Grip - _drain * Mathf.Min(plan.ToGo, 30f);
            bool winning = atImpact <= 0f;
            float tx = bx + bw * Mathf.Clamp(atImpact, 0f, 1f);
            Fill(R(tx - 2 * _scale, by - 6 * _scale, 4 * _scale, bh + 12 * _scale), winning ? Sweet : Colors.White);
            Text(R(bx + bw + 8 * _scale, by + 1 * _scale, 220 * _scale, 20 * _scale),
                $"{m.Grip * 100f:0}%{(_drain > 0.005f ? $"  -{_drain * 100f:0}%/s" : "")}", _small.With(Ink));

            // What is enough: the cheapest effort that empties the bar before it arrives is lit.
            string Key(Bind b, string pad) => InputReader.Prompt(K(b), pad);
            string[] names = { "SUSTAINED TURN", $"MAX TURN  hold {Key(Bind.PullToLimit, "LB")}", $"MAX TURN + FLARES  {Key(Bind.Flares, "LT")}" };
            float[] drains = { plan.BestTurn, plan.MaxTurn, plan.MaxTurn + plan.Flares };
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
            float chunk = ShotQuality.FlareDrain(m.Def, me, m.Position);
            string flares = me.Flares <= 0 ? "no flares left: only the turn"
                : $"{me.Flares} flares · a pair takes {chunk * 100f:0}%" + (me.Engine == EngineState.Burner ? " · burner: you look hot, flares weak" : chunk >= m.Def.GripFlare * 0.95f ? " · on the beam: flares at their best" : " · turn to the beam: flares work better");
            Text(R(0, cy + ch + 28 * _scale, W, 22 * _scale), flares, _small.With(new Color(Ink, 0.85f)).Centered());
        }
    }
}
