using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The one river and the gorge it cuts through the mountains (owner, 2026-12-31): deep and winding, and a jet can fly it.</summary>
    public class RiverTests
    {
        private static Terrain Map => Terrain.Shared;
        private static IReadOnlyList<RiverPoint> River => Map.River;
        // The gorge by the river's height: it goes in at about 2,790 ft and comes out at about 660 ft.
        private static readonly int From = River.TakeWhile(p => p.Level > 848f).Count(), To = River.TakeWhile(p => p.Level > 202f).Count();

        private static Vector2 Way(int k) => Vector2.Normalize(River[Math.Min(k + 1, River.Count - 1)].Position - River[Math.Max(k - 1, 0)].Position);

        [Test]
        public void ItRunsDownhillToTheLakeInABedOfItsOwn()
        {
            Assert.That(River[0].Level, Is.GreaterThan(1200f), "starts high");
            Assert.That(River[^1].Level, Is.EqualTo(0f).Within(1f), "ends at the lake's height");
            Assert.That(Map.Height(River[^1].Position.X + Way(River.Count - 1).X * 500f, River[^1].Position.Y + Way(River.Count - 1).Y * 500f), Is.LessThan(0f), "in the lake");
            for (int k = 1; k < River.Count; k++) Assert.That(River[k].Level, Is.LessThanOrEqualTo(River[k - 1].Level + 0.001f), $"point {k}");
            for (int k = From; k < To; k++)
            {
                var p = River[k];
                Assert.That(Map.Height(p.Position.X, p.Position.Y), Is.LessThan(p.Level), $"bed under the water at {k}");
                Assert.That(Map.RiverAt(p.Position.X, p.Position.Y), Is.EqualTo(p.Level).Within(0.5f));
            }
        }

        [Test]
        public void ItsWaterIsFoundFromAnyStartSpotAndNowhereElse()
        {
            var p = River[(From + To) / 2];
            foreach (var spot in StartSpots.All)
            {
                var g = Map.At(spot);
                float x = p.Position.X - g.OriginI * Terrain.Cell, z = p.Position.Y - g.OriginJ * Terrain.Cell;
                Assert.That(g.RiverAt(x, z), Is.EqualTo(p.Level).Within(0.5f), spot.Name);
                Assert.That(g.RiverAt(x, z + 3000f), Is.Null, spot.Name);
            }
            Assert.That(Terrain.Island.RiverAt(0f, 0f), Is.Null);
        }

        [Test]
        public void TheGorgeHasSteepWallsOnBothSides()
        {
            int steep = 0;
            for (int k = From; k < To; k++)
            {
                var p = River[k];
                var across = new Vector2(Way(k).Y, -Way(k).X);
                float Rise(float side) => Enumerable.Range(0, 5).Max(n => { var q = p.Position + across * side * (p.Width / 2f + n * 50f); return Map.Height(q.X, q.Y); }) - p.Level;
                if (Rise(1f) > 240f && Rise(-1f) > 240f) steep++;
            }
            float share = steep / (float)(To - From);
            TestContext.WriteLine($"REPORT gorge {(To - From) * 50f / 1852f:0.0} NM, both walls over 800 ft within 200 m along {share:P0}");
            Assert.That(share, Is.GreaterThan(0.75f));
        }

        /// <summary>Flies down the middle of the river, 100 m over the water, aiming at a point a little over a second ahead.</summary>
        private sealed class Threader : IPilot
        {
            public float Speed; public int Along; public float Least = float.MaxValue;
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                var at = new Vector2(me.Position.X, me.Position.Z);
                while (Along < River.Count - 1 && Vector2.Distance(at, River[Along + 1].Position) < Vector2.Distance(at, River[Along].Position)) Along++;
                Least = MathF.Min(Least, me.Clearance);
                var to = River[Math.Min(Along + (int)(me.Speed * 1.3f / 50f), River.Count - 1)];
                float over = to.Level + 100f - me.Position.Y;
                Autopilot.Steer(me, new Vector3(to.Position.X - at.X, over, to.Position.Y - at.Y), ref input);
                Autopilot.HoldSpeed(me, Speed, ref input, true);
            }
        }

        [Test]
        public void AJetCanFlyDownTheGorge()
        {
            foreach (float speed in new[] { 150f, 200f, 250f, 300f })
            {
                var runs = new (bool Through, string Line)[2];
                Parallel.For(0, 2, n =>
                {
                    var type = n == 0 ? AircraftType.RateJet : AircraftType.RadiusJet;
                    var w = new World(1, Map);
                    var p = River[From];
                    var pilot = new Threader { Speed = speed, Along = From };
                    var a = w.Spawn(type, 0, new Vector3(p.Position.X, p.Level + 100f, p.Position.Y), new Vector3(Way(From).X, 0f, Way(From).Y), speed, pilot);
                    T.Park(w, 1);
                    T.Run(w, 200f, () => { if (pilot.Along >= To) a.Frozen = true; });
                    bool through = a.Alive && pilot.Along >= To;
                    runs[n] = (through, $"{type} {(through ? "through" : $"crashed {(pilot.Along - From) * 50} m in")}, never lower than {pilot.Least:0} m");
                });
                TestContext.WriteLine($"REPORT {speed * 1.944f:0} kt: {runs[0].Line}; {runs[1].Line}");
                Assert.That(runs.All(r => r.Through), $"at {speed} m/s");
            }
        }
    }
}
