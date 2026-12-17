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
            var a = w.Spawn(AircraftType.Base, 0, new Vector3(0f, 4000f, 0f), SimMath.Forward, 250f, null);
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
            var a = w.Spawn(AircraftType.Base, 0, new Vector3(0f, 4000f, 0f), SimMath.Forward, 250f, null);
            float stores = a.Body.StoresMass;
            Get("Carrier").Apply(a);
            Assert.That(a.Missiles, Is.EqualTo(6));
            Assert.That(a.Body.StoresMass, Is.EqualTo(stores + 2 * WeaponDefs.Missile.LaunchMass).Within(1e-3f));
        }

        [Test]
        public void TheStrikerFiresItsOwnMissileAndLeavesTheSharedOneAlone()
        {
            float burn = WeaponDefs.Missile.BurnTime, mass = WeaponDefs.Missile.LaunchMass;
            var w = new World(1);
            var a = w.Spawn(AircraftType.Base, 0, new Vector3(0f, 4000f, 0f), SimMath.Forward, 250f, null);
            Assert.That(a.MissileKind, Is.SameAs(WeaponDefs.Missile), "a jet carries the shared, tunable missile by default");
            float stores = a.Body.StoresMass;
            Get("Striker").Apply(a);
            Assert.That(a.MissileKind, Is.Not.SameAs(WeaponDefs.Missile));
            Assert.That(a.MissileKind.BurnTime, Is.EqualTo(burn * 1.6f).Within(1e-3f));
            Assert.That(a.Body.StoresMass, Is.EqualTo(stores + 4 * (a.MissileKind.LaunchMass - mass)).Within(1e-2f), "heavier on the rails");
            Assert.That(WeaponDefs.Missile.BurnTime, Is.EqualTo(burn));
            Assert.That(WeaponDefs.Missile.LaunchMass, Is.EqualTo(mass));
            Get("Standard").Apply(a);
            Assert.That(a.MissileKind, Is.SameAs(WeaponDefs.Missile));
        }

        [Test]
        public void AFiredMissileIsTheShootersKind()
        {
            var w = new World(1);
            var a = w.Spawn(AircraftType.Base, 0, new Vector3(0f, 4000f, 0f), SimMath.Forward, 250f, null);
            var t = w.Spawn(AircraftType.Base, 1, new Vector3(0f, 4000f, 3000f), SimMath.Forward, 250f, null);
            Get("Striker").Apply(a);
            a.LockTargetId = t.Id;
            a.LockThreat = 50f;
            a.LockProgress = 1f;
            Assert.That(w.TryFireMissile(a), Is.True);
            Assert.That(w.Missiles.Single().Def, Is.SameAs(a.MissileKind));
            Assert.That(a.Missiles, Is.EqualTo(3));
        }

        [Test]
        public void AVariantFliesItsOwnFlightComputerAndLeavesTheSharedOneAlone()
        {
            float g = FlightDefaults.Fbw.MaxG, roll = FlightDefaults.Fbw.RollRate;
            var w = new World(1);
            var a = w.Spawn(AircraftType.Base, 0, new Vector3(0f, 4000f, 0f), SimMath.Forward, 250f, null);
            Assert.That(a.Body.Fbw, Is.SameAs(FlightDefaults.Fbw), "a jet flies the shared, tunable flight computer by default");
            Get("Delta8g").Apply(a);
            Assert.That(a.Body.Fbw, Is.Not.SameAs(FlightDefaults.Fbw));
            Assert.That(a.Body.Fbw.MaxG, Is.EqualTo(8f));
            Get("DeltaRoll").Apply(a);
            Assert.That(a.Body.Fbw.RollRate, Is.EqualTo(roll * 0.75f).Within(1e-4f));
            Assert.That(FlightDefaults.Fbw.MaxG, Is.EqualTo(g));
            Assert.That(FlightDefaults.Fbw.RollRate, Is.EqualTo(roll));
            Get("Standard").Apply(a);
            Assert.That(a.Body.Fbw, Is.SameAs(FlightDefaults.Fbw));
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

            var cruiser = Jets.Measure(Get("Cruiser"));
            Assert.That(cruiser.DryTopSpeed, Is.GreaterThan(std.DryTopSpeed + 20f), "cruiser: faster without the burner");
            Assert.That(cruiser.BestTurn, Is.LessThan(std.BestTurn), "cruiser: heavier");

            var delta = Jets.Measure(Get("Delta"));
            Assert.That(delta.BestTurn, Is.EqualTo(turner.BestTurn).Within(0.1f), "delta: the turner's wing at its g limit");
            Assert.That(delta.SustainedTurn, Is.LessThan(turner.SustainedTurn), "delta: bleeds more in a sustained turn");

            var dry = Jets.Measure(Get("Dry"));
            Assert.That(dry.BurnerSeconds, Is.LessThan(0.7f * turner.BurnerSeconds), "dry: less fuel");

            var g8 = Jets.Measure(Get("Delta8g"));
            var g75 = Jets.Measure(Get("Delta7.5g"));
            Assert.That(g8.BestTurn, Is.LessThan(delta.BestTurn - 1.5f), "8 g: a worse best turn than the Delta");
            Assert.That(g8.BestTurn, Is.GreaterThan(std.BestTurn), "8 g: still better than the Standard's");
            Assert.That(g75.BestTurn, Is.EqualTo(std.BestTurn).Within(0.3f), "7.5 g: the Standard's best turn");
            Assert.That(g75.BestTurnSpeed, Is.LessThan(std.BestTurnSpeed - 20f), "7.5 g: at a lower speed");

            var roll = Jets.Measure(Get("DeltaRoll"));
            Assert.That(roll.RollRate, Is.LessThan(0.8f * delta.RollRate), "slow roll: rolls slower");
            Assert.That(roll.BestTurn, Is.EqualTo(delta.BestTurn).Within(0.1f), "slow roll: the Delta's best turn");

            var area = Jets.Measure(Get("AreaRule"));
            Assert.That(area.TopSpeed, Is.GreaterThan(std.TopSpeed + 30f), "area rule: faster");
            Assert.That(area.BurnerHeat, Is.EqualTo(std.BurnerHeat), "area rule: no hotter");
        }
    }
}
