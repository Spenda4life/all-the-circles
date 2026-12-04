using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;

// Bot-vs-bot fights to check the counter loop.
//   dotnet run -c Release --project tools/BalanceHarness [-- fights-per-pairing]
// 1. Verb matrix: the same jet flown by bots that only know one verb. This is the core triangle.
// 2. Jet matrix: full bots, different jets.
// 3. Team fights, as a sanity check on pacing.

// Optional second argument: a tuning.txt saved by the dev menu, to test someone's own numbers.
if (args.Length > 1) { Tuning.Import(System.IO.File.ReadAllText(args[1])); Console.WriteLine($"{Tuning.ChangedCount} tuned values\n"); }
int fights = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 40;

int Band(float q) => q < 0.35f ? 0 : q < 0.6f ? 1 : 2; // as the HUD: poor, fair, good

Tally Play(AircraftType[] t0, AircraftType[] t1, BotStyle s0, BotStyle s1, int n)
{
    var t = new Tally();
    for (int seed = 1; seed <= n; seed++)
    {
        bool swap = seed % 2 == 0; // alternate sides so spawn order cancels out
        var w = World.CreateMatch(swap ? t1 : t0, swap ? t0 : t1, seed * 7919);
        foreach (var a in w.Aircraft)
            ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? s0 : s1;
        float merged = -1f, circling = 0f;
        var seen = new HashSet<int>(); var live = new List<int>(); var quality = new Dictionary<int, float>(); int lastGone = -1;
        bool shotDown = false; // a fight nobody won with a weapon (fuel ran out) is a draw here
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var a in w.Aircraft)
                foreach (var b in w.Aircraft)
                    if (a.Alive && b.Alive && a.Team == 0 && b.Team == 1)
                    {
                        float d = System.Numerics.Vector3.Distance(a.Position, b.Position);
                        if (d < 1000f && merged < 0f) merged = w.Time;
                        if (d < 1500f && a.TurnRate > 0.6f * FlightModel.MaxTurnRate(a.Def, a.Speed) && b.TurnRate > 0.6f * FlightModel.MaxTurnRate(b.Def, b.Speed))
                            circling += SimConfig.Dt;
                    }
            foreach (var m in w.Missiles)
                if (seen.Add(m.Id)) { quality[m.Id] = m.Quality; t.Shots[Band(m.Quality)]++; }
            foreach (var id in live) if (!w.Missiles.Exists(m => m.Id == id)) lastGone = id;
            live.Clear(); foreach (var m in w.Missiles) live.Add(m.Id);
            foreach (var e in w.Events)
                if (e.Type == SimEventType.MissileHit) t.Hits[Band(quality[lastGone])]++;
            foreach (var e in w.Events)
                if (e.Type == SimEventType.Kill)
                {
                    if (e.ActorId < 0) t.Crashes++;
                    else shotDown = true;
                    if (e.ActorId < 0) continue;
                    if (merged < 0f) t.PreMerge++;
                    if (e.Text.EndsWith("guns")) t.Guns++;
                    else t.MissileKills++;
                }
            w.Events.Clear();
        }
        t.Time += w.Time;
        if (merged >= 0f) t.Merged++;
        t.Circling += circling;
        t.Longest = Math.Max(t.Longest, w.Time);
        t.Fuel += w.Aircraft.Average(a => a.FuelFraction);
        int winner = w.Winner;
        if (swap && winner >= 0) winner = 1 - winner;
        if (!shotDown) winner = -1;
        if (winner == 0) t.Wins++; else if (winner == 1) t.Losses++; else t.Draws++;
    }
    return t;
}

var all = new Tally();
int played = 0;

void Matrix<T>(string title, T[] items, Func<T, string> name, Func<T, T, Tally> play)
{
    Console.WriteLine($"{title}: row wins/losses/draws (decided win %)\n");
    Console.WriteLine("".PadRight(13) + string.Concat(items.Select(i => name(i).PadLeft(20))));
    foreach (var r in items)
    {
        Console.Write(name(r).PadRight(13));
        foreach (var c in items)
        {
            if (Equals(r, c)) { Console.Write("-".PadLeft(20)); continue; }
            var t = play(r, c);
            Console.Write($"{t.Wins}/{t.Losses}/{t.Draws} ({t.Rate:0}%)".PadLeft(20));
        }
        Console.WriteLine();
    }
    Console.WriteLine();
}

// ---- SETUPS: equal bots, unequal starts. Does the approach decide the fight? A = the jet with the advantage.
// Everyone starts at 8 km unless noted, B flying north at 4,000 m.
(string, Func<int, System.Numerics.Vector3>, float, float, int)[] setups =
{
    // name, A's position, A's heading (degrees, 0 = north), A's speed x cruise, how many As
    ("Neutral head-on", _ => new(0, 4000, 9000), 180, 1f, 1),
    ("3,000 m higher", _ => new(0, 7000, 9000), 180, 1f, 1),
    ("Fast (1.8x cruise)", _ => new(0, 4000, 9000), 180, 1.8f, 1),
    ("On the flank", _ => new(8000, 4000, 2000), 270, 1f, 1),
    ("On the tail, 5 km", _ => new(0, 4000, -5000), 0, 1f, 1),
    ("Low, 500 m, tail", _ => new(0, 500, -5000), 0, 1f, 1),
    ("Two on one", i => new(i == 0 ? -1500 : 1500, 4000, 9000), 180, 1f, 2),
};

