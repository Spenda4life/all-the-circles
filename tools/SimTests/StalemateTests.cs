using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The two-circle stalemate (#155): the harness's start is the circle it says, and a bot's patience override
    /// (<see cref="BotStyle.Patience"/>) is exact, infinite means never, and unset is the drawn patience as before.
    /// </summary>
    public class TwoCircleStalemateTests
    {
        private static Vector3 Centre(Aircraft a, float radius) =>
            a.Position + SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, SimMath.Flat(a.Velocity)), SimMath.Right) * radius;

        [Test]
        public void TheStartIsTwoJetsOppositeOnOneCircleAtTheSustainedTurn()
        {
            var c = Stalemate.Start;
            Jets.BestSustained(Jets.All[0], out float rate, out float speed);
            Assert.That(c.Speed, Is.EqualTo(speed).Within(3f), "the circle is flown at the best sustained turn's speed");
            Assert.That(c.Rate, Is.EqualTo(rate).Within(0.5f));
            Assert.That(c.Radius, Is.EqualTo(c.Speed / (c.Rate * SimMath.Deg2Rad)).Within(1f));
            Assert.That(c.G, Is.GreaterThan(4f), "a hard sustained turn, not a cruise");
            for (int seed = 1; seed <= 6; seed++)
            {
                var w = Stalemate.Create(seed, Terrain.Shared);
                Aircraft a = w.Aircraft[0], b = w.Aircraft[1];
                Assert.That(MathF.Abs(a.Speed - b.Speed), Is.LessThan(5f), "co-speed within 5 m/s");
                Assert.That(MathF.Abs(a.Speed - c.Speed), Is.LessThan(2.5f));
                // Both turn right round the same centre: their turn centres are one point, and they sit on opposite sides of it.
                Vector3 ca = Centre(a, c.Radius), cb = Centre(b, c.Radius);
                Assert.That(Vector3.Distance(SimMath.Flat(ca), SimMath.Flat(cb)), Is.LessThan(10f), $"seed {seed}: one circle");
                Assert.That(SimMath.Angle(SimMath.Flat(a.Position - ca), SimMath.Flat(b.Position - ca)) * SimMath.Rad2Deg,
                    Is.EqualTo(180f).Within(1f), $"seed {seed}: 180 deg apart");
                Assert.That(MathF.Abs(a.Altitude - b.Altitude), Is.LessThan(1f));
                foreach (var j in w.Aircraft)
                {
                    float bank = MathF.Atan2(-j.Body.Right.Y, j.Body.Up.Y) * SimMath.Rad2Deg;
                    Assert.That(bank, Is.EqualTo(c.Bank).Within(4f), $"seed {seed}: banked into the turn");
                    // The flight computer's state is the settled turn's: a step on the held stick makes the sustained g.
                    j.Body.Step();
                    Assert.That(j.Body.G, Is.EqualTo(c.G).Within(0.4f), $"seed {seed}: pulling the sustained g");
                    Assert.That(Vector3.Dot(Vector3.Cross(j.Velocity, j.Body.Up), SimMath.Up), Is.GreaterThan(0f), "turning right, like the other");
                }
            }
        }

        [Test]
        public void ASameSeedGivesTheSameStart()
        {
            var a = Stalemate.Create(9, Terrain.Shared);
            var b = Stalemate.Create(9, Terrain.Shared);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(a.Aircraft[i].Position, Is.EqualTo(b.Aircraft[i].Position));
                Assert.That(a.Aircraft[i].Velocity, Is.EqualTo(b.Aircraft[i].Velocity));
            }
        }

        /// <summary>When a tactics bot first runs out from an enemy hanging still 1.5 km off its wing with its nose away (no shot, ever); -1 if never.</summary>
        private static float FirstRun(BotStyle style, float seconds, int seed = 4)
        {
            float savedPatience = SimConfig.BotPatience;
            SimConfig.BotPatience = 100f; // the drawn patience far off, so only an override can make it go
            try
            {
                var w = new World(5);
                var bot = new BotBrain(seed) { Style = style, Level = T.Rules };
                T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
                var them = T.Jet(w, 1, new Vector3(1500, 6000, 0), new Vector3(1f, 0, 0), 0f, null);
                them.Frozen = true;
                float first = -1f;
                T.Run(w, seconds, () => { if (first < 0f && bot.Extending) first = w.Time; });
                return first;
            }
            finally { SimConfig.BotPatience = savedPatience; }
        }

        private static BotStyle Guns(float? patience) => new BotStyle
        {
            Name = "test", Guns = true, Defend = true, Burner = true, Tactics = true, Patience = patience,
        };

        [Test]
        public void UnsetPatienceIsTheDrawnOne()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var plain = new BotBrain(seed) { Level = T.Rules };
                var unset = new BotBrain(seed) { Style = Guns(null), Level = T.Rules };
                Assert.That(unset.Patience, Is.EqualTo(plain.Patience));
                Assert.That(plain.Patience, Is.InRange(SimConfig.BotPatience * 0.7f, SimConfig.BotPatience * 1.3f));
            }
            Assert.That(FirstRun(Guns(null), 20f), Is.EqualTo(-1f), "unset, the drawn patience (100 s here) still holds it");
        }

        [Test]
        public void AFiniteOverrideIsTheExactPatience()
        {
            for (int seed = 1; seed <= 20; seed++)
                Assert.That(new BotBrain(seed) { Style = Guns(3f), Level = T.Rules }.Patience, Is.EqualTo(3f), "no spread");
            // The fight starts once the enemy is seen; from then on 1 s more patience is a run 1 s later, whatever the bot drew.
            foreach (int seed in new[] { 4, 11 })
            {
                float at1 = FirstRun(Guns(1f), 20f, seed), at2 = FirstRun(Guns(2f), 20f, seed);
                Assert.That(at1, Is.GreaterThan(1f), $"seed {seed}: not before its patience");
                Assert.That(at2 - at1, Is.EqualTo(1f).Within(0.05f), $"seed {seed}: the override is the patience");
            }
        }

        [Test]
        public void AnInfiniteOverrideNeverLeaves()
        {
            Assert.That(FirstRun(Guns(float.PositiveInfinity), 120f), Is.EqualTo(-1f));
            // Nor from the stalemate start, over a long fight with missiles.
            var w = Stalemate.Create(3, Terrain.Shared);
            var style = Stalemate.Style("Stayer", true, float.PositiveInfinity);
            foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Style = style;
            bool ran = false;
            T.Run(w, 120f, () => { foreach (var a in w.Aircraft) ran |= ((BotBrain)a.Pilot).Extending; });
            Assert.That(ran, Is.False);
        }
    }
}
