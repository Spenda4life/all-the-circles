using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // The break turn (BreakTurn.cs): all the pull there is into a fast jet coming in from behind, so that it can't follow and flies past. s from its gun range at the speed it closes; 0: never
        public float BreakAt = 0f;
        public float BreakNose = 30f, BreakOff = 80f; // deg: its nose this near us, and ours this far off it
        public float BreakFast = 1.15f;   // only one this many times as fast as we are
        public float BreakDone = 50f;     // deg: our nose this near it: the look ahead takes over
        public float BreakOver = 0f;      // x best turn speed: limiter off while faster than this (0: never)
        public float BreakKeep = 4f;      // s after it: still the one we fight
        public float BreakTilt = 0f;      // deg: the pull this far up (below 0: down) out of the plane to it
        // Two on the last one: the free jet (Paired, Team.cs) holds this far (m) outside, across the enemy from the teammate, so that leaving the fight means flying past its nose; 0: never
        public float HoldOut = 0f, HoldOutFor = 20f, HoldOutNose = 35f; // s at most; deg: its nose this near us, or ours on it, and we fight as ever
    }

    public sealed partial class BotBrain
    {
        private int _breakFoe = -1; private float _breakFrom = -1f, _breakKeep = -1f; private bool _breaking;

        /// <summary>The one to break into, or to keep after because it has just flown past; null: none.</summary>
        private Aircraft BreakInto(World w, Aircraft me, Aircraft target, Cfg c)
        {
            if (_breakFoe >= 0)
            {
                var e = See(w, _breakFoe);
                if (e != null && e.Alive && (_breaking || w.Time < _breakKeep))
                {
                    if (!_breaking) return e;
                    Vector3 to = e.Position - me.Position;
                    if (SimMath.Angle(me.Forward, to) > c.BreakDone * SimMath.Deg2Rad && SimMath.Angle(e.Forward, -to) < 1.3f && w.Time - _breakFrom < 6f && !me.Body.InStall) return e;
                    _breaking = false; _breakKeep = w.Time + c.BreakKeep; return e;
                }
                _breakFoe = -1; _breaking = false;
            }
            float reach = WeaponDefs.Gun.FarRange, soonest = c.BreakAt; Aircraft worst = null;
            if (target != null && Vector3.Distance(target.Position, me.Position) < reach && SimMath.Angle(me.Forward, target.Position - me.Position) < 0.17f) return null; // our own shot first
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id);
                if (e == null || !e.Alive || e.Speed < me.Speed * c.BreakFast) continue;
                Vector3 to = e.Position - me.Position; float d = Math.Max(to.Length(), 1f);
                if (SimMath.Angle(e.Forward, -to) > c.BreakNose * SimMath.Deg2Rad || SimMath.Angle(me.Forward, to) < c.BreakOff * SimMath.Deg2Rad) continue;
                float closing = Vector3.Dot(me.Velocity - e.Velocity, to) / d, t = d <= reach ? 0f : closing > 5f ? (d - reach) / closing : 99f;
                if (t <= soonest) { soonest = t; worst = e; }
            }
            if (worst != null) { _breakFoe = worst.Id; _breakFrom = w.Time; _breaking = true; }
            return worst;
        }

        private float _heldOut;
        private bool HoldsOut(World w, Aircraft me, Aircraft t, float d, Vector3 dir, ref float speed, ref bool burner, ref float maxG, out Vector3 way)
        {
            var c = Cfg.Now; way = dir;
            if (!_team || c.HoldOut <= 0f || _heldOut > c.HoldOutFor || !Duel(w, me, 2f) || Paired(w, me, t) != -1) return false;
            if (SimMath.Angle(t.Forward, -dir) < c.HoldOutNose * SimMath.Deg2Rad || d < WeaponDefs.Gun.FarRange * 1.3f && SimMath.Angle(me.Forward, dir) < c.HoldOutNose * SimMath.Deg2Rad) return false;
            Aircraft mate = null; foreach (var a in w.Aircraft) if (a.Alive && a.Team == me.Team && a != me) { mate = a; break; }
            if (mate == null) return false;
            _heldOut += SimConfig.Dt;
            Vector3 across = SimMath.SafeNormalize(SimMath.Flat(t.Position - mate.Position), me.Right);
            Vector3 to = t.Position + across * c.HoldOut + t.Velocity * 2f - me.Position;
            speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; way = SimMath.SafeNormalize(to, dir);
            return true;
        }

        private Vector3 BreakWay(Aircraft me, Vector3 dir, ref float speed, ref bool burner, ref float maxG)
        {
            var c = Cfg.Now; Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward), side = dir - f * Vector3.Dot(dir, f);
            side = SimMath.SafeNormalize(side, me.Up);
            if (c.BreakTilt != 0f) { float a = c.BreakTilt * SimMath.Deg2Rad; side = SimMath.SafeNormalize(side * MathF.Cos(a) + SimMath.Up * MathF.Sin(a), side); }
            speed = 1000f; burner = true; maxG = me.Body.Fbw.MaxG; _deep = true;
            if (c.BreakOver > 0f && me.Speed > me.BestTurnSpeed * c.BreakOver && _dark < c.DarkMost) _over = true;
            return SimMath.SafeNormalize(side + f * 0.1f, side);
        }
    }
}