Tally Setup((string name, Func<int, System.Numerics.Vector3> pos, float heading, float speed, int count) s, AircraftType a, AircraftType b, int n)
{
    var t = new Tally();
    for (int seed = 1; seed <= n; seed++)
    {
        bool swap = seed % 2 == 0;
        var w = new World(seed * 7919);
        var rng = new SimRandom(seed * 104729);
        void Spawn(int team, AircraftType type, System.Numerics.Vector3 p, float deg, float x)
        {
            float jit = rng.Range(-300f, 300f);
            w.Spawn(type, team, p + new System.Numerics.Vector3(jit, 0, 0), SimMath.Yaw(SimMath.Forward, deg * SimMath.Deg2Rad), AircraftDefs.Get(type).CruiseSpeed * x, new BotBrain(rng.NextUInt().GetHashCode()));
        }
        int ta = swap ? 1 : 0;
        if (swap) Spawn(1 - ta, b, new(0, 4000, 0), 0, 1f);
        for (int i = 0; i < s.count; i++) Spawn(ta, a, s.pos(i), s.heading, s.speed);
        if (!swap) Spawn(1 - ta, b, new(0, 4000, 0), 0, 1f);
        w.NextSweep = rng.Range(0f, SimConfig.SweepPeriod); // mid-match: the next ground-radar sweep could come any time
        Sensors.Update(w);
        while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
        t.Time += w.Time;
        if (w.Winner == ta) t.Wins++; else if (w.Winner < 0) t.Draws++; else t.Losses++;
    }
    return t;
}

Console.WriteLine("SETUPS: A's decided win %, A has the advantage\n");
Console.WriteLine("".PadRight(22) + "F v F".PadLeft(9) + "I v I".PadLeft(9) + "T v T".PadLeft(9) + "I v F".PadLeft(9) + "T v F".PadLeft(9) + "   secs");
const AircraftType sI = AircraftType.Interceptor, sF = AircraftType.Fighter, sT = AircraftType.Truck;
foreach (var s in setups)
{
    Console.Write(s.Item1.PadRight(22));
    float time = 0;
    foreach (var (a, b) in new[] { (sF, sF), (sI, sI), (sT, sT), (sI, sF), (sT, sF) })
    {
        var t = Setup(s, a, b, fights);
        time += t.Time / fights / 5f;
        Console.Write($"{t.Rate:0}%".PadLeft(9));
    }
    Console.WriteLine($"   {time:0}");
}
Console.WriteLine();

var fighter = new[] { AircraftType.Fighter };
Matrix("VERBS (all in Fighters)", new[] { BotStyle.MissileOnly, BotStyle.BoostOnly, BotStyle.TurnOnly }, s => s.Name,
    (a, b) => Play(fighter, fighter, a, b, fights));

Matrix("JETS (full bots, 1v1)", AircraftDefs.All.ToArray(), d => d.Name, (a, b) =>
{
    var t = Play(new[] { a.Type }, new[] { b.Type }, BotStyle.Full, BotStyle.Full, fights);
    all.Add(t); played += fights;
    return t;
});

void Team(string label, AircraftType[] a, AircraftType[] b)
{
    var t = Play(a, b, BotStyle.Full, BotStyle.Full, fights);
    Console.WriteLine($"  {label,-34} {t.Wins}/{t.Losses}/{t.Draws}  avg {t.Time / fights:0}s  guns {t.Guns} missiles {t.MissileKills} ground {t.Crashes}");
    all.Add(t); played += fights;
}
const AircraftType I = AircraftType.Interceptor, F = AircraftType.Fighter, K = AircraftType.Truck;
Console.WriteLine("TEAMS");
Team("Mixed 3v3 mirror", new[] { I, F, K }, new[] { I, F, K });
Team("3 Fighters vs mixed", new[] { F, F, F }, new[] { I, F, K });
Team("3 Interceptors vs mixed", new[] { I, I, I }, new[] { I, F, K });
Team("3 Trucks vs mixed", new[] { K, K, K }, new[] { I, F, K });

int kills = Math.Max(1, all.Guns + all.MissileKills + all.Crashes);
Console.WriteLine($"\nFull bots: {100f * all.Guns / kills:0}% gun, {100f * all.MissileKills / kills:0}% missile, {100f * all.Crashes / kills:0}% ground/boundary deaths. " +
    $"Average match {all.Time / played:0}s, longest {all.Longest:0}s, average fuel left {100f * all.Fuel / played:0}%.");

Console.WriteLine($"Merge: {100f * all.Merged / played:0}% of matches got within 1 km, {all.Circling / played:0.0}s of mutual hard turning each, {100f * all.PreMerge / kills:0}% of kills came before any merge.");

for (int i = 0; i < 3; i++)
    Console.WriteLine($"{new[] { "Poor", "Fair", "Good" }[i]} shots: {all.Shots[i]} fired, {100f * all.Hits[i] / Math.Max(1, all.Shots[i]):0}% hit.");

sealed class Tally
{
    public int[] Shots = new int[3], Hits = new int[3];
    public int PreMerge, Merged;
    public float Circling;
    public int Wins, Losses, Draws, Guns, MissileKills, Crashes;
    public float Time, Longest, Fuel;
    public float Rate => Wins + Losses == 0 ? 50f : 100f * Wins / (Wins + Losses);
    public void Add(Tally o)
    {
        for (int i = 0; i < 3; i++) { Shots[i] += o.Shots[i]; Hits[i] += o.Hits[i]; }
        PreMerge += o.PreMerge; Merged += o.Merged; Circling += o.Circling;
        Guns += o.Guns; MissileKills += o.MissileKills; Crashes += o.Crashes;
        Time += o.Time; Fuel += o.Fuel; Longest = Math.Max(Longest, o.Longest);
    }
}
