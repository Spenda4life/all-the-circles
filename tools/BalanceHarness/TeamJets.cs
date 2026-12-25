using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

/// <summary>All-rate teams against all-radius teams in the game's own bot matches (MatchSetup.Create), at one bot level. Seeds whose
/// own jet draw gives such a match, half with the rate jets as team 0. teamjets N size level firstSeed outBase</summary>
static class TeamJets
{
    sealed class M { public int Seed, RateTeam, RatePlan, RadiusPlan, Winner = -1 /* 0 rate, 1 radius */, RateLeft, RadiusLeft, Turn, HeadOn; public bool TimeUp; public float Length, FirstKill = -1; public int FirstKillBy = -1;
        // how the enemy (index: 0 rate jets' loss, 1 radius jets' loss) died
        public int[] Gun = new int[2], Missile = new int[2], Ground = new int[2], Ring = new int[2], MidAir = new int[2], Friendly = new int[2]; }

    static MatchStart Start(int seed, int size, int level)
    {
        var s = new MatchStart { Seed = seed, TeamSize = size, Level = level };
        var pick = new SimRandom(seed ^ 0x5bd1e995); // as OnlineHost draws a team with no people
        for (int t = 0; t < 2; t++) s.Plan[t] = (int)(pick.NextUInt() % (uint)Plans.All.Count);
        return s;
    }

