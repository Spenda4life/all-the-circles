using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>A round does the same damage at any distance inside the gun's reach; from farther off fewer of them hit (owner's ask, 2026-12-30).</summary>
    public class GunDamageTests
    {
        private const float Ft = 0.3048f;

        [TestCase(500f), TestCase(1200f), TestCase(1700f)]
        public void ABulletIsABullet(float feet) => Assert.That(OneRound(feet * Ft, 1f), Is.EqualTo((true, WeaponDefs.Gun.Damage)));

        [TestCase(1f, TestName = "ARoundFromBeyondItsReachIsNoHit")]
        [TestCase(-1f, TestName = "ARoundFromBeyondItsReachIsNoHitHeadOnEither")]
        public void ARoundBeyondItsReach(float way) => Assert.That(OneRound(2060f * Ft, way).Hit, Is.False);

        /// <summary>With the pip held dead astern, in the cone the auto aim's lock allows at that distance.</summary>
        [TestCase(500f, 25f), TestCase(1000f, 25f), TestCase(1500f, 28f), TestCase(1990f, 32f)]
        public void RoundsToKillWithThePipHeld(float feet, float rounds)
        {
            var g = WeaponDefs.Gun;
            var rng = new System.Random(5);
            float r = feet * Ft;
            float Off() => (float)(rng.NextDouble() * 2 - 1);
            float best = g.AimBuild(r, 0f, 0f), held = System.MathF.Min(1f, best * best * GunDef.FullLock), cone = g.SpreadAt(held); // as World.UpdateGunLock
            const int n = 40000;
            int hits = 0;
            for (int i = 0; i < n; i++)
            {
                var frame = (i % 2 == 0 ? AircraftDefs.RateJet : AircraftDefs.RadiusJet).Frame;
                var turned = Quaternion.CreateFromYawPitchRoll(0.6f * Off(), 0.6f * Off(), System.MathF.PI * Off()); // the views a chase gives
                var way = Vector3.Normalize(new Vector3(cone * Off(), cone * Off(), 1f));
                var b = new Bullet { PrevPosition = way * (r - 30f), Position = way * (r + 30f) };
                var at = new Vector3(0, 0, r);
                if (World.RoundHits(b, at, at, turned, turned, frame, g.HitScale * g.HitShare(held))) hits++;
            }
            Assert.That(AircraftDefs.RateJet.Health / g.Damage * n / hits, Is.EqualTo(rounds).Within(10).Percent);
        }

        private static (bool Hit, float Damage) OneRound(float range, float way)
        {
            var w = new World(1);
            T.Park(w, 0);
            var them = T.Jet(w, 1, new Vector3(0, 5000, range), SimMath.Forward * way, 250f);
            var from = new Vector3(0, 5000, 0);
            w.Bullets.Add(new Bullet { Position = from, PrevPosition = from, Fired = from, Velocity = SimMath.Forward * 1250f, OwnerId = 0, Team = 0 });
            bool hit = T.Record(w, 1.5f).Any(e => e.Type == SimEventType.GunHit);
            return (hit, them.Def.Health - them.Health);
        }
    }
}
