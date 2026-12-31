using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // The speed of the pass (Arrive.cs): a jet that comes in at twice its best turn speed turns the widest circle it has just when the small one counts.
        public float ArriveSpeed = 0f;    // x best turn speed to come down to before a nose to nose pass, at idle with the speed brake; 0: as before
        public float ArriveFrom = 4000f;  // m: from here on
        public float ArriveTo = 0f;       // m: down to here
        public float ArriveOff = 50f;     // deg: both noses this near the line between the two: a pass
    }

    public sealed partial class BotBrain
    {
        /// <summary>Whether to slow down now for the pass that is coming.</summary>
        private static bool Arriving(Aircraft me, Aircraft foe)
        {
            var c = Cfg.Now;
            if (c.ArriveSpeed <= 0f || foe == null || me.Speed < me.BestTurnSpeed * c.ArriveSpeed) return false;
            Vector3 to = foe.Position - me.Position; float d = to.Length();
            if (d > c.ArriveFrom || d < c.ArriveTo || d < 1f) return false;
            Vector3 dir = to / d; float off = MathF.Cos(c.ArriveOff * SimMath.Deg2Rad);
            return Vector3.Dot(me.Forward, dir) > off && Vector3.Dot(foe.Forward, -dir) > off;
        }
    }
}
