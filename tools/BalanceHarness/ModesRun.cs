using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Harness;

/// <summary>
/// Hard against Medium in the modes that are not plain team matches. Free-for-all: every other jet is Hard, and each seed is flown
/// twice with the seats swapped. Attack and defend: each seed with every pairing of the two levels, both rounds.
/// </summary>
static class ModesRun
{
    sealed class Side { public int Down, Jets, Wins, Gun, Missile, Ground, MidAir, Sam, Dropped, Hits, GunHits, Rounds, Destroyed, Shot; public double Life, Left, Seconds; }

    static void Lost(World w, SimEvent e, Func<Aircraft, Side> of, int seed, string where, List<string> lines)
    {
        var t = w.Get(e.TargetId);
        if (t == null) return;
        var s = of(t);
        s.Down++; s.Life += w.Time;
        if (e.ActorId >= 0) { var k = w.Get(e.ActorId); if (k != null) { if (e.Text.EndsWith("guns")) of(k).Gun++; else of(k).Missile++; } }
        else if (e.Text.Contains("collided with")) s.MidAir++;
        else if (t.DeathCause == World.SamKill) s.Sam++;
        else { s.Ground++; lines.Add($"  ground: {where} seed={seed} t={w.Time:0} {((BotBrain)t.Pilot).Level.Name} {t.Def.Type} {t.Name}: {e.Text}, v={t.Speed:0}"); }
    }

