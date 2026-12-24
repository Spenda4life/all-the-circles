using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The stall coming on gradually (<see cref="StallTuning"/>; owner's ask, 2026-12-23), against the stall as it was.</summary>
    [NonParallelizable]
    public class GradualStallTests
    {
        [TearDown] public void Back() => StallTuning.Gradual = 1f;

        private static readonly PilotInput Limit = new PilotInput { Pitch = 1f, Throttle = 1f };
        private static readonly PilotInput Over = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true };

        private static FlightBody AtTheLimit(AircraftType type, float speed, float bank, float gradual)
        {
            StallTuning.Gradual = gradual;
            var def = AircraftDefs.Get(type);
            var b = new FlightBody { StoresMass = 300f, Frame = def.Frame, Fbw = def.Fbw };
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
            float To(float gradual)
            {
                var b = AtTheLimit(type, speed, bank, gradual);
                b.Input = Over;
                return Fly(b, 8f, () => b.InStall);
            }
            float was = To(0f), now = To(1f);
            TestContext.WriteLine($"{type} {speed} m/s bank {bank}: limiter off to stall {was:0.00} s before, {now:0.00} s now");
            Assert.That(was, Is.LessThan(0.35f), "as it was: quicker than a pilot");
            Assert.That(now, Is.InRange(1f, 2.5f), "time to feel it and let go, and still a stall");
        }

        [Test]
        public void LettingGoInTheDeepBuffetFliesOn([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(0f, 70f)] float bank)
        {
            var b = AtTheLimit(type, 120f, bank, 1f);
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
            var b = AtTheLimit(type, speed, 70f, 1f);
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

        /// <summary>The band past the limit points the nose but must not be a better turn than the limiter's.</summary>
        [Test]
        public void TheDeepBuffetIsNoFreeTurn([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            (float path, float speed) Turn(PilotInput input)
            {
                var b = AtTheLimit(type, 130f, 70f, 1f);
                Vector3 v0 = Vector3.Normalize(b.Velocity);
                b.Input = input;
                Fly(b, 1.2f);
                Assert.That(b.InStall, Is.False);
                return (MathF.Acos(Vector3.Dot(v0, Vector3.Normalize(b.Velocity))) * SimMath.Rad2Deg, b.Speed);
            }
            var on = Turn(Limit);
            var off = Turn(Over);
            TestContext.WriteLine($"{type}: limiter {on.path:0.0}° at {on.speed:0} m/s, past it {off.path:0.0}° at {off.speed:0} m/s");
            Assert.That(off.path, Is.LessThan(on.path), "it points the nose, but the path turns slower");
        }

        [Test]
        public void OnTheLimiterNothingChanges([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            FlightBody Flown(float gradual) { var b = AtTheLimit(type, 200f, 75f, gradual); Fly(b, 8f); return b; }
            Assert.That(Flown(1f).Position, Is.EqualTo(Flown(0f).Position));
        }
    }
}
