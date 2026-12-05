using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

// Bot-vs-bot matches on the real flight model. Matches run in parallel; each is deterministic from its seed.
//
//   dotnet run -c Release --project tools/BalanceHarness [-- matches [tuning.txt]]
//       1. Team sizes 1v1 to 4v4: length, how kills happen, missile hit rate, crashes, fuel left.
//       2. Style matrix: bots allowed only some weapons or no defence, 1v1. Shows what each tool is worth.
//
//   dotnet run -c Release --project tools/BalanceHarness -- plans [matches] [sizes] [tuning.txt]
//       Strategy matrix: every team plan (sim/Plans.cs) against every other, at 2v2 and 4v4 (or e.g. "4").
//       Each cell is the row plan's share of decided matches. Looking for a cycle: A beats B beats C beats A.
//
// Set CRASHES=1 to list crashes. Set RADAR=on|off|auto to give every plan role that radar rule (default: each role's own).

var argList = args.ToList();
bool plansMode = argList.Count > 0 && argList[0] == "plans";
if (plansMode) argList.RemoveAt(0);
string tuningFile = argList.FirstOrDefault(a => a.EndsWith(".txt"));
if (tuningFile != null) { argList.Remove(tuningFile); Tuning.Import(System.IO.File.ReadAllText(tuningFile)); Console.WriteLine($"{Tuning.ChangedCount} tuned values\n"); }
int matches = argList.Count > 0 && int.TryParse(argList[0], out var parsed) ? parsed : 20;
var terrain = Terrain.Shared;
RadarUse? radarOverride = Environment.GetEnvironmentVariable("RADAR")?.ToLowerInvariant() switch
{
    "on" => RadarUse.On, "off" => RadarUse.Off, "auto" => RadarUse.Auto, _ => null,
};
if (radarOverride != null) Console.WriteLine($"Every role's radar: {radarOverride}\n");
var clock = System.Diagnostics.Stopwatch.StartNew();

if (plansMode)
{
    var sizes = argList.Count > 1 ? argList[1].Split(',').Select(int.Parse).ToArray() : new[] { 2, 4 };
    RunPlanMatrix(sizes);
}
else RunStandard();
Console.WriteLine($"\n{clock.Elapsed.TotalSeconds:0} s");

// ------------------------------------------------------------------ one match

Tally Play(int size, int n, Action<World, bool> setup)
{
    var results = new Tally[n];
    var types = Enumerable.Repeat(AircraftType.Fighter, size).ToArray();
    Parallel.For(0, n, i =>
    {
        int seed = i + 1;
        bool swap = seed % 2 == 0; // alternate which side is "row" so spawn order cancels out
        var w = World.CreateMatch(types, types, seed * 7919, terrain);
        setup(w, swap);
        results[i] = RunMatch(w, swap);
    });
    var total = new Tally();
    foreach (var r in results) total.Add(r);
    return total;
}

Tally RunMatch(World w, bool swap)
{
    var t = new Tally();
    float merged = -1f;
    int flaresStart = w.Aircraft.Sum(a => a.Flares);
    while (w.State == MatchState.Running)
    {
        w.Tick(SimConfig.Dt);
        if (merged < 0f)
            foreach (var a in w.Aircraft)
                foreach (var b in w.Aircraft)
                    if (a.Alive && b.Alive && a.Team != b.Team && System.Numerics.Vector3.Distance(a.Position, b.Position) < 1500f) merged = w.Time;
        foreach (var e in w.Events)
        {
            switch (e.Type)
            {
                case SimEventType.MissileLaunched: t.Shots++; break;
                case SimEventType.MissileHit: t.Hits++; break;
                case SimEventType.MissileDefeated:
                    if (e.Text == "decoyed by a flare") t.Decoyed++;
                    else if (e.Text == "lost the target") t.Lost++;
                    else t.Spent++;
                    break;
                case SimEventType.Flameout: t.Flameouts++; break;
                case SimEventType.Kill:
                    if (e.ActorId < 0)
                    {
                        t.Crashes++; t.CrashText[e.Text] = t.CrashText.GetValueOrDefault(e.Text) + 1;
                        var c = w.Get(e.TargetId);
                        if (Environment.GetEnvironmentVariable("CRASHES") != null)
                            Console.WriteLine($"  crash t={w.Time:0} v={c.Speed:0} best={c.BestTurnSpeed:0} fwdY={c.Forward.Y:0.00} upY={c.Up.Y:0.00} g={c.LoadFactor:0.0} threat={(c.Threat != null)} pitch={c.Input.Pitch:0.00} roll={c.Input.Roll:0.00} thr={c.Input.Throttle:0.0} fuel={c.FuelFraction:0.00} alpha={c.Body.Alpha * 57.3f:0}");
                    }
                    else if (e.Text.EndsWith("guns")) t.Guns++;
                    else t.MissileKills++;
                    break;
            }
        }
        w.Events.Clear();
    }
    t.Time += w.Time;
    t.Matches++;
    if (w.Time >= w.TimeLimit - 0.01f) t.TimedOut++;
    if (merged >= 0f) { t.Merged++; t.MergeTime += merged; }
    t.FlaresUsed += flaresStart - w.Aircraft.Sum(a => a.Flares);
    t.Fuel += w.Aircraft.Average(a => a.FuelFraction);
    int winner = w.Winner;
    if (swap && winner >= 0) winner = 1 - winner;
    if (winner == 0) t.Wins++; else if (winner == 1) t.Losses++; else t.Draws++;
    int row = swap ? 1 : 0;
    t.RowSurvivors += w.AliveCount(row);
    t.ColSurvivors += w.AliveCount(1 - row);
    return t;
}

