using System;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Point to fly (<see cref="PlayerPilot.Aim"/>, the cartoon theme): the player gives a direction and the turn style, the
    /// autopilot flies the stick. The two turns must stay a real choice: the rate turn keeps its speed, the radius turn
    /// draws a tighter circle and pays for it in speed.
    /// </summary>
    public class PointToFlyTests
    {
        private const float Deg = SimMath.Rad2Deg;

        private static (World w, Aircraft me, PlayerPilot pilot) Setup(float speed = 230f)
        {
            var w = new World(5);
            T.Park(w, 1);
            var pilot = new PlayerPilot { Stick = new ControlInput { Throttle = 1f } };
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, speed, pilot);
            me.IsPlayer = true;
            return (w, me, pilot);
        }

        private static float Heading(Vector3 v) => MathF.Atan2(v.X, v.Z);

        [Test]
        public void ItTurnsToTheAimAndHoldsIt()
        {
            var (w, me, pilot) = Setup();
            var aim = Vector3.Normalize(new Vector3(-1f, 0.1f, -0.3f)); // behind and to the left, a little up
            pilot.Aim = aim;
            float took = -1f;
            T.Run(w, 30f, () =>
            {
                if (took < 0f && SimMath.Angle(me.Velocity, aim) < 5f / Deg) took = w.Time;
            });
            float off = SimMath.Angle(me.Velocity, aim) * Deg;
            TestContext.WriteLine($"on the aim after {took:0.0} s; {off:0.0}° off at the end, {me.Speed:0} m/s, {me.Altitude:0} m");
            Assert.That(took, Is.GreaterThan(0f).And.LessThan(20f), "turned onto the aim");
            Assert.That(off, Is.LessThan(3f), "and stays on it");
        }

        private struct Turn { public float Speed, Early, Diameter; }

        /// <summary>The aim kept 90° left of the flight path: a level turn, flown as the rate or the radius turn, on the burner.</summary>
        private static Turn Circle(bool radius, float seconds)
        {
            var (w, me, pilot) = Setup();
            pilot.AimRadius = radius;
            float h0 = Heading(me.Velocity), early = 0f, minX = 0f;
            T.Run(w, seconds, () =>
            {
                var flat = Vector3.Normalize(new Vector3(me.Velocity.X, 0f, me.Velocity.Z));
                pilot.Aim = Vector3.Cross(flat, SimMath.Up); // left of the path
                if (w.Time <= 3f) early = MathF.Abs(Heading(me.Velocity) - h0) * Deg;
                minX = MathF.Min(minX, me.Position.X);
            });
            return new Turn { Speed = me.Speed, Early = early, Diameter = -minX };
        }

        [Test]
        public void TheRadiusTurnIsTighterAndBleedsSpeed()
        {
            var rate = Circle(false, 12f);
            var radius = Circle(true, 12f);
            TestContext.WriteLine($"rate: {rate.Early:0}° in 3 s, circle {rate.Diameter:0} m across, {rate.Speed:0} m/s after 12 s; " +
                                  $"radius: {radius.Early:0}° in 3 s, circle {radius.Diameter:0} m across, {radius.Speed:0} m/s");
            Assert.That(radius.Early, Is.GreaterThan(rate.Early + 5f), "the radius turn comes round faster at first");
            Assert.That(radius.Diameter, Is.LessThan(rate.Diameter * 0.85f), "on a tighter circle");
            Assert.That(radius.Speed, Is.LessThan(rate.Speed - 20f), "and pays for it in speed");
        }
    }
}
