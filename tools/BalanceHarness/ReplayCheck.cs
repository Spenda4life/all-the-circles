using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

/// <summary>
/// Replay check (issue #65): records seeded bot matches (sim/Replay.cs), saves each to bytes and loads it back, plays it
/// with no bot brains, and fails unless the state hash matches the recorded match on every tick. Prints the sizes.
/// <see cref="PlayFile"/> (issue #94) plays one saved file, such as a play-test's, and prints what happened in it.
/// </summary>
static class ReplayCheck
{
    /// <summary>
    /// Plays a replay file: its build beside ours, its own shared tuning put in place, every checkpoint compared, then the
    /// match's events. 0: every checkpoint held; 1: one differed (the whole playback still prints); 2: refused.
    /// </summary>
    public static int PlayFile(string path, Terrain terrain)
    {
        Replay replay;
        try { replay = Replay.FromBytes(System.IO.File.ReadAllBytes(path)); }
        catch (ReplayException e) { Console.WriteLine($"REFUSED: {e.Message}"); return 2; }
        catch (System.IO.IOException e) { Console.WriteLine($"REFUSED: can't read {path}: {e.Message}"); return 2; }

        var s = replay.Start;
        Console.WriteLine($"REPLAY {path}");
        Console.WriteLine($"recorded by build {replay.Commit} (protocol {replay.Protocol}); this harness is {BuildInfo.Commit} (protocol {NetConfig.ProtocolVersion})");
        if (replay.Commit != BuildInfo.Commit)
            Console.WriteLine("WARNING: another build. Playback is same-build only: check out that commit to trust the result.");
        Console.WriteLine($"match: seed {s.Seed}, {s.SizeName}, plans {PlanName(s.Plan[0])} / {PlanName(s.Plan[1])}, {replay.Ticks} ticks ({replay.Ticks / SimConfig.TickRate:0.0} s)" +
                          (replay.LagCompensation ? ", recorded on an online host" : ""));
        foreach (var h in s.Humans) Console.WriteLine($"  person: {h.Name} flies jet {h.Slot} ({AircraftDefs.Get(h.Jet).Name})");
        Console.WriteLine("shared tuning: " + (string.IsNullOrEmpty(s.Tuning) ? "(all defaults)" : s.Tuning.TrimEnd('\n').Replace('\n', ';')));

        replay.UseItsTuning();
        Replay.Playback p;
        try { p = replay.Play(terrain); }
        catch (ReplayException e) { Console.WriteLine($"REFUSED: {e.Message}"); return 2; }

        Console.WriteLine();
        Console.WriteLine(p.Held ? $"checkpoints: all {p.Compared} held (one a second)"
                                 : $"checkpoints: DIVERGED at second {p.FirstDiverged} (tick {p.FirstDiverged * Replay.CheckpointTicks}); {p.FirstDiverged} held before it, {p.Compared} compared");
        Console.WriteLine();
        Console.WriteLine("events:");
        foreach (var (tick, e) in p.Events)
        {
            string who = e.ActorId >= 0 && e.ActorId < replay.Names.Count ? replay.Names[e.ActorId] : "";
            Console.WriteLine($"  tick {tick,6}  {tick / SimConfig.TickRate,7:0.00} s  {e.Type,-16} {(string.IsNullOrEmpty(e.Text) ? who : e.Text)}");
        }
        Console.WriteLine();
        Console.WriteLine(p.Held ? "OK: the playback is the recorded match" : "FAILED: the playback parted from the recorded match");
        return p.Held ? 0 : 1;
    }

    /// <summary>
    /// Builds a replay file's debrief (issue #136) and prints its event list, then each jet's peaks and what the tracks take
    /// in memory. 0: built and the playback held; 1: built but it diverged; 2: refused (another build, other tuning, bad bytes).
    /// </summary>
    public static int DebriefFile(string path, Terrain terrain)
    {
        Replay replay;
        try { replay = Replay.FromBytes(System.IO.File.ReadAllBytes(path)); }
        catch (ReplayException e) { Console.WriteLine($"REFUSED: {e.Message}"); return 2; }
        catch (System.IO.IOException e) { Console.WriteLine($"REFUSED: can't read {path}: {e.Message}"); return 2; }
        replay.UseItsTuning();
        if (!Debrief.TryBuild(replay, terrain, out var d, out string error)) { Console.WriteLine($"REFUSED: {error}"); return 2; }
        PrintDebrief(d, path);
        return d.Held ? 0 : 1;
    }

