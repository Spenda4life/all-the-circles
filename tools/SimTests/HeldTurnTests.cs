using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The normal pull that finds the best held turn by itself (owner, 2026-12-31).</summary>
    public class HeldTurnTests
    {
        private static FlightBody Turn(AircraftType type, float height, float speed, float seconds, bool hold, bool over = false, float throttle = 1f)
        {
            var def = AircraftDefs.Get(type);
            var b = new FlightBody { Frame = def.Frame, Fbw = def.Fbw };
            b.Reset(new Vector3(0f, height, 0f), SimMath.Forward, speed);
            b.Power = 1f + throttle;
            b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -1.2f));
            for (int i = 0; i < seconds * FlightBody.StepRate; i++)
            {
                b.Input = new PilotInput { Pitch = 1f, Throttle = throttle, HoldTurn = hold, OverPull = over };
                b.Step();
                float up = 1f - (b.Velocity.Y * 0.05f + (b.Position.Y - height) * 0.004f); // the bank that holds the height, as LevelTurn
                float want = MathF.Acos(Math.Clamp(up / Math.Max(b.G, 1.02f), -0.6f, 1f));
                float roll = Math.Clamp(want - MathF.Atan2(-b.Right.Y, b.Up.Y), -0.01f, 0.01f);
                b.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(SimMath.SafeNormalize(b.Velocity, b.Forward), -roll) * b.Rotation);
            }
            return b;
        }

        [Test]
        public void AFullPullSettlesInTheBestHeldTurn([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type,
            [Values(500f, 5000f, 9000f)] float height, [Values(110f, 280f)] float from)
        {
            if (height < 1000f && from > 200f) Assert.Ignore("low and fast the burner beats the drag of all the g allowed, so no pull can bleed the speed");
            var b = Turn(type, height, from, 80f, true);
            var em = EmDiagram.For(b.Frame, b.Fbw, height, 0f, 0f);
            if (b.Fbw.HoldTightest)
            {
                float tightest = float.MaxValue;
                foreach (var p in em.Points) if (p.Sustained > 0f) tightest = Math.Min(tightest, p.Speed / p.Sustained);
                Assert.That(b.Speed, Is.EqualTo(b.BestHeld.Speed).Within(6f), "its speed");
                Assert.That(b.Speed / b.TurnRate, Is.LessThan(tightest * (1f + HeldTurn.TightSlack)), "its circle");
                Assert.That(b.Speed / b.TurnRate, Is.LessThan(0.9f * em.SustainedSpeed / em.SustainedRate), "tighter than its fastest turn's");
                return;
            }
            Assert.That(b.Speed, Is.EqualTo(em.SustainedSpeed).Within(0.04f * em.SustainedSpeed), "its speed");
            Assert.That(b.TurnRate, Is.EqualTo(em.SustainedRate).Within(0.05f * em.SustainedRate), "and its turn");
            Assert.That(b.TurnRate, Is.GreaterThan(Turn(type, height, from, 80f, false).TurnRate * 1.1f), "a faster turn than the fixed limit ends in");
        }

        [Test]
        public void OffTheBurnerItHoldsASlowerTurnAndTheSpeedStays([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var b = Turn(type, 4000f, 200f, 50f, true, throttle: 0.6f);
            float before = b.Speed;
            Assert.That(before, Is.EqualTo(b.BestHeld.Speed).Within(6f));
            Assert.That(b.TurnRate, Is.LessThan(Turn(type, 4000f, 200f, 50f, true).TurnRate));
        }

        [Test]
        public void HighWithoutTheBurnerTheTightestCircleDoesNotMush()
        {
            var b = Turn(AircraftType.RadiusJet, 6000f, 180f, 80f, true, throttle: 0.6f);
            Assert.That(b.Speed, Is.EqualTo(b.BestHeld.Speed).Within(6f));
            Assert.That(b.G, Is.GreaterThan(1.3f));
        }

        [Test]
        public void AChangeOnF1MovesTheBestTurnAtOnce()
        {
            var b = Turn(AircraftType.RateJet, 4000f, 200f, 0f, true);
            float before = b.BestHeld.G;
            var g = Tuning.All.Find(t => t.Page == Tuning.JetPage(AircraftDefs.RateJet, Tuning.ComputerPage) && t.Label == "Max g");
            try { g.Set(5f); Assert.That(b.BestHeld.G, Is.LessThan(before - 1f)); }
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
