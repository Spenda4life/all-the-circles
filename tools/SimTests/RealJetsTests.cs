using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.SimTests
{
    /// <summary>The F-16 and F/A-18 trial (RealJets) against published figures; sources in docs/real-jets.md.</summary>
    public class RealJetsTests
    {
        private const float Foot = 0.3048f;

        [TestCase(true, 0f, 19.25f)]      // F-16C Block 50, 25,000 lb, drag index 50: players' readings of the flight manual's charts
        [TestCase(true, 15000f, 12.7f)]
        [TestCase(false, 0f, 19.2f)]      // F/A-18C, 60% fuel, four missiles: GAO/NSIAD-96-98
        [TestCase(false, 15000f, 12.3f)]
        public void HeldTurnsAreTheRealJets(bool f16, float feet, float degrees)
        {
            var d = f16 ? EmDiagram.For(RealJets.F16(), RealJets.F16Computer(), feet * Foot, 0f, 0f)
                        : EmDiagram.For(RealJets.Hornet(), RealJets.HornetComputer(), feet * Foot, 0f, 0f);
            Assert.That(d.SustainedRate * SimMath.Rad2Deg, Is.EqualTo(degrees).Within(6).Percent);
        }

        [TestCase(5000f, 0.8f, 1.08f, 21f)]
        [TestCase(20000f, 0.8f, 1.2f, 34.6f)]
        [TestCase(35000f, 0.8f, 1.2f, 55.8f)]
        [TestCase(35000f, 0.8f, 1.6f, 132f)]
        public void TheHornetSpeedsUpAsTheNavySays(float feet, float from, float to, float seconds)
        {
            var d = EmDiagram.For(RealJets.Hornet(), RealJets.HornetComputer(), feet * Foot, 0f, 0f);
            float sound = Atmosphere.SpeedOfSound(feet * Foot), v = from * sound, t = 0f;
            for (; v < to * sound && t < 400f; t += 0.02f) v += d.ExcessPower(v, 1f) * SimMath.G / v * 0.02f;
            Assert.That(t, Is.EqualTo(seconds).Within(15).Percent);
        }

        [Test]
        public void TheF16LimiterTradesGForAngleOfAttack()
        {
            var c = RealJets.F16Computer();
            Assert.That(c.GLimitAt(15f * SimMath.Deg2Rad), Is.EqualTo(9f).Within(0.01f));
            Assert.That(c.GLimitAt(20.4f * SimMath.Deg2Rad), Is.EqualTo(7.26f).Within(0.02f));
            Assert.That(c.GLimitAt(25.2f * SimMath.Deg2Rad), Is.EqualTo(1f).Within(0.1f));
        }

        /// <summary>REAL_JETS=2: weight and wing real, both gaps open.</summary>
        [Test]
        public void TheDialedJetsPullApart()
        {
            var f = EmDiagram.For(RealJets.DialedF16(), RealJets.DialedF16Computer(), 4000f, 0f, 0f);
            var h = EmDiagram.For(RealJets.DialedHornet(), RealJets.HornetComputer(), 4000f, 0f, 0f);
            Assert.That(f.SustainedRate * SimMath.Rad2Deg, Is.EqualTo(15.8f).Within(0.1f));
            Assert.That(h.SustainedRate * SimMath.Rad2Deg, Is.EqualTo(12.0f).Within(0.1f));
            Assert.That(f.CornerSpeed / f.CornerRate / Foot, Is.EqualTo(2274f).Within(15f));
            Assert.That(h.CornerSpeed / h.CornerRate / Foot, Is.EqualTo(1601f).Within(15f));
            Assert.That(RealJets.DialedF16().EmptyMass / RealJets.DialedF16().WingArea, Is.EqualTo(RealJets.F16().EmptyMass / RealJets.F16().WingArea));
        }
    }
}
