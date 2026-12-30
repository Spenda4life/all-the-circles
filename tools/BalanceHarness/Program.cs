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
//       The two jets people fly, as many of each on both sides (a 1v1 is rate v radius, each side flying both in turn).
//       1. Team sizes 1v1 to 4v4: length, share decided at the first merge, how kills happen, missile hit rate, crashes.
//       2. Style matrix: bots allowed only some weapons or no defence, or flying without turning-fight tactics
//          (Classic), 1v1. Shows what each tool is worth.
//       3. Turning fights: 1v1 from a neutral pass (no head-on gun pass first), tactics against the classic bot and
//          the mirrors, with how many fights needed a stalemate extension.
//
//   dotnet run -c Release --project tools/BalanceHarness -- plans [matches] [sizes] [tuning.txt]
//       Strategy matrix: every team plan (sim/Plans.cs) against every other, at 2v2 and 4v4 (or e.g. "4").
//       Each cell is the row plan's share of decided matches. Looking for a cycle: A beats B beats C beats A.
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
//   dotnet run -c Release --project tools/BalanceHarness -- ffa [matches] [sizes]
//       Free-for-all (FreeForAllRun.cs): the game's own bot matches at each size (default 3, 5 and 8): how long they last, how
//       they end, how the kills come, and the share of wins by jet type against its share of the seats.
//
//   dotnet run -c Release --project tools/BalanceHarness -- modes [matches] [ffa|field] [sizes] [seed=N]
//       Hard bots against Medium in free-for-all and in attack and defend (ModesRun.cs)
//   dotnet run -c Release --project tools/BalanceHarness -- airfield [matches] [sizes] [easy|medium|hard]
//       Attack and defend (AirfieldRun.cs) on Hard bots unless told otherwise (default sizes 1, 2 and 4): the attackers' share
//       of the first rounds, how those end, what hit the base, crashes, and who wins the match of two rounds.
//
//   dotnet run -c Release --project tools/BalanceHarness -- levels [matches] [sizes]
//       Bot levels (LevelsRun.cs): Hard v Medium, Medium v Easy and Hard v Easy in the game's own matches (default sizes 1, 2
//       and 4), each seed flown twice with the sides swapped.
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
//   dotnet run -c Release --project tools/BalanceHarness -- defeats [folder] [tuning.txt]
//       what it takes to beat a missile with no flares: real jets fly breaks, beams, runs and dives, and each says how much
//       lock it beats, as five pictures in the folder (default defeats-out); about 10 s (Defeats.cs).
//
// Set CRASHES=1 to list crashes (with their seed; in the matrices, under their pairing).
// TRACE=seed plays only that seed in every pairing; with CRASHES=1 a crash then lists the jet's last 50 s, four lines a
// second (#71). TRACEAT=t (with TRACE) also prints every jet's exact state at t s of each match, to replay it in a SimTest.
//
// Machine-readable output (Report.cs):
//   ... -- [mode args] --json out.json        also write every table's numbers to out.json (same seeds: same file)
//   ... -- --compare before.json after.json   print what moved between two runs, as a Markdown table for a PR
//   ... -- [mode args] --determinism          run twice (default 2 matches) and fail unless the JSON is identical
//   ... -- simrun <spec> --determinism         fly the spec twice and fail unless the JSON is identical
//   ... -- balance 1000 [medium] [--out x.md]  the balance benchmark: wins, position gained, energy spent, in 2v2 and 1v1 (BalanceRun.cs)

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
bool jetsMode = argList.Count > 0 && argList[0] == "jets";
bool duelMode = argList.Count > 0 && argList[0] == "duel";
bool levelsMode = argList.Count > 0 && argList[0] == "levels";
bool ffaMode = argList.Count > 0 && argList[0] == "ffa";
bool modesMode = argList.Count > 0 && argList[0] == "modes";
bool airfieldMode = argList.Count > 0 && argList[0] == "airfield";
bool replayMode = argList.Count > 0 && argList[0] == "replay";
bool situationsMode = argList.Count > 0 && argList[0] == "situations";
bool balanceMode = argList.Count > 0 && argList[0] == "balance";
{
    float X(string n) => float.TryParse(Environment.GetEnvironmentVariable(n), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 1f;
    var r = AircraftDefs.RateJet.Frame; var q = AircraftDefs.RadiusJet.Frame; // trials: shares of today's numbers
    r.DryThrust *= X("X_T") * X("X_DRY"); r.BurnerThrust *= X("X_T") * X("X_AB"); r.InducedDrag *= X("X_K"); r.SuctionLost *= X("X_S"); r.BurnerBoost *= X("X_BOOST"); r.CD0 *= X("X_CD0");
    q.DryThrust *= X("Y_T"); q.BurnerThrust *= X("Y_T"); q.InducedDrag *= X("Y_K"); q.SuctionLost *= X("Y_S"); q.BurnerBoost *= X("Y_BOOST");
    Console.Error.WriteLine($"rate {r.DryThrust:0}/{r.BurnerThrust:0} K {r.InducedDrag:0.000} S {r.SuctionLost:0.00} boost {r.BurnerBoost:0.00}; radius {q.DryThrust:0}/{q.BurnerThrust:0} K {q.InducedDrag:0.000}");
}
if (argList.Count > 0 && argList[0] == "price") return EnergyPrice.Run();
BotLevels.Default = argList.Count > 0 && argList[0] == "plans" ? 1 : 2; // all balancing is on Hard bots (owner, 2026-12-24); the levels mode sets its own; plans: Medium, since Hard bots make their own
if (argList.Count > 1 && argList[0] == "simrun")
{
    int oi = argList.IndexOf("--out"), fi = argList.IndexOf("--fights");
    return SimRun.Run(argList[1], oi > 0 ? argList[oi + 1] : null, fi > 0 ? int.Parse(argList[fi + 1]) : null, determinism);
}
if (plansMode || jetsMode || duelMode || replayMode || situationsMode || ffaMode || levelsMode || airfieldMode || modesMode || balanceMode) argList.RemoveAt(0);
string balanceOut = null;
int outAt = argList.IndexOf("--out");
if (balanceMode && outAt >= 0)
{
    if (argList.Count < outAt + 2) { Console.Error.WriteLine("usage: --out report.md"); return 2; }
    balanceOut = argList[outAt + 1];
    argList.RemoveRange(outAt, 2);
}
bool debriefMode = replayMode && argList.Remove("--debrief");
if (replayMode && argList.Count > 0 && !int.TryParse(argList[0], out _) && !argList[0].StartsWith("--"))
    return debriefMode ? ReplayCheck.DebriefFile(argList[0], Terrain.Shared) : ReplayCheck.PlayFile(argList[0], Terrain.Shared);
string replaySave = null;
int saveAt = argList.IndexOf("--save");
if (replayMode && saveAt >= 0 && saveAt + 1 < argList.Count) { replaySave = argList[saveAt + 1]; argList.RemoveRange(saveAt, 2); }
string tuningFile = argList.FirstOrDefault(a => a.EndsWith(".txt"));
if (tuningFile != null) { argList.Remove(tuningFile); Tuning.Import(System.IO.File.ReadAllText(tuningFile)); Console.WriteLine($"{Tuning.ChangedCount} tuned values\n"); }
if (argList.Count > 0 && argList[0] == "defeats") return Defeats.Run(argList.Skip(1).ToList());
int matches = argList.Count > 0 && int.TryParse(argList[0], out var parsed) ? parsed : determinism ? 2 : 20;
var terrain = Terrain.Shared;
if (replayMode) return ReplayCheck.Run(argList.Count > 0 ? matches : 4, argList.Count > 1 ? int.Parse(argList[1]) : 4, terrain, replaySave);
var clock = System.Diagnostics.Stopwatch.StartNew();
bool showCrashes = Environment.GetEnvironmentVariable("CRASHES") != null;
int onlySeed = int.TryParse(Environment.GetEnvironmentVariable("TRACE"), out var traced) ? traced : 0;
float traceAt = float.TryParse(Environment.GetEnvironmentVariable("TRACEAT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tat) ? tat : -1f;
void PrintCrashes(Tally t) { foreach (var kv in t.CrashText) Console.WriteLine($"       crash: {kv.Value} x {kv.Key}"); foreach (var l in t.CrashLines) Console.WriteLine(l); }

Report report = TallyReport.Start(plansMode ? "plans" : jetsMode ? "jets" : duelMode ? "duel" : situationsMode ? "situations" : ffaMode ? "ffa" : levelsMode ? "levels" : airfieldMode ? "airfield" : modesMode ? "modes" : balanceMode ? "balance" : "standard", matches);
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
    else if (balanceMode) BalanceRun.Run(matches, argList.Contains("medium") ? 1 : 2, balanceOut, report);
    else if (levelsMode) LevelsRun.Run(matches, argList.Count > 1 ? argList[1].Split(',').Select(int.Parse).ToArray() : new[] { 1, 2, 4 }, terrain, report);
    else if (ffaMode) FreeForAllRun.Run(matches, argList.Count > 1 ? argList[1].Split(',').Select(int.Parse).ToArray() : new[] { 3, 5, 8 }, terrain, report);
    else if (modesMode) ModesRun.Run(matches, argList.Skip(1).ToArray(), terrain, report);
    else if (airfieldMode) AirfieldRun.Run(matches, argList.Skip(1).ToArray(), terrain, report);
    else if (duelMode) RunDuel(argList.Count > 1 ? argList[1] : "Full", argList.Count > 2 ? argList[2] : "Classic");
    else if (jetsMode) RunJetMatrix(argList.Count > 1 ? argList[1].Split(',').Select(int.Parse).ToArray() : new[] { 1, 2 },
        argList.Count > 2 ? argList[2].Split(',') : null);
    else if (plansMode) RunPlanMatrix(argList.Count > 1 ? argList[1].Split(',').Select(int.Parse).ToArray() : new[] { 2, 4 });
    else RunStandard();
}

// ------------------------------------------------------------------ one match

// The standard run flies the two jets people fly (owner, 2026-12-30), turn about along each team, the other way round on the
// other team, so a 1v1 is rate v radius. The other modes that come here stay on the base jet: their results are kept against it.
// Which team starts with the rate jet changes every two seeds, and the row's side every seed, so over four seeds each row flies both.
AircraftType[] JetsFor(int size, int team, int seed) =>
    Enumerable.Range(0, size).Select(i => plansMode || jetsMode || duelMode || situationsMode ? AircraftType.Base : (i + team + (seed - 1) / 2) % 2 == 0 ? AircraftType.RateJet : AircraftType.RadiusJet).ToArray();

Tally Play(int size, int n, Action<World, bool> setup, Func<int, World> create = null)
{
    var results = new Tally[n];
    Parallel.For(0, n, i =>
    {
        int seed = i + 1;
        if (onlySeed > 0 && seed != onlySeed) { results[i] = new Tally(); return; }
        bool swap = seed % 2 == 0; // alternate which side is "row" so spawn order cancels out
        var w = create != null ? create(seed) : World.CreateMatch(JetsFor(size, 0, seed), JetsFor(size, 1, seed), seed * 7919, terrain);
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
                Console.WriteLine($"DUMP seed={seed} t={w.Time:R} id={c.Id} team={c.Team} p={c.Position.X:R}f, {c.Position.Y:R}f, {c.Position.Z:R}f v={c.Velocity.X:R}f, {c.Velocity.Y:R}f, {c.Velocity.Z:R}f q={c.Rotation.X:R}f, {c.Rotation.Y:R}f, {c.Rotation.Z:R}f, {c.Rotation.W:R}f wing={c.Body.Frame.WingArea} mass={c.Body.Frame.EmptyMass} ind={c.Body.Frame.InducedDrag} msl={c.Missiles} maxg={c.Body.Fbw.MaxG} h={c.Altitude - w.Surface(c.Position):0} spd={c.Speed:0}");
        if (traceOn && (int)(w.Time / SimConfig.Dt) % 15 == 0)
            for (int i = 0; i < w.Aircraft.Count; i++)
            {
                var c = w.Aircraft[i];
                if (!c.Alive) continue;
                trace[i].Add($"    t={w.Time:0.0} h={c.Altitude - w.Surface(c.Position):0} alt={c.Altitude:0} v={c.Speed:0} vy={c.Velocity.Y:0} fwdY={c.Forward.Y:0.00} upY={c.Up.Y:0.00} g={c.LoadFactor:0.0} a={c.Body.Alpha * 57.3f:0} p={c.Input.Pitch:0.00} r={c.Input.Roll:0.00} thr={c.Input.Throttle:0.0} extending={(c.Pilot as BotBrain)?.Extending == true} lock={c.Incoming != null}");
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
                    if (e.Text == "flared off" || e.Text == "shaken off") t.Decoyed++; // the lock taken to zero (the column keeps its name)
                    else if (e.Text == "lost the target") t.Lost++;
                    else t.Spent++;
                    break;
                case SimEventType.Kill:
                    if (firstKill < 0f) firstKill = w.Time;
                    if (e.ActorId < 0 && e.Text.Contains("collided with")) t.MidAirs++; // a jet killed in a mid-air
                    else if (e.ActorId < 0 && w.Get(e.TargetId)?.DeathCause == World.SamKill)
                    {
                        // Killed by a SAM site.
                        t.RingKills++;
                        if (showCrashes) t.CrashLines.Add($"  ring seed={seed} t={w.Time:0}");
                    }
                    else if (e.ActorId < 0)
                    {
                        var c = w.Get(e.TargetId);
                        // A jet that hits the ground is a bot bug.
                        t.Crashes++;
                        string why = e.Text;
                        t.CrashText[why] = t.CrashText.GetValueOrDefault(why) + 1;
                        if (showCrashes)
                        {
                            if (traceOn) t.CrashLines.AddRange(trace[w.Aircraft.IndexOf(c)]);
                            t.CrashLines.Add($"  crash seed={seed} t={w.Time:0} v={c.Speed:0} best={c.BestTurnSpeed:0} fwdY={c.Forward.Y:0.00} upY={c.Up.Y:0.00} g={c.LoadFactor:0.0} lock={(c.Incoming != null)} pitch={c.Input.Pitch:0.00} roll={c.Input.Roll:0.00} thr={c.Input.Throttle:0.0} alpha={c.Body.Alpha * 57.3f:0} extending={(c.Pilot as BotBrain)?.Extending == true}");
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
    int winner = w.Winner;
    if (swap && winner >= 0) winner = 1 - winner;
    if (winner == 0) t.Wins++; else if (winner == 1) t.Losses++; else t.Draws++;
    // Decided matches still running when a SAM site first comes up close in, and when the middle has one.
    if (winner >= 0)
    {
        t.Decided++;
        if (w.Time >= SimConfig.SamFirst[2]) t.DecidedAtSamStart++;
        if (SamSites.Used(w) && w.Time >= SamSites.HuntTime(w)) t.DecidedAtSamStop++;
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
    Console.WriteLine("size   secs  merge  at merge  timeout   gun  msl  crash  midair  shots  hits  pk    decoyed lost spent  flares  extends  ring");
    foreach (int size in new[] { 1, 2, 4 })
    {
        var t = Play(size, matches, (w, swap) => { });
        report.Add("sizes", $"{size}v{size}", t);
        Console.WriteLine($"{size}v{size}  {t.Time / t.Matches,5:0}  {(t.Merged > 0 ? t.MergeTime / t.Merged : 0),5:0}  {t.AtMergePct,7:0}%  {t.TimedOut,7}  {t.Guns,4} {t.MissileKills,4}  {t.Crashes,5}  {t.MidAirs,6}  {t.Shots,5} {t.Hits,5}  {t.Pk,3:0}%  {t.Decoyed,7} {t.Lost,4} {t.Spent,5}  {t.FlaresUsed / (float)t.Matches,6:0}  {t.Extensions,7}  {t.RingKills,4}");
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
    Console.WriteLine($"\nstyle matrix crashes: {matrix.Crashes}; killed by the SAMs: {matrix.RingKills}; jets lost in mid-airs: {matrix.MidAirs}; stalemate extensions: {matrix.Extensions} in {matrix.Matches} matches; first kill within {Tally.MergeWindow:0} s of the first merge: {matrix.AtMergePct:0}%");
    report.Add("styles 1v1", "all", matrix);
    PrintCrashes(matrix);

    // Turning fights: two jets just past a neutral merge, no head-on pass to decide it. Tactics against the classic bot,
    // then the mirrors, to see whether the fights end in a kill or need a stalemate extension.
    Console.WriteLine($"\nTURNING FIGHTS, 1v1 from a neutral pass ({matches * 4} matches each)\n");
    Console.WriteLine("matchup              row w/l/d (win %)  secs  timeout   gun  msl  crash  midair  extends  fights extended");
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
        Console.WriteLine($"{r.Name + " v " + c.Name,-19} {$"{t.Wins}/{t.Losses}/{t.Draws} ({t.Rate:0}%)",18}  {t.Time / t.Matches,4:0}  {t.TimedOut,7}  {t.Guns,4} {t.MissileKills,4}  {t.Crashes,5}  {t.MidAirs,6}  {t.Extensions,7}  {t.Extended,6} ({100f * t.Extended / t.Matches:0}%)");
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
        w.Spawn(JetsFor(1, team, seed)[0], team, new System.Numerics.Vector3(side * lateral * 0.5f, alt + r.Range(-300f, 300f), 0f),
            new System.Numerics.Vector3(0f, 0f, -side), r.Range(170f, 240f), new BotBrain(r.NextUInt().GetHashCode()));
    }
    Sensors.Update(w);
    return w;
}

void RunPlanMatrix(int[] sizes)
{
    var all = Plans.All;
    RunMatrix("PLANS", all.Select(p => p.Name).ToArray(), sizes, (w, team, i) => all[i].Assign(w, team));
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
        Console.WriteLine($"\n{"plan",-11} {"secs",5} {"timeout",8} {"gun",5} {"msl",5} {"crash",6} {"pk",5} {"ring",5}");
        for (int p = 0; p < plans.Length; p++)
        {
            var sum = new Tally();
            for (int q = 0; q < plans.Length; q++) sum.Add(p <= q ? cells[p, q] : cells[q, p].Flipped());
            report.Add($"{title} {size}v{size}", $"{plans[p].Name} all", sum);
            Console.WriteLine($"{plans[p].Name,-11} {sum.Time / sum.Matches,5:0} {sum.TimedOut,8} {sum.Guns,5} {sum.MissileKills,5} {sum.Crashes,6} {sum.Pk,4:0}% {sum.RingKills,5}");
        }
        {
            // The whole matrix once (each pairing once): ring kills, timeouts and how late decided matches ran (#113).
            var all = new Tally();
            for (int r = 0; r < plans.Length; r++) for (int c = r; c < plans.Length; c++) all.Add(cells[r, c]);
            report.Add($"{title} {size}v{size}", "all pairings", all);
            float Pct(int n) => all.Decided == 0 ? 0f : 100f * n / all.Decided;
            Console.WriteLine($"all pairings: {all.TimedOut} timeouts in {all.Matches}; killed by the SAMs {all.RingKills}; " +
                $"decided matches still running when the first SAM site comes up within 15 NM of the middle ({SimConfig.SamFirst[2]:0} s) {Pct(all.DecidedAtSamStart):0}%, when the last one is up {Pct(all.DecidedAtSamStop):0}%");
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
    public int Matches, Wins, Losses, Draws, Merged, TimedOut, Guns, MissileKills, Crashes, MidAirs, Shots, Hits, Decoyed, Lost, Spent, FlaresUsed, Extensions, Extended, AtMerge;
    public int RingKills, Decided, DecidedAtSamStart, DecidedAtSamStop;
    public int RowSurvivors, ColSurvivors;
    public float Time, MergeTime;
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
        Guns += o.Guns; MissileKills += o.MissileKills; Crashes += o.Crashes; MidAirs += o.MidAirs; Shots += o.Shots; Hits += o.Hits;
        Decoyed += o.Decoyed; Lost += o.Lost; Spent += o.Spent; FlaresUsed += o.FlaresUsed; Extensions += o.Extensions; Extended += o.Extended; AtMerge += o.AtMerge;
        RingKills += o.RingKills; Decided += o.Decided; DecidedAtSamStart += o.DecidedAtSamStart; DecidedAtSamStop += o.DecidedAtSamStop;
        RowSurvivors += o.RowSurvivors; ColSurvivors += o.ColSurvivors;
        Time += o.Time; MergeTime += o.MergeTime;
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
