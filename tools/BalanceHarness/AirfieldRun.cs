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
        public int Missiles, GunHits, Crashes, Ring, MidAirs, Shots;
        public readonly List<string> Lines = new List<string>();
        public bool AttackersWon => FieldDown || DefendersDown;
    }

    static Result Fly(int seed, int size, int level, Terrain terrain)
    {
        var w = MatchSetup.Create(new MatchStart { Seed = seed, TeamSize = size, Airfield = true, Level = level }, terrain);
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
                        else if (w.Get(e.TargetId).DeathCause == World.SamKill) r.Ring++;
                        else { r.Crashes++; r.Lines.Add($"  crash seed={seed} {size}v{size} t={e.Time:0} {e.Text}, a jet of the {(w.Get(e.TargetId).Team == w.DefendingTeam ? "defenders" : "attackers")}"); }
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
        Console.WriteLine($"ATTACK AND DEFEND ({matches} bot matches a size, {bots} bots, seeds 1 to {matches})\n");
        Console.WriteLine("size  attackers win | field down  defenders down  attackers down  time up | field left  missile hits/shots  gun hits | mean  mid-air  ring  crash (of jets)");
        foreach (int n in sizes)
        {
            var all = new Result[matches];
            Parallel.For(0, matches, i => all[i] = Fly((i + 1) * 7919, n, level, terrain));
            double Share(Func<Result, bool> f) => 100.0 * all.Count(f) / matches;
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
                ["ringKills"] = all.Sum(r => r.Ring),
                ["crashes"] = all.Sum(r => r.Crashes),
                ["crashPercentOfJets"] = 100.0 * all.Sum(r => r.Crashes) / (2 * n * matches),
            };
            report.Add("Attack and defend", $"{n}v{n} {bots}", $"1-{matches}", m);
            Console.WriteLine($"{n}v{n}  {m["attackerWinPercent"],12:0}% | {m["fieldDestroyedPercent"],9:0}%  {m["defendersDownPercent"],13:0}%  {m["attackersDownPercent"],13:0}%  {m["timeUpPercent"],6:0}% | {m["fieldLeftPercent"],9:0}%  {m["missileHitsOnField"],12:0.0}/{m["missileShotsAtField"],4:0.0}  {m["gunHitsOnField"],9:0} | {m["meanSeconds"],3:0}s  {m["midAirs"],7}  {m["ringKills"],4}  {m["crashes"],5} ({m["crashPercentOfJets"]:0.0}%)");
            if (Environment.GetEnvironmentVariable("CRASHES") != null) foreach (var line in all.SelectMany(r => r.Lines)) Console.WriteLine(line);
        }
    }
}
