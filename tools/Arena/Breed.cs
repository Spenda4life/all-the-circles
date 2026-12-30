using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// Another way to look for numbers than <see cref="Tune"/>, which walks from one start: crosses the lines of many bots, wild ones too, and keeps
    /// what does well. Every child flies a few fights, the better ones more, and the kept go on flying, so luck wears off. A spec file:
    ///   gen P12 / start FILE / against FOE FOE / jets R / minutes 20 / seed0 N / out PREFIX (PREFIX1.txt and on: the best at the end)
    ///   draw 6              only so many foes for each seed, going round the list: for a long one
    ///   donor FILE PAIR     the lines of PAIR in FILE to cross from
    ///   wild 0.25           share of children drawn anywhere between the bounds, not crossed;  "strange 200" so many of those to begin with
    ///   children 40 / keep 14
    ///   x RX.WGun 0.3 20 [log]
    /// The ARENA_ settings count as in "tune"; plain wins and offensive:defensive time are printed next to the score.
    /// </summary>
    static class Breed
    {
        sealed class One { public double[] U; public string From; public double Score, Win, Near, Off, Def; public int N; public double Rate(double prior) => (Score + 24 * prior) / (N + 24); }

        public static int Run(string spec, Terrain terrain, int threads)
        {
            string gen = null, start = null, jets = null, prefix = "bred"; double minutes = 20, wild = 0.2; int seed0 = 30_000_000, children = 40, keep = 14, strange = 0, draw = 0, next = 0;
            var foes = new List<Entrant>(); var donors = new List<(string File, string Pair)>(); var axes = new List<Tune.Axis>();
            foreach (var raw in File.ReadAllLines(spec))
            {
                var p = raw.Split('#')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                double D(int i) => double.Parse(p[i], CultureInfo.InvariantCulture);
                switch (p[0])
                {
                    case "gen": gen = p[1]; break;
                    case "start": start = p[1]; break;
                    case "against": foes.AddRange(p.Skip(1).Select(Entrant.Parse)); break;
                    case "jets": jets = p[1]; break;
                    case "minutes": minutes = D(1); break;
                    case "seed0": seed0 = (int)D(1); break;
                    case "out": prefix = p[1]; break;
                    case "draw": draw = (int)D(1); break;
                    case "wild": wild = D(1); break;
                    case "strange": strange = (int)D(1); break;
                    case "children": children = (int)D(1); break;
                    case "keep": keep = (int)D(1); break;
                    case "donor": donors.Add((p[1], p[2])); break;
                    case "x": axes.Add(new Tune.Axis { Name = p[1], Lo = D(2), Hi = D(3), Log = p.Length > 4 && p[4] == "log" }); break;
                    default: throw new ArgumentException(raw);
                }
            }
            var fixedSet = Entrant.Parse($"{gen}@{start}").Set; var defaults = Tune.Defaults(gen); var rng = new Random(seed0);
            double Gauss() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
            Settings SetOf(double[] u) { var s = new Settings(); foreach (var kv in fixedSet.Values) s.Values[kv.Key] = kv.Value; for (int i = 0; i < u.Length; i++) s.Values[axes[i].Name] = (float)axes[i].From(u[i]); return s; }
            double[] Lines(string file, string pair)
            {
                var v = File.ReadAllLines(file).Select(l => l.Split('#')[0].Split('=')).Where(l => l.Length == 2).ToDictionary(l => l[0].Trim(), l => double.Parse(l[1], CultureInfo.InvariantCulture)); // numbers other generations have are passed over
                return axes.Select(x => { var name = x.Name[2] == '.' ? x.Name[3..] : x.Name; return x.To(v.TryGetValue(pair + "." + name, out var a) ? a : v.TryGetValue(name, out a) ? a : defaults(name)); }).ToArray();
            }
            double[] Wild() => axes.Select(_ => rng.NextDouble()).ToArray();
            var pool = donors.Select(d => new One { U = Lines(d.File, d.Pair), From = $"{Path.GetFileNameWithoutExtension(d.File)}.{d.Pair}" }).ToList();
            int at = seed0; var clock = System.Diagnostics.Stopwatch.StartNew();
            int per = draw > 0 ? Math.Min(draw, foes.Count) : foes.Count;
            void Fly(List<One> who, int seeds)
            {
                var bouts = new List<Bout>(); var of = new List<One>();
                foreach (var o in who) { var e = Entrant.Of(gen, SetOf(o.U), "x"); for (int s = 0; s < seeds; s++) for (int f = 0; f < per; f++) { Card.Add(bouts, e, foes[(next + s * per + f) % foes.Count], at + 100_000 * f + s, 1, jets); while (of.Count < bouts.Count) of.Add(o); } }
                at += seeds; next = (next + seeds * per) % foes.Count;
                var r = Flier.FlyAll(bouts, terrain, threads);
                for (int i = 0; i < r.Length; i++) { var o = of[i]; int t = i % 2; o.N++; o.Score += r[i].Score(t); o.Win += r[i].Winner == t ? 1 : r[i].Winner < 0 ? 0.5 : 0; o.Near += r[i].Near[t]; o.Off += r[i].Off[t]; o.Def += r[i].Def[t]; }
            }
            double prior = 0;
            List<One> Best(IEnumerable<One> of) => of.OrderByDescending(o => o.Rate(prior)).ToList();
            string Say(One o) => $"score {100 * o.Score / o.N,4:0} win {100 * o.Win / o.N,3:0} of {o.N,4} off:def {100 * o.Off / Math.Max(o.Near, 1):0}:{100 * o.Def / Math.Max(o.Near, 1):0} {o.From}";
            // Those to begin with: the donors, and strangers of which few fly on.
            int few = Math.Max(1, 4 / per);
            for (int i = 0; i < strange; i++) pool.Add(new One { U = Wild(), From = "wild" });
            Fly(pool, few); prior = pool.Average(o => o.Score / o.N) - 0.1;
            pool = Best(pool).Take(Math.Max(keep * 3, pool.Count / 4)).ToList(); Fly(pool, 2 * few);
            foreach (var o in Best(pool).Take(30)) Console.WriteLine(Say(o));
            pool = Best(pool).Take(keep).ToList();
            for (int round = 1; clock.Elapsed.TotalMinutes < minutes; round++)
            {
                double size = rng.NextDouble() < 0.5 ? 0.06 : 0.16;
                var born = new List<One>();
                for (int k = 0; k < children; k++)
                {
                    // Better parents more often; two of them, some numbers moved; now and then a stretch along their difference.
                    One Pick() => pool[Math.Min(rng.Next(pool.Count), rng.Next(pool.Count))];
                    One a = Pick(), b = Pick(); var w = rng.NextDouble() < wild ? Wild() : null; double swap = rng.NextDouble() * 0.5, few1 = w != null ? 0.15 : 0.2; bool blend = rng.NextDouble() < 0.4; double t = rng.NextDouble() * 1.4 - 0.2;
                    var u = new double[axes.Count];
                    for (int i = 0; i < u.Length; i++)
                    {
                        u[i] = blend ? a.U[i] + t * (b.U[i] - a.U[i]) : rng.NextDouble() < swap ? b.U[i] : a.U[i];
                        if (rng.NextDouble() < few1) u[i] = w != null ? w[i] : u[i] + size * Gauss();
                        u[i] = Math.Clamp(u[i], 0, 1);
                    }
                    born.Add(new One { U = u, From = a.From });
                }
                Fly(born, 2 * few);
                prior = 0.5 * prior + 0.5 * (born.Average(o => o.Score / o.N));
                var good = Best(born).Take(children / 4).ToList();
                Fly(good, 4 * few); Fly(pool, 2 * few);
                pool = Best(pool.Concat(good)).Take(keep).ToList();
                Console.WriteLine($"round {round} {clock.Elapsed.TotalMinutes:0.0} min  born {100 * born.Average(o => o.Score / o.N):0}  kept {100 * pool.Average(o => o.Score / o.N):0}  | {Say(pool[0])}"); Console.Out.Flush();
                for (int i = 0; i < Math.Min(5, pool.Count); i++) File.WriteAllText($"{prefix}{i + 1}.txt", $"# {Say(pool[i])}\n" + string.Concat(SetOf(pool[i].U).Values.Select(kv => $"{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}\n")));
            }
            foreach (var o in pool) Console.WriteLine(Say(o));
            return 0;
        }
    }
}
