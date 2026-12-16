using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AllTheCircles.Harness;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

// Bot-vs-bot matches on the real flight model. Matches run in parallel; each is deterministic from its seed.
//
//   dotnet run -c Release --project tools/BalanceHarness [-- matches [tuning.txt]]
//       1. Team sizes 1v1 to 4v4: length, share decided at the first merge, how kills happen, missile hit rate, crashes, fuel left.
//       2. Style matrix: bots allowed only some weapons or no defence, or flying without turning-fight tactics
//          (Classic), 1v1. Shows what each tool is worth.
//       3. Turning fights: 1v1 from a neutral pass (no head-on gun pass first), tactics against the classic bot and
//          the mirrors, with how many fights needed a stalemate extension.
//
//   dotnet run -c Release --project tools/BalanceHarness -- plans [matches] [sizes] [tuning.txt]
//       Strategy matrix: every team plan (sim/Plans.cs) against every other, at 2v2 and 4v4 (or e.g. "4").
//       Each cell is the row plan's share of decided matches. Looking for a cycle: A beats B beats C beats A.
//
//   dotnet run -c Release --project tools/BalanceHarness -- loadouts [matches] [sizes] [plan]
//       Loadout matrix: every loadout (sim/Definitions.cs Loadouts) against every other, whole team the same.
//       Teams fly the named plan (e.g. High), or freelance if none is given.
//
//   dotnet run -c Release --project tools/BalanceHarness -- duel [matches] [row style] [column style]
//       One 1v1 pairing (default Full v Classic, issue #54), from the normal start and from a neutral pass: kills by
//       phase of the match (first pass, first turning fight, running, re-entry, later), and how the jets leave the first pass.
//       Also missiles launched inside 500 m, their hits, and hits after a flare had decoyed the missile (issue #70).
//
//   dotnet run -c Release --project tools/BalanceHarness -- situations [matches]
//       BFM situations (Situations.cs, issue #125): scripted starts where the full pull (selling out) or the managed turn
//       should win, flown by bots that differ only in their pull rule: always pull, always manage, and the situational bot
//       that picks. Then the situational bot against both over the mixed set (the situations, the neutral pass, the normal start).
//       Apart from it, Energy edge (issue #133): a fast jet against a slow always-pull jet, each jet's energy height to the first
//       pass and after it (#145), and the energy-fighter windows. Last, the two-circle stalemate (Stalemate.cs, issue #155): a
//       tail chase on one circle, how often it locks up, and what leaving it costs for each way to go in the sweep.
//
//   dotnet run -c Release --project tools/BalanceHarness -- jets [matches] [sizes] [jets]
//       Jet matrix (Jets.cs, issues #21, #58, #63): harness-only airframe variants (burner, turner, carrier, and the candidates of #58
//       and #63) against each other, freelance: what each variant measures at, then each pairing from the normal start and, at
//       1v1, from a neutral pass. Default sizes 1 and 2; jets, e.g. "Standard,Turner,Delta", picks some (default all).
//
//   dotnet run -c Release --project tools/BalanceHarness -- replay [matches] [size] [--save DIR]
//       Replay check (ReplayCheck.cs, issue #65): records seeded matches (default 4 at 4v4, team plans varied), saves and
//       loads each, plays it back with no bots, and exits 1 unless the state hash matches on every tick. Prints the sizes.
//       --save DIR also writes each recording there as a .atcr file.
//
//   dotnet run -c Release --project tools/BalanceHarness -- replay <file.atcr>
//       Plays one replay file, such as a play-test's (issue #94): prints the build that recorded it beside this one (a
//       warning if they differ: check out its commit first), puts its own shared tuning in place, compares its state hash
//       once a second, then lists the match's events. Exit 0: every checkpoint held; 1: one differed; 2: refused.
//
//   dotnet run -c Release --project tools/BalanceHarness -- replay <file.atcr> --debrief
//       Builds the file's debrief (sim/Debrief.cs, issue #136) and prints its event list as text, gun fire grouped into bursts,
//       then each jet's peaks and the tracks' size. Same build only: another build's file is refused. Exit 0, 1 (diverged), 2 (refused).
//
// Set CRASHES=1 to list crashes (with their seed; in the matrices, under their pairing). ROLELOADOUTS=1 gives plans their roles' loadouts (off in the game while the jet is the only pre-match choice);
// ROLELOADOUTS=<plan>[,<plan>] (plan names, any case) gives them only to the teams flying those plans (#163).
// TRACE=seed plays only that seed in every pairing; with CRASHES=1 a fuelled crash then lists the jet's last 50 s, four lines a
// second (#71). TRACEAT=t (with TRACE) also prints every jet's exact state at t s of each match, to replay it in a SimTest.
//
// Machine-readable output (Report.cs):
//   ... -- [mode args] --json out.json        also write every table's numbers to out.json (same seeds: same file)
//   ... -- --compare before.json after.json   print what moved between two runs, as a Markdown table for a PR
//   ... -- [mode args] --determinism          run twice (default 2 matches) and fail unless the JSON is identical
//   ... -- simrun <spec> --determinism         fly the spec twice and fail unless the JSON is identical

