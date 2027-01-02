using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The missile game (owner, 2026-12-16 and 2026-12-24): how it builds, what a shot carries, and how it is shaken off.</summary>
    public class LockTests
    {
        private static LockDef K => WeaponDefs.Lock;

        /// <summary>A shooter at the origin heading +Z, and a target 2 km ahead with its nose <paramref name="offTailDeg"/> off ours.</summary>
        private static (World w, Aircraft me, Aircraft them) Pair(float offTailDeg)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, new FixedPilot());
            var heading = SimMath.Yaw(SimMath.Forward, offTailDeg * SimMath.Deg2Rad);
            var them = T.Jet(w, 1, new Vector3(0, 5000, 2000), heading, 230f, new FixedPilot());
            me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up); // right on it
            return (w, me, them);
        }

        [TestCase(0f, 1f, TestName = "BuildsFastestNoseToTail")]
        [TestCase(45f, 0.667f, TestName = "BuildsTwoThirdsAt45")]
        [TestCase(90f, 0.333f, TestName = "BuildsAThirdCrossing")]
        [TestCase(120f, 0.111f, TestName = "BuildsSlowlyAt120")]
        [TestCase(135f, 0f, TestName = "NothingFrom135")]
        [TestCase(180f, 0f, TestName = "NothingNoseToNose")]
        public void TheRateFollowsTheAspectAngleAndTheHeatMultipliesIt(float aspect, float share)
        {
            var (_, me, them) = Pair(0f);
            them.Body.Position = new Vector3(0, 5000, 1500); // inside 1 NM: the full rate
            foreach (float offNose in new[] { 0f, 30f }) // the angle is from nose to nose, so where in the cone it sits changes nothing
            {
                me.Rotation = SimMath.LookRotation(SimMath.Yaw(SimMath.Forward, offNose * SimMath.Deg2Rad), SimMath.Up);
                them.Rotation = SimMath.LookRotation(SimMath.Yaw(SimMath.Forward, (offNose + aspect) * SimMath.Deg2Rad), SimMath.Up);
                them.Heat = 1f;
                float cold = World.LockRate(me, them);
                Assert.That(cold, Is.EqualTo(K.Build * share).Within(0.1f));
                them.Heat = 3f;
                Assert.That(World.LockRate(me, them), Is.EqualTo(3f * cold).Within(0.01f));
            }
        }

        /// <summary>Owner, 2027-01-02: no lock from the front. What was built stays while it faces us, and drains once it is out of the cone.</summary>
        [Test]
        public void TurningToFaceUsStopsTheLockButKeepsIt()
        {
            var w = new World(1);
            T.Park(w, 0);
            var them = w.Spawn(AircraftType.RateJet, 1, new Vector3(0, 5000, 1500f), SimMath.Forward, 200f, new FixedPilot());
            var me = w.Spawn(AircraftType.RateJet, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200f, new FixedPilot { Input = new ControlInput { Designated = them.Id + 1 } });
            me.Frozen = them.Frozen = true;
            T.Run(w, 1.5f);
            float built = me.Lock;
            Assert.That(built, Is.GreaterThan(K.Tone));
            them.Rotation = SimMath.LookRotation(-SimMath.Forward, SimMath.Up);
            T.Run(w, 1f);
            Assert.That(me.Lock, Is.EqualTo(built).Within(1f));
            me.Rotation = SimMath.LookRotation(SimMath.Yaw(SimMath.Forward, (K.Cone + 5f) * SimMath.Deg2Rad), SimMath.Up);
            T.Run(w, 1f);
            Assert.That(me.Lock, Is.EqualTo(built - K.Drain).Within(1.5f));
        }

        /// <summary>Owner, 2027-01-02: a side profile should lock faster. It took 5.2 s before.</summary>
        [Test]
        public void TheToneComesInUnderThreeSecondsFromTheSide()
        {
            var w = new World(1);
            T.Park(w, 0);
            var them = w.Spawn(AircraftType.RateJet, 1, new Vector3(0, 5000, 1500f), SimMath.Right, 200f, new FixedPilot());
            var me = w.Spawn(AircraftType.RateJet, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200f, new FixedPilot { Input = new ControlInput { Designated = them.Id + 1 } });
            me.Frozen = them.Frozen = true;
            T.Run(w, 2.5f);
            Assert.That(me.LockProgress, Is.LessThan(1f));
            T.Run(w, 0.3f);
            Assert.That(me.LockProgress, Is.EqualTo(1f));
        }

        [Test]
        public void CloserBuildsFaster()
        {
            float At(float metres)
            {
                var (_, me, them) = Pair(0f);
                them.Body.Position = new Vector3(0, 5000, metres);
                return World.LockRate(me, them);
            }
            const float nm = 1852f;
            Assert.That(At(0.9f * nm), Is.EqualTo(At(300f)).Within(0.01f), "all of it inside 1 NM");
            Assert.That(At(2.5f * nm), Is.EqualTo(0.7f * At(300f)).Within(0.05f), "halfway down");
            Assert.That(At(4f * nm), Is.EqualTo(K.BuildFar * At(300f)).Within(0.05f));
            Assert.That(At(K.Range - 100f), Is.EqualTo(At(4f * nm)).Within(0.01f), "no slower beyond");
            Assert.That(At(K.Range + 100f), Is.Zero);
            Assert.That(K.Range, Is.EqualTo(SimConfig.RadarRange), "you can lock what your own radar sees (owner, 2026-12-29)");
        }

        /// <summary>Owner, 2026-12-30: a 5 mile shot is a poor one, so it should only growl, from dead astern too.</summary>
        [TestCase(2f, 150f)]
        [TestCase(3.5f, 90f)]
        [TestCase(5f, 30f)]
        public void FarAwayTheLockStopsAtTheGrowl(float nm, float most)
        {
            var w = new World(1);
            T.Park(w, 0);
            var them = w.Spawn(AircraftType.RateJet, 1, new Vector3(0, 5000, nm * 1852f), SimMath.Forward, 200f, new FixedPilot());
            var me = w.Spawn(AircraftType.RateJet, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200f, new FixedPilot { Input = new ControlInput { Designated = them.Id + 1 } });
            me.Frozen = them.Frozen = true;
            T.Run(w, 14f);
            Assert.That(me.Lock, Is.EqualTo(most).Within(1f));
            Assert.That(me.LockProgress >= 1f, Is.EqualTo(nm < 4f), "the tone means a good shot");
            them.Position = them.PrevPosition = new Vector3(0, 5000, 5f * 1852f); // it opens the distance: the lock sinks back
            T.Run(w, 9f);
            Assert.That(me.Lock, Is.EqualTo(K.TopLock).Within(1f));
        }

        [Test]
        public void AnywhereInTheConeIsAsGoodAsOnTheNose()
        {
            float Off(float deg)
            {
                var (_, me, them) = Pair(0f);
                me.Rotation = SimMath.LookRotation(SimMath.Yaw(SimMath.Forward, deg * SimMath.Deg2Rad), SimMath.Up);
                them.Rotation = me.Rotation; // the same aspect angle throughout
                return World.LockRate(me, them);
            }
            Assert.That(K.Cone, Is.EqualTo(35f));
            Assert.That(Off(K.Cone / 2f), Is.EqualTo(Off(0f)).Within(0.01f));
            Assert.That(Off(K.Cone - 0.5f), Is.EqualTo(Off(0f)).Within(0.01f), "off to the side costs nothing by itself");
            Assert.That(Off(K.Cone + 0.5f), Is.Zero);
        }

        [Test]
        public void TheTimeMarkerRunsDownWithTheLockAndSaysWhoWins()
        {
            // First shown at 1 s old with 60 lock, 8 s out; a steady drain of 7.5 a second just makes it.
            const float shown = 1f, start = 60f, flight = 8f;
            float last = float.MaxValue;
            for (float t = 0f; t <= flight; t += 0.5f)
            {
                float mark = new Missile { Age = shown + t }.LockPace(flight - t, shown, start);
                Assert.That(mark, Is.LessThan(last), "right to left");
                Assert.That(mark, Is.EqualTo(start - 7.5f * t).Within(0.01f), "level with a lock gone exactly at impact");
                last = mark;
            }
            Assert.That(last, Is.EqualTo(0f).Within(0.01f), "impact is the left end");
        }

        [Test]
        public void HeatClimbsOnTheBurnerAndFallsBackOnceOff()
        {
            var w = new World(1);
            T.Park(w, 0);
            var pilot = new FixedPilot { Input = new ControlInput { Throttle = 1f } };
            var a = T.Jet(w, 1, new Vector3(0, 5000, 0), SimMath.Forward, 250f, pilot);
            Assert.That(a.Heat, Is.EqualTo(1f), "cold: locks on it build at their plain rate");
            T.Run(w, 5f);
            Assert.That(a.Heat, Is.EqualTo(1f + 5f * K.HeatBuild).Within(0.1f));
            T.Run(w, (K.MaxHeat - 1f) / K.HeatBuild);
            Assert.That(a.Heat, Is.EqualTo(K.MaxHeat));
            pilot.Input.Throttle = 0.5f;
            T.Run(w, 5f);
            Assert.That(a.Heat, Is.EqualTo(K.MaxHeat - 5f * K.HeatCool).Within(0.1f));
            T.Run(w, (K.MaxHeat - 1f) / K.HeatCool);
            Assert.That(a.Heat, Is.EqualTo(1f));
        }

        [Test]
        public void LockIsPerPairAndFiringKeepsIt()
        {
            var w = new World(1);
            var p1 = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, p1);
            var wing = T.Jet(w, 0, new Vector3(0, 5000, 1000), SimMath.Forward, 230f, new FixedPilot());
            var them = T.Jet(w, 1, new Vector3(0, 5000, 2500), SimMath.Forward, 230f, new FixedPilot());
            me.Frozen = wing.Frozen = them.Frozen = true;
            T.Run(w, 1.5f);
            float mine = 1.5f * World.LockRate(me, them), his = 1.5f * World.LockRate(wing, them);
            Assert.That(me.LockTargetId, Is.EqualTo(them.Id));
            Assert.That(me.Lock, Is.EqualTo(mine).Within(1f), "1.5 s from dead astern");
            Assert.That(wing.Lock, Is.EqualTo(his).Within(1f), "the wingman builds his own");
            p1.FireMissile = true;
            w.Tick(SimConfig.Dt);
            Assert.That(w.Missiles.Single().Lock, Is.EqualTo(mine).Within(1f), "the shot carries the lock");
            Assert.That(me.Lock, Is.EqualTo(mine).Within(1f), "and the shooter keeps it for the next");
        }

        /// <summary>Two enemies in the cone: only the designated one is locked, and with none designated nobody is.</summary>
        [Test]
        public void MissilesLockTheDesignatedEnemyOnly()
        {
            var w = new World(1);
            var pilot = new PlayerPilot();
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot);
            var astern = T.Jet(w, 1, new Vector3(-150, 5000, 2500), SimMath.Forward, 230f, new FixedPilot());
            var beam = T.Jet(w, 1, new Vector3(150, 5000, 2500), SimMath.Right, 230f, new FixedPilot());
            foreach (var a in w.Aircraft) a.Frozen = true;
            T.Run(w, 1f);
            Assert.That(me.LockTargetId, Is.EqualTo(-1), "nothing designated, nothing locked");
            Assert.That(me.Built, Is.Empty);
            Assert.That(w.ShotBlocker(me), Is.EqualTo("NO LOCK"));

            pilot.DesignatedId = beam.Id;
            T.Run(w, 0.5f);
            Assert.That(me.LockTargetId, Is.EqualTo(beam.Id), "the pick, from its side too");
            Assert.That(me.Built.Keys, Is.EqualTo(new[] { beam.Id }), "nothing on the other, though it shows its tail");

            pilot.DesignatedId = astern.Id;
            T.Run(w, 1.6f); // the tone: no missile leaves without it
            Assert.That(me.LockTargetId, Is.EqualTo(astern.Id));
            Assert.That(me.Built.ContainsKey(beam.Id), Is.False, "the old pick's drained");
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

        /// <summary>Owner, 2026-12-31: a missile fires only on the lock tone, so none can be thrown nose to nose with next to no lock.</summary>
        [Test]
        public void AMissileNeedsTheTone()
        {
            var (w, me, them) = Pair(0f);
            me.Frozen = them.Frozen = true;
            T.Run(w, 0.5f);
            Assert.That(me.Lock, Is.GreaterThan(1f));
            Assert.That(me.LockProgress, Is.LessThan(1f), "growl, not tone");
            Assert.That(w.ShotBlocker(me), Is.EqualTo("NO LOCK"));
            Assert.That(w.TryFireMissile(me), Is.False);
            Assert.That(me.Missiles, Is.EqualTo(me.Def.Missiles), "none wasted");
            T.Run(w, 3f);
            Assert.That(me.LockProgress, Is.EqualTo(1f));
            Assert.That(w.ShotBlocker(me), Is.Null);
            Assert.That(w.TryFireMissile(me), Is.True);
        }

        /// <summary>A target 2 km out flying +Z with a missile closing from behind, so a flare pair's chunk can be measured.</summary>
        private static (World w, Aircraft them, FixedPilot pilot, Missile m) Incoming(float missileBehind, float hold = 100f, AircraftType? type = null)
        {
            var w = new World(1);
            T.Park(w, 0);
            var pilot = new FixedPilot { Input = new ControlInput { Throttle = 0.4f } };
            var them = type is { } t ? w.Spawn(t, 1, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot) : T.Jet(w, 1, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot);
            var pos = them.Position - SimMath.Forward * missileBehind;
            var m = new Missile
            {
                Id = 900, Def = WeaponDefs.Missile, ShooterId = 0, Team = 0, TargetId = them.Id, TrackId = them.Id,
                Position = pos, PrevPosition = pos, Velocity = SimMath.Forward * 700f, Mass = 80f, Age = 2f, Lock = hold,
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
                return m.Lock;
            }
            Assert.That(Left(PilotInput.SlowDown), Is.EqualTo(Left(-1f)).Within(1.5f));
        }

        private static float OnePair(float missileBehind)
        {
            var (w, _, pilot, m) = Incoming(missileBehind);
            w.Tick(SimConfig.Dt);
            float before = m.Lock;
            pilot.Input.Flares = true;
            w.Tick(SimConfig.Dt);
            return before - m.Lock;
        }

        [Test]
        public void AFlareTakesMoreTheCloserTheMissile()
        {
            const float nm = 1852f;
            Assert.That(OnePair(0.2f * nm), Is.EqualTo(K.FlareChunk * K.FlareStraight).Within(0.02f), "all of it inside 0.5 NM");
            Assert.That(OnePair(nm), Is.EqualTo(K.FlareChunk * K.FlareStraight / 2f).Within(0.02f), "half at 1 NM");
            Assert.That(OnePair(1.6f * nm), Is.Zero, "nothing past 1.5 NM");
            float last = 1f;
            for (float d = 0.5f; d <= 5f; d += 0.05f) // smooth: no step anywhere
            {
                float s = World.FlareStrength(d * nm);
                Assert.That(s, Is.InRange(last - 0.1f, last), $"{d} NM");
                last = s;
            }
        }

        /// <summary>A jet that holds the button with missiles held at these distances behind it (m), in this pull: the lock each lost while <paramref name="flares"/> went out.</summary>
        private static float[] Held(int flares, float pitch, bool over, params float[] behind)
        {
            var (w, them, pilot, m) = Incoming(behind[0], 0f);
            w.Missiles.Clear();
            var all = behind.Select((d, i) => new Missile { Id = 900 + i, Def = m.Def, TargetId = them.Id, TrackId = them.Id, Mass = 80f }).ToList();
            w.Missiles.AddRange(all);
            pilot.Input.Pitch = pitch;
            pilot.Input.OverPull = over;
            var lost = new float[behind.Length];
            int before = them.Flares;
            void Tick()
            {
                for (int i = 0; i < all.Count; i++)
                {
                    all[i].Position = all[i].PrevPosition = them.Position - SimMath.Forward * behind[i];
                    all[i].Velocity = them.Velocity + SimMath.Forward * 300f;
                    all[i].Age = 2f;
                    all[i].Lock = 100f;
                }
                w.Tick(SimConfig.Dt);
                for (int i = 0; i < all.Count; i++) lost[i] += 100f - all[i].Lock;
            }
            for (int i = 0; i < 40; i++) Tick(); // into the turn
            Array.Clear(lost);
            pilot.Input.Flares = true;
            while (before - them.Flares < flares) Tick();
            return lost;
        }

        /// <summary>Owner, 2026-12-30: flares work on one staggered missile at a time, while four fired together may be beaten together.</summary>
        [Test]
        public void ABurstBuildsOnTheClosestMissileAndThoseRightBehindItOnly()
        {
            var lost = Held(30, 0f, false, 300f, 700f, 900f, 2000f);
            Assert.That(lost[1], Is.EqualTo(lost[0]).Within(1).Percent, "0.2 NM behind the closest: the same burst");
            Assert.That(lost[2], Is.EqualTo(lost[0]).Within(1).Percent, "just inside FlareGroup");
            float strength = World.FlareStrength(2000f);
            Assert.That(strength, Is.InRange(0.3f, 0.5f));
            Assert.That(lost[3], Is.LessThan(0.6f * strength * lost[0]), "a second or more behind: no burst");
        }

        /// <summary>Owner, 2026-12-30: beating a salvo should take pulling as hard as you can.</summary>
        [Test]
        public void FlaresGoByHowHardTheJetPulls()
        {
            var w = new World(1);
            T.Park(w, 0);
            foreach (var type in new[] { AircraftType.RateJet, AircraftType.RadiusJet })
            {
                float Pull(float pitch, bool over, float seconds, bool hold = false)
                {
                    var pilot = new FixedPilot { Input = new ControlInput { Throttle = 0.6f } };
                    var jet = w.Spawn(type, 1, new Vector3(0, 5000, 0), SimMath.Forward, 200f, pilot);
                    T.Run(w, 1f);
                    pilot.Input.Pitch = pitch;
                    pilot.Input.OverPull = over;
                    pilot.Input.HoldTurn = hold;
                    float most = 0f;
                    T.Run(w, seconds, () => most = Math.Max(most, World.FlarePull(jet)));
                    return most;
                }
                Assert.That(Pull(0f, false, 1f), Is.EqualTo(K.FlareStraight).Within(0.1f), type + " straight");
                Assert.That(Pull(1f, false, 2.5f), Is.InRange(0.8f, 1.05f), type + " normal full turn"); // fast, the radius jet's normal turn stops at about 6 g
                Assert.That(Pull(1f, false, 2.5f, true), Is.InRange(0.8f, 1.05f), type + " a player's full pull, gentler as it holds the best turn, counts as much");
                Assert.That(Pull(1f, true, 2.5f), Is.GreaterThan(1.6f).And.LessThanOrEqualTo(K.FlareOver), type + " limiter off");
            }
        }

        /// <summary>The pull that holds the best turn is gentle when slow: only all of it counts as the full turn, not a level jet or a part of the stick.</summary>
        [Test]
        public void ALittleStickIsNoFullTurnForFlares([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            float Pull(bool hold, float pitch, bool tap, float roll = 0f)
            {
                var w = new World(1);
                T.Park(w, 0);
                var pilot = new FixedPilot { Input = new ControlInput { Throttle = 0.6f, Pitch = pitch, Roll = roll, HoldTurn = hold } };
                var jet = w.Spawn(type, 1, new Vector3(0, 5000, 0), SimMath.Forward, 130f, pilot);
                T.Run(w, tap ? 0.2f : 1f);
                if (tap) { pilot.Input.Pitch = 0f; T.Run(w, 6f); }
                return World.FlarePull(jet);
            }
            Assert.That(Pull(true, 0.3f, true), Is.EqualTo(Pull(false, 0.3f, true)).Within(0.02f), "hands off after a tap");
            Assert.That(Pull(true, 0.25f, false), Is.LessThan(Pull(false, 0.25f, false) + 0.1f), "a quarter of the stick");
            Assert.That(Pull(true, 1f, false), Is.EqualTo(Pull(false, 1f, false)).Within(0.06f), "all of it");
            Assert.That(Pull(true, 0.71f, false, 0.71f), Is.GreaterThan(Pull(false, 0.71f, false, 0.71f) - 0.1f), "a round stick all the way into the corner");
        }

        /// <summary>Owner, 2026-12-30: the build-up belongs to the hold. A second off the button starts it over; a slip of the finger does not.</summary>
        [TestCase(1f, 0f, TestName = "ASecondsPauseStartsTheBurstOver")]
        [TestCase(0.15f, 0.7f, TestName = "ASlipOfTheFingerKeepsMostOfTheBurst")]
        public void LettingGoEndsTheBurst(float pause, float keeps)
        {
            var (w, them, pilot, m) = Incoming(400f);
            void Run(float seconds) => T.Run(w, seconds, () =>
            {
                m.Lock = 100f;
                m.Position = m.PrevPosition = them.Position - SimMath.Forward * 400f;
                m.Velocity = them.Velocity + SimMath.Forward * 300f;
            });
            pilot.Input.Flares = true;
            Run(1.2f);
            float built = m.Burst;
            Assert.That(built, Is.GreaterThan(8f));
            pilot.Input.Flares = false;
            Run(pause);
            pilot.Input.Flares = true;
            Run(2f * SimConfig.Dt);
            Assert.That(m.Burst - 1f, Is.EqualTo(built * keeps).Within(2.5f));
        }

        /// <summary>Owner, 2026-12-31: half the flares beat almost any missile however the jet flies, and a hard pull does it with about a fifth.</summary>
        [TestCase(AircraftType.RateJet)]
        [TestCase(AircraftType.RadiusJet)]
        public void SixtyFlaresBreakAFullLockFlyingStraightAndTwentyFourInAHardPull(AircraftType type)
        {
            float Lost(int flares, float pitch, bool over)
            {
                var (w, them, pilot, m) = Incoming(926f, type: type);
                float lost = 0f;
                pilot.Input.Pitch = pitch;
                pilot.Input.OverPull = over;
                int before = them.Flares;
                T.Run(w, 0.5f, () => m.Lock = 100f);
                pilot.Input.Flares = true;
                while (before - them.Flares < flares)
                {
                    m.Position = m.PrevPosition = them.Position - them.Forward * 926f; // held there, dead astern: no turn to follow
                    m.Velocity = them.Velocity + them.Forward * 300f;
                    m.Lock = 100f;
                    float chunk = m.Burst;
                    w.Tick(SimConfig.Dt);
                    if (m.Burst > chunk) lost += K.FlareChunk * MathF.Pow(K.FlareBurst, chunk) * World.FlarePull(them);
                }
                return lost;
            }
            Assert.That(Lost(60, 0f, false), Is.GreaterThan(1.2f * K.Max), "60, flying straight");
            if (type == AircraftType.RateJet) // this fast the radius jet stops at its g, not its angle: what it adds is the turn's own share
                Assert.That(Lost(24, 1f, true), Is.GreaterThan(K.Max), "24, limiter off");
            Assert.That(Lost(24, 1f, false), Is.InRange(0.5f * K.Max, K.Max), "24 in the normal full turn: the turn itself has to take the rest");
            Assert.That(Lost(24, 0f, false), Is.LessThan(0.4f * K.Max), "24, flying straight");
        }

        [Test]
        public void AHeldBurstKeepsGrowing()
        {
            var (w, _, pilot, m) = Incoming(400f);
            w.Tick(SimConfig.Dt);
            pilot.Input.Flares = true;
            var chunks = new List<float>();
            for (int i = 0; i < 150; i++)
            {
                m.Lock = 100f;
                m.Position = m.PrevPosition = w.Aircraft[1].Position - SimMath.Forward * 400f; // held inside full strength
                m.Velocity = w.Aircraft[1].Velocity + SimMath.Forward * 300f;
                int flares = w.Aircraft[1].Flares;
                w.Tick(SimConfig.Dt);
                if (w.Aircraft[1].Flares < flares) chunks.Add(100f - m.Lock);
            }
            Assert.That(chunks.Count, Is.GreaterThan(18));
            for (int i = 1; i < chunks.Count; i++)
                Assert.That(chunks[i], Is.EqualTo(chunks[i - 1] * K.FlareBurst).Within(1).Percent, $"pair {i + 1}: no cap");
        }

        /// <summary>What a pull of the jet's takes off a missile that far behind in <paramref name="seconds"/>.</summary>
        private static float Taken(float behind, float pitch, float seconds = 2.2f, float age = 2f)
        {
            var (w, _, pilot, m) = Incoming(behind);
            m.Age = age;
            pilot.Input.Pitch = pitch;
            T.Run(w, seconds);
            return 100f - m.Lock;
        }

        /// <summary>Owner, 2026-12-24: the lock goes with how hard the missile has to pull to stay on the jet.</summary>
        [Test]
        public void ATurnTheMissileMustFollowTakesLockAndMoreTheCloserItIs()
        {
            Assert.That(Taken(1800f, 0f), Is.LessThan(0.5f), "straight and level it has nothing to follow");
            float close = Taken(1200f, 1f), far = Taken(6000f, 1f);
            Assert.That(close, Is.GreaterThan(15f));
            Assert.That(far, Is.LessThan(close / 4f), "far away the same pull is a gentle correction");
        }

        [Test]
        public void TheDrainGoesByTheCubeOfTheGItNeeds()
        {
            Assert.That(World.PullTaken(K.PullG), Is.EqualTo(K.PullDrain).Within(0.01f), "all of it at the full g");
            Assert.That(World.PullTaken(3f * K.PullG), Is.EqualTo(K.PullDrain).Within(0.01f), "and no more for more g");
            Assert.That(World.PullTaken(K.PullG / 2f), Is.EqualTo(K.PullDrain / 8f).Within(0.01f), "an eighth at half the g");
        }

        /// <summary>Lining up after launch is the shooter's error: a jet that only flies across a close shot does not shake it off.</summary>
        [Test]
        public void AStraightJetCrossingACloseShotIsNoDefence()
        {
            var w = new World(1);
            T.Park(w, 0);
            var them = T.Jet(w, 1, new Vector3(0, 3000, 1852f), SimMath.Right, 220f, new FixedPilot());
            var m = new Missile
            {
                Id = 900, Def = WeaponDefs.Missile, ShooterId = 0, Team = 0, TargetId = them.Id, TrackId = them.Id, Position = new Vector3(0, 3000, 0),
                PrevPosition = new Vector3(0, 3000, 0), Velocity = SimMath.Forward * 235f, Mass = WeaponDefs.Missile.LaunchMass, Lock = 40f,
            };
            w.Missiles.Add(m);
            Assert.That(T.Record(w, 10f).Any(e => e.Type == SimEventType.MissileHit && e.TargetId == them.Id), Is.True);
        }

        [Test]
        public void ThinnerAirLeavesTheMissileLessToPullWith() =>
            Assert.That(World.PullTaken(6f, 7600f), Is.GreaterThan(1.5f * World.PullTaken(6f)));

        /// <summary>The jet moves between the missile's two steps a tick. Held still there, it seemed to jump aside: 20 g needed, 11 lock lost in the last 0.1 s.</summary>
        [Test]
        public void AMissileAboutToHitASteadyCrossingJetNeedsNoSuddenG()
        {
            var (w, them, _, m) = Incoming(1000f);
            float early = -1f;
            while (m.Alive && w.Time < 10f)
            {
                w.Tick(SimConfig.Dt);
                if (early < 0f && m.TimeToImpact(them) < 0.2f) early = m.Lock;
            }
            Assert.That(them.Alive, Is.False, "it hit");
            Assert.That(early - m.Lock, Is.LessThan(2f));
        }

        /// <summary>
        /// Owner's play-test, 2026-12-29: fresh off the rail at 21,000 ft a missile can make only 5 g, so the 8 g it needed for a
        /// jet turning 1 NM ahead was all it had, and that took 80 lock in under a second.
        /// </summary>
        [Test]
        public void ASlowMissileJustLaunchedIsNotShakenOffByAnEasyCorrection()
        {
            float Taken(float speed)
            {
                var (w, _, _, m) = Incoming(1850f);
                m.Velocity = SimMath.Yaw(SimMath.Forward, 0.2f) * speed; // 11 degrees off, as that one was
                T.Run(w, 0.8f);
                return 100f - m.Lock;
            }
            Assert.That(Taken(330f), Is.LessThan(15f));
        }

        /// <summary>Owner, 2026-12-24: a missile with lock tracks as well as it can fly, whatever the angle.</summary>
        [TestCase(1500f)]
        [TestCase(5000f)]
        public void AHeadOnShotWithLockLeftTracksToTheJet(float range)
        {
            var (w, them, _, m) = Incoming(-range);
            m.Velocity = SimMath.Yaw(-SimMath.Forward, 0.25f) * 500f; // not even pointed at it
            Assert.That(WithNoDrain(() => T.Record(w, 15f)).Any(e => e.Type == SimEventType.MissileHit && e.TargetId == them.Id), Is.True);
        }

        /// <summary>To watch the steering alone: pointing itself round this hard would cost the missile its lock.</summary>
        private static List<SimEvent> WithNoDrain(Func<List<SimEvent>> run)
        {
            float saved = K.PullDrain;
            K.PullDrain = 0f;
            try { return run(); }
            finally { K.PullDrain = saved; }
        }

        [Test]
        public void AMissileThatFliesPastWithLockLeftComesBackRound()
        {
            var (w, them, _, m) = Incoming(-600f);
            m.Velocity = SimMath.Yaw(SimMath.Forward, 0.3f) * 300f;
            m.Age = 0f; // the motor has all its burn left
            m.Mass = m.Def.LaunchMass;
            WithNoDrain(() => T.Record(w, 10f));
            Assert.That(!m.Alive || Vector3.Dot(m.Velocity, them.Position - m.Position) > 0f, "it was flying away, and has turned toward the jet");
        }

        [Test]
        public void HeatFeedsAMissileInFlight()
        {
            var (w, them, pilot, m) = Incoming(6000f, 50f);
            them.Heat = K.MaxHeat;
            pilot.Input.Throttle = 1f;
            T.Run(w, 1f);
            Assert.That(m.Lock, Is.GreaterThan(50f + K.HeatFeed * (K.MaxHeat - 1f) * 0.8f));
        }

        [Test]
        public void LockAtZeroBreaksTheLockAndItMisses()
        {
            var (w, them, pilot, m) = Incoming(1500f, 3f);
            pilot.Input.Pitch = 1f;
            var events = T.Record(w, 6f);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileDefeated && e.Text == "shaken off"), Is.True);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileHit), Is.False);
            Assert.That(them.Alive, Is.True);
        }

        /// <summary>Flares take the last of a missile's lock: it goes for one of that pair and bursts there, and the jet is unhurt.</summary>
        [TestCase(300f)]
        [TestCase(800f)]
        public void AMissileBeatenByAFlareTurnsForItAndBurstsThere(float range)
        {
            var (w, them, pilot, m) = Incoming(range, 0.2f);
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
        public void LockLeftAtImpactKills()
        {
            var (w, them, _, m) = Incoming(1500f, 100f);
            var events = T.Record(w, 6f);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileHit && e.TargetId == them.Id), Is.True);
            Assert.That(them.Alive, Is.False);
        }
    }
}
