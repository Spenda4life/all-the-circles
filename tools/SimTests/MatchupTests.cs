using System;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Bots fly to their jet's strength (issue #52, sim/Matchup.cs): the edges come from the two airframes as built, two jets
    /// of one type always read even, and a faster jet that turns worse makes its pass and runs.
    /// </summary>
    public class MatchupTests
    {
        static Aircraft Jet(World w, int team, string variant, Vector3 pos, Vector3 fwd, float speed = 220f, IPilot pilot = null)
        {
            var a = T.Jet(w, team, pos, fwd, speed, pilot);
            Jets.All.First(v => v.Name == variant).Apply(a);
            return a;
        }

        static Matchup Of(string me, string them)
        {
            var w = new World(1);
            var a = Jet(w, 0, me, new Vector3(0, 6000, 0), SimMath.Forward);
            var b = Jet(w, 1, them, new Vector3(0, 6000, 3000), -SimMath.Forward);
            return Matchup.Of(a, b);
        }

        [Test]
        public void TwoJetsOfOneTypeReadEvenWhateverTheyHaveFired()
        {
            var w = new World(1);
            var a = Jet(w, 0, "Standard", new Vector3(0, 6000, 0), SimMath.Forward);
            var b = Jet(w, 1, "Standard", new Vector3(0, 6000, 3000), -SimMath.Forward);
            b.Missiles = 1; b.Flares = 10; b.UpdateStores();
            foreach (var m in new[] { Matchup.Of(a, b), Matchup.Of(b, a) })
            {
                Assert.That(m.Turn, Is.EqualTo(1f));
                Assert.That(m.Speed, Is.EqualTo(1f));
                Assert.That(m.Slash || m.Ripple, Is.False, "the standard jets fight as they always have");
            }
        }

        [Test]
        public void TheEdgesFollowTheAirframes()
        {
            var st = Of("Turner", "Standard");
            Assert.That(st.Turn, Is.GreaterThan(1.05f), "a quarter more wing turns tighter");
            Assert.That(st.Speed, Is.LessThan(0.95f), "and drags more");
            Assert.That(Of("Burner", "Standard").Speed, Is.GreaterThan(1.05f));

            Assert.That(Of("Standard", "Turner").Slash, Is.True, "faster and turns worse: slash");
            Assert.That(Of("Burner", "Turner").Slash, Is.True);
            Assert.That(Of("Carrier", "Turner").Slash, Is.True);
            Assert.That(Of("Burner", "Standard").Slash, Is.False, "it turns within the margin of the standard jet: no reason to run");
            foreach (var v in Jets.All) Assert.That(Of("Turner", v.Name).Slash || Of("Turner", v.Name).Ripple, Is.False, "the best turner stays");

            var cs = Of("Carrier", "Standard");
            Assert.That(cs.Ripple, Is.True, "six missiles against four, and the worse turn: spend them");
            Assert.That(cs.Slash, Is.False, "no faster");
            Assert.That(Of("Standard", "Carrier").Ripple, Is.False);
        }

        /// <summary>A bot in this jet flies past a still enemy in that jet, 300 m off its wing. Whether it runs within 5 s.</summary>
        static bool RunsAfterThePass(string me, string them)
        {
            var w = new World(5);
            var bot = new BotBrain(4);
            Jet(w, 0, me, new Vector3(0, 6000, 0), SimMath.Forward, 250f, bot);
            var enemy = Jet(w, 1, them, new Vector3(300, 6000, 600), -SimMath.Forward, 0f);
            enemy.Frozen = true;
            Sensors.Update(w);
            bool ran = false;
            T.Run(w, 5f, () => ran |= bot.Extending);
            return ran;
        }

        [Test]
        public void AFasterJetThatTurnsWorseRunsAfterItsPass()
        {
            Assert.That(RunsAfterThePass("Standard", "Turner"), Is.True, "past the turner, out and back for another pass");
            Assert.That(RunsAfterThePass("Standard", "Standard"), Is.False, "an even jet turns with it");
            Assert.That(RunsAfterThePass("Turner", "Standard"), Is.False, "the better turner stays in the turn");
        }

        [Test]
        public void TheGamesTwoJetsEachWantTheirOwnCircle()
        {
            var w = new World(1);
            var rate = w.Spawn(AircraftType.RateJet, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, null);
            var tight = w.Spawn(AircraftType.RadiusJet, 1, new Vector3(0, 6000, 3000), -SimMath.Forward, 220f, null);
            Assert.That(Matchup.Of(rate, tight).Rate, Is.True);
            Assert.That(Matchup.Of(rate, tight).Tight, Is.False);
            Assert.That(Matchup.Of(tight, rate).Tight, Is.True);
            Assert.That(Matchup.Of(tight, rate).Rate, Is.False);
            Assert.That(Matchup.Of(rate, rate).Rate || Matchup.Of(tight, tight).Tight, Is.False, "two of one type have no circle of their own");
        }

        /// <summary>Does a slow bot light the burner with a jet 2 km behind it, nose on?</summary>
        static bool BurnsWithANoseOnIt(int missiles)
        {
            var w = new World(1);
            var me = w.Spawn(AircraftType.RateJet, 0, new Vector3(0, 6000, 0), SimMath.Forward, 130f, null);
            var enemy = w.Spawn(AircraftType.RadiusJet, 1, new Vector3(0, 6000, -2000), SimMath.Forward, 220f, null);
            enemy.Frozen = true;
            enemy.Missiles = missiles;
            me.KnownContacts.Add(enemy.Id);
            me.Pilot = new BotBrain(1);
            var input = new ControlInput();
            me.Pilot.Think(w, me, SimConfig.Dt, ref input);
            return input.Throttle > 0.6f;
        }

        [Test]
        public void ABotStaysOffTheBurnerWithAnArmedNoseOnItsTail()
        {
            Assert.That(BurnsWithANoseOnIt(0), Is.True, "slow, with nothing to lock on to it");
            Assert.That(BurnsWithANoseOnIt(2), Is.False, "the burner would hand their lock more heat");
        }

        /// <summary>The game's own 1v1s, rate jet against radius jet: seconds each flies with the limiter off (but for shaking off a missile, which every jet does), and how many first turns go two-circle.</summary>
        static (float Rate, float Radius, int Two, int One) Matches(bool ownCircle)
        {
            float rate = 0f, radius = 0f;
            int two = 0, one = 0;
            for (int seed = 1, flown = 0; flown < 24; seed++)
            {
                var start = new MatchStart { Seed = seed, TeamSize = 1 };
                var types = MatchSetup.Jets(start);
                if (types[0] == types[1]) continue;
                flown++;
                var w = MatchSetup.Create(start, Terrain.Shared);
                foreach (var a in w.Aircraft)
                    ((BotBrain)a.Pilot).Style = new BotStyle { Name = "Test", Missiles = true, Guns = true, Defend = true, Burner = true, Tactics = true, OwnCircle = ownCircle };
                float passed = -1f, closingWas = 0f, same = 0f;
                while (w.State == MatchState.Running && (passed < 0f || w.Time < passed + 6f))
                {
                    w.Tick(SimConfig.Dt);
                    w.Events.Clear();
                    Aircraft a = w.Aircraft[0], b = w.Aircraft[1];
                    foreach (var x in w.Aircraft)
                        if (x.Input.OverPull && !x.Input.Flares) { if (x.Type == AircraftType.RateJet) rate += SimConfig.Dt; else radius += SimConfig.Dt; }
                    Vector3 gap = b.Position - a.Position;
                    float closing = -Vector3.Dot(b.Velocity - a.Velocity, gap);
                    if (passed < 0f && closingWas > 0f && closing <= 0f && gap.Length() < 1500f) passed = w.Time;
                    closingWas = closing;
                    if (passed >= 0f) same += MathF.Sign(Vector3.Cross(a.Velocity, a.Acceleration).Y * Vector3.Cross(b.Velocity, b.Acceleration).Y);
                }
                if (same > 0f) two++; else if (same < 0f) one++;
            }
            return (rate, radius, two, one);
        }

        [Test]
        public void BotsFlyTheirOwnCircleAndOnlyTheRadiusJetTakesTheLimiterOff()
        {
            var own = Matches(true);
            var before = Matches(false);
            TestContext.WriteLine($"own circle: limiter off {own.Rate:0.0} / {own.Radius:0.0} s, first turns {own.Two} two-circle, {own.One} one-circle; before: {before.Radius:0.0} s, {before.Two} / {before.One}");
            Assert.That(own.Rate, Is.Zero, "the rate jet keeps its speed");
            Assert.That(own.Radius, Is.GreaterThan(5f), "the radius jet cashes its speed in");
            Assert.That(before.Rate + before.Radius, Is.Zero, "and only bots that fly their own circle do");
            Assert.That(own.Two, Is.GreaterThan(before.Two), "the rate jet gets its two-circle fights");
        }
    }
}
