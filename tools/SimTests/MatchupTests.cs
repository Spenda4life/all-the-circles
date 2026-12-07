using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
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
        public void TwoJetsOfOneTypeReadEvenWhateverTheyHaveBurntOrFired()
        {
            var w = new World(1);
            var a = Jet(w, 0, "Standard", new Vector3(0, 6000, 0), SimMath.Forward);
            var b = Jet(w, 1, "Standard", new Vector3(0, 6000, 3000), -SimMath.Forward);
            b.Missiles = 1; b.Fuel *= 0.3f; b.UpdateStores();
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
    }
}
