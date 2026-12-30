using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The yardstick for the normal turn (<see cref="LevelTurn"/>), as the F1 menu shows it.</summary>
    public class LevelTurnTests
    {
        [Test]
        public void ADeeperPullLeavesLessSpeedAndTheCornerStaysPut([Values(AircraftType.RateJet, AircraftType.RadiusJet)] AircraftType type)
        {
            var def = AircraftDefs.Get(type);
            float before = float.MaxValue, corner = 0f;
            foreach (float share in new[] { 0.45f, 0.6f, 0.75f, 0.9f })
            {
                var c = def.Fbw.Clone();
                c.PullShare = share;
                var t = LevelTurn.Fly(def.Frame, c);
                TestContext.WriteLine($"{type} {share:P0}: exits at {t.ExitShare:P0} of {t.Corner:0} m/s after {t.Seconds:0.0} s");
                Assert.That(t.Seconds, Is.InRange(5f, 15f), "it gets round");
                Assert.That(t.ExitShare, Is.LessThan(before));
                if (corner > 0f) Assert.That(t.Corner, Is.EqualTo(corner));
                before = t.ExitShare;
                corner = t.Corner;
            }
        }
    }
}
