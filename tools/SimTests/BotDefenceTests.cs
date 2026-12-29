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

        /// <summary>
        /// The owner's fight of 2026-12-28: a rate jet at 146 m/s, hot from the burner, and two missiles a second apart from
        /// 1.9 km dead astern with 105 and 150 lock. How many of 20 bots it kills.
        /// </summary>
        private static int KilledByThePair(BotLevel level)
        {
            int dead = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var w = new World(seed);
                var me = w.Spawn(AircraftType.RateJet, 1, new Vector3(0, 3500, 0), SimMath.Forward, 146f, new BotBrain(seed) { Level = level });
                me.Heat = WeaponDefs.Lock.MaxHeat;
                var them = w.Spawn(AircraftType.RadiusJet, 0, new Vector3(0, 3500, -1940), SimMath.Forward, 110f, null);
                them.Frozen = true;
                void Shoot(int id, float locked) => w.Missiles.Add(new Missile
                {
                    Id = id, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 0, TargetId = me.Id, TrackId = me.Id, Track = TrackKind.Aircraft,
                    Position = them.Position, PrevPosition = them.Position, Velocity = SimMath.Forward * 110f, Mass = WeaponDefs.Missile.LaunchMass, Lock = locked,
                });
                Shoot(901, 105f);
                T.Run(w, 1f);
                Shoot(902, 150f);
                T.Run(w, 20f);
                if (!me.Alive) dead++;
            }
            return dead;
        }

        [Test]
        public void TwoStrongMissilesTogetherAreBeatenByAllButEasy()
        {
            Assert.That(KilledByThePair(BotLevels.Hard), Is.LessThanOrEqualTo(1), "Hard");
            Assert.That(KilledByThePair(BotLevels.Medium), Is.LessThanOrEqualTo(3), "Medium");
            Assert.That(KilledByThePair(BotLevels.Easy), Is.GreaterThanOrEqualTo(8), "Easy stays beatable");
        }
    }
}
