using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    static class Versus
    {
        public static void Run(Entrant a, Entrant b, int size, int seeds, int from, string jets, string csv, Terrain terrain, int threads)
        {
            var bouts = new List<Bout>();
            for (int i = 0; i < seeds; i++) Card.Add(bouts, a, b, from + i, size, jets);
            var r = Flier.FlyAll(bouts, terrain, threads);
            double Pair(int i) => (r[i].Score(0) + r[i + 1].Score(1)) / 2.0;
            var all = Share.Of(Enumerable.Range(0, r.Length / 2).Select(i => Pair(2 * i)));
            Console.WriteLine($"{a.Name} v {b.Name}, {size}v{size}: {all}% of {all.Fights}");
            var cells = new List<(string, Share)>();
            if (size == 1)
            {
                IEnumerable<double> Cell(Func<Bout, bool, bool> of) => r.Select((x, i) => (x, i)).Where(t => of(bouts[t.i], t.i % 2 == 0)).Select(t => (double)t.x.Score(t.i % 2));
                foreach (var (name, mine, theirs) in new[] { ("rate v rate", 0, 0), ("radius v radius", 1, 1), ("rate v radius", 0, 1), ("radius v rate", 1, 0) })
                {
                    var c = Cell((x, first) => (first ? x.J0 : x.J1) == mine && (first ? x.J1 : x.J0) == theirs).ToList();
                    if (c.Count > 0) { var s = Share.Of(c, 1); cells.Add((name, s)); Console.WriteLine($"   {name,-16} {s}"); }
                }
            }
            var clean = Enumerable.Range(0, r.Length / 2).Where(i => r[2 * i].MidAirs.Sum() + r[2 * i + 1].MidAirs.Sum() == 0).Select(i => Pair(2 * i)).ToList();
            if (clean.Count > 1 && clean.Count < r.Length / 2) Console.WriteLine($"   without the pairs of fights with a collision {Share.Of(clean)} of {2 * clean.Count}");
            var fair = r.Select((x, i) => (x, i)).Where(t => t.x.Counts).ToList();
            if (fair.Count > 0)
            {
                double p = fair.Average(t => t.x.Winner == t.i % 2 ? 1.0 : 0.0);
                Console.WriteLine($"   fair: {100 * p:0.0} ±{196 * Math.Sqrt(Math.Max(p * (1 - p), 0.01) / fair.Count):0.0} % of {fair.Count}, left out {r.Count(x => x.Winner < 0 && x.Sams.Sum() == 0)} draws and {r.Count(x => x.Sams.Sum() > 0)} with a SAM loss");
            }
            int For(Func<Result, int[]> of) => r.Select((x, i) => of(x)[i % 2]).Sum();
            int Against(Func<Result, int[]> of) => r.Select((x, i) => of(x)[1 - i % 2]).Sum();
            string Both(Func<Result, int[]> of) => $"{For(of)}:{Against(of)}";
            Console.WriteLine($"   kills by gun {Both(x => x.Guns)}  missile {Both(x => x.Missiles)} | lost to ground {Both(x => x.Crashes)}  SAM {Both(x => x.Sams)}  mid-air {Both(x => x.MidAirs)} (with a teammate {Both(x => x.OwnMidAirs)}) | missiles fired {Both(x => x.Shots)}  gun hits {Both(x => x.Hits)} | median {r.Select(x => x.Time).OrderBy(t => t).ElementAt(r.Length / 2):0} s");
            Console.WriteLine($"   kills from behind {Both(x => x.Behind)}  side {Both(x => x.Side)}  nose to nose {Both(x => x.Front)}");
            string Pos(Func<Bout, bool, bool> of)
            {
                float near = 0, off = 0, def = 0;
                for (int i = 0; i < r.Length; i++) if (of(bouts[i], i % 2 == 0)) { near += r[i].Near[i % 2]; off += r[i].Off[i % 2]; def += r[i].Def[i % 2]; }
                return near > 0 ? $"{100 * off / near:0}:{100 * def / near:0}" : "-";
            }
            string per = size != 1 ? "" : string.Concat(new[] { ("RR", 0, 0), ("XX", 1, 1), ("RX", 0, 1), ("XR", 1, 0) }.Select(c => (c.Item1, Pos((x, first) => (first ? x.J0 : x.J1) == c.Item2 && (first ? x.J1 : x.J0) == c.Item3))).Where(c => c.Item2 != "-").Select(c => $"  {c.Item1} {c.Item2}"));
            Console.WriteLine($"   % of the time within 3 km offensive:defensive {Pos((_, _) => true)}{per}");
            if (csv != null) File.AppendAllText(csv, string.Join(",", new[] { a.Name.Replace(',', ' '), b.Name.Replace(',', ' '), $"{size}", $"{from}", $"{all.Fights}", $"{all.Win:0.00}", $"{all.Error:0.00}" }.Concat(cells.Select(c => $"{c.Item2.Win:0.00}"))) + "\n");
        }

        public static void Matrix(List<Entrant> all, int size, int seeds, int from, string csv, Terrain terrain, int threads, string jets = null)
        {
            int n = all.Count;
            var bouts = new List<Bout>(); var who = new List<(int, int)>();
            for (int s = 0; s < seeds; s++)
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        int before = bouts.Count;
                        Card.Add(bouts, all[i], all[j], from + s, size, jets);
                        for (int k = before; k < bouts.Count; k += 2) who.Add((i, j));
                    }
            var r = Flier.FlyAll(bouts, terrain, threads);
            var cell = new List<double>[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) cell[i, j] = new List<double>();
            var pos = new float[n, n, 3]; // seconds near an enemy, offensive, defensive
            for (int p = 0; p < who.Count; p++)
            {
                for (int s = 0; s < 4; s++) // two fights, both seats
                {
                    var x = r[2 * p + s / 2]; int team = s % 2; var (i, j) = team == s / 2 ? who[p] : (who[p].Item2, who[p].Item1);
                    pos[i, j, 0] += x.Near[team]; pos[i, j, 1] += x.Off[team]; pos[i, j, 2] += x.Def[team];
                }
                double v = (r[2 * p].Score(0) + r[2 * p + 1].Score(1)) / 2.0;
                cell[who[p].Item1, who[p].Item2].Add(v); cell[who[p].Item2, who[p].Item1].Add(1 - v);
            }
            // Bradley and Terry's strengths, as Elo with the first entrant at 1000.
            var elo = new double[n];
            for (int round = 0; round < 4000; round++)
                for (int i = 0; i < n; i++)
                {
                    double got = 0, due = 0;
                    for (int j = 0; j < n; j++) if (j != i) { double m = cell[i, j].Count; got += Math.Clamp(cell[i, j].Average(), 0.005, 0.995) * m; due += m / (1 + Math.Pow(10, (elo[j] - elo[i]) / 400)); }
                    elo[i] += 40 * (got - due) / (seeds * n);
                }
            Console.WriteLine($"{size}v{size}, {2 * cell[0, n > 1 ? 1 : 0].Count} fights a pairing (row's share, %)");
            Console.WriteLine($"{"",-26}{string.Concat(all.Select((_, i) => $"{i + 1,6}"))}   mean  rating");
            for (int i = 0; i < n; i++)
            {
                var row = Enumerable.Range(0, n).Where(j => j != i).Select(j => cell[i, j].Average()).ToList();
                Console.WriteLine($"{i + 1,2} {all[i].Name[..Math.Min(22, all[i].Name.Length)],-23}{string.Concat(Enumerable.Range(0, n).Select(j => j == i ? "     -" : $"{100 * cell[i, j].Average(),6:0}"))}  {100 * row.Average(),5:0.0}  {1000 + elo[i] - elo[0],5:0}");
                if (csv != null) for (int j = 0; j < n; j++) if (j != i) File.AppendAllText(csv, $"{all[i].Name.Replace(',', ' ')},{all[j].Name.Replace(',', ' ')},{size},{from},{2 * cell[i, j].Count},{100 * cell[i, j].Average():0.00},{pos[i, j, 0]:0.0},{pos[i, j, 1]:0.0},{pos[i, j, 2]:0.0}\n");
            }
        }
    }
}
