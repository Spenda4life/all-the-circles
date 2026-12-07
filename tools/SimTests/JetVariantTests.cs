using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The harness's jet variants (issue #21, tools/BalanceHarness/Jets.cs): each is a copy of the default airframe that buys
    /// one thing and pays for it, and changing a variant never touches the shared jet everyone else flies.
    /// </summary>
    public class JetVariantTests
    {
        static Jets.Variant Get(string name) => Jets.All.First(v => v.Name == name);

        [Test]
        public void AVariantIsACopyAndLeavesTheSharedJetAlone()
        {
            float area = FlightDefaults.Frame.WingArea, heat = FlightDefaults.Frame.BurnerHeat;
            var f = Get("Turner").Frame();
            Assert.That(f, Is.Not.SameAs(FlightDefaults.Frame));
            Assert.That(f.WingArea, Is.EqualTo(area * 1.25f).Within(1e-3f));
            Get("Burner").Frame();
            Assert.That(FlightDefaults.Frame.WingArea, Is.EqualTo(area));
            Assert.That(FlightDefaults.Frame.BurnerHeat, Is.EqualTo(heat));
        }

        [Test]
        public void TheBurnerHeatIsTheAirframes()
        {
            var w = new World(1);
            var a = w.Spawn(AircraftType.Fighter, 0, new Vector3(0f, 4000f, 0f), SimMath.Forward, 250f, null);
            a.Body.Power = 2f;
            Vector3 behind = a.Position - a.Forward * 1000f;
            Assert.That(Heat.Of(a, behind), Is.EqualTo(4f).Within(1e-4f), "the default: full dry 1, plus 3 for the burner");
            Get("Burner").Apply(a);
            a.Body.Power = 2f;
            Assert.That(Heat.Of(a, behind), Is.EqualTo(5.5f).Within(1e-4f));
        }

        [Test]
        public void TheCarrierHangsSixMissilesAndTheirWeight()
        {
            var w = new World(1);
            var a = w.Spawn(AircraftType.Fighter, 0, new Vector3(0f, 4000f, 0f), SimMath.Forward, 250f, null);
            float stores = a.Body.StoresMass;
            Get("Carrier").Apply(a);
            Assert.That(a.Missiles, Is.EqualTo(6));
            Assert.That(a.Body.StoresMass, Is.EqualTo(stores + 2 * WeaponDefs.Missile.LaunchMass).Within(1e-3f));
        }

        /// <summary>What each variant buys shows up in the physics, and so does what it pays.</summary>
        [Test]
        public void EachVariantBuysWhatItSaysAndPays()
        {
            var std = Jets.Measure(Get("Standard"));
            var burner = Jets.Measure(Get("Burner"));
            var turner = Jets.Measure(Get("Turner"));
            var carrier = Jets.Measure(Get("Carrier"));
            Assert.That(std.TopSpeed, Is.InRange(380f, 430f), "the default's top speed at 4 km, as docs/strategy.md states");

            Assert.That(burner.TopSpeed, Is.GreaterThan(std.TopSpeed + 30f), "burner: faster");
            Assert.That(burner.BurnerHeat, Is.GreaterThan(std.BurnerHeat), "burner: hotter");
            Assert.That(burner.BurnerSeconds, Is.LessThan(std.BurnerSeconds), "burner: thirstier");

            Assert.That(turner.BestTurn, Is.GreaterThan(std.BestTurn + 2f), "turner: tighter");
            Assert.That(turner.BestTurnSpeed, Is.LessThan(std.BestTurnSpeed), "turner: turns best slower");
            Assert.That(turner.TopSpeed, Is.LessThan(std.TopSpeed - 20f), "turner: slower");

            Assert.That(carrier.SustainedTurn, Is.LessThan(std.SustainedTurn), "carrier: turns worse");
            Assert.That(carrier.BestTurn, Is.LessThan(std.BestTurn), "carrier: turns worse");
        }
    }
}
