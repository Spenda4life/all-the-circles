using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The gun's auto aim (GunDef.AimHelp, owner's pick, 2026-12-30): locks on from close behind, not from afar or out of position.</summary>
    public class AutoAimTests
    {
        private readonly GunDef _g = WeaponDefs.Gun;
        private readonly float _help = WeaponDefs.Gun.AimHelp;
        private const float Near = 200f, HalfMile = 926f;

        [TearDown]
        public void Reset() => _g.AimHelp = _help;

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
        public void AutoAimLocksOnFromCloseBehindAndBendsTheRoundsOntoThem()
        {
            _g.AimHelp = 0f;
            Assert.That(Shoot(Near, 2f).Them.Health, Is.EqualTo(AircraftDefs.RateJet.Health), "the plain gun, 2 degrees off: every round misses");
            _g.AimHelp = _help;
            var (me, them) = Shoot(Near, 2f);
            Assert.That(me.RoundsFired, Is.GreaterThan(0));
            Assert.That(them.Alive, Is.False, "auto aim, just as far off");
        }

        [TestCase(HalfMile, 2.5f, false, TestName = "NoGunLockFromHalfAMile")]
        [TestCase(Near, 2.5f, true, TestName = "NoGunLockHeadOn")]
        [TestCase(Near, 20f, false, TestName = "NoGunLockWithTheNoseFarOff")]
        public void NoGunLockOutOfPosition(float range, float offDeg, bool theyFaceUs)
        {
            var (me, them) = Shoot(range, offDeg, theyFaceUs);
            Assert.That(me.GunLock, Is.Zero);
            Assert.That(them.Health, Is.EqualTo(them.Def.Health));
        }

        [Test]
        public void SwingingTheNoseToAnotherJetFreesTheGunAtOnce()
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 0f, new FixedPilot());
            var first = T.Jet(w, 1, me.Position + new Vector3(0, 0, Near), SimMath.Forward, 0f);
            var to = SimMath.Yaw(SimMath.Forward, 30f * SimMath.Deg2Rad);
            var second = T.Jet(w, 1, me.Position + to * Near, to, 0f);
            foreach (var a in new[] { me, first, second }) a.Frozen = true;
            me.Rotation = first.Rotation = SimMath.LookRotation(SimMath.Forward, SimMath.Up);
            second.Rotation = SimMath.LookRotation(to, SimMath.Up);
            T.Run(w, 3f);
            Assert.That(me.GunLockId, Is.EqualTo(first.Id));
            me.Rotation = SimMath.LookRotation(to, SimMath.Up);
            T.Run(w, 0.1f);
            Assert.That(me.GunLockId, Is.EqualTo(second.Id));
            Assert.That(me.GunLock, Is.LessThan(0.2f));
        }
    }
}
