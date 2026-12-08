using System;
using System.Diagnostics;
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

        // Guards the build's cost (it runs at every match start). Built on one thread so the
        // number is the work itself: process CPU time over a parallel build also counts idle
        // workers spinning, which grows with the core count (4 s on 2 cores, 15 s on 12 threads;
        // issue 79). CPU time, not wall time, so other processes on a loaded machine don't
        // stretch it. The one-thread build costs about 2.5 s of CPU.
        [Test]
        public void BuildsQuickly()
        {
            var proc = Process.GetCurrentProcess();
            var cpu0 = proc.TotalProcessorTime;
            var sw = Stopwatch.StartNew();
            new Terrain(3, 1);
            sw.Stop();
            proc.Refresh();
            double cpuMs = (proc.TotalProcessorTime - cpu0).TotalMilliseconds;
            TestContext.WriteLine($"REPORT terrain build on one thread: {cpuMs:F0} ms CPU, {sw.ElapsedMilliseconds} ms wall");
            Assert.That(cpuMs, Is.LessThan(LimitMs));
        }

        private const double LimitMs = 8000;
    }
}
