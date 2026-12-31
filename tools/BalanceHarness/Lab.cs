using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AllTheCircles.Sim;

/// <summary>
/// Branch balance-lab only: the balance benchmark's three goals for one set of changes (sim/Trial.cs), on one line.
///   ... -- lab 300 [seed=500001] [size=2] [name=...] [out=trials.tsv]
/// Same fights and same measures as `balance`; seed 300001 gives exactly its rate pair v radius pair row. ± counts a fight as one sample
/// for gains too, since those of one fight go together, so it is wider than the benchmark's.
/// </summary>
static partial class BalanceRun
{
    /// <summary>What a jet is at 4,000 m: its corner, its best held turn, and what a full 180 leaves.</summary>
    static string Feel(AircraftDef d)
    {
        var e = AllTheCircles.Sim.Flight.EmDiagram.For(d.Frame, d.Fbw, 4000f, 0f, 0f);
        var l = AllTheCircles.Sim.Flight.LevelTurn.Fly(d.Frame, d.Fbw);
        const float k = 1.94384f, r = 57.29578f;
        return $"{d.Name}: corner {e.CornerSpeed * k:0} kt {e.CornerRate * r:0.0}/s {e.CornerSpeed / e.CornerRate:0} m; held {e.SustainedSpeed * k:0} kt {e.SustainedRate * r:0.0}/s {e.SustainedSpeed / Math.Max(e.SustainedRate, 0.01f):0} m; 180 in {l.Seconds:0.0} s, out at {l.Exit * k:0} kt ({l.ExitShare * 100:0}%); top {e.TopSpeed * k:0} kt";
    }

    public static int Lab(List<string> args)
    {
        string Opt(string key, string or) => args.FirstOrDefault(a => a.StartsWith(key + "="))?[(key.Length + 1)..] ?? or;
        int n = int.Parse(args[0]), seed = int.Parse(Opt("seed", "500001")), size = int.Parse(Opt("size", "2"));
        BotLevels.Default = args.Contains("medium") ? 1 : 2;
        var m = Fly(size, false, n, seed);
        if (PositionGains.Dump != null) File.WriteAllLines(Environment.GetEnvironmentVariable("GAINS"), PositionGains.Dump);
        if (Environment.GetEnvironmentVariable("FEEL") != null) { foreach (var d in AircraftDefs.All) Console.WriteLine("  " + Feel(d)); }
        var decided = m.Where(x => x.Winner >= 0).ToArray();
        var win = (P: 100.0 * decided.Count(x => x.Won(0)) / Math.Max(decided.Length, 1), E: 0.0);
        win.E = 1.96 * Math.Sqrt(win.P * (100 - win.P) / Math.Max(decided.Length, 1));
        (double P, double E, int N) Gains(int kind)
        {
            var per = m.Select(x => x.Gains.Where(g => g.By != g.On && g.Gain.Kind == kind).ToArray()).Select(g => (Y: g.Count(x => x.By == 0), N: g.Length)).ToArray();
            double total = Math.Max(per.Sum(x => x.N), 1), p = per.Sum(x => x.Y) / total;
            return (100 * p, 196 * Math.Sqrt(per.Sum(x => Math.Pow(x.Y - p * x.N, 2))) / total, (int)total);
        }
        var two = Gains(1); var one = Gains(-1);
        double miss = Math.Sqrt((Math.Pow(win.P - 50, 2) + Math.Pow(two.P - 70, 2) + Math.Pow(one.P - 30, 2)) / 3);
        var kills = m.SelectMany(x => x.Kills).Where(k => k.By != k.On).ToArray();
        double Pct(int a, int b) => 100.0 * a / Math.Max(b, 1);
        double length = m.Select(x => (double)x.Length).OrderBy(x => x).ElementAt(n / 2);
        float quick = m.Count(x => x.Winner >= 0 && x.Pass >= 0 && x.Length - x.Pass < 60);
        double quickWin = Pct(m.Count(x => x.Winner >= 0 && x.Pass >= 0 && x.Length - x.Pass < 60 && x.Won(0)), (int)quick), longWin = Pct(m.Count(x => x.Winner >= 0 && x.Pass >= 0 && x.Length - x.Pass >= 60 && x.Won(0)), m.Count(x => x.Winner >= 0 && x.Pass >= 0 && x.Length - x.Pass >= 60));
        string trial = Environment.GetEnvironmentVariable("TRIAL") ?? "", bots = args.Contains("medium") ? "medium" : Trial.Bots ?? "G20", name = Opt("name", trial.Length == 0 ? "today" : trial);
        Console.WriteLine($"{name} | {bots} {size}v{size} {n} from {seed} | wins {win.P:0} ±{win.E:0}  two {two.P:0} ±{two.E:0}  one {one.P:0} ±{one.E:0} | miss {miss:0.0}  split {two.P - one.P:0} | draws {Pct(n - decided.Length, n):0}%  guns {Pct(kills.Count(k => k.Gun), kills.Length):0}% (head-on {Pct(kills.Count(k => k.Gun && k.HeadOn), kills.Count(k => k.Gun)):0}%)  length {length:0} s  rate wins under/over 60 s {quickWin:0}/{longWin:0} ({Pct((int)quick, n):0}% quick)  gains {two.N}/{one.N}");
        if (Opt("out", null) is { } o)
        {
            if (!File.Exists(o)) File.WriteAllText(o, "name\ttrial\tbots\tsize\tn\tseed\twins\ttwo\tone\tmiss\tsplit\tdraws\tguns\theadon\tlength\tquickwin\tlongwin\tquick\n");
            File.AppendAllText(o, FormattableString.Invariant($"{name}\t{trial}\t{bots}\t{size}\t{n}\t{seed}\t{win.P:0.0}\t{two.P:0.0}\t{one.P:0.0}\t{miss:0.0}\t{two.P - one.P:0.0}\t{Pct(n - decided.Length, n):0.0}\t{Pct(kills.Count(k => k.Gun), kills.Length):0.0}\t{Pct(kills.Count(k => k.Gun && k.HeadOn), kills.Count(k => k.Gun)):0.0}\t{length:0}\t{quickWin:0.0}\t{longWin:0.0}\t{Pct((int)quick, n):0.0}\n"));
        }
        return 0;
    }
}