    static Side[] FreeForAll(int seed, int jets, int swap, Terrain terrain, List<string> lines)
    {
        var levels = new[] { BotLevels.Hard, BotLevels.Medium };
        var w = MatchSetup.Create(new MatchStart { Seed = seed, FreeForAll = jets }, terrain);
        var s = new[] { new Side(), new Side() };
        Side Of(Aircraft a) => s[(a.Id + swap) % 2];
        foreach (var a in w.Aircraft) { ((BotBrain)a.Pilot).Level = levels[(a.Id + swap) % 2]; Of(a).Jets++; }
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events) if (e.Type == SimEventType.Kill) Lost(w, e, Of, seed, $"ffa{jets}", lines);
            w.Events.Clear();
        }
        foreach (var a in w.Aircraft) if (a.Alive) Of(a).Life += w.Time;
        if (w.Winner >= 0) Of(w.Get(w.Winner)).Wins++;
        s[0].Seconds = w.Time;
        return s;
    }

    static Side[] Round(MatchStart start, BotLevel attack, BotLevel defend, Terrain terrain, List<string> lines, out World over)
    {
        var w = over = MatchSetup.Create(start, terrain);
        var s = new[] { new Side { Rounds = 1 }, new Side { Rounds = 1 } };
        Side Of(Aircraft a) => s[a.Team == w.DefendingTeam ? 1 : 0];
        foreach (var a in w.Aircraft) { ((BotBrain)a.Pilot).Level = a.Team == w.DefendingTeam ? defend : attack; Of(a).Jets++; }
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
                if (e.Type == SimEventType.BombDropped) s[0].Dropped++;
                else if (e.Type == SimEventType.BombBurst && e.TargetId >= 0) s[0].Hits++;
                else if (e.Type == SimEventType.GunHit && World.IsGround(e.TargetId)) s[0].GunHits++;
                else if (e.Type == SimEventType.Kill && !World.IsGround(e.TargetId)) Lost(w, e, Of, start.Seed, $"field{start.TeamSize}", lines);
            w.Events.Clear();
        }
        foreach (var a in w.Aircraft) if (a.Alive) Of(a).Life += w.Time;
        s[0].Seconds = w.Time; s[0].Left = w.Airfield.Share;
        bool won = !w.Airfield.Alive || w.Winner == 1 - w.DefendingTeam;
        s[won ? 0 : 1].Wins++;
        if (!w.Airfield.Alive) s[0].Destroyed++;
        else if (w.AliveCount(1 - w.DefendingTeam) == 0) s[0].Shot++;
        return s;
    }

    static Side Sum(IEnumerable<Side> all)
    {
        var t = new Side();
        foreach (var s in all)
        {
            t.Jets += s.Jets; t.Down += s.Down; t.Wins += s.Wins; t.Gun += s.Gun; t.Missile += s.Missile; t.Ground += s.Ground; t.MidAir += s.MidAir; t.Sam += s.Sam; t.Dropped += s.Dropped;
            t.Hits += s.Hits; t.GunHits += s.GunHits; t.Rounds += s.Rounds; t.Destroyed += s.Destroyed; t.Shot += s.Shot; t.Life += s.Life; t.Left += s.Left; t.Seconds += s.Seconds;
        }
        return t;
    }

    static string Err(double share, int n) => $"{100 * share,5:0.0} ±{196 * Math.Sqrt(share * (1 - share) / Math.Max(1, n)):0.0}";

    /// <summary>args: what (ffa, field, or both), the sizes, seed=N for the first seed, for attack and defend the pairings (hard-medium: Hard attacks; none: all four).</summary>
    public static void Run(int matches, string[] args, Terrain terrain, Report report)
    {
        int first = args.Where(a => a.StartsWith("seed=")).Select(a => int.Parse(a[5..])).DefaultIfEmpty(1).First();
        var sizes = args.Where(a => char.IsDigit(a[0])).SelectMany(a => a.Split(',')).Select(int.Parse).ToArray();
        var lines = new List<string>();
        void Keep(List<string> l) { lock (lines) lines.AddRange(l); }
        int Seed(int i) => (first + i) * 7919;
        if (!args.Contains("field"))
        {
            Console.WriteLine($"FREE FOR ALL, Hard v Medium in every other seat ({matches} matches a size, half with the seats swapped, seeds from {first})");
            Console.WriteLine("jets  Hard's wins, of 100  | level   kills gun/missile  lost: in all  to ground  mid-air  SAM   (a match of 100 seats)");
            foreach (int n in sizes.Length > 0 ? sizes : new[] { 3, 5, 8 })
            {
                var all = new Side[matches][];
                Parallel.For(0, matches, i => { var l = new List<string>(); all[i] = FreeForAll(Seed(i / 2), n, i % 2, terrain, l); Keep(l); });
                var t = new[] { Sum(all.Select(a => a[0])), Sum(all.Select(a => a[1])) };
                int decided = t[0].Wins + t[1].Wins;
                double share = t[0].Wins / (double)Math.Max(1, decided);
                Console.WriteLine($"{n,4}  {Err(share, decided)} of {decided}, median {all.Select(a => a[0].Seconds).OrderBy(x => x).ElementAt(matches / 2):0} s");
                for (int k = 0; k < 2; k++)
                    Console.WriteLine($"                            | {(k == 0 ? "Hard  " : "Medium")}  {100.0 * t[k].Gun / t[k].Jets,5:0.0} / {100.0 * t[k].Missile / t[k].Jets,-5:0.0}   {100.0 * t[k].Down / t[k].Jets,8:0.0}  {100.0 * t[k].Ground / t[k].Jets,8:0.0}  {100.0 * t[k].MidAir / t[k].Jets,8:0.0}  {100.0 * t[k].Sam / t[k].Jets,4:0.0}");
                report.Add("Free for all, Hard v Medium", $"{n} jets", $"{first}-", new Dictionary<string, double> { ["hardWinPercent"] = 100 * share, ["hardGround"] = t[0].Ground, ["mediumGround"] = t[1].Ground });
            }
        }
        if (!args.Contains("ffa"))
        {
            Console.WriteLine($"\nATTACK AND DEFEND ({matches} matches of two rounds a pairing, seeds from {first}; both rounds counted)");
            Console.WriteLine("size  attack v defend   attackers win, of 100 (base destroyed) lost: all shot down | base left  bombs hit/dropped  gun hits  (a round) | attackers: kills  ground  mid-air | defenders: kills  ground  mid-air (of 100 jets) | mean");
            var pairs = new[] { (BotLevels.Medium, BotLevels.Medium), (BotLevels.Hard, BotLevels.Medium), (BotLevels.Medium, BotLevels.Hard), (BotLevels.Hard, BotLevels.Hard) }
                .Where(p => !args.Any(a => a.Contains('-')) || args.Contains($"{p.Item1.Name}-{p.Item2.Name}".ToLowerInvariant())).ToArray();
            foreach (int n in sizes.Length > 0 ? sizes : new[] { 1, 2, 4 })
                foreach (var (a, d) in pairs)
                {
                    var all = new Side[2 * matches][];
                    Parallel.For(0, matches, i =>
                    {
                        var l = new List<string>();
                        var start = new MatchStart { Seed = Seed(i), TeamSize = n, Airfield = true };
                        all[2 * i] = Round(start, a, d, terrain, l, out var w);
                        all[2 * i + 1] = Round(start.NextRound(w), a, d, terrain, l, out _);
                        Keep(l);
                    });
                    Side A = Sum(all.Select(x => x[0])), D = Sum(all.Select(x => x[1]));
                    double R = A.Rounds, share = A.Wins / R;
                    Console.WriteLine($"{n}v{n}   {a.Name,-6} v {d.Name,-6}  {Err(share, A.Rounds),14} ({100 * A.Destroyed / R,3:0}) {100 * A.Shot / R,14:0}                 | {100 * A.Left / R,8:0}%  {A.Hits / R,8:0.00}/{A.Dropped / R,-6:0.00} {A.GunHits / R,9:0.0}             | {100.0 * (A.Gun + A.Missile) / A.Jets,15:0}  {100.0 * A.Ground / A.Jets,6:0.0}  {100.0 * A.MidAir / A.Jets,7:0.0} | {100.0 * (D.Gun + D.Missile) / D.Jets,16:0}  {100.0 * D.Ground / D.Jets,6:0.0}  {100.0 * D.MidAir / D.Jets,7:0.0}               | {A.Seconds / R:0} s");
                    report.Add("Attack and defend", $"{n}v{n} {a.Name} v {d.Name}", $"{first}-", new Dictionary<string, double> { ["attackersWinPercent"] = 100 * share, ["attackersGround"] = A.Ground, ["defendersGround"] = D.Ground });
                }
        }
        if (Environment.GetEnvironmentVariable("CRASHES") != null) foreach (var l in lines.OrderBy(x => x, StringComparer.Ordinal)) Console.WriteLine(l);
    }
}
