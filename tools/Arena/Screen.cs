using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// Which numbers matter at all: flies many random settings a few fights each and writes one CSV line a fight, to fit a model to
    /// (every fight says something about every number, where trying them one at a time spends a run on each). SPEC as for "tune".
    /// "jets X" flies one pairing only.
    /// "spread 0.3" draws each number that far to either side of where it starts, as a share of its range; without it, anywhere.
    /// </summary>
    static class Screen
    {
        public static void Run(string spec, double minutes, int from, string csv, Terrain terrain, int threads)
        {
            string gen = null, start = null, jets = null; var foes = new List<Entrant>(); var axes = new List<(string Name, double Lo, double Hi, bool Log)>(); double spread = 0;
            foreach (var raw in File.ReadAllLines(spec))
            {
                var p = raw.Split('#')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                double D(int i) => double.Parse(p[i], CultureInfo.InvariantCulture);
                if (p[0] == "gen") gen = p[1];
                else if (p[0] == "start") start = p[1];
                else if (p[0] == "spread") spread = D(1);
                else if (p[0] == "jets") jets = p[1];
                else if (p[0] == "against") foes.AddRange(p.Skip(1).Select(Entrant.Parse));
                else if (p[0] == "x") axes.Add((p[1], D(2), D(3), p.Length > 4 && p[4] == "log"));
            }
            var fixedSet = start == null ? new Settings() : Entrant.Parse($"{gen}@{start}").Set;
            // A pairing's own number that isn't set starts from the common one, or the generation's own.
            var defaults = Tune.Defaults(gen);
            foreach (var x in axes)
            {
                string common = x.Name.Length > 3 && x.Name[2] == '.' ? x.Name[3..] : x.Name;
                if (!fixedSet.Values.ContainsKey(x.Name)) fixedSet.Values[x.Name] = fixedSet.Values.TryGetValue(common, out var c) ? c : (float)defaults(common);
            }
            var rng = new Random(from); var clock = System.Diagnostics.Stopwatch.StartNew();
            using var o = new StreamWriter(csv);
            o.WriteLine("foe,seed,jet,tjet,score,mk,md,gk,gd,ground,sam,time," + string.Join(",", axes.Select(x => x.Name)));
            for (int at = from; clock.Elapsed.TotalMinutes < minutes;)
            {
                var bouts = new List<Bout>(); var u = new List<double[]>(); var foe = new List<int>();
                for (int k = 0; k < 48; k++, at++)
                {
                    var set = new Settings(); foreach (var kv in fixedSet.Values) set.Values[kv.Key] = kv.Value;
                    var v = axes.Select(x =>
                    {
                        double r = rng.NextDouble();
                        if (spread > 0) { double c = fixedSet.Values[x.Name]; c = x.Log ? Math.Log(c / x.Lo) / Math.Log(x.Hi / x.Lo) : (c - x.Lo) / (x.Hi - x.Lo); r = Math.Clamp(c + spread * (2 * r - 1), 0, 1); }
                        return x.Log ? x.Lo * Math.Pow(x.Hi / x.Lo, r) : x.Lo + (x.Hi - x.Lo) * r;
                    }).ToArray();
                    for (int i = 0; i < v.Length; i++) set.Values[axes[i].Name] = (float)v[i];
                    int f = at % foes.Count;
                    Card.Add(bouts, Entrant.Of(gen, set, "x"), foes[f], at, 1, jets);
                    while (u.Count < bouts.Count) { u.Add(v); foe.Add(f); }
                }
                var r = Flier.FlyAll(bouts, terrain, threads);
                for (int i = 0; i < r.Length; i++)
                {
                    int s = i % 2; var b = bouts[i];
                    o.WriteLine(FormattableString.Invariant($"{foe[i]},{b.Seed},{(s == 0 ? b.J0 : b.J1)},{(s == 0 ? b.J1 : b.J0)},{r[i].Score(s)},{r[i].Missiles[s]},{r[i].Missiles[1 - s]},{r[i].Guns[s]},{r[i].Guns[1 - s]},{r[i].Crashes[s]},{r[i].Sams[s]},{r[i].Time:0},") + string.Join(",", u[i].Select(x => x.ToString("0.####", CultureInfo.InvariantCulture))));
                }
                o.Flush();
            }
        }
    }
}
