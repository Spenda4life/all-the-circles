using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Harness;

/// <summary>Why the rate pair wins 2v2: how each fight is won, on the balance benchmark's seeds. `why SIZE FIGHTS`; probes by environment: RATE_NUMBERS, RADIUS_NUMBERS, OLD_FLARES, LOW_WAY.</summary>
static class Why
{
    sealed class Death { public int By, On; public bool Gun, First, Other, Behind; public float Kt, KKt, E, KE, T, Mate; public int Near; }
    sealed class M { public int Winner = -1, Decider = -1; public float Pass = -1; public List<Death> D = new(); public float[] Speed = new float[2], Two = new float[2], Time = new float[2], Behind = new float[2], High = new float[2]; public string End = ""; }
    static int J(Aircraft a) => a.Type == AircraftType.RateJet ? 0 : 1;
    public static void Run(int size, int n)
    {
        if (Environment.GetEnvironmentVariable("OLD_FLARES") == "1") { var k = WeaponDefs.Lock; k.FlareChunk = 1.2f; k.FlareBurst = 1.10f; k.FlareStraight = 0.3f; }
        BotLevels.Default = 2; if (BotLevels.All[2].Name != "Hard") throw new Exception("level");
        var seeds = new List<int>();
        for (int s = 300001; seeds.Count < n; s++) { var t = MatchSetup.Jets(SimRun.GameStart(s, size)); int a = t.Take(size).Count(x => x == AircraftType.RateJet), b = t.Skip(size).Count(x => x == AircraftType.RateJet); if (a + b == size && a % size == 0) seeds.Add(s); }
        var r = new M[n];
        Parallel.For(0, n, k => r[k] = Fly(MatchSetup.Create(SimRun.GameStart(seeds[k], size), Terrain.Shared)));
        string P(IEnumerable<bool> x) { var v = x.ToArray(); return $"{(v.Length == 0 ? 0 : 100f * v.Count(y => y) / v.Length):0}% of {v.Length}"; }
        float Med(IEnumerable<float> x) { var v = x.OrderBy(y => y).ToArray(); return v.Length == 0 ? float.NaN : v[v.Length / 2]; }
        var won = r.Where(x => x.Winner >= 0).ToArray();
        Console.WriteLine($"{size}v{size}: rate wins {P(won.Select(x => x.Winner == 0))}; no winner {r.Length - won.Length}");
        Console.WriteLine($"  first loss is a radius jet: {P(r.Where(x => x.D.Count > 0).Select(x => x.D[0].On == 1))}; of those to an enemy jet: {P(r.Where(x => x.D.Count > 0 && x.D[0].By >= 0).Select(x => x.D[0].On == 1))}");
        Console.WriteLine($"  side that kills first wins: rate {P(won.Where(x => x.D.Count > 0 && x.D[0].On == 1).Select(x => x.Winner == 0))}, radius {P(won.Where(x => x.D.Count > 0 && x.D[0].On == 0).Select(x => x.Winner == 1))}");
        foreach (int j in new[] { 0, 1 })
        {
            string nm = j == 0 ? "rate" : "radius"; var d = r.SelectMany(x => x.D).Where(x => x.On == j).ToArray(); var k = d.Where(x => x.By == 1 - j).ToArray();
            Console.WriteLine($"  {nm} deaths {d.Length}: by enemy gun {k.Count(x => x.Gun)}, missile {k.Count(x => !x.Gun)}, other (SAM, ground, mid-air) {d.Length - k.Length}; median {Med(k.Select(x => x.T)):0} s after the pass");
            foreach (bool first in new[] { true, false }) { var q = k.Where(x => x.First == first).ToArray(); if (q.Length > 5) Console.WriteLine($"    {(first ? "first" : "later")} kill of a {nm}: gun {P(q.Select(x => x.Gun))}, from behind {P(q.Select(x => x.Behind))}, killer not the enemy it was fighting {P(q.Select(x => x.Other))}, both enemies within 1.5 NM {P(q.Select(x => x.Near > 1))}; victim {Med(q.Select(x => x.Kt)):0} kt v killer {Med(q.Select(x => x.KKt)):0} kt; energy {Med(q.Select(x => x.E)):0} v {Med(q.Select(x => x.KE)):0} m; its mate {Med(q.Where(x => x.Mate > 0).Select(x => x.Mate)):0} m away"); }
            float time = r.Sum(x => x.Time[j]);
            Console.WriteLine($"    flying, both sides whole, after the pass: mean {r.Sum(x => x.Speed[j]) / time:0} kt, {r.Sum(x => x.High[j]) / time:0} m; two enemies within 1.5 NM and its mate not {100 * r.Sum(x => x.Two[j]) / time:0}%; an enemy behind within 1 km, nose on {100 * r.Sum(x => x.Behind[j]) / time:0}%");
        }
        Console.WriteLine("  first kill by an enemy jet, by s after the pass: " + string.Join(", ", new[] { (0, 30), (30, 60), (60, 120), (120, 240), (240, 480), (480, 9999) }.Select(t => $"{t.Item1}-{t.Item2}: {P(r.Where(x => x.D.Count > 0 && x.D[0].By >= 0 && x.D[0].T >= t.Item1 && x.D[0].T < t.Item2).Select(x => x.D[0].On == 1))}")));
        Console.WriteLine("  fights ending by: " + string.Join(", ", r.GroupBy(x => x.End).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")) + $"; won by rate when an enemy jet made the last kill {P(won.Where(x => x.End != "other").Select(x => x.Winner == 0))}, else {P(won.Where(x => x.End == "other").Select(x => x.Winner == 0))}");
    }
    static M Fly(World w)
    {
        var jets = w.Aircraft.ToArray(); var m = new M(); var close = new Dictionary<(int, int), bool>(); int tick = 0; var on = new int[jets.Length];
        while (w.State == MatchState.Running)
        {
            for (int i = 0; i < jets.Length; i++) if (jets[i].Input.Designated > 0) on[i] = jets[i].Input.Designated - 1;
            w.Tick(SimConfig.Dt); tick++;
            foreach (var e in w.Events)
            {
                if (e.Type != SimEventType.Kill) continue;
                var v = w.Get(e.TargetId); var by = e.ActorId >= 0 ? w.Get(e.ActorId) : null; if (by != null && by.Team == v.Team) by = null;
                var mate = jets.FirstOrDefault(a => a != v && a.Team == v.Team && a.Alive);
                var d = new Death { On = J(v), By = by == null ? -1 : J(by), First = m.D.Count == 0, T = m.Pass < 0 ? 0 : w.Time - m.Pass, Kt = v.Speed * 1.944f, E = v.EnergyHeight, Gun = e.Text.EndsWith("guns"), Mate = mate == null ? 0 : (mate.Position - v.Position).Length(), Near = jets.Count(a => a.Team != v.Team && a.Alive && (a.Position - v.Position).Length() < 2778) };
                if (by != null) { d.KKt = by.Speed * 1.944f; d.KE = by.EnergyHeight; d.Other = on[Array.IndexOf(jets, v)] != by.Id; d.Behind = SimMath.Angle(v.Forward, by.Position - v.Position) > 2f; }
                m.D.Add(d); m.End = by == null ? "other" : d.Gun ? "gun" : "missile";
            }
            w.Events.Clear();
            if (m.Pass < 0) foreach (var a in jets) foreach (var b in jets) if (a.Team == 0 && b.Team == 1 && a.Alive && b.Alive) { var g = b.Position - a.Position; bool now = Vector3.Dot(b.Velocity - a.Velocity, g) < 0; if (close.TryGetValue((a.Id, b.Id), out var c) && c && !now && g.Length() < 2000) m.Pass = w.Time; close[(a.Id, b.Id)] = now; }
            if (m.Pass < 0 || tick % 15 != 0 || jets.Any(a => !a.Alive)) continue;
            foreach (var a in jets)
            {
                int j = J(a); m.Time[j]++; m.Speed[j] += a.Speed * 1.944f; m.High[j] += a.Position.Y;
                var near = jets.Where(b => b.Team != a.Team && (b.Position - a.Position).Length() < 2778).ToArray();
                if (near.Length > 1 && !jets.Any(b => b != a && b.Team == a.Team && (b.Position - a.Position).Length() < 2778)) m.Two[j]++;
                if (near.Any(b => (b.Position - a.Position).Length() < 1000 && SimMath.Angle(a.Forward, b.Position - a.Position) > 2f && SimMath.Angle(b.Forward, a.Position - b.Position) < .7f)) m.Behind[j]++;
            }
        }
        if (w.Winner >= 0) m.Winner = J(jets.First(a => a.Team == w.Winner));
        return m;
    }
}
