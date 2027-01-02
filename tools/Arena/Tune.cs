using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// Evolves a generation's numbers. A spec file:
    ///   gen Gen2              the generation; "start FILE" for numbers to begin from
    ///   against Gen1 Gen2     the opponents, shared evenly
    ///   size 1                jets a side;  "jets RR|XX|R|X" for one pairing: both rate, both radius, it in the rate jet or in the radius jet against the other
    ///   people 14             candidates a round;  "seeds 12" new seeds a round for each opponent;  "minutes 10"
    ///   out best.txt          the mean, written after every round
    ///   x BotPatience 5 40 [log]   a number to move, between bounds
    /// CMA-ES with a diagonal covariance (sep-CMA-ES): ranks only, so the noise of a few hundred fights is tolerable, and the
    /// answer is the mean of the population, never the luckiest member. Every candidate of a round flies the same fresh seeds.
    /// Confirm what it finds with "vs" on seeds of your own: its seeds start at 10,000,000.
    /// </summary>
    static class Tune
    {
        internal sealed class Axis { public string Name; public double Lo, Hi; public bool Log; public double From(double u) { u = Math.Clamp(u, 0, 1); return Log ? Lo * Math.Pow(Hi / Lo, u) : Lo + (Hi - Lo) * u; } public double To(double v) => Math.Clamp(Log ? Math.Log(Math.Max(v, Lo) / Lo) / Math.Log(Hi / Lo) : (v - Lo) / (Hi - Lo), 0, 1); }

        public static int Run(List<string> args, Terrain terrain, int threads)
        {
            string gen = null, outFile = "best.txt", jets = null; int size = 1, people = 14, seeds = 12, perch = 0, match = 1, seed0 = 10_000_000; double minutes = 10, step = 0.18;
            var foes = new List<Entrant>(); var axes = new List<Axis>(); var fixedSet = new Settings();
            foreach (var raw in File.ReadAllLines(args[0]))
            {
                var p = raw.Split('#')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                double D(int i) => double.Parse(p[i], CultureInfo.InvariantCulture);
                switch (p[0])
                {
                    case "gen": gen = p[1]; break;
                    case "start": foreach (var kv in Entrant.Parse($"{gen}@{p[1]}").Set.Values) fixedSet.Values[kv.Key] = kv.Value; break;
                    case "against": foes.AddRange(p.Skip(1).Select(Entrant.Parse)); break;
                    case "size": size = (int)D(1); break;
                    case "jets": jets = p[1]; break;
                    case "perch": perch = (int)D(1); match = p.Length > 2 ? (int)D(2) : 1; break; // starts behind (Perch.cs): this many pairs a seed and opponent, and whole matches beside them (1) or not (0); one pairing (jets) only
                    case "people": people = (int)D(1); break;
                    case "seeds": seeds = (int)D(1); break;
                    case "seed0": seed0 = (int)D(1); break;
                    case "minutes": minutes = D(1); break;
                    case "step": step = D(1); break;
                    case "out": outFile = p[1]; break;
                    case "x": axes.Add(new Axis { Name = p[1], Lo = D(2), Hi = D(3), Log = p.Length > 4 && p[4] == "log" }); break;
                    default: throw new ArgumentException(raw);
                }
            }
            int n = axes.Count, mu = people / 2;
            var defaults = Defaults(gen);
            // A pairing's own number starts from the common one, one for matches of teams from the pairing's.
            double Start(Axis x) => StartOf(x.Name, fixedSet, defaults);
            var mean = axes.Select(x => x.To(Start(x))).ToArray();
            var w = Enumerable.Range(0, mu).Select(i => Math.Log(mu + 0.5) - Math.Log(i + 1)).ToArray();
            double ws = w.Sum(); for (int i = 0; i < mu; i++) w[i] /= ws;
            double mueff = 1 / w.Sum(x => x * x), cs = (mueff + 2) / (n + mueff + 3), ds = 1 + cs + 2 * Math.Max(0, Math.Sqrt((mueff - 1) / (n + 1)) - 1);
            double cc = 4.0 / (n + 4), c1 = 2 / ((n + 1.3) * (n + 1.3) + mueff) * (n + 2) / 3, cmu = Math.Min(1 - c1, 2 * (mueff - 2 + 1 / mueff) / ((n + 2.0) * (n + 2) + mueff) * (n + 2) / 3);
            double chi = Math.Sqrt(n) * (1 - 1.0 / (4 * n) + 1.0 / (21.0 * n * n)), sigma = step;
            var C = Enumerable.Repeat(1.0, n).ToArray(); var ps = new double[n]; var pc = new double[n];
            var rng = new Random(seed0 + n);
            double Gauss() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Settings SetOf(double[] u) { var s = new Settings(); foreach (var kv in fixedSet.Values) s.Values[kv.Key] = kv.Value; for (int i = 0; i < n; i++) s.Values[axes[i].Name] = (float)axes[i].From(u[i]); return s; }
            void Save(string note) => File.WriteAllText(outFile, $"# {note}\n" + string.Concat(SetOf(mean).Values.Select(kv => $"{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}\n")));
            for (int round = 0; clock.Elapsed.TotalMinutes < minutes; round++)
            {
                var z = new double[people][]; var u = new double[people][]; var bouts = new List<Bout>(); var of = new List<int>();
                for (int k = 0; k < people; k++)
                {
                    z[k] = axes.Select(_ => Gauss()).ToArray();
                    if (k % 2 == 1) z[k] = z[k - 1].Select(v => -v).ToArray(); // mirrored
                    u[k] = Enumerable.Range(0, n).Select(i => mean[i] + sigma * Math.Sqrt(C[i]) * z[k][i]).ToArray();
                }
                for (int s = 0; s < seeds; s++)
                    for (int k = 0; k < people; k++)
                        for (int f = 0; f < foes.Count; f++)
                        {
                            // Each foe has seeds of its own: a foe named twice to weigh more would otherwise fly the very same fights twice.
                            var me = Entrant.Of(gen, SetOf(u[k]), $"#{k}"); int seed = seed0 + 1000 * f + round * seeds + s;
                            if (match > 0) Card.Add(bouts, me, foes[f], seed, size, jets);
                            for (int q = 0; q < perch; q++)
                                for (int seat = 0; seat < 2; seat++) bouts.Add(Perch.Of(me, foes[f], seed + 500_000 * (q + 1), (seed + q) % 3, seat, jets == "R" ? "RX" : jets == "X" ? "XR" : jets));
                            while (of.Count < bouts.Count) of.Add(k);
                        }
                Score(null);
                void Score(List<int> side)
                {
                    var r = Flier.FlyAll(bouts, terrain, threads);
                    var sum = new double[people]; var cnt = new int[people];
                    for (int i = 0; i < r.Length; i++) if (!r[i].Void) { sum[of[i]] += r[i].Score(side == null ? i % 2 : side[i]); cnt[of[i]]++; }
                    // Outside the bounds costs a little, so the mean comes back in.
                    var score = Enumerable.Range(0, people).Select(k => sum[k] / Math.Max(cnt[k], 1) - 0.1 * u[k].Sum(v => v < 0 ? -v : v > 1 ? v - 1 : 0)).ToArray();
                    var order = Enumerable.Range(0, people).OrderByDescending(k => score[k]).ToArray();
                    var dz = new double[n];
                    for (int i = 0; i < n; i++) for (int m = 0; m < mu; m++) dz[i] += w[m] * z[order[m]][i];
                    double len = 0;
                    for (int i = 0; i < n; i++) { ps[i] = (1 - cs) * ps[i] + Math.Sqrt(cs * (2 - cs) * mueff) * dz[i]; len += ps[i] * ps[i]; }
                    len = Math.Sqrt(len);
                    bool hs = len / Math.Sqrt(1 - Math.Pow(1 - cs, 2 * (round + 1))) < (1.4 + 2.0 / (n + 1)) * chi;
                    for (int i = 0; i < n; i++)
                    {
                        double y = Math.Sqrt(C[i]) * dz[i];
                        mean[i] = Math.Clamp(mean[i] + sigma * y, 0, 1);
                        pc[i] = (1 - cc) * pc[i] + (hs ? Math.Sqrt(cc * (2 - cc) * mueff) * y : 0);
                        double rank = 0; for (int m = 0; m < mu; m++) rank += w[m] * C[i] * z[order[m]][i] * z[order[m]][i];
                        C[i] = Math.Max(1e-4, (1 - c1 - cmu) * C[i] + c1 * (pc[i] * pc[i] + (hs ? 0 : cc * (2 - cc) * C[i])) + cmu * rank);
                    }
                    sigma = Math.Clamp(sigma * Math.Exp(cs / ds * (len / chi - 1)), 0.01, 0.4);
                    string line = $"round {round + 1,3}  {clock.Elapsed.TotalMinutes,5:0.0} min  mean {100 * score.Average(),5:0.0}%  best half {100 * order.Take(mu).Average(k => score[k]),5:0.0}%  step {sigma:0.000}  ({r.Length} fights{(Result.Clean ? $", {r.Count(x => x.Void)} left out" : "")})";
                    Console.WriteLine(line); Console.Out.Flush();
                    Save(line);
                }
            }
            Console.WriteLine(File.ReadAllText(outFile));
            return 0;
        }

        private static string Common(string x) => x.Contains("Fast.") ? x.Replace("Fast.", "") : x.Contains("Tail.") ? x.Replace("Tail.", "") : x.Contains("Ahead.") ? x.Replace("Ahead.", "") : x.Length > 3 && x[2] == '.' ? x[3..] : x.Length > 4 && x[0] == 'T' && x[3] == '.' && x[1] is ('R' or 'X') ? x[1..] : x;
        /// <summary>Where a number starts: its own value, or that of the less particular set it inherits from.</summary>
        internal static double StartOf(string name, Settings set, Func<string, double> defaults)
        {
            if (name[0] == 'T' && (name.Contains("Tail.") || name.Contains("Ahead.")))
            {
                if (set.Values.TryGetValue(name, out var mine)) return mine;
                if (set.Values.TryGetValue(name[1..], out var own)) return own;
            }
            for (; ; name = Common(name)) { if (set.Values.TryGetValue(name, out var v)) return v; if (Common(name) == name) return defaults(name); }
        }

        /// <summary>A generation's own value of a number.</summary>
        internal static Func<string, double> Defaults(string gen)
        {
            var t = System.Reflection.Assembly.GetExecutingAssembly().GetType($"AllTheCircles.Gens.{gen}.Cfg");
            var cfg = Activator.CreateInstance(t);
            return name =>
            {
                object at = cfg;
                foreach (var p in name.Split('.')) at = (at.GetType().GetField(p) ?? throw new ArgumentException($"{gen} has no number {name}")).GetValue(at);
                return at switch { bool b => b ? 1 : 0, null => 1, _ => Convert.ToDouble(at) };
            };
        }
    }
}
