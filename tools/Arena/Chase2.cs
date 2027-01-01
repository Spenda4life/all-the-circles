using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>"chases A B --jets X": 2v2, what A's jets do while behind the enemy they fight: how far, how fast, how near the gun, and when another enemy has its nose on them.</summary>
    static class Chase2
    {
        private static readonly float[] Far = { 300f, 450f, 600f, 900f, 1300f, 3000f };
        public static void Run(Entrant a, Entrant b, string jets, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>(); for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 2, jets);
            var sum = new double[Far.Length, 9]; var ends = new SortedDictionary<string, int>(); var lasts = new List<float>(); object sync = new object();
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int mine = i % 2; var s = new double[Far.Length, 9]; var on = new Dictionary<int, (int Foe, float Since, float Last)>(); var my = new List<(string, float)>();
                void End(int id, string how) { if (on.Remove(id, out var z) && z.Last - z.Since > 1f) my.Add((how, z.Last - z.Since)); }
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    foreach (var e in w.Events)
                    {
                        if (e.Type != SimEventType.Kill) continue;
                        string by = e.ActorId < 0 ? "other" : e.Text.EndsWith("guns") ? "gun" : "missile";
                        if (on.ContainsKey(e.TargetId)) End(e.TargetId, (e.ActorId == on[e.TargetId].Foe ? "shot by the chased, " : "shot by another, ") + by);
                        foreach (var k in on.Where(x => x.Value.Foe == e.TargetId).Select(x => x.Key).ToList()) End(k, (k == e.ActorId ? "killed it, " : "it died, ") + by);
                    }
                    w.Events.Clear();
                    foreach (var p in w.Aircraft)
                    {
                        if (p.Team != mine || !p.Alive) continue;
                        var q = w.Aircraft.Where(x => x.Alive && x.Team != mine && Advantage.Of(p, x) > 0).OrderBy(x => Vector3.Distance(x.Position, p.Position)).FirstOrDefault();
                        if (q == null) { if (on.TryGetValue(p.Id, out var z) && w.Time - z.Last > 3f) End(p.Id, "lost it"); continue; }
                        if (!on.TryGetValue(p.Id, out var o) || o.Foe != q.Id) { End(p.Id, "another"); on[p.Id] = (q.Id, w.Time, w.Time); } else on[p.Id] = (o.Foe, o.Since, w.Time);
                        Vector3 to = q.Position - p.Position; float d = to.Length(); int k = Array.FindIndex(Far, x => d < x); if (k < 0) continue;
                        bool third = w.Aircraft.Any(x => x.Alive && x.Team != mine && x != q && Advantage.Of(p, x) < 0);
                        Vector3 lead = to + (q.Velocity - p.Velocity) * (d / 1000f);
                        double[] v = { 1, SimMath.Angle(p.Forward, lead) * SimMath.Rad2Deg, Vector3.Dot(p.Velocity - q.Velocity, to / d), p.Speed / p.BestTurnSpeed, q.Speed / q.BestTurnSpeed, p.Speed, q.Speed, third ? 1 : 0, p.Input.FireGun ? 1 : 0 };
                        for (int c = 0; c < 9; c++) s[k, c] += v[c] * SimConfig.Dt;
                    }
                }
                foreach (var id in on.Keys.ToList()) End(id, "fight over");
                lock (sync) { for (int k = 0; k < Far.Length; k++) for (int c = 0; c < 9; c++) sum[k, c] += s[k, c]; foreach (var (h, t) in my) { ends[h] = ends.GetValueOrDefault(h) + 1; lasts.Add(t); } }
            });
            Console.WriteLine($"{a.Name} v {b.Name}, {bouts.Count} fights\n   to m   s/fight  offlead closing speedA speedB m/sA m/sB  third% firing%");
            for (int k = 0; k < Far.Length; k++) Console.WriteLine($"   {Far[k],5} " + string.Join(" ", Enumerable.Range(0, 9).Select(c => $"{(c == 0 ? sum[k, 0] / bouts.Count : sum[k, c] / Math.Max(sum[k, 0], 1e-6)) * (c > 6 ? 100 : 1),8:0.0#}")));
            Console.WriteLine($"   {lasts.Count / (float)bouts.Count:0.0} chases a fight, median {lasts.OrderBy(x => x).ElementAtOrDefault(lasts.Count / 2):0.0} s; ended: " + string.Join("; ", ends.Select(x => $"{x.Key} {x.Value}")));
        }
    }
}
