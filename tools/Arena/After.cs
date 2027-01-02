using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>What becomes of a 2v2 after its first kill, by which side scored it: how long the second jet lasts, whether its killer's missile was already flying, and the two against the one as they stood.</summary>
    static class After
    {
        private sealed class Row { public int Side; public bool Won, Air; public float Next = -1f; public int NextSide = -1; public float[] Lone, Pair, DuelR, DuelX; }

        public static void Run(Entrant a, Entrant b, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>(); for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 2, "R");
            var rows = new List<Row>();
            static float[] Of(Aircraft j, IEnumerable<Aircraft> foes) { var f = foes.OrderBy(q => Vector3.Distance(q.Position, j.Position)).First(); Vector3 to = f.Position - j.Position; return new[] { j.Speed / j.BestTurnSpeed, j.Health, j.Missiles, j.Flares, to.Length(), SimMath.Angle(j.Forward, to) * SimMath.Rad2Deg, SimMath.Angle(f.Forward, -to) * SimMath.Rad2Deg }; }
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int rate = bouts[i].J0 == 0 ? 0 : 1; Row r = null; float t0 = 0f; var flying = new HashSet<int>();
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    foreach (var e in w.Events) if (e.Type == SimEventType.Kill)
                    {
                        var x = w.Get(e.TargetId); if (x == null) continue; int s = x.Team == rate ? 1 : 0; // the side that scored: 0 rate, 1 radius
                        if (r == null)
                        {
                            r = new Row { Side = s }; t0 = w.Time; foreach (var m in w.Missiles) flying.Add(m.TargetId);
                            var lone = w.Aircraft.FirstOrDefault(q => q.Alive && q.Team == x.Team); var two = w.Aircraft.Where(q => q.Alive && q.Team != x.Team).ToArray();
                            if (lone == null || two.Length == 0) { r = null; continue; }
                            r.Lone = Of(lone, two); r.Pair = Enumerable.Range(0, 7).Select(k => two.Average(j => Of(j, new[] { lone })[k])).ToArray();
                        }
                        else if (r.Next < 0f) { r.Next = w.Time - t0; r.NextSide = s; r.Air = flying.Contains(x.Id) && r.Next < 8f;
                            var left = w.Aircraft.Where(q => q.Alive).ToArray(); if (left.Length == 2 && left[0].Team != left[1].Team) { var q0 = left.First(q => q.Team == rate); var q1 = left.First(q => q.Team != rate); r.DuelR = Of(q0, new[] { q1 }); r.DuelX = Of(q1, new[] { q0 }); } }
                    }
                    w.Events.Clear();
                }
                if (r != null) { r.Won = w.Winner == (r.Side == 0 ? rate : 1 - rate); lock (rows) rows.Add(r); }
            });
            string[] name = { "rate", "radius" };
            string Mean(List<float[]> q) => string.Join(" ", Enumerable.Range(0, 7).Select(k => $"{q.Average(r => r[k]):0.0}"));
            for (int s = 0; s < 2; s++) foreach (bool rateWon in new[] { true, false })
            {
                var q = rows.Where(r => r.Side == s && r.DuelR != null && (r.Side == 0 ? r.Won : !r.Won) == rateWon).ToList(); if (q.Count > 0) Console.WriteLine($"one for one, {name[s]} first, last duel won by {name[rateWon ? 0 : 1]} {q.Count}: rate {Mean(q.ConvertAll(r => r.DuelR))} | radius {Mean(q.ConvertAll(r => r.DuelX))}");
            }
            for (int s = 0; s < 2; s++)
            {
                var l = rows.Where(r => r.Side == s).ToList(); if (l.Count == 0) continue;
                string Line(IEnumerable<Row> q, Func<Row, float[]> f) => string.Join(" ", Enumerable.Range(0, 7).Select(k => $"{q.Average(r => f(r)[k]):0.0}"));
                Console.WriteLine($"{name[s]} pair scored first in {l.Count} of {rows.Count}, won {l.Count(r => r.Won)}; next kill after (s): " + string.Join("  ", new[] { 0, 1 }.Select(k => { var t = l.Where(r => r.NextSide == k).Select(r => r.Next).OrderBy(v => v).ToList(); return t.Count == 0 ? $"{name[k]} 0" : $"{name[k]} {t.Count} (median {t[t.Count / 2]:0}, within 8 s {t.Count(v => v < 8f)}, missile already flying {l.Count(r => r.NextSide == k && r.Air)})"; })));
                Console.WriteLine($"   at the first kill: speed health missiles flares distance nose-off enemy's-nose-off"); 
                foreach (bool won in new[] { true, false }) { var q = l.Where(r => r.Won == won).ToList(); if (q.Count > 0) Console.WriteLine($"   {(won ? "won" : "lost"),4} {q.Count,3}: the two {Line(q, r => r.Pair)} | the lone one {Line(q, r => r.Lone)}"); }
            }
        }
    }
}
