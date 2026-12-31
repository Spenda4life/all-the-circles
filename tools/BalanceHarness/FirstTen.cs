using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

/// <summary>Branch turn-drag-lab only: what the two jets of the first pass do, second by second round it: `... -- first10 150`.</summary>
static partial class BalanceRun
{
    const int From = -4, To = 12, Cols = 9; // s round the pass
    public static int FirstTen(int n, int first)
    {
        BotLevels.Default = 2;
        var seeds = new List<int>();
        for (int s = first; seeds.Count < n; s++)
        {
            var j = MatchSetup.Jets(SimRun.GameStart(s, 2));
            int a = j.Take(2).Count(q => q == AircraftType.RateJet), b = j.Skip(2).Count(q => q == AircraftType.RateJet);
            if (a + b == 2 && a % 2 == 0) seeds.Add(s);
        }
        const float Kt = 1.94384f, D = 57.2958f;
        var all = new float[n][,,];
        var won = new int[n];
        Parallel.For(0, n, k =>
        {
            var w = MatchSetup.Create(SimRun.GameStart(seeds[k], 2), Terrain.Shared);
            var jets = w.Aircraft.ToArray();
            var pairs = (from r in jets from x in jets where r.Type == AircraftType.RateJet && x.Type == AircraftType.RadiusJet select new[] { r, x }).ToArray();
            var hist = pairs.Select(_ => new List<float[]>()).ToArray();
            var closing = new bool[pairs.Length];
            int passed = -1; float next = 0f, pass = 0f; int at = 0;
            while (w.State == MatchState.Running && (passed < 0 || w.Time < pass + To + 1f))
            {
                w.Tick(SimConfig.Dt); w.Events.Clear();
                if (w.Time >= next)
                {
                    next += 0.25f;
                    for (int i = 0; i < pairs.Length; i++) hist[i].Add(Look(pairs[i], Kt, D));
                }
                for (int i = 0; passed < 0 && i < pairs.Length; i++)
                {
                    var p = pairs[i];
                    if (!p[0].Alive || !p[1].Alive) continue;
                    var gap = p[1].Position - p[0].Position;
                    bool now = Vector3.Dot(p[1].Velocity - p[0].Velocity, gap) < 0f;
                    if (closing[i] && !now && gap.Length() < 2000f) { passed = i; pass = w.Time; at = hist[i].Count - 1; }
                    closing[i] = now;
                }
            }
            if (passed < 0) return;
            var o = new float[2, To - From + 1, Cols];
            for (int t = From; t <= To; t++)
            {
                int ix = at + t * 4;
                for (int s = 0; s < 2; s++) for (int c = 0; c < Cols; c++) o[s, t - From, c] = ix < 0 || ix >= hist[passed].Count || hist[passed][ix] == null ? float.NaN : hist[passed][ix][s * Cols + c];
            }
            all[k] = o;
        });
        var ok = all.Where(x => x != null).ToArray();
        Console.WriteLine($"{Trial.Bots ?? "G20"}: {ok.Length} passes. Each: speed kt / g / turn deg/s level / climb deg / own nose off the other deg / above the other m / turning the same way % (two-circle) / limiter off or slow burner %; last: lead = rate jet's nose nearer by");
        for (int t = From; t <= To; t += t < 0 ? 2 : 1)
        {
            string s = $"{t,3}s";
            for (int j = 0; j < 2; j++)
            {
                float M(int c) { var v = ok.Select(x => x[j, t - From, c]).Where(x => !float.IsNaN(x)).ToArray(); return v.Length == 0 ? 0 : v.Average(); }
                s += $" | {(j == 0 ? "rate" : "radius"),-6} {M(0),4:0}kt {M(1),4:0.0}g {M(2),5:0.0}/s climb{M(3),4:0} off{M(4),4:0} above{M(5),5:0} brn{M(7) * 100,4:0}% lim{M(8) * 100,3:0}%";
            }
            var same = ok.Select(x => x[0, t - From, 6]).Where(x => !float.IsNaN(x)).ToArray();
            int two = same.Count(x => x > 0), one = same.Count(x => x < 0);
            // rate jet's position (60 deg nearer), by the turn it is in
            string Sh(int kind) { var g = ok.Where(x => !float.IsNaN(x[0, t - From, 6]) && MathF.Sign(x[0, t - From, 6]) == kind && Math.Abs(x[1, t - From, 4] - x[0, t - From, 4]) >= 60f).ToArray(); return $"{100f * g.Count(x => x[1, t - From, 4] > x[0, t - From, 4]) / Math.Max(g.Length, 1):0}% of {g.Length}"; }
            Console.WriteLine($"{s} | two/one/flat {two}/{one}/{same.Length - two - one} lead two {Sh(1)}, one {Sh(-1)}");
        }
        return 0;
    }

    static float[] Look(Aircraft[] p, float kt, float d)
    {
        if (!p[0].Alive || !p[1].Alive) return null;
        var o = new float[2 * Cols];
        float Yaw(Aircraft j) => Vector3.Cross(j.Velocity, j.Acceleration).Y / Math.Max(j.Velocity.LengthSquared(), 1f) * d;
        float a = Yaw(p[0]), b = Yaw(p[1]);
        int kind = Math.Abs(a) < 4 || Math.Abs(b) < 4 ? 0 : (a > 0) == (b > 0) ? 1 : -1;
        for (int s = 0; s < 2; s++)
        {
            var j = p[s]; var e = p[1 - s]; int z = s * Cols;
            o[z] = j.Speed * kt; o[z + 1] = j.Body.G; o[z + 2] = Math.Abs(s == 0 ? a : b);
            o[z + 3] = MathF.Asin(Math.Clamp(j.Velocity.Y / Math.Max(j.Speed, 1f), -1f, 1f)) * d;
            o[z + 4] = SimMath.Angle(j.Forward, e.Position - j.Position) * d; o[z + 5] = j.Position.Y - e.Position.Y; o[z + 6] = kind;
            o[z + 7] = j.Body.Power > 1.5f ? 1f : 0f; o[z + 8] = j.Body.Input.OverPull ? 1f : 0f;
        }
        return o;
    }
}
