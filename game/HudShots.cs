using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The cartoon theme's shot cues (<see cref="ShotQuality"/>). Attacking: the chance a missile fired now hits, against
    /// the target's best answer, so a hope-and-pray shot looks nothing like a sure one. Defending: the odds of living through
    /// the missile coming at you for each effort, flying on, the best turn and cashing in energy, with flares pressed when
    /// they work; how hard you have to work is the cheapest rung that is green.
    /// </summary>
    public partial class Hud
    {
        private const float RateEvery = 0.12f; // s between fly-outs: a few of them, cheap, but not every frame
        private const float Safe = 0.8f;       // odds of living that count as beaten

        private float _rateAt = -1f, _threatAt = -1f, _hitChance;
        private int _rateTarget = -1;
        private Missile _threatSeen;
        private readonly float[] _survival = new float[ShotQuality.Efforts];

        /// <summary>Red through yellow to green with the odds.</summary>
        private static Color Odds(float p) => p < 0.5f ? new Color(1f, 0.35f, 0.25f).Lerp(new Color(1f, 0.85f, 0.3f), p * 2f)
                                                       : new Color(1f, 0.85f, 0.3f).Lerp(new Color(0.45f, 1f, 0.55f), (p - 0.5f) * 2f);

        private static string ShotWord(float p, float range) => p <= 0f ? (range < 1200f ? "TOO CLOSE: GUNS" : "OUT OF REACH") : p < 0.2f ? "HOPE AND PRAY" : p < 0.5f ? "A CHANCE" : p < 0.85f ? "GOOD SHOT" : "NO ESCAPE";

        /// <summary>The lock box and, under it, the shot: a bar, its hit chance and a word.</summary>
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
                _hitChance = ShotQuality.Rate(me, t);
                _rateTarget = t.Id;
                _rateAt = w.Time;
            }
            bool locked = me.LockTargetId == t.Id;
            bool tone = locked && me.LockProgress >= 1f;
            Color c = _hitChance <= 0f ? new Color(0.65f, 0.65f, 0.65f) : Odds(_hitChance);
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
            Fill(R(bar.Position.X, by, bw * _hitChance, bh), c);
            Box(bar, new Color(1f, 1f, 1f, 0.5f), 1);
            string word = $"{ShotWord(_hitChance, System.Numerics.Vector3.Distance(me.Position, t.Position))}  {_hitChance * 100f:0}%";
            Text(R(p.X - 200 * _scale, by + bh + 2 * _scale, 400 * _scale, 30 * _scale), word, (tone && _hitChance >= 0.85f ? _big : _labelCenter).With(c).Centered());
            string why = !locked ? "no tone yet" : !tone ? "tone..." : t.Flares > 0 ? "against their best break and flares" : "against their best break; no flares left";
            Text(R(p.X - 200 * _scale, by + bh + 30 * _scale, 400 * _scale, 20 * _scale), why, _small.With(new Color(c, 0.8f)).Centered());
            if (denied && block != null && block != "LOCKING")
                Text(R(p.X - 200 * _scale, by + bh + 52 * _scale, 400 * _scale, 36 * _scale), block, _big.With(Warn).Centered());
        }

        /// <summary>
        /// The missile homing on you that arrives first: where it is, how long, and the effort ladder, each rung the odds of
        /// living if you fly it (and press flares when told). The cheapest safe rung is lit.
        /// </summary>
        private void DrawThreat(World w, Aircraft me)
        {
            var m = ShotQuality.MostUrgent(w, me, out float secs);
            if (m == null) { _threatSeen = null; return; }
            if (m != _threatSeen || w.Time - _threatAt > RateEvery || w.Time < _threatAt)
            {
                ShotQuality.Defence(m, me, _survival);
                _threatSeen = m;
                _threatAt = w.Time;
            }
            bool flash = Mathf.PosMod(Now, 0.5f) < 0.3f;
            if (Project(m.Position.G(), out var sp)) Diamond(sp, 10 * _scale, Warn);
            else Chevron(m.Position - me.Position, Warn, 26 * _scale);

            float y = 92 * _scale;
            var pilot = Root.Pilot;
            bool breaking = pilot != null && pilot.Defending;
            if (flash || breaking) Text(R(0, y, W, 40 * _scale), $"{(breaking ? "BREAKING" : "MISSILE")}  {secs:0.0}s", _big.With(breaking ? Spend : Warn).Centered());

            string Key(Bind b, string pad) => InputReader.Prompt(K(b), pad);
            string[] rungs = { "FLY ON", "BEST TURN", $"CASH IN  hold {Key(Bind.PullToLimit, "LB")}" };
            int need = 0;
            while (need < rungs.Length - 1 && _survival[need] < Safe) need++;
            float rw = 190 * _scale, rh = 46 * _scale, rg = 10 * _scale;
            float x = (W - (rungs.Length * rw + (rungs.Length - 1) * rg)) / 2f, ry = y + 44 * _scale;
            for (int i = 0; i < rungs.Length; i++)
            {
                var rr = R(x + i * (rw + rg), ry, rw, rh);
                Color c = Odds(_survival[i]);
                bool lit = i == need;
                if (!lit) c.A = 0.55f;
                Fill(rr, new Color(0.05f, 0.07f, 0.12f, lit ? 0.7f : 0.45f));
                Fill(R(rr.Position.X, rr.End.Y - 5 * _scale, rw * _survival[i], 5 * _scale), c); // the odds, as a bar along the bottom
                Box(rr, c, lit ? 3 : 1);
                Text(R(rr.Position.X, rr.Position.Y + 4 * _scale, rw, 20 * _scale), rungs[i], _small.With(c).Centered());
                Text(R(rr.Position.X, rr.Position.Y + 19 * _scale, rw, 22 * _scale), $"{_survival[i] * 100f:0}% live", _labelCenter.With(c));
            }
            string verdict = _survival[0] >= 1f ? "it can't catch you: keep going"
                : need == 0 ? "flares in the window will do"
                : need == 1 && _survival[1] >= Safe ? "turn to the beam: it beats it and keeps your energy"
                : _survival[2] >= Safe ? $"cash in: hold {Key(Bind.PullToLimit, "LB")} to break hard, it costs speed"
                : $"no sure way out: hold {Key(Bind.PullToLimit, "LB")} for the best odds";
            Text(R(0, ry + rh + 6 * _scale, W, 22 * _scale), verdict, _labelCenter.With(_survival[need] >= Safe ? Ink : Warn));

            // Flares only work in the last seconds; when to press them, and why the odds are what they are.
            bool window = secs < WeaponDefs.Flare.AutoFirst && secs > WeaponDefs.Flare.AutoLast;
            string flares = me.Flares <= 0 ? "no flares left: only the turn counts"
                : (window ? $"FLARES NOW: {Key(Bind.Flares, "LT")}" : $"flares in {Mathf.Max(0f, secs - WeaponDefs.Flare.AutoFirst):0.0}s")
                  + $"  ·  {me.Flares} left" + (me.Engine == EngineState.Burner ? "  ·  burner: you look hot, flares work worse" : "  ·  the beam makes you look cooler");
            Text(R(0, ry + rh + 28 * _scale, W, 22 * _scale), flares, (window && me.Flares > 0 ? _labelCenter : _small.Centered()).With(window && me.Flares > 0 && flash ? Amber : new Color(Ink, 0.8f)));
        }
    }
}
