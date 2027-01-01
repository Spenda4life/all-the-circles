using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The engine (spool, thrust lapse) and the fly-by-wire's g and alpha limits, against Airframe and FlyByWire.</summary>
    public class EngineAndLimitTests
    {
        private static FlightBody Jet(float speed = 200f, float alt = 2000f)
        {
            var b = new FlightBody();
            b.Reset(new Vector3(0, alt, 0), SimMath.Forward, speed);
            return b;
        }

        private static void Fly(FlightBody b, float seconds, PilotInput input = default, Action each = null)
        {
            b.Input = input;
            int n = (int)MathF.Round(seconds * FlightBody.StepRate);
            for (int i = 0; i < n; i++) { b.Step(); each?.Invoke(); }
        }

        // ------------------------------------------------------------------ thrust

        [Test]
        public void ThrustLapsesWithAirDensity()
        {
            var b = new FlightBody { Power = 1f };
            var f = b.Frame;
            Assert.That(b.Thrust(Atmosphere.SeaLevelDensity, 1f, 0f), Is.EqualTo(f.DryThrust).Within(1f), "full dry at sea level");
            b.Power = 2f;
            Assert.That(b.Thrust(Atmosphere.SeaLevelDensity, 1f, 0f), Is.EqualTo(f.BurnerThrust).Within(1f), "full burner at sea level");
            b.Power = 1.5f;
            Assert.That(b.Thrust(Atmosphere.SeaLevelDensity, 1f, 0f), Is.EqualTo((f.DryThrust + f.BurnerThrust) / 2f).Within(1f));

            b.Power = 1f;
            float ratio = Atmosphere.Density(8000f) / Atmosphere.SeaLevelDensity;
            float high = b.Thrust(Atmosphere.Density(8000f), 1f, 0f);
            Assert.That(high, Is.EqualTo(f.DryThrust * MathF.Pow(ratio, 0.75f)).Within(1f), "density ratio to the 0.75");
            Assert.That(high / f.DryThrust, Is.InRange(0.50f, 0.56f), "about half the thrust at 8 km");
        }

        /// <summary>From 36,000 ft thrust falls faster, so no jet holds the heights the rate jet used to (88,000 ft; owner, 2026-12-30).</summary>
        [Test]
        public void ThinAirEndsTheClimb()
        {
            float edge = FlightBody.Lapse(Atmosphere.Density(11000f));
            Assert.That(FlightBody.Lapse(Atmosphere.Density(11010f)) / edge, Is.InRange(0.99f, 1f), "no step at 36,000 ft");
            foreach (var def in AircraftDefs.All)
            {
                bool Holds(float height)
                {
                    var d = EmDiagram.For(def.Frame, def.Fbw, height, 0f, 0f, null, 900f, 5f);
                    return d.TopSpeed > 0f;
                }
                Assert.That(Holds(14000f), Is.True, $"{def.Name} holds 46,000 ft");
                Assert.That(Holds(18000f), Is.False, $"{def.Name} does not hold 59,000 ft");
            }
        }

        /// <summary>Less thrust slow (no ram recovery), mostly the burner's, rising to all of it at RamMach and staying there: the burner in a hard turn (issue #116).</summary>
        [Test]
        public void ThrustGrowsWithMach()
        {
            var b = new FlightBody { Power = 2f };
            var f = b.Frame;
            float pulling = f.LeadingEdgeStart;
            float rho = Atmosphere.SeaLevelDensity;
            float still = f.DryThrust * f.StaticDryShare + (f.BurnerThrust - f.DryThrust) * f.StaticBurnerShare;
            Assert.That(b.Thrust(rho, 0f, pulling), Is.EqualTo(still).Within(1f), "standing still: the static shares");
            Assert.That(b.Thrust(rho, f.RamMach, pulling), Is.EqualTo(f.BurnerThrust).Within(1f), "all of it at RamMach");
            Assert.That(b.Thrust(rho, 1.5f, pulling), Is.EqualTo(f.BurnerThrust).Within(1f), "and no more faster: top speed is unchanged");
            float slow = b.Thrust(rho, 0.2f, pulling), mid = b.Thrust(rho, 0.45f, pulling);
            Assert.That(slow, Is.LessThan(mid));
            Assert.That(mid, Is.LessThan(f.BurnerThrust));
            Assert.That(mid - slow, Is.GreaterThan(b.Thrust(rho, f.RamMach, pulling) - b.Thrust(rho, f.RamMach - 0.25f, pulling)), "rises fastest when slow");
            b.Power = 1f;
            Assert.That(b.Thrust(rho, 0.2f, pulling) / f.DryThrust, Is.GreaterThan(slow / f.BurnerThrust), "dry power loses less of its thrust slow");
        }

        [Test]
        public void TheBurnerBoostIsForAJetFlyingClean()
        {
            var b = new FlightBody { Power = 2f };
            var f = b.Frame;
            float rho = Atmosphere.SeaLevelDensity, mid = f.RamMach / 2f, all = f.BurnerThrust - f.DryThrust;
            float clean = b.Thrust(rho, mid, 0.05f), hard = b.Thrust(rho, mid, f.LeadingEdgeStart);
            Assert.That(clean - hard, Is.EqualTo(f.BurnerBoost * all).Within(1f), "all of it climbing, none at the buffet onset");
            Assert.That(b.Thrust(rho, 0f, 0f), Is.EqualTo(b.Thrust(rho, 0f, f.LeadingEdgeStart)).Within(1f), "none standing still");
            Assert.That(b.Thrust(rho, f.RamMach, 0f), Is.EqualTo(f.BurnerThrust).Within(1f), "none at RamMach: top speed is unchanged");
            b.Power = 1f;
            Assert.That(b.Thrust(rho, mid, 0.05f), Is.EqualTo(b.Thrust(rho, mid, f.LeadingEdgeStart)).Within(1f), "none on dry power");
        }

        /// <summary>Low and slow, the burner gets a radius jet its speed back (owner's ask, 2026-12-23), still later than a rate jet.</summary>
        [Test]
        public void TheRadiusJetGetsItsSpeedBackOnTheBurner()
        {
            float Seconds(AircraftType type)
            {
                var def = AircraftDefs.Get(type);
                var b = new FlightBody { Frame = def.Frame, Fbw = def.Fbw };
                b.Reset(new Vector3(0, 1000f, 0), SimMath.Forward, 118f); // 230 kt
                float t = 0f;
                for (; b.Speed < 252f && t < 30f; t += FlightBody.StepTime) Fly(b, FlightBody.StepTime, new PilotInput { Throttle = 1f }); // 490 kt
                return t;
            }
            float radius = Seconds(AircraftType.RadiusJet), rate = Seconds(AircraftType.RateJet);
            TestContext.WriteLine($"230 to 490 kt: radius jet {radius:0.0} s, rate jet {rate:0.0} s");
            Assert.That(radius, Is.LessThan(11.5f), "13.6 s before");
            Assert.That(rate, Is.LessThan(radius), "the rate jet still wins it back first, if barely: its 20% weaker engine makes slowing down cost it (owner, 2026-12-30)");
        }

        // ------------------------------------------------------------------ spool

        /// <summary>Power moves toward the throttle on a lag: 1 - e^-2.2 (89%) of the way after SpoolTime.</summary>
        [TestCase(1f, TestName = "EngineSpoolsUpToTheBurner")]
        [TestCase(-1f, TestName = "EngineSpoolsDownToIdle")]
        public void EngineSpools(float throttle)
        {
            var b = Jet();
            if (throttle < 0f) { Fly(b, 4f, new PilotInput { Throttle = 1f }); }
            float from = b.Power, to = throttle > 0f ? 2f : 0.05f;
            float Share() => (b.Power - from) / (to - from);

            Fly(b, 0.1f, new PilotInput { Throttle = throttle });
            Assert.That(Share(), Is.LessThan(0.3f), "not instant");
            Fly(b, b.Frame.SpoolTime - 0.1f, new PilotInput { Throttle = throttle });
            Assert.That(Share(), Is.EqualTo(1f - MathF.Exp(-2.2f)).Within(0.02f), "most of the way after SpoolTime");
            Fly(b, 3f * b.Frame.SpoolTime, new PilotInput { Throttle = throttle });
            Assert.That(Share(), Is.GreaterThan(0.99f), "there soon after");
        }

        [TestCase(0f, 0.36f, TestName = "ThrottleReleasedIsCruisePower")]
        [TestCase(0.6f, 1f, TestName = "ThrottleAtSixtyPercentIsFullDry")]
        [TestCase(0.8f, 1.5f, TestName = "ThrottleBeyondSixtyPercentLightsTheBurner")]
        [TestCase(1f, 2f, TestName = "ThrottleFullIsFullBurner")]
        [TestCase(-1f, 0.05f, TestName = "ThrottleBelowZeroIsIdle")]
        [TestCase(PilotInput.SlowDown, 0.05f, TestName = "SlowDownIsIdle")]
        public void ThrottleSetsPower(float throttle, float power)
        {
            var b = Jet();
            Assume.That(b.Fbw.CruiseThrottle, Is.EqualTo(0.36f));
            Fly(b, 5f, new PilotInput { Throttle = throttle });
            Assert.That(b.Power, Is.EqualTo(power).Within(0.01f));
            Assert.That(b.Burner, Is.EqualTo(power > 1.02f));
        }

        /// <summary>The held slow-down button (owner's ask, 2026-12-22): slows at once, where idle alone barely does, and lets go cleanly.</summary>
        [Test]
        public void TheSpeedBrakeSlowsTheJetAndIdleBarelyDoes([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            FlightBody After(float throttle)
            {
                var def = AircraftDefs.Get(type);
                var b = new FlightBody { Frame = def.Frame, Fbw = def.Fbw };
                b.Reset(new Vector3(0, 2000f, 0), SimMath.Forward, 220f);
                Fly(b, 5f, new PilotInput { Throttle = throttle });
                return b;
            }
            Assert.That(After(-1f).Speed, Is.InRange(200f, 218f), "idle alone");
            var braked = After(PilotInput.SlowDown);
            Assert.That(braked.Speed, Is.InRange(140f, 167f), "with the speed brake");
            Assert.That(MathF.Abs(braked.Position.Y - 2000f), Is.LessThan(100f), "it holds its flight path");
            Assert.That(braked.InStall, Is.False);
            float slow = braked.Speed;
            Fly(braked, 5f, new PilotInput { Throttle = 0.6f });
            Assert.That(braked.BrakeDeceleration, Is.Zero);
            Assert.That(braked.Speed, Is.GreaterThan(slow), "let go, it speeds up again");
        }

        // ------------------------------------------------------------------ fly-by-wire limits

        [Test]
        public void FullPullHoldsTheGLimitWhileFast()
        {
            var b = Jet(320f);
            float peak = 0f, low = float.MaxValue;
            Fly(b, 0.8f, new PilotInput { Pitch = 1f, Throttle = 1f }, () => peak = MathF.Max(peak, b.G));
            Fly(b, 1.2f, new PilotInput { Pitch = 1f, Throttle = 1f }, () => { peak = MathF.Max(peak, b.G); low = MathF.Min(low, b.G); });
            Assert.That(peak, Is.LessThan(b.Fbw.MaxG + 0.5f), "never past the limit");
            Assert.That(low, Is.GreaterThan(b.Fbw.MaxG - 1f), "and held there, not just touched");
        }

        [Test]
        public void FullPushHoldsTheNegativeGLimit()
        {
            var b = Jet(320f);
            float least = 0f;
            Fly(b, 1.5f, new PilotInput { Pitch = -1f, Throttle = 1f }, () => least = MathF.Min(least, b.G));
            Assert.That(least, Is.GreaterThan(b.Fbw.MinG - 0.5f), "never past the negative limit");
            Assert.That(least, Is.LessThan(b.Fbw.MinG + 0.5f), "and reaches it");
        }

        /// <summary>The limit is the flight computer's, not the airframe's: lower it and the jet obeys.</summary>
        [Test]
        public void ALowerGLimitIsObeyed()
        {
            var b = Jet(300f);
            b.Fbw.MaxG = 5f;
            float peak = 0f;
            Fly(b, 2f, new PilotInput { Pitch = 1f, Throttle = 1f }, () => peak = MathF.Max(peak, b.G));
            Assert.That(peak, Is.EqualTo(5f).Within(0.5f));
        }

        [Test]
        public void SlowFullPullStopsAtTheAlphaLimitShortOfTheStall()
        {
            var b = Jet(95f);
            float alpha = 0f;
            Fly(b, 3f, new PilotInput { Pitch = 1f, Throttle = 1f }, () => alpha = MathF.Max(alpha, b.Alpha));
            Assert.That(alpha, Is.EqualTo(b.PullLimit).Within(0.04f), "flies at the alpha limit");
            Assert.That(alpha, Is.LessThan(b.Frame.BreakAngle), "short of where the wing lets go");
        }

        [Test]
        public void ALowerPullLimitIsObeyed()
        {
            var b = Jet(95f);
            b.Fbw.PullShare = 0.3f / b.Frame.Lift.CriticalAngle;
            float alpha = 0f;
            Fly(b, 3f, new PilotInput { Pitch = 1f, Throttle = 1f }, () => alpha = MathF.Max(alpha, b.Alpha));
            Assert.That(alpha, Is.EqualTo(0.3f).Within(0.04f));
        }

        /// <summary>
        /// Slow, the elevator is weak and slow to swing, so the flight computer approaches the alpha limit no faster than it
        /// can stop: one approach, no overshoot past the limit and no wobble back (#30).
        /// </summary>
        [Test]
        public void SlowFullPushSettlesAtTheNegativeAlphaLimit(
            [Values(80f, 95f, 110f, 130f)] float speed, [Values(1000f, 5000f, 9000f)] float altitude)
        {
            var b = Jet(speed, altitude);
            float worst = float.MaxValue, highSince = float.MinValue, fallBack = 0f, noseUp = 0f;
            Fly(b, 3f, new PilotInput { Pitch = -1f, Throttle = 1f }, () =>
            {
                if (b.Alpha < worst) { worst = b.Alpha; highSince = b.Alpha; }
                highSince = MathF.Max(highSince, b.Alpha);
                fallBack = MathF.Max(fallBack, highSince - b.Alpha);
                noseUp = MathF.Max(noseUp, b.PitchRate);
            });
            Assert.That(worst, Is.GreaterThan(b.Fbw.MinAlpha - 0.04f), "never far past the limit");
            Assert.That(noseUp, Is.LessThan(0.02f), "the nose never swings back up: one approach");
            Assert.That(fallBack, Is.LessThan(0.005f), "alpha does not wobble back down once it has turned");
            // It ends on whichever limit binds: alpha when slow, the g limit once the dive has built speed.
            bool onAlpha = MathF.Abs(b.Alpha - b.Fbw.MinAlpha) < 0.02f, onG = MathF.Abs(b.G - b.Fbw.MinG) < 0.2f;
            Assert.That(onAlpha || onG, Is.True, $"settles on a limit (alpha {b.Alpha:F3}, g {b.G:F2})");
        }

        /// <summary>The flight computer's limits as shipped: docs/design.md and the bots' pull-out (the airframe's full 9 g) rely on them.</summary>
        [Test]
        public void TheLimitsAreTheOnesTheDesignStates()
        {
            var c = new FlyByWire();
            Assert.That(c.MaxG, Is.EqualTo(9f));
            Assert.That(c.MinG, Is.EqualTo(-3f));
            Assert.That(c.MaxAlpha, Is.LessThan(new Airframe().BreakAngle), "the alpha limit sits short of the stall");
        }
    }
}
