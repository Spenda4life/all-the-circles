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
    /// "grad SPEC --seeds N --from S --csv FILE": which way to move many numbers at once. Every seed flies the start with each number moved up or down
    /// by the toss of a coin ("step", a share of its range), both seats, so every fight says something about every number; one CSV line a fight
    /// to fit a slope to (circle/slope.py), which also writes the next start. SPEC as for "tune". Far less luck in it than evolving when a
    /// fight is mostly luck and no one number does much.
    /// </summary>
    static class Grad
    {
        public static void Run(string spec, int seeds, int from, string csv, Terrain terrain, int threads)
        {
            string gen = null, start = null, jets = null; int size = 1; double step = 0.15; var foes = new List<Entrant>(); var axes = new List<Tune.Axis>();
            foreach (var raw in File.ReadAllLines(spec))
            {
                var p = raw.Split('#')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                double D(int i) => double.Parse(p[i], CultureInfo.InvariantCulture);
                switch (p[0])
                {
                    case "gen": gen = p[1]; break;
                    case "start": start = p[1]; break;
                    case "jets": jets = p[1]; break;
                    case "size": size = (int)D(1); break;
                    case "step": step = D(1); break;
                    case "against": foes.AddRange(p.Skip(1).Select(Entrant.Parse)); break;
                    case "x": axes.Add(new Tune.Axis { Name = p[1], Lo = D(2), Hi = D(3), Log = p.Length > 4 && p[4] == "log" }); break;
                }
            }
            var fixedSet = Entrant.Parse($"{gen}@{start}").Set; var defaults = Tune.Defaults(gen);
            var at = axes.Select(x => x.To(Tune.StartOf(x.Name, fixedSet, defaults))).ToArray();
            var rng = new Random(from); var bouts = new List<Bout>(); var moved = new List<double[]>();
            for (int s = 0; s < seeds; s++)
            {
                var u = at.Select(v => Math.Clamp(v + (rng.Next(2) == 0 ? step : -step), 0, 1)).ToArray();
                var set = new Settings(); foreach (var kv in fixedSet.Values) set.Values[kv.Key] = kv.Value;
                for (int i = 0; i < u.Length; i++) set.Values[axes[i].Name] = (float)axes[i].From(u[i]);
                Card.Add(bouts, Entrant.Of(gen, set, "x"), foes[s % foes.Count], from + s, size, jets);
                while (moved.Count < bouts.Count) moved.Add(u);
            }
            var r = Flier.FlyAll(bouts, terrain, threads);
            bool gain = Result.GainWorth > 0f; // ARENA_GAIN: two-circle gains stand in the gun hits' place, and slope.py reads them so
            using var o = new StreamWriter(csv);
            string F(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
            o.WriteLine("foe,win,left,hits,theirs,crash,sam,time," + string.Join(",", axes.Select(x => x.Name)));
            o.WriteLine("at,,,,,,,," + string.Join(",", at.Select(F)));
            for (int i = 0; i < r.Length; i++)
            {
                int me = i % 2;
                o.WriteLine($"{i / 2 % foes.Count},{(!r[i].Counts ? "nan" : r[i].Winner == me ? "1" : "0")},{F((r[i].Left[me] - r[i].Left[1 - me]) / (double)size)},{(gain ? r[i].TwoCircle : r[i].Hits)[me]},{(gain ? r[i].TwoCircle : r[i].Hits)[1 - me]},{r[i].Crashes[me] + r[i].OwnMidAirs[me]},{r[i].Sams[1 - me] - r[i].Sams[me]},{F(r[i].Time)}," + string.Join(",", moved[i].Select(F)));
            }
        }
    }
}
