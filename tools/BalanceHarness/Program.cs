using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

// Bot-vs-bot matches on the real flight model, to check pacing and weapons.
//   dotnet run -c Release --project tools/BalanceHarness [-- matches-per-size [tuning.txt]]
// 1. Team sizes 1v1 to 4v4: length, how kills happen, missile hit rate, crashes.
// 2. Style matrix: bots allowed only some weapons or no defence, 1v1. Shows what each tool is worth.

if (args.Length > 1) { Tuning.Import(System.IO.File.ReadAllText(args[1])); Console.WriteLine($"{Tuning.ChangedCount} tuned values\n"); }
int matches = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 20;
var terrain = Terrain.Shared;
var clock = System.Diagnostics.Stopwatch.StartNew();
bool showCrashes = Environment.GetEnvironmentVariable("CRASHES") != null;
void PrintCrashes(Tally t) { foreach (var kv in t.CrashText) Console.WriteLine($"       crash: {kv.Value} x {kv.Key}"); foreach (var l in t.CrashLines) Console.WriteLine(l); }

Tally Play(int size, BotStyle s0, BotStyle s1, int n)
{
    var t = new Tally();
    var types = Enumerable.Repeat(AircraftType.Fighter, size).ToArray();
    for (int seed = 1; seed <= n; seed++)
    {
        bool swap = seed % 2 == 0; // alternate sides so spawn order cancels out
        var w = World.CreateMatch(types, types, seed * 7919, terrain);
        foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? s0 : s1;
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
                    case SimEventType.Kill:
                        if (e.ActorId < 0)
                        {
                            var c = w.Get(e.TargetId);
                            // A jet with fuel left that hits the ground is a bot bug; an empty tank is the clock running out.
                            bool fuelled = c.Fuel > 0f;
                            if (fuelled) t.FuelledCrashes++; else t.EmptyCrashes++;
                            string why = (fuelled ? "fuelled: " : "empty: ") + e.Text;
                            t.CrashText[why] = t.CrashText.GetValueOrDefault(why) + 1;
                            if (showCrashes)
                                t.CrashLines.Add($"  crash {(fuelled ? "FUELLED" : "empty")} t={w.Time:0} v={c.Speed:0} best={c.BestTurnSpeed:0} fwdY={c.Forward.Y:0.00} upY={c.Up.Y:0.00} g={c.LoadFactor:0.0} threat={(c.Threat != null)} pitch={c.Input.Pitch:0.00} roll={c.Input.Roll:0.00} thr={c.Input.Throttle:0.0} fuel={c.FuelFraction:0.00} alpha={c.Body.Alpha * 57.3f:0} extending={(c.Pilot as BotBrain)?.Extending == true}");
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
        if (merged >= 0f) { t.Merged++; t.MergeTime += merged; }
        t.FlaresUsed += flaresStart - w.Aircraft.Sum(a => a.Flares);
        t.Fuel += w.Aircraft.Average(a => a.FuelFraction);
        int winner = w.Winner;
        if (swap && winner >= 0) winner = 1 - winner;
        if (winner == 0) t.Wins++; else if (winner == 1) t.Losses++; else t.Draws++;
    }
    return t;
}

Console.WriteLine($"TEAM SIZES ({matches} matches each, full bots)\n");
Console.WriteLine("size   secs  merge   gun  msl  crash fuel/empty  shots  hits  pk    decoyed lost spent  flares/match");
foreach (int size in new[] { 1, 2, 4 })
{
    var t = Play(size, BotStyle.Full, BotStyle.Full, matches);
    Console.WriteLine($"{size}v{size}  {t.Time / t.Matches,5:0}  {(t.Merged > 0 ? t.MergeTime / t.Merged : 0),5:0}  {t.Guns,4} {t.MissileKills,4}  {t.FuelledCrashes,10}/{t.EmptyCrashes,-5}  {t.Shots,5} {t.Hits,5}  {t.Pk,3:0}%  {t.Decoyed,7} {t.Lost,4} {t.Spent,5}  {t.FlaresUsed / (float)t.Matches,8:0}");
    PrintCrashes(t);
}

Console.WriteLine($"\nSTYLES, 1v1: row wins/losses/draws (decided win %)\n");
var matrix = new Tally();
var styles = new[] { BotStyle.Full, BotStyle.MissileOnly, BotStyle.GunsOnly, BotStyle.NoDefence };
Console.WriteLine("".PadRight(13) + string.Concat(styles.Select(s => s.Name.PadLeft(18))));
foreach (var r in styles)
{
    Console.Write(r.Name.PadRight(13));
    foreach (var c in styles)
    {
        if (r == c) { Console.Write("-".PadLeft(18)); continue; }
        var t = Play(1, r, c, matches);
        matrix.Add(t);
        Console.Write($"{t.Wins}/{t.Losses}/{t.Draws} ({t.Rate:0}%)".PadLeft(18));
    }
    Console.WriteLine();
}
Console.WriteLine($"\nstyle matrix crashes: {matrix.FuelledCrashes} fuelled, {matrix.EmptyCrashes} empty");
PrintCrashes(matrix);
Console.WriteLine($"\n{clock.Elapsed.TotalSeconds:0} s");

sealed class Tally
{
    public int Matches, Wins, Losses, Draws, Merged, Guns, MissileKills, FuelledCrashes, EmptyCrashes, Shots, Hits, Decoyed, Lost, Spent, FlaresUsed;
    public float Time, MergeTime, Fuel;
    public readonly Dictionary<string, int> CrashText = new Dictionary<string, int>();
    public readonly List<string> CrashLines = new List<string>();
    public void Add(Tally o)
    {
        FuelledCrashes += o.FuelledCrashes; EmptyCrashes += o.EmptyCrashes;
        foreach (var kv in o.CrashText) CrashText[kv.Key] = CrashText.GetValueOrDefault(kv.Key) + kv.Value;
        CrashLines.AddRange(o.CrashLines);
    }
    public float Rate => Wins + Losses == 0 ? 0f : 100f * Wins / (Wins + Losses);
    public float Pk => Shots == 0 ? 0f : 100f * Hits / Shots;
}
