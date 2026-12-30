using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>How each of some bots flies against the first of them, inside 5 km: to check that two ways to fight really differ.</summary>
    static class Habits
    {
        public static void Run(List<Entrant> all, int seeds, int from, string jets, Terrain terrain, int threads)
        {
            Console.WriteLine($"{"",-26}  speed  climb/dive  height   turns  same way round   won");
            Console.WriteLine($"{"",-26} x best        deg       m       g    % of turning     %");
            foreach (var e in all)
            {
                var bouts = new List<Bout>();
                for (int s = 0; s < seeds; s++) Card.Add(bouts, e, all[0], from + s, 1, jets);
                var sum = new double[7]; int next = 0;
                var ts = Enumerable.Range(0, threads > 0 ? threads : Environment.ProcessorCount).Select(_ => new Thread(() =>
                {
                    for (int i; (i = Interlocked.Increment(ref next) - 1) < bouts.Count;)
                    {
                        int team = i % 2; var mine = new double[7];
                        var r = Flier.Fly(bouts[i], terrain, false, w =>
                        {
                            if (w.Ticks % 30 != 0) return;
                            var a = w.Aircraft.FirstOrDefault(x => x.Team == team && x.Alive); var b = w.Aircraft.FirstOrDefault(x => x.Team != team && x.Alive);
                            if (a == null || b == null || Vector3.Distance(a.Position, b.Position) > 5000f) return;
                            mine[0]++; mine[1] += a.Speed / a.BestTurnSpeed; mine[2] += Math.Abs(Math.Asin(Math.Clamp(a.Velocity.Y / Math.Max(a.Speed, 1f), -1f, 1f))) * 180 / Math.PI;
                            mine[3] += a.Position.Y - b.Position.Y; mine[4] += a.LoadFactor;
                            float ra = Round(a), rb = Round(b);
                            if (Math.Abs(ra) > 0.05f && Math.Abs(rb) > 0.05f) { mine[5]++; if (ra * rb > 0f) mine[6]++; }
                        });
                        lock (sum) { for (int k = 0; k < 7; k++) sum[k] += mine[k]; }
                        lock (bouts) won += r.Score(team);
                    }
                })).ToList();
                won = 0; ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join());
                Console.WriteLine($"{e.Name[..Math.Min(26, e.Name.Length)],-26} {sum[1] / sum[0],6:0.00} {sum[2] / sum[0],11:0.0} {sum[3] / sum[0],7:0} {sum[4] / sum[0],7:0.0} {100 * sum[6] / Math.Max(1, sum[5]),16:0} {100 * won / bouts.Count,5:0}");
            }
        }
        private static double won;

        /// <summary>Rate of turn over the ground, rad/s, right above 0.</summary>
        private static float Round(Aircraft a) => Vector3.Cross(a.Velocity, a.Acceleration).Y / Math.Max(a.Velocity.X * a.Velocity.X + a.Velocity.Z * a.Velocity.Z, 1f);
    }
}
