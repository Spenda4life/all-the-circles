using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Harness;

/// <summary>
/// Bot levels (<see cref="BotLevel"/>) against each other in the game's own matches (<see cref="MatchSetup.Create"/>), each
/// team of one level. Every seed is flown twice with the levels swapping sides, so jets, plans and start spots cancel out.
/// </summary>
static class LevelsRun
{
    sealed class Result { public int Winner; public float Time; public int Midairs; public int[] Guns = new int[2], Missiles = new int[2], Crashes = new int[2]; }

    static Result Fly(int seed, int size, BotLevel[] levels, Terrain terrain, bool[] super)
    {
        var pick = new SimRandom(seed ^ 0x5bd1e995);
        var s = new MatchStart { Seed = seed, TeamSize = size };
        for (int t = 0; t < 2; t++) s.Plan[t] = (int)(pick.NextUInt() % (uint)Plans.All.Count);
        var w = MatchSetup.Create(s, terrain);
        foreach (var a in w.Aircraft) if (a.Pilot is BotBrain b) { b.Level = levels[a.Team]; b.Superhuman = super[a.Team]; }
        var r = new Result();
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
            {
                if (e.Type != SimEventType.Kill) continue;
                if (e.ActorId >= 0) (e.Text.EndsWith("guns") ? r.Guns : r.Missiles)[w.Get(e.ActorId).Team]++;
                else if (e.Text.Contains("collided with")) r.Midairs++;
                else if (w.Get(e.TargetId).DeathCause != World.SamKill) r.Crashes[w.Get(e.TargetId).Team]++;
            }
            w.Events.Clear();
        }
        r.Winner = w.Winner; r.Time = w.Time;
        return r;
    }

    public static void Run(int matches, int[] sizes, Terrain terrain, Report report)
    {
        // The last three: what the limits of a person's hands and eyes cost each level (BotBrain.Superhuman: the second has none), and each against itself.
        var pairs = new (BotLevel, BotLevel, bool)[]
        {
            (BotLevels.Hard, BotLevels.Medium, false), (BotLevels.Medium, BotLevels.Easy, false), (BotLevels.Hard, BotLevels.Easy, false),
            (BotLevels.Hard, BotLevels.Hard, true), (BotLevels.Medium, BotLevels.Medium, true), (BotLevels.Easy, BotLevels.Easy, true),
            (BotLevels.Hard, BotLevels.Hard, false), (BotLevels.Medium, BotLevels.Medium, false), (BotLevels.Easy, BotLevels.Easy, false),
        };
        var only = Environment.GetEnvironmentVariable("PAIRS")?.Split(',').Select(int.Parse).ToArray();
        if (only != null) pairs = only.Select(k => pairs[k]).ToArray();
        Console.WriteLine($"BOT LEVELS ({matches} matches a pairing and size, half with the sides swapped)\n");
        Console.WriteLine("size  levels                      wins      draws  median | kills by gun  by missile  hit the ground  mid-airs");
        foreach (int size in sizes)
            foreach (var (a, b, free) in pairs)
            {
                var all = new Result[matches];
                Parallel.For(0, matches, i => all[i] = Fly((i / 2 + 1) * 7919, size, i % 2 == 0 ? new[] { a, b } : new[] { b, a }, terrain, new[] { free && i % 2 == 1, free && i % 2 == 0 }));
                int For(int side, Func<Result, int[]> of) => all.Select((r, i) => of(r)[i % 2 == 0 ? side : 1 - side]).Sum();
                int wins = all.Where((r, i) => r.Winner == i % 2).Count(), draws = all.Count(r => r.Winner < 0), decided = Math.Max(1, matches - draws);
                double share = 100.0 * wins / decided, error = 196 * Math.Sqrt(share / 100 * (1 - share / 100) / decided);
                double median = all.Select(r => (double)r.Time).OrderBy(t => t).ElementAt(matches / 2);
                var m = new Dictionary<string, double> { ["winShare"] = share, ["draws"] = draws, ["medianSeconds"] = median, ["midairs"] = all.Sum(r => r.Midairs) / 2 };
                foreach (var (name, of) in new (string, Func<Result, int[]>)[] { ("gunKills", r => r.Guns), ("missileKills", r => r.Missiles), ("crashes", r => r.Crashes) })
                { m[name] = For(0, of); m[name + "Other"] = For(1, of); }
                report.Add("Bot levels", $"{size}v{size} {a.Name} v {b.Name}{(free ? " without limits" : "")}", $"1-{matches / 2}", m);
                Console.WriteLine($"{size}v{size}   {a.Name + " v " + b.Name + (free ? " no limits" : ""),-26}  {share,3:0}% ±{error:0}  {draws,6}  {median,4:0} s | {m["gunKills"],5} : {m["gunKillsOther"],-5} {m["missileKills"],5} : {m["missileKillsOther"],-5} {m["crashes"],5} : {m["crashesOther"],-5} {m["midairs"],5}");
            }
    }
}
