using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The stall coming on gradually (owner's ask, 2026-12-23).</summary>
    public class GradualStallTests
    {
        private static readonly PilotInput Limit = new PilotInput { Pitch = 1f, Throttle = 1f };
        private static readonly PilotInput Over = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true };

        private static FlightBody AtTheLimit(AircraftType type, float speed, float bank, bool atTheEdge = false)
        {
            var def = AircraftDefs.Get(type);
            var b = new FlightBody { StoresMass = 300f, Frame = def.Frame, Fbw = def.Fbw.Clone() };
            if (atTheEdge) b.Fbw.PullShare = b.Fbw.MaxAlpha / b.Frame.Lift.CriticalAngle;
            b.Reset(new Vector3(0, 4000f, 0), SimMath.Forward, speed);
            b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -bank * SimMath.Deg2Rad));
            b.Input = Limit;
            Fly(b, 1.5f);
            return b;
        }

        private static float Fly(FlightBody b, float seconds, Func<bool> until = null)
        {
            int n = (int)(seconds * FlightBody.StepRate);
            for (int i = 0; i < n; i++) { if (until != null && until()) return i * FlightBody.StepTime; b.Step(); }
            return seconds;
        }

        [Test]
        public void ThereIsASecondOfWarningPastTheLimit([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type,
            [Values(100f, 130f)] float speed, [Values(0f, 70f)] float bank)
        {
            var b = AtTheLimit(type, speed, bank);
            b.Input = Over;
            float to = Fly(b, 8f, () => b.InStall);
            TestContext.WriteLine($"{type} {speed} m/s bank {bank}: limiter off to stall {to:0.00} s");
            Assert.That(to, Is.InRange(1f, 2.5f), "time to feel it and let go, and still a stall");
        }

        [Test]
        public void LettingGoInTheDeepBuffetFliesOn([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(0f, 70f)] float bank)
        {
            var b = AtTheLimit(type, 120f, bank);
            b.Input = Over;
            Fly(b, 4f, () => b.PastLimit > 0.75f);
            Assert.That(b.InStall, Is.False);
            b.Input = Limit; // the limiter back on, still pulling
            float back = Fly(b, 3f, () => { Assert.That(b.InStall, Is.False); return b.PastLimit <= 0f; });
            Assert.That(back, Is.LessThan(0.8f));
        }

        /// <summary>The buffet shakes the picture, not the jet: past the limit the wings stay where the pilot put them
        /// (owner, 2026-12-24: of the rock that was here, "It's not fun").</summary>
        [Test]
        public void TheWingsDoNotRockInTheDeepBuffet([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(90f, 120f)] float speed)
        {
            var b = AtTheLimit(type, speed, 70f);
            b.Input = Over;
            float most = 0f, past = 0f;
            Fly(b, 4f, () =>
            {
                if (b.PastLimit > 0f && !b.InStall) { past += FlightBody.StepTime; most = Math.Max(most, Math.Abs(b.RollRate)); }
                return b.InStall;
            });
            Assert.That(past, Is.GreaterThan(1f));
            Assert.That(most * SimMath.Rad2Deg, Is.LessThan(3f), "deg/s of roll nobody asked for");
        }

        /// <summary>The band past the edge of the wing's lift (<see cref="FlyByWire.MaxAlpha"/>) points the nose but must not be a better
        /// turn than holding that edge. The normal pull stops short of it (owner, 2026-12-30), so it is set to the edge here.</summary>
        [Test]
        public void TheDeepBuffetIsNoFreeTurn([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            (float path, float speed) Turn(PilotInput input)
            {
                var b = AtTheLimit(type, 130f, 70f, atTheEdge: true);
                Vector3 v0 = Vector3.Normalize(b.Velocity);
                b.Input = input;
                Fly(b, 1.2f);
                Assert.That(b.InStall, Is.False);
                return (MathF.Acos(Vector3.Dot(v0, Vector3.Normalize(b.Velocity))) * SimMath.Rad2Deg, b.Speed);
            }
            var on = Turn(Limit);
            var off = Turn(Over);
            TestContext.WriteLine($"{type}: limiter {on.path:0.0}° at {on.speed:0} m/s, past it {off.path:0.0}° at {off.speed:0} m/s");
            // The radius jet's critical angle lies past its limiter, so there the path keeps up; it never pays more than a hair.
            Assert.That(off.path, Is.LessThan(on.path * (type == AircraftType.RadiusJet ? 1.03f : 1f)), "it points the nose, but the path turns no faster");
            Assert.That(off.speed, Is.LessThan(on.speed), "and the speed goes faster");
        }

        [Test]
        public void OnTheLimiterTheWingNeverLetsGo([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var b = AtTheLimit(type, 200f, 75f);
            Fly(b, 8f, () => { Assert.That(b.InStall, Is.False); Assert.That(b.PastLimit, Is.Zero); return false; });
            Assert.That(b.Separated, Is.LessThan(0.5f), "most of the flow still on the wing");
        }
    }
}
