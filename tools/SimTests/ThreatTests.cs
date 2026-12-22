using System;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The missile game as threat (owner, 2026-12-16): how it builds, what a shot carries, and how it is shaken off.</summary>
    public class ThreatTests
    {
        private static ThreatDef Th => WeaponDefs.Threat;

        /// <summary>A shooter at the origin heading +Z, and a target 2 km ahead with its nose <paramref name="offTailDeg"/> off ours.</summary>
        private static (World w, Aircraft me, Aircraft them) Pair(float offTailDeg)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, new FixedPilot());
            var heading = SimMath.Yaw(SimMath.Forward, offTailDeg * SimMath.Deg2Rad);
            var them = T.Jet(w, 1, new Vector3(0, 5000, 2000), heading, 230f, new FixedPilot());
            return (w, me, them);
        }

        [TestCase(0f, 20f, TestName = "BuildsFullRateFromDeadAstern")]
        [TestCase(30f, 13.33f, TestName = "BuildsTwoThirdsThirtyDegreesOffTheTail")]
        [TestCase(45f, 10f, TestName = "BuildsHalfHalfwayToTheBeam")]
        [TestCase(90f, 0f, TestName = "BuildsNothingOnTheBeam")]
        [TestCase(150f, 0f, TestName = "BuildsNothingAheadOfTheBeam")]
        [TestCase(180f, 0f, TestName = "BuildsNothingHeadOn")]
        public void BuildRateFollowsTheAspect(float offTail, float rate)
        {
            var (_, me, them) = Pair(offTail);
            Assert.That(World.BuildRate(me, them), Is.EqualTo(rate).Within(0.6f)); // the jets fly a few degrees nose up
        }

        [Test]
        public void TheTimeMarkerRunsDownWithTheThreatAndSaysWhoWins()
        {
            // First shown at 1 s old with 60 threat, 8 s out; a steady drain of 7.5 a second just makes it.
            const float shown = 1f, start = 60f, flight = 8f;
            float last = float.MaxValue;
            for (float t = 0f; t <= flight; t += 0.5f)
            {
                float mark = new Missile { Age = shown + t }.ThreatPace(flight - t, shown, start);
                Assert.That(mark, Is.LessThan(last), "right to left");
                Assert.That(mark, Is.EqualTo(start - 7.5f * t).Within(0.01f), "level with a threat gone exactly at impact");
                last = mark;
            }
            Assert.That(last, Is.EqualTo(0f).Within(0.01f), "impact is the left end");
        }

        [Test]
        public void NothingBuildsOutsideTheCone()
        {
            var (_, me, them) = Pair(0f);
            me.Rotation = SimMath.LookRotation(SimMath.Yaw(SimMath.Forward, (Th.Cone + 2f) * SimMath.Deg2Rad), SimMath.Up);
            Assert.That(World.BuildRate(me, them), Is.Zero);
        }

        [Test]
        public void TheBurnerBuildsThreatForAsLongAsItIsHeldAndItCoolsOnceOff()
        {
            var w = new World(1);
            T.Park(w, 0);
            var pilot = new FixedPilot { Input = new ControlInput { Throttle = 1f } };
            var a = T.Jet(w, 1, new Vector3(0, 5000, 0), SimMath.Forward, 250f, pilot);
            T.Run(w, 2f);
            Assert.That(a.BaseThreat, Is.InRange(1f, Th.BurnerBuild * 2f), "a short burst is cheap");
            float last = a.BaseThreat;
            for (float t = 4f; t <= 24f; t += 2f)
            {
                T.Run(w, 2f);
                Assert.That(a.BaseThreat, Is.EqualTo(last + Th.BurnerBuild * 2f).Within(0.5f), $"still building after {t} s");
                last = a.BaseThreat;
            }
            Assert.That(last, Is.GreaterThan(Th.ShotLine * 2f), "a long burn is far past a good shot by itself");
            T.Run(w, Th.MaxBase / Th.BurnerBuild);
            Assert.That(a.BaseThreat, Is.EqualTo(Th.MaxBase).Within(0.01f), "as much as a missile can carry");
            pilot.Input.Throttle = 0.5f;
            T.Run(w, Th.MaxBase / Th.BurnerCool / 2f);
            Assert.That(a.BaseThreat, Is.EqualTo(Th.MaxBase / 2f).Within(Th.BurnerCool), "cooling");
            T.Run(w, Th.MaxBase / Th.BurnerCool / 2f + 2f);
            Assert.That(a.BaseThreat, Is.Zero);
        }

        [Test]
        public void ThreatIsPerPairAndAShotTakesItWithIt()
        {
            var w = new World(1);
            var p1 = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, p1);
            var wing = T.Jet(w, 0, new Vector3(0, 5000, 1000), SimMath.Forward, 230f, new FixedPilot());
            var them = T.Jet(w, 1, new Vector3(0, 5000, 2500), SimMath.Forward, 230f, new FixedPilot());
            me.Frozen = wing.Frozen = them.Frozen = true;
            T.Run(w, 2f);
            Assert.That(me.LockTargetId, Is.EqualTo(them.Id));
            Assert.That(me.LockThreat, Is.EqualTo(40f).Within(1f), "2 s from dead astern");
            Assert.That(wing.LockThreat, Is.EqualTo(40f).Within(1f), "the wingman builds his own");
            p1.FireMissile = true;
            w.Tick(SimConfig.Dt);
            var m = w.Missiles.Single();
            Assert.That(m.Threat, Is.EqualTo(40f).Within(1f), "the shot carries the threat");
            Assert.That(me.LockThreat, Is.LessThan(1f), "and this pair starts again");
            Assert.That(wing.LockThreat, Is.GreaterThan(39f), "the wingman's is untouched");
        }

        [Test]
        public void AShotOnTheGrowlIsAllowedButBotsWaitForTheLine()
        {
            var (w, me, them) = Pair(0f);
            me.Frozen = them.Frozen = true;
            T.Run(w, 0.5f);
            Assert.That(me.LockProgress, Is.LessThan(1f), "growl, not tone");
            Assert.That(w.ShotBlocker(me), Is.Null);
        }

        /// <summary>A target 2 km out flying +Z with a missile closing from behind, so a flare pair's chunk can be measured.</summary>
        private static (World w, Aircraft them, FixedPilot pilot, Missile m) Incoming(float missileBehind, float threat = 100f)
        {
            var w = new World(1);
            T.Park(w, 0);
            var pilot = new FixedPilot { Input = new ControlInput { Throttle = 0.4f } };
            var them = T.Jet(w, 1, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot);
            var pos = them.Position - SimMath.Forward * missileBehind;
            var m = new Missile
            {
                Id = 900, Def = WeaponDefs.Missile, ShooterId = 0, Team = 0, TargetId = them.Id, TrackId = them.Id,
                Position = pos, PrevPosition = pos, Velocity = SimMath.Forward * 700f, Mass = 80f, Age = 2f, Threat = threat,
                LastSeen = SimMath.Forward,
            };
            w.Missiles.Add(m);
            return (w, them, pilot, m);
        }

        /// <summary>The slow-down button is for slowing down: braking in a straight line is no way to shake a missile.</summary>
        [Test]
        public void TheSpeedBrakeShakesNothingOff()
        {
            float Left(float throttle)
            {
                var (w, _, pilot, m) = Incoming(1800f);
                pilot.Input.Throttle = throttle;
                T.Run(w, 2f);
                return m.Threat;
            }
            Assert.That(Left(PilotInput.SlowDown), Is.EqualTo(Left(-1f)).Within(1.5f));
        }

        private static float OnePair(float missileBehind)
        {
            var (w, _, pilot, m) = Incoming(missileBehind);
            w.Tick(SimConfig.Dt);
            float before = m.Threat;
            pilot.Input.Flares = true;
            w.Tick(SimConfig.Dt);
            return before - m.Threat;
        }

        [Test]
        public void AFlareTakesMoreTheCloserTheMissile()
        {
            float far = OnePair(3500f), near = OnePair(400f);
            Assert.That(far, Is.EqualTo(Th.FlareChunk).Within(0.3f), "x1 at 7 s out");
            Assert.That(near, Is.EqualTo(Th.FlareChunk * Th.FlareClose).Within(0.3f), "x3 under a second out");
        }

        [Test]
        public void AHeldBurstSnowballs()
        {
            var (w, _, pilot, m) = Incoming(3500f);
            w.Tick(SimConfig.Dt);
            float start = m.Threat;
            pilot.Input.Flares = true;
            var chunks = new System.Collections.Generic.List<float>();
            for (int i = 0; i < 6; i++)
            {
                float before = m.Threat;
                T.Run(w, WeaponDefs.Flare.Interval);
                chunks.Add(before - m.Threat);
            }
            Assert.That(chunks.Last(), Is.GreaterThan(chunks.First() * 2.5f), "later pairs in the burst take more");
            Assert.That(chunks.Max(), Is.LessThanOrEqualTo(Th.FlareChunk * Th.StackCap * Th.FlareClose + 0.5f), "capped");
            Assert.That(start - m.Threat, Is.GreaterThan(10f));
        }

        [Test]
        public void AHardTurnTakesMoreThanFlyingStraight()
        {
            float Left(float pitch, bool over = false, float speed = 230f)
            {
                var (w, them, pilot, m) = Incoming(6000f);
                them.Body.Velocity = SimMath.SafeNormalize(them.Body.Velocity, SimMath.Forward) * speed;
                pilot.Input.Pitch = pitch;
                pilot.Input.OverPull = over;
                T.Run(w, 2f);
                return m.Threat;
            }
            float straight = Left(0f), hard = Left(1f);
            Assert.That(straight, Is.GreaterThan(98f), "straight and level keeps it");
            Assert.That(hard, Is.LessThan(straight - 10f), "a max pull grinds it down");
            float limiter = Left(1f, speed: 300f), over = Left(1f, true, 300f);
            Assert.That(100f - over, Is.GreaterThan((100f - limiter) * 1.5f), "past the g limit, with the energy it bleeds, far faster");
        }

        [Test]
        public void TheBurnerFeedsAMissileInFlight()
        {
            var (w, them, pilot, m) = Incoming(6000f, 50f);
            them.BaseThreat = Th.MaxBase;
            pilot.Input.Throttle = 1f;
            T.Run(w, 1f);
            Assert.That(m.Threat, Is.GreaterThan(50f + Th.BurnerFeed * 0.8f));
        }

        [Test]
        public void ThreatAtZeroBreaksTheLockAndItMisses()
        {
            var (w, them, pilot, m) = Incoming(1500f, 3f);
            pilot.Input.Pitch = 1f;
            var events = T.Record(w, 6f);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileDefeated && e.Text == "shaken off"), Is.True);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileHit), Is.False);
            Assert.That(them.Alive, Is.True);
        }

        [Test]
        public void ThreatLeftAtImpactKills()
        {
            var (w, them, _, m) = Incoming(1500f, 100f);
            var events = T.Record(w, 6f);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileHit && e.TargetId == them.Id), Is.True);
            Assert.That(them.Alive, Is.False);
        }
    }
}
