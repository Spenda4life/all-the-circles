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
    sealed class Result { public int Winner, Rate; public float Time; public int[] Guns = new int[2], Missiles = new int[2], Crashes = new int[2]; }

    static BotLevel Parse(string t) // TEMP
    {
        var baseName = t.Split(',')[0]; var b = BotLevels.All.FirstOrDefault(x => x.Name == baseName) ?? BotLevels.Medium;
        var l = new BotLevel(); foreach (var f in typeof(BotLevel).GetFields()) f.SetValue(l, f.GetValue(b)); l.Name = t;
        foreach (var kv in t.Split(',')) { var q = kv.Split('='); if (q.Length < 2) continue; var f = typeof(BotLevel).GetField(q[0]); float v = float.Parse(q[1]); f.SetValue(l, f.FieldType == typeof(bool) ? v > 0 : (object)v); }
        return l;
    }

    static Result Fly(int seed, int size, BotLevel[] levels, Terrain terrain)
    {
        var pick = new SimRandom(seed ^ 0x5bd1e995);
        var s = new MatchStart { Seed = seed, TeamSize = size };
        for (int t = 0; t < 2; t++) s.Plan[t] = (int)(pick.NextUInt() % (uint)Plans.All.Count);
        var w = MatchSetup.Create(s, terrain);
        foreach (var a in w.Aircraft) if (a.Pilot is BotBrain b) b.Level = levels[a.Team];
        var r = new Result();
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
            {
                if (e.Type != SimEventType.Kill) continue;
                if (e.ActorId >= 0) (e.Text.EndsWith("guns") ? r.Guns : r.Missiles)[w.Get(e.ActorId).Team]++;
                else if (!e.Text.Contains("collided with") && w.Get(e.TargetId).DeathCause != World.SamKill) r.Crashes[w.Get(e.TargetId).Team]++;
            }
            w.Events.Clear();
        }
        r.Winner = w.Winner; r.Time = w.Time;
        r.Rate = size > 1 || w.Winner < 0 || w.Aircraft[0].Def.Type == w.Aircraft[1].Def.Type ? -1 : w.Aircraft[w.Winner].Def.Type == AircraftType.RateJet ? 1 : 0; // TEMP
        return r;
    }

    public static void Run(int matches, int[] sizes, Terrain terrain, Report report)
    {
        var pairs = new List<(BotLevel, BotLevel)> { (BotLevels.Hard, BotLevels.Medium), (BotLevels.Medium, BotLevels.Easy), (BotLevels.Hard, BotLevels.Easy) };
        string ov = Environment.GetEnvironmentVariable("LV");
        if (ov != null) pairs = ov.Split(';').Select(p => { var q = p.Split('|'); return (Parse(q[0]), Parse(q[1])); }).ToList();
        Console.WriteLine($"BOT LEVELS ({matches} matches a pairing and size, half with the sides swapped)\n");
        Console.WriteLine("size  levels                 wins      draws  median | kills by gun  by missile  hit the ground");
        foreach (int size in sizes)
            foreach (var (a, b) in pairs)
            {
                var all = new Result[matches];
                Parallel.For(0, matches, i => all[i] = Fly((i / 2 + 1 + int.Parse(Environment.GetEnvironmentVariable("S0") ?? "0")) * 7919, size, i % 2 == 0 ? new[] { a, b } : new[] { b, a }, terrain));
                int For(int side, Func<Result, int[]> of) => all.Select((r, i) => of(r)[i % 2 == 0 ? side : 1 - side]).Sum();
                int wins = all.Where((r, i) => r.Winner == i % 2).Count(), draws = all.Count(r => r.Winner < 0), decided = Math.Max(1, matches - draws);
                double share = 100.0 * wins / decided, error = 196 * Math.Sqrt(share / 100 * (1 - share / 100) / decided);
                double median = all.Select(r => (double)r.Time).OrderBy(t => t).ElementAt(matches / 2);
                var m = new Dictionary<string, double> { ["winShare"] = share, ["draws"] = draws, ["medianSeconds"] = median };
                foreach (var (name, of) in new (string, Func<Result, int[]>)[] { ("gunKills", r => r.Guns), ("missileKills", r => r.Missiles), ("crashes", r => r.Crashes) })
                { m[name] = For(0, of); m[name + "Other"] = For(1, of); }
                report.Add("Bot levels", $"{size}v{size} {a.Name} v {b.Name}", $"1-{matches / 2}", m);
                Console.WriteLine($"{size}v{size}   {a.Name + " v " + b.Name,-18}  {share,3:0}% ±{error:0}  {draws,6}  {median,4:0} s | {m["gunKills"],5} : {m["gunKillsOther"],-5} {m["missileKills"],5} : {m["missileKillsOther"],-5} {m["crashes"],5} : {m["crashesOther"]}   rate {100.0*all.Count(r=>r.Rate==1)/Math.Max(1,all.Count(r=>r.Rate>=0)):0}%");
            }
    }
}
