using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The guns to try (GunDef.Version, owner's ask, 2026-12-30): easy up close, nearly nothing from half a mile.</summary>
    public class CloseGunTests
    {
        private readonly GunDef _g = WeaponDefs.Gun;
        private const float Near = 300f, HalfMile = 926f;

        [TearDown]
        public void Reset() => _g.Version = 0;

        [Test]
        public void TodaysGunIsTheSameAtEveryRange()
        {
            foreach (float r in new[] { Near, HalfMile })
            {
                Assert.That(_g.DamageAt(r), Is.EqualTo(_g.Damage));
                Assert.That(_g.HitScaleAt(r), Is.EqualTo(_g.HitScale));
            }
        }

        [Test]
        public void EveryOtherGunBarelyHurtsFromHalfAMile([Values(1, 2, 3, 4)] int version)
        {
            _g.Version = version;
            Assert.That(_g.DamageAt(HalfMile) * 100f, Is.LessThan(AircraftDefs.RateJet.Health), "a hundred hits don't kill");
            Assert.That(_g.DamageAt(Near), Is.GreaterThanOrEqualTo(_g.Damage));
        }

        /// <summary>A shooter with its nose <paramref name="offDeg"/> to the side of a level jet ahead of it, trigger held for three seconds.</summary>
        private static (Aircraft Me, Aircraft Them) Shoot(float range, float offDeg, bool theyFaceUs = false)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 0f, new FixedPilot { Input = new ControlInput { FireGun = true } });
            var them = T.Jet(w, 1, me.Position + new Vector3(0, 0, range), theyFaceUs ? -SimMath.Forward : SimMath.Forward, 0f);
            me.Frozen = them.Frozen = true;
            me.Rotation = SimMath.LookRotation(SimMath.Yaw(SimMath.Forward, offDeg * SimMath.Deg2Rad), SimMath.Up); // spawned standing still, they sit nose-high
            them.Rotation = SimMath.LookRotation(theyFaceUs ? -SimMath.Forward : SimMath.Forward, SimMath.Up);
            T.Run(w, 3f);
            return (me, them);
        }

        [Test]
        public void AutoAimLocksOnFromCloseBehindAndBendsTheRoundsOntoThem()
        {
            Assert.That(Shoot(Near, 2.5f).Them.Health, Is.EqualTo(AircraftDefs.RateJet.Health), "today's gun, 2.5 degrees off: every round misses");
            _g.Version = 3;
            var (me, them) = Shoot(Near, 2.5f);
            Assert.That(me.RoundsFired, Is.GreaterThan(0));
            Assert.That(them.Alive, Is.False, "auto aim, just as far off");
        }

        [TestCase(HalfMile, 2.5f, false, TestName = "NoGunLockFromHalfAMile")]
        [TestCase(Near, 2.5f, true, TestName = "NoGunLockHeadOn")]
        [TestCase(Near, 20f, false, TestName = "NoGunLockWithTheNoseFarOff")]
        public void NoGunLockOutOfPosition(float range, float offDeg, bool theyFaceUs)
        {
            _g.Version = 3;
            var (me, them) = Shoot(range, offDeg, theyFaceUs);
            Assert.That(me.GunLock, Is.Zero);
            Assert.That(them.Health, Is.EqualTo(them.Def.Health));
        }
    }
}
