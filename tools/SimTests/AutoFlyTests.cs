using System;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Auto-fly (<see cref="PlayerPilot.Auto"/>, the cartoon theme): the autopilot chases the target with the best turn, the
    /// player only nudges the line and picks when to spend energy on the instantaneous turn. The two turns must stay a real
    /// choice: the best turn keeps its speed, the instantaneous turn draws a tighter circle and pays for it in speed.
    /// </summary>
    public class AutoFlyTests
    {
        private const float Deg = SimMath.Rad2Deg;

        private static (World w, Aircraft me, PlayerPilot pilot) Setup(float speed = 230f)
        {
            var w = new World(5);
            T.Park(w, 1);
            var pilot = new PlayerPilot { Auto = true, Stick = new ControlInput { Throttle = 1f } };
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, speed, pilot);
            me.IsPlayer = true;
            return (w, me, pilot);
        }

        private static float Heading(Vector3 v) => MathF.Atan2(v.X, v.Z);

        [Test]
        public void TheNudgeTurnsRightAndUp()
        {
            var d = PlayerPilot.Nudge(SimMath.Forward, 0.5f, 0.3f);
            Assert.That(d.X, Is.GreaterThan(0.3f), "right");
            Assert.That(d.Y, Is.GreaterThan(0.2f), "up");
            Assert.That(PlayerPilot.Nudge(SimMath.Forward, 0f, 3f).Y, Is.LessThan(0.99f), "never past the vertical");
        }

        [Test]
        public void ItChasesTheTargetOnItsOwn()
        {
            var (w, me, pilot) = Setup();
            var bandit = T.Jet(w, 1, new Vector3(-3000, 6200, 0), new Vector3(-1, 0, 0), 200f, new CruisePilot { Speed = 200f });
            pilot.ChaseId = bandit.Id;
            float range0 = Vector3.Distance(me.Position, bandit.Position);
            T.Run(w, 25f);
            float off = SimMath.Angle(me.Velocity, bandit.Position - me.Position) * Deg;
            float range = Vector3.Distance(me.Position, bandit.Position);
            TestContext.WriteLine($"after 25 s: {off:0.0}° off the target, range {range0:0} -> {range:0} m, {me.Speed:0} m/s");
            Assert.That(off, Is.LessThan(10f), "nose on the target with no input");
            Assert.That(range, Is.LessThan(range0), "and closing");
        }

        private struct Turn { public float Speed, Early, Diameter; }

        /// <summary>No target, the line nudged 90° left and held there: a level turn, the best or the instantaneous one, on the burner.</summary>
        private static Turn Circle(bool spend, float seconds)
        {
            var (w, me, pilot) = Setup();
            pilot.SpendTurn = spend;
            pilot.NudgeYaw = -MathF.PI / 2f;
            float h0 = Heading(me.Velocity), early = 0f, minX = 0f;
            T.Run(w, seconds, () =>
            {
                if (w.Time <= 3f) early = MathF.Abs(Heading(me.Velocity) - h0) * Deg;
                minX = MathF.Min(minX, me.Position.X);
            });
            return new Turn { Speed = me.Speed, Early = early, Diameter = -minX };
        }

        [Test]
        public void SpendingEnergyTurnsTighterAndCostsSpeed()
        {
            var best = Circle(false, 12f);
            var spend = Circle(true, 12f);
            TestContext.WriteLine($"best turn: {best.Early:0}° in 3 s, circle {best.Diameter:0} m across, {best.Speed:0} m/s after 12 s; " +
                                  $"max turn: {spend.Early:0}° in 3 s, circle {spend.Diameter:0} m across, {spend.Speed:0} m/s");
            Assert.That(spend.Early, Is.GreaterThan(best.Early + 5f), "the max turn comes round faster at first");
            Assert.That(spend.Diameter, Is.LessThan(best.Diameter * 0.85f), "on a tighter circle");
            Assert.That(spend.Speed, Is.LessThan(best.Speed - 20f), "and pays for it in speed");
        }
    }
}
