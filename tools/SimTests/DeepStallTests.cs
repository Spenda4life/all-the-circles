using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The deep stall: the horn warns well before it, a pull past the stall angle latches the jet into it, the stick held
    /// back or centred keeps it there, and only a push held until alpha has stayed far below the stall for the wait lets it go.
    /// </summary>
    public class DeepStallTests
    {
        private const float Deg = SimMath.Rad2Deg;

        private static FlightBody Jet(float speed, float alt = 4000f)
        {
            var b = new FlightBody();
            b.Reset(new Vector3(0, alt, 0), SimMath.Forward, speed);
            return b;
        }

        /// <summary>Flies until <paramref name="until"/> or the time runs out; seconds flown.</summary>
        private static float Fly(FlightBody b, float seconds, PilotInput input, Func<bool> until = null)
        {
            b.Input = input;
            int n = (int)(seconds * FlightBody.StepRate);
            for (int i = 0; i < n; i++)
            {
                b.Step();
                if (until != null && until()) return (i + 1) * FlightBody.StepTime;
            }
            return seconds;
        }

        /// <summary>Over-pulls a slow jet into the deep stall.</summary>
        private static FlightBody Stalled()
        {
            var b = Jet(110f);
            Fly(b, 4f, new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true }, () => b.DeepStall);
            Assert.That(b.DeepStall, Is.True, "the over-pull stalls it");
            return b;
        }

        [Test]
        public void TheHornWarnsWellBeforeTheStall()
        {
            var b = Jet(95f);
            float warn = 0f;
            Fly(b, 3f, new PilotInput { Pitch = 1f, Throttle = 1f }, () => { warn = MathF.Max(warn, b.StallWarning); return false; });
            Assert.That(b.DeepStall, Is.False, "the limiter keeps it out of the stall");
            Assert.That(warn, Is.GreaterThan(0.2f), "but the horn is already sounding at the alpha limit");

            var fast = Jet(200f);
            Fly(fast, 2f, new PilotInput { Pitch = 0.3f, Throttle = 0.5f });
            Assert.That(fast.StallWarning, Is.Zero, "an ordinary turn is quiet");
        }

        [Test]
        public void ThePullHeldOrLetGoKeepsItStalled()
        {
            foreach (float stick in new[] { 1f, 0f })
            {
                var b = Stalled();
                float lowest = float.MaxValue;
                Fly(b, 10f, new PilotInput { Pitch = stick, Throttle = 1f }, () => { lowest = MathF.Min(lowest, b.Alpha); return false; });
                Assert.That(b.DeepStall, Is.True, $"stick {stick}: still stalled after 10 s");
                Assert.That(lowest, Is.GreaterThan(b.Frame.StallAngle * 0.8f), $"stick {stick}: the nose stays deep");
            }
        }

        [Test]
        public void APushHeldThroughTheWaitRecoversIt()
        {
            var b = Stalled();
            float t = Fly(b, 20f, new PilotInput { Pitch = -1f, Throttle = 1f }, () => !b.DeepStall);
            TestContext.WriteLine($"recovered in {t:0.0} s, speed {b.Speed:0} m/s");
            Assert.That(b.DeepStall, Is.False, "a push gets out");
            Assert.That(t, Is.GreaterThan(b.Frame.RecoverTime + 1f), "not at once: the weak elevator brings the nose down slowly, then the wait");
            Assert.That(t, Is.LessThan(12f));
        }

        [Test]
        public void EasingOffBeforeTheWaitIsOverStartsTheWaitAgain()
        {
            var b = Stalled();
            Fly(b, 20f, new PilotInput { Pitch = -1f, Throttle = 1f }, () => b.RecoveryProgress > 0.6f);
            Assert.That(b.DeepStall, Is.True);
            Fly(b, 3f, new PilotInput { Pitch = 1f, Throttle = 1f });
            Assert.That(b.DeepStall, Is.True, "pulled again before it let go: still stalled");
            Assert.That(b.RecoveryProgress, Is.Zero, "and the wait starts over");
        }

        [Test]
        public void ACopyGivenTheControlStateFliesOnExactlyInTheStall()
        {
            var b = Stalled();
            Fly(b, 1f, new PilotInput { Pitch = -1f });
            var c = new FlightBody { Position = b.Position, Velocity = b.Velocity, Rotation = b.Rotation, Rates = b.Rates, Power = b.Power, Fuel = b.Fuel, Controls = b.Controls };
            var input = new PilotInput { Pitch = -1f };
            Fly(b, 3f, input);
            Fly(c, 3f, input);
            Assert.That(c.Position, Is.EqualTo(b.Position));
            Assert.That(c.DeepStall, Is.EqualTo(b.DeepStall));
        }
    }
}
