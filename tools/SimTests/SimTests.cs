using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>A pilot that holds fixed stick inputs. One-shot actions are latched and consumed on the next tick.</summary>
    internal sealed class FixedPilot : IPilot
    {
        public ControlInput Input;
        public bool PopCm, FireMissile;

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            input = Input;
            input.Countermeasure = PopCm;
            input.FireMissile = FireMissile;
            PopCm = FireMissile = false;
        }
    }

    internal static class T
    {
        public static Aircraft Jet(World w, AircraftType type, int team, Vector3 pos, Vector3 fwd, float speed = -1f, IPilot pilot = null)
        {
            if (speed < 0f) speed = AircraftDefs.Get(type).CruiseSpeed;
            return w.Spawn(type, team, pos, fwd, speed, pilot);
        }

        /// <summary>
        /// A stationary jet pointing straight up, far above the action. It keeps a team alive (so the match
        /// does not end) without ever being seen, locked or hit.
        /// </summary>
        public static Aircraft Park(World w, int team) =>
            w.Spawn(AircraftType.Truck, team, new Vector3(team * 5000f, 100000f, -30000f), SimMath.Up, 0f, null);

        public static void Run(World w, float seconds)
        {
            int n = (int)MathF.Ceiling(seconds * SimConfig.TickRate);
            for (int i = 0; i < n && w.State == MatchState.Running; i++) w.Tick(SimConfig.Dt);
        }

        public static bool Saw(World w, SimEventType type, string text = null) =>
            w.Events.Any(e => e.Type == type && (text == null || e.Text == text));

        /// <summary>A point at a horizontal bearing (degrees right of +Z) and distance from the 6 km origin.</summary>
        public static Vector3 At(float bearingDeg, float dist, float alt = 6000f)
        {
            float r = bearingDeg * SimMath.Deg2Rad;
            return new Vector3(MathF.Sin(r) * dist, alt, MathF.Cos(r) * dist);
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
            var f = Vector3.Transform(SimMath.Forward, q);
            var u = Vector3.Transform(SimMath.Up, q);
            Assert.That(Vector3.Distance(f, new Vector3(1, 0, 0)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(u, SimMath.Up), Is.LessThan(1e-4f));
        }

        [Test]
        public void LocalRotationIsBodyFrame()
        {
            // Rolled 90 degrees right, pulling "up" should turn the plane to the right.
            var w = new World(1);
            var a = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 5000, 0), SimMath.Forward, 170);
            a.Rotation = SimMath.RotateLocal(a.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -MathF.PI / 2));
            Assert.That(a.Up.X, Is.GreaterThan(0.99f), "rolled right: canopy points right");
            var c = new ControlInput { Pitch = 1, Engine = EngineState.Cruise };
            for (int i = 0; i < 60; i++) FlightModel.Step(a, c, SimConfig.Dt);
            Assert.That(a.Forward.X, Is.GreaterThan(0.2f));
        }

        [Test]
        public void LeadPointHitsMovingTarget()
        {
            var target = new Vector3(0, 0, 1000);
            var tv = new Vector3(200, 0, 0);
            var lead = SimMath.LeadPoint(Vector3.Zero, Vector3.Zero, target, tv, 1000);
            float t = lead.Length() / 1000f;
            Assert.That(Vector3.Distance(target + tv * t, lead), Is.LessThan(1f));
        }
    }

    public class DefinitionTests
    {
        [Test]
        public void TruckCarriesTheMostMissiles()
        {
            Assert.That(AircraftDefs.Truck.Missiles, Is.GreaterThan(AircraftDefs.Fighter.Missiles));
            Assert.That(AircraftDefs.Truck.Missiles, Is.GreaterThan(AircraftDefs.Interceptor.Missiles));
        }

        [Test]
        public void InterceptorHasTheFastestBurner()
        {
            Assert.That(AircraftDefs.Interceptor.BurnerSpeed, Is.GreaterThan(AircraftDefs.Fighter.BurnerSpeed));
            Assert.That(AircraftDefs.Interceptor.BurnerSpeed, Is.GreaterThan(AircraftDefs.Truck.BurnerSpeed));
        }

        [Test]
        public void FighterHasTheSmallestTurnRadius()
        {
            Assert.That(AircraftDefs.Fighter.TurnRadius, Is.LessThan(AircraftDefs.Interceptor.TurnRadius));
            Assert.That(AircraftDefs.Fighter.TurnRadius, Is.LessThan(AircraftDefs.Truck.TurnRadius));
        }
    }

    public class FlightModelTests
    {
        private static AircraftDef Frictionless() => new AircraftDef
        {
            Type = AircraftType.Fighter, Name = "test", CruiseSpeed = 300, BurnerSpeed = 300, CruiseThrust = 0, BurnerThrust = 0,
            CornerSpeed = 170, MaxTurnRate = 20, RollRate = 200, StallSpeed = 50, TurnBleed = 0, Health = 100,
        };

        private static Aircraft Level(AircraftDef def, float speed) => new Aircraft(0, 0, def)
        {
            Position = new Vector3(0, 5000, 0),
            Rotation = SimMath.LookRotation(SimMath.Forward, SimMath.Up),
            Speed = speed,
        };

        [Test]
        public void EnergyIsConservedInClimbsAndDives()
        {
            var a = new Aircraft(0, 0, Frictionless())
            {
                Position = new Vector3(0, 5000, 0),
                Rotation = SimMath.LookRotation(Vector3.Normalize(new Vector3(0, -0.5f, 1)), SimMath.Up),
                Speed = 200,
            };
            float e0 = a.EnergyHeight;
            var c = new ControlInput { Engine = EngineState.Cruise };
            for (int i = 0; i < 600; i++) FlightModel.Step(a, c, SimConfig.Dt); // 10 s dive
            Assert.That(a.Speed, Is.GreaterThan(230), "diving trades altitude for speed");
            Assert.That(a.EnergyHeight, Is.EqualTo(e0).Within(e0 * 0.005f));

            a.Rotation = SimMath.LookRotation(Vector3.Normalize(new Vector3(0, 0.6f, 1)), SimMath.Up);
            for (int i = 0; i < 300; i++) FlightModel.Step(a, c, SimConfig.Dt); // 5 s zoom climb
            Assert.That(a.EnergyHeight, Is.EqualTo(e0).Within(e0 * 0.005f));
        }

        [Test]
        public void TurnRatePeaksAtCornerSpeed([ValueSource(typeof(AircraftDefs), nameof(AircraftDefs.All))] AircraftDef def)
        {
            float atCorner = FlightModel.MaxTurnRate(def, def.CornerSpeed);
            Assert.That(FlightModel.MaxTurnRate(def, def.CornerSpeed * 0.6f), Is.LessThan(atCorner));
            Assert.That(FlightModel.MaxTurnRate(def, def.CornerSpeed * 1.6f), Is.LessThan(atCorner));
            Assert.That(atCorner * SimMath.Rad2Deg, Is.EqualTo(def.MaxTurnRate).Within(0.01f));
        }

        [Test]
        public void LevelCruiseSettlesAtCruiseSpeed([ValueSource(typeof(AircraftDefs), nameof(AircraftDefs.All))] AircraftDef def)
        {
            var a = Level(def, def.CruiseSpeed * 0.7f);
            var c = new ControlInput { Engine = EngineState.Cruise };
            for (int i = 0; i < 60 * 120; i++) FlightModel.Step(a, c, SimConfig.Dt);
            Assert.That(a.Speed, Is.EqualTo(def.CruiseSpeed).Within(def.CruiseSpeed * 0.01f));
            Assert.That(a.Altitude, Is.EqualTo(5000f).Within(1f), "level stays level");
        }

        [Test]
        public void LevelBurnerSettlesAtBurnerSpeed([ValueSource(typeof(AircraftDefs), nameof(AircraftDefs.All))] AircraftDef def)
        {
            var a = Level(def, def.CruiseSpeed);
            var c = new ControlInput { Engine = EngineState.Burner };
            for (int i = 0; i < 60 * 60; i++) FlightModel.Step(a, c, SimConfig.Dt);
            Assert.That(a.Engine, Is.EqualTo(EngineState.Burner));
            Assert.That(a.Fuel, Is.GreaterThan(0f), "test must finish before the tank runs dry");
            Assert.That(a.Speed, Is.EqualTo(def.BurnerSpeed).Within(def.BurnerSpeed * 0.01f));
        }

        private static float SecondsUntilEmpty(AircraftDef def, EngineState engine)
        {
            var a = Level(def, def.CruiseSpeed);
            var c = new ControlInput { Engine = engine };
            int ticks = 0;
            while (a.Fuel > 0f && ticks < 60 * 3000) { FlightModel.Step(a, c, SimConfig.Dt); ticks++; }
            return ticks * SimConfig.Dt;
        }

        [Test]
        public void CruiseEnduranceIsTenMinutesForEveryJet([ValueSource(typeof(AircraftDefs), nameof(AircraftDefs.All))] AircraftDef def)
        {
            Assert.That(SecondsUntilEmpty(def, EngineState.Cruise), Is.EqualTo(600f).Within(15f));
        }

        [Test]
        public void BurnerEnduranceIsFarShorterThanCruise([ValueSource(typeof(AircraftDefs), nameof(AircraftDefs.All))] AircraftDef def)
        {
            float cruise = SecondsUntilEmpty(def, EngineState.Cruise);
            float burner = SecondsUntilEmpty(def, EngineState.Burner);
            Assert.That(burner, Is.LessThan(cruise * 0.3f));
            Assert.That(burner, Is.GreaterThan(30f), "still long enough to be useful");
        }

        [Test]
        public void FlameoutKillsThrustAndBurner()
        {
            var w = new World(1);
            var pilot = new FixedPilot { Input = new ControlInput { Engine = EngineState.Burner } };
            var a = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, 0), SimMath.Forward, 230, pilot);
            T.Park(w, 1);
            a.Fuel = 0.05f; // less than one tick of burner
            w.Tick(SimConfig.Dt);
            Assert.That(T.Saw(w, SimEventType.Flameout), Is.True);
            Assert.That(a.Fuel, Is.EqualTo(0f));

            float v0 = a.Speed;
            for (int i = 0; i < 600; i++)
            {
                w.Tick(SimConfig.Dt);
                Assert.That(a.Engine, Is.Not.EqualTo(EngineState.Burner), "burner is refused without fuel");
                Assert.That(FlightModel.Thrust(a), Is.EqualTo(0f));
            }
            Assert.That(a.Speed, Is.LessThan(v0 * 0.7f), "an empty jet only decays");
            Assert.That(w.Events.Count(e => e.Type == SimEventType.Flameout), Is.EqualTo(1), "flameout is announced once");
        }
    }

    public class LockTests
    {
        private static (World w, Aircraft shooter, Aircraft target) Setup(float bearing, float dist, EngineState targetEngine = EngineState.Cruise)
        {
            var w = new World(1);
            var shooter = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var target = T.Jet(w, AircraftType.Fighter, 1, T.At(bearing, dist), SimMath.Forward);
            target.Input.Engine = targetEngine;
            return (w, shooter, target);
        }

        private static int TicksToFullLock(EngineState targetEngine)
        {
            var (w, shooter, _) = Setup(0, 3000, targetEngine);
            for (int i = 1; i < 60 * 30; i++)
            {
                w.Tick(SimConfig.Dt);
                if (shooter.LockProgress >= 1f) return i;
            }
            return int.MaxValue;
        }

        [Test]
        public void LockFillsFasterOnABurnerTarget()
        {
            int cruise = TicksToFullLock(EngineState.Cruise);
            int burner = TicksToFullLock(EngineState.Burner);
            Assert.That(cruise, Is.LessThan(int.MaxValue), "a cruising target does get locked");
            Assert.That(burner, Is.LessThan(cruise));
        }

        [Test]
        public void LockRateIsHigherOnABurnerTarget()
        {
            var (_, shooter, target) = Setup(0, 3000);
            float cruise = World.LockRate(shooter, target);
            target.Engine = EngineState.Burner;
            Assert.That(World.LockRate(shooter, target), Is.GreaterThan(cruise));
            target.Engine = EngineState.Brake;
            Assert.That(World.LockRate(shooter, target), Is.LessThan(cruise));
        }

        [Test]
        public void LockDrainsWithinDrainTimeWhenTargetLeavesTheCone()
        {
            var (w, shooter, target) = Setup(0, 3000);
            T.Park(w, 1);
            T.Run(w, 10);
            Assert.That(shooter.LockProgress, Is.EqualTo(1f), "full lock first");
            Assert.That(shooter.LockTargetId, Is.EqualTo(target.Id));

            target.Position = T.At(90, 3000); // abeam, far outside the cone
            T.Run(w, SimConfig.LockDrainTime * 0.5f);
            Assert.That(shooter.LockProgress, Is.GreaterThan(0f).And.LessThan(1f), "draining, not instant");
            T.Run(w, SimConfig.LockDrainTime * 0.5f + 2 * SimConfig.Dt);
            Assert.That(shooter.LockProgress, Is.EqualTo(0f));
            Assert.That(shooter.LockTargetId, Is.EqualTo(-1));
        }

        [Test]
        public void LockIsStickyToTheCurrentTarget()
        {
            var (w, shooter, a) = Setup(15, 3000);
            T.Park(w, 1);
            T.Run(w, 20);
            Assert.That(shooter.LockTargetId, Is.EqualTo(a.Id));
            Assert.That(shooter.LockProgress, Is.EqualTo(1f));

            // A second enemy arrives dead ahead, closer to the nose and closer in.
            var b = T.Jet(w, AircraftType.Fighter, 1, T.At(0, 2000), SimMath.Forward);
            T.Run(w, 2);
            Assert.That(shooter.LockTargetId, Is.EqualTo(a.Id), "keeps the locked target while it stays in the cone");
            Assert.That(shooter.LockProgress, Is.EqualTo(1f));
            Assert.That(b.Alive, Is.True);
        }

        [Test]
        public void MissileRefusedInsideMinLaunchRange()
        {
            var (w, shooter, target) = Setup(0, WeaponDefs.Missile.MinLaunchRange - 100f);
            shooter.LockTargetId = target.Id;
            shooter.LockProgress = 1f;
            int before = shooter.Missiles;
            Assert.That(w.ShotBlocker(shooter), Is.Not.Null);
            Assert.That(w.TryFireMissile(shooter), Is.False);
            Assert.That(shooter.Missiles, Is.EqualTo(before));
            Assert.That(w.Missiles, Is.Empty);
        }

        [Test]
        public void MissileRefusedWithoutFullLock()
        {
            var (w, shooter, target) = Setup(0, 3000);
            shooter.LockTargetId = target.Id;
            shooter.LockProgress = 0.9f;
            Assert.That(w.TryFireMissile(shooter), Is.False);
            Assert.That(shooter.Missiles, Is.EqualTo(shooter.Def.Missiles));

            shooter.LockProgress = 1f;
            Assert.That(w.ShotBlocker(shooter), Is.Null, "positive control: a full lock at 3 km may fire");
            Assert.That(w.TryFireMissile(shooter), Is.True);
            Assert.That(shooter.Missiles, Is.EqualTo(shooter.Def.Missiles - 1));
        }

        [Test]
        public void MissileRefusedWithNoLockAtAll()
        {
            var (w, shooter, _) = Setup(0, 3000);
            Assert.That(shooter.LockTargetId, Is.EqualTo(-1));
            Assert.That(w.TryFireMissile(shooter), Is.False);
        }

        [Test]
        public void LockRestartsAtLockAfterShot()
        {
            var (w, shooter, target) = Setup(0, 3000);
            shooter.LockTargetId = target.Id;
            shooter.LockProgress = 1f;
            Assert.That(w.TryFireMissile(shooter), Is.True);
            Assert.That(shooter.LockProgress, Is.EqualTo(SimConfig.LockAfterShot).Within(1e-5f));
            Assert.That(shooter.LockTargetId, Is.EqualTo(target.Id), "still on the same target");
            Assert.That(w.ShotBlocker(shooter), Is.Not.Null, "has to re-fill before the next shot");
        }
    }

    public class MissileTests
    {
        private static (World w, Aircraft shooter, Aircraft target) Launch(Vector3 targetHeading, EngineState targetEngine, AircraftType targetType, float targetSpeed)
        {
            var w = new World(7);
            var shooter = T.Jet(w, AircraftType.Truck, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var target = T.Jet(w, targetType, 1, new Vector3(0, 6000, 4000), targetHeading, targetSpeed);
            target.Input.Engine = targetEngine;
            w.Tick(SimConfig.Dt);
            shooter.LockTargetId = target.Id;
            shooter.LockProgress = 1f;
            Assert.That(w.TryFireMissile(shooter), Is.True, "launch");
            return (w, shooter, target);
        }

        [TestCase(AircraftType.Interceptor)]
        [TestCase(AircraftType.Fighter)]
        [TestCase(AircraftType.Truck)]
        public void MissileHitsABurnerTargetFlyingAwayFrom4km(AircraftType targetType)
        {
            var def = AircraftDefs.Get(targetType);
            var (w, _, target) = Launch(SimMath.Forward, EngineState.Burner, targetType, def.BurnerSpeed);
            T.Run(w, 40);
            Assert.That(target.Alive, Is.False, $"{def.Name} on the burner should be caught from behind at 4 km");
        }

        [Test]
        public void MissileHitsAHeadOnTarget()
        {
            var (w, _, target) = Launch(-SimMath.Forward, EngineState.Cruise, AircraftType.Fighter, AircraftDefs.Fighter.CruiseSpeed);
            T.Run(w, 20);
            Assert.That(target.Alive, Is.False);
            Assert.That(T.Saw(w, SimEventType.MissileHit), Is.True);
        }
    }

    public class CountermeasureTests
    {
        private static (World w, Aircraft me, FixedPilot pilot) Setup(bool pull, EngineState engine, float missileDistance, int countermeasures = 5, bool withMissile = true)
        {
            var w = new World(1);
            var shooter = T.Park(w, 0);
            var pilot = new FixedPilot { Input = new ControlInput { Pitch = pull ? 1f : 0f, Engine = engine } };
            var me = T.Jet(w, AircraftType.Fighter, 1, new Vector3(0, 6000, 0), SimMath.Forward, AircraftDefs.Fighter.CornerSpeed, pilot);
            me.Countermeasures = countermeasures;
            T.Run(w, 0.4f); // settle into the manoeuvre so the turn rate is established

            if (withMissile)
            {
                var m = new Missile
                {
                    Id = 900, Def = WeaponDefs.Missile, ShooterId = shooter.Id, Team = 0, TargetId = me.Id,
                    Position = me.Position - me.Forward * missileDistance, Direction = me.Forward, Speed = 500f,
                };
                m.PrevPosition = m.Position;
                w.Missiles.Add(m);
            }
            w.Events.Clear();
            return (w, me, pilot);
        }

        private static void Pop(World w, FixedPilot pilot)
        {
            pilot.PopCm = true;
            w.Tick(SimConfig.Dt);
        }

        private const float CloseEnough = 600f; // well inside CmWindow at this closing speed

        [Test]
        public void WorksWhenBreakingHardOffBurnerInsideTheWindow()
        {
            var (w, me, pilot) = Setup(true, EngineState.Cruise, CloseEnough);
            var m = w.Missiles[0];
            Assert.That(m.TimeToImpact(me), Is.LessThan(SimConfig.CmWindow), "test setup");
            Assert.That(me.BreakingHard, Is.True, "test setup");
            int cms = me.Countermeasures;
            Pop(w, pilot);
            Assert.That(m.Tracking, Is.False);
            Assert.That(T.Saw(w, SimEventType.Countermeasure), Is.True);
            Assert.That(T.Saw(w, SimEventType.CountermeasureWasted), Is.False);
            Assert.That(me.Countermeasures, Is.EqualTo(cms - 1));
        }

        [Test]
        public void MissileLosesTheTargetAfterBeingFooled()
        {
            var (w, me, pilot) = Setup(true, EngineState.Cruise, CloseEnough);
            Pop(w, pilot);
            T.Run(w, 6);
            Assert.That(me.Alive, Is.True);
            Assert.That(me.Health, Is.EqualTo(me.Def.Health));
        }

        [Test]
        public void WastedOnTheBurnerWithReason()
        {
            var (w, me, pilot) = Setup(true, EngineState.Burner, CloseEnough);
            Assert.That(me.Engine, Is.EqualTo(EngineState.Burner));
            Pop(w, pilot);
            Assert.That(w.Missiles[0].Tracking, Is.True);
            Assert.That(T.Saw(w, SimEventType.CountermeasureWasted, "BURNER ON"), Is.True);
        }

        [Test]
        public void WastedWhenNotTurningHardWithReason()
        {
            var (w, me, pilot) = Setup(false, EngineState.Cruise, CloseEnough);
            Assert.That(me.BreakingHard, Is.False);
            Pop(w, pilot);
            Assert.That(w.Missiles[0].Tracking, Is.True);
            Assert.That(T.Saw(w, SimEventType.CountermeasureWasted, "TURN HARDER"), Is.True);
        }

        [Test]
        public void WastedOutsideTheWindowWithReason()
        {
            var (w, me, pilot) = Setup(true, EngineState.Cruise, 2500f);
            Assert.That(w.Missiles[0].TimeToImpact(me), Is.GreaterThan(SimConfig.CmWindow), "test setup");
            Assert.That(me.BreakingHard, Is.True, "test setup");
            Pop(w, pilot);
            Assert.That(w.Missiles[0].Tracking, Is.True);
            Assert.That(T.Saw(w, SimEventType.CountermeasureWasted, "TOO EARLY"), Is.True);
        }

        [Test]
        public void EmptyCountermeasuresReportEmpty()
        {
            var (w, me, pilot) = Setup(true, EngineState.Cruise, CloseEnough, countermeasures: 0);
            Pop(w, pilot);
            Assert.That(T.Saw(w, SimEventType.CountermeasureEmpty), Is.True);
            Assert.That(w.Missiles[0].Tracking, Is.True, "nothing was released");
            Assert.That(me.Countermeasures, Is.EqualTo(0));
        }

        [Test]
        public void PoppingWithNoMissileInTheAirIsNotWasted()
        {
            var (w, me, pilot) = Setup(false, EngineState.Cruise, 0f, withMissile: false);
            int cms = me.Countermeasures;
            Pop(w, pilot);
            Assert.That(T.Saw(w, SimEventType.CountermeasureWasted), Is.False);
            Assert.That(T.Saw(w, SimEventType.Countermeasure), Is.True);
            Assert.That(me.Countermeasures, Is.EqualTo(cms - 1));
        }
    }

    public class GunTests
    {
        [Test]
        public void GunOverheatsAndResumes()
        {
            var w = new World(1);
            var pilot = new FixedPilot { Input = new ControlInput { FireGun = true } };
            var a = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, 0), SimMath.Forward, 230, pilot);
            T.Park(w, 1);
            var g = WeaponDefs.Gun;

            T.Run(w, g.SecondsToOverheat * 0.5f);
            Assert.That(a.GunOverheated, Is.False);
            Assert.That(w.Bullets, Is.Not.Empty, "firing");

            T.Run(w, g.SecondsToOverheat * 0.5f + 0.5f);
            Assert.That(a.GunOverheated, Is.True);

            w.Bullets.Clear();
            w.Tick(SimConfig.Dt);
            Assert.That(a.GunOverheated, Is.True);
            Assert.That(w.Bullets, Is.Empty, "an overheated gun does not fire even with the trigger held");

            pilot.Input.FireGun = false;
            T.Run(w, g.SecondsToCool + 0.5f);
            Assert.That(a.GunOverheated, Is.False);
            Assert.That(a.GunHeat, Is.LessThanOrEqualTo(g.ResumeHeat));

            pilot.Input.FireGun = true;
            T.Run(w, 0.3f);
            Assert.That(w.Bullets, Is.Not.Empty, "fires again after cooling");
        }

        private static float DamageFromBullet(Vector3 bulletDirection)
        {
            var w = new World(1);
            T.Park(w, 0);
            var target = T.Jet(w, AircraftType.Fighter, 1, new Vector3(0, 6000, 0), SimMath.Forward, 230);
            w.Bullets.Add(new Bullet
            {
                Position = target.Position, PrevPosition = target.Position,
                Velocity = bulletDirection * WeaponDefs.Gun.MuzzleSpeed, OwnerId = 99, Team = 0,
            });
            w.Tick(SimConfig.Dt);
            Assert.That(T.Saw(w, SimEventType.GunHit), Is.True, "the bullet connected");
            return target.Def.Health - target.Health;
        }

        [Test]
        public void HeadOnGunHitsHurtLessThanTailHits()
        {
            float tail = DamageFromBullet(SimMath.Forward);   // shot from behind: same direction as the target flies
            float headOn = DamageFromBullet(-SimMath.Forward); // shot from ahead
            Assert.That(headOn, Is.GreaterThan(0f));
            Assert.That(headOn, Is.LessThan(tail));
            Assert.That(tail, Is.EqualTo(WeaponDefs.Gun.Damage).Within(0.01f), "a tail hit does full damage");
        }
    }

    public class SensorTests
    {
        private static (Aircraft obs, Aircraft tgt) Pair(Vector3 targetPos)
        {
            var w = new World(1);
            var obs = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var tgt = T.Jet(w, AircraftType.Fighter, 1, targetPos, SimMath.Forward);
            return (obs, tgt);
        }

        [Test]
        public void VisualRangeIsAllRound()
        {
            var (obs, tgt) = Pair(T.At(180, SimConfig.VisualRange - 100f));
            Assert.That(Sensors.Sees(obs, tgt), Is.True, "directly behind but close");
            (obs, tgt) = Pair(T.At(180, SimConfig.VisualRange + 100f));
            Assert.That(Sensors.Sees(obs, tgt), Is.False, "directly behind and beyond visual range");
        }

        [Test]
        public void RadarRangeAhead()
        {
            var (obs, tgt) = Pair(T.At(0, SimConfig.RadarRange - 100f));
            Assert.That(Sensors.Sees(obs, tgt), Is.True);
            (obs, tgt) = Pair(T.At(0, SimConfig.RadarRange + 100f));
            Assert.That(Sensors.Sees(obs, tgt), Is.False);
        }

        [Test]
        public void RadarConeHasAnEdge()
        {
            float d = SimConfig.VisualRange * 2f;
            var (obs, tgt) = Pair(T.At(SimConfig.RadarHalfAngle - 5f, d));
            Assert.That(Sensors.Sees(obs, tgt), Is.True, "inside the cone");
            (obs, tgt) = Pair(T.At(-(SimConfig.RadarHalfAngle - 5f), d));
            Assert.That(Sensors.Sees(obs, tgt), Is.True, "inside the cone, other side");
            (obs, tgt) = Pair(T.At(SimConfig.RadarHalfAngle + 5f, d));
            Assert.That(Sensors.Sees(obs, tgt), Is.False, "outside the cone");
            (obs, tgt) = Pair(T.At(180, d));
            Assert.That(Sensors.Sees(obs, tgt), Is.False, "behind");
        }

        [Test]
        public void ContactsAreSharedWithTheTeam()
        {
            var w = new World(1);
            var a = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var b = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, -1000), -SimMath.Forward); // looking away
            var enemy = T.Jet(w, AircraftType.Fighter, 1, T.At(0, 12000), -SimMath.Forward);
            Sensors.Update(w);
            Assert.That(a.OwnContacts, Does.Contain(enemy.Id));
            Assert.That(b.OwnContacts, Does.Not.Contain(enemy.Id), "b cannot see it itself");
            Assert.That(b.KnownContacts, Does.Contain(enemy.Id), "but a shares it");
        }

        [Test]
        public void ADeadWingmanSharesNothing()
        {
            var w = new World(1);
            var a = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var b = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, -1000), -SimMath.Forward);
            var enemy = T.Jet(w, AircraftType.Fighter, 1, T.At(0, 12000), -SimMath.Forward);
            a.Alive = false;
            Sensors.Update(w);
            Assert.That(b.KnownContacts, Does.Not.Contain(enemy.Id));
        }

        [Test]
        public void SweepHidesLowJetsAndGivesHeading()
        {
            var w = new World(1);
            T.Park(w, 0);
            var high = T.Jet(w, AircraftType.Fighter, 1, new Vector3(1000, 4000, 2000), SimMath.Right);
            var low = T.Jet(w, AircraftType.Fighter, 1, new Vector3(-1000, SimConfig.SweepFloor * 0.5f, 2000), SimMath.Right);
            w.Tick(SimConfig.Dt);
            Assert.That(T.Saw(w, SimEventType.Sweep), Is.True);

            var blips = w.Sweep[0];
            Assert.That(blips.ContainsKey(low.Id), Is.False, "below the sweep floor");
            Assert.That(blips.ContainsKey(high.Id), Is.True);
            var blip = blips[high.Id];
            Assert.That(blip.Position.Y, Is.EqualTo(0f), "no altitude on the ground radar");
            Assert.That(blip.Heading.X, Is.GreaterThan(0.99f), "gives the heading");
            Assert.That(w.Sweep[1].ContainsKey(high.Id), Is.False, "blips are only for the enemy team");
        }
    }

    public class OrderTests
    {
        private static void RunWithMinimum(World w, float seconds, Func<float> measure, out float min)
        {
            min = float.MaxValue;
            int n = (int)(seconds * SimConfig.TickRate);
            for (int i = 0; i < n && w.State == MatchState.Running; i++)
            {
                w.Tick(SimConfig.Dt);
                min = Math.Min(min, measure());
            }
        }

        [TestCase(6000f)]
        [TestCase(1500f)]
        public void MoveToReachesThePointAndAltitude(float altitude)
        {
            var w = new World(3);
            T.Park(w, 1);
            var a = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 4000, 0), SimMath.Forward, -1f, new BotBrain(1));
            var point = new Vector3(8000, 0, 10000);
            a.Order = Order.MoveTo(point, altitude);

            RunWithMinimum(w, 150, () => SimMath.Flat(a.Position - point).Length(), out float closest);
            Assert.That(a.Alive, Is.True);
            Assert.That(closest, Is.LessThan(3000f), "gets to the point");
            Assert.That(a.Altitude, Is.EqualTo(altitude).Within(300f), "and to the altitude");
            Assert.That(SimMath.Flat(a.Position - point).Length(), Is.LessThan(6000f), "then stays around it");
        }

        [Test]
        public void FollowEndsUpNearTheLeader()
        {
            var w = new World(3);
            T.Park(w, 1);
            var leader = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, -20000), SimMath.Forward);
            var follower = T.Jet(w, AircraftType.Interceptor, 0, new Vector3(-2000, 6000, -23000), SimMath.Forward, -1f, new BotBrain(2));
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
            var leader = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, -20000), SimMath.Forward);
            var follower = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, -21000), SimMath.Forward, -1f, new BotBrain(2));
            follower.Order = Order.Follow(leader.Id);
            T.Run(w, 1);
            Assert.That(follower.Order.Kind, Is.EqualTo(OrderKind.Follow));

            leader.Alive = false;
            T.Run(w, 0.1f);
            Assert.That(follower.Order.Kind, Is.EqualTo(OrderKind.None));
        }

        [Test]
        public void PlayerAutopilotNeverBurnsUnlessBurnerHeld()
        {
            var w = new World(3);
            T.Park(w, 1);
            var leader = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, 5000), SimMath.Forward);
            var pilot = new MouseAimPilot { FollowOrder = true };
            var me = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 6000, 0), SimMath.Forward, -1f, pilot);
            me.IsPlayer = true;
            me.Order = Order.Follow(leader.Id);

            OrderPilot.Fly(w, me, out var wanted);
            Assert.That(wanted, Is.EqualTo(EngineState.Burner), "test setup: the order itself would burn to catch up");

            for (int i = 0; i < 300; i++)
            {
                w.Tick(SimConfig.Dt);
                Assert.That(me.Engine, Is.Not.EqualTo(EngineState.Burner), $"tick {i}");
            }

            pilot.BurnerHeld = true;
            w.Tick(SimConfig.Dt);
            Assert.That(me.Engine, Is.EqualTo(EngineState.Burner), "the player can still light it by hand");
        }
    }

    public class MatchTests
    {
        [Test]
        public void EliminationEndsTheMatch()
        {
            var w = new World(1);
            var a = T.Jet(w, AircraftType.Fighter, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200);
            var b = T.Jet(w, AircraftType.Fighter, 1, new Vector3(0, 50, 5000), Vector3.Normalize(new Vector3(0, -1, -1)), 200); // dive into the ground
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
            var a = T.Jet(w, AircraftType.Fighter, 0, new Vector3(-3000, 50, 0), dive, 200);
            var b = T.Jet(w, AircraftType.Fighter, 1, new Vector3(3000, 50, 0), dive, 200);
            T.Run(w, 10);
            Assert.That(a.Alive || b.Alive, Is.False);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            Assert.That(w.Winner, Is.EqualTo(-1));
            Assert.That(T.Saw(w, SimEventType.MatchOver, "Draw"), Is.True);
        }

        [Test]
        public void BotMatchRunsToCompletionDeterministically()
        {
            (int winner, int tenths, int kills, int events) Play(int seed)
            {
                var types = new[] { AircraftType.Interceptor, AircraftType.Fighter, AircraftType.Truck };
                var w = World.CreateMatch(types, types, seed);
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
