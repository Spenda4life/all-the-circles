using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using AllTheCircles.Harness;

/// <summary>
/// The balance benchmark (owner, 2026-12-30: 2v2 is the main score, 1v1 the check; the jets should have "two distinct personalities"): who wins, who gains position in its own circle
/// (<see cref="PositionGains"/>), how much energy each has spent after the first pass, whether spending it wins, and whether each
/// jet's wins come early or late. The game's own bot matches, nothing set: two rate jets against two radius jets, 1v1, and mixed pairs.
/// </summary>
static partial class BalanceRun
{
    const int FirstSeed = 300001;
    const float SpentBy = 10f, SpentLater = 30f; // s after the first pass
    static readonly (float From, float To, string Name)[] Ends = { (0f, 30f, "within 30 s of the first pass"), (30f, 60f, "30 to 60 s after it"), (60f, float.MaxValue, "later") };

    sealed class Seat { public int Jet, Team; public float AtPass, Kt, Spent = float.NaN, Later = float.NaN; }
    sealed class Match
    {
        public int Winner; public float Pass = -1f, Length;
        public Seat[] Seats;
        public List<(int By, int On, bool Gun, bool HeadOn)> Kills = new();
        public List<(int By, int On, PositionGains.Gain Gain)> Gains = new();
        public List<(int By, int Kind, float Held)> Lasting = new();
        public bool Won(int jet) => Seats.Any(s => s.Jet == jet && s.Team == Winner);
    }

    /// <summary>One number of the report: as printed, and as it goes in --json (null: too few to score).</summary>
    readonly record struct Cell(string Text, double? Value) { public override string ToString() => Text; }

