using System;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Over-pulling bleeds speed (issue #116): the done criteria's bands for the default jet at 4,000 m, full
    /// burner, measured by the harness's turn section (tools/BalanceHarness/Jets.cs, <see cref="Jets.MeasureTurns"/>).
    /// "Before" is the jet without suction loss and with Mach-independent thrust: 29.7 deg/s best turn, 405 / 313 m/s top
    /// speed on burner / dry, 195 m/s cruise.
    /// </summary>
    public class TurnPerformanceTests
    {
        static Jets.Turns _turns;
        static Jets.Performance _perf;

        [OneTimeSetUp]
        public void Measure()
        {
            var std = Jets.All.First(v => v.Name == "Standard");
            _turns = Jets.MeasureTurns(std);
            _perf = Jets.Measure(std);
            var t = _turns;
            TestContext.Progress.WriteLine($"REPORT turns: corner {t.CornerSpeed:0}, peak {t.PeakTurn:0.0} deg/s, bleed {t.Bleed:0} kt/s, limit {t.LimiterTurn:0.0} " +
                $"(after {t.LimiterLaterMax:0.0}) at {t.LimiterSpeed:0}, sustained {t.SustainedTurn:0.0} at {t.SustainedSpeed:0}, " +
                $"full {string.Join("/", t.FullDeg.Select(d => d.ToString("0")))}, hold {string.Join("/", t.HoldDeg.Select(d => d.ToString("0")))}, " +
                $"cruise {t.CruiseSpeed:0}, top {_perf.TopSpeed:0} / dry {_perf.DryTopSpeed:0}");
        }

        [Test]
        public void TheInstantaneousTurnIsUnchanged() =>
            Assert.That(_turns.PeakTurn, Is.EqualTo(29.7f).Within(1f), "lift is not touched: the best turn at the corner speed");

        [Test]
        public void FullStickBleedsThroughTheCorner() =>
            Assert.That(_turns.Bleed, Is.GreaterThanOrEqualTo(35f), "kt/s lost on full stick through the corner speed (25 before)");

        [Test]
        public void TheLimiterIsNoFreeLunch()
        {
            Assert.That(_turns.LimiterTurn, Is.LessThan(0.7f * _turns.SustainedTurn), "20 s on the alpha limit: under 70% of the best sustained turn (113% before)");
            Assert.That(_turns.LimiterLaterMax, Is.LessThan(0.7f * _turns.SustainedTurn), "and it never comes back while the stick is held");
        }

        [Test]
        public void TheSustainedTurnSurvives()
        {
            Assert.That(_turns.SustainedTurn, Is.GreaterThanOrEqualTo(16f));
            Assert.That(_turns.SustainedSpeed / _turns.CornerSpeed, Is.InRange(1f, 1.3f), "at a speed a little above the corner");
        }

        [Test]
        public void OverPullingWinsTheFirstSecondsAndLosesTheFight()
        {
            Assert.That(_turns.FullDeg[0] - _turns.HoldDeg[0], Is.GreaterThanOrEqualTo(30f), "10 s: full stick at least 30 deg ahead");
            Assert.That(_turns.HoldDeg[2] - _turns.FullDeg[2], Is.GreaterThanOrEqualTo(30f), "40 s: at least 30 deg behind");
        }

        [Test]
        public void NothingElseMovesMuch()
        {
            Assert.That(_perf.TopSpeed, Is.EqualTo(405f).Within(405f * 0.03f), "top speed on the burner");
            Assert.That(_perf.DryTopSpeed, Is.EqualTo(313f).Within(313f * 0.03f), "top speed on dry power");
            Assert.That(_turns.CruiseSpeed, Is.EqualTo(195f).Within(195f * 0.05f), "cruise, triggers released");
        }

        /// <summary>The shake starts where the drag rise does: shaking means paying.</summary>
        [Test]
        public void TheBuffetStartsWithTheDragRise()
        {
            var b = new FlightBody();
            float onset = b.Frame.LeadingEdgeStart;
            Assert.That(b.BuffetAt(onset - 0.01f), Is.EqualTo(0f));
            Assert.That(b.BuffetAt(onset + 0.02f), Is.GreaterThan(0f));
            Assert.That(b.BuffetAt(b.Fbw.MaxAlpha), Is.EqualTo(1f).Within(1e-4f), "full shake at the alpha limit");
            float cl = b.LiftCoefficient(onset - 0.01f);
            Assert.That(b.Frame.LiftDrag(onset - 0.01f, 1f), Is.EqualTo(b.Frame.InducedDrag * cl * cl).Within(1e-6f), "below the onset: the parabola");
            float a = b.Frame.LeadingEdgeFull;
            b.Frame.SuctionLost = 1f;
            cl = b.Frame.Lift.Slope * a;
            Assert.That(b.Frame.LiftDrag(a, 1f), Is.EqualTo(cl * MathF.Tan(a)).Within(1e-4f), "suction all gone: CL tan(alpha)");
        }

        /// <summary>The keyboard's eased pull, with Ctrl (<see cref="FlightBody.BuffetStick"/>) holds the wing at the buffet onset, under the g limit.</summary>
        [Test]
        public void TheEasedKeyboardPullStopsAtTheBuffet([Values(150f, 200f, 300f)] float speed)
        {
            var b = new FlightBody();
            b.Reset(new Vector3(0, 4000f, 0), SimMath.Forward, speed);
            b.Power = 2f;
            float peakAlpha = 0f, peakG = 0f;
            for (int i = 0; i < 2 * FlightBody.StepRate; i++)
            {
                b.Input = new PilotInput { Pitch = b.BuffetStick(), Throttle = 1f };
                b.Step();
                if (i > FlightBody.StepRate / 2) { peakAlpha = Math.Max(peakAlpha, b.Alpha); peakG = Math.Max(peakG, b.G); }
            }
            Assert.That(peakAlpha, Is.LessThan(b.Frame.LeadingEdgeStart + 1f * SimMath.Deg2Rad), "no deeper than the onset");
            Assert.That(peakG, Is.LessThan(b.Fbw.MaxG + 0.3f));
            if (speed < 220f) Assert.That(peakAlpha, Is.GreaterThan(b.Frame.LeadingEdgeStart - 2f * SimMath.Deg2Rad), "slow, it pulls right up to the onset");
        }
    }
}
