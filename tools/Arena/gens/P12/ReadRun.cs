using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class BotBrain
    {
        /// <summary>
        /// The other way to fight (the numbers under Mix.), taken for good by how the enemy comes in: one still speeding up between RunFrom and RunAt m means to blow through (the quick close
        /// missile meets it), one that holds its speed means to turn (the high, wide pass gets round it). Null: never read.
        /// </summary>
        public Cfg Other;
        public float RunFrom = 5400f, RunAt = 3300f, RunGain = 0.1f; // the gain in x its best turn speed
        public float RunTeam = 0f;      // the same in teams: the mean gain of the enemies known, from when the first of them is that near to one of us, so that a pair agrees on one way; 0: never
        private float _cameSpeed = -1f;

        private void ReadRun(World w, Aircraft me, Aircraft foe)
        {
            float d = Vector3.Distance(me.Position, foe.Position), v = foe.Speed / Math.Max(foe.BestTurnSpeed, 1f);
            if (_team)
            {
                float sum = 0f; int n = 0; d = float.MaxValue;
                foreach (var id in me.KnownContacts)
                {
                    var e = See(w, id); if (e == null || !e.Alive) continue;
                    sum += e.Speed / Math.Max(e.BestTurnSpeed, 1f); n++;
                    foreach (var a in w.Aircraft) if (a.Alive && a.Team == me.Team) d = Math.Min(d, Vector3.Distance(a.Position, e.Position));
                }
                if (n == 0) return;
                v = sum / n;
            }
            if (_cameSpeed < 0f && d <= RunFrom) _cameSpeed = v;
            if (d > RunAt) return;
            if (v - _cameSpeed > (_team ? RunTeam : RunGain)) { Cfg = Cfg.Now = Other; _against = null; }
            Other = null;
        }
    }
}