// ------------------------------------------------------------------ reports

void RunStandard()
{
    Console.WriteLine($"TEAM SIZES ({matches} matches each, full bots)\n");
    Console.WriteLine("size   secs  merge  timeout   gun  msl  crash  flameout  shots  hits  pk    decoyed lost spent  flares  fuel left");
    foreach (int size in new[] { 1, 2, 4 })
    {
        var t = Play(size, matches, (w, swap) => { });
        Console.WriteLine($"{size}v{size}  {t.Time / t.Matches,5:0}  {(t.Merged > 0 ? t.MergeTime / t.Merged : 0),5:0}  {t.TimedOut,7}  {t.Guns,4} {t.MissileKills,4} {t.Crashes,6}  {t.Flameouts,8}  {t.Shots,5} {t.Hits,5}  {t.Pk,3:0}%  {t.Decoyed,7} {t.Lost,4} {t.Spent,5}  {t.FlaresUsed / (float)t.Matches,6:0}  {100f * t.Fuel / t.Matches,8:0}%");
        foreach (var kv in t.CrashText) Console.WriteLine($"       crash: {kv.Value} x {kv.Key}");
    }

    Console.WriteLine($"\nSTYLES, 1v1: row wins/losses/draws (decided win %)\n");
    var styles = new[] { BotStyle.Full, BotStyle.MissileOnly, BotStyle.GunsOnly, BotStyle.NoDefence };
    Console.WriteLine("".PadRight(13) + string.Concat(styles.Select(s => s.Name.PadLeft(18))));
    foreach (var r in styles)
    {
        Console.Write(r.Name.PadRight(13));
        foreach (var c in styles)
        {
            if (r == c) { Console.Write("-".PadLeft(18)); continue; }
            var t = Play(1, matches, (w, swap) =>
            {
                foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? r : c;
            });
            Console.Write($"{t.Wins}/{t.Losses}/{t.Draws} ({t.Rate:0}%)".PadLeft(18));
        }
        Console.WriteLine();
    }
}