    static M Fly(int seed, int size, int level)
    {
        var s = Start(seed, size, level);
        var w = MatchSetup.Create(s, Terrain.Shared);
        int rt = w.Aircraft[0].Type == AircraftType.RateJet ? 0 : 1;
        if (w.Aircraft.Count != 2 * size) throw new Exception("size");
        foreach (var a in w.Aircraft)
        {
            if ((a.Type == AircraftType.RateJet) != (a.Team == rt)) throw new Exception("jets");
            if (!ReferenceEquals(((BotBrain)a.Pilot).Level, BotLevels.All[level])) throw new Exception("level");
        }
        var r = new M { Seed = seed, RateTeam = rt, RatePlan = s.Plan[rt], RadiusPlan = s.Plan[1 - rt] };
        var pairs = (from a in w.Aircraft where a.Team == rt from b in w.Aircraft where b.Team != rt select (a, b)).ToArray();
        var prev = Enumerable.Repeat(-1f, pairs.Length).ToArray();
        float passAt = -1, same = 0, opp = 0; int pair = -1;
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
            {
                if (e.Type != SimEventType.Kill) continue;
                var v = w.Get(e.TargetId); int side = v.Team == rt ? 0 : 1;
                if (r.FirstKill < 0) { r.FirstKill = w.Time; r.FirstKillBy = 1 - side; }
                if (e.ActorId >= 0)
                {
                    var k = w.Get(e.ActorId);
                    if (k.Team == v.Team) r.Friendly[side]++;
                    else if (e.Text.EndsWith("guns")) { r.Gun[side]++; if (SimMath.Angle(v.Forward, k.Position - v.Position) < 60f * SimMath.Deg2Rad) r.HeadOn++; }
                    else r.Missile[side]++;
                }
                else if (e.Text.Contains("collided with")) r.MidAir[side]++;
                else if (v.DeathCause == World.SamKill) r.Ring[side]++;
                else r.Ground[side]++;
            }
            w.Events.Clear();
            // The first pass of any two enemies, and the way round those two turn in the 6 s after it (as SimRun.Watch reads a 1v1).
            for (int i = 0; i < pairs.Length; i++)
            {
                if (pair >= 0 && i != pair) continue;
                var (a, b) = pairs[i];
                if (!a.Alive || !b.Alive) continue;
                var gap = b.Position - a.Position; float closing = Vector3.Dot(b.Velocity - a.Velocity, gap);
                if (pair < 0 && prev[i] < 0 && closing >= 0 && gap.Length() < 2000f) { pair = i; passAt = w.Time; }
                prev[i] = closing;
                if (pair == i && gap.Length() < 3000f && w.Time - passAt < 6f)
                {
                    float s0 = Vector3.Cross(a.Velocity, a.Acceleration).Y, s1 = Vector3.Cross(b.Velocity, b.Acceleration).Y;
                    if (Math.Abs(s0) > 200f && Math.Abs(s1) > 200f) { if (Math.Sign(s0) == Math.Sign(s1)) same += SimConfig.Dt; else opp += SimConfig.Dt; }
                }
            }
        }
        r.Turn = same + opp < 1f ? 0 : same > opp ? 1 : -1;
        r.Length = w.Time; r.TimeUp = w.Time >= w.TimeLimit - 0.01f;
        r.RateLeft = w.AliveCount(rt); r.RadiusLeft = w.AliveCount(1 - rt);
        r.Winner = w.Winner < 0 ? -1 : w.Winner == rt ? 0 : 1;
        return r;
    }

    public static int Run(string[] a)
    {
        int n = int.Parse(a[0]), size = int.Parse(a[1]), level = BotLevels.All.ToList().FindIndex(l => l.Name.Equals(a[2], StringComparison.OrdinalIgnoreCase)), first = int.Parse(a[3]);
        if (level < 0) throw new ArgumentException("level");
        var seeds = new List<int>(); var have = new int[2];
        for (int seed = first; seeds.Count < n; seed++)
        {
            var j = MatchSetup.Jets(Start(seed, size, level));
            if (j[..size].Distinct().Count() != 1 || j[size..].Distinct().Count() != 1 || j[0] == j[size]) continue;
            int t = j[0] == AircraftType.RateJet ? 0 : 1;
            if (have[t] >= n / 2 && Environment.GetEnvironmentVariable("NOCAP") == null) continue; // NOCAP: SimRun's own seeds, to check against it
            have[t]++; seeds.Add(seed);
        }
        var res = new M[n];
        var clock = System.Diagnostics.Stopwatch.StartNew(); int done = 0;
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i => { res[i] = Fly(seeds[i], size, level); int d = System.Threading.Interlocked.Increment(ref done); if (d % 500 == 0) Console.Error.WriteLine($"{size}v{size} {a[2]} {d}/{n} {clock.Elapsed.TotalSeconds:0} s"); });
        Console.WriteLine($"{size}v{size} {a[2]}: {n} in {clock.Elapsed.TotalSeconds:0} s, seeds {seeds[0]}-{seeds[^1]}");
        File.WriteAllText(a[4], JsonSerializer.Serialize(res, new JsonSerializerOptions { IncludeFields = true }));
        return 0;
    }

    /// <summary>teampicture out.svg title note file=label ...</summary>
    public static int Picture(string[] a)
    {
        var panels = new List<BalancePicture.Panel>();
        foreach (var x in a.Skip(3))
        {
            var kv = x.Split('=');
            var res = JsonSerializer.Deserialize<M[]>(File.ReadAllText(kv[0]), new JsonSerializerOptions { IncludeFields = true });
            var d = res.Where(r => r.Winner >= 0).ToArray(); var two = d.Where(r => r.Turn > 0).ToArray(); var one = d.Where(r => r.Turn < 0).ToArray();
            float S(M[] m) => m.Length == 0 ? .5f : (float)m.Count(r => r.Winner == 0) / m.Length;
            panels.Add(new BalancePicture.Panel(kv[1], $"{res.Length:N0} matches, {100.0 * (res.Length - d.Length) / res.Length:0.0}% draws", new[]
            {
                new BalancePicture.Bar("All matches", "", S(d), .5f),
                new BalancePicture.Bar("Two-circle first pass", $"{two.Length:N0} matches", S(two), .7f),
                new BalancePicture.Bar("One-circle first pass", $"{one.Length:N0} matches", S(one), .3f),
            }, (two.Length, one.Length, d.Length - two.Length - one.Length)));
        }
        File.WriteAllText(a[0], BalancePicture.Svg(a[1], a[2], "rate jets", "radius jets", panels));
        Console.WriteLine(BalancePicture.Png(a[0]));
        return 0;
    }
}
