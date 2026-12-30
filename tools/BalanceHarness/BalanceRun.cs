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

/// <summary>
/// The balance benchmark (owner, 2026-12-30: 2v2 is the main score, 1v1 the check; the jets should have "two distinct personalities"): who wins, who gains position in its own circle
/// (<see cref="PositionGains"/>), how much energy each has spent after the first pass, whether spending it wins, and whether each
/// jet's wins come early or late. The game's own bot matches, nothing set: two rate jets against two radius jets, 1v1, and mixed pairs.
/// </summary>
static class BalanceRun
{
    const int FirstSeed = 300001;
    const float SpentBy = 10f, SpentLater = 30f; // s after the first pass
    static readonly (float From, float To, string Name)[] Ends = { (0f, 30f, "within 30 s of the first pass"), (30f, 60f, "30 to 60 s after it"), (60f, float.MaxValue, "later") };

    sealed class Seat { public int Jet, Team; public float AtPass, Spent = float.NaN, Later = float.NaN; }
    sealed class Match
    {
        public int Winner; public float Pass = -1f, Length;
        public Seat[] Seats;
        public List<(int By, int On, bool Gun, bool HeadOn)> Kills = new();
        public List<(int By, int On, PositionGains.Gain Gain)> Gains = new();
        public bool Won(int jet) => Seats.Any(s => s.Jet == jet && s.Team == Winner);
    }

