using System;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The EM diagram (jet select and the debrief) is worked out from the flight model's numbers rather than flown, so it
    /// must agree with what the flown jet does: the harness's measured best turn and best sustained turn for the default jet
    /// at 4,000 m, start fuel, standard loadout, full burner (<see cref="TurnPerformanceTests"/> holds those).
    /// </summary>
    public class EmDiagramTests
    {
        static Aircraft StandardJet(float height = Jets.TestAltitude)
        {
            var w = new World(1);
            var a = w.Spawn(AircraftType.Fighter, 0, new Vector3(0f, height, 0f), SimMath.Forward, 250f, null);
            a.Body.Fuel = a.StartFuel;
            return a;
        }

        static EmDiagram Standard(float height = Jets.TestAltitude) => EmDiagram.For(StandardJet(height).Body);

        [Test]
        public void ReportTheNumbers()
        {
            var d = Standard();
            TestContext.Progress.WriteLine($"REPORT em: stall {d.StallSpeed:0}, corner {d.CornerSpeed:0} at {d.CornerRate * SimMath.Rad2Deg:0.0} deg/s, " +
                $"sustained {d.SustainedRate * SimMath.Rad2Deg:0.0} at {d.SustainedSpeed:0}, top {d.TopSpeed:0}, mass {d.Mass:0}");
        }

        [Test]
        public void TheCornerIsTheFlightModelsBestTurnSpeed()
        {
            var a = StandardJet();
            var d = EmDiagram.For(a.Body);
            Assert.That(d.CornerSpeed, Is.EqualTo(a.Body.BestTurnSpeed).Within(0.5f));
            Assert.That(d.CornerRate * SimMath.Rad2Deg, Is.EqualTo(29.7f).Within(1.5f), "the flown best turn (TurnPerformanceTests)");
        }

        [Test]
        public void TheSustainedTurnMatchesTheFlownOne()
        {
            var d = Standard();
            // Flown: at least 16 deg/s, a little above the corner speed (TurnPerformanceTests.TheSustainedTurnSurvives).
            Assert.That(d.SustainedRate * SimMath.Rad2Deg, Is.InRange(16f, 22f));
            Assert.That(d.SustainedSpeed / d.CornerSpeed, Is.InRange(0.95f, 1.35f));
            Assert.That(d.TopSpeed, Is.EqualTo(405f).Within(405f * 0.05f), "the flown top speed on the burner");
        }

        [Test]
        public void TheLinesSitInsideEachOther()
        {
            var d = Standard();
            foreach (var p in d.Points)
            {
                if (!float.IsNaN(p.Sustained)) Assert.That(p.Sustained, Is.LessThanOrEqualTo(p.Envelope + 1e-4f), $"sustained over the envelope at {p.Speed}");
                if (!float.IsNaN(p.Lift)) Assert.That(p.OverPull, Is.GreaterThanOrEqualTo(p.Lift - 1e-4f), $"over-pull under the lift limit at {p.Speed}");
                if (!float.IsNaN(p.Envelope)) Assert.That(p.Envelope, Is.LessThanOrEqualTo(p.GLimit + 1e-6f));
            }
            Assert.That(d.Points.Where(p => !float.IsNaN(p.Envelope)).Max(p => p.Envelope), Is.EqualTo(d.CornerRate).Within(0.01f), "the corner is the top of the envelope");
            Assert.That(d.Points.First(p => !float.IsNaN(p.Lift)).Speed, Is.EqualTo(d.StallSpeed).Within(EmDiagram.DefaultStep + 0.01f));
        }

        [Test]
        public void WeightAndHeightMoveItTheRightWay()
        {
            var light = Standard();
            var a = StandardJet();
            a.Body.StoresMass += 1000f;
            var heavy = EmDiagram.For(a.Body);
            Assert.That(heavy.CornerSpeed, Is.GreaterThan(light.CornerSpeed));
            Assert.That(heavy.SustainedRate, Is.LessThan(light.SustainedRate));
            var high = Standard(8000f);
            Assert.That(high.CornerSpeed, Is.GreaterThan(light.CornerSpeed), "thinner air: the corner moves faster");
            Assert.That(high.SustainedRate, Is.LessThan(light.SustainedRate));
        }

        [Test]
        public void OutOfFuelThereIsNoSustainedTurn()
        {
            var a = StandardJet();
            a.Body.Fuel = 0f;
            var d = EmDiagram.For(a.Body);
            Assert.That(d.SustainedRate, Is.EqualTo(0f));
            Assert.That(d.Points.All(p => float.IsNaN(p.Sustained)));
        }

        /// <summary>Ps is zero on the sustained line, positive inside it and negative outside it.</summary>
        [Test]
        public void ExcessPowerIsZeroOnTheSustainedLine()
        {
            var d = Standard();
            float v = d.SustainedSpeed, rate = d.SustainedRate;
            float g = MathF.Sqrt(1f + MathF.Pow(rate * v / SimMath.G, 2f));
            Assert.That(d.ExcessPower(v, g), Is.EqualTo(0f).Within(2f), "m/s on the Ps = 0 line");
            Assert.That(d.ExcessPower(v, 1f), Is.GreaterThan(50f), "straight and level: lots to spare");
            Assert.That(d.ExcessPower(d.CornerSpeed, d.MaxG), Is.LessThan(-50f), "9 g at the corner bleeds");
        }

        [Test]
        public void TheTurnRateAndRadiusAgree()
        {
            float v = 200f, g = 6f;
            Assert.That(EmDiagram.Radius(g, v) * EmDiagram.TurnRate(g, v), Is.EqualTo(v).Within(1e-3f));
            Assert.That(EmDiagram.TurnRate(1f, v), Is.EqualTo(0f));
            Assert.That(float.IsPositiveInfinity(EmDiagram.Radius(1f, v)));
        }

        /// <summary>A jet type carries its own airframe: the diagram follows it, so a new jet gets one for free.</summary>
        [Test]
        public void ADifferentAirframeGivesADifferentDiagram()
        {
            var def = AircraftDefs.Fighter;
            var frame = def.Frame.Clone();
            frame.WingArea *= 1.3f;
            var fbw = def.Fbw.Clone();
            fbw.MaxG = 6.5f;
            var std = EmDiagram.For(def.Frame, def.Fbw, 4000f, def.Fuel, 0f, 0f);
            var radius = EmDiagram.For(frame, fbw, 4000f, def.Fuel, 0f, 0f);
            Assert.That(radius.CornerSpeed, Is.LessThan(std.CornerSpeed));
            Assert.That(radius.MaxG, Is.EqualTo(6.5f));
        }
    }
}
