using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>A gun round's damage falls with distance (owner's ask, 2026-12-30): 10 hits kill at 500 ft, 25 at 2,000, none do anything beyond.</summary>
    public class GunDamageTests
    {
        private const float Ft = 0.3048f;

        [TestCase(0f, 10), TestCase(500f, 10), TestCase(1000f, 13), TestCase(1500f, 17), TestCase(1999f, 25)]
        public void HitsToKill(float feet, int hits) =>
            Assert.That((int)System.MathF.Ceiling(AircraftDefs.RateJet.Health / WeaponDefs.Gun.DamageAt(feet * Ft) - 0.01f), Is.EqualTo(hits));

        [Test]
        public void ARoundBeyondItsReachIsNoHit() => Assert.That(OneRound(2060f * Ft, 1f).Hit, Is.False);

        /// <summary>One round at a jet flying the same way or straight at us counts from where it was fired, not from where they met.</summary>
        [TestCase(1f, TestName = "RangeCountsFromWhereItWasFiredInAChase")]
        [TestCase(-1f, TestName = "RangeCountsFromWhereItWasFiredHeadOn")]
        public void RangeCountsFromWhereItWasFired(float way)
        {
            const float range = 1200f * Ft;
            var (hit, damage) = OneRound(range, way);
            Assert.That(hit, Is.True);
            float slack = 60f * Ft; // a tick's flight and the jet's length
            Assert.That(damage, Is.InRange(WeaponDefs.Gun.DamageAt(range + slack), WeaponDefs.Gun.DamageAt(range - slack)));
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
