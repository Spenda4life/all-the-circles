using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // The break before the launch (PreBreak.cs). A missile fired nose to nose is there in two seconds, half of which its hard turn costs it nothing; after that a pull of half PullG across its way takes
        // all its lock in a second or so. That only works if the pull is already on when it leaves: so it begins when their bar has the tone and the missile would be there this soon.
        public float PreBreakLock = 0f;    // lock on us from which; 0: never
        public float PreBreakTime = 2.5f;  // s a missile fired now would take
        public float PreBreakOver = 0.8f;  // limiter off in it above this x best turn speed
        public float PreBreakOurs = 200f;  // not with our own lock this full and a missile to fire: shoot first
        public float PreBreakLast = 3f;    // s the longest one without a launch...
        public float PreBreakRest = 2f;    // ...and from one to the next
        public float PreBreakDown = 0f;    // how much of the pull goes down
        public float PreBreakNose = 60f;   // deg: only with our own nose this near them: else the turn we fly is across already
    }

    public sealed partial class BotBrain
    {
        private float _preSince = -1f, _preNext; private Vector3 _preAxis;
        public static int PreBreaks;

        private bool PreBreak(World w, Aircraft me, Aircraft foe, out Vector3 way)
        {
            var c = Cfg.Now; way = me.Forward;
            Vector3 to = foe.Position - me.Position; float d = Math.Max(to.Length(), 1f), vc = Vector3.Dot(me.Velocity - foe.Velocity, to / d);
            float time = me.Incoming != null ? me.IncomingTime : (-vc + MathF.Sqrt(vc * vc + 2f * MotorPush * d)) / MotorPush;
            Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
            if (_preSince < 0f)
            {
                if (w.Time < _preNext || foe.Missiles <= 0 && me.Incoming == null || me.LockOnMe < c.PreBreakLock && me.Incoming == null || time > c.PreBreakTime || Vector3.Dot(me.Forward, to / d) < MathF.Cos(c.PreBreakNose * SimMath.Deg2Rad)
                    || SimMath.Angle(foe.Forward, -to) * SimMath.Rad2Deg > WeaponDefs.Lock.Cone + 3f || me.LockTargetId == foe.Id && me.Missiles > 0 && me.Lock >= c.PreBreakOurs) return false;
                _preSince = w.Time; System.Threading.Interlocked.Increment(ref PreBreaks);
                // The way the wings already lie, no time to roll; never into the ground.
                Vector3 up = SimMath.SafeNormalize(me.Up - f * Vector3.Dot(me.Up, f), SimMath.Up);
                if (up.Y < 0f && Autopilot.Room(w, me) < c.BotVerticalFloor) up = SimMath.SafeNormalize(SimMath.Flat(up), SimMath.Right);
                up = SimMath.SafeNormalize(up - new Vector3(0f, Autopilot.Room(w, me) < c.BotVerticalFloor ? 0f : c.PreBreakDown, 0f), up); up = SimMath.SafeNormalize(up - f * Vector3.Dot(up, f), up);
                _preAxis = Vector3.Cross(f, up);
            }
            if (me.Incoming == null && (w.Time - _preSince > c.PreBreakLast || vc < 0f || me.LockOnMe < WeaponDefs.Lock.Tone)) { _preSince = -1f; _preNext = w.Time + c.PreBreakRest; return false; }
            if (me.Incoming != null && w.Time - _preSince > c.PreBreakLast + 3f) { _preSince = -1f; _preNext = w.Time + c.PreBreakRest; return false; }
            Vector3 turn = Vector3.Cross(_preAxis, f);
            way = SimMath.SafeNormalize(turn + f * 0.3f, turn);
            return true;
        }
    }
}
