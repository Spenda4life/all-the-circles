using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Harness;

/// <summary>Attack and defend bot matches, built as the game builds them (<see cref="MatchSetup.Create"/>).</summary>
static class AirfieldRun
{
    sealed class Result
    {
        public float Time, FieldLeft;
        public bool FieldDown, DefendersDown, AttackersDown, TimeUp;
        public int Missiles, GunHits, Crashes, MidAirs, Shots;
        public readonly List<string> Lines = new List<string>();
        public bool AttackersWon => FieldDown || DefendersDown;
    }

    /// <summary>A match: its two rounds, and whether the team that attacked first won it (0), the other (1), or neither (2).</summary>
    static (Result[] Rounds, int Won) FlyMatch(int seed, int size, int level, Terrain terrain)
    {
        var start = new MatchStart { Seed = seed, TeamSize = size, Airfield = true, Level = level };
        var one = Fly(start, terrain, out var w);
        int attackedFirst = 1 - w.DefendingTeam;
        var two = Fly(start.NextRound(w), terrain, out w);
        return (new[] { one, two }, w.FinalWinner < 0 ? 2 : w.FinalWinner == attackedFirst ? 0 : 1);
    }

    static Result Fly(MatchStart start, Terrain terrain, out World w)
    {
        int seed = start.Seed, size = start.TeamSize;
        w = MatchSetup.Create(start, terrain);
        var r = new Result();
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
                switch (e.Type)
                {
                    case SimEventType.MissileLaunched when World.IsGround(e.TargetId): r.Shots++; break;
                    case SimEventType.MissileHit when World.IsGround(e.TargetId): r.Missiles++; break;
                    case SimEventType.GunHit when World.IsGround(e.TargetId): r.GunHits++; break;
                    case SimEventType.Kill when e.ActorId < 0:
                        if (e.Text.Contains("collided with")) r.MidAirs++;
                        else { r.Crashes++; r.Lines.Add($"  crash seed={seed} round {start.Round + 1} {size}v{size} t={e.Time:0} {e.Text}, a jet of the {(w.Get(e.TargetId).Team == w.DefendingTeam ? "defenders" : "attackers")}"); }
                        break;
                }
            w.Events.Clear();
        }
        r.Time = w.Time;
        r.FieldLeft = w.Airfield.Share;
        // In the order the rules are asked (World.CheckAirfield).
        int attackers = 1 - w.DefendingTeam;
        if (!w.Airfield.Alive) r.FieldDown = true;
        else if (w.AliveCount(attackers) == 0) r.AttackersDown = true;
        else if (w.Winner == attackers) r.DefendersDown = true;
        else r.TimeUp = true;
        return r;
    }

    public static void Run(int matches, string[] args, Terrain terrain, Report report)
    {
        int level = BotLevels.All.Count - 1; // Hard: balance is judged on it (owner)
        int[] sizes = { 1, 2, 4 };
        foreach (var a in args)
        {
            int named = BotLevels.All.ToList().FindIndex(l => l.Name.Equals(a, StringComparison.OrdinalIgnoreCase));
            if (named >= 0) level = named; else sizes = a.Split(',').Select(int.Parse).ToArray();
        }
        string bots = BotLevels.All[level].Name;
        Console.WriteLine($"ATTACK AND DEFEND ({matches} bot matches of two rounds a size, {bots} bots, seeds 1 to {matches})\n");
        Console.WriteLine("size  attackers win | field down  defenders down  attackers down  carrier there | field left  missile hits/shots  gun hits | mean  mid-air  crash (of jets) | round 2 attackers win | match: first attackers  first defenders  draw");
        foreach (int n in sizes)
        {
            // The rounds' own numbers are the first rounds': a second one can stop when the time to beat runs out.
            var both = new (Result[] Rounds, int Won)[matches];
            Parallel.For(0, matches, i => both[i] = FlyMatch((i + 1) * 7919, n, level, terrain));
            var all = both.Select(b => b.Rounds[0]).ToArray();
            double Share(Func<Result, bool> f) => 100.0 * all.Count(f) / matches;
            double Won(int who) => 100.0 * both.Count(b => b.Won == who) / matches;
            var m = new Dictionary<string, double>
            {
                ["attackerWinPercent"] = Share(r => r.AttackersWon),
                ["fieldDestroyedPercent"] = Share(r => r.FieldDown),
                ["defendersDownPercent"] = Share(r => r.DefendersDown),
                ["attackersDownPercent"] = Share(r => r.AttackersDown),
                ["timeUpPercent"] = Share(r => r.TimeUp),
                ["fieldLeftPercent"] = 100.0 * all.Average(r => r.FieldLeft),
                ["missileHitsOnField"] = all.Average(r => r.Missiles),
                ["missileShotsAtField"] = all.Average(r => r.Shots),
                ["gunHitsOnField"] = all.Average(r => r.GunHits),
                ["meanSeconds"] = all.Average(r => r.Time),
                ["midAirs"] = all.Sum(r => r.MidAirs),
                ["crashes"] = all.Sum(r => r.Crashes),
                ["crashPercentOfJets"] = 100.0 * all.Sum(r => r.Crashes) / (2 * n * matches),
                ["secondRoundAttackerWinPercent"] = 100.0 * both.Count(b => b.Rounds[1].AttackersWon) / matches,
                ["matchToFirstAttackersPercent"] = Won(0),
                ["matchToFirstDefendersPercent"] = Won(1),
                ["matchDrawnPercent"] = Won(2),
            };
            report.Add("Attack and defend", $"{n}v{n} {bots}", $"1-{matches}", m);
            Console.WriteLine($"{n}v{n}  {m["attackerWinPercent"],12:0}% | {m["fieldDestroyedPercent"],9:0}%  {m["defendersDownPercent"],13:0}%  {m["attackersDownPercent"],13:0}%  {m["timeUpPercent"],6:0}% | {m["fieldLeftPercent"],9:0}%  {m["missileHitsOnField"],12:0.0}/{m["missileShotsAtField"],4:0.0}  {m["gunHitsOnField"],9:0} | {m["meanSeconds"],3:0}s  {m["midAirs"],7}  {m["crashes"],5} ({m["crashPercentOfJets"]:0.0}%) | {m["secondRoundAttackerWinPercent"],3:0}% | {m["matchToFirstAttackersPercent"]:0}% {m["matchToFirstDefendersPercent"]:0}% {m["matchDrawnPercent"]:0}%");
            if (Environment.GetEnvironmentVariable("CRASHES") != null) foreach (var line in all.SelectMany(r => r.Lines)) Console.WriteLine(line);
        }
    }
}
