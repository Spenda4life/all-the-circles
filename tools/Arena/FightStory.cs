using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>How 1v1s between two bots are decided: what the first pass costs each and what that says of the winner, and from which side and how fast the hits come.</summary>
    static class FightStory
    {
        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 1, jets);
            var rows = new (float Mine, float Theirs, float Won, float Time, float PassAt)[bouts.Count];
            var hits = new double[2, 4, 3]; // whose, target's aspect, target's speed
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int m = i % 2; bool near = false, passed = false; float h0 = 100, h1 = 100, at = 0;
                float full = w.Aircraft[0].Health;
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    Aircraft p = w.Aircraft[m], q = w.Aircraft[1 - m];
                    foreach (var e in w.Events) if (e.Type == SimEventType.GunHit && e.ActorId >= 0)
                    {
                        var s = w.Get(e.ActorId); var t = s == p ? q : p;
                        float asp = SimMath.Angle(t.Forward, s.Position - t.Position) * SimMath.Rad2Deg, sp = t.Speed / t.BestTurnSpeed;
                        lock (hits) hits[s == p ? 0 : 1, asp < 30 ? 0 : asp < 90 ? 1 : asp < 150 ? 2 : 3, sp < 0.5f ? 0 : sp < 0.8f ? 1 : 2]++;
                    }
                    w.Events.Clear();
                    float d = Vector3.Distance(p.Position, q.Position);
                    if (d < 600) near = true;
                    if (!passed && (near && Vector3.Dot(q.Position - p.Position, q.Velocity - p.Velocity) > 0 || !p.Alive || !q.Alive)) { passed = true; h0 = Math.Max(0, p.Health) / full * 100; h1 = Math.Max(0, q.Health) / full * 100; at = w.Time; }
                }
                rows[i] = (h0, h1, w.Winner < 0 ? 0.5f : w.Winner == m ? 1 : 0, w.Time, at);
            });
            Console.WriteLine($"{a.Name} v {b.Name} {jets}: wins {100 * rows.Average(r => r.Won):0.0}% of {rows.Length}; after the first pass health {rows.Average(r => r.Mine):0} v {rows.Average(r => r.Theirs):0}; first pass at {rows.Average(r => r.PassAt):0} s, end {rows.Average(r => r.Time):0} s");
            foreach (var (lo, hi) in new[] { (-101f, -40f), (-40f, -15f), (-15f, -1f), (-1f, 1f), (1f, 15f), (15f, 40f), (40f, 101f) })
            {
                var g = rows.Where(r => r.Mine - r.Theirs > lo && r.Mine - r.Theirs <= hi).ToList();
                if (g.Count > 0) Console.WriteLine($"   health ahead by {lo,4:0} to {hi,4:0} after it: {g.Count,4} fights, wins {100 * g.Average(r => r.Won):0}%");
            }
            var none = rows.Where(r => r.Mine > 99 && r.Theirs > 99).ToList();
            Console.WriteLine($"   nobody hit in it: {none.Count}; somebody dead in it: {rows.Count(r => r.Mine <= 0 || r.Theirs <= 0)}");
            for (int s = 0; s < 2; s++) Console.WriteLine($"   hits by {(s == 0 ? a.Name : b.Name)} a fight, from ahead, front side, rear side, behind (target slow/mid/fast): " + string.Join("  ", Enumerable.Range(0, 4).Select(k => string.Join("/", Enumerable.Range(0, 3).Select(v => $"{hits[s, k, v] / rows.Length:0.0}")))));
        }
    }
}
