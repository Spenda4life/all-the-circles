using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // Cutting across (CutAcross.cs): behind a faster jet on a wide circle a chase settles sqrt(their radius² - ours²) behind, out of gun range for good.
        public float CutFrom = 0f;        // m: behind them and farther than this, across their circle instead of after them; 0: never
        public float CutTo = 1800f;       // m: ...and nearer than this when it begins
        public float CutFast = 1.1f;      // only one this many times as fast as we are
        public float CutPull = 4f;        // g: only one that turns at least this hard
        public float CutLast = 12f;       // s: how far round their circle to look for the meeting, and the longest one is flown
        public float CutBack = 0f;        // m behind them on their path to come out
        public float CutAfter = 1f;       // s behind them out of range before it begins
        public float CutOver = 0f;        // deg: limiter off while the nose is farther than this off the way across (a held turn only keeps pace with theirs, and never gets ahead); 0: never
        public float CutFloor = 0.6f;     // x best turn speed: ...while faster than this
        public float CutEnd = 1.5f;       // s before the meeting the look ahead takes over
    }

    /// <summary>
    /// Behind a faster jet in a hard turn: not round after it, where the slower jet with the tighter turn stays the same way back for as long as both like,
    /// but straight across its circle to where it will be, for a shot as it comes past and a fresh turn from close in.
    /// </summary>
    public sealed partial class BotBrain
    {
        private float _cutUntil = -1f, _stuck = -1f; private int _cutFoe = -1;

        private bool Cut(World w, Aircraft me, Aircraft foe, float d, Vector3 dir, out Vector3 way)
        {
            var c = Cfg.Now; way = dir;
            if (_cutFoe != foe.Id) { _cutFoe = foe.Id; _cutUntil = _stuck = -1f; }
            Vector3 f = SimMath.SafeNormalize(foe.Velocity, foe.Forward), n = foe.Acceleration - f * Vector3.Dot(foe.Acceleration, f);
            float a = n.Length(), v = Math.Max(foe.Speed, 1f);
            bool on = w.Time < _cutUntil;
            if (!on)
            {
                bool behind = d > c.CutFrom && d < c.CutTo && Vector3.Dot(f, dir) > 0f && Vector3.Dot(me.Forward, dir) > 0.5f && v > me.Speed * c.CutFast && a > c.CutPull * SimMath.G;
                if (!behind) { _stuck = -1f; return false; }
                if (_stuck < 0f) _stuck = w.Time;
                if (w.Time - _stuck < c.CutAfter) return false;
            }
            if (d < c.CutFrom * 0.8f || a < Math.Max(c.CutPull * 0.5f, 0.1f) * SimMath.G) { _cutUntil = _stuck = -1f; return false; }
            n /= a; float r = v * v / a;
            for (float t = 0.5f; t <= c.CutLast; t += 0.25f)
            {
                float round = (v * t - c.CutBack) / r;
                Vector3 to = foe.Position + f * (r * MathF.Sin(round)) + n * (r * (1f - MathF.Cos(round))) - me.Position;
                if (to.Length() > me.Speed * 1.05f * t) continue;
                if (t < c.CutEnd) break;
                if (!on) _cutUntil = w.Time + c.CutLast;
                way = SimMath.SafeNormalize(to, dir);
                return true;
            }
            _cutUntil = _stuck = -1f; return false;
        }
    }
}
