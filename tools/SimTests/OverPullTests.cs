using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The limiter off (<see cref="PilotInput.OverPull"/>). Fast, the pull goes past the g limit and pays in speed. Below the
    /// speed where the wing runs out before the g limit it goes past the alpha limit, the wing stalls and the jet is out of
    /// control; let go and it flies out once the dive has given it speed.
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
        public void FastItTurnsHarderAndPaysInSpeed([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type,
                                                    [Values(260f, 320f)] float speed)
        {
            Pull Go(bool over, out float peak)
            {
                var b = Jet(speed, bank: 80f);
                b.Frame = AircraftDefs.Get(type).Frame;
                b.Fbw = AircraftDefs.Get(type).Fbw;
                peak = 0f;
                var sum = new Pull();
                for (int i = 0; i < 15; i++)
                {
                    var r = Fly(b, 0.1f, over);
                    sum.Path += r.Path; sum.Energy += r.Energy; sum.Speed = r.Speed;
                    sum.PastLimit = MathF.Max(sum.PastLimit, r.PastLimit);
                    peak = MathF.Max(peak, b.G);
                }
                return sum;
            }
            var on = Go(false, out float limitG);
            var off = Go(true, out float overG);
            float max = AircraftDefs.Get(type).Fbw.MaxG, times = AircraftDefs.Get(type).Fbw.OverG;
            TestContext.WriteLine($"limiter off: {overG:0.0} g path {off.Path:0}° lost {off.Energy:0} m, {off.Speed:0} m/s; on: {limitG:0.0} g path {on.Path:0}° lost {on.Energy:0} m, {on.Speed:0} m/s");
            Assert.That(limitG, Is.LessThan(max + 0.5f), "the limiter still holds its g");
            Assert.That(overG, Is.InRange(max * (times - 0.05f), max * times + 0.7f), "well past the limit, to the limiter-off g");
            Assert.That(off.Path, Is.GreaterThan(on.Path * 1.2f), "a harder turn");
            Assert.That(off.Energy, Is.GreaterThan(on.Energy * 1.4f), "paid for in energy");
            Assert.That(off.PastLimit, Is.Zero, "the extra g alone doesn't take the wing past its limit");
        }

        /// <summary>
        /// The one normal pull (owner, 2026-12-30) goes to each jet's share of its own critical angle, and follows it when the lift
        /// plot moves. "Keep limiter off as it is": that pull is the same to the last bit wherever the normal one stops.
        /// </summary>
        [Test]
        public void TheNormalPullIsAShareOfTheCriticalAngleAndLimiterOffDoesNotKnowIt(
            [Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(90f, 130f, 200f, 300f)] float speed)
        {
            FlightBody Start(float share)
            {
                var b = new FlightBody { StoresMass = 300f, Frame = AircraftDefs.Get(type).Frame.Clone(), Fbw = AircraftDefs.Get(type).Fbw.Clone() };
                b.Fbw.PullShare = share;
                b.Reset(new Vector3(0, 3000f, 0), SimMath.Forward, speed);
                b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -80f / Deg));
                return b;
            }
            foreach (float share in new[] { 0.4f, 0.75f, 1f })
            {
                var a = Start(share);
                var b = Start(0.86f);
                for (int i = 0; i < 6 * FlightBody.StepRate; i++)
                {
                    a.Input = b.Input = new PilotInput { Pitch = 1f, Roll = i % 400 < 60 ? 0.5f : 0f, Throttle = 1f, OverPull = true };
                    a.Step(); b.Step();
                    Assert.That((a.Position, a.Velocity, a.Rotation, a.Buffet, a.PastLimit, a.StallWarning),
                        Is.EqualTo((b.Position, b.Velocity, b.Rotation, b.Buffet, b.PastLimit, b.StallWarning)), $"limiter off, share {share}, step {i}");
                }
            }
            if (speed > 150f) return; // the g limit comes first
            var n = Start(0.5f);
            for (int k = 0; k < 2; k++)
            {
                float peak = Fly(n, 2f, false).Alpha;
                Assert.That(peak, Is.EqualTo(0.5f * n.Frame.Lift.CriticalAngle).Within(1f / Deg));
                n = Start(0.5f);
                for (int i = 5; i < 12; i++) n.Frame.Lift[i] = 0.8f; // a wing that stalls at 22 degrees
                Assert.That(n.Frame.Lift.CriticalAngle * Deg, Is.LessThan(23f));
            }
        }

        /// <summary>The owner's ask (2026-12-22): over-g slowly blacks out the screen. The limiter's own pull never does.</summary>
        [Test]
        public void OverGSlowlyBlacksOutAndClearsMoreSlowlyStill([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            float dark = 0f;
            FlightBody b = null;
            void Hold(float seconds, bool over)
            {
                b.Input = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = over };
                for (int i = 0; i < (int)(seconds * FlightBody.StepRate); i++) { b.Step(); dark = Blackout.Step(dark, b.G, b.Fbw, FlightBody.StepTime); }
            }
            void Start() { b = Jet(320f, bank: 80f); b.Frame = AircraftDefs.Get(type).Frame; b.Fbw = AircraftDefs.Get(type).Fbw; }

            Start();
            Hold(6f, false);
            Assert.That(dark, Is.Zero, "a full pull on the limiter never dims the view");
            Start();
            Hold(1f, true);
            Assert.That(dark, Is.InRange(0.1f, 0.4f), "a second in it has started");
            Hold(1.5f, true);
            Assert.That(dark, Is.InRange(0.5f, 0.9f), "it builds slowly");
            float worst = dark;
            Hold(3f, false);
            Assert.That(dark, Is.InRange(worst * 0.4f, worst * 0.8f), "3 s after letting go much of it is still there");
            Hold(Blackout.ClearTime, false);
            Assert.That(dark, Is.Zero, "and it clears in the end, back on the limiter");
        }

        [Test]
        public void HeldUntilTheSpeedIsGoneItStalls()
        {
            var b = Jet(260f, bank: 80f);
            for (int i = 0; i < 80 && !b.InStall; i++) Fly(b, 0.1f, true);
            Assert.That(b.InStall, Is.True);
            Assert.That(b.Speed, Is.LessThan(b.BestTurnSpeed * 1.05f), "only once it is down to the corner speed");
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
