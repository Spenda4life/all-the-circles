using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // Out and back in (Reattack.cs): slow behind a faster jet is a place to die in, not to wait in. While its nose is still far off, fly out straight, get the speed back, turn in again.
        public float OutSlow = 0f;        // x best turn speed: slower than this without a shot, and it is time to leave; 0: never
        public float OutAfter = 2f;       // s that slow before it leaves
        public float OutSpeed = 1.2f;     // x best turn speed: fast enough to come back
        public float OutLast = 12f;       // s: the longest way out
        public float OutNose = 80f;       // deg: their nose at least this far off us to leave...
        public float OutTurn = 40f;       // ...and nearer than this on the way out, inside OutNear, and it turns to fight
        public float OutNear = 1500f;     // m
        public float OutDown = 0.15f;     // how much of the way out goes down
        public float OutGun = 450f;       // m: nearer than this there is a shot to be had: stay
        public float OutPlan = 0f;        // 1: the passes after the first way out are planned (MergePlan.cs) even before MergeAfter
        public float OutAway = 0f;        // 0: straight on as it flies; 1: away from them
    }

    public sealed partial class BotBrain
    {
        private float _slowSince = -1f, _outSince = -1f; private int _outFoe = -1;

        private bool Out(World w, Aircraft me, Aircraft foe, float d, Vector3 dir, out Vector3 way)
        {
            var c = Cfg.Now; way = dir; float best = me.BestTurnSpeed, theirs = SimMath.Angle(foe.Forward, -dir) * SimMath.Rad2Deg;
            if (_outFoe != foe.Id) { _outFoe = foe.Id; _slowSince = _outSince = -1f; _ahead.Again = false; }
            if (_outSince < 0f)
            {
                bool slow = me.Speed < best * c.OutSlow && d > c.OutGun && theirs > c.OutNose && me.Lock < WeaponDefs.Lock.Tone;
                if (!slow) { _slowSince = -1f; return false; }
                if (_slowSince < 0f) _slowSince = w.Time;
                if (w.Time - _slowSince < c.OutAfter) return false;
                _outSince = w.Time; _ahead.Again = c.OutPlan > 0f;
            }
            if (me.Speed > best * c.OutSpeed || w.Time - _outSince > c.OutLast || theirs < c.OutTurn && d < c.OutNear) { _slowSince = _outSince = -1f; return false; }
            Vector3 on = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward), off = SimMath.SafeNormalize(SimMath.Flat(-dir), on);
            way = SimMath.SafeNormalize(Vector3.Lerp(on, off, c.OutAway) - new Vector3(0f, c.OutDown, 0f), on);
            return true;
        }
    }
}
