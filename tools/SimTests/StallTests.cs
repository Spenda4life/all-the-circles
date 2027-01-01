using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The stall: with the limiter off the horn warns before it; past the stall angle the flow lets go, the controls go
    /// weak, a wing drops and the nose falls, and about two seconds later the jet flies again, nose low. Nothing
    /// has to be done to get out.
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
        public void TheHornIsForTheLimiterOffOnly([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type,
            [Values(80f, 110f, 160f, 220f)] float speed, [Values(0f, 75f)] float bank)
        {
            var b = Jet(speed, 3000f, bank);
            var def = AircraftDefs.Get(type);
            b.Frame = def.Frame;
            b.Fbw = def.Fbw;
            Fly(b, 8f, new PilotInput { Pitch = 1f, Throttle = 1f }, () =>
            {
                Assert.That(b.StallWarning, Is.Zero, "a full pull on the limiter is quiet");
                return false;
            });
            Assert.That(b.InStall, Is.False, "and the limiter keeps it out of the stall");
        }

        [Test]
        public void WithTheLimiterOffTheHornWarnsBeforeTheStall()
        {
            var b = Jet(95f);
            float early = 0f;
            Fly(b, 4f, new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true }, () => { if (!b.InStall) early = MathF.Max(early, b.StallWarning); return b.InStall; });
            Assert.That(early, Is.InRange(0.2f, 0.85f), "beeping before it goes");
            Assert.That(b.StallWarning, Is.EqualTo(1f), "one blare once it has");

            var fast = Jet(200f);
            Fly(fast, 2f, new PilotInput { Pitch = 0.3f, Throttle = 0.5f, OverPull = true });
            Assert.That(fast.StallWarning, Is.Zero, "an ordinary turn is quiet");
        }

        /// <summary>The owner's ask (2026-12-22): the wing drops at once, the nose goes down, and the jet flies again soon after.</summary>
        [Test]
        public void ItDropsAWingAndTheNoseAtOnceAndSoonFlies([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type,
            [Values(0f, 70f, -70f)] float bank, [Values(90f, 130f)] float speed, [Values(false, true)] bool keepPulling)
        {
            var b = Jet(speed, 4000f, bank);
            var def = AircraftDefs.Get(type);
            b.Frame = def.Frame;
            b.Fbw = def.Fbw;
            var over = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true };
            Fly(b, 6f, over, () => b.InStall);
            Assert.That(b.InStall, Is.True);

            // The limiter comes back on 0.4 s later, a pilot's reaction; the pull may stay.
            float bank0 = Bank(b), pitch0 = Pitch(b);
            Fly(b, 0.4f, over);
            Fly(b, 0.1f, new PilotInput { Pitch = keepPulling ? 1f : 0f, Throttle = 1f });
            Assert.That(Off(Bank(b), bank0), Is.GreaterThan(15f), "half a second in, a wing has gone");
            Assert.That(Pitch(b), Is.LessThan(pitch0), "and the nose is on its way down");
            float lowest = 90f;
            float t = 0.5f + Fly(b, 10f, new PilotInput { Pitch = keepPulling ? 1f : 0f, Throttle = 1f }, () => { lowest = MathF.Min(lowest, Pitch(b)); return !b.InStall; });
            TestContext.WriteLine($"{type} bank {bank} {speed} m/s: out in {t:0.0} s, nose {lowest:0}°, {b.Speed:0} m/s");
            Assert.That(lowest, Is.InRange(-70f, MathF.Max(-20f, pitch0 - 40f)), "nose low (or, stalled nose high, well down from there), not straight down");
            Assert.That(t, Is.InRange(b.Frame.StallMinTime, 3.1f), "and flying again soon");
            Fly(b, 4f, new PilotInput { Pitch = 1f, Throttle = 1f }, () =>
            {
                Assert.That(b.InStall, Is.False, "a full pull on the limiter flies it out without another stall");
                return false;
            });
        }

        [Test]
        public void ACopyGivenTheControlStateFliesOnExactlyInTheStall()
        {
            var b = Stalled();
            Fly(b, 0.6f, new PilotInput());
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
            float h0 = b.Position.Y;
            for (int s = 0; s < 16; s++)
            {
                Fly(b, 0.5f, new PilotInput { Throttle = 1f });
                TestContext.WriteLine($"t {(s + 1) * 0.5f,4:0.0} alpha {b.Alpha * Deg,6:0} pitch {Pitch(b),5:0} bank {Bank(b),5:0} speed {b.Speed,4:0} lost {h0 - b.Position.Y,5:0} stall {b.InStall}");
            }
        }
    }
}
