using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // The last missiles (LastShot.cs). The first ones cost the enemy about 25 flares each and hardly ever hit; the one that comes when it is nearly out of them must. So the last EndCount
        // wait for a shot from EndNear to EndFar m, with the nose within EndNose deg and EndLock on them: near, there is time for few flares.
        public float EndCount = 0f;      // missiles left from which: 0: never
        public float EndNear = 250f, EndFar = 550f, EndNose = 10f, EndLock = 90f;
        /// <summary>The numbers once our own missiles are gone (Empty.x): only the gun is left, and the enemy has all of its own. Null: the same as ever.</summary>
        public Cfg Empty;
        public float EndLate = 1000f;    // s since the last launch from which the usual rules count again
    }

    public sealed partial class BotBrain
    {
        private bool LastShot(World w, Aircraft me, Aircraft t, float d)
        {
            var c = Cfg.Now;
            return d >= c.EndNear && d <= c.EndFar && me.Lock >= c.EndLock && SimMath.Angle(me.Forward, t.Position - me.Position) < c.EndNose * SimMath.Deg2Rad;
        }
    }
}
