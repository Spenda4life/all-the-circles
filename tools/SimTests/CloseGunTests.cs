using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The guns to try (GunDef.Version, owner's ask, 2026-12-30): easy up close, nothing from half a mile.</summary>
    public class CloseGunTests
    {
        private readonly GunDef _g = WeaponDefs.Gun;
        private const float Near = 200f, HalfMile = 926f;

        [TearDown]
        public void Reset() => _g.Version = 0;

        [Test]
        public void ABiggerTargetOnlyUpClose()
        {
            _g.Version = 5;
            Assert.That(_g.HitScaleAt(_g.CloseRange), Is.EqualTo(_g.HitScale * _g.CloseHitScale).Within(0.01f));
            Assert.That(_g.HitScaleAt(HalfMile), Is.EqualTo(_g.HitScale));
        }

        [Test]
        public void TheWideningSpreadMissesMoreAndMoreInsteadOfHittingSofter()
        {
            _g.Version = 1;
            Assert.That(_g.SpreadAt(_g.CloseRange), Is.EqualTo(_g.CloseSpread).Within(1e-6f));
            Assert.That(_g.SpreadAt(_g.FarRange), Is.EqualTo(_g.CloseSpread * _g.SpreadGrowth).Within(1e-6f));
            Assert.That(_g.DamageAt(_g.FarRange - 1f), Is.EqualTo(_g.Damage));
            Assert.That(_g.DamageAt(_g.FarRange + 1f), Is.Zero);
        }

        /// <summary>A shooter with its nose <paramref name="offDeg"/> to the side of a level jet ahead of it, trigger held for four seconds.</summary>
        private static (Aircraft Me, Aircraft Them) Shoot(float range, float offDeg, bool theyFaceUs = false)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 0f, new FixedPilot { Input = new ControlInput { FireGun = true } });
            var them = T.Jet(w, 1, me.Position + new Vector3(0, 0, range), theyFaceUs ? -SimMath.Forward : SimMath.Forward, 0f);
            me.Frozen = them.Frozen = true;
            me.Rotation = SimMath.LookRotation(SimMath.Yaw(SimMath.Forward, offDeg * SimMath.Deg2Rad), SimMath.Up); // spawned standing still, they sit nose-high
            them.Rotation = SimMath.LookRotation(theyFaceUs ? -SimMath.Forward : SimMath.Forward, SimMath.Up);
            T.Run(w, 4f);
            return (me, them);
        }

        [Test]
        public void AutoAimLocksOnFromCloseBehindAndBendsTheRoundsOntoThem([Values(2, 3, 4)] int version)
        {
            Assert.That(Shoot(Near, 2f).Them.Health, Is.EqualTo(AircraftDefs.RateJet.Health), "the plain gun, 2 degrees off: every round misses");
            _g.Version = version;
            var (me, them) = Shoot(Near, 2f);
            Assert.That(me.RoundsFired, Is.GreaterThan(0));
            Assert.That(them.Alive, Is.False, "auto aim, just as far off");
        }

        [TestCase(HalfMile, 2.5f, false, TestName = "NoGunLockFromHalfAMile")]
        [TestCase(Near, 2.5f, true, TestName = "NoGunLockHeadOn")]
        [TestCase(Near, 20f, false, TestName = "NoGunLockWithTheNoseFarOff")]
        public void NoGunLockOutOfPosition(float range, float offDeg, bool theyFaceUs)
        {
            _g.Version = 4;
            var (me, them) = Shoot(range, offDeg, theyFaceUs);
            Assert.That(me.GunLock, Is.Zero);
            Assert.That(them.Health, Is.EqualTo(them.Def.Health));
        }
    }
}
