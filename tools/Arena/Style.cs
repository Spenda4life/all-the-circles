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
                for (int i = 0; i < seeds; i++) Card.Add(bouts, a, foe ?? a, from + i, size, "R"); // each seed from both sides (until 2027-01-01 "RX", which flew the same fight twice: read older errors as 1.4 times as wide)
                double won = 0; int n = 0, left = 0; var len = new double[4, 2]; var spent = new double[2]; var speed = new double[2]; int passes = 0; double off = 0, near = 0; var kills = new int[2, 3]; var circ = new double[2, 5]; var by = new SortedDictionary<string, int>(); var times = new List<float>();
                // ARENA_TARGET=500 (Michael, 2027-01-02): a fight left out is replaced by the next one until so many are decided. Counted in the order of the seeds, not of finishing, or quick fights would be favoured.
                int target = int.TryParse(Environment.GetEnvironmentVariable("ARENA_TARGET"), out int goal) ? goal : int.MaxValue, draws = 0, sams = 0, flown = 0;
                var count = new Action[bouts.Count]; var ended = new char[bouts.Count]; bool enough = false;
                void Ended(int i, char how)
                {
                    lock (len)
                    {
                        ended[i] = how; flown++;
                        int d = 0; for (int x = 0; x < ended.Length && ended[x] != 0 && !enough; x++) if (ended[x] == 'd' && ++d >= target) enough = true;
                        if (flown % 20 == 0) Console.Error.WriteLine($"{size}v{size}: {flown} flown, {ended.Count(x => x == 'd')} decided");
                    }
                }
                System.Threading.Tasks.Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(Enumerable.Range(0, bouts.Count), System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering), new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
                {
                    if (enough) return;
                    var w = Flier.Build(bouts[i], terrain); int rate = bouts[i].J0 == 0 ? 0 : 1;
                    float pass = -1f, last = float.MaxValue; var e0 = new float[2]; var de = new float[2]; var v = new float[2]; bool done = false; double o = 0, t = 0; var k = new int[2, 3]; var cc = new double[2, 5]; var mineBy = new List<string>();
                    var pairs = (from x in w.Aircraft from y in w.Aircraft where x.Team == 0 && y.Team == 1 select (Jets: new[] { x, y }, Gains: new PositionGains())).ToArray(); var over = new HashSet<PositionGains>();
                    while (w.State == MatchState.Running && w.Time < Flier.Longest)
                    {
                        w.Tick(SimConfig.Dt);
                        foreach (var e in w.Events) if (e.Type == SimEventType.Kill) mineBy.Add(e.ActorId < 0 ? (e.Text.Contains("collided") ? "mid-air" : "other") : (w.Get(e.ActorId).Team == rate ? "rate " : "radius ") + e.Text[(e.Text.LastIndexOf(' ') + 1)..]);
                        if (Result.Clean && w.Aircraft.Any(x => !x.Alive && x.DeathCause == World.SamKill)) { Ended(i, 's'); return; } // ARENA_CLEAN: counts for nobody, its position gains neither
                        foreach (var e in w.Events)
                            if (e.Type == SimEventType.Kill && e.ActorId >= 0 && e.Text.EndsWith("guns"))
                            {
                                float along = SimMath.Angle(w.Get(e.ActorId).Forward, w.Get(e.TargetId).Forward) * SimMath.Rad2Deg;
                                k[w.Get(e.ActorId).Team == rate ? 0 : 1, along < 60f ? 0 : along > 120f ? 1 : 2]++;
                            }
                        w.Events.Clear();
                        if (w.Ticks % 15 == 0) foreach (var p in pairs)
                            {
                                var (x, y) = p.Jets[0].Team == rate ? (p.Jets[0], p.Jets[1]) : (p.Jets[1], p.Jets[0]);
                                if (!x.Alive || !y.Alive || Vector3.Distance(x.Position, y.Position) > 3000f) continue;
                                static float Yaw(Aircraft j) => Vector3.Cross(j.Velocity, j.Acceleration).Y / Math.Max(j.Velocity.LengthSquared(), 1f) * SimMath.Rad2Deg;
                                float a0 = Yaw(x), b0 = Yaw(y); if (Math.Abs(a0) < 4f || Math.Abs(b0) < 4f) continue;
                                int c = a0 > 0f == b0 > 0f ? 1 : 0;
                                cc[c, 0]++; cc[c, 1] += x.Speed; cc[c, 2] += y.Speed; cc[c, 3] += x.Body.TurnRate * SimMath.Rad2Deg; cc[c, 4] += y.Body.TurnRate * SimMath.Rad2Deg;
                            }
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
                    if (Result.Clean && w.Winner < 0) { Ended(i, 'n'); return; }
                    double mine = w.Winner < 0 ? 0.5 : w.Winner == rate ? 1 : 0;
                    count[i] = () =>
                    {
                        foreach (var p in pairs) for (int x = 0; x < p.Gains.Gains.Count; x++) { var g = p.Gains.Gains[x]; int by = p.Jets[g.Jet].Team == rate ? 0 : 1; gained[g.Kind + 1, by]++; if (p.Gains.Held[x] >= 3f) kept[g.Kind + 1, by]++; }
                        for (int x = 0; x < 2; x++) for (int y = 0; y < 5; y++) circ[x, y] += cc[x, y];
                        foreach (var m in mineBy) by[m] = by.GetValueOrDefault(m) + 1;
                        times.Add(w.Time);
                        won += mine; n++; near += t; off += o;
                        for (int s = 0; s < 2; s++) for (int x = 0; x < 3; x++) kills[s, x] += k[s, x];
                        if (pass >= 0f) { int at = 0; while (w.Time - pass > Ends[at]) at++; len[at, 0] += mine; len[at, 1]++; }
                        if (done) { passes++; for (int s = 0; s < 2; s++) { spent[s] += de[s]; speed[s] += v[s]; } }
                    };
                    Ended(i, 'd');
                });
                for (int i = 0; i < bouts.Count && n < target && ended[i] != 0; i++) if (ended[i] == 'd') count[i](); else { left++; if (ended[i] == 's') sams++; else draws++; }
                double share = won / n;
                Console.WriteLine($"{(foe == null ? a.Name + " in every seat" : a.Name + "'s rate jets v " + foe.Name + "'s radius jets")}, {size}v{size}: the rate jet wins {100 * share:0.0} ±{196 * Math.Sqrt(share * (1 - share) / n):0.0} of 100 ({n} fights){(Result.Clean ? $", left out {left} ({draws} draws, {sams} with a SAM kill)" : "")}");
                string Gained(int c, int[,] of = null) { of ??= gained; int all = of[c, 0] + of[c, 1]; double q = (double)of[c, 0] / Math.Max(all, 1); return $"{100 * q:0} ±{196 * Math.Sqrt(q * (1 - q) / Math.Max(all, 1)):0} of 100 ({all})"; }
                Console.WriteLine($"   position gained by the rate jet: two-circle {Gained(2)}, one-circle {Gained(0)}, neither {Gained(1)}");
                Console.WriteLine($"   of those held 3 s or more: two-circle {Gained(2, kept)}, one-circle {Gained(0, kept)}");
                for (int c = 1; c >= 0; c--) { double z = Math.Max(circ[c, 0], 1); Console.WriteLine($"   flown in {(c == 1 ? "two" : "one")}-circle turns inside 3 km ({circ[c, 0] / 4:0} s): rate {circ[c, 1] / z * 1.944:0} kt {circ[c, 3] / z:0.0} deg/s, radius {circ[c, 2] / z * 1.944:0} kt {circ[c, 4] / z:0.0} deg/s"); }
                times.Sort(); Console.WriteLine($"   deaths: {string.Join(", ", by.Select(x => $"{x.Key} {x.Value}"))}; median fight {times[times.Count / 2]:0} s");
                Console.WriteLine("   by time from the first pass to the end: " + string.Join(", ", Enumerable.Range(0, 4).Select(x => $"{(x == 0 ? "under 15 s" : x == 3 ? "over 60 s" : $"to {Ends[x]:0} s")} {(len[x, 1] > 0 ? 100 * len[x, 0] / len[x, 1] : 0):0}% of {len[x, 1]:0}")));
                Console.WriteLine($"   10 s after the pass: energy spent rate {100 * spent[0] / Math.Max(passes, 1):0}%, radius {100 * spent[1] / Math.Max(passes, 1):0}%; speed over best turn speed {speed[0] / Math.Max(passes, 1):0.00} and {speed[1] / Math.Max(passes, 1):0.00} ({passes} fights)");
                Console.WriteLine($"   gun kills behind:head on:side, rate {kills[0, 0]}:{kills[0, 1]}:{kills[0, 2]}, radius {kills[1, 0]}:{kills[1, 1]}:{kills[1, 2]}" + (size == 1 ? $"; one of them offensive {100 * off / Math.Max(near, 1):0}% of the time inside 3 km" : ""));
            }
        }
    }
}
