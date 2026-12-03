using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;

// Bot-vs-bot fights to check the counter loop.
//   dotnet run -c Release --project tools/BalanceHarness [-- fights-per-pairing]
// 1. Verb matrix: the same jet flown by bots that only know one verb. This is the core triangle.
// 2. Jet matrix: full bots, different jets.
// 3. Team fights, as a sanity check on pacing.

int fights = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 40;

Tally Play(AircraftType[] t0, AircraftType[] t1, BotStyle s0, BotStyle s1, int n)
{
    var t = new Tally();
    for (int seed = 1; seed <= n; seed++)
    {
        bool swap = seed % 2 == 0; // alternate sides so spawn order cancels out
        var w = World.CreateMatch(swap ? t1 : t0, swap ? t0 : t1, seed * 7919);
        foreach (var a in w.Aircraft)
            ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? s0 : s1;
        bool shotDown = false; // a fight nobody won with a weapon (fuel ran out) is a draw here
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
                if (e.Type == SimEventType.Kill)
                {
                    if (e.ActorId < 0) t.Crashes++;
                    else shotDown = true;
                    if (e.ActorId < 0) continue;
                    if (e.Text.EndsWith("guns")) t.Guns++;
                    else t.MissileKills++;
                }
            w.Events.Clear();
        }
        t.Time += w.Time;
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

sealed class Tally
{
    public int Wins, Losses, Draws, Guns, MissileKills, Crashes;
    public float Time, Longest, Fuel;
    public float Rate => Wins + Losses == 0 ? 50f : 100f * Wins / (Wins + Losses);
    public void Add(Tally o)
    {
        Guns += o.Guns; MissileKills += o.MissileKills; Crashes += o.Crashes;
        Time += o.Time; Fuel += o.Fuel; Longest = Math.Max(Longest, o.Longest);
    }
}
