using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // The wagon wheel (Wheel.cs), as MiG-17s flew it against faster jets: each of a pair of tight turners keeps to the other's tail on one circle, so whoever
        // comes in behind one has the other's nose on it. Left for a shot, and for one behind the teammate.
        public float WheelBack = 0f;      // m behind the teammate to keep to; 0: never
        public float WheelFar = 6000f;    // m: not with the teammate farther than this
        public float WheelNear = 5000f;   // m: only with an enemy nearer than this (to either of the two)
        public float WheelShot = 2000f, WheelCone = 35f; // m, deg: an enemy this near and this near the nose is fought as ever
        public float WheelHelp = 2500f;   // m: one within this of the teammate with its nose on it is fought as ever, at up to WheelTurn deg off our nose
        public float WheelTurn = 90f;
        public float WheelSpeed = 1.2f;   // x best turn speed
    }

    public sealed partial class BotBrain
    {
        private bool Wheel(World w, Aircraft me, Aircraft target, float d, Vector3 dir, out Vector3 way)
        {
            var c = Cfg.Now; way = dir; if (!_team) return false;
            Aircraft mate = null; float near = c.WheelFar;
            foreach (var m in w.Aircraft) if (m != me && m.Alive && m.Team == me.Team && Vector3.Distance(m.Position, me.Position) < near) { near = Vector3.Distance(m.Position, me.Position); mate = m; }
            if (mate == null) return false;
            bool close = false;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id); if (e == null || !e.Alive) continue;
                Vector3 to = e.Position - me.Position, toMate = mate.Position - e.Position; float off = SimMath.Angle(me.Forward, to) * SimMath.Rad2Deg;
                if (to.Length() < c.WheelShot && off < c.WheelCone) return false;
                if (toMate.Length() < c.WheelHelp && off < c.WheelTurn && SimMath.Angle(e.Forward, toMate) < 0.6f) return false;
                close |= Math.Min(to.Length(), toMate.Length()) < c.WheelNear;
            }
            if (!close) return false;
            Vector3 f = SimMath.SafeNormalize(mate.Velocity, mate.Forward), a = mate.Acceleration - f * Vector3.Dot(mate.Acceleration, f);
            float v = Math.Max(mate.Speed, 1f), t = c.WheelBack / v;
            Vector3 at = mate.Position - mate.Velocity * t + a * (0.5f * t * t); // where it was: on its circle, not straight behind
            way = SimMath.SafeNormalize(at - me.Position, mate.Position - me.Position);
            if (Vector3.Distance(at, me.Position) < 300f) way = f;
            return true;
        }
    }
}
