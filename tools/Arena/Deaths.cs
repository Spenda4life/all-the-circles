using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>How jets die in two rate jets v two radius jets: what the killer and the dead one were doing in the seconds before.</summary>
    internal static class Deaths
    {
        private sealed class Row { public float Behind, Speed, Near, Mate, MateOn, Known, Two, Alt, KillerSpeed, HighG; public string By; public int N; public bool First, Alone; }

        public static void Run(Entrant a, Entrant b, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 2, "R"); // A in the rate jets from both sides ("RX" gave B the rate jets in every other fight)
            var rows = new[] { new List<Row>(), new List<Row>() };
            var secs = new double[2, 4]; int won = 0, n = 0; var gained = new int[3, 2]; var kept = new int[3, 2]; var lasts = new List<float>(); var kill1 = new List<float>(); var swing = new List<double>(); int sams = 0, clashes = 0; double spells = 0, cashed = 0; var after = new int[2, 2];
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int rate = bouts[i].J0 == 0 ? 0 : 1; int Side(Aircraft x) => x.Team == rate ? 0 : 1;
                var log = new Dictionary<int, List<(float T, float[] S)>>(); foreach (var x in w.Aircraft) log[x.Id] = new List<(float, float[])>();
                var mine = new[] { new List<Row>(), new List<Row>() }; var s4 = new double[2, 4]; int first = -1; float got = -1f, pass = -1f, last = float.MaxValue; var dead = new int[2]; int sam = 0, clash = 0, sp = 0, ca = 0;
                var pairs = (from x in w.Aircraft from y in w.Aircraft where x.Team == rate && y.Team == 1 - rate select (Jets: new[] { x, y }, Gains: new PositionGains())).ToArray(); var over = new HashSet<PositionGains>();
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    if (pass < 0f) { float d = pairs.Min(p => p.Jets[0].Alive && p.Jets[1].Alive ? Vector3.Distance(p.Jets[0].Position, p.Jets[1].Position) : float.MaxValue); if (last < 1500f && d > last) pass = w.Time; last = d; }
                    else foreach (var p in pairs) if (p.Jets[0].Alive && p.Jets[1].Alive) p.Gains.Tick(w.Time, p.Jets); else if (over.Add(p.Gains)) p.Gains.Dead(w.Time, p.Jets[0].Alive ? 0 : p.Jets[1].Alive ? 1 : -1);
                    if (w.Ticks % 12 == 0) foreach (var x in w.Aircraft)
                    {
                        if (!x.Alive) continue;
                        bool off = false, def = false; float worst = 0f; Aircraft on = null; float mateOff = 0f;
                        foreach (var e in w.Aircraft)
                        {
                            if (!e.Alive || e.Team == x.Team) continue; Vector3 to = e.Position - x.Position; float d = to.Length();
                            float mineOff = SimMath.Angle(x.Forward, to) * SimMath.Rad2Deg, his = SimMath.Angle(e.Forward, -to) * SimMath.Rad2Deg;
                            if (d < 3000f && mineOff - his > 40f && his < 60f) { def = true; if (mineOff > worst) { worst = mineOff; on = e; } }
                            if (d < 3000f && his - mineOff > 40f && mineOff < 60f) off = true;
                        }
                        s4[Side(x), off ? def ? 2 : 0 : def ? 1 : 3]++;
                        var m = w.Aircraft.FirstOrDefault(q => q.Team == x.Team && q != x && q.Alive);
                        if (m != null && on != null) mateOff = SimMath.Angle(m.Forward, on.Position - m.Position) * SimMath.Rad2Deg;
                        var said = x.Input.Designated > 0 ? x.Input.Designated - 1 : -1;
                        log[x.Id].Add((w.Time, new[] { def ? 1f : 0f, x.Speed / x.BestTurnSpeed, m == null ? -1f : Vector3.Distance(m.Position, x.Position), m == null ? -1f : on == null ? -2f : mateOff, on == null ? -1f : said == on.Id ? 1f : 0f, off ? 1f : 0f, x.Position.Y, on == null ? -1f : on.Speed / on.BestTurnSpeed, on == null ? -1f : Vector3.Distance(on.Position, x.Position) }));
                    }
                    foreach (var e in w.Events) if (e.Type == SimEventType.Kill)
                    {
                        var x = w.Get(e.TargetId); if (x == null) continue; int s = Side(x); dead[s]++; if (s == 1 && got < 0f) got = w.Time;
                        if (x.DeathCause == World.SamKill) sam++; else if (e.ActorId < 0) clash++; if (first < 0) first = s;
                        var l = log[x.Id]; var r = new Row { By = e.ActorId < 0 ? "none" : e.Text.EndsWith("guns") ? "gun" : "missile", First = mine[0].Count + mine[1].Count == 0, Alone = !w.Aircraft.Any(q => q.Team == x.Team && q != x && q.Alive) };
                        for (int k = l.Count - 1; k >= 0 && l[k].S[0] > 0f; k--) r.Behind += 0.2f; // how long the enemy had been behind, without a break
                        var z = l.LastOrDefault(q => q.T <= w.Time - 5f).S; if (z != null) { r.Speed = z[1]; r.Mate = z[2]; r.MateOn = z[3]; r.Known = z[4]; r.Two = z[5]; r.Alt = z[6]; r.KillerSpeed = z[7]; r.Near = z[8]; mine[s].Add(r); }
                    }
                    w.Events.Clear();
                }
                foreach (var p in pairs) for (int x = 0; x < p.Gains.Gains.Count; x++) if (p.Gains.Gains[x].Jet == 0) { sp++; if (p.Gains.Held[x] >= 10f) ca++; }
                lock (rows) { n++; lasts.Add(w.Time); kill1.Add(got < 0f ? 999f : got); swing.Add(dead[1] - dead[0]); sams += sam; clashes += clash; spells += sp; cashed += ca;
                    foreach (var p in pairs) for (int x = 0; x < p.Gains.Gains.Count; x++) { var g = p.Gains.Gains[x]; gained[g.Kind + 1, g.Jet]++; if (p.Gains.Held[x] >= 3f) kept[g.Kind + 1, g.Jet]++; }
                    if (w.Winner == rate) won++; for (int s = 0; s < 2; s++) { rows[s].AddRange(mine[s]); for (int k = 0; k < 4; k++) secs[s, k] += s4[s, k]; } if (first >= 0) { after[first, 1]++; if (w.Winner >= 0 && (w.Winner == rate ? 0 : 1) == first) after[first, 0]++; } }
            });
            Console.WriteLine($"rate pair {a.Name} v radius pair {b.Name}: {100.0 * won / n:0} of {n}; first loss rate {after[0, 1]} (won anyway {after[0, 0]}), radius {after[1, 1]} (won anyway {after[1, 0]})");
            double mean = swing.Average(), err = 1.96 * Math.Sqrt(swing.Sum(x => (x - mean) * (x - mean)) / Math.Max(n - 1, 1) / n); float Mid(List<float> l) => l.OrderBy(x => x).ElementAt(l.Count / 2);
            string Gain(int[,] of, int c) => $"{100.0 * of[c, 0] / Math.Max(of[c, 0] + of[c, 1], 1):0} of 100 ({of[c, 0] + of[c, 1]})";
            Console.WriteLine($"SUM win {100.0 * won / n:0.0} | kills less losses a fight {mean:0.00} ±{err:0.00}, rate lost {(double)rows[0].Count / n:0.00} radius {(double)rows[1].Count / n:0.00} | first kill {Mid(kill1):0} s, over {Mid(lasts):0} s | SAM {sams} ground or mid-air {clashes} | position gained by rate two-circle {Gain(gained, 2)} held {Gain(kept, 2)}, one-circle {Gain(gained, 0)} held {Gain(kept, 0)} | rate's gains {spells / n:0.0} a fight, {100 * cashed / Math.Max(spells, 1):0}% killed in 10 s | rate off:def {100 * (secs[0, 0]) / Enumerable.Range(0, 4).Sum(k => secs[0, k]):0.0}:{100 * (secs[0, 1]) / Enumerable.Range(0, 4).Sum(k => secs[0, k]):0.0}");
            for (int s = 0; s < 2; s++)
            {
                double all = Enumerable.Range(0, 4).Sum(k => secs[s, k]); string name = s == 0 ? "rate" : "radius";
                Console.WriteLine($"{name}: time offensive {100 * secs[s, 0] / all:0.0}, defensive {100 * secs[s, 1] / all:0.0}, both {100 * secs[s, 2] / all:0.0}; dead {rows[s].Count}: " + string.Join(", ", rows[s].GroupBy(r => r.By).Select(g => $"{g.Key} {g.Count()}")));
                foreach (var g in rows[s].GroupBy(r => (r.By, r.Alone)).OrderBy(g => g.Key.ToString()))
                {
                    var q = g.ToArray(); float Med(Func<Row, float> f, Func<Row, bool> ok = null) { var v = q.Where(ok ?? (_ => true)).Select(f).OrderBy(v => v).ToArray(); return v.Length > 0 ? v[v.Length / 2] : float.NaN; }
                    double P(Func<Row, bool> f) => 100.0 * q.Count(f) / q.Length;
                    Console.WriteLine($"  by {g.Key.By}{(g.Key.Alone ? ", last jet" : ", mate alive")} {q.Length}: enemy behind it for {Med(r => r.Behind):0.0} s; 5 s before: speed {Med(r => r.Speed):0.00}, height {Med(r => r.Alt):0}, enemy behind {P(r => r.Known >= 0):0}% (fighting that one {P(r => r.Known == 1):0}%, chaser's speed {Med(r => r.KillerSpeed, r => r.Known >= 0):0.00}, at {Med(r => r.Near, r => r.Known >= 0):0} m), itself behind another {P(r => r.Two > 0):0}%, teammate at {Med(r => r.Mate, r => r.Mate >= 0):0} m, teammate's nose off the chaser {Med(r => r.MateOn, r => r.MateOn >= 0):0} deg");
                }
            }
        }
    }
}
