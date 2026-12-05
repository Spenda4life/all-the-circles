using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>A pilot that holds fixed inputs. A missile shot is latched and consumed on the next tick.</summary>
    internal sealed class FixedPilot : IPilot
    {
        public ControlInput Input;
        public bool FireMissile;

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            input = Input;
            input.FireMissile = FireMissile;
            FireMissile = false;
        }
    }

    /// <summary>Flies straight at a set speed and height with the real autopilot; optionally drops flares.</summary>
    internal sealed class CruisePilot : IPilot
    {
        public float Speed = 220f, Altitude = -1f;
        public bool Burner, Flares;
        public Vector3 Heading;

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            input = new ControlInput();
            if (Heading == default) Heading = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            if (Altitude < 0f) Altitude = me.Altitude;
            float climb = SimMath.Clamp((Altitude - me.Altitude) / 2000f, -0.2f, 0.2f);
            Autopilot.Steer(me, Vector3.Normalize(Heading + new Vector3(0, climb, 0)), ref input, 3f);
            Autopilot.HoldSpeed(me, Speed, ref input, Burner);
            if (Burner) input.Throttle = 1f;
            input.Flares = Flares;
        }
    }

    internal static class T
    {
        public static Aircraft Jet(World w, int team, Vector3 pos, Vector3 fwd, float speed = 220f, IPilot pilot = null) =>
            w.Spawn(AircraftType.Fighter, team, pos, fwd, speed, pilot);

        /// <summary>A jet that hangs still far above the action. It keeps a team alive without ever being seen, locked or hit.</summary>
        public static Aircraft Park(World w, int team)
        {
            var a = w.Spawn(AircraftType.Fighter, team, new Vector3(team * 5000f, 100000f, -30000f), SimMath.Up, 0f, null);
            a.Frozen = true;
            return a;
        }

        public static void Run(World w, float seconds, Action each = null)
        {
            int n = (int)MathF.Ceiling(seconds * SimConfig.TickRate);
            for (int i = 0; i < n && w.State == MatchState.Running; i++) { w.Tick(SimConfig.Dt); each?.Invoke(); }
        }

        /// <summary>Runs, keeping every event (World leaves clearing them to its owner).</summary>
        public static List<SimEvent> Record(World w, float seconds, Action each = null)
        {
            var all = new List<SimEvent>();
            Run(w, seconds, () => { all.AddRange(w.Events); w.Events.Clear(); each?.Invoke(); });
            return all;
        }

        public static bool Saw(World w, SimEventType type, string text = null) =>
            w.Events.Any(e => e.Type == type && (text == null || e.Text == text));

        /// <summary>A point at a horizontal bearing (degrees right of +Z) and distance from the 6 km origin.</summary>
        public static Vector3 At(float bearingDeg, float dist, float alt = 6000f)
        {
            float r = bearingDeg * SimMath.Deg2Rad;
            return new Vector3(MathF.Sin(r) * dist, alt, MathF.Cos(r) * dist);
        }

        /// <summary>Holds the shooter's nose on the target until the seeker has a tone, then fires.</summary>
        public static Missile LockAndFire(World w, Aircraft shooter, FixedPilot pilot, Aircraft target, float within = 5f)
        {
            Run(w, within, () =>
            {
                if (shooter.Frozen) shooter.Rotation = SimMath.LookRotation(target.Position - shooter.Position, SimMath.Up);
                if (shooter.LockProgress >= 1f && w.Missiles.Count == 0) pilot.FireMissile = true;
                if (w.Missiles.Count > 0) throw new FiredException();
            });
            return null;
        }

        public sealed class FiredException : Exception { }

        public static Missile Fire(World w, Aircraft shooter, FixedPilot pilot, Aircraft target)
        {
            try { LockAndFire(w, shooter, pilot, target); } catch (FiredException) { }
            return w.Missiles.FirstOrDefault();
        }
    }

    public class MathTests
    {
        [Test]
        public void RotationConventions()
        {
            var yawRight = Quaternion.CreateFromAxisAngle(SimMath.Up, 0.5f);
            Assert.That(Vector3.Transform(SimMath.Forward, yawRight).X, Is.GreaterThan(0), "+Y rotation yaws right");

            var pitchX = Quaternion.CreateFromAxisAngle(SimMath.Right, 0.5f);
            Assert.That(Vector3.Transform(SimMath.Forward, pitchX).Y, Is.LessThan(0), "+X rotation is nose down");

            var q = SimMath.LookRotation(new Vector3(1, 0, 0), SimMath.Up);
            Assert.That(Vector3.Distance(Vector3.Transform(SimMath.Forward, q), new Vector3(1, 0, 0)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(Vector3.Transform(SimMath.Up, q), SimMath.Up), Is.LessThan(1e-4f));
        }

        [Test]
        public void TuningRoundTripsAndResets()
        {
            var t = Tuning.All.Find(x => x.Key == "Missile.Max turn (g)");
            float before = t.Get();
            try
            {
                Assert.That(Tuning.ChangedCount, Is.EqualTo(0));
                foreach (var x in Tuning.All) Assert.That(x.Default, Is.InRange(x.Min, x.Max), x.Key);
                t.Set(50f);
                string saved = Tuning.Export();
                Tuning.Reset();
                Assert.That(WeaponDefs.Missile.MaxG, Is.EqualTo(before));
                Tuning.Import(saved + "junk\nNo.Such = 3\nMissile.Damage = NaN\n");
                Assert.That(WeaponDefs.Missile.MaxG, Is.EqualTo(50f).Within(0.01f));
                Assert.That(Tuning.ChangedCount, Is.EqualTo(1));
            }
            finally { Tuning.Reset(); }
        }
    }

    public class WorldFlightTests
    {
        [Test]
        public void HandsOffJetFliesLevelInsideTheWorld()
        {
            var w = new World(1);
            T.Park(w, 1);
            var a = T.Jet(w, 0, new Vector3(0, 4000, 0), SimMath.Forward, 210f, new FixedPilot());
            T.Run(w, 20);
            Assert.That(a.Alive, Is.True);
            Assert.That(a.Altitude, Is.EqualTo(4000f).Within(100f));
            Assert.That(a.Position.Z, Is.GreaterThan(3000f), "it went somewhere");
            Assert.That(a.PrevPosition, Is.Not.EqualTo(a.Position), "interpolation has two points");
        }

        [Test]
        public void FlyingIntoTheSeaKills()
        {
            var w = new World(1);
            T.Park(w, 1);
            var a = T.Jet(w, 0, new Vector3(0, 400, 0), Vector3.Normalize(new Vector3(0, -1, 1)), 200f, new FixedPilot());
            var events = T.Record(w, 10);
            Assert.That(a.Alive, Is.False);
            Assert.That(events.Any(e => e.Type == SimEventType.Kill && e.Text.Contains("sea")), Is.True);
        }

        [Test]
        public void TheGroundIsWhereTheTerrainSaysAndKills()
        {
            var terrain = Terrain.Shared;
            // Find a mountain near the middle and fly straight at its side.
            int bi = 0, bj = 0;
            for (int j = 0; j < 300; j += 3)
            for (int i = 0; i < 300; i += 3)
                if (terrain.Sample(i, j) > terrain.Sample(bi, bj)) { bi = i; bj = j; }
            var peak = new Vector3(bi * Terrain.Cell, terrain.Sample(bi, bj), bj * Terrain.Cell);
            Assume.That(peak.Y, Is.GreaterThan(800f), "the test needs a hill");
            var w = new World(1, terrain);
            T.Park(w, 1);
            var a = T.Jet(w, 0, peak + new Vector3(0, -peak.Y * 0.4f, -6000f), SimMath.Forward, 220f, new FixedPilot());
            var events = T.Record(w, 40);
            Assert.That(a.Alive, Is.False);
            Assert.That(events.Any(e => e.Type == SimEventType.Kill && e.Text.Contains("ground")), Is.True);
        }

        [Test]
        public void SteeringTurnsOntoANewHeadingAndHoldsIt()
        {
            var w = new World(1);
            T.Park(w, 1);
            var pilot = new CruisePilot { Heading = SimMath.Right, Speed = 220f };
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, pilot);
            T.Run(w, 40);
            Assert.That(a.Alive, Is.True);
            Assert.That(Vector3.Dot(SimMath.Flat(a.Forward), SimMath.Right), Is.GreaterThan(0.98f), "on the new heading");
            Assert.That(a.Altitude, Is.EqualTo(5000f).Within(250f), "kept its height");
            Assert.That(a.Speed, Is.EqualTo(220f).Within(25f), "and its speed");
            Assert.That(MathF.Abs(a.Right.Y), Is.LessThan(0.1f), "wings level");
        }

        [Test]
        public void AutopilotTurnsAroundForATargetBehind()
        {
            var w = new World(1);
            T.Park(w, 1);
            var pilot = new CruisePilot { Heading = -SimMath.Forward, Speed = 220f };
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, pilot);
            T.Run(w, 40);
            Assert.That(Vector3.Dot(SimMath.Flat(a.Forward), -SimMath.Forward), Is.GreaterThan(0.95f));
            Assert.That(a.Altitude, Is.GreaterThan(4000f));
        }

        [Test]
        public void TheAutopilotStaysOutOfTheGround()
        {
            var w = new World(5, Terrain.Shared);
            T.Park(w, 1);
            // Low and pointed down: safety must win over what it is asked.
            var a = T.Jet(w, 0, new Vector3(3000, Terrain.Shared.Surface(3000, 3000) + 900f, 3000), Vector3.Normalize(new Vector3(0, -0.5f, 1)), 260f, new BotBrain(3));
            T.Run(w, 60);
            Assert.That(a.Alive, Is.True, a.DeathCause);
        }

        [Test]
        public void FlameoutLeavesNoThrust()
        {
            var w = new World(1);
            T.Park(w, 1);
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, new FixedPilot { Input = new ControlInput { Throttle = 1f } });
            a.Fuel = 1f;
            var events = T.Record(w, 3);
            Assert.That(a.Fuel, Is.EqualTo(0f));
            Assert.That(a.Engine, Is.Not.EqualTo(EngineState.Burner));
            Assert.That(events.Any(e => e.Type == SimEventType.Flameout), Is.True);
        }
    }

    public class SeekerTests
    {
        private static (World w, Aircraft me, FixedPilot pilot, Aircraft them) Scene(Vector3 themAt, Vector3 themHeading, float throttle, float alt = 5000f)
        {
            var w = new World(7);
            var pilot = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, alt, 0), SimMath.Forward, 230f, pilot);
            me.Frozen = true;
            var them = T.Jet(w, 1, themAt + new Vector3(0, alt, 0), themHeading, 230f, new FixedPilot { Input = new ControlInput { Throttle = throttle } });
            return (w, me, pilot, them);
        }

        [Test]
        public void HeatIsHighestFromBehindAndOnTheBurner()
        {
            var (_, _, _, them) = Scene(new Vector3(0, 0, 3000), SimMath.Forward, 0f);
            Vector3 behind = them.Position - SimMath.Forward * 3000f, ahead = them.Position + SimMath.Forward * 3000f, side = them.Position + SimMath.Right * 3000f;
            float tail = Heat.Of(them, behind), beam = Heat.Of(them, side), nose = Heat.Of(them, ahead);
            Assert.That(tail, Is.GreaterThan(beam));
            Assert.That(beam, Is.GreaterThan(nose));
            them.Body.Power = 2f;
            Assert.That(Heat.Of(them, behind), Is.GreaterThan(tail * 3f), "burner");
            Assert.That(Heat.Of(them, behind), Is.GreaterThan(WeaponDefs.Flare.Heat), "a burner outshines a flare");
            them.Body.Power = 1f;
            Assert.That(Heat.Of(them, side), Is.LessThan(WeaponDefs.Flare.Heat), "a jet on the beam is dimmer than a flare");
        }

        [Test]
        public void ToneFromBehindWithinSeconds()
        {
            var (w, me, _, them) = Scene(new Vector3(0, 0, 3000), SimMath.Forward, 0.3f);
            T.Run(w, WeaponDefs.Missile.LockTime + 0.2f, () => me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up));
            Assert.That(me.LockTargetId, Is.EqualTo(them.Id));
            Assert.That(me.LockProgress, Is.EqualTo(1f));
            Assert.That(w.ShotBlocker(me), Is.Null);
        }

        [TestCase(0f, false, TestName = "NoToneOnACoolJetHeadOn")]
        [TestCase(1f, true, TestName = "ToneOnABurnerHeadOn")]
        public void HeadOnToneNeedsHeat(float throttle, bool tone)
        {
            var (w, me, _, them) = Scene(new Vector3(0, 0, 4000), -SimMath.Forward, throttle);
            T.Run(w, 1.5f, () => me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up));
            Assert.That(me.LockTargetId == them.Id, Is.EqualTo(tone));
        }

        [Test]
        public void NoToneOutsideTheCone()
        {
            var (w, me, _, them) = Scene(new Vector3(3000, 0, 2000), SimMath.Forward, 1f);
            T.Run(w, 1f);
            Assert.That(me.LockTargetId, Is.EqualTo(-1));
            Assert.That(w.ShotBlocker(me), Is.EqualTo("NO TONE"));
        }

        [Test]
        public void MissileRefusedWithoutAFullTone()
        {
            var (w, me, pilot, them) = Scene(new Vector3(0, 0, 3000), SimMath.Forward, 0.3f);
            me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up);
            pilot.FireMissile = true;
            w.Tick(SimConfig.Dt);
            pilot.FireMissile = true;
            w.Tick(SimConfig.Dt);
            Assert.That(w.Missiles, Is.Empty);
            Assert.That(me.Missiles, Is.EqualTo(me.Def.Missiles));
        }
    }

    public class MissileTests
    {
        // These tests drive the flares by hand, through the old button, to test the seeker itself.
        private bool _auto;
        [SetUp] public void ManualFlares() { _auto = WeaponDefs.Flare.Auto; WeaponDefs.Flare.Auto = false; }
        [TearDown] public void RestoreFlares() => WeaponDefs.Flare.Auto = _auto;

        [Test]
        public void TheDispenserFiresByItselfLateInTheShot()
        {
            WeaponDefs.Flare.Auto = true;
            var (w, m, them, events) = Chase(2500f, 0.2f, false, bearing: 90f);
            var drops = events.Where(e => e.Type == SimEventType.Flares && e.ActorId == them.Id).ToList();
            Assert.That(drops, Is.Not.Empty, "flares without a button");
            Assert.That(them.Flares, Is.LessThan(them.Def.Flares));
        }

        /// <summary>A shot from behind; the target flies straight on with the given power, or defends.</summary>
        private static (World w, Missile m, Aircraft them, List<SimEvent> events) Chase(float range, float targetThrottle, bool flares = false,
            float alt = 5000f, int seed = 7, float bearing = 0f)
        {
            var w = new World(seed);
            var pilot = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, alt, 0), SimMath.Forward, 240f, pilot);
            me.Frozen = true; // a steady launch platform
            var heading = SimMath.Yaw(SimMath.Forward, bearing * SimMath.Deg2Rad);
            var cruise = new CruisePilot { Heading = heading, Speed = targetThrottle > 0.6f ? 600f : 230f, Burner = targetThrottle > 0.6f, Flares = false };
            var them = T.Jet(w, 1, new Vector3(0, alt, range), heading, 240f, cruise);
            T.Run(w, 0.5f);
            var m = T.Fire(w, me, pilot, them);
            Assert.That(m, Is.Not.Null, "fired");
            cruise.Flares = flares;
            var events = T.Record(w, 40);
            return (w, m, them, events);
        }

        private static bool Hit(List<SimEvent> e, Aircraft them) => e.Any(x => x.Type == SimEventType.MissileHit && x.TargetId == them.Id);

        [Test]
        public void HitsAJetFlyingAwayFrom3km()
        {
            var (_, _, them, events) = Chase(3000f, 0.4f);
            Assert.That(Hit(events, them), Is.True);
            Assert.That(them.Alive, Is.False, "a close burst kills");
        }

        [Test]
        public void MissesAJetRunningOnTheBurnerFromFarBehindAndLow()
        {
            var (w, m, them, events) = Chase(8000f, 1f, alt: 800f);
            Assert.That(Hit(events, them), Is.False);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileDefeated), Is.True);
        }

        [Test]
        public void ReachesFurtherHighUpThanLow()
        {
            // The same shot at a jet running away on the burner: thin air means less drag.
            var high = Chase(8000f, 1f, alt: 9000f);
            Assert.That(Hit(high.events, high.them), Is.True, "reaches at 9 km");
            var lowRun = Chase(8000f, 1f, alt: 800f);
            Assert.That(Hit(lowRun.events, lowRun.them), Is.False, "falls short at 800 m");
        }

        [Test]
        public void TheRangeCueAgreesWithTheMissile()
        {
            foreach (var (range, alt) in new[] { (3000f, 5000f), (8000f, 800f) })
            {
                var w = new World(2);
                var me = T.Jet(w, 0, new Vector3(0, alt, 0), SimMath.Forward, 240f, new FixedPilot());
                var them = T.Jet(w, 1, new Vector3(0, alt, range), SimMath.Forward, 240f, new FixedPilot { Input = new ControlInput { Throttle = range > 5000f ? 1f : 0.4f } });
                T.Run(w, 3f); // let the burner jet get going
                bool cue = MissileFlight.InRange(WeaponDefs.Missile, me, them);
                Assert.That(cue, Is.EqualTo(range < 5000f), $"{range} m");
            }
        }

        [Test]
        public void FlaresBrighterThanTheJetDecoyASimpleSeeker()
        {
            var d = WeaponDefs.Missile;
            float keep = d.FlareRejection;
            try
            {
                d.FlareRejection = 0f; // any flare brighter than the jet steals it
                for (int seed = 1; seed <= 4; seed++)
                {
                    var a = Chase(2500f, 0.2f, false, seed: seed, bearing: 90f);
                    Assert.That(Hit(a.events, a.them), Is.True, "no flares: it hits");
                    var b = Chase(2500f, 0.2f, true, seed: seed, bearing: 90f);
                    Assert.That(Hit(b.events, b.them), Is.False, "flares: decoyed");
                    Assert.That(b.events.Any(e => e.Type == SimEventType.MissileDefeated && e.Text == "decoyed by a flare"), Is.True);
                }
            }
            finally { d.FlareRejection = keep; }
        }

        [Test]
        public void FlaresBeatSomeShotsAtACoolJetOnTheBeam()
        {
            int flared = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var b = Chase(2500f, 0.2f, true, seed: seed, bearing: 90f);
                if (Hit(b.events, b.them)) flared++;
            }
            Assert.That(flared, Is.InRange(1, 6), "better seekers see through them, worse ones don't");
        }

        [Test]
        public void FlaresRarelyBeatAShotAtABurner()
        {
            int hits = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var r = Chase(3000f, 1f, true, seed: seed);
                if (Hit(r.events, r.them)) hits++;
            }
            Assert.That(hits, Is.GreaterThanOrEqualTo(6));
        }

        [Test]
        public void EveryMissileHomingOnYouIsAThreatMostUrgentFirst()
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var them = T.Jet(w, 1, new Vector3(0, 6000, 9000), -SimMath.Forward);
            Missile M(int id, float behind) => new Missile
            {
                Id = id, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 1, TargetId = me.Id, TrackId = me.Id,
                Position = me.Position - SimMath.Forward * behind, Velocity = SimMath.Forward * 700f, Mass = 80f,
            };
            w.Missiles.Add(M(100, 4000f));
            w.Missiles.Add(M(101, 1500f));
            Sensors.Update(w);
            Assert.That(me.Threats.Select(x => x.Id), Is.EqualTo(new[] { 101, 100 }));
            Assert.That(me.Threat.Id, Is.EqualTo(101));
        }

        [TestCase(8000f, true, TestName = "AMotorIsSeenFar")]
        [TestCase(5000f, false, TestName = "ACoastingMissileIsNotSeenFar")]
        [TestCase(2000f, true, TestName = "ACoastingMissileIsSeenClose")]
        public void MissileWarning(float distance, bool seen)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var them = T.Jet(w, 1, new Vector3(0, 6000, -20000), SimMath.Forward);
            bool motor = distance > 6000f;
            w.Missiles.Add(new Missile
            {
                Id = 100, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 1, TargetId = me.Id, TrackId = me.Id,
                Position = me.Position - SimMath.Forward * distance, Velocity = SimMath.Forward * 700f, Mass = 80f,
                Age = motor ? 1f : 10f,
            });
            Sensors.Update(w);
            Assert.That(me.Threat != null, Is.EqualTo(seen));
        }
    }

    public class GunTests
    {
        [Test]
        public void LeadingAMovingTargetHitsIt()
        {
            var w = new World(1);
            var pilot = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot);
            me.Frozen = true;
            var them = T.Jet(w, 1, new Vector3(-400, 5000, 700), SimMath.Right, 220f, new FixedPilot());
            int hits = 0;
            T.Run(w, 1.5f, () =>
            {
                Vector3 aim = Gunnery.Aim(me, them, out _);
                me.Rotation = SimMath.LookRotation(aim, SimMath.Up);
                pilot.Input.FireGun = true;
                hits += w.Events.Count(e => e.Type == SimEventType.GunHit);
                w.Events.Clear();
            });
            Assert.That(hits, Is.GreaterThan(5));
        }

        [Test]
        public void PointingAtTheTargetWithoutLeadMisses()
        {
            var w = new World(1);
            var pilot = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot);
            me.Frozen = true;
            var them = T.Jet(w, 1, new Vector3(-400, 5000, 700), SimMath.Right, 220f, new FixedPilot());
            int hits = 0;
            T.Run(w, 1f, () =>
            {
                me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up);
                pilot.Input.FireGun = true;
                hits += w.Events.Count(e => e.Type == SimEventType.GunHit);
                w.Events.Clear();
            });
            Assert.That(hits, Is.EqualTo(0));
        }

        [Test]
        public void GunOverheatsAndResumes()
        {
            var w = new World(1);
            T.Park(w, 1);
            var pilot = new FixedPilot { Input = new ControlInput { FireGun = true } };
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, pilot);
            T.Run(w, WeaponDefs.Gun.SecondsToOverheat + 0.1f);
            Assert.That(a.GunOverheated, Is.True);
            int before = w.Bullets.Count;
            pilot.Input.FireGun = false;
            T.Run(w, WeaponDefs.Gun.SecondsToCool);
            Assert.That(a.GunOverheated, Is.False);
        }
    }

    public class SensorTests
    {
        private static (World w, Aircraft me, Aircraft other) Scene(Vector3 otherAt, Vector3? otherForward = null)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 180f);
            var other = T.Jet(w, 1, me.Position + otherAt, otherForward ?? SimMath.Forward, 180f);
            Sensors.Update(w);
            return (w, me, other);
        }

        [TestCase(2500f, 0f, true, TestName = "EyesSeeToTheSide")]
        [TestCase(0f, -700f, true, TestName = "EyesSeeCloseBehind")]
        [TestCase(0f, -2500f, false, TestName = "EyesHaveABlindSpotBehind")]
        [TestCase(0f, 9000f, true, TestName = "RadarSeesAhead")]
        [TestCase(9000f, 1000f, false, TestName = "RadarMissesTheFlank")]
        public void WhoIsSeen(float right, float ahead, bool seen)
        {
            var (_, me, other) = Scene(new Vector3(right, 0, ahead));
            Assert.That(me.KnownContacts.Contains(other.Id), Is.EqualTo(seen));
        }

        [Test]
        public void LowJetsAreLostByRadarSooner()
        {
            Assert.That(Scene(new Vector3(0, -1000, 9000)).me.KnownContacts, Is.Not.Empty, "5,000 m up");
            Assert.That(Scene(new Vector3(0, -5500, 9000)).me.KnownContacts, Is.Empty, "500 m up");
        }

        [TestCase(true, true, TestName = "ARadarPointedAtYouIsHeardTwiceAsFar")]
        [TestCase(false, false, TestName = "ARadarPointedAwayIsNotHeard")]
        public void WarningReceiver(bool facingMe, bool heard)
        {
            // 25 km: beyond the radar's 15 km either way, inside the 30 km a radar is heard.
            var (_, me, other) = Scene(new Vector3(0, 0, 25000), facingMe ? -SimMath.Forward : SimMath.Forward);
            Assert.That(me.KnownContacts, Is.Empty, "too far to see");
            Assert.That(other.KnownContacts, Is.Empty, "too far to see");
            Assert.That(me.KnownEmitters.Contains(other.Id), Is.EqualTo(heard));
            Assert.That(other.KnownEmitters, Does.Contain(me.Id), "my radar points at them, so they hear me");
        }

        [Test]
        public void SilentJetsAreNotHeardAndSeeOnlyWithEyes()
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var them = T.Jet(w, 1, T.At(0, 9000), -SimMath.Forward);
            me.RadarUse = RadarUse.Off;
            them.RadarUse = RadarUse.Off;
            Sensors.Update(w);
            Assert.That(me.KnownContacts, Is.Empty, "9 km is radar range, not eyes");
            Assert.That(me.KnownEmitters, Is.Empty);
            Assert.That(them.KnownEmitters, Is.Empty);
            them.RadarUse = RadarUse.On;
            Sensors.Update(w);
            Assert.That(them.KnownContacts, Does.Contain(me.Id), "their radar sees me");
            Assert.That(me.KnownEmitters, Does.Contain(them.Id), "and gives them away");
            Assert.That(me.KnownContacts, Is.Empty, "but I still only hear them");
        }

        [Test]
        public void TheTeamRemembersWhereARadarWasHeard()
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var them = T.Jet(w, 1, T.At(0, 25000), -SimMath.Forward);
            me.RadarUse = RadarUse.Off;
            Sensors.Update(w);
            Assert.That(w.LatestBlip(0, them.Id, out var blip), Is.True);
            Assert.That(blip.Position.Z, Is.EqualTo(them.Position.Z).Within(1f));
            Assert.That(w.LatestBlip(1, me.Id, out _), Is.False, "a silent jet leaves nothing to hear");
            them.RadarUse = RadarUse.Off; // they go quiet: the track ages, then is forgotten
            w.Time += SimConfig.HeardMemory * 0.5f;
            Sensors.Update(w);
            Assert.That(w.LatestBlip(0, them.Id, out _), Is.True, "still remembered");
            w.Time += SimConfig.HeardMemory;
            Sensors.Update(w);
            Assert.That(w.LatestBlip(0, them.Id, out _), Is.False, "forgotten");
        }

        [Test]
        public void AutoRadarGoesSilentLow()
        {
            var w = new World(1);
            var low = T.Jet(w, 0, new Vector3(0, 600, 0), SimMath.Forward);
            var high = T.Jet(w, 0, new Vector3(2000, 4000, 0), SimMath.Forward);
            var enemy = T.Jet(w, 1, new Vector3(0, 4000, 20000), -SimMath.Forward);
            Sensors.Update(w);
            Assert.That(low.RadarOn, Is.False);
            Assert.That(high.RadarOn, Is.True);
            Assert.That(enemy.OwnEmitters, Is.EquivalentTo(new[] { high.Id }));
        }

        [Test]
        public void ContactsAreSharedWithTheTeam()
        {
            var w = new World(1);
            var a = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var b = T.Jet(w, 0, new Vector3(0, 6000, -1000), -SimMath.Forward); // looking away
            var enemy = T.Jet(w, 1, T.At(0, 12000), -SimMath.Forward);
            Sensors.Update(w);
            Assert.That(a.OwnContacts, Does.Contain(enemy.Id));
            Assert.That(b.OwnContacts, Does.Not.Contain(enemy.Id), "b cannot see it itself");
            Assert.That(b.KnownContacts, Does.Contain(enemy.Id), "but a shares it");
        }

        [Test]
        public void SweepHidesLowJetsAndGivesHeading()
        {
            var w = new World(1);
            T.Park(w, 0);
            var high = T.Jet(w, 1, new Vector3(1000, 4000, 2000), SimMath.Right);
            var low = T.Jet(w, 1, new Vector3(-1000, SimConfig.SweepFloor * 0.5f, 2000), SimMath.Right);
            w.Tick(SimConfig.Dt);
            Assert.That(T.Saw(w, SimEventType.Sweep), Is.True);
            var blips = w.Sweep[0];
            Assert.That(blips.ContainsKey(low.Id), Is.False, "below the sweep floor");
            Assert.That(blips.ContainsKey(high.Id), Is.True);
            Assert.That(blips[high.Id].Position.Y, Is.EqualTo(0f), "no altitude on the ground radar");
            Assert.That(blips[high.Id].Heading.X, Is.GreaterThan(0.99f), "gives the heading");
            Assert.That(w.Sweep[1].ContainsKey(high.Id), Is.False, "blips are only for the enemy team");
        }
    }

    public class OrderTests
    {
        [TestCase(6000f)]
        [TestCase(1500f)]
        public void MoveToReachesThePointAndAltitude(float altitude)
        {
            var w = new World(3);
            T.Park(w, 1);
            var a = T.Jet(w, 0, new Vector3(0, 4000, 0), SimMath.Forward, 220f, new BotBrain(1));
            var point = new Vector3(8000, 0, 10000);
            a.Order = Order.MoveTo(point, altitude);
            float closest = float.MaxValue;
            T.Run(w, 150, () => closest = Math.Min(closest, SimMath.Flat(a.Position - point).Length()));
            Assert.That(a.Alive, Is.True, a.DeathCause);
            Assert.That(closest, Is.LessThan(3000f), "gets to the point");
            Assert.That(a.Altitude, Is.EqualTo(altitude).Within(300f), "and to the altitude");
            Assert.That(SimMath.Flat(a.Position - point).Length(), Is.LessThan(6000f), "then stays around it");
        }

        [Test]
        public void FollowEndsUpNearTheLeader()
        {
            var w = new World(3);
            T.Park(w, 1);
            var leader = T.Jet(w, 0, new Vector3(0, 6000, -20000), SimMath.Forward, 220f, new CruisePilot { Speed = 210f });
            var follower = T.Jet(w, 0, new Vector3(-2000, 6000, -23000), SimMath.Forward, 220f, new BotBrain(2));
            follower.Order = Order.Follow(leader.Id);
            T.Run(w, 120);
            Assert.That(follower.Alive && leader.Alive, Is.True);
            Assert.That(Vector3.Distance(follower.Position, leader.Position), Is.LessThan(1000f));
            Assert.That(follower.Order.Kind, Is.EqualTo(OrderKind.Follow));
        }

        [Test]
        public void FollowClearsWhenTheLeaderDies()
        {
            var w = new World(3);
            T.Park(w, 1);
            var leader = T.Jet(w, 0, new Vector3(0, 6000, -20000), SimMath.Forward);
            var follower = T.Jet(w, 0, new Vector3(0, 6000, -21000), SimMath.Forward, 220f, new BotBrain(2));
            follower.Order = Order.Follow(leader.Id);
            T.Run(w, 1);
            Assert.That(follower.Order.Kind, Is.EqualTo(OrderKind.Follow));
            leader.Alive = false;
            T.Run(w, 0.1f);
            Assert.That(follower.Order.Kind, Is.EqualTo(OrderKind.None));
        }

        [Test]
        public void PlayerAutopilotNeverBurns()
        {
            var w = new World(3);
            T.Park(w, 1);
            var leader = T.Jet(w, 0, new Vector3(0, 6000, 5000), SimMath.Forward, 260f, new CruisePilot { Speed = 300f });
            var pilot = new PlayerPilot { FollowOrder = true };
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, pilot);
            me.IsPlayer = true;
            me.Order = Order.Follow(leader.Id);
            T.Run(w, 20, () => Assert.That(me.Engine, Is.Not.EqualTo(EngineState.Burner)));

            pilot.FollowOrder = false;
            pilot.Stick.Throttle = 1f;
            T.Run(w, 3);
            Assert.That(me.Engine, Is.EqualTo(EngineState.Burner), "the player can still light it by hand");
        }
    }

    public class MatchTests
    {
        [Test]
        public void EliminationEndsTheMatch()
        {
            var w = new World(1);
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200, new FixedPilot());
            var b = T.Jet(w, 1, new Vector3(0, 300, 5000), Vector3.Normalize(new Vector3(0, -1, -1)), 200, new FixedPilot());
            T.Run(w, 10);
            Assert.That(b.Alive, Is.False);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            Assert.That(w.Winner, Is.EqualTo(0));
        }

        [Test]
        public void SimultaneousEliminationIsADraw()
        {
            var w = new World(1);
            var dive = Vector3.Normalize(new Vector3(0, -1, 0.2f));
            var a = T.Jet(w, 0, new Vector3(-3000, 300, 0), dive, 200, new FixedPilot());
            var b = T.Jet(w, 1, new Vector3(3000, 300, 0), dive, 200, new FixedPilot());
            var events = T.Record(w, 10);
            Assert.That(a.Alive || b.Alive, Is.False);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            Assert.That(w.Winner, Is.EqualTo(-1));
            Assert.That(events.Any(e => e.Type == SimEventType.MatchOver && e.Text == "Draw"), Is.True);
        }

        [Test]
        public void BotMatchRunsToCompletionDeterministically()
        {
            (int winner, int tenths, int kills, int events) Play(int seed)
            {
                var types = new[] { AircraftType.Fighter, AircraftType.Fighter };
                var w = World.CreateMatch(types, types, seed, Terrain.Shared);
                int events = 0;
                while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); events += w.Events.Count; w.Events.Clear(); }
                return (w.Winner, (int)(w.Time * 10), w.Aircraft.Sum(x => x.Kills), events);
            }
            var first = Play(42);
            Assert.That(Play(42), Is.EqualTo(first));
            Assert.That(first.tenths, Is.GreaterThan(0));
        }
    }
}
