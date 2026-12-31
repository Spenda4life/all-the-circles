using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Brain = AllTheCircles.Gens.P12.BotBrain;
using Move = AllTheCircles.Gens.P12.Foresight.Move;

namespace AllTheCircles.Arena
{
    /// <summary>"moves A B": the moves A (a P12) flies in whole fights: how often each, and for how long. A time counts from 0.4 s flown in one go.</summary>
    static class MoveCount
    {
        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            foreach (var pair in jets != null ? new[] { jets } : new[] { "RR", "XX", "R", "X" })
            {
                var bouts = new List<Bout>(); for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, pair);
                int n = Enum.GetValues<Move>().Length; var time = new double[n]; var times = new int[n]; var fights = new int[n]; double near = 0, all = 0; var ahead = new double[n];
                Parallel.For(0, bouts.Count, i =>
                {
                    int mine = i % 2, last = -1; float since = 0f, start = 0f; double nr = 0; var t = new double[n]; var k = new int[n]; var gain = new double[n];
                    static float Ahead(Aircraft p, Aircraft q) { Vector3 to = q.Position - p.Position; return (SimMath.Angle(q.Forward, -to) - SimMath.Angle(p.Forward, to)) * SimMath.Rad2Deg; }
                    Flier.Fly(bouts[i], terrain, false, w =>
                    {
                        Aircraft p = w.Aircraft[mine], q = w.Aircraft[1 - mine];
                        if (!p.Alive || !q.Alive) return;
                        if (Vector3.Distance(p.Position, q.Position) < Advantage.Near) nr += SimConfig.Dt;
                        var brain = (Brain)p.Pilot; int now = w.Time - brain.FlownAt < 0.05f ? (int)brain.Flown : -1;
                        if (now >= 0) t[now] += SimConfig.Dt;
                        if (now == last) return;
                        if (last >= 0 && w.Time - since >= 0.4f) { k[last]++; gain[last] += Ahead(p, q) - start; }
                        last = now; since = w.Time; start = Ahead(p, q);
                    });
                    lock (time) { near += nr; for (int m = 0; m < n; m++) { time[m] += t[m]; all += t[m]; times[m] += k[m]; ahead[m] += gain[m]; if (k[m] > 0) fights[m]++; } }
                });
                Console.WriteLine($"{a.Name} v {b.Name}, {pair}, {bouts.Count} fights; {near / bouts.Count:0} s a fight inside 3 km, {all / bouts.Count:0} s of it by look ahead");
                foreach (int m in Enumerable.Range(0, n).OrderByDescending(m => time[m]).Where(m => time[m] > 0))
                    Console.WriteLine($"   {(Move)m,-10} {100 * time[m] / all,5:0.0}% of the time, {(double)times[m] / bouts.Count,5:0.0} times a fight, in {100 * fights[m] / bouts.Count,3}% of fights, nose gains {(times[m] > 0 ? ahead[m] / times[m] : 0),4:0} deg each");
            }
        }
    }
}