var argList = args.ToList();
int compareAt = argList.IndexOf("--compare");
if (compareAt >= 0)
{
    if (argList.Count < compareAt + 3) { Console.Error.WriteLine("usage: --compare before.json after.json"); return 2; }
    Console.Write(Report.Compare(Report.Load(argList[compareAt + 1]), Report.Load(argList[compareAt + 2])));
    return 0;
}
string jsonFile = null;
int jsonAt = argList.IndexOf("--json");
if (jsonAt >= 0)
{
    if (argList.Count < jsonAt + 2) { Console.Error.WriteLine("usage: --json out.json"); return 2; }
    jsonFile = argList[jsonAt + 1];
    argList.RemoveRange(jsonAt, 2);
}
bool determinism = argList.Remove("--determinism");
bool plansMode = argList.Count > 0 && argList[0] == "plans";
bool loadoutMode = argList.Count > 0 && argList[0] == "loadouts";
bool jetsMode = argList.Count > 0 && argList[0] == "jets";
bool duelMode = argList.Count > 0 && argList[0] == "duel";
bool replayMode = argList.Count > 0 && argList[0] == "replay";
bool situationsMode = argList.Count > 0 && argList[0] == "situations";
if (argList.Count > 1 && argList[0] == "simrun")
{
    int oi = argList.IndexOf("--out"), fi = argList.IndexOf("--fights");
    return SimRun.Run(argList[1], oi > 0 ? argList[oi + 1] : null, fi > 0 ? int.Parse(argList[fi + 1]) : null, determinism);
}
if (plansMode || loadoutMode || jetsMode || duelMode || replayMode || situationsMode) argList.RemoveAt(0);
bool debriefMode = replayMode && argList.Remove("--debrief");
if (replayMode && argList.Count > 0 && !int.TryParse(argList[0], out _) && !argList[0].StartsWith("--"))
    return debriefMode ? ReplayCheck.DebriefFile(argList[0], Terrain.Shared) : ReplayCheck.PlayFile(argList[0], Terrain.Shared);
