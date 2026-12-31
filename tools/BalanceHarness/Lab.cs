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
    /// <summary>What the changed jets can do, without bots, at 13,000 ft: `... -- feel`.</summary>
    /// <summary>What a jet's turn is made of at 13,000 ft: the best turn it can hold (deg/s), and the tightest circle of a full normal pull and of a held turn (ft).</summary>
    public static (float Held, float Tight, float HeldTight) Shape(AircraftDef d)
    {
        var em = AllTheCircles.Sim.Flight.EmDiagram.For(d.Frame, d.Fbw, 4000f, 0f, 0f);
        const float Ft = 3.28084f;
        return (em.SustainedRate * SimMath.Rad2Deg, em.Points.Where(p => p.Envelope > 0f).Min(p => p.Speed / p.Envelope) * Ft,
            em.Points.Where(p => p.Sustained > 0f).Min(p => p.Speed / p.Sustained) * Ft);
    }

    public static int Feel()
    {
        var (a, b) = (Shape(AircraftDefs.RateJet), Shape(AircraftDefs.RadiusJet));
        // The g override's quick pull: the wing to the edge of its useful lift (MaxAlpha) and g to OverG x the limit.
        static float Over(AircraftDef d)
        {
            if (d.Fbw.GAlphaFrom > 0f) return Shape(d).Tight;
            var c = d.Fbw.Clone(); c.PullShare = Math.Max(c.PullShare, c.MaxAlpha / d.Frame.Lift.CriticalAngle); c.MaxG *= c.OverG;
            return Shape(new AircraftDef { Type = d.Type, Name = d.Name, Look = d.Look, Frame = d.Frame, Fbw = c }).Tight;
        }
        float oa = Over(AircraftDefs.RateJet), ob = Over(AircraftDefs.RadiusJet);
        Console.WriteLine(FormattableString.Invariant($"GAP held turn {a.Held:0.0} v {b.Held:0.0} deg/s = {a.Held - b.Held:0.0} | tightest circle {a.Tight:0} v {b.Tight:0} ft = {a.Tight - b.Tight:0} | with override {oa:0} v {ob:0} = {oa - ob:0} | tightest held circle {a.HeldTight:0} v {b.HeldTight:0} ft = {a.HeldTight - b.HeldTight:0}"));
        foreach (var d in AircraftDefs.All)
        {
            var em = AllTheCircles.Sim.Flight.EmDiagram.For(d.Frame, d.Fbw, 4000f, 0f, 0f);
            var turn = AllTheCircles.Sim.Flight.LevelTurn.Fly(d.Frame, d.Fbw);
            const float Kt = 1.94384f, Ft = 3.28084f;
            float R(float rate, float v) => v / rate * Ft;
            Console.WriteLine($"{d.Name,-10} hardest turn {em.CornerRate * SimMath.Rad2Deg:0.0} deg/s at {em.CornerSpeed * Kt:0} kt ({R(em.CornerRate, em.CornerSpeed):0} ft radius) | held turn {em.SustainedRate * SimMath.Rad2Deg:0.0} deg/s at {em.SustainedSpeed * Kt:0} kt ({R(em.SustainedRate, em.SustainedSpeed):0} ft) | normal-pull 180 {turn.Seconds:0.0} s, leaves with {turn.ExitShare * 100 / 1.2f:0}% of its speed | top {em.TopSpeed * Kt:0} kt");
        }
        return 0;
    }

    /// <summary>`-- levers`: from the one shared jet, every number of the jet up and down 20%, and what that does to the best held turn and the tightest circle, no bots.</summary>
    public static int Levers()
    {
        Trial.Common();
        var d = AircraftDefs.RateJet; var b0 = Shape(d);
        Console.WriteLine(FormattableString.Invariant($"number\tvalue\theld -20%\theld +20%\ttight -20%\ttight +20%\theldtight -20%\theldtight +20%\t(shared jet: held {b0.Held:0.00} deg/s, tightest circle {b0.Tight:0} ft, tightest held circle {b0.HeldTight:0} ft)"));
        foreach (var o in new object[] { d.Frame, d.Fbw })
            foreach (var f in o.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                object old = f.GetValue(o);
                object New(float k) => old switch
                {
                    float x when x != 0f => x * k,
                    AllTheCircles.Sim.Flight.LiftCurve c => new AllTheCircles.Sim.Flight.LiftCurve { Slope = c.Slope * k, SeparatedLift = c.SeparatedLift * k, Points = c.Points.Select(p => p * k).ToArray() },
                    _ => null,
                };
                if (New(1f) == null) continue;
                f.SetValue(o, New(0.8f)); var lo = Shape(d); f.SetValue(o, New(1.2f)); var hi = Shape(d); f.SetValue(o, old);
                string P(float v, float v0) => FormattableString.Invariant($"{100f * (v / v0 - 1f):+0.0;-0.0;0}");
                Console.WriteLine(FormattableString.Invariant($"{f.Name}\t{(old is float y ? y : 1f):0.###}\t{P(lo.Held, b0.Held)}\t{P(hi.Held, b0.Held)}\t{P(lo.Tight, b0.Tight)}\t{P(hi.Tight, b0.Tight)}\t{P(lo.HeldTight, b0.HeldTight)}\t{P(hi.HeldTight, b0.HeldTight)}"));
            }
        return 0;
    }

    public static int Lab(List<string> args)
    {
        string Opt(string key, string or) => args.FirstOrDefault(a => a.StartsWith(key + "="))?[(key.Length + 1)..] ?? or;
        int n = int.Parse(args[0]), seed = int.Parse(Opt("seed", "500001")), size = int.Parse(Opt("size", "2"));
        BotLevels.Default = args.Contains("medium") ? 1 : 2;
        var m = Fly(size, false, n, seed);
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
        if (args.Contains("raw")) // counts, to add up over many pilots: rate wins, decided, then rate's and all gains in two and one circle, and the same held 3 s, seconds after the first pass
        {
            (int, int) N(int kind) { var g = m.SelectMany(x => x.Gains).Where(g => g.By != g.On && g.Gain.Kind == kind).ToArray(); return (g.Count(x => x.By == 0), g.Length); }
            (int, int) L(int kind) { var g = m.SelectMany(x => x.Lasting).Where(x => x.Kind == kind && x.Held >= 3f).ToArray(); return (g.Count(x => x.By == 0), g.Length); }
            Console.WriteLine($"RAW {decided.Count(x => x.Won(0))} {decided.Length} {N(1).Item1} {N(1).Item2} {N(-1).Item1} {N(-1).Item2} {L(1).Item1} {L(1).Item2} {L(-1).Item1} {L(-1).Item2} {m.Sum(x => (int)x.Length)} {m.SelectMany(x => x.Kills).Count(k => k.Gun)} {m.SelectMany(x => x.Kills).Count()}");
            return 0;
        }
        double miss = Math.Sqrt((Math.Pow(win.P - 50, 2) + Math.Pow(two.P - 70, 2) + Math.Pow(one.P - 30, 2)) / 3);
        double Lasting(int kind) { var g = m.SelectMany(x => x.Lasting).Where(x => x.Kind == kind && x.Held >= 3f).ToArray(); return 100.0 * g.Count(x => x.By == 0) / Math.Max(g.Length, 1); }
        double two3 = Lasting(1), one3 = Lasting(-1);
        double Kt(int jet) => m.SelectMany(x => x.Seats).Where(s => s.Jet == jet && s.Kt > 0f).Select(s => (double)s.Kt).OrderBy(x => x).DefaultIfEmpty(0).ElementAt(m.SelectMany(x => x.Seats).Count(s => s.Jet == jet && s.Kt > 0f) / 2);
        var kills = m.SelectMany(x => x.Kills).Where(k => k.By != k.On).ToArray();
        double Pct(int a, int b) => 100.0 * a / Math.Max(b, 1);
        double length = m.Select(x => (double)x.Length).OrderBy(x => x).ElementAt(n / 2);
        float quick = m.Count(x => x.Winner >= 0 && x.Pass >= 0 && x.Length - x.Pass < 60);
        double quickWin = Pct(m.Count(x => x.Winner >= 0 && x.Pass >= 0 && x.Length - x.Pass < 60 && x.Won(0)), (int)quick), longWin = Pct(m.Count(x => x.Winner >= 0 && x.Pass >= 0 && x.Length - x.Pass >= 60 && x.Won(0)), m.Count(x => x.Winner >= 0 && x.Pass >= 0 && x.Length - x.Pass >= 60));
        string trial = Environment.GetEnvironmentVariable("TRIAL") ?? "", bots = args.Contains("medium") ? "medium" : Trial.Bots ?? "R22", name = Opt("name", trial.Length == 0 ? "today" : trial);
        Console.WriteLine($"{name} | {bots} {size}v{size} {n} from {seed} | wins {win.P:0} ±{win.E:0}  two {two.P:0} ±{two.E:0}  one {one.P:0} ±{one.E:0} | miss {miss:0.0}  split {two.P - one.P:0} | held 3 s: two {two3:0} one {one3:0} | pass at {Kt(0):0} v {Kt(1):0} kt | draws {Pct(n - decided.Length, n):0}%  guns {Pct(kills.Count(k => k.Gun), kills.Length):0}% (head-on {Pct(kills.Count(k => k.Gun && k.HeadOn), kills.Count(k => k.Gun)):0}%)  length {length:0} s  rate wins under/over 60 s {quickWin:0}/{longWin:0} ({Pct((int)quick, n):0}% quick)  gains {two.N}/{one.N}");
        if (Opt("out", null) is { } o)
        {
            var (ja, jb) = (Shape(AircraftDefs.RateJet), Shape(AircraftDefs.RadiusJet));
            if (!File.Exists(o)) File.WriteAllText(o, "name\ttrial\tbots\tsize\tn\tseed\twins\ttwo\tone\tmiss\tsplit\tdraws\tguns\theadon\tlength\tquickwin\tlongwin\tquick\ttwo3\tone3\tratekt\tradiuskt\trateheld\tradiusheld\tratetight\tradiustight\n");
            File.AppendAllText(o, FormattableString.Invariant($"{name}\t{trial}\t{bots}\t{size}\t{n}\t{seed}\t{win.P:0.0}\t{two.P:0.0}\t{one.P:0.0}\t{miss:0.0}\t{two.P - one.P:0.0}\t{Pct(n - decided.Length, n):0.0}\t{Pct(kills.Count(k => k.Gun), kills.Length):0.0}\t{Pct(kills.Count(k => k.Gun && k.HeadOn), kills.Count(k => k.Gun)):0.0}\t{length:0}\t{quickWin:0.0}\t{longWin:0.0}\t{Pct((int)quick, n):0.0}\t{two3:0.0}\t{one3:0.0}\t{Kt(0):0}\t{Kt(1):0}\t{ja.Held:0.0}\t{jb.Held:0.0}\t{ja.Tight:0}\t{jb.Tight:0}\n"));
        }
        return 0;
    }
}
