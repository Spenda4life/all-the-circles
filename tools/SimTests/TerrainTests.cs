using System;
using System.Collections.Generic;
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
        public void EveryCopyIsTheSame()
        {
            var other = new Terrain();
            for (int i = 0; i < T.Heights.Length; i++)
                if (BitConverter.SingleToInt32Bits(other.Heights[i]) != BitConverter.SingleToInt32Bits(T.Heights[i]))
                    Assert.Fail($"height {i} differs between copies");
            Assert.That(other.Min, Is.EqualTo(T.Min));
            Assert.That(other.Max, Is.EqualTo(T.Max));
        }

        [Test]
        public void RepeatsWithoutASeam()
        {
            const int edge = Terrain.Size / 2; // the grid starts at the map's middle, so its edges meet half way along
            float worst = 0f;
            for (int j = 0; j < Terrain.Size; j += 7)
            {
                worst = Math.Max(worst, Math.Abs(T.Sample(edge - 1, j) - T.Sample(edge, j)));
                worst = Math.Max(worst, Math.Abs(T.Sample(j, edge - 1) - T.Sample(j, edge)));
            }
            float typical = 0f;
            for (int i = 100; i < Terrain.Size; i += 400) // several columns: one may miss the steep mountains the seam crosses
                for (int j = 0; j < Terrain.Size; j += 7) typical = Math.Max(typical, Math.Abs(T.Sample(i, j) - T.Sample(i + 1, j)));
            Assert.That(worst, Is.LessThan(typical * 1.5f + 1f), "the edge step is no bigger than an ordinary one");
            Assert.That(T.Height(-25f, 1234f), Is.EqualTo(T.Height(Terrain.Tile - 25f, 1234f)).Within(0.01f));
        }

        [Test]
        public void IsMostlyHillsRoundALakeAndTwoPeaks()
        {
            int water = 0, low = 0, high = 0;
            foreach (float h in T.Heights) { if (h < 0) water++; else if (h < 600) low++; else if (h > 1500) high++; }
            float n = T.Heights.Length;
            TestContext.WriteLine($"REPORT terrain: {T.Min:0} to {T.Max:0} m; water {water / n:P0}, lowland {low / n:P0}, above 1500 m {high / n:P1}");
            Assert.That(water / n, Is.InRange(0.03f, 0.08f));
            Assert.That(low / n, Is.GreaterThan(0.5f));
            Assert.That(high / n, Is.InRange(0.02f, 0.06f));
            Assert.That(T.Max, Is.EqualTo(3962f).Within(5f));
        }

        [Test]
        public void EverySpotStartsBothTeamsWithAClearRunAndGroundToFightRound()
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
                        Assert.That(top, Is.LessThan(1100f), $"{s.Name}: ground in the first 5 km");
                    }
                    var ends = w.Aircraft[0].Forward - w.Aircraft[4].Forward;
                    Assert.That(ends.Length(), Is.EqualTo(2f).Within(0.01f), $"{s.Name}: the teams face each other");
                    float peak = 0f;
                    for (float x = -6000f; x <= 6000f; x += 200f)
                        for (float z = -6000f; z <= 6000f; z += 200f) peak = Math.Max(peak, ground.Surface(x, z));
                    TestContext.WriteLine($"REPORT {s.Name}: highest ground near the middle {peak:0} m");
                    Assert.That(peak, Is.GreaterThan(750f), $"{s.Name}: something to fight round");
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
            Assert.That(g.Height(1234f, -5678f), Is.EqualTo(T.Height(s.East * Terrain.Cell + 1234f, s.North * Terrain.Cell - 5678f)).Within(0.5f));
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
    }
}
