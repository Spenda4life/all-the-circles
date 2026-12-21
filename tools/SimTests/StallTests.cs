using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The stall: the horn warns well before it; past the stall angle the flow lets go and stays gone, the controls go
    /// weak, the nose drops and a wing goes, and the jet dives until it has the speed for the flow to come back. Nothing
    /// has to be done to get out; holding the pull keeps it stalled.
    /// </summary>
    public class StallTests
    {
        private const float Deg = SimMath.Rad2Deg;

        private static FlightBody Jet(float speed, float alt = 4000f, float bank = 0f)
        {
            var b = new FlightBody { StoresMass = 900f }; // 10 t in all, the weight the stall was tuned at
            b.Reset(new Vector3(0, alt, 0), SimMath.Forward, speed);
            b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -bank / Deg));
            return b;
        }

        private static float Bank(FlightBody b) => MathF.Atan2(-b.Right.Y, b.Up.Y) * Deg;
        private static float Off(float a, float b) { float d = MathF.Abs(a - b) % 360f; return MathF.Min(d, 360f - d); }
        private static float Pitch(FlightBody b) => MathF.Asin(Math.Clamp(b.Forward.Y, -1f, 1f)) * Deg;

        /// <summary>Flies until <paramref name="until"/> or the time runs out; seconds flown.</summary>
        private static float Fly(FlightBody b, float seconds, PilotInput input, Func<bool> until = null)
        {
            b.Input = input;
            int n = (int)(seconds * FlightBody.StepRate);
            for (int i = 0; i < n; i++)
            {
                b.Step();
                Assert.That(float.IsFinite(b.Position.Y) && float.IsFinite(b.Speed), Is.True);
                if (until != null && until()) return (i + 1) * FlightBody.StepTime;
            }
            return seconds;
        }

        /// <summary>Over-pulls a slow jet into the stall.</summary>
        private static FlightBody Stalled(float speed = 110f, float bank = 0f)
        {
            var b = Jet(speed, 4000f, bank);
            Fly(b, 4f, new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true }, () => b.InStall);
            Assert.That(b.InStall, Is.True, "the over-pull stalls it");
            return b;
        }

        [Test]
        public void TheHornWarnsWellBeforeTheStall()
        {
            var b = Jet(95f);
            float warn = 0f;
            Fly(b, 3f, new PilotInput { Pitch = 1f, Throttle = 1f }, () => { warn = MathF.Max(warn, b.StallWarning); return false; });
            Assert.That(b.InStall, Is.False, "the limiter keeps it out of the stall");
            Assert.That(warn, Is.GreaterThan(0.2f), "but the horn is already sounding at the alpha limit");

            var fast = Jet(200f);
            Fly(fast, 2f, new PilotInput { Pitch = 0.3f, Throttle = 0.5f });
            Assert.That(fast.StallWarning, Is.Zero, "an ordinary turn is quiet");
        }

        [Test]
        public void HandsOffItDropsADivesAndFliesOut([Values(0f, 70f)] float bank)
        {
            // A pilot a second and a half late letting go of the pull.
            var b = Stalled(110f, bank);
            float bank0 = Bank(b), rolled = 0f;
            Fly(b, 1.5f, new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true }, () => { rolled = MathF.Max(rolled, Off(Bank(b), bank0)); return false; });
            float h0 = b.Position.Y, v0 = b.Speed, lowest = 90f;
            float t = Fly(b, 20f, new PilotInput { Throttle = 1f }, () =>
            {
                lowest = MathF.Min(lowest, Pitch(b));
                rolled = MathF.Max(rolled, Off(Bank(b), bank0));
                return !b.InStall;
            });
            TestContext.WriteLine($"bank {bank}: out in {t:0.0} s, nose down to {lowest:0}°, rolled {rolled:0}°, {h0 - b.Position.Y:0} m lost, {b.Speed:0} m/s");
            Assert.That(b.InStall, Is.False, "it flies out on its own");
            Assert.That(t, Is.GreaterThan(b.Frame.StallMinTime), "not at once");
            Assert.That(lowest, Is.LessThan(-8f), "the nose falls into a dive");
            Assert.That(rolled, Is.GreaterThan(25f), "a wing goes first");
            Assert.That(b.Speed, Is.GreaterThan(v0 + 15f), "and it is out only once the dive has given it speed");
        }

        [Test]
        public void HoldingThePullKeepsItStalled()
        {
            var b = Stalled();
            Fly(b, 6f, new PilotInput { Pitch = 1f, Throttle = 1f });
            Assert.That(b.InStall, Is.True, "still stalled after 6 s of pulling");
        }

        [Test]
        public void ACopyGivenTheControlStateFliesOnExactlyInTheStall()
        {
            var b = Stalled();
            Fly(b, 1f, new PilotInput());
            var c = new FlightBody { StoresMass = b.StoresMass, Position = b.Position, Velocity = b.Velocity, Rotation = b.Rotation, Rates = b.Rates, Power = b.Power, Controls = b.Controls };
            var input = new PilotInput { Pitch = 0.3f };
            Fly(b, 3f, input);
            Fly(c, 3f, input);
            Assert.That(c.Position, Is.EqualTo(b.Position));
            Assert.That(c.InStall, Is.EqualTo(b.InStall));
        }

        [Test, Explicit("prints a stall second by second for tuning")]
        public void Trace([Values(0f, 70f)] float bank)
        {
            var b = Stalled(120f, bank);
            Fly(b, 1.5f, new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true });
            float h0 = b.Position.Y;
            for (int s = 0; s < 16; s++)
            {
                Fly(b, 0.5f, new PilotInput { Throttle = 1f });
                TestContext.WriteLine($"t {(s + 1) * 0.5f,4:0.0} alpha {b.Alpha * Deg,6:0} pitch {Pitch(b),5:0} bank {Bank(b),5:0} speed {b.Speed,4:0} lost {h0 - b.Position.Y,5:0} stall {b.InStall}");
            }
        }
    }
}