string replaySave = null;
int saveAt = argList.IndexOf("--save");
if (replayMode && saveAt >= 0 && saveAt + 1 < argList.Count) { replaySave = argList[saveAt + 1]; argList.RemoveRange(saveAt, 2); }
string tuningFile = argList.FirstOrDefault(a => a.EndsWith(".txt"));
if (tuningFile != null) { argList.Remove(tuningFile); Tuning.Import(System.IO.File.ReadAllText(tuningFile)); Console.WriteLine($"{Tuning.ChangedCount} tuned values\n"); }
int matches = argList.Count > 0 && int.TryParse(argList[0], out var parsed) ? parsed : determinism ? 2 : 20;
var terrain = Terrain.Shared;
if (replayMode) return ReplayCheck.Run(argList.Count > 0 ? matches : 4, argList.Count > 1 ? int.Parse(argList[1]) : 4, terrain, replaySave);
var clock = System.Diagnostics.Stopwatch.StartNew();
bool showCrashes = Environment.GetEnvironmentVariable("CRASHES") != null;
int onlySeed = int.TryParse(Environment.GetEnvironmentVariable("TRACE"), out var traced) ? traced : 0;
float traceAt = float.TryParse(Environment.GetEnvironmentVariable("TRACEAT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tat) ? tat : -1f;
void PrintCrashes(Tally t) { foreach (var kv in t.CrashText) Console.WriteLine($"       crash: {kv.Value} x {kv.Key}"); foreach (var l in t.CrashLines) Console.WriteLine(l); }

Report report = TallyReport.Start(plansMode ? "plans" : loadoutMode ? "loadouts" : jetsMode ? "jets" : duelMode ? "duel" : situationsMode ? "situations" : "standard", matches);
if (determinism)
{
    // Text output muted: only the two reports matter. Byte-equal JSON means every number in every table repeated.
    var console = Console.Out;
    Console.SetOut(System.IO.TextWriter.Null);
    RunMode();
    string first = report.ToJson();
    report = TallyReport.Start(report.Mode, matches);
    RunMode();
    string second = report.ToJson();
    Console.SetOut(console);
    if (first != second)
    {
        Console.WriteLine("NOT DETERMINISTIC: the same seeds gave different numbers\n");
        Console.Write(Report.Compare(Report.FromJson(first), Report.FromJson(second)));
        return 1;
    }
    Console.WriteLine($"deterministic: {report.Rows.Count} rows identical over two runs of {matches} matches a pairing ({clock.Elapsed.TotalSeconds:0} s)");
    return 0;
}
RunMode();
if (jsonFile != null) { System.IO.File.WriteAllText(jsonFile, report.ToJson()); Console.WriteLine($"\nwrote {jsonFile}"); }
Console.WriteLine($"\n{clock.Elapsed.TotalSeconds:0} s");
return 0;

void RunMode()
{
    if (situationsMode) Situations.Run(matches, terrain, NeutralPass, seed => World.CreateMatch(new[] { AircraftType.Base }, new[] { AircraftType.Base }, seed * 7919, terrain), report);
    else if (duelMode) RunDuel(argList.Count > 1 ? argList[1] : "Full", argList.Count > 2 ? argList[2] : "Classic");
    else if (jetsMode) RunJetMatrix(argList.Count > 1 ? argList[1].Split(',').Select(int.Parse).ToArray() : new[] { 1, 2 },
        argList.Count > 2 ? argList[2].Split(',') : null);
    else if (plansMode || loadoutMode)
    {
        var sizes = argList.Count > 1 ? argList[1].Split(',').Select(int.Parse).ToArray() : new[] { 2, 4 };
        if (plansMode) RunPlanMatrix(sizes);
        else
        {
            var plan = argList.Count > 2 ? Plans.All.First(p => p.Name.Equals(argList[2], StringComparison.OrdinalIgnoreCase)) : null;
            var ls = Loadouts.All;
            RunMatrix($"LOADOUTS{(plan != null ? ", flying " + plan.Name : ", freelance")}", ls.Select(l => l.Name).ToArray(), sizes, (w, team, i) =>
            {
                plan?.Assign(w, team);
                foreach (var a in w.Aircraft) if (a.Team == team) a.Apply(ls[i]);
            });
        }
    }
    else RunStandard();
}

// ------------------------------------------------------------------ one match

Tally Play(int size, int n, Action<World, bool> setup, Func<int, World> create = null)
{
    var results = new Tally[n];
    var types = Enumerable.Repeat(AircraftType.Base, size).ToArray();
    Parallel.For(0, n, i =>
    {
        int seed = i + 1;
        if (onlySeed > 0 && seed != onlySeed) { results[i] = new Tally(); return; }
        bool swap = seed % 2 == 0; // alternate which side is "row" so spawn order cancels out
        var w = create != null ? create(seed) : World.CreateMatch(types, types, seed * 7919, terrain);
        setup(w, swap);
        results[i] = RunMatch(w, swap, seed);
    });
    var total = new Tally();
    foreach (var r in results) total.Add(r);
    return total;
}

Tally RunMatch(World w, bool swap, int seed = 0)
{
    var t = new Tally();
    float merged = -1f, firstKill = -1f;
    int flaresStart = w.Aircraft.Sum(a => a.Flares);
    var extending = new bool[w.Aircraft.Count];
    bool traceOn = onlySeed > 0 && seed == onlySeed;
    var trace = w.Aircraft.Select(_ => new List<string>()).ToArray();
    while (w.State == MatchState.Running)
    {
        w.Tick(SimConfig.Dt);
        if (traceOn && w.Time >= traceAt && w.Time - SimConfig.Dt < traceAt)
            foreach (var c in w.Aircraft)
                Console.WriteLine($"DUMP seed={seed} t={w.Time:R} id={c.Id} team={c.Team} p={c.Position.X:R}f, {c.Position.Y:R}f, {c.Position.Z:R}f v={c.Velocity.X:R}f, {c.Velocity.Y:R}f, {c.Velocity.Z:R}f q={c.Rotation.X:R}f, {c.Rotation.Y:R}f, {c.Rotation.Z:R}f, {c.Rotation.W:R}f fuel={c.Fuel:R} wing={c.Body.Frame.WingArea} mass={c.Body.Frame.EmptyMass} ind={c.Body.Frame.InducedDrag} msl={c.Missiles} maxg={c.Body.Fbw.MaxG} h={c.Altitude - w.Surface(c.Position):0} spd={c.Speed:0}");
        if (traceOn && (int)(w.Time / SimConfig.Dt) % 15 == 0)
            for (int i = 0; i < w.Aircraft.Count; i++)
            {
                var c = w.Aircraft[i];
                if (!c.Alive) continue;
                trace[i].Add($"    t={w.Time:0.0} h={c.Altitude - w.Surface(c.Position):0} alt={c.Altitude:0} v={c.Speed:0} vy={c.Velocity.Y:0} fwdY={c.Forward.Y:0.00} upY={c.Up.Y:0.00} g={c.LoadFactor:0.0} a={c.Body.Alpha * 57.3f:0} p={c.Input.Pitch:0.00} r={c.Input.Roll:0.00} thr={c.Input.Throttle:0.0} fuel={c.FuelFraction:0.00} extending={(c.Pilot as BotBrain)?.Extending == true} threat={c.Threat != null}");
                if (trace[i].Count > 200) trace[i].RemoveAt(0);
            }
        for (int i = 0; i < w.Aircraft.Count; i++)
        {
            bool now = (w.Aircraft[i].Pilot as BotBrain)?.Extending == true;
            if (now && !extending[i]) t.Extensions++; // a stalemate left: counted once per run-out
            extending[i] = now;
        }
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
                    if (e.Text == "flared off" || e.Text == "shaken off") t.Decoyed++; // the threat taken to zero (the column keeps its name)
                    else if (e.Text == "lost the target") t.Lost++;
                    else t.Spent++;
                    break;
                case SimEventType.Flameout: t.Flameouts++; break;
                case SimEventType.Kill:
                    if (firstKill < 0f) firstKill = w.Time;
                    if (e.ActorId < 0 && e.Text.Contains("collided with")) t.MidAirs++; // a jet killed in a mid-air
                    else if (e.ActorId < 0 && w.Get(e.TargetId)?.DeathCause == World.SamKill)
                    {
                        // Killed by the SAM ring (#113): with fuel left it is a bot that let the ring catch it.
                        t.RingKills++;
                        if (w.Get(e.TargetId).Fuel > 0f) t.FuelledRingKills++;
                        if (showCrashes) t.CrashLines.Add($"  ring {(w.Get(e.TargetId).Fuel > 0f ? "FUELLED" : "empty")} seed={seed} t={w.Time:0}");
                    }
                    else if (e.ActorId < 0)
                    {
                        var c = w.Get(e.TargetId);
                        // A jet with fuel left that hits the ground is a bot bug; an empty tank is the clock running out.
                        bool fuelled = c.Fuel > 0f;
                        t.Crashes++;
                        if (fuelled) t.FuelledCrashes++; else t.EmptyCrashes++;
                        string why = (fuelled ? "fuelled: " : "empty: ") + e.Text;
                        t.CrashText[why] = t.CrashText.GetValueOrDefault(why) + 1;
                        if (showCrashes)
                        {
                            if (traceOn && fuelled) t.CrashLines.AddRange(trace[w.Aircraft.IndexOf(c)]);
                            t.CrashLines.Add($"  crash {(fuelled ? "FUELLED" : "empty")} seed={seed} t={w.Time:0} v={c.Speed:0} best={c.BestTurnSpeed:0} fwdY={c.Forward.Y:0.00} upY={c.Up.Y:0.00} g={c.LoadFactor:0.0} threat={(c.Threat != null)} pitch={c.Input.Pitch:0.00} roll={c.Input.Roll:0.00} thr={c.Input.Throttle:0.0} fuel={c.FuelFraction:0.00} alpha={c.Body.Alpha * 57.3f:0} extending={(c.Pilot as BotBrain)?.Extending == true}");
                        }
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
    // Decided at the first merge: the first kill came within 8 s of two enemies first closing inside 1.5 km (#33).
    if (merged >= 0f && firstKill >= 0f && firstKill - merged <= Tally.MergeWindow) t.AtMerge++;
    if (t.Extensions > 0) t.Extended++;
    t.FlaresUsed += flaresStart - w.Aircraft.Sum(a => a.Flares);
    t.Fuel += w.Aircraft.Average(a => a.FuelFraction);
    int winner = w.Winner;
    if (swap && winner >= 0) winner = 1 - winner;
    if (winner == 0) t.Wins++; else if (winner == 1) t.Losses++; else t.Draws++;
    // Decided matches still running when the ring starts, and when it reaches 23 km (Flank's and Pincer's low leg).
    if (winner >= 0)
    {
        t.Decided++;
        if (w.Time >= SimConfig.RingStart) t.DecidedAtRingStart++;
        if (w.Time >= SimConfig.RingTimeAt(23000f)) t.DecidedAtRing23++;
    }
    int row = swap ? 1 : 0;
    t.RowSurvivors += w.AliveCount(row);
    t.ColSurvivors += w.AliveCount(1 - row);
    return t;
}

// ------------------------------------------------------------------ reports

void RunStandard()
{
    Console.WriteLine($"TEAM SIZES ({matches} matches each, full bots)\n");
    Console.WriteLine("size   secs  merge  at merge  timeout   gun  msl  crash fuel/empty  midair  flameout  shots  hits  pk    decoyed lost spent  flares  fuel left  extends  ring fuel/empty");
    foreach (int size in new[] { 1, 2, 4 })
    {
        var t = Play(size, matches, (w, swap) => { });
        report.Add("sizes", $"{size}v{size}", t);
        Console.WriteLine($"{size}v{size}  {t.Time / t.Matches,5:0}  {(t.Merged > 0 ? t.MergeTime / t.Merged : 0),5:0}  {t.AtMergePct,7:0}%  {t.TimedOut,7}  {t.Guns,4} {t.MissileKills,4}  {t.FuelledCrashes,10}/{t.EmptyCrashes,-5}  {t.MidAirs,6}  {t.Flameouts,8}  {t.Shots,5} {t.Hits,5}  {t.Pk,3:0}%  {t.Decoyed,7} {t.Lost,4} {t.Spent,5}  {t.FlaresUsed / (float)t.Matches,6:0}  {100f * t.Fuel / t.Matches,8:0}%  {t.Extensions,7}  {t.FuelledRingKills,9}/{t.RingKills - t.FuelledRingKills}");
        PrintCrashes(t);
    }

    Console.WriteLine($"\nSTYLES, 1v1: row wins/losses/draws (decided win %)\n");
    var matrix = new Tally();
    var styles = new[] { BotStyle.Full, BotStyle.MissileOnly, BotStyle.GunsOnly, BotStyle.NoDefence, BotStyle.Classic };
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
            matrix.Add(t);
            report.Add("styles 1v1", $"{r.Name} v {c.Name}", t);
            Console.Write($"{t.Wins}/{t.Losses}/{t.Draws} ({t.Rate:0}%)".PadLeft(18));
        }
        Console.WriteLine();
    }
    Console.WriteLine($"\nstyle matrix crashes: {matrix.FuelledCrashes} fuelled, {matrix.EmptyCrashes} empty; killed by the ring: {matrix.FuelledRingKills} fuelled, {matrix.RingKills - matrix.FuelledRingKills} empty; jets lost in mid-airs: {matrix.MidAirs}; stalemate extensions: {matrix.Extensions} in {matrix.Matches} matches; first kill within {Tally.MergeWindow:0} s of the first merge: {matrix.AtMergePct:0}%");
    report.Add("styles 1v1", "all", matrix);
    PrintCrashes(matrix);

    // Turning fights: two jets just past a neutral merge, no head-on pass to decide it. Tactics against the classic bot,
    // then the mirrors, to see whether the fights end in a kill or need a stalemate extension.
    Console.WriteLine($"\nTURNING FIGHTS, 1v1 from a neutral pass ({matches * 4} matches each)\n");
    Console.WriteLine("matchup              row w/l/d (win %)  secs  timeout   gun  msl  crash fuel/empty  midair  extends  fights extended");
    // The pull rule (#116, #125): the same bots, except that one never sells out (the managed turn). Situations.cs has the rest.
    var limit = new BotStyle { Name = "Manage", Missiles = true, Guns = true, Defend = true, Burner = true, Tactics = true, Pull = PullRule.Manage };
    var gunsLimit = new BotStyle { Name = "Guns manage", Guns = true, Defend = true, Burner = true, Tactics = true, Pull = PullRule.Manage };
    foreach (var (r, c) in new[] { (BotStyle.Full, BotStyle.Classic), (BotStyle.GunsOnly, BotStyle.Classic), (BotStyle.Full, BotStyle.Full), (BotStyle.Classic, BotStyle.Classic), (BotStyle.GunsOnly, BotStyle.GunsOnly),
                                   (BotStyle.Full, limit), (BotStyle.GunsOnly, gunsLimit) })
    {
        var t = Play(1, matches * 4, (w, swap) =>
        {
            foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? r : c;
        }, NeutralPass);
        report.Add("turning fights", $"{r.Name} v {c.Name}", t);
        Console.WriteLine($"{r.Name + " v " + c.Name,-19} {$"{t.Wins}/{t.Losses}/{t.Draws} ({t.Rate:0}%)",18}  {t.Time / t.Matches,4:0}  {t.TimedOut,7}  {t.Guns,4} {t.MissileKills,4}  {t.FuelledCrashes,10}/{t.EmptyCrashes,-5}  {t.MidAirs,6}  {t.Extensions,7}  {t.Extended,6} ({100f * t.Extended / t.Matches:0}%)");
        PrintCrashes(t);
    }
}

// Two jets passing abeam on opposite headings, 300 to 900 m apart, 3 to 6 km up, at 170 to 240 m/s: the turning fight
// starts now, with no head-on gun pass first.
World NeutralPass(int seed)
{
    var w = new World(seed * 7919, terrain);
    var r = new SimRandom(seed * 31 + 7);
    float lateral = r.Range(300f, 900f), alt = r.Range(3000f, 6000f);
    for (int team = 0; team < 2; team++)
    {
        float side = team == 0 ? -1f : 1f;
        w.Spawn(AircraftType.Base, team, new System.Numerics.Vector3(side * lateral * 0.5f, alt + r.Range(-300f, 300f), 0f),
            new System.Numerics.Vector3(0f, 0f, -side), r.Range(170f, 240f), new BotBrain(r.NextUInt().GetHashCode()));
    }
    Sensors.Update(w);
    return w;
}

void RunPlanMatrix(int[] sizes)
{
    var all = Plans.All;
    // ROLELOADOUTS=1: each role takes the pylons its plan asks for, as before the jet became the only pre-match choice.
    // ROLELOADOUTS=Low,Bait: only teams flying those plans do (#163: a role loadout's paired gain, against ROLELOADOUTS=1);
    // every cell without those plans is bit for bit the same as in a run that gives them their pylons.
    var env = Environment.GetEnvironmentVariable("ROLELOADOUTS");
    SimConfig.RoleLoadouts = env == "1";
    var only = new HashSet<int>();
    if (env != null && env != "1")
        foreach (var n in env.Split(','))
        {
            int i = Enumerable.Range(0, all.Count).FirstOrDefault(k => all[k].Name.Equals(n.Trim(), StringComparison.OrdinalIgnoreCase), -1);
            if (i < 0) throw new ArgumentException($"ROLELOADOUTS: no plan named {n.Trim()}");
            only.Add(i);
        }
    string title = SimConfig.RoleLoadouts ? "PLANS (role loadouts)"
        : only.Count > 0 ? $"PLANS (role loadouts for {string.Join(",", only.OrderBy(i => i).Select(i => all[i].Name))})" : "PLANS";
    RunMatrix(title, all.Select(p => p.Name).ToArray(), sizes, (w, team, i) =>
    {
        all[i].Assign(w, team);
        if (only.Contains(i))
            foreach (var a in w.Aircraft)
                if (a.Team == team && a.Pilot is BotBrain { Role.Loadout: { } l }) a.Apply(l);
    });
}

// ------------------------------------------------------------------ duel (#54)

void RunDuel(string rowName, string colName)
{
    var styles = new[] { BotStyle.Full, BotStyle.MissileOnly, BotStyle.GunsOnly, BotStyle.NoDefence, BotStyle.Classic };
    BotStyle Find(string n) => styles.First(s => s.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
    var (r, c) = (Find(rowName), Find(colName));
    Duel.Run(matches, r, c, seed => World.CreateMatch(new[] { AircraftType.Base }, new[] { AircraftType.Base }, seed * 7919, terrain), "from the normal start", report);
    Duel.Run(matches * 4, r, c, NeutralPass, "from a neutral pass", report);
}

// ------------------------------------------------------------------ jets (#21)

void RunJetMatrix(int[] sizes, string[] only)
{
    var jets = only == null ? Jets.All
        : only.Select(n => Jets.All.First(j => j.Name.Equals(n, StringComparison.OrdinalIgnoreCase))).ToArray();
    Jets.PrintPerformance(report, jets);
    Jets.PrintTurns(report, jets);
    Action<World, int, int> fly = (w, team, i) => { foreach (var a in w.Aircraft) if (a.Team == team) jets[i].Apply(a); };
    var names = jets.Select(j => j.Name).ToArray();
    RunMatrix("JETS", names, sizes, fly);
    // The normal start is mostly decided by the first head-on gun pass; this one starts the turning fight instead.
    if (sizes.Contains(1)) RunMatrix("JETS from a neutral pass", names, new[] { 1 }, fly, NeutralPass);
}

/// <summary>Every option against every other. setup(world, team, option) prepares one side; create, if given, lays out a 1v1.</summary>
void RunMatrix(string title, string[] names, int[] sizes, Action<World, int, int> setup, Func<int, World> create = null)
{
    var plans = names.Select(n => new { Name = n }).ToArray();
    foreach (int size in sizes)
    {
        Console.WriteLine($"{title}, {size}v{size} ({matches} matches a pairing): row's win % of decided matches, (draws)\n");
        var cells = new Tally[plans.Length, plans.Length];
        for (int r = 0; r < plans.Length; r++)
            for (int c = r; c < plans.Length; c++)
            {
                int rr = r, cc = c;
                cells[r, c] = Play(size, matches, (w, swap) =>
                {
                    setup(w, swap ? 1 : 0, rr);
                    setup(w, swap ? 0 : 1, cc);
                }, create);
            }

        Console.WriteLine("".PadRight(11) + string.Concat(plans.Select(p => p.Name.PadLeft(12))) + "   overall");
        for (int r = 0; r < plans.Length; r++)
        {
            Console.Write(plans[r].Name.PadRight(11));
            int wins = 0, losses = 0;
            for (int c = 0; c < plans.Length; c++)
            {
                var t = r <= c ? cells[r, c] : cells[c, r].Flipped();
                if (r <= c) report.Add($"{title} {size}v{size}", $"{plans[r].Name} v {plans[c].Name}", t);
                if (r == c) { Console.Write($"({t.Draws})".PadLeft(12)); continue; }
                wins += t.Wins; losses += t.Losses;
                Console.Write($"{t.Rate,4:0}% ({t.Draws})".PadLeft(12));
            }
            Console.WriteLine($"   {(wins + losses == 0 ? 0 : 100f * wins / (wins + losses)),5:0}%");
        }

        // How the matches went, per plan, all its matches (mirror included).
        Console.WriteLine($"\n{"plan",-11} {"secs",5} {"timeout",8} {"flameouts",10} {"gun",5} {"msl",5} {"crash",6} {"pk",5} {"fuel left",10} {"ring fuel/empty",16}");
        for (int p = 0; p < plans.Length; p++)
        {
            var sum = new Tally();
            for (int q = 0; q < plans.Length; q++) sum.Add(p <= q ? cells[p, q] : cells[q, p].Flipped());
            report.Add($"{title} {size}v{size}", $"{plans[p].Name} all", sum);
            Console.WriteLine($"{plans[p].Name,-11} {sum.Time / sum.Matches,5:0} {sum.TimedOut,8} {sum.Flameouts,10} {sum.Guns,5} {sum.MissileKills,5} {sum.Crashes,6} {sum.Pk,4:0}% {100f * sum.Fuel / sum.Matches,9:0}% {$"{sum.FuelledRingKills}/{sum.RingKills - sum.FuelledRingKills}",16}");
        }
        {
            // The whole matrix once (each pairing once): ring kills, timeouts and how late decided matches ran (#113).
            var all = new Tally();
            for (int r = 0; r < plans.Length; r++) for (int c = r; c < plans.Length; c++) all.Add(cells[r, c]);
            report.Add($"{title} {size}v{size}", "all pairings", all);
            float Pct(int n) => all.Decided == 0 ? 0f : 100f * n / all.Decided;
            Console.WriteLine($"all pairings: {all.TimedOut} timeouts in {all.Matches}; killed by the ring {all.FuelledRingKills} fuelled, {all.RingKills - all.FuelledRingKills} empty; " +
                $"decided matches still running at the ring's start ({SimConfig.RingStart:0} s) {Pct(all.DecidedAtRingStart):0}%, at 23 km ({SimConfig.RingTimeAt(23000f):0} s) {Pct(all.DecidedAtRing23):0}%");
        }

        // CRASHES=1: every crash, under the pairing it happened in (#60).
        if (showCrashes)
            for (int r = 0; r < plans.Length; r++)
                for (int c = r; c < plans.Length; c++)
                    if (cells[r, c].Crashes > 0)
                    {
                        Console.WriteLine($"  {plans[r].Name} v {plans[c].Name}:");
                        PrintCrashes(cells[r, c]);
                    }

        // Cycles: A beats B, B beats C, C beats A, each by a clear margin.
        const float clear = 60f;
        var beats = new bool[plans.Length, plans.Length];
        for (int r = 0; r < plans.Length; r++)
            for (int c = 0; c < plans.Length; c++)
                if (r != c) beats[r, c] = (r <= c ? cells[r, c] : cells[c, r].Flipped()).Rate >= clear;
        var cycles = new List<string>();
        for (int a = 0; a < plans.Length; a++)
            for (int b = 0; b < plans.Length; b++)
                for (int c = 0; c < plans.Length; c++)
                    if (a < b && a < c && b != c && beats[a, b] && beats[b, c] && beats[c, a])
                        cycles.Add($"{plans[a].Name} > {plans[b].Name} > {plans[c].Name} > {plans[a].Name}");
        Console.WriteLine($"\nCycles (each step won {clear:0}%+): {(cycles.Count == 0 ? "none" : "")}");
        foreach (var cy in cycles) Console.WriteLine("  " + cy);
        Console.WriteLine();
    }
}

sealed class Tally
{
    public int Matches, Wins, Losses, Draws, Merged, TimedOut, Guns, MissileKills, Crashes, FuelledCrashes, EmptyCrashes, MidAirs, Flameouts, Shots, Hits, Decoyed, Lost, Spent, FlaresUsed, Extensions, Extended, AtMerge;
    public int RingKills, FuelledRingKills, Decided, DecidedAtRingStart, DecidedAtRing23;
    public int RowSurvivors, ColSurvivors;
    public float Time, MergeTime, Fuel;
    /// <summary>s after the first merge within which a first kill counts as decided at the merge.</summary>
    public const float MergeWindow = 8f;
    public readonly Dictionary<string, int> CrashText = new Dictionary<string, int>();
    public readonly List<string> CrashLines = new List<string>();
    public float Rate => Wins + Losses == 0 ? 50f : 100f * Wins / (Wins + Losses);
    public float Pk => Shots == 0 ? 0f : 100f * Hits / Shots;
    /// <summary>Share of matches whose first kill came within the merge window of the first merge.</summary>
    public float AtMergePct => Matches == 0 ? 0f : 100f * AtMerge / Matches;

    public void Add(Tally o)
    {
        Matches += o.Matches; Wins += o.Wins; Losses += o.Losses; Draws += o.Draws; Merged += o.Merged; TimedOut += o.TimedOut;
        Guns += o.Guns; MissileKills += o.MissileKills; Crashes += o.Crashes; FuelledCrashes += o.FuelledCrashes; EmptyCrashes += o.EmptyCrashes; MidAirs += o.MidAirs; Flameouts += o.Flameouts; Shots += o.Shots; Hits += o.Hits;
        Decoyed += o.Decoyed; Lost += o.Lost; Spent += o.Spent; FlaresUsed += o.FlaresUsed; Extensions += o.Extensions; Extended += o.Extended; AtMerge += o.AtMerge;
        RingKills += o.RingKills; FuelledRingKills += o.FuelledRingKills; Decided += o.Decided; DecidedAtRingStart += o.DecidedAtRingStart; DecidedAtRing23 += o.DecidedAtRing23;
        RowSurvivors += o.RowSurvivors; ColSurvivors += o.ColSurvivors;
        Time += o.Time; MergeTime += o.MergeTime; Fuel += o.Fuel;
        foreach (var kv in o.CrashText) CrashText[kv.Key] = CrashText.GetValueOrDefault(kv.Key) + kv.Value;
        CrashLines.AddRange(o.CrashLines);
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
