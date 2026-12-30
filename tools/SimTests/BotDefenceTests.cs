using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>What a bot does about a missile on it (owner's ask, 2026-12-24): burner off first, at every level.</summary>
    public class BotDefenceTests
    {
        /// <summary>A bot flown slow behind a jet running away from it, with or without a missile closing from far behind; its seconds on the burner from 5 s in.</summary>
        private static float SecondsOnBurner(BotLevel level, bool missile)
        {
            var w = new World(5);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 180f, new BotBrain(4) { Level = level });
            var them = T.Jet(w, 1, new Vector3(0, 6000, 5000), SimMath.Forward, 0f, null);
            them.Frozen = true;
            Missile m = null;
            if (missile)
                w.Missiles.Add(m = new Missile
                {
                    Id = 99, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 1, TargetId = me.Id, TrackId = me.Id, Detected = true,
                    Position = new Vector3(0, 6000, -4000), PrevPosition = new Vector3(0, 6000, -4000), Velocity = new Vector3(0, 0, 300),
                    Mass = WeaponDefs.Missile.LaunchMass,
                });
            float on = 0f, t = 0f;
            T.Run(w, 7f, () =>
            {
                t += SimConfig.Dt;
                them.Position = me.Position + me.Forward * 3000f; // always just out of reach
                me.Body.Velocity = me.Forward * 110f;              // always short of speed: it wants the burner
                if (m != null) { m.Position = me.Position - me.Forward * 2500f; m.Velocity = me.Velocity + me.Forward * 300f; m.Age = 1f; } // held 8 s out
                if (t > 5f && me.Body.Burner) on += SimConfig.Dt;
            });
            return on;
        }

        [Test]
        public void EveryLevelDropsTheBurnerForAMissileStillFarOut()
        {
            foreach (var level in BotLevels.All)
            {
                Assert.That(SecondsOnBurner(level, missile: false), Is.GreaterThan(1f), level.Name + ": chases on the burner when nothing is on it");
                Assert.That(SecondsOnBurner(level, missile: true), Is.Zero, level.Name + ": off the burner with a missile 8 s out");
            }
        }

        /// <summary>How many of 20 bots at 200 m/s die to this many full-lock missiles, 3 s apart, from 2.5 NM dead astern.</summary>
        private static int Killed(BotLevel level, int missiles)
        {
            int dead = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var w = new World(seed);
                var me = w.Spawn(AircraftType.RateJet, 1, new Vector3(0, 3500, 0), SimMath.Forward, 200f, new BotBrain(seed) { Level = level });
                var them = w.Spawn(AircraftType.RadiusJet, 0, new Vector3(0, 3500, -2.5f * 1852f), SimMath.Forward, 200f, null);
                them.Frozen = true;
                for (int i = 0; i < missiles; i++)
                {
                    Vector3 to = SimMath.SafeNormalize(me.Position - them.Position, SimMath.Forward); // the shooter keeps its distance behind
                    them.Position = them.PrevPosition = me.Position - to * 2.5f * 1852f;
                    w.Missiles.Add(new Missile
                    {
                        Id = 901 + i, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 0, TargetId = me.Id, TrackId = me.Id, Track = TrackKind.Aircraft,
                        Position = them.Position, PrevPosition = them.Position, Velocity = to * 200f, Mass = WeaponDefs.Missile.LaunchMass, Lock = 150f,
                    });
                    T.Run(w, 3f);
                }
                T.Run(w, 20f);
                if (!me.Alive) dead++;
            }
            return dead;
        }

        /// <summary>The owner's yardstick, 2026-12-30: one missile is almost always beaten, four well spaced almost always kill.</summary>
        [Test]
        public void OneFullLockMissileIsBeatenAndFourSpacedOnesKill()
        {
            int one = Killed(BotLevels.Hard, 1), four = Killed(BotLevels.Hard, 4), medium = Killed(BotLevels.Medium, 1), easy = Killed(BotLevels.Easy, 1);
            TestContext.WriteLine($"Hard: {one} and {four} of 20; one on Medium {medium}, on Easy {easy}");
            Assert.That(one, Is.LessThanOrEqualTo(3), "Hard, one");
            Assert.That(four, Is.GreaterThanOrEqualTo(16), "Hard, four");
            Assert.That(easy, Is.GreaterThanOrEqualTo(10), "Easy, one");
        }

        /// <summary>Flares ten bots drop in 3 s with a full-lock missile held this many seconds from impact, and where their noses end up.</summary>
        private static (int Flares, string Noses) Answer(BotLevel level, float time)
        {
            int flares = 0;
            string noses = "";
            for (int seed = 1; seed <= 10; seed++)
            {
                var w = new World(seed);
                var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, new BotBrain(seed) { Level = level });
                var them = T.Park(w, 1);
                var m = new Missile { Id = 99, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 1, TargetId = me.Id, TrackId = me.Id, Track = TrackKind.Aircraft, Mass = WeaponDefs.Missile.LaunchMass, Detected = true };
                w.Missiles.Add(m);
                int before = me.Flares;
                void Hold() { m.Position = m.PrevPosition = me.Position - me.Forward * (500f * time); m.Velocity = me.Velocity + me.Forward * 500f; m.Age = 0f; m.Lock = 150f; }
                Hold();
                T.Run(w, 3f, Hold);
                flares += before - me.Flares;
                noses += me.Forward;
            }
            return (flares, noses);
        }

        /// <summary>Owner, 2026-12-28: the early defense is Hard's alone. The others turn from 3 s and flare from 2 s to 0.3 s, whatever the lock.</summary>
        [Test]
        public void OnlyHardDefendsEarly()
        {
            foreach (var level in new[] { BotLevels.Easy, BotLevels.Medium })
            {
                var far = Answer(level, 10f);
                Assert.That(far.Flares, Is.Zero, level.Name + ": no flares 10 s out");
                Assert.That(Answer(level, 3.5f), Is.EqualTo(far), level.Name + ": flies the same with the missile 3.5 s out as with it 10 s out");
                Assert.That(Answer(level, 2.5f).Noses, Is.Not.EqualTo(far.Noses), level.Name + ": turns 2.5 s out");
                Assert.That(Answer(level, 2.5f).Flares, Is.Zero, level.Name + ": no flares 2.5 s out");
                Assert.That(Answer(level, 1.5f).Flares, Is.GreaterThan(0), level.Name + ": flares 1.5 s out");
                Assert.That(Answer(level, 0.2f).Flares, Is.Zero, level.Name + ": no flares 0.2 s out");
            }
            Assert.That(Answer(BotLevels.Hard, 2.5f).Flares, Is.GreaterThan(0), "Hard flares 2.5 s out at a full lock");
            Assert.That(Answer(BotLevels.Hard, 3.5f).Noses, Is.Not.EqualTo(Answer(BotLevels.Hard, 10f).Noses), "Hard turns 3.5 s out");
        }
    }
}
