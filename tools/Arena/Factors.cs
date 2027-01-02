using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>
    /// Many ideas at once: "factors FILE --size 2 --seeds 1000 --from 1000". Every seed flies the base with each idea on or off by
    /// the toss of a coin, both seats, and a least-squares fit tells what each is worth, so every match counts for every idea.
    /// The file: base ENTRANT; against ENTRANT ...; "jets X" for one pairing, as in Tune.cs; then a line for each idea, "name setting=value,setting=value". Ideas whose
    /// names start alike up to a "/" are choices: at most one of them is on.
    /// </summary>
    static class Factors
    {
        public static void Run(string file, int size, int seeds, int from, Terrain terrain, int threads)
        {
            string baseText = null, jets = null; var foes = new List<Entrant>(); var ideas = new List<(string Name, string Set)>();
            foreach (var raw in File.ReadAllLines(file))
            {
                var p = raw.Split('#')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                if (p[0] == "base") baseText = p[1]; else if (p[0] == "jets") jets = p[1]; else if (p[0] == "against") foes.AddRange(p.Skip(1).Select(Entrant.Parse)); else ideas.Add((p[0], p[1]));
            }
            var groups = ideas.Select((x, i) => (x, i)).GroupBy(t => t.x.Name.Contains('/') ? t.x.Name.Split('/')[0] : t.x.Name).Select(g => g.Select(t => t.i).ToArray()).ToList();
            int n = ideas.Count + 1;
            var rng = new Random(from);
            var bouts = new List<Bout>(); var rows = new List<double[]>();
            string join = baseText.Contains(':') ? "," : ":";
            for (int s = 0; s < seeds; s++)
            {
                var x = new double[n]; x[0] = 1; var on = new List<string>();
                foreach (var g in groups) { int k = rng.Next(g.Length + 1); if (k < g.Length) { x[g[k] + 1] = 1; on.Add(ideas[g[k]].Set); } }
                var e = Entrant.Parse(baseText + (on.Count > 0 ? join + string.Join(",", on) : ""));
                Card.Add(bouts, e, foes[s % foes.Count], from + s, size, jets);
                while (rows.Count < bouts.Count / 2) rows.Add(x);
            }
            var r = Flier.FlyAll(bouts, terrain, threads);
            // A row for each fight (each seed flies both seats); with ARENA_CLEAN those that count for nobody are left out.
            rows = rows.SelectMany(x => new[] { x, x }).ToList();
            var y = r.Select((x, i) => (double)x.Score(i % 2)).ToArray();
            if (Result.Clean) { var keep = Enumerable.Range(0, r.Length).Where(i => !r[i].Void).ToArray(); rows = keep.Select(i => rows[i]).ToList(); y = keep.Select(i => y[i]).ToArray(); Console.WriteLine($"left out {r.Length - keep.Length} of {r.Length}"); }
            // Normal equations, by Gauss and Jordan.
            var A = new double[n, 2 * n]; var b = new double[n];
            for (int i = 0; i < n; i++) { A[i, n + i] = 1; for (int j = 0; j < n; j++) A[i, j] = rows.Sum(x => x[i] * x[j]) + (i == j ? 1e-9 : 0); b[i] = rows.Select((x, k) => x[i] * y[k]).Sum(); }
            for (int c = 0; c < n; c++)
            {
                int piv = Enumerable.Range(c, n - c).OrderByDescending(k => Math.Abs(A[k, c])).First();
                if (piv != c) for (int j = 0; j < 2 * n; j++) (A[c, j], A[piv, j]) = (A[piv, j], A[c, j]);
                double d = A[c, c]; for (int j = 0; j < 2 * n; j++) A[c, j] /= d;
                for (int k = 0; k < n; k++) if (k != c) { double f = A[k, c]; if (f != 0) for (int j = 0; j < 2 * n; j++) A[k, j] -= f * A[c, j]; }
            }
            var beta = Enumerable.Range(0, n).Select(i => Enumerable.Range(0, n).Sum(j => A[i, n + j] * b[j])).ToArray();
            double s2 = rows.Select((x, k) => { double e = y[k] - Enumerable.Range(0, n).Sum(i => x[i] * beta[i]); return e * e; }).Sum() / Math.Max(rows.Count - n, 1);
            Console.WriteLine($"{baseText}, {size}v{size}, {r.Length} matches from {from}: with nothing on {100 * beta[0]:0.0} ±{196 * Math.Sqrt(s2 * A[0, n]):0.0}, over all {100 * y.Average():0.0}");
            for (int i = 1; i < n; i++) { double se = Math.Sqrt(s2 * A[i, n + i]); Console.WriteLine($"  {ideas[i - 1].Name,-22} {100 * beta[i],6:+0.0;-0.0} ±{196 * se:0.0} {(Math.Abs(beta[i]) > 1.96 * se ? "*" : " ")}  {ideas[i - 1].Set}"); }
        }
    }
}
