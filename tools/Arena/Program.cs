using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AllTheCircles.Arena;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

// Any generation of bot against any other, in the game's own matches.
//   Arena vs A B [--size 1] [--seeds 100] [--from 1000] [--jets RR|XX|RX|R|X]   A's win share, by jet, and how the kills came
//   Arena matrix A B C ... [--size 1] [--seeds 50] [--from 1000] [--jets RR]   everyone against everyone, and a rating
//   Arena habits A B C ... [--seeds 10] [--jets RR]                         how each flies against A: speed, climb, turns (Habits.cs)
//   Arena balance A [--seeds 500]                                           one bot in both seats: the rate jet's share
//   Arena same A B [--seeds 20]                                             whether two fly exactly alike (a frozen copy against sim)
//   Arena shots A B [--seeds 50] --csv FILE                                 every missile: how it was fired and how it ended (Shots.cs)
//   Arena samends A B [--jets RR] --csv FILE                                fights the SAM sites join: both jets as they start, and who they kill (SamEnds.cs)
//   Arena speed A [--seeds 40]                                              fights a second
//   Arena screen SPEC [--minutes 9] --csv FILE                             which numbers matter: random settings, a line a fight (Screen.cs)
//   Arena anatomy A B [--size 2] [--seeds 50]                               how team fights are won (Anatomy.cs)
//   Arena factors FILE [--size 2] [--seeds 500]                             what many ideas are worth, all tried at once (Factors.cs)
//   Arena record A B ... [--seeds 100] [--jets R] --csv FILE                  every second of 1v1s among them, for learn.py (Recorder.cs)
//   Arena trace A B --jets R --from 1000 [s]                               one fight in numbers, a line every few seconds
//   Arena wayin A B [--seeds 100]                                          what each brings to the first pass of a 1v1 (WayIn.cs)
//   Arena chased A B [--jets R] [--seeds 50]                               A starts with B already behind it: does it live, get out, turn it round (Chased.cs)
//   Arena crashes A B [--jets XX] [--seeds 200] [--last 9]                  how A flies into the ground (Crashes.cs)
//   Arena perch A B [--jets RR] [--seeds 50]                                A starts behind B: does it stay there and finish (Perch.cs)
//   Arena tune SPEC                                                         evolve numbers (Tune.cs)
//   Arena breed SPEC                                                        cross many bots, wild ones too (Breed.cs)
// An entrant is a generation, with numbers changed if you like: Gen1, Gen1:BotPatience=20,Level.GunCone=2, Gen2@best.txt
// --csv FILE appends one line for each result.