    /// <summary>The report for bots of <paramref name="level"/>; with <paramref name="outPath"/> as a file, with its picture beside it.</summary>
    public static void Run(int fights, int level, string outPath, Report report)
    {
        BotLevels.Default = level;
        var md = new StringBuilder();
        md.AppendLine($"# Balance benchmark: {BotLevels.All[level].Name} bots");
        md.AppendLine();
        if (outPath != null) { md.AppendLine($"![Balance against the goals]({Path.GetFileNameWithoutExtension(outPath)}.svg)"); md.AppendLine(); }
        md.AppendLine($"Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, {fights:N0} a row, seeds from {FirstSeed}. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.");
        md.AppendLine();
        var one = Fly(1, false, fights); var two = Fly(2, false, fights); var mixed = Fly(2, true, fights);
        md.AppendLine("| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |");
        md.AppendLine("|---|---|---|---|---|");
        void Put(string name, params (string Column, Cell Cell)[] cells) => report.Add($"{BotLevels.All[level].Name} bots", name, $"from {FirstSeed}",
            cells.Where(c => c.Cell.Value.HasValue).Select(c => KeyValuePair.Create(c.Column, c.Cell.Value.Value)));
        void Line(string name, string goal, Func<Match[], Cell> f, bool inMixed = true)
        {
            var c = new[] { ("2v2", f(two)), ("1v1", f(one)) }.Concat(inMixed ? new[] { ("mixed", f(mixed)) } : Array.Empty<(string, Cell)>()).ToArray();
            md.AppendLine($"| {name} | {goal} | {c[0].Item2} | {c[1].Item2} | {(inMixed ? c[2].Item2.Text : "")} |");
            Put(name, c);
        }
        Line("Fights won", "50%", m => Share(m.Where(x => x.Winner >= 0).Select(x => x.Won(0))), false);
        Line("Position gained in two-circle turning", "70%", m => Gained(m, 1, false));
        Line("Position gained in one-circle turning", "30%", m => Gained(m, -1, false));
        Line("Overturns, two-circle", "", m => Gained(m, 1, true));
        Line("Overturns, one-circle", "", m => Gained(m, -1, true));
        Line("Kills of the other type", "", m => Share(m.SelectMany(x => x.Kills).Where(k => k.By != k.On).Select(k => k.By == 0)));
        foreach (var (from, to, name) in Ends)
            Line($"Fights won, of those that end {name}", "", m => Share(m.Where(x => x.Winner >= 0 && x.Pass >= 0f && x.Length - x.Pass >= from && x.Length - x.Pass < to).Select(x => x.Won(0))), false);
        md.AppendLine();
        md.AppendLine("How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.");
        md.AppendLine();
        int noTurn = two.Sum(x => x.Gains.Count(g => g.By != g.On && g.Gain.Kind == 0));
        md.AppendLine("| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |");
        md.AppendLine("|---|---|---|---|");
        void Both(string name, Func<Match[], int, Cell> f, bool inMixed = true)
        {
            var c = new[] { ("2v2", two), ("1v1", one), ("mixed", mixed) }.Take(inMixed ? 3 : 2).SelectMany(m => new[] { (m.Item1 + " rate", f(m.Item2, 0)), (m.Item1 + " radius", f(m.Item2, 1)) }).ToArray();
            md.AppendLine($"| {name} | {c[0].Item2} / {c[1].Item2} | {c[2].Item2} / {c[3].Item2} | {(inMixed ? $"{c[4].Item2} / {c[5].Item2}" : "")} |");
            Put(name, c);
        }
        Both("Energy height at the first pass, m", (m, j) => Whole(Median(Of(m, j).Select(s => s.AtPass))));
        Both($"Spent {SpentBy:0} s after it", (m, j) => Whole(Median(Of(m, j).Where(s => !float.IsNaN(s.Spent)).Select(s => s.Spent / s.AtPass)) * 100f, "%"));
        Both($"Spent {SpentLater:0} s after it", (m, j) => Whole(Median(Of(m, j).Where(s => !float.IsNaN(s.Later)).Select(s => s.Later / s.AtPass)) * 100f, "%"));
        Both($"Won, by the third that had spent least at {SpentBy:0} s", (m, j) => Spending(m, j, false), false);
        Both($"Won, by the third that had spent most at {SpentBy:0} s", (m, j) => Spending(m, j, true), false);
        Both("Time from the first pass to its wins, median s", (m, j) => Whole(Median(m.Where(x => x.Winner >= 0 && x.Pass >= 0f && x.Won(j)).Select(x => x.Length - x.Pass))), false);
        md.AppendLine();
        md.AppendLine($"Gun kills head-on, by either jet: rate pair v radius pair {HeadOn(two)}, 1v1 {HeadOn(one)}, mixed pairs {HeadOn(mixed)}. Over before a first pass: 1v1 {one.Count(x => x.Pass < 0f) * 100f / fights:0}%, pairs {two.Count(x => x.Pass < 0f) * 100f / fights:0}%. Position gained in the pairs' fights with the two not both turning level, in neither row above: {noTurn:N0}.");
        Console.Write(md);
        if (outPath == null) return;
        File.WriteAllText(outPath, md.ToString());
        string svg = Path.ChangeExtension(outPath, ".svg");
        var goals = new SimRun.BalanceGoals();
        BalancePicture.Bar Position(string turning, int kind, float goal)
        {
            var g = two.SelectMany(x => x.Gains).Where(x => x.By != x.On && x.Gain.Kind == kind).ToArray();
            return new($"Who gains position in {turning} turning", $"{g.Length:N0} times", (float)g.Count(x => x.By == 0) / Math.Max(g.Length, 1), goal);
        }
        var decided = two.Where(x => x.Winner >= 0).ToArray();
        File.WriteAllText(svg, BalancePicture.Svg("Balance benchmark", $"{BotLevels.All[level].Name} bots", "rate pair", "radius pair", new[]
        {
            new BalancePicture.Panel("Two rate jets against two radius jets", $"{fights:N0} fights, the bots choose how to fly.", new[]
            {
                new BalancePicture.Bar("Who wins", "", (float)decided.Count(x => x.Won(0)) / Math.Max(decided.Length, 1), goals.Overall),
                Position("two-circle", 1, goals.TwoCircle), Position("one-circle", -1, 1f - goals.OneCircle),
            }),
        }));
        Console.Error.WriteLine($"balance picture: {BalancePicture.Png(svg) ?? svg}");
    }

    static IEnumerable<Seat> Of(Match[] m, int jet) => m.Where(x => x.Pass >= 0f).SelectMany(x => x.Seats).Where(s => s.Jet == jet && s.AtPass > 0f);

    static Cell Gained(Match[] m, int kind, bool overturns) =>
        Share(m.SelectMany(x => x.Gains).Where(g => g.By != g.On && g.Gain.Kind == kind && (!overturns || g.Gain.Overturn)).Select(g => g.By == 0));

    static Cell HeadOn(Match[] m) => Share(m.SelectMany(x => x.Kills).Where(k => k.Gun).Select(k => k.HeadOn));

