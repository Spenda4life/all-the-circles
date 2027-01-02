using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// "shotat FOE SET SET ... --jets X --seeds 400": a drill for living through one missile. An enemy of the other jet with its nose on us, 1.5 s of both flying as they
    /// do, then its missile leaves, with a lock and from places as in whole 2v2s (spend). How many of each set's live, by what the shot was like, and the flares it cost.
    /// The jets' teammates are 60 km off, so the team numbers fly. --from N: other shots. Jets X: SETs fly radius jets, R: rate jets.
    /// </summary>
    internal static class ShotAt
    {
        /// <summary>SHOT_HARD=1: only the shots that kill: near, at a slow hot jet, with much lock.</summary>
        private static readonly bool Hard = Environment.GetEnvironmentVariable("SHOT_HARD") == "1";
        /// <summary>SHOT_ON=15: the fight goes on this many seconds after the launch, the enemy with two missiles and its gun left: what the save was worth. Share: (1 + we live - it lives) / 2.</summary>
        private static readonly float On = float.TryParse(Environment.GetEnvironmentVariable("SHOT_ON"), out var on) ? on : 0f;
        private static float Speed(string n) => float.TryParse(Environment.GetEnvironmentVariable(n), out var v) ? v : 0f;
        public sealed class Got { public bool Fired, Lived, Killed; public float Range, Noses, Speed, Lock, Used, Edge, Kept; public string End; }
        public static void Run(Entrant foe, List<Entrant> sets, string jets, int seeds, int from, Terrain terrain)
        {
            // LOCK_SET=PullG=9,PullDrain=0: the drill under other lock rules
            foreach (var kv in (Environment.GetEnvironmentVariable("LOCK_SET") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) { var q = kv.Split('='); typeof(LockDef).GetField(q[0]).SetValue(WeaponDefs.Lock, float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture)); }
            var rows = new List<Got[]>();
            foreach (var s in sets)
            {
                var g = new Got[seeds]; System.Threading.Tasks.Parallel.For(0, seeds, i => g[i] = One(s, foe, jets == "R" ? 0 : 1, from + i, terrain)); rows.Add(g);
                var f = g.Where(x => x.Fired).ToList(); double p = f.Average(x => x.Lived ? 1.0 : 0);
                string By(Func<Got, float> of, params float[] cut) { var o = new List<string>(); float lo = -1e9f; foreach (var hi in cut.Append(1e9f)) { var q = f.Where(x => of(x) >= lo && of(x) < hi).ToList(); o.Add(q.Count > 0 ? $"{100 * q.Average(x => x.Lived ? 1.0 : 0):0}" : "-"); lo = hi; } return string.Join("/", o); }
                Console.WriteLine($"{(On > 0f ? $"{50 * f.Average(x => 1.0 + (x.Lived ? 1 : 0) - (x.Killed ? 0 : 1)):0.0} share, it dies {100 * f.Average(x => x.Killed ? 1.0 : 0):0.0}, " : "")}{100 * p,5:0.0} ±{196 * Math.Sqrt(p * (1 - p) / f.Count):0.0} live of {f.Count}, flares {f.Average(x => x.Used):0}, speed kept {f.Where(x => x.Lived).Average(x => x.Kept):0.00}, edge {f.Where(x => x.Lived).Average(x => x.Edge):0} | range <550/700/850/+ {By(x => x.Range, 550, 700, 850)} noses <45/90/+ {By(x => x.Noses, 45, 90)} speed <.8/1.1/+ {By(x => x.Speed, 0.8f, 1.1f)} lock <70/120/+ {By(x => x.Lock, 70, 120)} | {s.Name}");
            }
        }

        public static Got One(Entrant us, Entrant foe, int jet, int seed, Terrain terrain)
        {
            var spot = StartSpots.Of(seed); var w = new World(seed, terrain.At(spot)); var r = new SimRandom(seed * 31 + 7);
            Vector3 way = SimMath.Yaw(Vector3.UnitZ, r.Range(0f, 2f * MathF.PI)), at = new Vector3(r.Range(-3000f, 3000f), 0f, r.Range(-3000f, 3000f));
            float noses = r.Range(0f, 130f) * (r.Chance(0.5f) ? 1f : -1f) * SimMath.Deg2Rad, d = Hard ? r.Range(450f, 900f) : r.Range(450f, 1100f);
            Vector3 nose = SimMath.Yaw(way, noses), back = at - nose * d;
            float alt = Math.Max(w.Surface(at), w.Surface(back)) + r.Range(900f, 2200f); at.Y = alt; back.Y = alt + r.Range(-200f, 200f);
            var me = w.Spawn((AircraftType)jet, 0, at, way, 200f, null); var he = w.Spawn((AircraftType)(1 - jet), 1, back, SimMath.SafeNormalize(at - back, nose), 200f, null);
            me.Body.Reset(me.Position, me.Forward, me.BestTurnSpeed * (Hard ? r.Range(0.55f, 1.15f) : r.Range(0.6f, 1.4f))); he.Body.Reset(he.Position, he.Forward, he.BestTurnSpeed * r.Range(0.7f, 1.4f));
            // SHOT_ME, SHOT_HE: both in m/s instead, the one shot at and the shooter
            if (Speed("SHOT_ME") is float sm && sm > 0f) me.Body.Reset(me.Position, me.Forward, sm); if (Speed("SHOT_HE") is float sh && sh > 0f) he.Body.Reset(he.Position, he.Forward, sh);
            w.Spawn((AircraftType)jet, 0, at + new Vector3(60000f, 3000f, 0f), way, 200f, null); w.Spawn((AircraftType)(1 - jet), 1, at - new Vector3(60000f, -3000f, 0f), way, 200f, null);
            float want = Hard ? r.Range(80f, 200f) : r.Chance(0.5f) ? r.Range(40f, 90f) : r.Range(90f, 200f), heat = r.Range(1.2f, 3f); int full = (int)(r.Range(40f, 120f) / 2f) * 2;
            foreach (var a in w.Aircraft) { a.UpdateStores(); a.Rounds = On > 0f ? -1 : 0; }
            me.Pilot = us.Make((int)(r.NextUInt() >> 1)); he.Pilot = foe.Make((int)(r.NextUInt() >> 1)); me.Heat = heat; me.Flares = full;
            int keeps = he.Missiles; he.Missiles = 0; Sensors.Update(w);
            var g = new Got(); int ticks = (int)(1.5f / SimConfig.Dt); Missile shot = null;
            for (int i = 0; i < ticks && me.Alive && he.Alive; i++) { if (i == ticks / 2) { he.Missiles = keeps; } w.Tick(SimConfig.Dt); if (w.Missiles.Count > 0) { shot = w.Missiles[0]; break; } he.LockTargetId = me.Id; he.Lock = want * (0.4f + 0.6f * i / ticks); }
            if (!me.Alive || !he.Alive) return g;
            Vector3 to = me.Position - he.Position; g.Noses = SimMath.Angle(me.Forward, he.Forward) * SimMath.Rad2Deg; g.Range = to.Length(); g.Speed = me.Speed / me.BestTurnSpeed;
            if (shot == null)
            {
                if (SimMath.Angle(he.Forward, to) * SimMath.Rad2Deg > WeaponDefs.Lock.Cone || g.Noses > 150f) return g;
                he.Missiles = Math.Max(1, he.Missiles); he.LockTargetId = me.Id; he.Lock = want;
                if (!w.TryFireMissile(he) || w.Missiles.Count == 0) return g;
                shot = w.Missiles[^1];
            }
            g.Fired = true; g.Lock = shot.Lock; int had = me.Flares; he.Missiles = On > 0f ? 2 : 0;
            float end = w.Time + (On > 0f ? On : 9f);
            while (w.Time < end && me.Alive && (On > 0f ? he.Alive : shot.Alive && !shot.Beaten)) w.Tick(SimConfig.Dt);
            g.Lived = me.Alive; g.Killed = !he.Alive; g.Used = had - me.Flares; g.Kept = me.Speed / me.BestTurnSpeed; to = he.Position - me.Position;
            g.Edge = (SimMath.Angle(he.Forward, -to) - SimMath.Angle(me.Forward, to)) * SimMath.Rad2Deg;
            return g;
        }
    }
}
