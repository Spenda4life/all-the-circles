using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Harness;
using AllTheCircles.Sim;

/// <summary>
/// Where one bot style wins and loses whole 1v1 matches against another (issue #54): each kill sorted by the phase of the
/// match it came in, and how the two jets come out of the first pass. Run from the normal start and from a neutral pass,
/// so a style that wins the turning fight but not the match shows where the difference is.
/// </summary>
static class Duel
{
    /// <summary>
    /// Phases of a 1v1, in the order a match goes through them. Running: either jet is out on a stalemate extension (until
    /// its nose is back within 90° of the other). Re-entry: within 15 s after a run ended.
    /// </summary>
    public static readonly string[] Phases = { "before the merge", "first pass", "first turning fight", "running", "re-entry", "later turning fight" };
    /// <summary>s after an extension ends in which a kill counts as the re-entry (the fresh merge it turned back into).</summary>
    const float ReEntry = 15f;
    /// <summary>m: missiles launched closer than this are counted apart (#70: nearly every missile hit in a turning fight).</summary>
    const float CloseShot = 500f;

    sealed class Result
    {
        public int Winner = -1; // 0 row, 1 column, -1 none
        public int Phase = -1;
        public bool Gun;
        /// <summary>The victim's nose off the killer at the kill: 0 facing them (a head-on), 1 beam, 2 tail (killer behind).</summary>
        public int Aspect;
        public bool AfterPass; // both alive 8 s after the first merge
        public float[] Health = new float[2], SpeedShare = new float[2], EnergyHeight = new float[2], Missiles = new float[2];
        public int[] Extensions = new int[2], Jinks = new int[2], Shots = new int[2], MissileHits = new int[2], GunHits = new int[2];
        /// <summary>Missiles launched inside <see cref="CloseShot"/>, their hits, and hits by a missile a flare had already decoyed.</summary>
        public int[] CloseShots = new int[2], CloseHits = new int[2], DecoyedHits = new int[2];
        public float Time, SinceMerge;
    }