    public static void PrintDebrief(Debrief d, string title)
    {
        Console.WriteLine($"DEBRIEF {title}: {d.Duration:0.0} s, {d.Jets.Count} jets, " +
                          World.WinnerText(d.FreeForAll, d.Winner, id => d.Jets[id].Name) + (d.Held ? "" : " (the playback DIVERGED: later lines are not the match)"));
        Console.WriteLine();
        foreach (var e in d.Events)
            Console.WriteLine($"  {e.Time,7:0.00} s  {e.Kind,-15} {e.Text}");
        Console.WriteLine();
        Console.WriteLine("jet                    team  samples  down at   top speed  top g  min height  max energy");
        foreach (var j in d.Jets)
        {
            float speed = 0, g = 0, low = float.MaxValue, energy = 0;
            foreach (var s in j.Samples) { speed = Math.Max(speed, s.Speed); g = Math.Max(g, s.G); low = Math.Min(low, s.Height); energy = Math.Max(energy, s.Energy); }
            string down = j.DeathTick < 0 ? "-" : $"{j.DeathTick / SimConfig.TickRate:0.0} s";
            Console.WriteLine($"{j.Name,-22} {(d.FreeForAll ? "-" : World.TeamName(j.Team)),-5} {j.Samples.Count,7}  {down,8}  {speed,6:0} m/s  {g,5:0.0}  {low,8:0} m  {energy,8:0} m");
        }
        Console.WriteLine($"\nmissile tracks: {d.MissileTracks.Count}; samples take {d.SampleBytes / 1024.0:0} KB ({Debrief.SampleTicks} ticks apart)");
    }

    static string PlanName(int i) => i >= 0 && i < Plans.All.Count ? Plans.All[i].Name : "people";

    public static int Run(int matches, int size, Terrain terrain, string saveDir = null)
    {
        Console.WriteLine($"REPLAY CHECK ({size}v{size}, {matches} matches: record, save, load, play back, compare the state hash every tick)\n");
        Console.WriteLine("seed     plans            ticks   secs  missiles kills |    bytes  per jet-minute | playback");
        int failed = 0;
        long bytesTotal = 0, jetTicksTotal = 0;
        var plans = Plans.All;
        for (int k = 1; k <= matches; k++)
        {
            var start = new MatchStart
            {
                Seed = k * 7919, TeamSize = size, Tuning = Tuning.ShareForMatch(),
                Plan = new[] { k % plans.Count, (3 * k + 1) % plans.Count },
            };
            var w = MatchSetup.Create(start, terrain);
            var rec = new ReplayRecorder(start, w);
            var recorded = new List<ulong> { StateHash.Of(w) };
            int shots = 0, kills = 0;
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                rec.Capture();
                recorded.Add(StateHash.Of(w));
                foreach (var e in w.Events)
                    if (e.Type == SimEventType.MissileLaunched) shots++;
                    else if (e.Type == SimEventType.Kill) kills++;
                w.Events.Clear();
            }

            byte[] bytes = rec.Replay.ToBytes();
            if (saveDir != null)
            {
                System.IO.Directory.CreateDirectory(saveDir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(saveDir, $"seed{start.Seed}-{size}v{size}.atcr"), bytes);
            }
            string result;
            try
            {
                var replay = Replay.FromBytes(bytes);
                var p = replay.Build(terrain);
                var played = new List<ulong> { StateHash.Of(p) };
                for (int i = 0; i < replay.Ticks && p.State == MatchState.Running; i++)
                {
                    p.Tick(SimConfig.Dt);
                    played.Add(StateHash.Of(p));
                    p.Events.Clear();
                }
                int at = -1;
                for (int i = 0; i < Math.Min(recorded.Count, played.Count) && at < 0; i++) if (recorded[i] != played[i]) at = i;
                if (at < 0 && recorded.Count != played.Count) at = Math.Min(recorded.Count, played.Count);
                result = at < 0 ? "identical" : $"DIVERGED at tick {at} ({at / SimConfig.TickRate:0.00} s)";
                if (at >= 0) failed++;
            }
            catch (ReplayException e)
            {
                result = "REFUSED: " + e.Message;
                failed++;
            }

            long jetTicks = rec.Replay.Inputs.Sum(j => (long)j.Count);
            bytesTotal += bytes.Length;
            jetTicksTotal += jetTicks;
            string planNames = $"{plans[start.Plan[0]].Name} v {plans[start.Plan[1]].Name}";
            Console.WriteLine($"{start.Seed,-8} {planNames,-16} {rec.Replay.Ticks,6} {w.Time,6:0} {shots,9} {kills,5} | {bytes.Length,8} {PerJetMinute(bytes.Length, jetTicks),15:0} | {result}");
        }
        Console.WriteLine($"\nall: {bytesTotal} bytes, {PerJetMinute(bytesTotal, jetTicksTotal):0} bytes per jet per minute of flying; " +
                          (failed == 0 ? "every playback identical" : $"{failed} of {matches} playbacks FAILED"));
        return failed == 0 ? 0 : 1;
    }

    static double PerJetMinute(long bytes, long jetTicks) => jetTicks == 0 ? 0 : bytes / (jetTicks / (60.0 * SimConfig.TickRate));
}