void RunPlanMatrix(int[] sizes)
{
    var plans = Plans.All;
    foreach (int size in sizes)
    {
        Console.WriteLine($"PLANS, {size}v{size} ({matches} matches a pairing): row plan's win % of decided matches, (draws)\n");
        var cells = new Tally[plans.Count, plans.Count];
        for (int r = 0; r < plans.Count; r++)
            for (int c = r; c < plans.Count; c++)
            {
                var pr = plans[r]; var pc = plans[c];
                cells[r, c] = Play(size, matches, (w, swap) =>
                {
                    pr.Assign(w, swap ? 1 : 0);
                    pc.Assign(w, swap ? 0 : 1);
                    if (radarOverride != null)
                        foreach (var a in w.Aircraft) if (a.Pilot is BotBrain b && b.Role != null) b.Role.Radar = radarOverride.Value;
                });
            }

        Console.WriteLine("".PadRight(9) + string.Concat(plans.Select(p => p.Name.PadLeft(11))) + "   overall");
        for (int r = 0; r < plans.Count; r++)
        {
            Console.Write(plans[r].Name.PadRight(9));
            int wins = 0, losses = 0;
            for (int c = 0; c < plans.Count; c++)
            {
                var t = r <= c ? cells[r, c] : cells[c, r].Flipped();
                if (r == c) { Console.Write($"({t.Draws})".PadLeft(11)); continue; }
                wins += t.Wins; losses += t.Losses;
                Console.Write($"{t.Rate,4:0}% ({t.Draws})".PadLeft(11));
            }
            Console.WriteLine($"   {(wins + losses == 0 ? 0 : 100f * wins / (wins + losses)),5:0}%");
        }

        // How the matches went, per plan, all its matches (mirror included).
        Console.WriteLine($"\n{"plan",-9} {"secs",5} {"timeout",8} {"flameouts",10} {"gun",5} {"msl",5} {"crash",6} {"pk",5} {"fuel left",10}");
        for (int p = 0; p < plans.Count; p++)
        {
            var sum = new Tally();
            for (int q = 0; q < plans.Count; q++) sum.Add(p <= q ? cells[p, q] : cells[q, p]);
            Console.WriteLine($"{plans[p].Name,-9} {sum.Time / sum.Matches,5:0} {sum.TimedOut,8} {sum.Flameouts,10} {sum.Guns,5} {sum.MissileKills,5} {sum.Crashes,6} {sum.Pk,4:0}% {100f * sum.Fuel / sum.Matches,9:0}%");
        }

        // Cycles: A beats B, B beats C, C beats A, each by a clear margin.
        const float clear = 60f;
        var beats = new bool[plans.Count, plans.Count];
        for (int r = 0; r < plans.Count; r++)
            for (int c = 0; c < plans.Count; c++)
                if (r != c) beats[r, c] = (r <= c ? cells[r, c] : cells[c, r].Flipped()).Rate >= clear;
        var cycles = new List<string>();
        for (int a = 0; a < plans.Count; a++)
            for (int b = 0; b < plans.Count; b++)
                for (int c = 0; c < plans.Count; c++)
                    if (a < b && a < c && b != c && beats[a, b] && beats[b, c] && beats[c, a])
                        cycles.Add($"{plans[a].Name} > {plans[b].Name} > {plans[c].Name} > {plans[a].Name}");
        Console.WriteLine($"\nCycles (each step won {clear:0}%+): {(cycles.Count == 0 ? "none" : "")}");
        foreach (var cy in cycles) Console.WriteLine("  " + cy);
        Console.WriteLine();
    }
}

sealed class Tally
{
    public int Matches, Wins, Losses, Draws, Merged, TimedOut, Guns, MissileKills, Crashes, Flameouts, Shots, Hits, Decoyed, Lost, Spent, FlaresUsed;
    public int RowSurvivors, ColSurvivors;
    public float Time, MergeTime, Fuel;
    public readonly Dictionary<string, int> CrashText = new Dictionary<string, int>();
    public float Rate => Wins + Losses == 0 ? 50f : 100f * Wins / (Wins + Losses);
    public float Pk => Shots == 0 ? 0f : 100f * Hits / Shots;

    public void Add(Tally o)
    {
        Matches += o.Matches; Wins += o.Wins; Losses += o.Losses; Draws += o.Draws; Merged += o.Merged; TimedOut += o.TimedOut;
        Guns += o.Guns; MissileKills += o.MissileKills; Crashes += o.Crashes; Flameouts += o.Flameouts; Shots += o.Shots; Hits += o.Hits;
        Decoyed += o.Decoyed; Lost += o.Lost; Spent += o.Spent; FlaresUsed += o.FlaresUsed;
        RowSurvivors += o.RowSurvivors; ColSurvivors += o.ColSurvivors;
        Time += o.Time; MergeTime += o.MergeTime; Fuel += o.Fuel;
        foreach (var kv in o.CrashText) CrashText[kv.Key] = CrashText.GetValueOrDefault(kv.Key) + kv.Value;
    }

    /// <summary>The same matches seen from the other side.</summary>
    public Tally Flipped()
    {
        var t = new Tally();
        t.Add(this);
        (t.Wins, t.Losses) = (Losses, Wins);
        (t.RowSurvivors, t.ColSurvivors) = (ColSurvivors, RowSurvivors);
        return t;
    }
}
