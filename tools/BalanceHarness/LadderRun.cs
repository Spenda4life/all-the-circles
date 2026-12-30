using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Harness;

/// <summary>
/// Any two pilots against each other: a bot level, a level with numbers changed (Hard:PlanEvery=0.5,Level.Wobble=2), the Medium of
/// before the bot campaign (Old), or a stand-in for a person (Chase, Rookie; Chase.cs). Every fight is flown twice with the pilots
/// swapping seats; the start, the plans and the dice go with the seat.
/// </summary>
static class LadderRun
{
    sealed class Entrant
    {
        public string Name;
        public BotLevel Level;
        public Func<Chase> Person;
        public IPilot Make(int seed, Role role) => Person != null ? Person().Seeded(seed) : new BotBrain(seed) { Level = Level, Role = role };

        public static Entrant Parse(string text)
        {
            int at = text.IndexOf(':');
            string name = at < 0 ? text : text[..at];
            if (name is "Chase" or "Rookie")
            {
                string set = at < 0 ? "" : text[(at + 1)..];
                Chase Make() => (name == "Chase" ? Chase.Player() : Chase.NewPlayer()).With(set);
                Make();
                return new Entrant { Name = text, Person = Make };
            }
            var level = name switch
            {
                "Old" => new BotLevel { Name = "Old" }, // Medium up to 0.8.1
                "Gen1" => new BotLevel { Name = "Gen1", Skill = 1f, GunCone = 3f, AimAhead = 0.6f, PressOn = 15f, DefendsEarly = true }, // Hard up to 0.8.1
                _ => BotLevels.All.First(l => l.Name == name),
            };
            if (at >= 0) { level = level.Copy(); level.Numbers = (level.Numbers + "," + text[(at + 1)..]).Trim(','); }
            BotNumbers.For(level); // a wrong name fails here
            return new Entrant { Name = text, Level = level };
        }
    }

    sealed class Fight
    {
        public int Winner; public float Time;
        public int[] Guns = new int[2], Missiles = new int[2], Ground = new int[2], Sams = new int[2], MidAirs = new int[2];
    }

    static Fight Fly(int seed, int size, Entrant t0, Entrant t1, int j0, int j1, Terrain terrain)
    {
        World w;
        if (size == 1)
        {
            var spot = StartSpots.Of(seed);
            w = World.CreateMatch(new[] { (AircraftType)j0 }, new[] { (AircraftType)j1 }, seed, terrain.At(spot), spot.Heading);
        }
        else w = MatchSetup.Create(new MatchStart { Seed = seed, TeamSize = size }, terrain);
        var pick = new SimRandom(seed ^ 0x5bd1e995);
        int[] plan = { (int)(pick.NextUInt() % (uint)Plans.All.Count), (int)(pick.NextUInt() % (uint)Plans.All.Count) }, n = { 0, 0 };
        foreach (var a in w.Aircraft)
        {
            a.Pilot = (a.Team == 0 ? t0 : t1).Make((int)(pick.NextUInt() >> 1), Plans.All[plan[a.Team]].RoleFor(n[a.Team]++, size));
            a.Rounds = -1;
        }
        var r = new Fight();
        while (w.State == MatchState.Running && w.Time < 1800f)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
            {
                if (e.Type != SimEventType.Kill) continue;
                var down = w.Get(e.TargetId);
                if (e.ActorId >= 0) (e.Text.EndsWith("guns") ? r.Guns : r.Missiles)[w.Get(e.ActorId).Team]++;
                else if (e.Text.Contains("collided with")) r.MidAirs[down.Team]++;
                else if (down.DeathCause == World.SamKill) r.Sams[down.Team]++;
                else r.Ground[down.Team]++;
            }
            w.Events.Clear();
        }
        r.Winner = w.Winner; r.Time = w.Time;
        return r;
    }

    static string Share(IEnumerable<double> values)
    {
        var v = values.ToArray();
        double m = v.Average(), s = v.Length > 1 ? Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Length - 1) / v.Length) : 0.5;
        return $"{100 * m:0.0} ±{196 * s:0.0}";
    }

    public static int Run(List<string> args, Terrain terrain)
    {
        string Opt(string name, string or) { int i = args.IndexOf("--" + name); if (i < 0) return or; var v = args[i + 1]; args.RemoveRange(i, 2); return v; }
        int[] sizes = Opt("size", "1").Split(',').Select(int.Parse).ToArray();
        int seeds = int.Parse(Opt("seeds", "100")), from = int.Parse(Opt("from", "1000")), threads = int.Parse(Opt("threads", $"{Environment.ProcessorCount}"));
        string csv = Opt("csv", null);
        if (args.Count == 0 || args.Count % 2 != 0) { Console.Error.WriteLine("usage: ladder A B [C D ...] [--size 1,2,4] [--seeds 100] [--from 1000] [--threads 3] [--csv FILE]"); return 2; }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (int size in sizes)
        {
            // Four fights a seed in 1v1: the first pilot in the rate jet, then the radius jet, against each jet; every one from both seats.
            (string Name, int Mine, int Theirs)[] cells = size == 1 ? new[] { ("RR", 0, 0), ("XX", 1, 1), ("RX", 0, 1), ("XR", 1, 0) } : new[] { ("", -1, -1) };
            for (int p = 0; p < args.Count; p += 2)
            {
                Entrant a = Entrant.Parse(args[p]), b = Entrant.Parse(args[p + 1]);
                var all = new Fight[seeds * cells.Length * 2];
                Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
                {
                    var (_, mine, theirs) = cells[i / 2 % cells.Length];
                    int seed = from + i / 2 / cells.Length;
                    all[i] = i % 2 == 0 ? Fly(seed, size, a, b, mine, theirs, terrain) : Fly(seed, size, b, a, theirs, mine, terrain);
                });
                double Score(int i) => all[i].Winner < 0 ? 0.5 : all[i].Winner == i % 2 ? 1 : 0;
                double Pair(int i) => (Score(2 * i) + Score(2 * i + 1)) / 2;
                // The error is over the seeds: the fights of one seed share their start and plans.
                string total = Share(Enumerable.Range(0, seeds).Select(s => Enumerable.Range(0, cells.Length).Average(c => Pair(s * cells.Length + c))));
                string each = size > 1 ? "" : string.Join("  ", cells.Select((c, k) => $"{c.Name} {Share(Enumerable.Range(0, seeds).Select(s => Pair(s * cells.Length + k)))}"));
                string Both(Func<Fight, int[]> of) => $"{all.Select((f, i) => of(f)[i % 2]).Sum()}:{all.Select((f, i) => of(f)[1 - i % 2]).Sum()}";
                string line = $"{a.Name} v {b.Name} | {size}v{size} | {all.Length} fights from {from} | wins {total} | {each} | draws {all.Count(f => f.Winner < 0)} | guns {Both(f => f.Guns)} missiles {Both(f => f.Missiles)} ground {Both(f => f.Ground)} sam {Both(f => f.Sams)} mid-air {Both(f => f.MidAirs)} | median {all.Select(f => f.Time).OrderBy(t => t).ElementAt(all.Length / 2):0} s";
                Console.WriteLine(line);
                if (csv != null) File.AppendAllText(csv, line + "\n");
            }
        }
        Console.Error.WriteLine($"{clock.Elapsed.TotalSeconds:0} s on {threads} threads");
        return 0;
    }
}
