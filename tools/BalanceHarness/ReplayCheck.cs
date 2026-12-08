using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

/// <summary>
/// Replay check (issue #65): records seeded bot matches (sim/Replay.cs), saves each to bytes and loads it back, plays it
/// with no bot brains, and fails unless the state hash matches the recorded match on every tick. Prints the sizes.
/// </summary>
static class ReplayCheck
{
    public static int Run(int matches, int size, Terrain terrain)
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
                Seed = k * 7919, TeamSize = size, Tuning = Tuning.ExportShared(),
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
