using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Each jet's own aerodynamics as the six coefficients, and the stall and the buffet as what flow separation does to them
    /// (owner's ask, 2026-12-25).
    /// </summary>
    [NonParallelizable] // turns the jets' shared dev menu values
    public class AeroModelTests
    {
        private const float Deg = SimMath.Deg2Rad;

        private static FlightBody Slow(Airframe frame, FlyByWire fbw)
        {
            var b = new FlightBody { StoresMass = 300f, Frame = frame, Fbw = fbw };
            b.Reset(new Vector3(0f, 4000f, 0f), SimMath.Forward, 120f);
            return b;
        }

        private static IEnumerable<Tunable> Of(AircraftDef jet) => Tuning.All.Where(p => p.Page.StartsWith(Tuning.JetPage(jet, "")));

        /// <summary>Every one of a jet's sliders, moved: the other jet and the base jet stay exactly as they were.</summary>
        [Test]
        public void ChangingOneJetNeverMovesTheOther([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            AircraftDef mine = AircraftDefs.Get(type), other = AircraftDefs.Get(type == AircraftType.RateJet ? AircraftType.RadiusJet : AircraftType.RateJet);
            var sliders = Of(mine).ToList();
            Assert.That(sliders.Count, Is.GreaterThan(80), "every number of the jet has a slider");
            float[] Others() => Of(other).Select(p => p.Get()).ToArray();
            float[] before = Others();
            float slope = FlightDefaults.Frame.Lift.Slope;
            try
            {
                foreach (var p in sliders)
                {
                    float was = p.Get();
                    p.Set(was + 3f * p.Step <= p.Max ? was + 3f * p.Step : was - 3f * p.Step);
                    Assert.That(p.Get(), Is.Not.EqualTo(was), p.Page + ": " + p.Label + " does something");
                }
                Assert.That(Others(), Is.EqualTo(before));
                Assert.That(FlightDefaults.Frame.Lift.Slope, Is.EqualTo(slope));
            }
            finally { foreach (var p in sliders) p.Set(p.Default); }
        }

        [Test]
        public void TheCriticalAngleIsThePeakOfThePlot()
        {
            var c = new LiftCurve();
            Assert.That(c.CriticalAngle / Deg, Is.InRange(23.5f, 25f));
            Assert.That(c.MaxLift, Is.EqualTo(1.37f).Within(0.01f));
            for (float a = 0f; a < 90f; a += 0.5f) Assert.That(c.Steady(a * Deg), Is.LessThanOrEqualTo(c.MaxLift));
            for (int i = 0; i < LiftCurve.PointAngles.Length; i++)
                Assert.That(c.Steady(LiftCurve.PointAngles[i] * Deg), Is.EqualTo(c[i]).Within(0.012f), $"through the point at {LiftCurve.PointAngles[i]}");

            // Move the peak and the critical angle follows, with nothing else to set.
            c.Points = new[] { 0.7537f, 1f, 1.12f, 1.24f, 1.35f, 1.45f, 1.52f, 1.57f, 1.6f, 1.65f, 1.4f, 1.1f };
            Assert.That(c.CriticalAngle / Deg, Is.EqualTo(35f).Within(1f));
        }

        [Test]
        public void LiftIsLostOnlyAsTheFlowSeparates()
        {
            var c = new LiftCurve();
            float last = 1f;
            for (float a = 0f; a <= 90f; a += 1f)
            {
                float x = c.SteadyAttached(a * Deg);
                Assert.That(x, Is.InRange(0f, last), "more alpha, never better attached");
                Assert.That(c.Lift(a * Deg, x), Is.EqualTo(c.Steady(a * Deg)).Within(1e-3f), "the plot is what that much attached flow makes");
                last = x;
            }
            Assert.That(c.SteadyAttached(10f * Deg), Is.EqualTo(1f));
            Assert.That(c.Steady(10f * Deg), Is.EqualTo(c.Slope * 10f * Deg).Within(1e-3f), "attached: the straight line");
            Assert.That(c.SteadyAttached(60f * Deg), Is.LessThan(0.1f));
            Assert.That(c.Lift(30f * Deg, 0f), Is.EqualTo(c.SeparatedLift * MathF.Sin(60f * Deg)).Within(1e-4f));
        }

        [Test]
        public void TheBuffetIsSeparationAndNothingElse()
        {
            var b = new FlightBody { Frame = new Airframe() };
            var f = b.Frame;
            Assert.That(b.BuffetAt(f.LeadingEdgeStart - 0.01f), Is.Zero, "attached flow is smooth");
            float last = 0f;
            for (float a = f.LeadingEdgeStart + 0.01f; a < b.Fbw.MaxAlpha; a += 0.01f)
            {
                Assert.That(b.BuffetAt(a), Is.GreaterThanOrEqualTo(last));
                last = b.BuffetAt(a);
            }
            // A wing whose flow stays on, leading edge and all, doesn't shake at an angle where today's does.
            f.LeadingEdgeStart = 30f * Deg; f.LeadingEdgeFull = 40f * Deg;
            var p = f.Lift.Points;
            for (int i = 0; i < 6; i++) p[i] = f.Lift.Slope * LiftCurve.PointAngles[i] * Deg;
            f.Lift.Points = p;
            Assert.That(b.BuffetAt(22f * Deg), Is.Zero);
        }

        /// <summary>The same angle of attack flies attached on the way up and separated on the way back down.</summary>
        [Test]
        public void TheStallIsHysteresis()
        {
            var b = Slow(new Airframe(), new FlyByWire());
            b.Input = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = true };
            float up = -1f, down = -1f, angle = 20f * Deg;
            for (int i = 0; i < 10 * FlightBody.StepRate && down < 0f; i++)
            {
                b.Step();
                if (up < 0f && b.Alpha >= angle) up = b.Separated;
                if (b.InStall) b.Input = new PilotInput { Throttle = 1f };
                if (b.Stall >= 1f && b.Alpha <= angle) down = b.Separated;
            }
            Assert.That(up, Is.InRange(0f, 0.3f));
            Assert.That(down, Is.EqualTo(1f));
            for (int i = 0; i < 5 * FlightBody.StepRate && b.InStall; i++) b.Step();
            Assert.That(b.InStall, Is.False);
            Assert.That(Math.Abs(b.Alpha), Is.LessThan(b.Frame.ReattachAngle), "the flow is back only far below the critical angle");
        }

        /// <summary>The owner's ask (2027-01-02): no hump and shelf past the peak, and a stalled wing that keeps most of its lift, on one loop that closes.</summary>
        [Test]
        public void EachJetsLiftPlotAndItsStallAreOneSmoothLoop([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var f = AircraftDefs.Get(type).Frame;
            float Up(float deg) => f.Lift.Steady(deg * Deg);
            float Back(float deg) => f.CL(new AeroState { Alpha = deg * Deg, Stall = 1f });
            float peak = f.Lift.CriticalAngle / Deg, lets = f.BreakAngle / Deg, back = f.ReattachAngle / Deg;
            for (float a = peak + 1f; a <= 50f; a++) Assert.That(Up(a), Is.LessThan(Up(a - 1f) + 1e-4f), $"falls all the way from the peak ({a}°)");
            Assert.That(Back(lets), Is.InRange(0.55f * Up(lets), 0.8f * Up(lets)), "the stall takes a third of the lift, not most of it");
            for (float a = back + 3f; a < lets; a++) Assert.That(Back(a), Is.InRange(0.7f, Up(a)), $"below the plot, and never near nothing ({a}°)");
            Assert.That(Back(back), Is.EqualTo(Up(back)).Within(0.01f), "and back on it where the flow is");
        }

        /// <summary>Goman and Khrabrov's two times: a pull carries its lift past the plot. The jets have both at 0 for now.</summary>
        [Test]
        public void SeparationCanLagThePull()
        {
            float Least(float lag, float delay)
            {
                var b = Slow(new Airframe { SeparationLag = lag, SeparationDelay = delay }, new FlyByWire());
                b.Input = new PilotInput { Pitch = 1f, Throttle = 1f };
                while (b.Alpha < 0.38f) b.Step();
                return b.Separated;
            }
            Assert.That(Least(4.24f, 4.24f), Is.LessThan(Least(0f, 0f) - 0.02f));
        }

        [Test]
        public void TheRateAndControlTermsAreTheTextbooks()
        {
            var f = new Airframe { CLq = 5f, CYp = 0.1f, Clr = 0.2f, Cnp = -0.05f, Cnda = 0.01f, Cldr = 0.02f };
            var s = new AeroState { Attached = 1f };
            Assert.That((f.CL(s), f.CY(s), f.Cl(s), f.Cm(s), f.Cn(s)), Is.EqualTo((0f, 0f, 0f, 0f, 0f)), "nothing at rest in the flow");
            s.Q = 0.01f;
            Assert.That(f.CL(s), Is.EqualTo(0.05f).Within(1e-6f));
            Assert.That(f.Cm(s), Is.EqualTo(-0.045f).Within(1e-6f), "pitch damping");
            s = new AeroState { Attached = 1f, P = 0.1f };
            Assert.That((f.Cl(s), f.CY(s), f.Cn(s)), Is.EqualTo((-0.035f, 0.01f, -0.005f)).Using<(float, float, float)>((x, y) => Math.Abs(x.Item1 - y.Item1) + Math.Abs(x.Item2 - y.Item2) + Math.Abs(x.Item3 - y.Item3) < 1e-6f));
            s = new AeroState { Attached = 1f, Aileron = 0.1f, Rudder = 0.1f };
            Assert.That(f.Cl(s), Is.EqualTo(0.024f + 0.002f).Within(1e-6f));
            Assert.That(f.Cn(s), Is.EqualTo(0.012f + 0.001f).Within(1e-6f));
        }

        /// <summary>The flight computer solves the same moments, so a jet given the cross terms it never had still rolls and pulls as asked.</summary>
        [Test]
        public void TheFlightComputerKnowsTheCrossTerms()
        {
            var b = Slow(new Airframe { Clr = 0.1f, Cldr = 0.01f, Cnp = -0.03f, Cnda = -0.01f, Cm0 = 0.02f, CLde = 0.3f, CYdr = 0.1f }, new FlyByWire());
            b.Reset(new Vector3(0f, 4000f, 0f), SimMath.Forward, 220f);
            b.Input = new PilotInput { Roll = 1f, Throttle = 0.5f };
            for (int i = 0; i < 0.6f * FlightBody.StepRate; i++) b.Step();
            Assert.That(b.RollRate, Is.EqualTo(b.Fbw.RollRate).Within(0.4f));
            Assert.That(Math.Abs(b.Beta), Is.LessThan(2f * Deg));
            b.Reset(new Vector3(0f, 4000f, 0f), SimMath.Forward, 260f);
            b.Input = new PilotInput { Pitch = 1f, Throttle = 1f };
            float g = 0f;
            for (int i = 0; i < 1.5f * FlightBody.StepRate; i++) { b.Step(); g = Math.Max(g, b.G); }
            Assert.That(g, Is.EqualTo(b.Fbw.MaxG).Within(0.6f));
        }

        /// <summary>The main derivatives are cubics in angle of attack, set by their values at 0, 20, 40 and 60 degrees (owner, 2026-12-29).</summary>
        [Test]
        public void ADerivativeIsTheCubicThroughItsPoints()
        {
            var d = new Derivative(0.14f, 0.09f, -0.115f, -0.04f);
            for (int i = 0; i < 4; i++) Assert.That(d.At(Derivative.PointAngles[i] * Deg), Is.EqualTo(d[i]).Within(1e-5f));
            for (float a = 0f; a <= 60f; a += 5f)
            {
                float x = a * Deg;
                Assert.That(d.Coefficient(0) + x * (d.Coefficient(1) + x * (d.Coefficient(2) + x * d.Coefficient(3))), Is.EqualTo(d.At(x)).Within(1e-5f), "the coefficients the F1 menu shows");
            }
            Assert.That((d.At(-20f * Deg), d.At(90f * Deg)), Is.EqualTo((d.At(0f), d.At(60f * Deg))), "held outside the points");
            Derivative flat = 0.14f;
            for (float a = -90f; a <= 90f; a += 7f) Assert.That(flat.At(a * Deg), Is.EqualTo(0.14f), "a plain number is itself at every angle");
        }

        [Test]
        public void EachCurveHasItsFourSlidersAndMovesOnlyWhereItIsMoved([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var jet = AircraftDefs.Get(type);
            foreach (string name in Airframe.CurveNames)
            {
                var points = Tuning.CurvePoints(jet, name);
                Assert.That(points.Count, Is.EqualTo(4), name);
                for (int i = 0; i < 4; i++) Assert.That(points[i].Get(), Is.EqualTo(jet.Frame.Curve(name)[i]), $"{name} point {i}");
                Assert.That(jet.Frame.Curve(name).At(0f), Is.EqualTo(points[0].Get()));
            }
            var copy = jet.Frame.Clone();
            copy.Cnb[2] = 0.3f;
            Assert.That(jet.Frame.Cnb[2], Is.Not.EqualTo(0.3f), "a copy's curves are its own");
        }

        /// <summary>Control power and damping keep their sign over the whole curve: a surface never works backwards.</summary>
        [Test]
        public void TheJetsCurvesKeepTheirSigns([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var f = AircraftDefs.Get(type).Frame;
            for (float a = 0f; a <= 60f; a += 1f)
            {
                float x = a * Deg;
                Assert.That(Math.Min(f.Cmde.At(x), Math.Min(f.Clda.At(x), f.Cndr.At(x))), Is.GreaterThan(0.01f), $"surfaces at {a}");
                Assert.That(Math.Max(f.Cmq.At(x), Math.Max(f.Clp.At(x), f.Cnr.At(x))), Is.LessThan(0f), $"damping at {a}");
                Assert.That(f.Cma.At(x), Is.LessThan(0f), $"pitch stability at {a}: let go and the nose comes down");
            }
        }
    }
}
