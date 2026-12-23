using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The two playable jets are the standard sim spec's (tools/BalanceHarness/sims/rate-radius-circles.json): the same
    /// changes to the default airframe, so the game flies what the sim measured. Change one, change the other.
    /// </summary>
    public class JetTypeTests
    {
        static Aircraft Jet(AircraftType t)
        {
            var w = new World(1);
            var a = w.Spawn(t, 0, new Vector3(0f, Jets.TestAltitude, 0f), SimMath.Forward, 250f, null);
            return a;
        }

        [Test]
        public void EachJetIsTheSimSpecsJet()
        {
            Airframe b = FlightDefaults.Frame, r = AircraftDefs.RateJet.Frame, d = AircraftDefs.RadiusJet.Frame;
            float g = FlightDefaults.Fbw.MaxG;
            Assert.That(r.WingArea, Is.EqualTo(b.WingArea * 0.85f).Within(1e-3f));
            Assert.That(r.BurnerThrust, Is.EqualTo(b.BurnerThrust * 1.4f).Within(1f));
            Assert.That(AircraftDefs.RateJet.Fbw.MaxG, Is.EqualTo(g + 1.5f));
            Assert.That(d.WingArea, Is.EqualTo(b.WingArea * 1.3f).Within(1e-3f));
            Assert.That(d.InducedDrag, Is.EqualTo(b.InducedDrag * 1.3f).Within(1e-5f));
            Assert.That(d.EmptyMass, Is.EqualTo(b.EmptyMass + 300f));
            Assert.That(d.DryThrust, Is.EqualTo(b.DryThrust * 0.8f).Within(1f));
            Assert.That(AircraftDefs.RadiusJet.Fbw.MaxG, Is.EqualTo(g - 2.5f));
            Assert.That(r.BurnerBoost, Is.EqualTo(b.BurnerBoost), "the rate jet has the shared boost");
            Assert.That(d.BurnerBoost, Is.EqualTo(b.BurnerBoost + 1f), "the radius jet's own on top (owner's ask, 2026-12-23), not in the campaign's spec");
            Assert.That(FlightDefaults.Frame.WingArea, Is.EqualTo(b.WingArea), "the shared airframe is left alone");
            Assert.That(AircraftDefs.RadiusJet.Look, Is.EqualTo(JetLook.SuperHornetModel));
            Assert.That(AircraftDefs.RateJet.Look, Is.EqualTo(JetLook.F16Model));
        }

        [Test]
        public void RateJetTurnsFasterRadiusJetTighter()
        {
            var r = EmDiagram.For(Jet(AircraftType.RateJet).Body);
            var d = EmDiagram.For(Jet(AircraftType.RadiusJet).Body);
            TestContext.Progress.WriteLine($"REPORT rate jet corner {r.CornerSpeed:0} m/s {r.CornerRate * SimMath.Rad2Deg:0.0} deg/s; radius jet corner {d.CornerSpeed:0} m/s {d.CornerRate * SimMath.Rad2Deg:0.0} deg/s");
            Assert.That(r.CornerRate, Is.GreaterThan(d.CornerRate), "the rate jet's best turn is faster");
            Assert.That(d.CornerSpeed / d.CornerRate, Is.LessThan(r.CornerSpeed / r.CornerRate), "the radius jet's best turn is tighter");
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
        public void AMatchJetCarriesTwoMissilesAndUnlimitedRoundsUnlessADrumIsSet()
        {
            var s = new MatchStart { Seed = 3, TeamSize = 1 };
            s.Humans.Add(new MatchHuman { PlayerId = 0, Slot = 0, Name = "A", Outer = Store.Missiles, Inner = Store.Empty });
            var w = MatchSetup.Create(s, null);
            foreach (var a in w.Aircraft)
            {
                Assert.That(a.Missiles, Is.EqualTo(2));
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
