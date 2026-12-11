using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The first pass (#145): the range stops closing after it has closed, a shot, or the 30 s cap.</summary>
    public class FirstPassTests
    {
        private static (World w, Aircraft a, Aircraft b) Pair(Vector3 bPos, Vector3 bFwd, float bSpeed)
        {
            var w = new World(3);
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200f);
            var b = T.Jet(w, 1, bPos, bFwd, bSpeed);
            a.Frozen = b.Frozen = true; // the velocities stand; the test moves them
            return (w, a, b);
        }

        [Test]
        public void AHeadOnPassIsWhereTheRangeStopsClosing()
        {
            // 2 km apart head on, 200 m/s each: closing until they are abeam at 5 s, opening after.
            var (_, a, b) = Pair(new Vector3(100, 5000, 2000), -SimMath.Forward, 200f);
            var pass = new FirstPass();
            float t = 0f, at = -1f;
            for (; t < 10f; t += 0.1f)
            {
                if (pass.Update(a, b, false, t)) { at = t; break; }
                a.Position += a.Velocity * 0.1f; b.Position += b.Velocity * 0.1f;
            }
            Assert.That(pass.ByRange, Is.True);
            Assert.That(at, Is.EqualTo(5f).Within(0.15f));
        }

        [Test]
        public void AnOpeningRangeAtTheStartIsNotAPass()
        {
            // Abeam on opposite headings (the wide pass's start): the range opens from the first tick. It is no pass until it
            // has closed first; with neither a close nor a shot, the cap ends it.
            var (_, a, b) = Pair(new Vector3(3000, 5000, 0), -SimMath.Forward, 200f);
            var pass = new FirstPass();
            Assert.That(pass.Update(a, b, false, 0f), Is.False);
            Assert.That(pass.Update(a, b, false, 29.9f), Is.False);
            Assert.That(pass.Update(a, b, false, FirstPass.Cap), Is.True);
            Assert.That(pass.ByRange, Is.False);
        }

        [Test]
        public void AShotIsAPassAtOnceAndItStays()
        {
            var (_, a, b) = Pair(new Vector3(0, 5000, 3000), -SimMath.Forward, 200f);
            var pass = new FirstPass();
            Assert.That(pass.Update(a, b, false, 1f), Is.False, "closing, no shot");
            Assert.That(pass.Update(a, b, true, 1.1f), Is.True);
            Assert.That(pass.ByRange, Is.False);
            Assert.That(pass.Update(a, b, false, 1.2f), Is.True, "done stays done");
        }
    }
}
