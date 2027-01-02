using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // The lead turn (LeadTurn.cs): come in beside them, not at them, and start the hard turn before the pass, so half of it is done when they go by.
        public float LeadTime = 0f;       // s before the pass the turn starts; 0: never
        public float LeadOff = 300f;      // m to the side it means to pass them at, on the way in from LeadFrom
        public float LeadFrom = 3000f;    // m
        public float LeadWay = 1f;        // 1: toward them, across their tail; -1: away, the way they go round if they turn at us (one circle)
        public float LeadTilt = 0f;       // how much the turn is tilted up (or down, below 0)
        public float LeadLast = 5f;       // s the turn is held at most...
        public float LeadOnto = 50f;      // ...or until the nose is this near them (deg) after the pass
        public float LeadOver = 0f;       // limiter off in it above this x best turn speed; 0: never
        public float LeadPasses = 99f;    // only the first so many passes
    }

    public sealed partial class BotBrain
    {
        private int _leadFoe = -1, _leadCount; private float _leadTurnAt = -1f, _leadPassed = -1f, _leadDone = -10f, _leadSide; private Vector3 _leadAxis;

        private bool LeadTurn(World w, Aircraft me, Aircraft foe, float d, Vector3 dir, float closing, out Vector3 way)
        {
            var c = Cfg.Now; way = dir;
            if (_leadFoe != foe.Id) { _leadFoe = foe.Id; _leadCount = 0; _leadTurnAt = -1f; _leadSide = 0f; }
            Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
            if (_leadTurnAt >= 0f)
            {
                if (_leadPassed < 0f && closing <= 0f) _leadPassed = w.Time;
                float off = SimMath.Angle(me.Forward, dir) * SimMath.Rad2Deg;
                if (w.Time - _leadTurnAt > c.LeadLast || _leadPassed >= 0f && off < c.LeadOnto) { _leadTurnAt = -1f; _leadDone = w.Time; _leadSide = 0f; return false; }
                way = SimMath.SafeNormalize(Vector3.Cross(_leadAxis, f) + f * 0.3f, f);
                return true;
            }
            bool pass = _leadCount < c.LeadPasses && w.Time - _leadDone > 3f && d < c.LeadFrom && closing > 150f && Vector3.Dot(me.Forward, dir) > 0.5f && Vector3.Dot(foe.Forward, -dir) > 0.64f;
            if (!pass) { _leadSide = 0f; return false; }
            Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, dir), me.Right), v = me.Velocity - foe.Velocity;
            if (_leadSide == 0f) _leadSide = Vector3.Dot(v, right) >= 0f ? 1f : -1f; // the side we already drift to; they go by on the other
            if (d / closing > c.LeadTime)
            {
                float a = MathF.Atan2(c.LeadOff, Math.Max(d, c.LeadOff)) * 1.5f; // both close, and only we open the offset
                way = dir * MathF.Cos(a) + right * (_leadSide * MathF.Sin(a));
                return true;
            }
            _leadTurnAt = w.Time; _leadPassed = -1f; _leadCount++;
            // Turning about the axis with the lift to the side they pass on, or away from it.
            Vector3 r = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, f), me.Right), lift = SimMath.SafeNormalize(r * (-_leadSide * c.LeadWay) + Vector3.Cross(f, r) * c.LeadTilt, r);
            _leadAxis = Vector3.Cross(f, lift);
            way = SimMath.SafeNormalize(lift + f * 0.3f, f);
            return true;
        }
    }
}
