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

        [TestCase(0f, 1f, TestName = "BuildsFastestFromDeadAstern")]
        [TestCase(45f, 0.45f, TestName = "BuildsNearlyHalfHalfwayToTheBeam")]
        [TestCase(90f, 0.17f, TestName = "BuildsSlowlyOnTheBeam")]
        [TestCase(180f, 0.05f, TestName = "BuildsALittleHeadOn")]
        public void BuildRateFollowsTheAspect(float offTail, float share)
        {
            var (_, me, them) = Pair(offTail);
            float astern = Th.BuildAstern * SimMath.Lerp(1f, Th.BuildFar, 2000f / Th.Range);
            Assert.That(World.BuildRate(me, them), Is.EqualTo(astern * share).Within(1.8f)); // the jets fly a few degrees nose up
            them.BaseThreat = 100f;
            Assert.That(World.BaseSeen(me, them), Is.EqualTo(100f * share).Within(7f), "the burner counts by the same share");
        }

        [Test]
        public void BuildRateFallsWithDistanceButWorksAtTwoToThreeMiles()
        {
            float At(float metres)
            {
                var (_, me, them) = Pair(0f);
                them.Body.Position = new Vector3(0, 5000, metres);
                return World.BuildRate(me, them);
            }
            float last = float.MaxValue;
            foreach (float d in new[] { 300f, 1000f, 3000f, 5000f, 9000f })
            {
                Assert.That(At(d), Is.LessThan(last).And.GreaterThan(0f), $"{d} m");
                last = At(d);
            }
            Assert.That(Th.ShotLine / At(4600f), Is.LessThan(2f), "a good shot in under 2 s from behind at 2.5 NM");
            Assert.That(At(Th.Range + 100f), Is.Zero);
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
            T.Run(w, 1.5f);
            float mine = 1.5f * World.BuildRate(me, them), his = 1.5f * World.BuildRate(wing, them);
            Assert.That(me.LockTargetId, Is.EqualTo(them.Id));
            Assert.That(me.LockThreat, Is.EqualTo(mine).Within(1f), "1.5 s from dead astern");
            Assert.That(wing.LockThreat, Is.EqualTo(his).Within(1f), "the wingman builds his own");
            p1.FireMissile = true;
            w.Tick(SimConfig.Dt);
            var m = w.Missiles.Single();
            Assert.That(m.Threat, Is.EqualTo(mine).Within(1f), "the shot carries the threat");
            Assert.That(me.LockThreat, Is.LessThan(1f), "and this pair starts again");
            Assert.That(wing.LockThreat, Is.GreaterThan(his - 1f), "the wingman's is untouched");
        }

        /// <summary>Two enemies in the cone: only the designated one is locked, and with none designated nobody is.</summary>
        [Test]
        public void MissilesLockTheDesignatedEnemyOnly()
        {
            var w = new World(1);
            var pilot = new PlayerPilot();
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot);
            var astern = T.Jet(w, 1, new Vector3(-150, 5000, 2500), SimMath.Forward, 230f, new FixedPilot());
            var headOn = T.Jet(w, 1, new Vector3(150, 5000, 2500), -SimMath.Forward, 230f, new FixedPilot());
            foreach (var a in w.Aircraft) a.Frozen = true;
            T.Run(w, 1f);
            Assert.That(me.LockTargetId, Is.EqualTo(-1), "nothing designated, nothing locked");
            Assert.That(me.Built, Is.Empty);
            Assert.That(w.ShotBlocker(me), Is.EqualTo("NO LOCK"));

            pilot.DesignatedId = headOn.Id;
            T.Run(w, 2f);
            Assert.That(me.LockTargetId, Is.EqualTo(headOn.Id), "the pick, from ahead too");
            Assert.That(me.Built.Keys, Is.EqualTo(new[] { headOn.Id }), "nothing on the other, though it shows its tail");

            pilot.DesignatedId = astern.Id;
            T.Run(w, 1f);
            Assert.That(me.LockTargetId, Is.EqualTo(astern.Id));
            Assert.That(me.Built.ContainsKey(headOn.Id), Is.False, "the old pick's drained");
            pilot.FireMissilePressed = true;
            T.Run(w, SimConfig.Dt);
            Assert.That(w.Missiles.Single().TargetId, Is.EqualTo(astern.Id), "and the missile goes to the pick");

            astern.Alive = false;
            T.Run(w, 1f);
            Assert.That(me.LockTargetId, Is.EqualTo(-1), "the pick is down: nothing until another is designated");
        }

        [Test]
        public void ABotDesignatesTheEnemyItFights()
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, new BotBrain(1));
            var them = T.Jet(w, 1, new Vector3(0, 5000, 2500), SimMath.Forward, 230f, new FixedPilot());
            T.Run(w, 0.5f);
            Assert.That(me.Input.Designated, Is.EqualTo(them.Id + 1));
            Assert.That(me.LockTargetId, Is.EqualTo(them.Id));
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

        /// <summary>Flares take the last of a missile's threat: it goes for one of that pair and bursts there, and the jet is unhurt.</summary>
        [TestCase(300f)]
        [TestCase(800f)]
        public void AMissileBeatenByAFlareTurnsForItAndBurstsThere(float range)
        {
            var (w, them, pilot, m) = Incoming(range, 0.5f);
            pilot.Input.Flares = true;
            w.Tick(SimConfig.Dt);
            pilot.Input.Flares = false;
            Assert.That(w.Events.Any(e => e.Type == SimEventType.MissileDefeated && e.Text == "flared off"), Is.True);
            Assert.That(m.Track, Is.EqualTo(TrackKind.Flare));
            var flare = w.GetFlare(m.TrackId);
            Assert.That(flare.OwnerId, Is.EqualTo(them.Id));
            w.Events.Clear();
            var events = T.Record(w, 3f);
            var burst = events.Single(e => e.Type == SimEventType.MissileBurst);
            Assert.That(Vector3.Distance(burst.Position, m.Position), Is.LessThan(1f));
            Assert.That(m.Alive, Is.False);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileHit), Is.False);
            Assert.That(them.Health, Is.EqualTo(100f));
        }

        [Test]
        public void ABeatenMissileCannotHurtTheJetThatBeatItButCanHurtItsWingman()
        {
            var (w, them, _, m) = Incoming(300f, 0f);
            m.Track = TrackKind.None;
            var wingman = T.Jet(w, them.Team, them.Position + SimMath.Forward * 300f, SimMath.Forward, 240f);
            var events = T.Record(w, 3f);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileHit && e.TargetId == them.Id), Is.False);
            Assert.That(them.Health, Is.EqualTo(100f));
            Assert.That(events.Any(e => e.Type == SimEventType.MissileHit && e.TargetId == wingman.Id), Is.True);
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
