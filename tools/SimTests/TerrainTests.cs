using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    public class TerrainTests
    {
        private static Terrain _t;
        private static Terrain T => _t ??= new Terrain();

        [Test]
        public void SameSeedSameGround()
        {
            // Built in parallel rows (Parallel.For), each writing only its own cells: every build must match bit for bit (issue 17).
            var other = new Terrain();
            for (int i = 0; i < T.Heights.Length; i++)
                if (BitConverter.SingleToInt32Bits(other.Heights[i]) != BitConverter.SingleToInt32Bits(T.Heights[i]))
                    Assert.Fail($"height {i} differs between builds");
            Assert.That(other.Min, Is.EqualTo(T.Min));
            Assert.That(other.Max, Is.EqualTo(T.Max));
        }

        [Test]
        public void RepeatsWithoutASeam()
        {
            float worst = 0f;
            for (int j = 0; j < Terrain.Size; j += 7)
            {
                worst = Math.Max(worst, Math.Abs(T.Sample(Terrain.Size - 1, j) - T.Sample(0, j)));
                worst = Math.Max(worst, Math.Abs(T.Sample(j, Terrain.Size - 1) - T.Sample(j, 0)));
            }
            float typical = 0f;
            for (int j = 0; j < Terrain.Size; j += 7) typical = Math.Max(typical, Math.Abs(T.Sample(100, j) - T.Sample(101, j)));
            Assert.That(worst, Is.LessThan(typical * 1.5f + 1f), "the edge step is no bigger than an ordinary one");
            Assert.That(T.Height(-25f, 1234f), Is.EqualTo(T.Height(Terrain.Tile - 25f, 1234f)).Within(0.01f));
        }

        [Test]
        public void HasSeaLowlandsAndMountains()
        {
            int sea = 0, low = 0, high = 0;
            foreach (float h in T.Heights) { if (h < 0) sea++; else if (h < 600) low++; else if (h > 1500) high++; }
            float n = T.Heights.Length;
            TestContext.WriteLine($"REPORT terrain: {T.Min:0} to {T.Max:0} m; sea {sea / n:P0}, lowland {low / n:P0}, above 1500 m {high / n:P1}");
            Assert.That(sea / n, Is.InRange(0.1f, 0.45f));
            Assert.That(low / n, Is.GreaterThan(0.2f));
            Assert.That(high / n, Is.InRange(0.003f, 0.15f));
            Assert.That(T.Max, Is.InRange(1800f, 3200f));
        }

        [Test]
        public void SameGroundOnOneThread()
        {
            var one = new Terrain(7, 1);
            for (int i = 0; i < T.Heights.Length; i++)
                if (BitConverter.SingleToInt32Bits(one.Heights[i]) != BitConverter.SingleToInt32Bits(T.Heights[i]))
                    Assert.Fail($"height {i} differs between a one-thread and a parallel build");
        }

        // Guards the build's cost (it runs at every match start), as a ratio to a calibration loop of
        // the same kind of work timed back to back in the same process (issue 129). CPU time was not
        // enough: it stretches with SMT contention and clock throttling on a loaded machine (11.1 s
        // against an 8 s limit on the owner's PC), and counts every thread in the process. A count of
        // work would not see a slower noise function. The loop below is a lattice hash plus quintic
        // gradient interpolation, as the terrain's Perlin noise is, so a busy or throttled core slows
        // both alike and the ratio stays put. Each is timed twice, interleaved, and the better run kept.
        // Measured on 2026-12-13 (2-core cloud VM, 27 runs, 20 of them with a Release BalanceHarness
        // loading both cores): 10.8 to 15.5, about 13.5 typical. The bound, 20, is about 1.5x that,
        // so a build twice as costly (about 27) fails.
        [Test]
        public void BuildsQuickly()
        {
            double build = double.MaxValue, calibration = double.MaxValue;
            for (int run = 0; run < 2; run++)
            {
                calibration = Math.Min(calibration, Time(() => Calibration(CalibrationPoints)));
                build = Math.Min(build, Time(() => new Terrain(3, 1)));
            }
            double ratio = build / calibration;
            TestContext.WriteLine($"REPORT terrain build on one thread: {build:F0} ms, calibration {calibration:F0} ms, ratio {ratio:F2} (bound {MaxRatio})");
            Assert.That(ratio, Is.LessThan(MaxRatio));
        }

        private const double MaxRatio = 20;
        private const int CalibrationPoints = 10_000_000;

        private static double Time(Action work)
        {
            var sw = Stopwatch.StartNew();
            work();
            return sw.Elapsed.TotalMilliseconds;
        }

        /// <summary>Gradient noise at <paramref name="points"/> points: written here, not taken from sim/, so it is a fixed yardstick.</summary>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)] // fully optimised from the first call, as the build is by its second
        private static float Calibration(int points)
        {
            float sum = 0f;
            for (int p = 0; p < points; p++)
            {
                float x = (p % 1024) * 0.0371f, y = (p / 1024) * 0.0293f;
                int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
                float fx = x - x0, fy = y - y0;
                float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
                float g00 = Corner(x0, y0, fx, fy), g10 = Corner(x0 + 1, y0, fx - 1f, fy);
                float g01 = Corner(x0, y0 + 1, fx, fy - 1f), g11 = Corner(x0 + 1, y0 + 1, fx - 1f, fy - 1f);
                float a = g00 + (g10 - g00) * u, b = g01 + (g11 - g01) * u;
                sum += a + (b - a) * v;
            }
            return sum;
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static float Corner(int ix, int iy, float dx, float dy)
        {
            ix = ((ix % 4096) + 4096) % 4096;
            iy = ((iy % 4096) + 4096) % 4096;
            uint h = (uint)ix * 0x9e3779b1u ^ (uint)iy * 0x85ebca77u ^ 0x27d4eb2fu;
            h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
            int k = (int)(h >> 28);
            return CornerX[k] * dx + CornerY[k] * dy;
        }

        private static readonly float[] CornerX = new float[16], CornerY = new float[16];

        static TerrainTests()
        {
            for (int k = 0; k < 16; k++) { CornerX[k] = MathF.Cos(k * MathF.PI / 8f); CornerY[k] = MathF.Sin(k * MathF.PI / 8f); }
        }
    }
}
