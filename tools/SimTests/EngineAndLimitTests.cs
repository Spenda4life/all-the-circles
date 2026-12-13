using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The engine (spool, thrust lapse, fuel burn) and the fly-by-wire's g and alpha limits, against Airframe and FlyByWire.</summary>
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
            Assert.That(b.Thrust(Atmosphere.SeaLevelDensity, 1f), Is.EqualTo(f.DryThrust).Within(1f), "full dry at sea level");
            b.Power = 2f;
            Assert.That(b.Thrust(Atmosphere.SeaLevelDensity, 1f), Is.EqualTo(f.BurnerThrust).Within(1f), "full burner at sea level");
            b.Power = 1.5f;
            Assert.That(b.Thrust(Atmosphere.SeaLevelDensity, 1f), Is.EqualTo((f.DryThrust + f.BurnerThrust) / 2f).Within(1f));

            b.Power = 1f;
            float ratio = Atmosphere.Density(8000f) / Atmosphere.SeaLevelDensity;
            float high = b.Thrust(Atmosphere.Density(8000f), 1f);
            Assert.That(high, Is.EqualTo(f.DryThrust * MathF.Pow(ratio, 0.75f)).Within(1f), "density ratio to the 0.75");
            Assert.That(high / f.DryThrust, Is.InRange(0.50f, 0.56f), "about half the thrust at 8 km");

            b.Fuel = 0f;
            Assert.That(b.Thrust(Atmosphere.SeaLevelDensity, 1f), Is.EqualTo(0f), "no fuel, no thrust");
        }

        /// <summary>Less thrust slow (no ram recovery), mostly the burner's, rising to all of it at RamMach and staying there (issue #116).</summary>
        [Test]
        public void ThrustGrowsWithMach()
        {
            var b = new FlightBody { Power = 2f };
            var f = b.Frame;
            float rho = Atmosphere.SeaLevelDensity;
            float still = f.DryThrust * f.StaticDryShare + (f.BurnerThrust - f.DryThrust) * f.StaticBurnerShare;
            Assert.That(b.Thrust(rho, 0f), Is.EqualTo(still).Within(1f), "standing still: the static shares");
            Assert.That(b.Thrust(rho, f.RamMach), Is.EqualTo(f.BurnerThrust).Within(1f), "all of it at RamMach");
            Assert.That(b.Thrust(rho, 1.5f), Is.EqualTo(f.BurnerThrust).Within(1f), "and no more faster: top speed is unchanged");
            float slow = b.Thrust(rho, 0.2f), mid = b.Thrust(rho, 0.45f);
            Assert.That(slow, Is.LessThan(mid));
            Assert.That(mid, Is.LessThan(f.BurnerThrust));
            Assert.That(mid - slow, Is.GreaterThan(b.Thrust(rho, f.RamMach) - b.Thrust(rho, f.RamMach - 0.25f)), "rises fastest when slow");
            b.Power = 1f;
            Assert.That(b.Thrust(rho, 0.2f) / f.DryThrust, Is.GreaterThan(slow / f.BurnerThrust), "dry power loses less of its thrust slow");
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
        public void ThrottleSetsPower(float throttle, float power)
        {
            var b = Jet();
            Assume.That(b.Fbw.CruiseThrottle, Is.EqualTo(0.36f));
            Fly(b, 5f, new PilotInput { Throttle = throttle });
            Assert.That(b.Power, Is.EqualTo(power).Within(0.01f));
            Assert.That(b.Burner, Is.EqualTo(power > 1.02f));
        }

        // ------------------------------------------------------------------ fuel

        private static float Burnt(float throttle, float seconds, float alt = 4000f)
        {
            var b = Jet(alt: alt);
            Fly(b, 3f, new PilotInput { Throttle = throttle }); // spool first
            float before = b.Fuel;
            Fly(b, seconds, new PilotInput { Throttle = throttle });
            return before - b.Fuel;
        }

        [Test]
        public void FuelBurnsAtTheRatedFlowAndTheBurnerBurnsFaster()
        {
            var f = new Airframe();
            Assume.That(f.FuelRatedAltitude, Is.EqualTo(4000f), "Burnt flies at the rated height");
            float dry = Burnt(0.6f, 10f), burner = Burnt(1f, 10f), cruise = Burnt(0f, 10f);
            Assert.That(dry, Is.EqualTo(f.DryFuelFlow * 10f).Within(f.DryFuelFlow * 10f * 0.02f), "kg/s at full dry");
            Assert.That(burner, Is.EqualTo(f.BurnerFuelFlow * 10f).Within(f.BurnerFuelFlow * 10f * 0.02f), "kg/s at full burner");
            Assert.That(burner / dry, Is.GreaterThan(5f), "the burner drinks over five times as fast");
            Assert.That(cruise, Is.EqualTo(new FlyByWire().CruiseThrottle * f.DryFuelFlow * 10f).Within(0.3f), "cruise burns its share of dry");
        }

        /// <summary>Away from the rated height the flow is the rated flow times the density ratio to the 0.75, as thrust lapses (#114).</summary>
        [TestCase(8000f)]
        [TestCase(0f)]
        public void FuelFlowLapsesWithAirDensityLikeThrust(float alt)
        {
            var f = new Airframe();
            float ratio = MathF.Pow(Atmosphere.Density(alt) / Atmosphere.Density(f.FuelRatedAltitude), 0.75f);
            var b = Jet(alt: alt);
            foreach (float power in new[] { 0.36f, 1f, 2f })
            {
                b.Power = power;
                float rated = f.DryFuelFlow * Math.Min(power, 1f) + (f.BurnerFuelFlow - f.DryFuelFlow) * Math.Clamp(power - 1f, 0f, 1f);
                Assert.That(b.FuelFlow(Atmosphere.Density(alt)), Is.EqualTo(rated * ratio).Within(rated * ratio * 1e-4f), $"power {power}");
            }
            // And flown, not only computed: 10 s on the burner.
            float burner = Burnt(1f, 10f, alt);
            Assert.That(burner, Is.EqualTo(f.BurnerFuelFlow * ratio * 10f).Within(f.BurnerFuelFlow * ratio * 10f * 0.03f), "flown burner flow");
        }

        /// <summary>Above RamMach fuel per newton is the same at every height: height changes how much is burnt, not how well.</summary>
        [Test]
        public void FuelPerNewtonIsTheSameAtEveryHeightAboveRamMach()
        {
            var b = Jet();
            float mach = b.Frame.RamMach + 0.1f;
            foreach (float power in new[] { 0.36f, 1f, 2f })
            {
                b.Power = power;
                float Per(float alt) { float rho = Atmosphere.Density(alt); return b.FuelFlow(rho) / b.Thrust(rho, mach); }
                float rated = Per(4000f);
                foreach (float alt in new[] { 0f, 1000f, 8000f, 12000f })
                    Assert.That(Per(alt), Is.EqualTo(rated).Within(rated * 1e-4f), $"power {power} at {alt} m");
            }
        }

        /// <summary>The trace: a jet held level at 220 m/s for 300 s at 8,000 m has more fuel left than one at 1,000 m.</summary>
        [Test]
        public void HoldingSpeedHighBurnsLessThanLow()
        {
            float Left(float alt)
            {
                var b = Jet(220f, alt);
                int n = (int)MathF.Round(300f * FlightBody.StepRate);
                for (int i = 0; i < n; i++)
                {
                    // The harness's level hold (Jets.Step) and the autopilot's speed hold (Autopilot.HoldSpeed), no burner.
                    float climb = b.Velocity.Y, high = b.Position.Y - alt;
                    b.Input = new PilotInput
                    {
                        Pitch = SimMath.Clamp(-0.02f * climb - 0.002f * high, -0.5f, 0.5f),
                        Throttle = SimMath.Clamp(0.25f + (220f - b.Speed) * 0.025f, -1f, 0.6f),
                    };
                    b.Step();
                }
                Assert.That(b.Position.Y, Is.EqualTo(alt).Within(150f), $"held {alt} m");
                Assert.That(b.Speed, Is.EqualTo(220f).Within(10f), $"held 220 m/s at {alt} m");
                return b.Fuel;
            }
            float high = Left(8000f), low = Left(1000f);
            TestContext.WriteLine($"fuel left after 300 s at 220 m/s: 8,000 m {high:0} kg, 1,000 m {low:0} kg");
            Assert.That(high, Is.GreaterThan(low));
        }

        [Test]
        public void BurningFuelMakesTheJetLighter()
        {
            var b = Jet();
            b.Fuel = 1500f;
            float mass = b.Mass, bestTurn = b.BestTurnSpeed;
            Fly(b, 20f, new PilotInput { Throttle = 1f });
            float used = 1500f - b.Fuel;
            Assert.That(used, Is.GreaterThan(100f));
            Assert.That(mass - b.Mass, Is.EqualTo(used).Within(0.01f), "every kilogram burnt comes off the mass");
            Assert.That(b.Mass, Is.EqualTo(b.Frame.EmptyMass + b.Fuel + b.StoresMass).Within(0.01f));

            var heavy = Jet(); heavy.Fuel = heavy.Frame.MaxFuel;
            var light = Jet(); light.Fuel = 200f;
            Assert.That(light.BestTurnSpeed, Is.LessThan(heavy.BestTurnSpeed), "lighter turns best slower");
            Assert.That(light.BestTurnSpeed / heavy.BestTurnSpeed, Is.EqualTo(MathF.Sqrt(light.Mass / heavy.Mass)).Within(1e-3f));
            Fly(heavy, 5f, new PilotInput { Throttle = 1f });
            Fly(light, 5f, new PilotInput { Throttle = 1f });
            Assert.That(light.Speed, Is.GreaterThan(heavy.Speed + 2f), "and accelerates harder on the same thrust");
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
            Assert.That(alpha, Is.EqualTo(b.Fbw.MaxAlpha).Within(0.04f), "flies at the alpha limit");
            Assert.That(alpha, Is.LessThan(b.Frame.StallAngle), "short of the stall");
        }

        [Test]
        public void ALowerAlphaLimitIsObeyed()
        {
            var b = Jet(95f);
            b.Fbw.MaxAlpha = 0.3f;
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
            Assert.That(c.MaxAlpha, Is.LessThan(new Airframe().StallAngle), "the alpha limit sits short of the stall");
        }
    }
}
