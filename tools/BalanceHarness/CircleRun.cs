using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>Branch balance-lab-rules: what each kind of turning is worth with nobody's mistakes in it. Both jets pass and hold a level turn
/// on the burner, no weapons, for 60 s; who first gets 60 deg ahead inside 3 km for 1 s, as in PositionGains.</summary>
static class CircleRun
{
    static void Fly(FlightBody b, float height, int side, bool over, float hold = 1000f)
    {
        b.Input = new PilotInput { Pitch = 1f, Throttle = Math.Clamp((hold - b.Speed) * 0.1f, -1.5f, 1f), OverPull = over };
        b.Step();
        float up = 1f - (b.Velocity.Y * 0.05f + (b.Position.Y - height) * 0.004f);
        float want = side * MathF.Acos(Math.Clamp(up / Math.Max(b.G, 1.02f), -0.6f, 1f));
        float roll = Math.Clamp(want - MathF.Atan2(-b.Right.Y, b.Up.Y), -0.03f, 0.03f);
        b.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(SimMath.SafeNormalize(b.Velocity, b.Forward), -roll) * b.Rotation);
    }

    static (int Who, float At, float R0, float R1, float V0, float V1) Duel(int seed, int kind, float height, float v0, float v1, float over, float h0 = 1000f, float h1 = 1000f, float overB = -1f)
    {
        var rng = new Random(seed);
        float N(float s) => (float)(Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble())) * s;
        FlightBody Make(AircraftDef d, Vector3 at, float heading, float v)
        {
            var b = new FlightBody { Frame = d.Frame, Fbw = d.Fbw };
            b.Reset(at, new Vector3(MathF.Sin(heading), 0, MathF.Cos(heading)), v); b.Power = 2f; return b;
        }
        var a = Make(AircraftDefs.RateJet, new Vector3(0, height, 0), N(0.2f), v0 * (1 + N(0.07f)));
        var c = Make(AircraftDefs.RadiusJet, new Vector3(rng.Next(2) * 600 - 300 + N(200), height, 0), MathF.PI + N(0.2f), v1 * (1 + N(0.07f)));
        int side = rng.Next(2) * 2 - 1, held = 0, was = 0; float overUntil = over;
        int lagA = rng.Next(90), lagC = rng.Next(90); // up to 0.75 s before each turns
        float r0 = 0, r1 = 0, s0 = 0, s1 = 0; int n = 0;
        for (int i = 0; i < 60 * FlightBody.StepRate; i++)
        {
            float t = i * FlightBody.StepTime;
            if (i >= lagA) Fly(a, height, side, t < overUntil, h0); else a.Step();
            if (i >= lagC) Fly(c, height, kind > 0 ? side : -side, t < (overB < 0f ? overUntil : overB), h1); else c.Step();
            if (t >= 5f) { n++; s0 += a.Speed; s1 += c.Speed; r0 += a.G / a.Speed; r1 += c.G / c.Speed; }
            if (i % (FlightBody.StepRate / 4) != 0) continue;
            var gap = c.Position - a.Position;
            float o0 = SimMath.Angle(a.Forward, gap) * SimMath.Rad2Deg, o1 = SimMath.Angle(c.Forward, -gap) * SimMath.Rad2Deg, lead = o1 - o0;
            int now = gap.Length() > 3000f ? 0 : lead >= 60f && o0 <= 90f ? 1 : lead <= -60f && o1 <= 90f ? -1 : 0;
            if (now == 0 || now != was) { was = now; held = 0; }
            if (now != 0 && ++held >= 4) return (now, t, r0, r1, s0, s1);
        }
        return (0, 60f, r0 / n * 9.81f * 57.3f, r1 / n * 9.81f * 57.3f, s0 / n, s1 / n);
    }

    public static int Run(string[] args)
    {
        float O(string k, float d) => args.FirstOrDefault(x => x.StartsWith(k + "=")) is { } s ? float.Parse(s[(k.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture) : d;
        float v0 = O("rate", 320f), v1 = O("radius", 215f), over = O("over", 0f); int n = (int)O("n", 200);
        if (args.Contains("steady")) // the level turn each jet has at a held speed: average of 10 to 20 s
        {
            foreach (float h in new[] { 1500f, 3000f, 6000f })
                foreach (var d in new[] { AircraftDefs.RateJet, AircraftDefs.RadiusJet })
                    foreach (bool ov in new[] { false, true })
                    {
                        string l = $"{d.Name} {h:0} m {(ov ? "limiter off" : "normal pull")}:";
                        foreach (float hold in new[] { 110f, 140f, 170f, 200f, 230f, 260f, 290f, 320f, 350f })
                        {
                            var b = new FlightBody { Frame = d.Frame, Fbw = d.Fbw };
                            b.Reset(new Vector3(0, h, 0), SimMath.Forward, hold); b.Power = 2f; float turned = 0f, sp = 0f; Vector3 last = b.Velocity;
                            for (int i = 1; i <= 20 * FlightBody.StepRate; i++)
                            {
                                Fly(b, h, 1, ov, hold);
                                if (i > 10 * FlightBody.StepRate) { turned += SimMath.Angle(SimMath.Flat(last), SimMath.Flat(b.Velocity)) * SimMath.Rad2Deg; sp += b.Speed; }
                                last = b.Velocity;
                            }
                            sp /= 10f * FlightBody.StepRate; float w = turned / 10f;
                            l += $"  {hold:0}>{sp:0}:{w:0.0}/{sp / Math.Max(w, .1f) * 57.3f:0}m{(Math.Abs(b.Position.Y - h) > 100 ? "*" : "")}";
                        }
                        Console.WriteLine(l);
                    }
            return 0;
        }
        if (args.Contains("game")) // each jet picks a speed to hold and whether to start limiter off for 4 s; the value of that game
        {
            float h = O("h", 2000f); float[] hr = { 160, 200, 240, 280, 310, 350 }, hq = { 90, 120, 150, 180, 200, 230 };
            string line = "";
            foreach (int kind in new[] { 1, -1 })
            {
                var m = new float[12, 12]; int none = 0;
                Parallel.For(0, 144, k =>
                {
                    int x = k / 12, y = k % 12, a = 0, b = 0;
                    for (int i = 0; i < n; i++) { int w = Duel(i, kind, h, v0, v1, x >= 6 ? 4f : 0f, hr[x % 6], hq[y % 6], y >= 6 ? 4f : 0f).Who; if (w > 0) a++; else if (w < 0) b++; }
                    m[x, y] = (a + 0.5f * (n - a - b)) / n; System.Threading.Interlocked.Add(ref none, n - a - b);
                });
                var px = new double[12]; var py = new double[12]; var sx = new double[12]; var sy = new double[12]; int bx = 0, by = 0; double lo = 0, hi = 0; const int R = 20000;
                for (int r = 0; r < R; r++)
                {
                    px[bx]++; py[by]++;
                    for (int j = 0; j < 12; j++) { sy[j] += m[bx, j]; sx[j] += m[j, by]; }
                    bx = Array.IndexOf(sx, sx.Max()); by = Array.IndexOf(sy, sy.Min());
                }
                lo = sy.Min() / R; hi = sx.Max() / R;
                string Mix(double[] p, float[] v) => string.Join(" ", p.Select((q, j) => (q / R, j)).Where(q => q.Item1 > 0.1).OrderByDescending(q => q.Item1).Select(q => $"{v[q.j % 6]:0}{(q.j >= 6 ? "off" : "")}:{q.Item1 * 100:0}%"));
                line += $"  {(kind > 0 ? "two" : "one")} {(lo + hi) * 50:0} [rate {Mix(px, hr)} | radius {Mix(py, hq)}; no gain {none * 100 / (144 * n)}%]";
            }
            Console.WriteLine($"{h:0} m:{line}");
            return 0;
        }
        if (args.Contains("matrix"))
        {
            // Each jet picks the speed it holds; a cell is the rate jet's share when it holds the row's and the radius jet the column's.
            float h = O("h", 2000f); float[] hr = { 220, 250, 280, 310, 350 }, hq = { 110, 140, 170, 200, 230 };
            foreach (int kind in new[] { 1, -1 })
            {
                var m = new float[5, 5]; string text = "";
                for (int x = 0; x < 5; x++)
                {
                    text += $"   rate {hr[x]:0}:";
                    for (int y = 0; y < 5; y++)
                    {
                        var who = new int[n]; int X = x, Y = y;
                        Parallel.For(0, n, i => who[i] = Duel(i, kind, h, v0, v1, over, hr[X], hq[Y]).Who);
                        int a = who.Count(q => q > 0), b = who.Count(q => q < 0);
                        m[x, y] = a + b < n / 10 ? 50f : 100f * a / (a + b); text += $" {m[x, y],4:0}({(a + b) * 100 / n})";
                    }
                    text += "\n";
                }
                float best = Enumerable.Range(0, 5).Max(x => Enumerable.Range(0, 5).Min(y => m[x, y])), least = Enumerable.Range(0, 5).Min(y => Enumerable.Range(0, 5).Max(x => m[x, y]));
                Console.WriteLine($"{(kind > 0 ? "TWO" : "ONE")}-circle at {h:0} m, best against best {best:0} to {least:0}");
                if (args.Contains("show")) Console.Write($"   radius holds {string.Join(' ', hq)}\n" + text);
            }
            return 0;
        }
        if (args.Contains("solo"))
            foreach (float h in new[] { 1500f, 3000f })
                foreach (var (d, v) in new[] { (AircraftDefs.RateJet, v0), (AircraftDefs.RadiusJet, v1) })
                {
                    var b = new FlightBody { Frame = d.Frame, Fbw = d.Fbw };
                    b.Reset(new Vector3(0, h, 0), SimMath.Forward, v); b.Power = 2f;
                    string l = $"{d.Name} {h:0} m:"; float turned = 0f, was = 0f; Vector3 last = b.Velocity;
                    for (int i = 1; i <= 60 * FlightBody.StepRate; i++)
                    {
                        Fly(b, h, 1, i * FlightBody.StepTime < over);
                        turned += SimMath.Angle(SimMath.Flat(last), SimMath.Flat(b.Velocity)) * SimMath.Rad2Deg; last = b.Velocity;
                        float t = i * FlightBody.StepTime;
                        if (i % (FlightBody.StepRate * 2) == 0 && (t <= 20 || t % 10 == 0)) { float every = t <= 20 ? 2 : 10; float w = (turned - was) / every; l += $"  {t:0}s {w:0.0}d/s {b.Speed:0} r{b.Speed / Math.Max(w, .1f) * 57.3f:0} g{b.G:0.0} h{b.Position.Y - h:0}"; was = turned; }
                    }
                    Console.WriteLine(l);
                }
        foreach (float h in new[] { 1500f, 3000f, 6000f })
        {
            string line = $"{h:0} m, pass at {v0:0} v {v1:0} m/s:";
            foreach (int kind in new[] { 1, -1 })
            {
                var r = new (int Who, float At, float R0, float R1, float V0, float V1)[n];
                Parallel.For(0, n, i => r[i] = Duel(i, kind, h, v0, v1, over));
                int a = r.Count(x => x.Who > 0), b = r.Count(x => x.Who < 0);
                var at = r.Where(x => x.Who != 0).Select(x => x.At).OrderBy(x => x).ToArray();
                line += $"  {(kind > 0 ? "two" : "one")} {100f * a / Math.Max(a + b, 1):0} ({a + b} of {n}, after {(at.Length > 0 ? at[at.Length / 2] : 0):0} s)";
            }
            Console.WriteLine(line);
        }
        return 0;
    }
}
