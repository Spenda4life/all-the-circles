using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The gun's auto aim (GunDef.AimHelp, owner's pick, 2026-12-30): locks on from close behind, not from afar or out of position.</summary>
    public class AutoAimTests
    {
        private readonly GunDef _g = WeaponDefs.Gun;
        private readonly float _help = WeaponDefs.Gun.AimHelp, _spread = WeaponDefs.Gun.SpreadRadians, _tight = WeaponDefs.Gun.TightSpread;
        private const float Near = 200f, HalfMile = 926f;

        [TearDown]
        public void Reset() => (_g.AimHelp, _g.SpreadRadians, _g.TightSpread) = (_help, _spread, _tight);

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
            _g.SpreadRadians = _g.TightSpread = 0f; // no lucky hits from the cone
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
            _g.SpreadRadians = _g.TightSpread = 0f;
            var (me, them) = Shoot(range, offDeg, theyFaceUs);
            Assert.That(me.GunLock, Is.Zero);
            Assert.That(them.Health, Is.EqualTo(them.Def.Health));
        }

        [Test]
        public void LockingOnDrawsTheConeIn()
        {
            Assert.That(_g.SpreadAt(0f), Is.EqualTo(_g.SpreadRadians));
            Assert.That(_g.SpreadAt(0.5f), Is.EqualTo(_g.SpreadRadians), "half locked: no help yet");
            Assert.That(_g.Help(0.75f), Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(_g.SpreadAt(1f), Is.EqualTo(_g.TightSpread).Within(1e-6f));
            Assert.That(_g.TightSpread, Is.LessThanOrEqualTo(_g.SpreadRadians));
        }

        /// <summary>Before the lock a round through the wingtip is a miss and one through the middle a hit; locked on, both hit.</summary>
        [TestCase(0f, 4f, 0), TestCase(0f, 0f, 1), TestCase(1f, 4f, 1)]
        public void OnlyTheMiddleOfTheJetCountsBeforeTheLock(float gunLock, float offMetres, int hits)
        {
            var w = new World(1);
            T.Park(w, 0);
            T.Jet(w, 1, new Vector3(offMetres, 5000, Near), SimMath.Forward, 0f).Frozen = true;
            w.Aircraft[1].Rotation = SimMath.LookRotation(SimMath.Forward, SimMath.Up);
            var from = new Vector3(0, 5000, 0);
            w.Bullets.Add(new Bullet { Position = from, PrevPosition = from, Fired = from, Velocity = SimMath.Forward * 1250f, OwnerId = 0, Team = 0, Shrink = 1f - _g.HitShare(gunLock) });
            Assert.That(T.Record(w, 0.5f).FindAll(e => e.Type == SimEventType.GunHit).Count, Is.EqualTo(hits));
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
