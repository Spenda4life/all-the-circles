using System;
using System.Diagnostics;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The real flight model: physics sanity, and that the fly-by-wire does what the pilot asks.</summary>
    public class FlightBodyTests
    {
        private const float Deg = SimMath.Rad2Deg;

        private static FlightBody Jet(float speed = 180f, float alt = 2000f)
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

        private static void SetBank(FlightBody b, float degrees) =>
            b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -degrees / Deg));

        private static float Bank(FlightBody b) => MathF.Atan2(-b.Right.Y, b.Up.Y) * Deg;
        private static float Energy(FlightBody b) => b.Position.Y * SimMath.G + 0.5f * b.Speed * b.Speed;

        [Test]
        public void HandsOffFliesStraightAndLevel()
        {
            var b = Jet();
            Fly(b, 20f);
            Assert.That(b.Position.Y, Is.EqualTo(2000f).Within(60f));
            Assert.That(Bank(b), Is.EqualTo(0f).Within(0.5f));
            Assert.That(b.Beta * Deg, Is.EqualTo(0f).Within(0.1f));
            Assert.That(b.G, Is.EqualTo(1f).Within(0.1f));
        }

        /// <summary>
        /// Slow, the rudder is too weak to stop the nose as fast as it swings it: letting go of a roll used to leave the nose
        /// wagging from side to side, up to 9° for as long as the jet stayed slow (2026-12-24).
        /// </summary>
        [Test]
        public void SlowTheNoseSettlesAfterARoll([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type,
            [Values(50f, 60f, 80f)] float speed, [Values(0f, 1f)] float pull)
        {
            var def = AircraftDefs.Get(type);
            var b = new FlightBody { StoresMass = 200f, Frame = def.Frame, Fbw = def.Fbw };
            b.Reset(new Vector3(0, 3000f, 0), SimMath.Forward, speed);
            void Hold() { b.Velocity *= speed / b.Speed; b.Position.Y = 3000f; } // kept slow, or it flies out of it
            Fly(b, 2f, new PilotInput { Pitch = pull }, Hold);
            Fly(b, 0.5f, new PilotInput { Pitch = pull, Roll = 1f }, Hold);
            Fly(b, 4f, new PilotInput { Pitch = pull }, Hold);
            float low = float.MaxValue, high = float.MinValue;
            Fly(b, 2f, new PilotInput { Pitch = pull }, () => { Hold(); low = MathF.Min(low, b.Beta * Deg); high = MathF.Max(high, b.Beta * Deg); });
            TestContext.WriteLine($"REPORT slow roll {type} {speed} m/s pull {pull}: sideslip still swings {high - low:0.00} deg");
            Assert.That(high - low, Is.LessThan(1f));
        }

        /// <summary>
        /// A tap of the pull at gun-fight speed moves the nose a little and leaves it there. It used to throw it up by 10° or
        /// more and swing it back past where it started (2026-12-30: "the jets are flailing around at low speed").
        /// </summary>
        [Test]
        public void SlowATapOfThePullDoesNotBounceTheNose([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type,
            [Values(82f, 103f)] float speed)
        {
            var def = AircraftDefs.Get(type);
            var b = new FlightBody { StoresMass = 200f, Frame = def.Frame, Fbw = def.Fbw };
            b.Reset(new Vector3(0, 3000f, 0), SimMath.Forward, speed);
            void Hold() => b.Velocity *= speed / b.Speed;
            float Nose() => MathF.Asin(b.Forward.Y) * Deg;
            Fly(b, 3f, default, Hold);
            float start = Nose(), top = float.MinValue;
            Fly(b, 0.15f, new PilotInput { Pitch = 1f }, Hold);
            Fly(b, 1.5f, default, () => { Hold(); top = MathF.Max(top, Nose()); });
            TestContext.WriteLine($"REPORT tap {type} {speed} m/s: nose up {top - start:0.0} deg, back {top - Nose():0.0}");
            Assert.That(top - start, Is.InRange(0.5f, 6f), "a small move");
            Assert.That(top - Nose(), Is.LessThan(2f), "that stays");
        }

        [Test]
        public void AGlideNeverGainsEnergy()
        {
            var b = Jet(220f, 5000f);
            b.Frame.DryThrustToWeight = b.Frame.BurnerThrustToWeight = 0f; // engine out
            float last = Energy(b);
            var rng = new Random(4);
            for (int s = 0; s < 20; s++)
            {
                Fly(b, 0.5f, new PilotInput { Pitch = (float)rng.NextDouble() * 2 - 1, Roll = (float)rng.NextDouble() * 2 - 1 });
                Assert.That(Energy(b), Is.LessThan(last + 1f));
                last = Energy(b);
            }
        }

        [Test]
        public void DiveTradesHeightForSpeed()
        {
            var b = Jet(150f, 6000f);
            b.Rotation = SimMath.LookRotation(Vector3.Normalize(new Vector3(0, -1, 1)), SimMath.Up);
            b.Velocity = b.Forward * 150f;
            Fly(b, 10f);
            Assert.That(b.Position.Y, Is.LessThan(5200f));
            Assert.That(b.Speed, Is.GreaterThan(190f));
        }

        [Test]
        public void FullPullReachesTheGLimitFastAndTheAlphaLimitSlow()
        {
            var fast = Jet(230f);
            float peak = 0f;
            Fly(fast, 1.5f, new PilotInput { Pitch = 1f }, () => peak = MathF.Max(peak, fast.G));
            Assert.That(peak, Is.EqualTo(9f).Within(0.9f), "g limit");

            var slow = Jet(95f);
            float alpha = 0f;
            Fly(slow, 2f, new PilotInput { Pitch = 1f }, () => alpha = MathF.Max(alpha, slow.Alpha));
            Assert.That(alpha * Deg, Is.InRange(20f, 27f), "alpha limit, short of the stall");
        }

        [Test]
        public void FullPullAtAnySpeedStaysControlled([Values(60f, 90f, 130f, 180f, 260f, 380f)] float speed, [Values(500f, 4000f, 9000f)] float alt)
        {
            var b = Jet(speed, alt);
            float alpha = 0f, beta = 0f, g = 0f;
            Fly(b, 4f, new PilotInput { Pitch = 1f, Throttle = 1f }, () =>
            {
                alpha = MathF.Max(alpha, b.Alpha * Deg);
                beta = MathF.Max(beta, MathF.Abs(b.Beta) * Deg);
                g = MathF.Max(g, b.G);
            });
            Assert.That(alpha, Is.LessThan(32f));
            Assert.That(beta, Is.LessThan(6f));
            Assert.That(g, Is.LessThan(10.5f));
        }

        [Test]
        public void RollsAtTheAskedRateAndStopsWhenReleased()
        {
            var b = Jet(200f);
            Fly(b, 0.8f, new PilotInput { Roll = 1f });
            Assert.That(b.RollRate * Deg, Is.InRange(220f, 300f));
            Fly(b, 0.5f);
            Assert.That(MathF.Abs(b.RollRate) * Deg, Is.LessThan(8f));
            Assert.That(MathF.Abs(b.Beta) * Deg, Is.LessThan(3f), "stays coordinated");
        }

        [Test]
        public void RollsPointingStraightUpAndDown([Values(60f, 100f, 150f, 250f)] float speed, [Values(1f, -1f)] float vertical, [Values(0f, 0.3f)] float pull)
        {
            var b = Jet(speed, 5000f);
            b.Rotation = SimMath.LookRotation(new Vector3(0, vertical, 0), SimMath.Forward);
            b.Velocity = b.Forward * speed;
            float turned = 0f, slip = 0f;
            Fly(b, 1f, new PilotInput { Roll = 1f, Pitch = pull, Throttle = 1f }, () =>
            {
                turned += b.RollRate * FlightBody.StepTime * Deg;
                slip = MathF.Max(slip, MathF.Abs(b.Beta) * Deg);
            });
            TestContext.WriteLine($"REPORT vertical {vertical} {speed} m/s pull {pull}: rolled {turned:0} deg in 1 s, speed {b.Speed:0}, sideslip {slip:0.0}");
            // Pulling while slow, a faster roll would need more rudder than the jet has to keep it coordinated (yaw damping and
            // inertia coupling): it rolls slower, but cleanly.
            float needed = pull > 0f ? (speed < 90f ? 30f : 110f) : (speed < 90f ? 65f : 120f);
            Assert.That(turned, Is.GreaterThan(needed));
            Assert.That(slip, Is.LessThan(2f), "coordinated");
        }

        [Test]
        public void TurnsAreCoordinatedAutomatically()
        {
            var b = Jet();
            Fly(b, 0.45f, new PilotInput { Roll = 0.8f });
            Fly(b, 6f, new PilotInput { Pitch = 0.5f, Throttle = 1f });
            Assert.That(MathF.Abs(b.Beta) * Deg, Is.LessThan(1f));
        }

        [Test]
        public void ReleasedStickLevelsShallowBanksAndKeepsSteepOnes()
        {
            var b = Jet();
            SetBank(b, 25f);
            Fly(b, 5f);
            Assert.That(Bank(b), Is.EqualTo(0f).Within(2f));

            b = Jet();
            SetBank(b, 70f);
            Fly(b, 2f);
            Assert.That(Bank(b), Is.EqualTo(70f).Within(8f));
        }

        [Test]
        public void BankedTurnHoldsHeightWithoutPulling()
        {
            var b = Jet();
            b.Fbw.LevelStrength = 0f;
            SetBank(b, 35f);
            Fly(b, 8f, new PilotInput { Throttle = 0.2f });
            Assert.That(b.Position.Y, Is.EqualTo(2000f).Within(120f));
        }

        /// <summary>
        /// Slow and pulling, a full roll (or a roll reversal) used to throw the jet into 20-45° of sideslip and rock it side
        /// to side. The flight computer now keeps rolls within what the rudder can coordinate.
        /// </summary>
        [Test]
        public void HardRollsWhileSlowDontDepart([Values(80f, 100f, 130f)] float speed, [Values(0, 1, 2)] int manoeuvre)
        {
            var b = Jet(speed, manoeuvre == 2 ? 3000f : 6000f);
            if (manoeuvre < 2) SetBank(b, 180f);
            Func<float, PilotInput> stick = manoeuvre switch
            {
                0 => t => new PilotInput { Roll = t < 1.2f ? 1f : 0f },                          // roll upright
                1 => t => new PilotInput { Roll = t < 1.2f ? 1f : 0f, Pitch = t < 2f ? 1f : 0f }, // and pull through
                _ => t => new PilotInput { Pitch = 1f, Roll = t < 1f ? -1f : t < 2f ? 1f : t < 3f ? -1f : 0f }, // reversals at full pull
            };
            float peak = 0f, t0 = 0f;
            for (int i = 0; i < 6 * FlightBody.StepRate; i++)
            {
                b.Input = stick(t0);
                b.Step();
                t0 += FlightBody.StepTime;
                peak = MathF.Max(peak, MathF.Abs(b.Beta) * Deg);
            }
            TestContext.WriteLine($"REPORT hard roll {speed} m/s manoeuvre {manoeuvre}: worst sideslip {peak:0.0}");
            Assert.That(peak, Is.LessThan(15f), "sideslip stays small (it was 20-45° before)");
            Assert.That(MathF.Abs(b.Beta) * Deg, Is.LessThan(1.5f), "and it settles");
        }

        /// <summary>
        /// There is no yaw input (#115): every turn is coordinated by the flight computer. Steady banked turns and full-stick
        /// roll reversals while pulling stay within 2° of sideslip across the speed range.
        /// </summary>
        [Test]
        public void TurnsAndReversalsStayCoordinatedWithoutYaw([Values(100f, 170f, 300f)] float speed, [Values(0, 1)] int manoeuvre)
        {
            var b = Jet(speed, 4000f);
            Func<float, PilotInput> stick = manoeuvre == 0
                ? t => new PilotInput { Roll = t < 0.4f ? 1f : 0f, Pitch = t < 0.4f ? 0f : 0.6f, Throttle = 1f }       // roll in, then a steady pulled turn
                : t => new PilotInput { Pitch = 1f, Roll = t < 1f ? -1f : t < 2.5f ? 1f : t < 4f ? -1f : 0f, Throttle = 1f }; // reversals at full pull
            float peak = 0f, t0 = 0f;
            for (int i = 0; i < 6 * FlightBody.StepRate; i++)
            {
                b.Input = stick(t0);
                b.Step();
                t0 += FlightBody.StepTime;
                peak = MathF.Max(peak, MathF.Abs(b.Beta) * Deg);
            }
            TestContext.WriteLine($"REPORT coordination {(manoeuvre == 0 ? "steady turn" : "reversals")} {speed} m/s at 4000 m: worst sideslip {peak:0.00} deg");
            Assert.That(peak, Is.LessThan(2f));
        }

        [Test]
        public void SlowJetDropsItsNoseAndFliesOutOfIt()
        {
            var b = Jet(35f, 4000f);
            Fly(b, 18f, new PilotInput { Throttle = 0.6f }); // slow, the engine makes less (#116)
            Assert.That(b.Speed, Is.GreaterThan(90f));
            Assert.That(b.Alpha * Deg, Is.LessThan(20f));
        }

        [Test]
        public void TailSlideRecovers()
        {
            var b = Jet(40f, 6000f);
            b.Rotation = SimMath.LookRotation(Vector3.Normalize(new Vector3(0, 1, 0.02f)), SimMath.Up);
            b.Velocity = new Vector3(0, 40, 0);
            Fly(b, 25f, new PilotInput { Throttle = 0.6f });
            Assert.That(b.Speed, Is.GreaterThan(80f));
            Assert.That(MathF.Abs(b.Alpha) * Deg, Is.LessThan(27f));
        }

        [Test]
        public void RandomStickNeverBlowsUp([Range(1, 8)] int seed)
        {
            var rng = new Random(seed);
            var b = Jet(60f + seed * 40f, 8000f);
            float worst = 0f;
            for (int i = 0; i < 200; i++)
                Fly(b, 0.25f, new PilotInput { Pitch = (float)rng.NextDouble() * 2 - 1, Roll = (float)rng.NextDouble() * 2 - 1, Throttle = (float)rng.NextDouble() },
                    () => worst = MathF.Max(worst, float.IsFinite(b.Position.X + b.Velocity.Y + b.Rotation.W) ? b.Rates.Length() : 999f));
            Assert.That(worst, Is.LessThan(12f));
        }

        [Test]
        public void SameInputsGiveTheSameFlight()
        {
            FlightBody Run() { var b = Jet(); Fly(b, 3f, new PilotInput { Pitch = 0.7f, Roll = 0.3f }); Fly(b, 3f, new PilotInput { Roll = -0.5f, Throttle = 1f }); return b; }
            Assert.That(Run().Position, Is.EqualTo(Run().Position));
        }

        [Test]
        public void PerformanceReport()
        {
            foreach (float alt in new[] { 1000f, 4000f, 8000f })
            {
                var top = Jet(250f, alt);
                Fly(top, 120f, new PilotInput { Throttle = 1f });
                var cruise = Jet(180f, alt);
                Fly(cruise, 120f, default);
                TestContext.WriteLine($"REPORT alt {alt}: burner top {top.Speed:0} m/s (M{top.Mach:0.00}), cruise {cruise.Speed:0} m/s");
                float best = 0f, atV = 0f;
                for (float v = 90f; v <= 300f; v += 10f)
                {
                    var b = Jet(v, alt);
                    SetBank(b, 80f);
                    Fly(b, 0.8f, new PilotInput { Pitch = 1f });
                    Vector3 d0 = b.Velocity;
                    Fly(b, 0.2f, new PilotInput { Pitch = 1f });
                    float rate = SimMath.Angle(d0, b.Velocity) / 0.2f * Deg;
                    if (rate > best) { best = rate; atV = d0.Length(); }
                }
                foreach (float v in new[] { 80f, 110f, 140f, 180f, 230f, 300f })
                {
                    var b = Jet(v, alt);
                    SetBank(b, 80f);
                    Fly(b, 0.9f, new PilotInput { Pitch = 1f });
                    TestContext.WriteLine($"REPORT alt {alt}: entering at {v}: now {b.Speed:0} m/s, {b.TurnRate * Deg:0} deg/s, radius {b.Speed / b.TurnRate:0} m (best {b.BestTurnSpeed:0})");
                }
                var sus = Jet(160f, alt);
                SetBank(sus, 75f);
                Fly(sus, 12f, new PilotInput { Pitch = 1f, Throttle = 1f });
                Assert.That(Jet(150f, alt).BestTurnSpeed, Is.EqualTo(atV).Within(atV * 0.15f), "the HUD's best turn speed is the real one");
                TestContext.WriteLine($"REPORT alt {alt}: best turn {best:0.0} deg/s at {atV:0} m/s, radius {atV / (best / Deg):0} m; after 12 s of full pull on burner {sus.Speed:0} m/s, {sus.G:0.0} g, alpha {sus.Alpha * Deg:0}");
            }
            var jets = new FlightBody[8];
            for (int i = 0; i < 8; i++) { jets[i] = Jet(); jets[i].Input = new PilotInput { Pitch = 0.3f, Roll = 0.1f }; }
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 240 * 10; i++) foreach (var j in jets) j.Step();
            TestContext.WriteLine($"REPORT 8 jets, 10 s of flight at 240 Hz: {sw.Elapsed.TotalMilliseconds:0.0} ms");
        }
    }
}
