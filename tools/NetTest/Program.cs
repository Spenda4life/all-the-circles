using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

// Network test: whole matches through simulated links. An authoritative server and one client per jet; each client's bot
// flies from its own copy of the world, fed by snapshots that arrive late (or not at all).
//   dotnet run -c Release --project tools/NetTest [-- matches-per-link [team-size]]
// Per link, with client prediction and interpolation (step 2): match length and kills, how long an input takes to reach the
// server (and to come back in a snapshot), how far each snapshot moves the client's predicted jet (correction), how far the
// other jets are from where the server had them at the moment they are shown (interpolation error) and from where they are
// now, and traffic (with the size of a snapshot, mean and largest: each client gets its own, under NetConfig.MaxDatagram).
// Gun hits and kills per match, with lag compensation (step 3: the server hit-tests each round against the other jets as its
// shooter saw them) and without, against the same seeds with no network. Each link is also run
// without prediction (step 1: the newest snapshot as it is), for its crashes.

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

static float Per100(int hits, int rounds) => rounds == 0 ? 0f : 100f * hits / rounds;
static int Rounds(World w) => w.Aircraft.Sum(a => a.RoundsFired);

static float Mean(List<float> xs) => xs.Count == 0 ? 0f : xs.Average();

Console.WriteLine($"NETWORK TEST ({size}v{size}, {matches} matches per link, snapshots at {SimConfig.TickRate / SimConfig.SnapshotInterval:0} Hz, {Loss:P0} loss each way, others shown {SimConfig.InterpolationDelay * 1000f:0} ms behind)\n");

// Local reference: the same seeds with no network at all.
{
    float secs = 0f; int gun = 0, msl = 0, crash = 0, hits = 0, rounds = 0;
    var types = new AircraftType[size];
    for (int i = 1; i <= matches; i++)
    {
        var w = World.CreateMatch(types, types, i * 7919, terrain);
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
                if (e.Type == SimEventType.GunHit) hits++;
                else if (e.Type == SimEventType.Kill) { if (e.ActorId < 0) crash++; else if (e.Text.EndsWith("guns")) gun++; else msl++; }
            w.Events.Clear();
        }
        secs += w.Time;
        foreach (var a in w.Aircraft) rounds += a.RoundsFired;
    }
    Console.WriteLine($"local (no link)       secs {secs / matches,4:0}   kills gun {gun} msl {msl} crash {crash}   gun hits per match {(float)hits / matches:0.0}, per 100 rounds {Per100(hits, rounds):0.0}\n");
}

Console.WriteLine("one-way  jitter |  secs  gun msl crash | gun hits/match  per 100 rds  gun kills | crash w/o | input delay ms  round trip | correction m        | other jets m: interp.   behind now | down KB/s  up B/s  stale | snapshot B");
Console.WriteLine("                |   with prediction    |  comp.  none   comp.  none     none    | predict.  |  mean    max      mean    |  mean   p95    max  |      mean   p95          mean      |  per client              | mean   max");
foreach (float latency in new[] { 0f, 0.1f, 0.15f, 0.25f })
{
    float jitter = latency * 0.1f;
    var delays = new List<float>(); var trips = new List<float>(); var fix = new List<float>(); var interp = new List<float>(); var behind = new List<float>();
    float secs = 0f; int gun = 0, msl = 0, crash = 0, crashBefore = 0, stale = 0, hits = 0, hitsNoComp = 0, gunNoComp = 0, rounds = 0, roundsNoComp = 0;
    long down = 0, up = 0;
    var sizes = new List<int>();
    for (int i = 1; i <= matches; i++)
    {
        var before = new NetMatch(size, i * 7919, latency, jitter, Loss, terrain, predict: false);
        before.Run();
        crashBefore += before.Crashes;

        var noComp = new NetMatch(size, i * 7919, latency, jitter, Loss, terrain, lagCompensation: false);
        noComp.Run();
        hitsNoComp += noComp.GunHits; gunNoComp += noComp.GunKills; roundsNoComp += Rounds(noComp.Server);

        var nm = new NetMatch(size, i * 7919, latency, jitter, Loss, terrain);
        nm.Run();
        secs += nm.Server.Time;
        gun += nm.GunKills; hits += nm.GunHits; rounds += Rounds(nm.Server); msl += nm.MissileKills; crash += nm.Crashes;
        delays.AddRange(nm.InputDelays);
        if (Environment.GetEnvironmentVariable("CRASHES") != null) foreach (var c in nm.CrashCauses) Console.WriteLine($"  crash ({latency * 1000f:0} ms, seed {i * 7919}): {c}");
        foreach (var c in nm.Clients)
        {
            trips.AddRange(c.RoundTrips);
            down += c.Down.BytesSent; up += c.Up.BytesSent;
            stale += c.StaleSnapshots;
        }
        sizes.AddRange(nm.SnapshotBytes);
        fix.AddRange(nm.Corrections);
        interp.AddRange(nm.InterpolationError);
        behind.AddRange(nm.PositionError);
    }
    float clientSecs = secs * size * 2f;
    Console.WriteLine($"{latency * 1000f,5:0} ms {jitter * 1000f,4:0} ms | {secs / matches,5:0} {gun,4} {msl,3} {crash,5} | {(float)hits / matches,5:0.0} {(float)hitsNoComp / matches,5:0.0}  {Per100(hits, rounds),5:0.0} {Per100(hitsNoComp, roundsNoComp),5:0.0}    {gunNoComp,5}    | {crashBefore,6}    | {Mean(delays) * 1000f,5:0} {delays.DefaultIfEmpty().Max() * 1000f,6:0}  {Mean(trips) * 1000f,8:0}    | {Mean(fix),5:0.0} {Pct(fix, 0.95f),5:0.0} {fix.DefaultIfEmpty().Max(),6:0.0} |      {Mean(interp),5:0.00} {Pct(interp, 0.95f),5:0.00}        {Mean(behind),6:0}      | {down / clientSecs / 1024f,7:0.0} {up / clientSecs,7:0} {stale,6} | {sizes.DefaultIfEmpty().Average(),5:0} {sizes.DefaultIfEmpty().Max(),5}");
}
Console.WriteLine($"\n{clock.Elapsed.TotalSeconds:0} s");