    /// <summary>Fights still whole at <see cref="SpentBy"/>, cut in thirds by what the jet's side had spent: how often the third that spent most (or least) won.</summary>
    static Cell Spending(Match[] m, int jet, bool most)
    {
        var v = m.Where(x => x.Winner >= 0 && x.Pass >= 0f && x.Seats.All(s => !float.IsNaN(s.Spent)))
                 .Select(x => (Spent: x.Seats.Where(s => s.Jet == jet).Average(s => s.Spent), Won: x.Won(jet))).OrderBy(x => x.Spent).ToArray();
        return Share((most ? v.TakeLast(v.Length / 3) : v.Take(v.Length / 3)).Select(x => x.Won));
    }

    static Cell Share(IEnumerable<bool> of)
    {
        int n = 0, yes = 0;
        foreach (bool b in of) { n++; if (b) yes++; }
        float p = (float)yes / Math.Max(n, 1);
        return n < 50 ? new($"too few ({n})", null) : new($"{p * 100f:0}% ±{196f * MathF.Sqrt(p * (1f - p) / n):0} ({n:N0})", p * 100f);
    }

    static Cell Whole(float value, string unit = "") => float.IsNaN(value) ? new("-", null) : new($"{value:0}{unit}", value);

    static float Median(IEnumerable<float> of)
    {
        var v = of.OrderBy(x => x).ToArray();
        return v.Length == 0 ? float.NaN : v[v.Length / 2];
    }

    /// <summary>The first <paramref name="n"/> seeds whose jet draw is rate jets against radius jets, or one of each on both teams.</summary>
    static Match[] Fly(int size, bool mixed, int n, int first = FirstSeed)
    {
        var seeds = new List<int>(n);
        for (int seed = first; seeds.Count < n; seed++)
        {
            var jets = MatchSetup.Jets(SimRun.GameStart(seed, size));
            int a = jets.Take(size).Count(j => j == AircraftType.RateJet), b = jets.Skip(size).Count(j => j == AircraftType.RateJet);
            if (mixed ? a == 1 && b == 1 : a + b == size && a % size == 0) seeds.Add(seed);
        }
        var res = new Match[n];
        Parallel.For(0, n, k => res[k] = Watch(MatchSetup.Create(SimRun.GameStart(seeds[k], size), Terrain.Shared)));
        return res;
    }

