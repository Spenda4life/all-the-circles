using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // Turning the lock off (FaceLock.cs): past WeaponDefs.Lock.NoAspect between the two noses nothing builds, so the jet with the tighter turn swings its nose round at the one whose bar is filling, before the tone.
        public float FaceLock = 0f;       // lock on us from which it turns; 0: never
        public float FaceLockFar = 3000f; // m: only for one nearer than this
        public float FaceLockRoom = 10f;  // deg past NoAspect it goes on to
        public float FaceLockOver = 0.9f; // limiter off in it above this x best turn speed
        public float FaceLockOurs = 30f;  // not with our own lock this full, nor our gun nearly on: then it is a race we are winning
    }

    public sealed partial class BotBrain
    {
        private bool _unlocking;

        private bool Unlock(Aircraft me, Aircraft foe, Vector3 lead, float d, Vector3 dir)
        {
            var c = Cfg.Now; bool was = _unlocking; _unlocking = false;
            if (me.LockOnMe < c.FaceLock * (was ? 0.5f : 1f) || d > c.FaceLockFar || foe.Missiles <= 0) return false;
            if (me.LockTargetId == foe.Id && me.Missiles > 0 && me.Lock >= c.FaceLockOurs || d < c.GunRange && SimMath.Angle(me.Forward, lead) < 0.2f) return false;
            if (SimMath.Angle(foe.Forward, -dir) * SimMath.Rad2Deg > WeaponDefs.Lock.Cone + 5f) return false;
            return _unlocking = SimMath.Angle(me.Forward, foe.Forward) * SimMath.Rad2Deg < WeaponDefs.Lock.NoAspect + c.FaceLockRoom;
        }
    }
}