    /// <summary>The report for bots of <paramref name="level"/>, with its picture beside it.</summary>
    public static int Run(int fights, int level, string outPath)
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
        void Line(string name, string goal, Func<Match[], string> f, bool inMixed = true) => md.AppendLine($"| {name} | {goal} | {f(two)} | {f(one)} | {(inMixed ? f(mixed) : "")} |");
        Line("Fights won", "50%", m => Share(m.Where(x => x.Winner >= 0).Select(x => x.Won(0))), false);
        Line("Position gained in two-circle turning", "70%", m => Gained(m, 1, false));
        Line("Position gained in one-circle turning", "30%", m => Gained(m, -1, false));
        Line("Overturns, two-circle", "", m => Gained(m, 1, true));
        Line("Overturns, one-circle", "", m => Gained(m, -1, true));
        Line("Kills of the other type", "", m => Share(m.SelectMany(x => x.Kills).Where(k => k.By != k.On).Select(k => k.By == 0)));
        foreach (var (from, to, name) in Ends)
            Line($"Fights won, of those that end {name}", "", m => Share(m.Where(x => x.Winner >= 0 && x.Pass >= 0f && x.Length - x.Pass >= from && x.Length - x.Pass < to).Select(x => x.Won(0))), false);
        md.AppendLine();
        md.AppendLine("A rate jet that plays the long game wins more of the late fights than of the early ones.");
        md.AppendLine();
        md.AppendLine("| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |");
        md.AppendLine("|---|---|---|---|");
        void Both(string name, Func<Match[], int, string> f, bool inMixed = true) => md.AppendLine($"| {name} | {f(two, 0)} / {f(two, 1)} | {f(one, 0)} / {f(one, 1)} | {(inMixed ? $"{f(mixed, 0)} / {f(mixed, 1)}" : "")} |");
        Both("Energy height at the first pass, m", (m, j) => $"{Median(Of(m, j).Select(s => s.AtPass)):0}");
        Both($"Spent {SpentBy:0} s after it", (m, j) => $"{Median(Of(m, j).Where(s => !float.IsNaN(s.Spent)).Select(s => s.Spent / s.AtPass)) * 100f:0}%");
        Both($"Spent {SpentLater:0} s after it", (m, j) => $"{Median(Of(m, j).Where(s => !float.IsNaN(s.Later)).Select(s => s.Later / s.AtPass)) * 100f:0}%");
        Both($"Won, by the third that had spent least at {SpentBy:0} s", (m, j) => Spending(m, j, false), false);
        Both($"Won, by the third that had spent most at {SpentBy:0} s", (m, j) => Spending(m, j, true), false);
        Both("Time from the first pass to its wins, median s", (m, j) => $"{Median(m.Where(x => x.Winner >= 0 && x.Pass >= 0f && x.Won(j)).Select(x => x.Length - x.Pass)):0}", false);
        md.AppendLine();
        md.AppendLine($"Gun kills head-on: rate pair v radius pair {HeadOn(two)}, 1v1 {HeadOn(one)}, mixed pairs {HeadOn(mixed)}. Over before a first pass: 1v1 {one.Count(x => x.Pass < 0f) * 100f / fights:0}%, pairs {two.Count(x => x.Pass < 0f) * 100f / fights:0}%.");
        Console.Write(md);
        if (outPath == null) return 0;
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
        return 0;
    }

    static IEnumerable<Seat> Of(Match[] m, int jet) => m.Where(x => x.Pass >= 0f).SelectMany(x => x.Seats).Where(s => s.Jet == jet && s.AtPass > 0f);

    static string Gained(Match[] m, int kind, bool overturns) =>
        Share(m.SelectMany(x => x.Gains).Where(g => g.By != g.On && g.Gain.Kind == kind && (!overturns || g.Gain.Overturn)).Select(g => g.By == 0));

    static string HeadOn(Match[] m) => Share(m.SelectMany(x => x.Kills).Where(k => k.Gun).Select(k => k.HeadOn));

    /// <summary>Fights still whole at <see cref="SpentBy"/>, cut in thirds by what the jet's side had spent: how often the third that spent most (or least) won.</summary>
    static string Spending(Match[] m, int jet, bool most)
    {
        var v = m.Where(x => x.Winner >= 0 && x.Pass >= 0f && x.Seats.All(s => !float.IsNaN(s.Spent)))
                 .Select(x => (Spent: x.Seats.Where(s => s.Jet == jet).Average(s => s.Spent), Won: x.Won(jet))).OrderBy(x => x.Spent).ToArray();
        return Share((most ? v.TakeLast(v.Length / 3) : v.Take(v.Length / 3)).Select(x => x.Won));
    }

    static string Share(IEnumerable<bool> of)
    {
        int n = 0, yes = 0;
        foreach (bool b in of) { n++; if (b) yes++; }
        float p = (float)yes / Math.Max(n, 1);
        return n < 50 ? $"too few ({n})" : $"{p * 100f:0}% ±{196f * MathF.Sqrt(p * (1f - p) / n):0} ({n:N0})";
    }

    static float Median(IEnumerable<float> of)
    {
        var v = of.OrderBy(x => x).ToArray();
        return v.Length == 0 ? 0f : v[v.Length / 2];
    }

    /// <summary>The first <paramref name="n"/> seeds whose jet draw is rate jets against radius jets, or one of each on both teams.</summary>
    static Match[] Fly(int size, bool mixed, int n)
    {
        var seeds = new List<int>(n);
        for (int seed = FirstSeed; seeds.Count < n; seed++)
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
        var closing = new bool[pairs.Length];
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
                if (!p[0].Alive || !p[1].Alive) continue;
                var gap = p[1].Position - p[0].Position;
                bool now = Vector3.Dot(p[1].Velocity - p[0].Velocity, gap) < 0f;
                if (m.Pass < 0f && closing[k] && !now && gap.Length() < 2000f) // the fight's first pass, as in SimRun
                {
                    m.Pass = w.Time;
                    for (int i = 0; i < jets.Length; i++) if (jets[i].Alive) m.Seats[i].AtPass = jets[i].EnergyHeight;
                }
                closing[k] = now;
                if (m.Pass < 0f) continue;
                int had = pairs[k].Position.Gains.Count;
                pairs[k].Position.Tick(w.Time, p);
                if (pairs[k].Position.Gains.Count > had) { var g = pairs[k].Position.Gains[^1]; m.Gains.Add((Jet(p[g.Jet]), Jet(p[1 - g.Jet]), g)); }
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
        m.Winner = w.Winner; m.Length = w.Time;
        return m;
    }
}
