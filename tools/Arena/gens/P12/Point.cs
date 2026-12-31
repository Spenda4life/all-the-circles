using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // Pointing (Point.cs): a won position turned into a shot. Lock builds only with the nose nearly on, and a slow jet on their beam trails them by 15 to 20 deg:
        // limiter off, the wing's deep angle brings the nose the rest of the way.
        public float PointFrom = 0f;      // m: nearer than this, with their nose well off us; 0: never
        public float PointWide = 30f;     // deg: this far off the nose at most
        public float PointSafe = 60f;     // deg: their nose at least this far off us
        public float PointSlow = 0.45f;   // x best turn speed: slower, and it is over
        public float PointLast = 5f;      // s: the longest one
        public float PointRest = 4f;      // s between two
        public float PointGun = 650f;     // m: nearer than this it points where the gun wants it, not at them
        public float PointFire = 0f;      // while pointing, a missile goes with this much lock; 0: by the usual rules
    }

    public sealed partial class BotBrain
    {
        private float _pointEnd = -1f, _pointNext = -1f; private bool _pointing;

        private bool Point(World w, Aircraft me, Aircraft foe, Vector3 lead, float d, Vector3 dir, out Vector3 way)
        {
            var c = Cfg.Now; way = dir; bool was = _pointing; _pointing = false;
            float off = SimMath.Angle(me.Forward, dir) * SimMath.Rad2Deg, theirs = SimMath.Angle(foe.Forward, -dir) * SimMath.Rad2Deg;
            bool good = d < c.PointFrom && off < c.PointWide && theirs > c.PointSafe && me.Speed > me.BestTurnSpeed * c.PointSlow && !me.Body.InStall && _dark < c.DarkMost
                && (me.Missiles > 0 || d < c.PointGun) && Autopilot.Room(w, me) > c.OverRoom;
            if (was && (!good || w.Time > _pointEnd)) { _pointNext = w.Time + c.PointRest; return false; }
            if (!good || !was && w.Time < _pointNext) return false;
            if (!was) _pointEnd = w.Time + c.PointLast;
            _pointing = true;
            if (d < c.PointGun) way = lead;
            return true;
        }
    }
}
