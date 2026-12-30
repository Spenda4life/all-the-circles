using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Harness;

/// <summary>Free-for-all bot matches, built as the game builds them (<see cref="MatchSetup.Create"/>).</summary>
static class FreeForAllRun
{
    sealed class Result
    {
        public float Time, FirstKill = float.NaN;
        public int Winner, Missiles, Guns, MidAirs, Ring, Crashes, WinnerKills, Down, ToFive;
        public bool TimedOut;
        public AircraftType WinnerJet;
        public int RateSeats;
    }

    static Result Fly(int seed, int jets, Terrain terrain)
    {
        var w = MatchSetup.Create(new MatchStart { Seed = seed, FreeForAll = jets }, terrain);
        var r = new Result { RateSeats = w.Aircraft.Count(a => a.Def.Type == AircraftType.RateJet) };
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
            {
                if (e.Type != SimEventType.Kill) continue;
                r.Down++;
                if (float.IsNaN(r.FirstKill)) r.FirstKill = w.Time;
                if (e.ActorId >= 0) { if (e.Text.EndsWith("guns")) r.Guns++; else r.Missiles++; }
                else if (e.Text.Contains("collided with")) r.MidAirs++;
                else if (w.Get(e.TargetId).DeathCause == World.SamKill) r.Ring++;
                else r.Crashes++;
            }
            w.Events.Clear();
        }
        r.Time = w.Time;
        r.TimedOut = w.Time >= w.TimeLimit - 0.01f;
        r.Winner = w.Winner;
        r.ToFive = w.Aircraft.Exists(a => a.Kills >= SimConfig.KillsToWin) ? 1 : 0;
        if (w.Winner >= 0) { r.WinnerJet = w.Get(w.Winner).Def.Type; r.WinnerKills = w.Get(w.Winner).Kills; }
        return r;
    }

    public static void Run(int matches, int[] sizes, Terrain terrain, Report report)
    {
        Console.WriteLine($"FREE FOR ALL ({matches} bot matches a size, seeds 1 to {matches})\n");
        Console.WriteLine("jets  median  longest  1st kill  draws  time-outs  won on kills  lost a jet | missile  guns  mid-air  ring  crash | winner's kills  rate jet: seats  wins");
        foreach (int n in sizes)
        {
            if (n == 0 || !NetConfig.FreeForAllOk(n)) throw new ArgumentException($"no free-for-all of {n} jets");
            var all = new Result[matches];
            Parallel.For(0, matches, i => all[i] = Fly((i + 1) * 7919, n, terrain));
            var times = all.Select(r => r.Time).OrderBy(t => t).ToArray();
            var won = all.Where(r => r.Winner >= 0).ToArray();
            var m = new Dictionary<string, double>
            {
                ["medianSeconds"] = times[times.Length / 2],
                ["longestSeconds"] = times[^1],
                ["firstKillSeconds"] = all.Where(r => !float.IsNaN(r.FirstKill)).Select(r => (double)r.FirstKill).DefaultIfEmpty().Average(),
                ["draws"] = all.Count(r => r.Winner < 0),
                ["timeOuts"] = all.Count(r => r.TimedOut),
                ["wonOnKills"] = all.Sum(r => r.ToFive),
                ["jetsLost"] = all.Average(r => (double)r.Down) / n,
                ["missileKills"] = all.Sum(r => r.Missiles),
                ["gunKills"] = all.Sum(r => r.Guns),
                ["midAirs"] = all.Sum(r => r.MidAirs),
                ["ringKills"] = all.Sum(r => r.Ring),
                ["crashes"] = all.Sum(r => r.Crashes),
                ["winnerKills"] = won.Select(r => (double)r.WinnerKills).DefaultIfEmpty().Average(),
                ["rateSeatShare"] = 100.0 * all.Sum(r => r.RateSeats) / (n * matches),
                ["rateWinShare"] = 100.0 * won.Count(r => r.WinnerJet == AircraftType.RateJet) / Math.Max(1, won.Length),
            };
            report.Add("Free for all", $"{n} jets", $"1-{matches}", m);
            Console.WriteLine($"{n,4}  {m["medianSeconds"],4:0} s  {m["longestSeconds"],5:0} s  {m["firstKillSeconds"],6:0} s  {m["draws"],5}  {m["timeOuts"],9}  {m["wonOnKills"],12}  {m["jetsLost"],10:0.0} | {m["missileKills"],7}  {m["gunKills"],4}  {m["midAirs"],7}  {m["ringKills"],4}  {m["crashes"],5} | {m["winnerKills"],14:0.0}  {m["rateSeatShare"],14:0}%  {m["rateWinShare"],3:0}%");
        }
    }
}
