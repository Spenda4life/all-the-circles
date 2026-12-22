using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using AllTheCircles.Sim;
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
            for (int i = 100; i < Terrain.Size; i += 400) // several columns: one may miss the steep mountains the seam crosses
                for (int j = 0; j < Terrain.Size; j += 7) typical = Math.Max(typical, Math.Abs(T.Sample(i, j) - T.Sample(i + 1, j)));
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
        public void EverySpotStartsBothTeamsOverLowGroundWithAClearRun()
        {
            foreach (var spot in StartSpots.All)
                foreach (var s in new[] { spot, spot.Swapped() })
                {
                    var ground = T.At(s);
                    var team = new AircraftType[4];
                    var w = World.CreateMatch(team, team, 5, ground, s.Heading);
                    foreach (var a in w.Aircraft)
                    {
                        Assert.That(SimMath.Angle(a.Forward, -SimMath.Flat(a.Position)), Is.LessThan(0.1f), $"{s.Name}: faces the middle");
                        float top = 0f;
                        for (float d = 0f; d <= 5000f; d += 50f) { var p = a.Position + a.Forward * d; top = Math.Max(top, ground.Surface(p.X, p.Z)); }
                        Assert.That(top, Is.LessThan(800f), $"{s.Name}: ground in the first 5 km");
                    }
                    var ends = w.Aircraft[0].Forward - w.Aircraft[4].Forward;
                    Assert.That(ends.Length(), Is.EqualTo(2f).Within(0.01f), $"{s.Name}: the teams face each other");
                    float peak = 0f;
                    for (float x = -6000f; x <= 6000f; x += 200f)
                        for (float z = -6000f; z <= 6000f; z += 200f) peak = Math.Max(peak, ground.Surface(x, z));
                    TestContext.WriteLine($"REPORT {s.Name}: highest ground near the middle {peak:0} m");
                    Assert.That(peak, Is.GreaterThan(1200f), $"{s.Name}: something to fight round");
                }
        }

        [Test]
        public void AShortStartDistanceNeverStartsAJetInAMountain()
        {
            float depth = SimConfig.SpawnDepth;
            try
            {
                foreach (float distance in new[] { 4000f, 8000f, 12000f, 20000f, 50000f })
                {
                    SimConfig.SpawnDepth = distance / 2f;
                    foreach (var spot in StartSpots.All)
                        foreach (var s in new[] { spot, spot.Swapped() })
                        {
                            var w = World.CreateMatch(new AircraftType[4], new AircraftType[4], 5, T.At(s), s.Heading);
                            foreach (var a in w.Aircraft)
                            {
                                Assert.That(a.Clearance, Is.GreaterThan(SimConfig.SpawnClearance - 100f), $"{s.Name} at {distance:0} m");
                                Assert.That(a.Position.Y, Is.EqualTo(w.Aircraft[0].Position.Y).Within(0.1f), "nobody has the height on anybody");
                            }
                        }
                }
            }
            finally { SimConfig.SpawnDepth = depth; }
        }

        [Test]
        public void CapTeamsFlyToTheirPostsWithoutCrossing()
        {
            // Both teams' places run left to right as they face; red's posts were once the other way round.
            var closest = new float[2];
            const int matches = 8;
            for (int seed = 1; seed <= matches; seed++)
            {
                var w = World.CreateMatch(new AircraftType[4], new AircraftType[4], seed);
                Plans.Cap.Assign(w, 0);
                Plans.Cap.Assign(w, 1);
                var min = new[] { float.MaxValue, float.MaxValue };
                for (int k = 0; k < 30 * SimConfig.TickRate; k++)
                {
                    w.Tick(SimConfig.Dt);
                    foreach (var a in w.Aircraft)
                        foreach (var b in w.Aircraft)
                            if (a.Id < b.Id && a.Team == b.Team) min[a.Team] = Math.Min(min[a.Team], (a.Position - b.Position).Length());
                }
                for (int t = 0; t < 2; t++) closest[t] += min[t] / matches;
            }
            TestContext.WriteLine($"REPORT closest teammates on the way to a Cap: blue {closest[0]:0} m, red {closest[1]:0} m");
            Assert.That(closest[0], Is.GreaterThan(180f));
            Assert.That(closest[1], Is.GreaterThan(180f));
        }

        [Test]
        public void ASpotMovesTheMapNotItsShape()
        {
            var s = StartSpots.All[0];
            var g = T.At(s);
            Assert.That(g.Heights, Is.SameAs(T.Heights));
            Assert.That(g.Height(1234f, -5678f), Is.EqualTo(T.Height(18000f + 1234f, -18000f - 5678f)).Within(0.5f));
            Assert.That(g.At(StartSpots.All[1]).OriginI, Is.EqualTo(T.At(StartSpots.All[1]).OriginI), "a spot is a place on the map, not a step from the last one");
        }

        [Test]
        public void SeedsDrawEverySpotAboutEqually()
        {
            var n = new Dictionary<(string, float), int>();
            for (int seed = 1; seed <= 7000; seed++)
            {
                var s = StartSpots.Of(seed);
                n[(s.Name, s.Heading)] = n.GetValueOrDefault((s.Name, s.Heading)) + 1;
            }
            Assert.That(n.Count, Is.EqualTo(14), "seven places, either end");
            foreach (var kv in n) Assert.That(kv.Value, Is.InRange(400, 600), kv.Key.ToString());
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
