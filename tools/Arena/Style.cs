using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// How the two jets are flown by one bot in every seat (Michael, 2026-12-30: the radius jet cashes in its energy early for a quick kill, the
    /// rate jet stays fast and stretches the fight out; 2v2 is the balance benchmark, 1v1 the check).
    /// </summary>
    internal static class Style
    {
        private static readonly float[] Ends = { 15f, 30f, 60f, float.MaxValue };

        public static void Run(Entrant a, int seeds, int from, Terrain terrain, int only = 0, Entrant foe = null)
        {
            foreach (int size in new[] { 2, 1 })
            {
                if (only > 0 && size != only) continue;
                var gained = new int[3, 2]; var kept = new int[3, 2]; // by turning (one circle, neither, two circles) and by who gained position: rate, radius (PositionGains, as the game's benchmark)
                var bouts = new List<Bout>();
                for (int i = 0; i < seeds; i++) { if (foe == null) Card.Add(bouts, a, a, from + i, size, "RX"); else Card.Add(bouts, a, foe, from + i, size, "R"); } // each seed from both sides
                double won = 0; int n = 0; var len = new double[4, 2]; var spent = new double[2]; var speed = new double[2]; int passes = 0; double off = 0, near = 0; var kills = new int[2, 3];
                System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
                {
                    var w = Flier.Build(bouts[i], terrain); int rate = bouts[i].J0 == 0 ? 0 : 1;
                    float pass = -1f, last = float.MaxValue; var e0 = new float[2]; var de = new float[2]; var v = new float[2]; bool done = false; double o = 0, t = 0; var k = new int[2, 3];
                    var pairs = (from x in w.Aircraft from y in w.Aircraft where x.Team == 0 && y.Team == 1 select (Jets: new[] { x, y }, Gains: new PositionGains())).ToArray(); var over = new HashSet<PositionGains>();
                    while (w.State == MatchState.Running && w.Time < Flier.Longest)
                    {
                        w.Tick(SimConfig.Dt);
                        foreach (var e in w.Events)
                            if (e.Type == SimEventType.Kill && e.ActorId >= 0 && e.Text.EndsWith("guns"))
                            {
                                float along = SimMath.Angle(w.Get(e.ActorId).Forward, w.Get(e.TargetId).Forward) * SimMath.Rad2Deg;
                                k[w.Get(e.ActorId).Team == rate ? 0 : 1, along < 60f ? 0 : along > 120f ? 1 : 2]++;
                            }
                        w.Events.Clear();
                        float d = float.MaxValue;
                        foreach (var p in w.Aircraft) foreach (var q in w.Aircraft) if (p.Alive && q.Alive && p.Team < q.Team) d = Math.Min(d, Vector3.Distance(p.Position, q.Position));
                        float Energy(int side) { float s = 0f; int c = 0; foreach (var x in w.Aircraft) if (x.Alive && (x.Team == rate ? 0 : 1) == side) { s += x.EnergyHeight; c++; } return c > 0 ? s / c : 0f; }
                        if (pass < 0f && last < 1500f && d > last) { pass = w.Time; e0[0] = Energy(0); e0[1] = Energy(1); }
                        last = d;
                        if (!done && pass >= 0f && w.Time >= pass + 10f && w.Aircraft.All(x => x.Alive))
                        {
                            done = true;
                            for (int s = 0; s < 2; s++) { de[s] = 1f - Energy(s) / Math.Max(e0[s], 1f); v[s] = w.Aircraft.Where(x => (x.Team == rate ? 0 : 1) == s).Average(x => x.Speed / x.BestTurnSpeed); }
                        }
                        if (pass >= 0f) foreach (var p in pairs) if (p.Jets[0].Alive && p.Jets[1].Alive) p.Gains.Tick(w.Time, p.Jets); else if (over.Add(p.Gains)) p.Gains.Dead(w.Time, p.Jets[0].Alive ? 0 : p.Jets[1].Alive ? 1 : -1);
                        if (w.Ticks % 6 == 0 && size == 1 && d < Advantage.Near && w.Aircraft.All(x => x.Alive)) { t++; if (Advantage.Of(w.Aircraft[0], w.Aircraft[1]) != 0) o++; }
                    }
                    double mine = w.Winner < 0 ? 0.5 : w.Winner == rate ? 1 : 0;
                    lock (len)
                    {
                        foreach (var p in pairs) for (int x = 0; x < p.Gains.Gains.Count; x++) { var g = p.Gains.Gains[x]; int by = p.Jets[g.Jet].Team == rate ? 0 : 1; gained[g.Kind + 1, by]++; if (p.Gains.Held[x] >= 3f) kept[g.Kind + 1, by]++; }
                        won += mine; n++; near += t; off += o;
                        for (int s = 0; s < 2; s++) for (int x = 0; x < 3; x++) kills[s, x] += k[s, x];
                        if (pass >= 0f) { int at = 0; while (w.Time - pass > Ends[at]) at++; len[at, 0] += mine; len[at, 1]++; }
                        if (done) { passes++; for (int s = 0; s < 2; s++) { spent[s] += de[s]; speed[s] += v[s]; } }
                    }
                });
                double share = won / n;
                Console.WriteLine($"{(foe == null ? a.Name + " in every seat" : a.Name + "'s rate jets v " + foe.Name + "'s radius jets")}, {size}v{size}: the rate jet wins {100 * share:0.0} ±{196 * Math.Sqrt(share * (1 - share) / n):0.0} of 100 ({n} fights)");
                string Gained(int c, int[,] of = null) { of ??= gained; int all = of[c, 0] + of[c, 1]; double q = (double)of[c, 0] / Math.Max(all, 1); return $"{100 * q:0} ±{196 * Math.Sqrt(q * (1 - q) / Math.Max(all, 1)):0} of 100 ({all})"; }
                Console.WriteLine($"   position gained by the rate jet: two-circle {Gained(2)}, one-circle {Gained(0)}, neither {Gained(1)}");
                Console.WriteLine($"   of those held 3 s or more: two-circle {Gained(2, kept)}, one-circle {Gained(0, kept)}");
                Console.WriteLine("   by time from the first pass to the end: " + string.Join(", ", Enumerable.Range(0, 4).Select(x => $"{(x == 0 ? "under 15 s" : x == 3 ? "over 60 s" : $"to {Ends[x]:0} s")} {(len[x, 1] > 0 ? 100 * len[x, 0] / len[x, 1] : 0):0}% of {len[x, 1]:0}")));
                Console.WriteLine($"   10 s after the pass: energy spent rate {100 * spent[0] / Math.Max(passes, 1):0}%, radius {100 * spent[1] / Math.Max(passes, 1):0}%; speed over best turn speed {speed[0] / Math.Max(passes, 1):0.00} and {speed[1] / Math.Max(passes, 1):0.00} ({passes} fights)");
                Console.WriteLine($"   gun kills behind:head on:side, rate {kills[0, 0]}:{kills[0, 1]}:{kills[0, 2]}, radius {kills[1, 0]}:{kills[1, 1]}:{kills[1, 2]}" + (size == 1 ? $"; one of them offensive {100 * off / Math.Max(near, 1):0}% of the time inside 3 km" : ""));
            }
        }
    }
}