var a = args.ToList();
string Opt(string name, string or) { int i = a.IndexOf("--" + name); if (i < 0) return or; var v = a[i + 1]; a.RemoveRange(i, 2); return v; }
int size = int.Parse(Opt("size", "1")), seeds = int.Parse(Opt("seeds", "0")), from = int.Parse(Opt("from", "1000")), threads = int.Parse(Opt("threads", "0"));
string jets = Opt("jets", null), csv = Opt("csv", null);
var terrain = Terrain.Shared;
// ARENA_GUN=old: 25 hits kill at any range, a tight cone and no auto aim, as before 2026-12-30.
if (Environment.GetEnvironmentVariable("ARENA_GUN") == "old") { var gun = WeaponDefs.Gun; gun.Damage = 4f; gun.FarRange = 1e6f; gun.SpreadRadians = gun.TightSpread = 0.0039f; gun.AimHelp = 0f; }
// ARENA_TIGHT=0.3: the radius jet's held turn may be this much wider than its tightest, for speed (HeldTurn.TightSlack, as it is 0.05). A trial of a game change.
if (float.TryParse(Environment.GetEnvironmentVariable("ARENA_TIGHT"), System.Globalization.CultureInfo.InvariantCulture, out float tight)) HeldTurn.TightSlack = tight;
var clock = Stopwatch.StartNew();
if (a.Count == 0) { Console.Error.WriteLine("see tools/Arena/Program.cs"); return 2; }
switch (a[0])
{
    case "vs": Versus.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), size, seeds > 0 ? seeds : 100, from, jets, csv, terrain, threads); break;
    case "habits": Habits.Run(a.Skip(1).Select(Entrant.Parse).ToList(), seeds > 0 ? seeds : 10, from, jets, terrain, threads); break;
    case "matrix": Versus.Matrix(a.Skip(1).Select(Entrant.Parse).ToList(), size, seeds > 0 ? seeds : 50, from, csv, terrain, threads, jets); break;
    case "crashes": Crashes.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 200, from, jets, terrain, int.Parse(Opt("last", "9"))); break;
    case "balance":
    {
        var e = Entrant.Parse(a[1]);
        var bouts = new List<Bout>();
        for (int i = 0; i < (seeds > 0 ? seeds : 500); i++)
        {
            bouts.Add(new Bout { Seed = from + i, Size = 1, T0 = e, T1 = e, J0 = 0, J1 = 1 });
            bouts.Add(new Bout { Seed = from + i, Size = 1, T0 = e, T1 = e, J0 = 1, J1 = 0 });
        }
        var r = Flier.FlyAll(bouts, terrain, threads);
        var s = Share.Of(Enumerable.Range(0, bouts.Count / 2).Select(i => (r[2 * i].Score(0) + r[2 * i + 1].Score(1)) / 2.0));
        Console.WriteLine($"{e.Name}: the rate jet wins {s}% of {s.Fights} against the radius jet; median {r.Select(x => x.Time).OrderBy(t => t).ElementAt(r.Length / 2):0} s; by SAM {r.Count(x => x.Sams.Sum() > 0)}, ground {r.Sum(x => x.Crashes.Sum())}");
        break;
    }
    case "same":
    {
        var x = Entrant.Parse(a[1]); var y = Entrant.Parse(a[2]);
        var one = new List<Bout>(); var two = new List<Bout>();
        for (int i = 0; i < (seeds > 0 ? seeds : 20); i++) { Card.Add(one, x, x, from + i, size); Card.Add(two, y, y, from + i, size); }
        var r = Flier.FlyAll(one, terrain, threads, true); var q = Flier.FlyAll(two, terrain, threads, true);
        int differ = Enumerable.Range(0, r.Length).Count(i => r[i].Hash != q[i].Hash || r[i].Time != q[i].Time);
        Console.WriteLine(differ == 0 ? $"the same in all {r.Length} fights" : $"{differ} of {r.Length} fights differ");
        return differ == 0 ? 0 : 1;
    }
    case "speed":
    {
        var e = Entrant.Parse(a[1]); var bouts = new List<Bout>();
        for (int i = 0; i < (seeds > 0 ? seeds : 40); i++) Card.Add(bouts, e, e, from + i, size);
        clock.Restart();
        var r = Flier.FlyAll(bouts, terrain, threads);
        double s = clock.Elapsed.TotalSeconds;
        Console.WriteLine($"{bouts.Count} fights in {s:0.0} s: {bouts.Count / s:0.0} a second; median {r.Select(x => x.Time).OrderBy(t => t).ElementAt(r.Length / 2):0} s, {r.Sum(x => (double)x.Time) / s:0} s flown a second");
        break;
    }
    case "ghost": GhostCheck.Run(seeds > 0 ? seeds : 60); break;
    case "shots": Shots.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 50, from, csv ?? "shots.csv", terrain, jets); break;
    case "samends": SamEnds.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 50, from, jets, csv ?? "samends.csv", terrain); break;
    case "screen": { double min = double.Parse(Opt("minutes", "9")); Screen.Run(a[1], min, from, csv ?? "screen.csv", terrain, threads); break; }
    case "anatomy": Anatomy.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), size, seeds > 0 ? seeds : 50, from, terrain); break;
    case "record": Recorder.Run(a.Skip(1).Select(Entrant.Parse).ToList(), seeds > 0 ? seeds : 100, from, jets, csv ?? "fights.bin", terrain, threads); break;
    case "factors": Factors.Run(a[1], size, seeds > 0 ? seeds : 500, from, terrain, threads); break;
    case "trace": // A B --jets R --from SEED [--seeds N] [every s]: what each does, a line every few seconds, A first
    {
        float every = a.Count > 3 ? float.Parse(a[3]) : 5f;
        var list = new List<Bout>(); for (int i = 0; i < Math.Max(seeds, 1); i++) Card.Add(list, Entrant.Parse(a[1]), Entrant.Parse(a[2]), from + i, 1, jets ?? "R");
        for (int i = 0; i < list.Count; i += 2) AllTheCircles.Arena.Trace.Fly(list[i], terrain, every);
        break;
    }
    case "fired": Fired.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), size, seeds > 0 ? seeds : 50, from, jets, terrain); break; // A B: every missile of each side and what became of it (Fired.cs)
    case "died": Died.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), size, seeds > 0 ? seeds : 50, from, jets, terrain); break; // A B: A's jets shot from behind, the seconds before (Died.cs)
    case "firstkill": // A B --jets X --from SEED --seeds N [every s] [last s]: the seconds before the first kill of a 2v2 (Trace.cs)
    {
        var list = new List<Bout>(); for (int i = 0; i < Math.Max(seeds, 1); i++) Card.Add(list, Entrant.Parse(a[1]), Entrant.Parse(a[2]), from + i, 2, jets ?? "X");
        for (int i = 0; i < list.Count; i += 2) AllTheCircles.Arena.Trace.First(list[i], terrain, a.Count > 3 ? float.Parse(a[3]) : 2f, a.Count > 4 ? float.Parse(a[4]) : 24f);
        break;
    }
    case "guns": GunLook.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets ?? "RR", seeds > 0 ? seeds : 50, from, terrain); break; // A B --jets RR: what A does with its gun chances
    case "feel": // no fights: each jet's best held turn and its full normal and limiter-off pull at a few speeds, at 5,000 and 13,000 ft
        foreach (float ft in new[] { 5000f, 13000f }) foreach (var def in AircraftDefs.All)
        {
            var b = new AllTheCircles.Sim.Flight.FlightBody { Frame = def.Frame, Fbw = def.Fbw };
            b.Reset(new System.Numerics.Vector3(0, ft * 0.3048f, 0), System.Numerics.Vector3.UnitZ, 200f); b.Power = 2f;
            var gates = b.BestHeld; var h = gates.Radius; var fast = gates.Rate; float rho = AllTheCircles.Sim.Flight.Atmosphere.Density(b.Position.Y);
            float Rate(float g, float v) => MathF.Sqrt(MathF.Max(g * g - 1f, 0f)) * 9.81f / v * SimMath.Rad2Deg;
            string At(float kt, bool over) { float v = kt / 1.944f, a = over ? def.Fbw.MaxAlpha : b.PullLimit, g = MathF.Min(0.5f * rho * v * v * def.Frame.WingArea * b.LiftCoefficient(a) / (b.Mass * 9.81f), def.Fbw.MaxG * (over ? def.Fbw.OverG : 1f)); return $"{Rate(g, v):0}"; }
            Console.WriteLine($"{ft:0} ft {def.Name,-10} rate gate {Rate(fast.G, fast.Speed):0.0} deg/s, {fast.G:0.0} g at {fast.Speed * 1.944f:0} kt | radius gate {Rate(h.G, h.Speed):0.0} deg/s, {h.G:0.0} g at {h.Speed * 1.944f:0} kt, circle {2f * h.Speed * h.Speed / (9.81f * MathF.Sqrt(h.G * h.G - 1f)) * 3.281f:0} ft | pull/limiter off at 200..600 kt: {string.Join(" ", new[] { 200f, 300f, 400f, 500f, 600f }.Select(k => At(k, false) + "/" + At(k, true)))}");
        }
        break;
    case "mech": Mech.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), int.Parse(Opt("rate", size.ToString())), int.Parse(Opt("radius", size.ToString())), seeds > 0 ? seeds : 100, from, csv, terrain); break; // A B [--size 2 | --rate 2 --radius 1] --csv FILE: A's rate jets v B's radius jets, a line a loss (Mech.cs, mech.py)
    case "style": Style.Run(Entrant.Parse(a[1]), seeds > 0 ? seeds : 100, from, terrain, args.Contains("--size") ? size : 0, a.Count > 2 ? Entrant.Parse(a[2]) : null); break; // A [B, in the radius jets]: the rate jet's share against the radius jet in 2v2 and 1v1, by length of fight, and the energy each spends
    case "grad": Grad.Run(a[1], seeds > 0 ? seeds : 1000, from, csv ?? "grad.csv", terrain, threads); break; // SPEC: a slope for many numbers at once (Grad.cs, circle/slope.py)
    case "spend": Spend.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 50, from, terrain, args.Contains("--size") ? size : 2); break; // A B: radius pair v rate pair: what missiles cost the other side in flares ; --size 1 for 1v1 (Spend.cs)
    case "shotat": ShotAt.Run(Entrant.Parse(a[1]), a.Skip(2).Select(Entrant.Parse).ToList(), jets ?? "X", seeds > 0 ? seeds : 400, from, terrain); break; // FOE SET ... --jets X: a drill: one missile, who lives (ShotAt.cs)
    case "deaths": Deaths.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 100, from, terrain); break; // A B: two rate jets (A) v two radius jets (B): how each side dies (Deaths.cs)
    case "after": After.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 100, from, terrain); break; // A B: rate pair A v radius pair B: what comes after the first kill (After.cs)
    case "advantage": Advantage.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets ?? "RR", seeds > 0 ? seeds : 50, from, terrain); break; // A B --jets RR: time offensive and defensive, and where the gun kills come from
    case "chasedpaths": Chased.Paths(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 50, from, jets, csv, terrain); break; // the same starts: the defences flown best, as paths to draw
    case "chased": Chased.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 50, from, jets, csv, terrain, threads); break;
    case "fair": FairLook.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 50, from, jets, terrain, threads); break; // A B: what a person could not do, counted
    case "leak": LeakCheck.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 50, from, jets, terrain, threads); break; // A B: whether A reaches into B other than by flying
    case "path": PathOut.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets ?? "R", from, csv ?? "path.csv", terrain); break; // A B --jets X --from SEED --csv FILE: one fight's flight paths, to draw
    case "merge": Merge.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets ?? "R", seeds > 0 ? seeds : 100, from, terrain); break; // A B --jets R: the circles flown after each pass, who gains position, how it ends (Merge.cs)
    case "behind": Behind.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets ?? "R", seeds > 0 ? seeds : 100, from, terrain); break; // A B --jets R: what A does with a tail it has won: distance, speed, energy, lock (Behind.cs)
    case "chases": Chase2.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets ?? "X", seeds > 0 ? seeds : 30, from, terrain); break; // A B --jets X: 2v2, what A does behind an enemy and how each chase ends (Chase2.cs)
    case "wayin": WayIn.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), seeds > 0 ? seeds : 100, from, terrain); break;
    case "perchtrace": Perch.Trace(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets ?? "RR", from, a.Count > 3 ? int.Parse(a[3]) : 1, a.Count > 4 ? float.Parse(a[4]) : 1f, terrain); break; // A B kind(0-2) every(s)
    case "moves": MoveCount.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets, seeds > 0 ? seeds : 50, from, terrain); break; // A B: which moves A flies, how often, and what each does to who is behind whom (MoveCount.cs)
    case "perch": Perch.Run(Entrant.Parse(a[1]), Entrant.Parse(a[2]), jets, seeds > 0 ? seeds : 50, from, terrain, threads); break; // A B: A starts behind B at 2,000, 3,000 and 4,500 ft: does it stay there and finish (Perch.cs)
    case "breed": return Breed.Run(a[1], terrain, threads);
    case "tune": return Tune.Run(a.Skip(1).ToList(), terrain, threads);
    default: Console.Error.WriteLine($"no mode {a[0]}"); return 2;
}
if (AllTheCircles.Gens.P12.BotBrain.Slips + AllTheCircles.Gens.P12.BotBrain.Zooms + AllTheCircles.Gens.P12.BotBrain.Denials > 0) Console.WriteLine($"   flown: drag out {AllTheCircles.Gens.P12.BotBrain.Slips}, zoom {AllTheCircles.Gens.P12.BotBrain.Zooms}, one circle refused {AllTheCircles.Gens.P12.BotBrain.Denials}");
Console.Error.WriteLine($"{clock.Elapsed.TotalSeconds:0} s");
return 0;
