using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The limiter off (<see cref="PilotInput.OverPull"/>): past the flight computer's alpha limit into the stall. Below the
    /// speed where the wing runs out before the g limit the wing stalls and the jet is out of control; above it nothing
    /// changes (the g limit stays); let go and the jet flies out once the dive has given it speed.
    /// </summary>
    public class OverPullTests
    {
        private const float Deg = SimMath.Rad2Deg;

        private struct Pull { public float Path, Nose, Alpha, Energy, Speed, Stall, PastLimit; }

        private static FlightBody Jet(float speed, float alt = 3000f, float bank = 0f)
        {
            var b = new FlightBody();
            b.Reset(new Vector3(0, alt, 0), SimMath.Forward, speed);
            b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -bank / Deg));
            return b;
        }

        private static float Energy(FlightBody b) => b.Position.Y + b.Speed * b.Speed / (2f * SimMath.G);

        private static Pull Fly(FlightBody b, float seconds, bool over)
        {
            Vector3 v0 = b.Velocity, f0 = b.Forward;
            float e0 = Energy(b);
            var r = new Pull();
            b.Input = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = over };
            for (int i = 0; i < (int)(seconds * FlightBody.StepRate); i++)
            {
                b.Step();
                r.Alpha = MathF.Max(r.Alpha, b.Alpha);
                r.Stall = MathF.Max(r.Stall, b.Stall);
                r.PastLimit = MathF.Max(r.PastLimit, b.PastLimit);
            }
            r.Path = SimMath.Angle(v0, b.Velocity) * Deg;
            r.Nose = SimMath.Angle(f0, b.Forward) * Deg;
            r.Energy = e0 - Energy(b);
            r.Speed = b.Speed;
            return r;
        }

        [Test]
        public void SlowItStallsTheWingAndLosesTheTurn()
        {
            // Past the stall angle the flow goes and the flight computer with it (StallTests): no cobra, the jet is out of
            // control, and the turn the limiter would have flown is lost.
            var on = Fly(Jet(110f, bank: 80f), 2f, true);
            var off = Fly(Jet(110f, bank: 80f), 2f, false);
            TestContext.WriteLine($"limiter off: nose {on.Nose:0}° path {on.Path:0}° alpha {on.Alpha * Deg:0}° lost {on.Energy:0} m, {on.Speed:0} m/s; " +
                                  $"on: nose {off.Nose:0}° path {off.Path:0}° lost {off.Energy:0} m, {off.Speed:0} m/s");
            Assert.That(on.Alpha * Deg, Is.GreaterThan(27f), "past the stall");
            Assert.That(on.PastLimit, Is.EqualTo(1f));
            Assert.That(on.Path, Is.LessThan(off.Path), "the stalled wing turns the path less");
            Assert.That(off.PastLimit, Is.EqualTo(0f), "with the limiter on the wing never passes it");
        }

        [Test]
        public void AboveCornerSpeedItChangesNothing()
        {
            // The g limit is the airframe's and stays: fast, the wing never reaches its alpha limit, so the switch does nothing.
            var on = Fly(Jet(240f), 1.5f, true);
            var off = Fly(Jet(240f), 1.5f, false);
            Assert.That(on.Nose, Is.EqualTo(off.Nose).Within(0.01f));
            Assert.That(on.Energy, Is.EqualTo(off.Energy).Within(0.5f));
            Assert.That(on.PastLimit, Is.EqualTo(0f));
        }

        [Test]
        public void LetGoAndTheWingComesBack([Values(70f, 110f, 150f)] float speed, [Values(500f, 4000f, 9000f)] float alt,
                                             [Values(0f, 80f)] float bank)
        {
            var b = Jet(speed, alt, bank);
            // Half a second into the stall (held on, it would fly out and stall again, so a fixed time could end anywhere).
            for (int i = 0; i < 16 && !b.InStall; i++) Fly(b, 0.25f, true);
            Assert.That(b.InStall, Is.True);
            Fly(b, 0.5f, true);
            // Past the stall the flow stays gone (StallTests) until the nose has fallen: let go and wait.
            b.Input = new PilotInput { Throttle = 1f };
            for (int i = 0; i < 20 * FlightBody.StepRate && b.InStall; i++) b.Step();
            Assert.That(b.InStall, Is.False, "it flies out on its own");
            float back = -1f, beta = 0f;
            for (int i = 0; i < 4 * FlightBody.StepRate; i++)
            {
                b.Step();
                beta = MathF.Max(beta, MathF.Abs(b.Beta));
                if (back < 0f && b.Alpha < b.Fbw.MaxAlpha) back = i / FlightBody.StepRate;
                Assert.That(float.IsFinite(b.Position.Y) && float.IsFinite(b.Speed), Is.True);
            }
            Assert.That(back, Is.InRange(0f, 2f), "back under the limit soon after letting go");
            Assert.That(b.Alpha * Deg, Is.LessThan(25f), "and it stays there");
            // The nose may still be swinging toward the dive as the flow comes back: a short skid, then straight.
            Assert.That(beta * Deg, Is.LessThan(30f), "no departure into a spin");
            Assert.That(MathF.Abs(b.Beta) * Deg, Is.LessThan(2f), "and the skid is gone");
        }

        [Test]
        public void RollingWhileStalledStaysFlyable()
        {
            var b = Jet(120f, 3000f, 60f);
            var rng = new Random(7);
            for (int k = 0; k < 24; k++)
            {
                b.Input = new PilotInput { Pitch = 1f, Roll = (float)rng.NextDouble() * 2f - 1f, Throttle = 1f, OverPull = true };
                for (int i = 0; i < FlightBody.StepRate / 4; i++) b.Step();
                Assert.That(float.IsFinite(b.Rates.Length()) && b.Rates.Length() < 6f, Is.True, $"rates {b.Rates}");
            }
            b.Input = new PilotInput { Throttle = 1f };
            for (int i = 0; i < 6 * FlightBody.StepRate; i++) b.Step();
            Assert.That(b.Alpha * Deg, Is.LessThan(25f));
        }
    }
}
