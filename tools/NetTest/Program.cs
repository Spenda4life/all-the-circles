using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

// Network test, step 1: whole 1v1 matches through simulated links. An authoritative server and one client per jet; each
// client's bot flies from its own copy of the world, fed by snapshots that arrive late (or not at all).
//   dotnet run -c Release --project tools/NetTest [-- matches-per-link [team-size]]
// Per link: match length and kills, how long an input takes to reach the server (and to come back in a snapshot), how far
// the client's picture of every jet is from the server's (as received, and dead-reckoned along its velocity), and traffic.

int matches = args.Length > 0 && int.TryParse(args[0], out var m) ? m : 4;
int size = args.Length > 1 && int.TryParse(args[1], out var s) ? s : 1;
var terrain = Terrain.Shared;
var clock = System.Diagnostics.Stopwatch.StartNew();
const float Loss = 0.02f;

static float Pct(List<float> xs, float p)
{
    if (xs.Count == 0) return 0f;
    var sorted = xs.OrderBy(x => x).ToList();
    return sorted[Math.Min(sorted.Count - 1, (int)(p * sorted.Count))];
}

static float Mean(List<float> xs) => xs.Count == 0 ? 0f : xs.Average();

Console.WriteLine($"NETWORK TEST ({size}v{size}, {matches} matches per link, snapshots at {SimConfig.TickRate / SimConfig.SnapshotInterval:0} Hz, {Loss:P0} loss each way)\n");

// Local reference: the same seeds with no network at all.
{
    float secs = 0f; int gun = 0, msl = 0, crash = 0;
    var types = new AircraftType[size];
    for (int i = 1; i <= matches; i++)
    {
        var w = World.CreateMatch(types, types, i * 7919, terrain);
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
                if (e.Type == SimEventType.Kill) { if (e.ActorId < 0) crash++; else if (e.Text.EndsWith("guns")) gun++; else msl++; }
            w.Events.Clear();
        }
        secs += w.Time;
    }
    Console.WriteLine($"local (no link)       secs {secs / matches,4:0}   kills gun {gun} msl {msl} crash {crash}\n");
}

Console.WriteLine("one-way  jitter |  secs  gun msl crash | input delay ms  round trip ms | position error m   dead-reckoned m | down KB/s  up B/s  stale");
Console.WriteLine("                |                      |  mean    max      mean        |  mean    p95         mean    p95   |  per client");
foreach (float latency in new[] { 0f, 0.1f, 0.25f })
{
    float jitter = latency * 0.1f;
    var delays = new List<float>(); var trips = new List<float>(); var err = new List<float>(); var dead = new List<float>();
    float secs = 0f; int gun = 0, msl = 0, crash = 0, stale = 0;
    long down = 0, up = 0;
    for (int i = 1; i <= matches; i++)
    {
        var nm = new NetMatch(size, i * 7919, latency, jitter, Loss, terrain);
        nm.Run();
        secs += nm.Server.Time;
        gun += nm.GunKills; msl += nm.MissileKills; crash += nm.Crashes;
        delays.AddRange(nm.InputDelays);
        if (Environment.GetEnvironmentVariable("CRASHES") != null) foreach (var c in nm.CrashCauses) Console.WriteLine($"  crash ({latency * 1000f:0} ms, seed {i * 7919}): {c}");
        foreach (var c in nm.Clients)
        {
            trips.AddRange(c.RoundTrips);
            down += c.Down.BytesSent; up += c.Up.BytesSent;
            stale += c.StaleSnapshots;
        }
        err.AddRange(nm.PositionError);
        dead.AddRange(nm.ExtrapolatedError);
    }
    float clientSecs = secs * size * 2f;
    Console.WriteLine($"{latency * 1000f,5:0} ms {jitter * 1000f,4:0} ms | {secs / matches,5:0} {gun,4} {msl,3} {crash,5} | {Mean(delays) * 1000f,5:0} {delays.DefaultIfEmpty().Max() * 1000f,6:0}  {Mean(trips) * 1000f,9:0}        | {Mean(err),5:0} {Pct(err, 0.95f),6:0}      {Mean(dead),6:0} {Pct(dead, 0.95f),6:0}   | {down / clientSecs / 1024f,7:0.0} {up / clientSecs,7:0} {stale,6}");
}
Console.WriteLine($"\n{clock.Elapsed.TotalSeconds:0} s");
