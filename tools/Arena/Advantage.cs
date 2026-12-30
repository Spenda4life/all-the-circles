using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>Who has the upper hand by position, and from where the gun kills come (Michael, 2026-12-30: do the better bots win by aim or by position?).</summary>
    static class Advantage
    {
        public const float Near = 3000f, Cone = 60f; // m, deg

        /// <summary>1: offensive, -1: defensive, 0: neither, for a jet against one enemy. Offensive: within 3 km, in the cone 60 deg round their tail, with our nose within 60 deg of them. Defensive: the same the other way about.</summary>
        public static int Of(Aircraft me, Aircraft foe)
        {
            Vector3 to = foe.Position - me.Position;
            if (to.Length() > Near) return 0;
            float mine = SimMath.Angle(me.Forward, to) * SimMath.Rad2Deg, theirs = SimMath.Angle(foe.Forward, -to) * SimMath.Rad2Deg;
            return mine < Cone && theirs > 180f - Cone ? 1 : theirs < Cone && mine > 180f - Cone ? -1 : 0;
        }

        /// <summary>A against B: the time spent offensive and defensive, and each one's gun kills from behind (the two pointing within 60 deg of the same way), head on (within 60 deg of opposite) and from the side.</summary>
        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var time = new double[4]; var kills = new int[2, 3]; var hits = new int[2, 3]; var rounds = new double[2]; var dist = new[] { new List<float>(), new List<float>() }; double won = 0;
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int mine = i % 2;
                var t = new double[4]; var r = new double[2]; var h = new int[2, 3];
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    Aircraft p = w.Aircraft[mine], q = w.Aircraft[1 - mine];
                    float along = SimMath.Angle(p.Forward, q.Forward) * SimMath.Rad2Deg;
                    int aspect = along < 60f ? 0 : along > 120f ? 1 : 2;
                    foreach (var e in w.Events)
                    {
                        if (e.ActorId < 0) continue;
                        int by = e.ActorId == p.Id ? 0 : 1;
                        if (e.Type == SimEventType.GunHit) h[by, aspect]++;
                        if (e.Type == SimEventType.Kill && e.Text.EndsWith("guns")) lock (time) { kills[by, aspect]++; dist[by].Add(Vector3.Distance(p.Position, q.Position)); }
                    }
                    w.Events.Clear();
                    if (!p.Alive || !q.Alive) continue;
                    for (int k = 0; k < 2; k++) { var s = k == 0 ? p : q; if (s.Input.FireGun && !s.GunOverheated) r[k] += SimConfig.Dt * WeaponDefs.Gun.RoundsPerSecond; }
                    if (Vector3.Distance(p.Position, q.Position) > Near) continue;
                    t[Of(p, q) + 1] += SimConfig.Dt; t[3] += SimConfig.Dt;
                }
                lock (time) { won += w.Winner < 0 ? 0.5 : w.Winner == mine ? 1 : 0; for (int k = 0; k < 4; k++) time[k] += t[k]; for (int k = 0; k < 2; k++) { rounds[k] += r[k]; for (int x = 0; x < 3; x++) hits[k, x] += h[k, x]; } }
            });
            Console.WriteLine($"{a.Name} v {b.Name}, {jets}, {bouts.Count} fights: wins {100 * won / bouts.Count:0}%; inside 3 km {time[3] / bouts.Count:0} s a fight: offensive {100 * time[2] / time[3]:0}%, defensive {100 * time[0] / time[3]:0}%, neither {100 * time[1] / time[3]:0}%");
            for (int k = 0; k < 2; k++)
            {
                int all = hits[k, 0] + hits[k, 1] + hits[k, 2];
                Console.WriteLine($"   {(k == 0 ? a : b).Name,-12} gun kills behind {kills[k, 0]}, head on {kills[k, 1]}, side {kills[k, 2]}, median {(dist[k].Count > 0 ? dist[k].OrderBy(x => x).ElementAt(dist[k].Count / 2) : 0):0} m; hits behind {100.0 * hits[k, 0] / Math.Max(all, 1):0}%, head on {100.0 * hits[k, 1] / Math.Max(all, 1):0}%, side {100.0 * hits[k, 2] / Math.Max(all, 1):0}%; {rounds[k] / bouts.Count:0} rounds and {(double)all / bouts.Count:0.0} hits a fight, {100 * all / Math.Max(rounds[k], 1):0}% hit");
            }
        }
    }
}
