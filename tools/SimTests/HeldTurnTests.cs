using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The two gates a player's full pull is caught at, best rate and best radius, and the limiter off past them (owner, 2027-01-01).</summary>
    public class HeldTurnTests
    {
        private static FlightBody Turn(AircraftType type, float height, float speed, float seconds, bool hold, bool over = false, float throttle = 1f) =>
            Turn(type, height, speed, seconds, s => new PilotInput { Pitch = 1f, Throttle = throttle, HoldTurn = hold, OverPull = over });

        private static FlightBody Turn(AircraftType type, float height, float speed, float seconds, Func<float, FlightBody, PilotInput> stick, ref FlightBody b)
        {
            var def = AircraftDefs.Get(type);
            b = new FlightBody { Frame = def.Frame, Fbw = def.Fbw };
            b.Reset(new Vector3(0f, height, 0f), SimMath.Forward, speed);
            b.Power = 1f;
            b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -1.2f));
            for (int i = 0; i < seconds * FlightBody.StepRate; i++)
            {
                b.Input = stick(i * FlightBody.StepTime, b);
                b.Step();
                float up = 1f - (b.Velocity.Y * 0.05f + (b.Position.Y - height) * 0.004f); // the bank that holds the height, as LevelTurn
                float want = MathF.Acos(Math.Clamp(up / Math.Max(b.G, 1.02f), -0.6f, 1f));
                float roll = Math.Clamp(want - MathF.Atan2(-b.Right.Y, b.Up.Y), -0.01f, 0.01f);
                b.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(SimMath.SafeNormalize(b.Velocity, b.Forward), -roll) * b.Rotation);
            }
            return b;
        }

        private static FlightBody Turn(AircraftType type, float height, float speed, float seconds, Func<float, PilotInput> stick)
        {
            FlightBody b = null;
            return Turn(type, height, speed, seconds, (s, jet) => stick(s), ref b);
        }

        private static PilotInput Pull(float throttle = 1f, bool over = false, float pitch = 1f) => new PilotInput { Pitch = pitch, Throttle = throttle, HoldTurn = true, OverPull = over };

        private static HeldTurn.Gates GatesOf(AircraftType type, float height, float throttle = 1f)
        {
            var def = AircraftDefs.Get(type);
            return new FlightBody { Frame = def.Frame, Fbw = def.Fbw, Position = new Vector3(0f, height, 0f), Input = new PilotInput { Throttle = throttle } }.BestHeld;
        }

        /// <summary>Faster than best rate, a full pull arrives at it and holds it: the fastest turn the jet can hold. Low on the burner only from below it (<see cref="TheBurnerStaysThePilots"/>).</summary>
        [Test]
        public void FastAFullPullHoldsBestRate([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(300f, 4000f, 8000f)] float height, [Values(0f, 1f)] float throttle)
        {
            var gate = GatesOf(type, height, throttle).Rate;
            var b = Turn(type, height, gate.Speed * (throttle == 0f ? 1.2f : height < 1000f ? 0.97f : 1.1f), 60f, s => Pull(throttle));
            Assert.That(b.Gate, Is.EqualTo(PullGate.Rate));
            Assert.That(b.Speed, Is.EqualTo(gate.Speed).Within(6f), "its speed");
            Assert.That(b.TurnRate, Is.EqualTo(EmDiagram.TurnRate(gate.G, gate.Speed)).Within(6).Percent, "and its turn");
            if (throttle > 0f) Assert.That(b.TurnRate, Is.EqualTo(EmDiagram.For(b.Frame, b.Fbw, height, 0f, 0f).SustainedRate).Within(6).Percent, "the best the jet can hold");
        }

        /// <summary>Nearer best radius, it holds that, or wins the speed for it back, and the jet does not mush.</summary>
        [Test]
        public void SlowAFullPullHoldsBestRadius([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(300f, 4000f, 8000f)] float height,
            [Values(0f, 1f)] float throttle, [Values(0.85f, 1.05f)] float from)
        {
            var gates = GatesOf(type, height, throttle);
            var b = Turn(type, height, gates.Radius.Speed * from, 60f, s => Pull(throttle));
            Assert.That(b.Gate, Is.EqualTo(PullGate.Radius));
            Assert.That(b.Speed, Is.EqualTo(gates.Radius.Speed).Within(8f), "its speed");
            Assert.That(b.Speed / b.TurnRate, Is.LessThan(gates.Rate.Speed / EmDiagram.TurnRate(gates.Rate.G, gates.Rate.Speed)), "a tighter circle than best rate's");
            Assert.That(b.G, Is.GreaterThan(1.3f));
        }

        /// <summary>However slow it starts, it gets back to best radius: a jet whose drag in the turn was all its thrust used to stay there for good (132 kt for 219).</summary>
        [Test]
        public void FarTooSlowItStillWinsTheSpeedBack([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(300f, 4000f, 8000f)] float height, [Values(0f, 1f)] float throttle)
        {
            var gate = GatesOf(type, height, throttle).Radius;
            var b = Turn(type, height, gate.Speed * 0.55f, 120f, s => Pull(throttle));
            Assert.That(b.Speed, Is.EqualTo(gate.Speed).Within(4f));
            Assert.That(b.Position.Y, Is.EqualTo(height).Within(50f), "without giving up height for it");
        }

        [Test]
        public void ItPullsToTheGLimitOnTheWayDownAndTheEngineGivesWayToIt([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var b = Turn(type, 300f, GatesOf(type, 300f, 0f).Rate.Speed + 90f, 2f, s => Pull(0f));
            Assert.That(b.G, Is.EqualTo(b.Fbw.MaxG).Within(0.3f));
            Assert.That(b.Power, Is.LessThan(1f), "less engine, as the pull alone can't slow it in time");
        }

        /// <summary>The computer never takes the burner from the pilot, all of it or part: only the pull slows the jet. Low and fast the burner wins, and it stays too fast.</summary>
        [Test]
        public void TheBurnerStaysThePilots([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(300f, 4000f)] float height, [Values(0.8f, 1f)] float throttle)
        {
            var gate = GatesOf(type, height, throttle).Rate;
            float asked = 1f + (throttle - 0.6f) / 0.4f, least = 2f;
            FlightBody b = null;
            Turn(type, height, gate.Speed + 60f, 10f, (s, jet) => { if (s > 3f) least = Math.Min(least, jet.Power); return Pull(throttle); }, ref b);
            Assert.That(least, Is.EqualTo(asked).Within(0.01f));
            Assert.That(b.Gate, Is.EqualTo(PullGate.Rate));
            if (b.Speed > gate.Speed + 20f) Assert.That(b.G, Is.EqualTo(b.Fbw.MaxG).Within(0.3f), "too fast, all the g allowed");
            if (height < 1000f && throttle == 1f) Assert.That(b.Speed, Is.GreaterThan(gate.Speed + 60f), "which doesn't slow it down here");
        }

        /// <summary>The limiter off with the throttle left alone takes no power away: it gives full dry, as the gate could.</summary>
        [Test]
        public void TheLimiterOffGivesFullDryPower([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            Assert.That(Turn(type, 4000f, 200f, 6f, s => Pull(0f, over: s > 3f)).Power, Is.EqualTo(1f).Within(0.01f));
            Assert.That(Turn(type, 4000f, 200f, 6f, s => Pull(1f, over: s > 3f)).Power, Is.EqualTo(2f).Within(0.01f), "and the pilot's burner");
        }

        /// <summary>Under best rate it stays there and wins the speed back, until best radius is nearer.</summary>
        [Test]
        public void ItChangesGateWhereTheOtherIsNearer([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var g = GatesOf(type, 4000f);
            float between = 0.5f * (g.Rate.Speed + g.Radius.Speed);
            FlightBody a = Turn(type, 4000f, between + 8f, 0.1f, s => Pull()), b = Turn(type, 4000f, between - 8f, 0.1f, s => Pull());
            Assert.That((a.Gate, b.Gate), Is.EqualTo((PullGate.Rate, PullGate.Radius)));
            Assert.That(Turn(type, 4000f, between + 8f, 60f, s => Pull()).Speed, Is.EqualTo(g.Rate.Speed).Within(8f), "the speed comes back");
            a.Velocity *= (between - 10f) / a.Speed;
            a.Step();
            Assert.That(a.Gate, Is.EqualTo(PullGate.Radius), "too far under best rate");
        }

        /// <summary>The limiter off goes past the gate. Letting go of it leads to best radius, for as long as the pull is held.</summary>
        [Test]
        public void ATapOfTheLimiterDropsToBestRadius([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var g = GatesOf(type, 4000f);
            FlightBody At(float seconds) => Turn(type, 4000f, g.Rate.Speed, seconds, s => Pull(over: s > 2f && s < 2.2f));
            Assert.That(At(1.9f).Gate, Is.EqualTo(PullGate.Rate));
            var tapped = At(2.5f);
            Assert.That(tapped.Speed, Is.GreaterThan(0.5f * (g.Rate.Speed + g.Radius.Speed)), "still nearer best rate");
            Assert.That(tapped.Gate, Is.EqualTo(PullGate.RadiusLocked));
            Assert.That(At(40f).Speed, Is.EqualTo(g.Radius.Speed).Within(8f));
            tapped.Input = Pull(pitch: 0.5f);
            tapped.Step();
            Assert.That(tapped.Gate, Is.EqualTo(PullGate.None), "let go");
            tapped.Input = Pull();
            tapped.Step();
            Assert.That(tapped.Gate, Is.EqualTo(PullGate.Rate), "and caught anew");
        }

        [Test]
        public void TheComputerNeverLightsTheBurner([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type, [Values(90f, 250f)] float from)
        {
            float most = 0f;
            FlightBody b = null;
            Turn(type, 4000f, from, 20f, (s, jet) => { most = Math.Max(most, jet.Power); return Pull(0f); }, ref b);
            Assert.That(most, Is.InRange(0.95f, 1.001f), "full dry, with the throttle left alone");
        }

        /// <summary>A partial pull has no gate and leaves the throttle to the pilot, and never turns harder than a full one.</summary>
        [Test]
        public void APartialPullHasNoGate([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            FlightBody part = Turn(type, 4000f, 125f, 4f, s => Pull(0f, pitch: 0.75f)), full = Turn(type, 4000f, 125f, 4f, s => Pull(0f));
            Assert.That(part.Gate, Is.EqualTo(PullGate.None));
            Assert.That(part.Power, Is.EqualTo(part.Fbw.CruiseThrottle).Within(0.01f));
            Assert.That(part.G, Is.LessThan(full.G + 0.1f));
            var corner = Turn(type, 4000f, 125f, 0.1f, s => new PilotInput { Pitch = 0.71f, Roll = 0.71f, HoldTurn = true });
            Assert.That(corner.Gate, Is.Not.EqualTo(PullGate.None), "a round stick all the way into the corner is a full pull");
        }

        [Test]
        public void AChangeOnF1MovesTheGatesAtOnce()
        {
            var b = Turn(AircraftType.RateJet, 4000f, 200f, 0.1f, true);
            float before = b.BestHeld.Rate.G;
            var g = Tuning.All.Find(t => t.Page == Tuning.JetPage(AircraftDefs.RateJet, Tuning.ComputerPage) && t.Label == "Max g");
            try { g.Set(5f); Assert.That(b.BestHeld.Rate.G, Is.LessThan(before - 1f)); }
            finally { g.Apply(g.Default); }
        }

        [Test]
        public void TheLimiterOffFliesTheSame([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            FlightBody a = Turn(type, 4000f, 250f, 6f, false, true), b = Turn(type, 4000f, 250f, 6f, true, true);
            Assert.That((b.Position, b.Velocity, b.Rotation), Is.EqualTo((a.Position, a.Velocity, a.Rotation)));
        }

        [Test]
        public void TheSettingTravelsWithTheInput([Values] bool hold)
        {
            var m = new InputMessage { Tick = 3, Input = new ControlInput { Pitch = 1f, HoldTurn = hold } };
            Assert.That(InputMessage.FromBytes(m.ToBytes()).Input.Stick.HoldTurn, Is.EqualTo(hold));
        }
    }
}
