using System;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>A pilot that holds fixed stick inputs.</summary>
    internal sealed class FixedPilot : IPilot
    {
        public ControlInput Input;
        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            var keep = input;
            input = Input;
            input.HasTargetRequest = false;
            if (!Input.HasTargetRequest) input.TargetRequest = keep.TargetRequest;
        }
    }

    /// <summary>Flies straight and level along a fixed heading (used as a missile target).</summary>
    internal sealed class HeadingPilot : IPilot
    {
        public Vector3 Heading;
        public float Throttle = 1f;
        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            Autopilot.SteerToward(self, Heading, ref input);
            input.Throttle = Throttle;
        }
    }

    public class MathTests
    {
        [Test]
        public void RotationConventionsMatchUnity()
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
            // Rolled 90° right, pulling "up" should turn the plane to the right.
            var w = new World(1);
            var a = w.Spawn(AircraftType.Dogfighter, 0, new Vector3(0, 5000, 0), SimMath.Forward, 170, null);
            a.Rotation = SimMath.RotateLocal(a.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -MathF.PI / 2));
            Assert.That(a.Up.X, Is.GreaterThan(0.99f), "rolled right: canopy points right");
            var c = new ControlInput { Pitch = 1, Throttle = 1 };
            for (int i = 0; i < 60; i++) FlightModel.Step(a, c, SimConfig.Dt);
            Assert.That(a.Forward.X, Is.GreaterThan(0.2f));
        }

        [Test]
        public void LeadPointHitsMovingTarget()
        {
            var shooter = Vector3.Zero;
            var target = new Vector3(0, 0, 1000);
            var tv = new Vector3(200, 0, 0);
            var lead = SimMath.LeadPoint(shooter, Vector3.Zero, target, tv, 1000);
            float t = lead.Length() / 1000f;
            Assert.That(Vector3.Distance(target + tv * t, lead), Is.LessThan(1f));
        }
    }

    public class FlightModelTests
    {
        private static AircraftDef Frictionless() => new AircraftDef
        {
            Type = AircraftType.Dogfighter, Name = "test", MaxSpeed = 300, Thrust = 0, CornerSpeed = 170,
            MaxTurnRate = 20, RollRate = 200, StallSpeed = 50, TurnBleed = 0, Health = 100,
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
            var c = new ControlInput { Throttle = 0 };
            for (int i = 0; i < 600; i++) FlightModel.Step(a, c, SimConfig.Dt); // 10 s dive
            Assert.That(a.Speed, Is.GreaterThan(240), "diving trades altitude for speed");
            Assert.That(a.EnergyHeight, Is.EqualTo(e0).Within(e0 * 0.005f));

            a.Rotation = SimMath.LookRotation(Vector3.Normalize(new Vector3(0, 0.6f, 1)), SimMath.Up);
            for (int i = 0; i < 300; i++) FlightModel.Step(a, c, SimConfig.Dt); // 5 s zoom climb
            Assert.That(a.EnergyHeight, Is.EqualTo(e0).Within(e0 * 0.005f));
        }

        [Test]
        public void TurnRatePeaksAtCornerSpeed()
        {
            var def = AircraftDefs.Dogfighter;
            float atCorner = FlightModel.MaxTurnRate(def, def.CornerSpeed);
            Assert.That(FlightModel.MaxTurnRate(def, def.CornerSpeed * 0.6f), Is.LessThan(atCorner));
            Assert.That(FlightModel.MaxTurnRate(def, def.CornerSpeed * 1.6f), Is.LessThan(atCorner));
            Assert.That(atCorner * SimMath.Rad2Deg, Is.EqualTo(def.MaxTurnRate).Within(0.01f));
        }

        [Test]
        public void LevelFlightReachesTopSpeed()
        {
            var w = new World(1);
            var a = w.Spawn(AircraftType.Interceptor, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200, null);
            var c = new ControlInput { Throttle = 1 };
            for (int i = 0; i < 60 * 120; i++) FlightModel.Step(a, c, SimConfig.Dt);
            Assert.That(a.Speed, Is.EqualTo(a.Def.MaxSpeed).Within(5f));
        }

        [Test]
        public void DogfighterSustainsTurnBetterThanInterceptor()
        {
            float SpeedAfterTurning(AircraftType type)
            {
                var w = new World(1);
                var def = AircraftDefs.Get(type);
                var a = w.Spawn(type, 0, new Vector3(0, 5000, 0), SimMath.Forward, def.CornerSpeed, null);
                a.Rotation = SimMath.RotateLocal(a.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -1.2f));
                var c = new ControlInput { Pitch = 1, Throttle = 1 };
                for (int i = 0; i < 60 * 8; i++) FlightModel.Step(a, c, SimConfig.Dt);
                return a.Speed / def.CornerSpeed;
            }
            Assert.That(SpeedAfterTurning(AircraftType.Dogfighter), Is.GreaterThan(SpeedAfterTurning(AircraftType.Interceptor)));
        }
    }

    public class SensorTests
    {
        private static World TwoPlanes(AircraftType observer, AircraftType target, float distance, out Aircraft obs, out Aircraft tgt)
        {
            var w = new World(1);
            obs = w.Spawn(observer, 0, new Vector3(0, 6000, 0), SimMath.Forward, 250, null);
            // Target flies straight at the observer so it is never in the notch.
            tgt = w.Spawn(target, 1, new Vector3(0, 6000, distance), -SimMath.Forward, 250, null);
            Sensors.Update(w);
            return w;
        }

        [Test]
        public void StealthIsOnlySeenAtAQuarterRange()
        {
            float r = AircraftDefs.MissileTruck.RadarRange * AircraftDefs.Stealth.Signature;
            TwoPlanes(AircraftType.MissileTruck, AircraftType.Stealth, r + 500, out var truck, out var st);
            Assert.That(truck.RadarContacts.Contains(st.Id), Is.False);
            TwoPlanes(AircraftType.MissileTruck, AircraftType.Stealth, r - 500, out truck, out st);
            Assert.That(truck.RadarContacts.Contains(st.Id), Is.True);
        }

        [Test]
        public void AwacsSeesStealthFurther()
        {
            float d = 10000f; // well outside the truck's 4.5 km burn-through
            TwoPlanes(AircraftType.Awacs, AircraftType.Stealth, d, out var awacs, out var st);
            Assert.That(awacs.RadarContacts.Contains(st.Id), Is.True);
            TwoPlanes(AircraftType.MissileTruck, AircraftType.Stealth, d, out var truck, out st);
            Assert.That(truck.RadarContacts.Contains(st.Id), Is.False);
        }

        [Test]
        public void NotchedTargetDisappearsFromRadar()
        {
            var w = TwoPlanes(AircraftType.MissileTruck, AircraftType.Interceptor, 10000, out var truck, out var tgt);
            Assert.That(truck.RadarContacts.Contains(tgt.Id), Is.True);
            tgt.Rotation = SimMath.LookRotation(SimMath.Right, SimMath.Up); // beam
            Sensors.Update(w);
            Assert.That(truck.RadarContacts.Contains(tgt.Id), Is.False);
        }

        [Test]
        public void DatalinkSharesContactsOnlyWhileAwacsAlive()
        {
            var w = new World(1);
            var awacs = w.Spawn(AircraftType.Awacs, 0, new Vector3(0, 8000, -10000), SimMath.Forward, 150, null);
            // Fighter faces away from the enemy, so it can't see it on its own radar.
            var fighter = w.Spawn(AircraftType.Dogfighter, 0, new Vector3(0, 6000, 0), -SimMath.Forward, 200, null);
            var enemy = w.Spawn(AircraftType.MissileTruck, 1, new Vector3(0, 6000, 12000), -SimMath.Forward, 250, null);
            Sensors.Update(w);
            Assert.That(fighter.OwnContacts.Contains(enemy.Id), Is.False);
            Assert.That(fighter.KnownContacts.Contains(enemy.Id), Is.True, "AWACS shares the picture");

            awacs.Alive = false;
            Sensors.Update(w);
            Assert.That(fighter.KnownContacts.Contains(enemy.Id), Is.False, "no AWACS, no datalink");
        }

        [Test]
        public void LpiRadarLockGivesNoWarning()
        {
            var w = TwoPlanes(AircraftType.Stealth, AircraftType.Dogfighter, 8000, out var st, out var dog);
            st.LockedTargetId = dog.Id;
            Sensors.Update(w);
            Assert.That(dog.LockedBy, Is.Empty);

            w = TwoPlanes(AircraftType.MissileTruck, AircraftType.Dogfighter, 8000, out var truck, out dog);
            truck.LockedTargetId = dog.Id;
            Sensors.Update(w);
            Assert.That(dog.LockedBy, Does.Contain(truck.Id));
        }
    }

    public class MissileTests
    {
        private static (World w, Aircraft shooter, Aircraft target) Setup(float distance, Vector3 targetHeading, float targetSpeed, AircraftType targetType = AircraftType.Interceptor)
        {
            var w = new World(7);
            var shooter = w.Spawn(AircraftType.MissileTruck, 0, new Vector3(0, 6000, 0), SimMath.Forward, 280, new HeadingPilot { Heading = SimMath.Forward });
            var target = w.Spawn(targetType, 1, new Vector3(0, 6000, distance), targetHeading, targetSpeed, new HeadingPilot { Heading = targetHeading });
            Sensors.Update(w);
            shooter.LockedTargetId = target.Id;
            Assert.That(w.TryFireMissile(shooter, MissileKind.Radar), Is.True, "launch");
            return (w, shooter, target);
        }

        private static void Run(World w, float seconds)
        {
            for (int i = 0; i < seconds * SimConfig.TickRate && w.State == MatchState.Running; i++) w.Tick(SimConfig.Dt);
        }

        [Test]
        public void HeadOnRadarShotKillsNonManeuveringTarget()
        {
            var (w, _, target) = Setup(12000, -SimMath.Forward, 250);
            Run(w, 40);
            Assert.That(target.Alive, Is.False);
        }

        [Test]
        public void DraggingTargetOutrunsMissile()
        {
            // Target already running away at the Interceptor's top speed: the missile's coast can't catch it.
            var (w, _, target) = Setup(9000, SimMath.Forward, 355);
            Run(w, 50);
            Assert.That(target.Alive, Is.True);
            Assert.That(w.Missiles, Is.Empty);
        }

        [Test]
        public void NotchingDefeatsActiveMissile()
        {
            var (w, _, target) = Setup(9000, -SimMath.Forward, 250);
            // Fly at the missile until it goes active, then beam it.
            var pilot = (HeadingPilot)target.Pilot;
            bool defeated = false;
            for (int i = 0; i < 60 * 40 && target.Alive; i++)
            {
                if (target.MissileWarning) pilot.Heading = SimMath.Right;
                w.Tick(SimConfig.Dt);
                foreach (var e in w.Events) if (e.Type == SimEventType.MissileDefeated && e.Text == "notched") defeated = true;
                w.Events.Clear();
            }
            Assert.That(defeated, Is.True);
            Assert.That(target.Alive, Is.True);
        }

        [Test]
        public void LosingSupportBeforePitbullSendsMissileToLastKnownPoint()
        {
            var (w, shooter, target) = Setup(14000, -SimMath.Forward, 250);
            var m = w.Missiles[0];
            // Shooter turns away immediately: the radar loses the target.
            ((HeadingPilot)shooter.Pilot).Heading = -SimMath.Forward;
            Run(w, 7);
            Assert.That(m.Supported, Is.False);
        }

        [Test]
        public void IrMissileNeedsTargetInCone()
        {
            var w = new World(3);
            var a = w.Spawn(AircraftType.Dogfighter, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200, null);
            var t = w.Spawn(AircraftType.Interceptor, 1, new Vector3(0, 5000, 2000), SimMath.Forward, 200, null);
            Sensors.Update(w);
            Assert.That(w.IrTarget(a), Is.SameAs(t), "dead ahead, from behind");
            t.Position = new Vector3(2000, 5000, 0); // 90° off the nose
            Assert.That(w.IrTarget(a), Is.Null);
        }
    }

    public class MatchTests
    {
        [Test]
        public void EliminationEndsTheMatch()
        {
            var w = new World(1);
            var a = w.Spawn(AircraftType.Dogfighter, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200, null);
            var b = w.Spawn(AircraftType.Dogfighter, 1, new Vector3(0, 50, 5000), -SimMath.Forward, 200, null);
            b.Rotation = SimMath.LookRotation(new Vector3(0, -1, -1), SimMath.Up); // dive into the ground
            for (int i = 0; i < 600 && w.State == MatchState.Running; i++) w.Tick(SimConfig.Dt);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            Assert.That(w.Winner, Is.EqualTo(0));
        }

        [Test]
        public void BotMatchRunsToCompletionDeterministically()
        {
            int Play(int seed)
            {
                var types = new[] { AircraftType.Dogfighter, AircraftType.MissileTruck, AircraftType.Stealth, AircraftType.Awacs };
                var w = World.CreateMatch(types, types, seed);
                while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
                return w.Winner * 100000 + (int)(w.Time * 10);
            }
            Assert.That(Play(42), Is.EqualTo(Play(42)));
        }
    }
}
