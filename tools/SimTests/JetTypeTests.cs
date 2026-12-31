using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The two playable jets: each has every number of its own (<see cref="AllTheCircles.Sim.Flight.JetAero"/>).</summary>
    public class JetTypeTests
    {
        static Aircraft Jet(AircraftType t)
        {
            var w = new World(1);
            var a = w.Spawn(t, 0, new Vector3(0f, Jets.TestAltitude, 0f), SimMath.Forward, 250f, null);
            return a;
        }

        /// <summary>Low down, where the bots showed a full pull on the burner used to GAIN speed: 8,000 ft, from 500 to 660 kt.</summary>
        [Test]
        public void AFastFullPullCostsSpeedAtFightingHeight([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var def = AircraftDefs.Get(type);
            var em = EmDiagram.For(def.Frame, def.Fbw, 2438f, 0f, 0f);
            for (float v = 257f; v <= 340f; v += 10f) Assert.That(em.ExcessPower(v, def.Fbw.MaxG) / v * SimMath.G, Is.LessThan(-1f), $"{v} m/s");
        }

        /// <summary>Where each jet started: the jets the balance campaign measured (tools/BalanceHarness/sims/rate-radius-circles.json). Retuning one is a change here too.</summary>
        [Test]
        public void TheJetsAreTheOnesTheBalanceWasMeasuredWith()
        {
            Airframe r = AircraftDefs.RateJet.Frame, d = AircraftDefs.RadiusJet.Frame;
            Assert.That((r.WingArea, r.EmptyMass, r.DryThrust, r.BurnerThrust, r.InducedDrag, r.BurnerBoost, r.FastTurnDrag), Is.EqualTo((37.6f, 11375f, 81400f, 181000f, 0.135f, 0.75f, 0.05f)));
            Assert.That((d.WingArea, d.EmptyMass, d.DryThrust, d.BurnerThrust, d.InducedDrag, d.BurnerBoost, d.FastTurnDrag), Is.EqualTo((64.22f, 11750f, 67650f, 150600f, 0.273f, 1.75f, 1f)));
            Assert.That(AircraftDefs.RateJet.Fbw.MaxG, Is.EqualTo(10.5f));
            Assert.That(AircraftDefs.RadiusJet.Fbw.MaxG, Is.EqualTo(6.5f));
            Assert.That(AircraftDefs.RadiusJet.Look, Is.EqualTo(JetLook.SuperHornetModel));
            Assert.That(AircraftDefs.RateJet.Look, Is.EqualTo(JetLook.F16Model));
        }

        [Test]
        public void RateJetTurnsFasterForeverRadiusJetTighter()
        {
            // Since the heavier jets (owner, 2026-12-28) the rate jet's edge is the turn it can keep up; the quickest and tightest turn is the radius jet's.
            var r = EmDiagram.For(Jet(AircraftType.RateJet).Body);
            var d = EmDiagram.For(Jet(AircraftType.RadiusJet).Body);
            TestContext.Progress.WriteLine($"REPORT rate jet corner {r.CornerSpeed:0} m/s {r.CornerRate * SimMath.Rad2Deg:0.0} deg/s; radius jet corner {d.CornerSpeed:0} m/s {d.CornerRate * SimMath.Rad2Deg:0.0} deg/s");
            Assert.That(r.SustainedRate, Is.GreaterThan(d.SustainedRate * 1.1f), "the rate jet holds the faster turn");
            Assert.That(d.CornerSpeed / d.CornerRate, Is.LessThan(r.CornerSpeed / r.CornerRate), "the radius jet's best turn is tighter");
        }

        /// <summary>The radius jet is the high-alpha jet (owner, 2026-12-26): its lift goes on rising past the rate jet's critical angle, and its limiter lets it use that.</summary>
        [Test]
        public void TheRadiusJetHasTheHigherCriticalAngle()
        {
            Airframe rate = AircraftDefs.RateJet.Frame, radius = AircraftDefs.RadiusJet.Frame;
            Assert.That(radius.Lift.CriticalAngle * SimMath.Rad2Deg, Is.EqualTo(35f).Within(1f));
            Assert.That(radius.Lift.CriticalAngle, Is.GreaterThan(rate.Lift.CriticalAngle + 0.15f));
            var c = AircraftDefs.RadiusJet.Fbw;
            Assert.That(c.MaxAlpha, Is.InRange(c.WorkAlpha + 0.05f, radius.Lift.CriticalAngle), "limiter off, the quick part of the pull ends short of the stall");
        }

        /// <summary>At the alpha limit near 80 kt the radius jet's drag takes all its thrust. A bot's steering holds a shallower angle there, so the speed comes back.</summary>
        [Test]
        public void SlowTheAutopilotGetsTheRadiusJetFlyingAgain()
        {
            var a = Jet(AircraftType.RadiusJet);
            a.Body.Reset(new Vector3(0f, 3000f, 0f), SimMath.Forward, 45f);
            float deepest = 0f;
            for (int i = 0; i < 12f * FlightBody.StepRate; i++)
            {
                var input = new ControlInput { Throttle = 1f };
                Autopilot.Steer(a, SimMath.Forward + new Vector3(0f, 0.3f, 0f), ref input);
                a.Body.Input = new PilotInput { Pitch = input.Pitch, Roll = input.Roll, Throttle = 1f };
                a.Body.Step();
                if (i > FlightBody.StepRate) deepest = System.Math.Max(deepest, a.Body.Alpha);
            }
            TestContext.WriteLine($"deepest {deepest * SimMath.Rad2Deg:0.0} deg, {a.Body.Speed:0} m/s after 12 s");
            Assert.That(deepest, Is.LessThan(a.Body.WorkAlpha + 0.05f), "no deeper than is worth holding");
            Assert.That(a.Body.Speed, Is.GreaterThan(60f), "and the speed comes back");
        }

        /// <summary>The rate jet rolls about 30% faster than it did (owner's ask, 2026-12-26), slow and in a hard pull too, where the rudder is what holds a roll back.</summary>
        [Test]
        public void TheRateJetRollsFasterInAHardPullToo([Values(110f, 160f, 300f)] float speed, [Values(0f, 1f)] float pull)
        {
            float Peak(bool before)
            {
                var b = new FlightBody { StoresMass = 300f, Frame = AircraftDefs.RateJet.Frame.Clone(), Fbw = AircraftDefs.RateJet.Fbw.Clone() };
                if (before)
                {
                    // The jet of that day, before the roll went up and before it got heavier (2026-12-28).
                    var f = b.Frame;
                    f.EmptyMass = 9100f; f.WingArea = 44.2f; f.RollInertia = 14000f; f.PitchInertia = 75000f; f.YawInertia = 86000f;
                    f.InducedDrag = 0.21f; f.DryThrust = 91140f; f.BurnerThrust = 202860f; f.Cndr = 0.12f;
                    b.Fbw.RollRate = 4.9f; b.Fbw.CouplingShare = 0.65f;
                }
                b.Reset(new Vector3(0f, Jets.TestAltitude, 0f), SimMath.Forward, speed);
                b.Input = new PilotInput { Pitch = pull, Throttle = 1f };
                for (int i = 0; i < 0.8f * FlightBody.StepRate; i++) b.Step();
                b.Input.Roll = 1f;
                float peak = 0f;
                for (int i = 0; i < 2f * FlightBody.StepRate; i++)
                {
                    b.Step();
                    peak = System.Math.Max(peak, b.RollRate);
                    Assert.That(System.Math.Abs(b.Beta) * SimMath.Rad2Deg, Is.LessThan(5f), "still coordinated");
                }
                return peak;
            }
            Assert.That(Peak(false) / Peak(true), Is.InRange(1.05f, 1.6f)); // most in a slow full pull, where the heavier jet got more rudder
        }

        [Test]
        public void EachPersonFliesTheJetTheyPickedOnHostAndClient()
        {
            var s = new MatchStart { Seed = 42, TeamSize = 2 };
            s.Humans.Add(new MatchHuman { PlayerId = 0, Slot = 0, Name = "A", Jet = AircraftType.RadiusJet });
            s.Humans.Add(new MatchHuman { PlayerId = 1, Slot = 2, Name = "B", Jet = AircraftType.RateJet });
            var w = new ByteWriter();
            s.Write(w);
            var r = new ByteReader(w.Buffer, w.Length);
            var back = MatchStart.Read(ref r);
            Assert.That(r.Ok);
            World host = MatchSetup.Create(s, null), client = MatchSetup.Create(back, null);
            Assert.That(host.Get(0).Type, Is.EqualTo(AircraftType.RadiusJet));
            Assert.That(host.Get(2).Type, Is.EqualTo(AircraftType.RateJet));
            for (int i = 0; i < host.Aircraft.Count; i++)
            {
                Assert.That(client.Aircraft[i].Type, Is.EqualTo(host.Aircraft[i].Type), "bots draw the same jets everywhere");
                Assert.That(host.Aircraft[i].Type, Is.Not.EqualTo(AircraftType.Base), "nobody flies the base jet in a match");
            }
        }
        [Test]
        public void AMatchJetCarriesFourMissilesAndUnlimitedRoundsUnlessADrumIsSet()
        {
            var s = new MatchStart { Seed = 3, TeamSize = 1 };
            s.Humans.Add(new MatchHuman { PlayerId = 0, Slot = 0, Name = "A" });
            var w = MatchSetup.Create(s, null);
            foreach (var a in w.Aircraft)
            {
                Assert.That(a.Missiles, Is.EqualTo(4));
                Assert.That(a.Rounds, Is.EqualTo(-1), "unlimited");
                a.Pilot = null;
            }
            var me = w.Get(0);
            WeaponDefs.Gun.Rounds = 5;
            try { me.Rounds = MatchSetup.Create(s, null).Get(0).Rounds; }
            finally { WeaponDefs.Gun.Rounds = 0; }
            Assert.That(me.Rounds, Is.EqualTo(5), "a drum set in the tuning");
            int fired = me.RoundsFired;
            for (int i = 0; i < 60; i++) { me.Input.FireGun = true; w.Tick(SimConfig.Dt); }
            Assert.That(me.Rounds, Is.Zero, "spent is spent");
            Assert.That(me.RoundsFired - fired, Is.EqualTo(5), "and no more come out");
        }
    }
}