    public static void Run(int matches, BotStyle row, BotStyle col, Func<int, World> create, string start, Report report)
    {
        var results = new Result[matches];
        Parallel.For(0, matches, i =>
        {
            int seed = i + 1;
            bool swap = seed % 2 == 0;
            var w = create(seed);
            foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? row : col;
            results[i] = Play(w, swap, TraceSeeds.Contains(seed) ? $"seed {seed} {start}" : null);
        });

        Console.WriteLine($"\nDUEL {row.Name} v {col.Name}, 1v1 {start} ({matches} matches): kills by phase\n");
        Console.WriteLine($"{"phase",-21} {row.Name + " kills",12} {"gun/msl",8} {col.Name + " kills",14} {"gun/msl",8} {"s after merge",14}  {"facing/beam/tail",17}");
        var section = $"duel {start}";
        string Asp(Result[] k) => $"{k.Count(r => r.Aspect == 0)}/{k.Count(r => r.Aspect == 1)}/{k.Count(r => r.Aspect == 2)}";
        for (int p = 0; p < Phases.Length; p++)
        {
            var mine = results.Where(r => r.Phase == p && r.Winner == 0).ToArray();
            var theirs = results.Where(r => r.Phase == p && r.Winner == 1).ToArray();
            Console.WriteLine($"{Phases[p],-21} {mine.Length,12} {$"{mine.Count(r => r.Gun)}/{mine.Count(r => !r.Gun)}",8} {theirs.Length,14} {$"{theirs.Count(r => r.Gun)}/{theirs.Count(r => !r.Gun)}",8} {(mine.Length + theirs.Length == 0 ? 0 : mine.Concat(theirs).Average(r => r.SinceMerge)),14:0}  {Asp(mine),8} {Asp(theirs),8}");
            report.Add(section, Phases[p], $"1-{matches}", new Dictionary<string, double> { ["rowKills"] = mine.Length, ["colKills"] = theirs.Length });
        }
        int won = results.Count(r => r.Winner == 0), lost = results.Count(r => r.Winner == 1);
        float rate = won + lost == 0 ? 50f : 100f * won / (won + lost);
        Console.WriteLine($"{"all",-21} {won,12} {"",8} {lost,14}    ({rate:0}% of decided, {matches - won - lost} draws, {results.Average(r => r.Time):0} s)");

        var past = results.Where(r => r.AfterPass).ToArray();
        if (past.Length == 0) return;
        float Avg(Func<Result, float> f) => past.Average(f);
        Console.WriteLine($"\n8 s after the first merge, both alive in {past.Length}: {row.Name} / {col.Name}");
        Console.WriteLine($"  health {Avg(r => r.Health[0]):0} / {Avg(r => r.Health[1]):0}, speed x best turn {Avg(r => r.SpeedShare[0]):0.00} / {Avg(r => r.SpeedShare[1]):0.00}, "
            + $"energy height {Avg(r => r.EnergyHeight[0]):0} / {Avg(r => r.EnergyHeight[1]):0} m, missiles {Avg(r => r.Missiles[0]):0.0} / {Avg(r => r.Missiles[1]):0.0}");
        Console.WriteLine($"  extensions a match {results.Average(r => r.Extensions[0]):0.00} / {results.Average(r => r.Extensions[1]):0.00}, jinks {results.Average(r => r.Jinks[0]):0.00} / {results.Average(r => r.Jinks[1]):0.00}");
        Console.WriteLine($"  missiles fired a match {results.Average(r => r.Shots[0]):0.0} / {results.Average(r => r.Shots[1]):0.0}, missile hits {results.Average(r => r.MissileHits[0]):0.00} / {results.Average(r => r.MissileHits[1]):0.00}, gun hits {results.Average(r => r.GunHits[0]):0.0} / {results.Average(r => r.GunHits[1]):0.0}");
        Console.WriteLine($"  missiles launched inside {CloseShot:0} m a match {results.Average(r => r.CloseShots[0]):0.0} / {results.Average(r => r.CloseShots[1]):0.0}, "
            + $"their hits {results.Average(r => r.CloseHits[0]):0.00} / {results.Average(r => r.CloseHits[1]):0.00}; hits after a flare decoyed the missile {results.Average(r => r.DecoyedHits[0]):0.00} / {results.Average(r => r.DecoyedHits[1]):0.00}");
        Console.WriteLine($"  out of missiles after the pass {past.Count(r => r.Missiles[0] == 0)} / {past.Count(r => r.Missiles[1] == 0)}");
        void Split(string what, Func<Result, bool> f)
        {
            var g = past.Where(f).ToArray();
            int a = g.Count(r => r.Winner == 0), b = g.Count(r => r.Winner == 1);
            Console.Write($"  {what}: {g.Length} ({(a + b == 0 ? 50f : 100f * a / (a + b)):0}%)");
        }
        Console.Write($"  {row.Name}'s win % by how it left the pass:");
        Split("more health", r => r.Health[0] > r.Health[1] + 5f); Split("less health", r => r.Health[0] < r.Health[1] - 5f);
        Split("more energy", r => r.EnergyHeight[0] > r.EnergyHeight[1] + 300f); Split("less energy", r => r.EnergyHeight[0] < r.EnergyHeight[1] - 300f);
        Split("even", r => Math.Abs(r.Health[0] - r.Health[1]) <= 5f && Math.Abs(r.EnergyHeight[0] - r.EnergyHeight[1]) <= 300f);
        Console.WriteLine();
        int pw = past.Count(r => r.Winner == 0), pl = past.Count(r => r.Winner == 1);
        Console.WriteLine($"  of those, {row.Name} won {(pw + pl == 0 ? 50f : 100f * pw / (pw + pl)):0}% of decided");
        report.Add(section, "after the first pass", $"1-{matches}", new Dictionary<string, double>
        {
            ["matches"] = past.Length, ["rowHealth"] = Avg(r => r.Health[0]), ["colHealth"] = Avg(r => r.Health[1]),
            ["rowSpeedShare"] = Avg(r => r.SpeedShare[0]), ["colSpeedShare"] = Avg(r => r.SpeedShare[1]),
            ["rowEnergyHeight"] = Avg(r => r.EnergyHeight[0]), ["colEnergyHeight"] = Avg(r => r.EnergyHeight[1]),
            ["rowWinPct"] = pw + pl == 0 ? 50f : 100f * pw / (pw + pl), ["winPct"] = rate,
            ["rowCloseShots"] = results.Average(r => r.CloseShots[0]), ["colCloseShots"] = results.Average(r => r.CloseShots[1]),
            ["rowCloseHits"] = results.Average(r => r.CloseHits[0]), ["colCloseHits"] = results.Average(r => r.CloseHits[1]),
            ["rowDecoyedHits"] = results.Average(r => r.DecoyedHits[0]), ["colDecoyedHits"] = results.Average(r => r.DecoyedHits[1]),
        });
    }

