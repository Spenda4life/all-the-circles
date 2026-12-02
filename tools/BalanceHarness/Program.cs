using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;

// Runs bot-vs-bot fights and prints win rates, to check the counter loop holds up.
//   dotnet run -c Release --project tools/BalanceHarness [-- seeds]
// Matchups:
//   1. 1v1 matrix for the four combat aircraft (row = plane being tested, cell = row's win %).
//   2. AWACS scenarios: the same 2v2 with and without an AWACS, to measure what information is worth.

int seeds = args.Length > 0 && int.TryParse(args[0], out var s) ? s : 40;
const float timeLimit = 480f;

(int w0, int w1, int draw) Play(AircraftType[] t0, AircraftType[] t1, int n)
{
    int a = 0, b = 0, d = 0;
    for (int seed = 1; seed <= n; seed++)
    {
        // Alternate sides so spawn asymmetry cancels out.
        bool swap = seed % 2 == 0;
        var w = World.CreateMatch(swap ? t1 : t0, swap ? t0 : t1, seed * 7919);
        w.TimeLimit = timeLimit;
        while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
        int winner = w.Winner;
        if (swap && winner >= 0) winner = 1 - winner;
        if (winner == 0) a++; else if (winner == 1) b++; else d++;
    }
    return (a, b, d);
}

string Short(AircraftType t) => t switch
{
    AircraftType.Interceptor => "Intcpt",
    AircraftType.Dogfighter => "Dogftr",
    AircraftType.MissileTruck => "Truck",
    AircraftType.Awacs => "AWACS",
    AircraftType.Stealth => "Stealth",
    _ => t.ToString(),
};

var fighters = new[] { AircraftType.Interceptor, AircraftType.Dogfighter, AircraftType.MissileTruck, AircraftType.Stealth };

Console.WriteLine($"1v1 matrix, {seeds} fights per pairing, {timeLimit}s limit. Cell = row's wins / losses / draws.\n");
Console.Write("".PadRight(9));
foreach (var c in fighters) Console.Write(Short(c).PadLeft(14));
Console.WriteLine();
var results = new Dictionary<(AircraftType, AircraftType), (int, int, int)>();
foreach (var r in fighters)
{
    Console.Write(Short(r).PadRight(9));
    foreach (var c in fighters)
    {
        if (r == c) { Console.Write("-".PadLeft(14)); continue; }
        if (!results.TryGetValue((r, c), out var res))
        {
            res = Play(new[] { r }, new[] { c }, seeds);
            results[(r, c)] = res;
            results[(c, r)] = (res.Item2, res.Item1, res.Item3);
        }
        Console.Write($"{res.Item1}/{res.Item2}/{res.Item3}".PadLeft(14));
    }
    Console.WriteLine();
}

Console.WriteLine("\nAWACS: does information multiply a team?");
void Scenario(string label, AircraftType[] t0, AircraftType[] t1)
{
    var (a, b, d) = Play(t0, t1, seeds);
    string Comp(AircraftType[] t) => string.Join("+", t.Select(Short));
    Console.WriteLine($"  {label,-38} {Comp(t0),-24} vs {Comp(t1),-24} {a,3} / {b,3} / {d,3}");
}
Scenario("Truck pair: AWACS vs extra fighter", new[] { AircraftType.MissileTruck, AircraftType.Awacs }, new[] { AircraftType.MissileTruck, AircraftType.Dogfighter });
Scenario("AWACS vs Stealth (stealth counter)", new[] { AircraftType.MissileTruck, AircraftType.Awacs }, new[] { AircraftType.Stealth });
Scenario("No AWACS vs Stealth", new[] { AircraftType.MissileTruck }, new[] { AircraftType.Stealth });
Scenario("AWACS undefended vs Interceptor", new[] { AircraftType.Awacs }, new[] { AircraftType.Interceptor });
Scenario("Balanced 4v4", new[] { AircraftType.MissileTruck, AircraftType.Dogfighter, AircraftType.Stealth, AircraftType.Awacs },
    new[] { AircraftType.Interceptor, AircraftType.Dogfighter, AircraftType.MissileTruck, AircraftType.Stealth });
