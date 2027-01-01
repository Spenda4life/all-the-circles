using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // Through and round again (RunOut.cs): a faster jet that isn't winning the turn flies out of it, straight, and comes back for a fresh pass.
        // Tried 2027-01-01 at RunFast 1.3: bad (31 of 100 against 67, 60 fights): the radius jet, its boost stronger, comes along and has its nose on us first.
        public float RunFast = 0f;        // only when flying this many times as fast as they are; 0: never
        public float RunOff = 75f;        // deg: our nose at least this far off them: nothing of ours to give up
        public float RunNose = 75f;       // deg: their nose at least this far off us...
        public float RunSafe = 1100f;     // m: ...or this far away, out of their gun
        public float RunFrom = 2000f;     // m: only from inside this
        public float RunTo = 2600f;       // m: far enough to turn back in and meet them nose to nose
        public float RunLast = 12f;       // s: the longest way out
        public float RunRest = 8f;        // s from the end of one to the next
        public float RunAway = 0.4f;      // 0: straight on as it flies; 1: away from them
        public float RunUp = 0f;          // how much of the way goes up
        public float RunPull = 5f;        // g
    }

    public sealed partial class BotBrain
    {
        private float _runSince = -1f, _runNext; private int _runFoe = -1;

        private bool RunOut(World w, Aircraft me, Aircraft foe, float d, Vector3 dir, out Vector3 way)
        {
            var c = Cfg.Now; way = dir; float theirs = SimMath.Angle(foe.Forward, -dir) * SimMath.Rad2Deg;
            if (_runFoe != foe.Id) { _runFoe = foe.Id; _runSince = -1f; _runNext = 0f; }
            if (_runSince < 0f)
            {
                if (w.Time < _runNext || d > c.RunFrom || me.Speed < foe.Speed * c.RunFast || theirs < c.RunNose && d < c.RunSafe
                    || Vector3.Dot(me.Velocity - foe.Velocity, dir) > 0f || SimMath.Angle(me.Forward, dir) * SimMath.Rad2Deg < c.RunOff) return false;
                _runSince = w.Time;
            }
            if (d > c.RunTo || w.Time - _runSince > c.RunLast || me.Speed < foe.Speed) { _runSince = -1f; _runNext = w.Time + c.RunRest; return false; }
            Vector3 on = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward), off = SimMath.SafeNormalize(SimMath.Flat(-dir), on);
            way = SimMath.SafeNormalize(SimMath.SafeNormalize(Vector3.Lerp(on, off, c.RunAway), on) + new Vector3(0f, c.RunUp, 0f), on);
            return true;
        }
    }
}
