using NUnit.Framework;
using AllTheCircles.Sim;

namespace AllTheCircles.Tests
{
    /// <summary>The match clock counts ticks, so it does not drift over a long match (#27).</summary>
    public class ClockTests
    {
        [Test]
        public void ClockMatchesTheTickCountAfterAFullMatch()
        {
            const float seconds = 720f;
            var w = new World(1) { TimeLimit = seconds };
            T.Park(w, 0);
            T.Park(w, 1);
            int n = (int)(seconds * SimConfig.TickRate);
            var first = (float[])SimConfig.SamFirst.Clone();
            System.Array.Fill(SimConfig.SamFirst, float.PositiveInfinity); // no SAM sites: the parked jets hang in their reach
            try
            {
                for (int i = 1; i <= n; i++)
                {
                    w.Tick(SimConfig.Dt);
                    if (i % 600 == 0) Assert.That(w.Time, Is.EqualTo(i * (double)SimConfig.Dt).Within(1e-3), $"tick {i}");
                }
            }
            finally { first.CopyTo(SimConfig.SamFirst, 0); }
            Assert.That(w.Ticks, Is.EqualTo(n));
            Assert.That(w.Time, Is.EqualTo(seconds).Within(1e-3));
            // A float summed every tick reached the limit late (or a tick early); the tick clock ends it on the last tick.
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
        }

        [Test]
        public void SettingTheClockSnapsToTheNearestTick()
        {
            var w = new World(1);
            w.Time = 400f;
            Assert.That(w.Ticks, Is.EqualTo(24000));
            w.Time = 400f + SimConfig.Dt * 0.4f;
            Assert.That(w.Ticks, Is.EqualTo(24000));
            Assert.That(w.Time, Is.EqualTo(400f));
        }
    }
}
