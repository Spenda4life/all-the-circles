using System;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The gorges and their caverns (owner, 2026-12-30): hard to fly through, but it can be done.</summary>
    public class GorgeTests
    {
        private static Terrain Map => Terrain.Shared;

        [Test]
        public void OneNearEachStartSpotWithACavernUnderRock()
        {
            Assert.That(Map.Gorges.Count, Is.EqualTo(StartSpots.All.Count));
            for (int k = 0; k < Map.Gorges.Count; k++)
            {
                var g = Map.Gorges[k];
                var spot = new Vector2(StartSpots.All[k].East, StartSpots.All[k].North) * Terrain.Cell;
                float near = float.MaxValue, rock = float.MaxValue;
                for (float s = 900f; s <= g.Length - 900f; s += 25f) // its ends are creeks
                {
                    var p = g.At(s);
                    near = MathF.Min(near, Vector2.Distance(p, spot));
                    if (s < g.CavernFrom || s > g.CavernTo) Assert.That(Map.Surface(p.X, p.Y), Is.Zero, $"{StartSpots.All[k].Name}: water at {s:0} m");
                    else if (s > g.CavernFrom + 150f && s < g.CavernTo - 150f) rock = MathF.Min(rock, Map.Surface(p.X, p.Y) - Gorge.CavernHeight);
                }
                TestContext.WriteLine($"REPORT {StartSpots.All[k].Name}: {g.Length / 1852f:0.0} NM long, {near / 1852f:0.0} NM from the middle, {rock:0} m of rock over the cavern");
                Assert.That(near, Is.LessThan(4000f));
                Assert.That(rock, Is.GreaterThan(40f));
            }
        }

        [Test]
        public void ACavernIsHollowAndTheRockRoundItIsNot([Values(0, 3, 6)] int which)
        {
            var g = Map.Gorges[which];
            var ground = Map.At(StartSpots.All[which]);
            var middle = new Vector2(ground.OriginI, ground.OriginJ) * Terrain.Cell;
            Vector3 P(float s, float up, float right = 0f)
            {
                var way = g.Heading(s);
                var p = g.At(s) - middle + new Vector2(way.Y, -way.X) * right;
                return new Vector3(p.X, up, p.Y);
            }
            float mid = (g.CavernFrom + g.CavernTo) / 2f;
            Assert.That(ground.Under(P(mid, 40f)), Is.Zero, "over the water");
            Assert.That(ground.Under(P(mid, 130f)), Is.GreaterThan(130f), "in the roof");
            Assert.That(ground.Under(P(mid, 40f, 80f)), Is.GreaterThan(100f), "in the wall");
            Assert.That(ground.Under(P(mid, 5000f)), Is.EqualTo(ground.Surface(P(mid, 0f).X, P(mid, 0f).Z)), "over the mountain");
            Assert.That(ground.Clear(P(mid - 100f, 40f), P(mid + 100f, 40f)), "along it");
            Assert.That(ground.Clear(P(mid, 40f), P(mid, 5000f, 300f)), Is.False, "out through the roof");
        }

        /// <summary>Flies down the middle of a gorge, low, aiming at a point a little over a second ahead.</summary>
        private sealed class Threader : IPilot
        {
            public Gorge Gorge; public Vector2 Middle; public float Speed, Along;
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                var at = new Vector2(me.Position.X, me.Position.Z);
                while (Along < Gorge.Length - 50f && Vector2.Distance(at, Gorge.At(Along + 25f) - Middle) < Vector2.Distance(at, Gorge.At(Along) - Middle)) Along += 25f;
                var to = Gorge.At(MathF.Min(Along + me.Speed * 1.3f, Gorge.Length)) - Middle;
                Autopilot.Steer(me, new Vector3(to.X, 50f + 1.5f * (50f - me.Position.Y), to.Y) - me.Position with { Y = 50f }, ref input);
                Autopilot.HoldSpeed(me, Speed, ref input, true);
            }
        }

        private static (bool Through, float At) Fly(int which, AircraftType type, float speed)
        {
            var g = Map.Gorges[which];
            var ground = Map.At(StartSpots.All[which]);
            var middle = new Vector2(ground.OriginI, ground.OriginJ) * Terrain.Cell;
            float from = MathF.Max(1200f, g.CavernFrom - 3000f), to = MathF.Min(g.Length - 1200f, g.CavernTo + 3000f);
            var w = new World(1, ground);
            var way = g.Heading(from);
            var p = g.At(from) - middle;
            var pilot = new Threader { Gorge = g, Middle = middle, Speed = speed, Along = from };
            var a = w.Spawn(type, 0, new Vector3(p.X, 50f, p.Y), new Vector3(way.X, 0f, way.Y), speed, pilot);
            T.Park(w, 1);
            T.Run(w, 80f, () => { if (pilot.Along >= to) a.Frozen = true; });
            return (a.Alive && pilot.Along >= to, pilot.Along - g.CavernFrom);
        }

        [Test]
        public void AJetCanFlyThroughEveryOne()
        {
            var types = new[] { AircraftType.RateJet, AircraftType.RadiusJet };
            foreach (float speed in new[] { 150f, 200f, 250f, 300f })
            {
                var runs = types.SelectMany(t => Enumerable.Range(0, Map.Gorges.Count).Select(k => (t, k, r: Fly(k, t, speed)))).ToList();
                TestContext.WriteLine($"REPORT {speed * 1.944f:0} kt: {runs.Count(r => r.r.Through)} of {runs.Count} got through; crashed "
                    + string.Join(", ", runs.Where(r => !r.r.Through).Select(r => $"{r.t} {StartSpots.All[r.k].Name} at {r.r.At:0} m")));
                if (speed == 200f) Assert.That(runs.All(r => r.r.Through), "every gorge can be flown at 390 kt");
            }
        }
    }
}