    static Match Watch(World w)
    {
        var jets = w.Aircraft.ToArray();
        var m = new Match { Seats = jets.Select(j => new Seat { Jet = j.Type == AircraftType.RateJet ? 0 : 1, Team = j.Team }).ToArray() };
        int Jet(Aircraft a) => a.Type == AircraftType.RateJet ? 0 : 1;
        var pairs = (from a in jets from b in jets where a.Team == 0 && b.Team == 1 select (Jets: new[] { a, b }, Position: new PositionGains())).ToArray();
        var traces = pairs.Select(_ => new List<float[]>()).ToArray();
        bool[] closing = new bool[pairs.Length], gone = new bool[pairs.Length];
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            foreach (var e in w.Events)
            {
                if (e.Type != SimEventType.Kill || e.ActorId < 0) continue;
                Aircraft by = w.Get(e.ActorId), on = w.Get(e.TargetId);
                m.Kills.Add((Jet(by), Jet(on), e.Text.EndsWith("guns"), SimMath.Angle(on.Forward, by.Position - on.Position) < 60f * SimMath.Deg2Rad));
            }
            w.Events.Clear();
            for (int k = 0; k < pairs.Length; k++)
            {
                var p = pairs[k].Jets;
                if (!p[0].Alive || !p[1].Alive) { if (!gone[k]) { gone[k] = true; pairs[k].Position.Dead(w.Time, p[0].Alive ? 0 : p[1].Alive ? 1 : -1); } continue; }
                var gap = p[1].Position - p[0].Position;
                bool now = Vector3.Dot(p[1].Velocity - p[0].Velocity, gap) < 0f;
                if (m.Pass < 0f && closing[k] && !now && gap.Length() < 2000f) // the fight's first pass, as in SimRun
                {
                    m.Pass = w.Time;
                    for (int i = 0; i < jets.Length; i++) if (jets[i].Alive) { m.Seats[i].AtPass = jets[i].EnergyHeight; m.Seats[i].Kt = jets[i].Speed * 1.94384f; }
                }
                closing[k] = now;
                if (m.Pass < 0f) continue;
                int had = pairs[k].Position.Gains.Count;
                if (TraceOut != null) TraceTick(w, traces[k], p, Jet);
                pairs[k].Position.Tick(w.Time, p);
                if (pairs[k].Position.Gains.Count > had) { var g = pairs[k].Position.Gains[^1]; if (TraceOut != null) TraceGain(traces[k], p, g, Jet); m.Gains.Add((Jet(p[g.Jet]), Jet(p[1 - g.Jet]), g)); }
            }
            if (m.Pass < 0f) continue;
            for (int i = 0; i < jets.Length; i++)
            {
                var s = m.Seats[i];
                if (!jets[i].Alive || s.AtPass <= 0f) continue;
                if (float.IsNaN(s.Spent) && w.Time - m.Pass >= SpentBy) s.Spent = s.AtPass - jets[i].EnergyHeight;
                if (float.IsNaN(s.Later) && w.Time - m.Pass >= SpentLater) s.Later = s.AtPass - jets[i].EnergyHeight;
            }
        }
        foreach (var (p, pos) in pairs)
        {
            if (p[0].Alive != p[1].Alive) pos.Dead(w.Time, p[0].Alive ? 0 : 1); // the kill that ended the fight, or one already told
            for (int i = 0; i < pos.Gains.Count; i++) if (Jet(p[0]) != Jet(p[1])) m.Lasting.Add((Jet(p[pos.Gains[i].Jet]), pos.Gains[i].Kind, pos.Held[i]));
        }
        m.Winner = w.Winner; m.Length = w.Time;
        return m;
    }

    // Trace: how a position gain came about. One line a gain: rate jet's numbers then the radius jet's, over the rise (from when the lead changed hands, 20 s at most).
    static readonly string TraceOut = Environment.GetEnvironmentVariable("TRACE_GAINS");
    static readonly object TraceLock = new object();
    static void TraceTick(World w, List<float[]> t, Aircraft[] p, Func<Aircraft, int> jet)
    {
        if (w.Ticks % 15 != 0 || jet(p[0]) == jet(p[1])) return;
        var r = jet(p[0]) == 0 ? p[0] : p[1]; var x = jet(p[0]) == 0 ? p[1] : p[0];
        float Turn(Aircraft a) => Vector3.Cross(a.Velocity, a.Acceleration).Length() / Math.Max(a.Velocity.LengthSquared(), 1f) * SimMath.Rad2Deg;
        float Yaw(Aircraft a) => Vector3.Cross(a.Velocity, a.Acceleration).Y / Math.Max(a.Velocity.LengthSquared(), 1f) * SimMath.Rad2Deg;
        float offR = SimMath.Angle(r.Forward, x.Position - r.Position) * SimMath.Rad2Deg, offX = SimMath.Angle(x.Forward, r.Position - x.Position) * SimMath.Rad2Deg;
        float lead = offX - offR;
        if (t.Count > 0 && t[^1][0] * lead <= 0f) t.Clear();
        t.Add(new[] { lead, r.Speed, x.Speed, Turn(r), Turn(x), Yaw(r) * Yaw(x), r.Position.Y, x.Position.Y, Vector3.Distance(r.Position, x.Position), offR, offX, r.Body.G, x.Body.G, r.Body.Alpha * SimMath.Rad2Deg, x.Body.Alpha * SimMath.Rad2Deg });
        if (t.Count > 80) t.RemoveAt(0);
    }
    static void TraceGain(List<float[]> t, Aircraft[] p, PositionGains.Gain g, Func<Aircraft, int> jet)
    {
        if (t.Count == 0) return;
        float Avg(int i) => t.Average(x => x[i]);
        var v = new List<float> { jet(p[g.Jet]), g.Kind, g.Overturn ? 1 : 0, t.Count / 4f };
        for (int i = 1; i < 15; i++) if (i != 5) v.Add(Avg(i));
        v.Add(t[^1][8]); v.Add(t[^1][9]); v.Add(t[^1][10]); v.Add(t[0][8]); v.Add(t.Average(x => MathF.Abs(x[8] < 3000f ? 1f : 0f)));
        lock (TraceLock) File.AppendAllText(TraceOut, string.Join("\t", v.Select(x => x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))) + "\n");
    }
}
