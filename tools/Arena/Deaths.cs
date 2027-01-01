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
        /// <summary>One missile fired at a jet, as things were at the launch, and how it ended.</summary>
        private sealed class Shot { public int Id, At, By, Side; public float T, Nose, Close, D, Lock, Heat, Flares, FlaresEnd, Off, G, N; public bool Hit, Fought; }
        private sealed class Row { public float Behind, Speed, Near, Mate, MateOn, Known, Two, Alt, KillerSpeed, HighG; public string By; public int N; public bool First, Alone; }

        public static void Run(Entrant a, Entrant b, int seeds, int from, Terrain terrain)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, 2, "R"); // A in the rate jets from both sides ("RX" gave B the rate jets in every other fight)
            var rows = new[] { new List<Row>(), new List<Row>() };
            var secs = new double[2, 4]; int won = 0, n = 0; var after = new int[2, 2]; var shots = new List<Shot>(); var ends = new List<float>();
            System.Threading.Tasks.Parallel.For(0, bouts.Count, i =>
            {
                var w = Flier.Build(bouts[i], terrain); int rate = bouts[i].J0 == 0 ? 0 : 1; int Side(Aircraft x) => x.Team == rate ? 0 : 1;
                var log = new Dictionary<int, List<(float T, float[] S)>>(); foreach (var x in w.Aircraft) log[x.Id] = new List<(float, float[])>();
                var mine = new[] { new List<Row>(), new List<Row>() }; var s4 = new double[2, 4]; int first = -1; var fired = new Dictionary<int, Shot>();
                while (w.State == MatchState.Running && w.Time < Flier.Longest)
                {
                    w.Tick(SimConfig.Dt);
                    foreach (var m in w.Missiles)
                    {
                        if (m.ShooterId < 0 || w.Get(m.TargetId) is not { Alive: true } t || w.Get(m.ShooterId) is not { } by) continue;
                        if (!fired.TryGetValue(m.Id, out var q)) fired[m.Id] = q = new Shot { Id = m.Id, At = t.Id, By = by.Id, Side = Side(t), T = w.Time, Nose = SimMath.Angle(by.Forward, t.Position - by.Position) * SimMath.Rad2Deg, Close = Vector3.Dot(by.Velocity - t.Velocity, SimMath.SafeNormalize(t.Position - by.Position, by.Forward)), D = Vector3.Distance(t.Position, by.Position), Lock = m.Lock, Heat = t.Heat, Flares = t.Flares, Fought = t.Input.Designated == by.Id + 1, Off = SimMath.Angle(t.Forward, by.Position - t.Position) * SimMath.Rad2Deg };
                        if (!m.Alive || !m.Homing(t.Id)) continue;
                        q.G += t.LoadFactor; q.N++; q.FlaresEnd = t.Flares;
                    }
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
                        var x = w.Get(e.TargetId); if (x == null) continue; int s = Side(x); if (first < 0) first = s;
                        if (e.ActorId >= 0 && !e.Text.EndsWith("guns") && fired.Values.Where(q => q.At == x.Id && q.By == e.ActorId).OrderBy(q => w.Missiles.Any(m => m.Id == q.Id && m.Alive) ? 1 : 0).ThenByDescending(q => q.Id).FirstOrDefault() is { } hit) hit.Hit = true;
                        var l = log[x.Id]; var r = new Row { By = e.ActorId < 0 ? x.DeathCause == World.SamKill ? "SAM" : e.Text.Contains("collided with") ? "mid-air" : "ground" : e.Text.EndsWith("guns") ? "gun" : "missile", First = mine[0].Count + mine[1].Count == 0, Alone = !w.Aircraft.Any(q => q.Team == x.Team && q != x && q.Alive) };
                        for (int k = l.Count - 1; k >= 0 && l[k].S[0] > 0f; k--) r.Behind += 0.2f; // how long the enemy had been behind, without a break
                        var z = l.LastOrDefault(q => q.T <= w.Time - 5f).S; if (z != null) { r.Speed = z[1]; r.Mate = z[2]; r.MateOn = z[3]; r.Known = z[4]; r.Two = z[5]; r.Alt = z[6]; r.KillerSpeed = z[7]; r.Near = z[8]; mine[s].Add(r); }
                    }
                    w.Events.Clear();
                }
                lock (rows) { n++; ends.Add(w.Time); shots.AddRange(fired.Values); if (w.Winner == rate) won++; for (int s = 0; s < 2; s++) { rows[s].AddRange(mine[s]); for (int k = 0; k < 4; k++) secs[s, k] += s4[s, k]; } if (first >= 0) { after[first, 1]++; if (w.Winner >= 0 && (w.Winner == rate ? 0 : 1) == first) after[first, 0]++; } }
            });
            Console.WriteLine($"rate pair {a.Name} v radius pair {b.Name}: {100.0 * won / n:0} of {n}; first loss rate {after[0, 1]} (won anyway {after[0, 0]}), radius {after[1, 1]} (won anyway {after[1, 0]})");
            ends.Sort(); Console.WriteLine($"median length {ends[ends.Count / 2]:0} s; lost a match: rate {(double)rows[0].Count / n:0.00}, radius {(double)rows[1].Count / n:0.00}");
            foreach (var g in shots.GroupBy(q => (q.Side, q.Hit)).OrderBy(g => g.Key.ToString()))
            {
                float M(Func<Shot, float> f) { var v = g.Select(f).OrderBy(v => v).ToArray(); return v[v.Length / 2]; }
                Console.WriteLine($"  missiles at {(g.Key.Side == 0 ? "rate" : "radius")} that {(g.Key.Hit ? "hit" : "missed")} {g.Count()}: fired from {M(q => q.D):0} m, {M(q => q.Off):0} deg off its nose, lock {M(q => q.Lock):0}, its heat {M(q => q.Heat):0.0}, its flares {M(q => q.Flares):0} then {M(q => q.FlaresEnd):0}, its g on the way {M(q => q.G / Math.Max(q.N, 1f)):0.0}, in the air {M(q => q.N * SimConfig.Dt):0.0} s, by the one it fought {100.0 * g.Count(q => q.Fought) / g.Count():0}%"
                    + (g.Key.Hit ? $"; within 1.2 s {g.Count(q => q.N * SimConfig.Dt < 1.2f)}, later out of flares {g.Count(q => q.N * SimConfig.Dt >= 1.2f && q.FlaresEnd < 3)}, later with flares {g.Count(q => q.N * SimConfig.Dt >= 1.2f && q.FlaresEnd >= 3)}" : ""));
            }
            if (Environment.GetEnvironmentVariable("SHOTS") == "1") foreach (var q in shots.Where(q => q.Side == 0 && q.Hit)) Console.WriteLine($"  at {q.T:0} s from {q.D:0} m closing {q.Close:0} m/s, {q.Off:0} deg off our nose and we {q.Nose:0} off its, lock {q.Lock:0}, heat {q.Heat:0.0}, flares {q.Flares:0} then {q.FlaresEnd:0}, {q.N * SimConfig.Dt:0.0} s, mean g {q.G / Math.Max(q.N, 1f):0.0}");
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