    /// <summary>DUELTRACE=3,7: print those seeds' matches every second (row first): range, each nose's angle off the other, speed, height, health, missiles.</summary>
    static readonly HashSet<int> TraceSeeds = new HashSet<int>((Environment.GetEnvironmentVariable("DUELTRACE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse));

    static Result Play(World w, bool swap, string trace)
    {
        var lines = trace != null ? new List<string> { trace } : null;
        float nextLine = 0f;
        var res = new Result();
        float merged = -1f;
        var lastExtendEnd = new float[2] { -1f, -1f };
        var extending = new bool[2];
        var jinking = new bool[2];
        bool anyExtension = false;
        // Each missile in flight: who fired it, whether from close in, and whether a flare has pulled it off the jet.
        var flying = new List<(Missile m, int side, bool close, bool decoyed)>();
        int Side(Aircraft a) => (a.Team == 0) != swap ? 0 : 1;
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var a in w.Aircraft)
            {
                var bot = a.Pilot as BotBrain;
                int s = Side(a);
                // A run lasts until the runner's nose is back within 90° of the other jet: a missile it defends on the way
                // out (Extending is false while defending) is still part of the run.
                var other = w.Aircraft[0] == a ? w.Aircraft[1] : w.Aircraft[0];
                bool ext = bot?.Extending == true || extending[s] && SimMath.Angle(a.Forward, other.Position - a.Position) > MathF.PI * 0.5f;
                bool jink = bot?.Jinking == true;
                if (ext && !extending[s]) { res.Extensions[s]++; anyExtension = true; }
                if (!ext && extending[s]) lastExtendEnd[s] = w.Time;
                if (jink && !jinking[s]) res.Jinks[s]++;
                extending[s] = ext; jinking[s] = jink;
            }
            var x = w.Aircraft[0]; var y = w.Aircraft[1];
            if (lines != null && w.Time >= nextLine && x.Alive && y.Alive)
            {
                nextLine = w.Time + 1f;
                var (p, q) = swap ? (y, x) : (x, y);
                string S(Aircraft a, Aircraft o)
                {
                    var b = (BotBrain)a.Pilot;
                    float off = SimMath.Angle(a.Forward, o.Position - a.Position) * SimMath.Rad2Deg;
                    string mode = b.Extending ? "EXT" : b.Jinking ? "JNK" : a.Incoming != null ? "DEF" : "   ";
                    return $"off {off,3:0} v {a.Speed,3:0} h {a.Altitude,5:0} g {a.LoadFactor,4:0.0} hp {a.Health,3:0} m {a.Missiles} {mode}";
                }
                lines.Add($"  t {w.Time,5:0} d {Vector3.Distance(p.Position, q.Position),6:0} | {S(p, q)} | {S(q, p)}");
            }
            if (merged < 0f && x.Alive && y.Alive && Vector3.Distance(x.Position, y.Position) < 1500f) merged = w.Time;
            if (merged >= 0f && !res.AfterPass && x.Alive && y.Alive && w.Time >= merged + Tally.MergeWindow)
            {
                res.AfterPass = true;
                foreach (var a in w.Aircraft)
                {
                    int s = Side(a);
                    res.Health[s] = a.Health; res.SpeedShare[s] = a.Speed / a.BestTurnSpeed;
                    res.EnergyHeight[s] = a.EnergyHeight - w.Surface(a.Position); res.Missiles[s] = a.Missiles;
                }
            }
            foreach (var e in w.Events)
            {
                var actor = e.ActorId >= 0 ? w.Get(e.ActorId) : null;
                if (actor != null && e.Type == SimEventType.MissileLaunched)
                {
                    int s = Side(actor);
                    res.Shots[s]++;
                    bool close = Vector3.Distance(actor.Position, w.Get(e.TargetId).Position) < CloseShot;
                    if (close) res.CloseShots[s]++;
                    flying.Add((w.Missiles.Last(m => m.ShooterId == actor.Id), s, close, false));
                }
                if (actor != null && e.Type == SimEventType.MissileHit)
                {
                    res.MissileHits[Side(actor)]++;
                    int at = flying.FindIndex(f => f.m.Position == e.Position && !f.m.Alive);
                    if (at >= 0)
                    {
                        var f = flying[at];
                        if (f.close) res.CloseHits[f.side]++;
                        if (f.decoyed) res.DecoyedHits[f.side]++;
                        flying.RemoveAt(at);
                    }
                }
                if (actor != null && e.Type == SimEventType.GunHit) res.GunHits[Side(actor)]++;
                if (e.Type != SimEventType.Kill || res.Phase >= 0) continue;
                var victim = w.Get(e.TargetId);
                int v = Side(victim);
                res.Winner = e.ActorId < 0 ? -1 : 1 - v;
                res.Gun = e.Text.EndsWith("guns");
                var killer = e.ActorId >= 0 ? w.Get(e.ActorId) : null;
                if (killer != null)
                {
                    float off = SimMath.Angle(victim.Forward, killer.Position - victim.Position) * SimMath.Rad2Deg;
                    res.Aspect = off < 60f ? 0 : off < 120f ? 1 : 2;
                }
                res.SinceMerge = merged < 0f ? 0f : w.Time - merged;
                float lastEnd = Math.Max(lastExtendEnd[0], lastExtendEnd[1]);
                res.Phase = merged < 0f ? 0
                    : w.Time - merged <= Tally.MergeWindow ? 1
                    : extending[0] || extending[1] ? 3
                    : !anyExtension ? 2
                    : lastEnd >= 0f && w.Time - lastEnd <= ReEntry ? 4
                    : 5;
            }
            w.Events.Clear();
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var f = flying[i];
                if (!f.m.Alive) flying.RemoveAt(i);
                else if (!f.decoyed && f.m.Track == TrackKind.Flare) flying[i] = (f.m, f.side, f.close, true);
            }
        }
        res.Time = w.Time;
        if (lines != null)
        {
            lines.Add($"  end t {w.Time:0}: winner {(res.Winner == 0 ? "row" : res.Winner == 1 ? "column" : "none")}, phase {(res.Phase >= 0 ? Phases[res.Phase] : "-")}, {(res.Gun ? "guns" : "missile")}");
            lock (TraceSeeds) Console.WriteLine(string.Join("\n", lines));
        }
        return res;
    }
}
