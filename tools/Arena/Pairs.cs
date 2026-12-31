using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Arena
{
    /// <summary>The balance benchmark's three scores for any bots: rate jets flown by one entrant against radius jets flown by another (JET_TWEAK changes the jets).</summary>
    public static class Pairs
    {
        sealed class One { public Result R; public int Rate; public int[] Two = new int[2], Circle = new int[2]; public float Pass = -1f; public float[] V = new float[2], G = new float[2]; public int[] N = new int[2]; }

        public static void Run(Entrant rate, Entrant radius, int size, int fights, int from, string tag, string csv, Terrain terrain, int threads)
        {
            var all = new One[fights];
            int next = 0;
            var ts = Enumerable.Range(0, threads > 0 ? threads : Environment.ProcessorCount).Select(_ => new System.Threading.Thread(() =>
            { for (int i; (i = System.Threading.Interlocked.Increment(ref next) - 1) < fights;) all[i] = Fly(i); })).ToList();
            ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join());
            var done = all.Where(x => x.R.Winner >= 0).ToArray();
            var win = done.Select(x => (x.R.Winner == x.Rate ? 1f : 0f, 1f)).ToArray();
            var two = all.Select(x => ((float)x.Two[0], (float)x.Two.Sum())).ToArray();
            var one = all.Select(x => ((float)x.Circle[0], (float)x.Circle.Sum())).ToArray();
            (double w, double we) = Ratio(win); (double t, double te) = Ratio(two); (double c, double ce) = Ratio(one);
            string C(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            var early = done.Where(x => x.Pass >= 0 && x.R.Time - x.Pass < 60f).Select(x => (x.R.Winner == x.Rate ? 1f : 0f, 1f)).ToArray();
            var late = done.Where(x => x.Pass >= 0 && x.R.Time - x.Pass >= 60f).Select(x => (x.R.Winner == x.Rate ? 1f : 0f, 1f)).ToArray();
            double Per(Func<One, double> f) => all.Average(f);
            string[] v = { tag, Environment.GetEnvironmentVariable("JET_TWEAK")?.Replace(',', ' ') ?? "", rate.Name, radius.Name, size.ToString(), fights.ToString(), from.ToString(),
                C(w), C(we), C(t), C(te), C(c), C(ce), C(Per(x => x.Two.Sum())), C(Per(x => x.Circle.Sum())), C(early.Length > 9 ? Ratio(early).Item1 : -1), early.Length.ToString(), C(late.Length > 9 ? Ratio(late).Item1 : -1),
                C(100 * Per(x => x.R.Crashes[x.Rate]) / size), C(100 * Per(x => x.R.Crashes[1 - x.Rate]) / size), C(100 * Per(x => x.R.Sams.Sum() > 0 ? 1 : 0)), C(100.0 * all.Sum(x => x.R.Guns.Sum()) / Math.Max(1, all.Sum(x => x.R.Guns.Sum() + x.R.Missiles.Sum()))),
                C(all.Select(x => x.R.Time).OrderBy(x => x).ElementAt(fights / 2)), C(Mean(0, true)), C(Mean(1, true)), C(Mean(0, false)), C(Mean(1, false)) };
            double Mean(int j, bool speed) => all.Sum(x => (speed ? x.V : x.G)[j]) / Math.Max(1, all.Sum(x => x.N[j]));
            string head = "tag,tweak,rate,radius,size,fights,from,win,win_e,two,two_e,one,one_e,two_n,one_n,win_early,early_n,win_late,crash_rate,crash_radius,sam,guns,time,v_rate,v_radius,g_rate,g_radius";
            if (csv != null) { lock (terrain) { if (!File.Exists(csv)) File.WriteAllText(csv, head + "\n"); File.AppendAllText(csv, string.Join(",", v) + "\n"); } }
            Console.WriteLine($"{tag,-22} win {v[7]}±{v[8]}  two {v[9]}±{v[10]}  one {v[11]}±{v[12]}  per fight {v[13]}/{v[14]}  <60s {v[15]} ({v[16]}) later {v[17]}  ground {v[18]}/{v[19]}  sam {v[20]} guns {v[21]} time {v[22]}  m/s {v[23]}/{v[24]} g {v[25]}/{v[26]}");

            One Fly(int i)
            {
                int side = i % 2; // the team the rate jets are on
                var o = new One { Rate = side };
                var b = new Bout { Seed = from + i / 2, Size = size, T0 = side == 0 ? rate : radius, T1 = side == 0 ? radius : rate, J0 = side, J1 = 1 - side };
                (Aircraft[] J, PositionGains P, bool Closing)[] pairs = null;
                o.R = Flier.Fly(b, terrain, false, w =>
                {
                    pairs ??= (from x in w.Aircraft from y in w.Aircraft where x.Team == side && y.Team != side select (new[] { x, y }, new PositionGains(), false)).ToArray();
                    for (int k = 0; k < pairs.Length; k++)
                    {
                        var p = pairs[k].J;
                        if (!p[0].Alive || !p[1].Alive) continue;
                        var gap = p[1].Position - p[0].Position;
                        bool now = Vector3.Dot(p[1].Velocity - p[0].Velocity, gap) < 0f;
                        if (o.Pass < 0f && pairs[k].Closing && !now && gap.Length() < 2000f) o.Pass = w.Time;
                        pairs[k].Closing = now;
                        if (o.Pass < 0f) continue;
                        if (w.Ticks % 30 == 0 && gap.Length() < 3000f) for (int j = 0; j < 2; j++) { o.V[j] += p[j].Velocity.Length(); o.G[j] += MathF.Abs(p[j].Body.G); o.N[j]++; }
                        int had = pairs[k].P.Gains.Count;
                        pairs[k].P.Tick(w.Time, p);
                        if (pairs[k].P.Gains.Count == had) continue;
                        var g = pairs[k].P.Gains[^1];
                        if (g.Kind > 0) o.Two[g.Jet]++; else if (g.Kind < 0) o.Circle[g.Jet]++;
                    }
                });
                return o;
            }
        }

        /// <summary>Share in percent and its 95% error, counting a fight as one draw however many gains it holds.</summary>
        static (double, double) Ratio((float Yes, float All)[] v)
        {
            double n = v.Sum(x => x.All);
            if (n == 0) return (0, 99);
            double p = v.Sum(x => x.Yes) / n;
            return (100 * p, 196 * Math.Sqrt(v.Sum(x => (x.Yes - p * x.All) * (x.Yes - p * x.All))) / n);
        }
    }
}
