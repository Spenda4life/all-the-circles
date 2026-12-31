using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>Mid-air collisions: both jets die, nobody scores, and a bot pulls to miss.</summary>
    public class CollisionTests
    {
        /// <summary>Two jets flying straight at each other, <paramref name="offset"/> m apart sideways, closing at 440 m/s.</summary>
        private static (World w, Aircraft a, Aircraft b) HeadOn(float offset, IPilot pa = null, IPilot pb = null)
        {
            var w = new World(3);
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, pa);
            var b = T.Jet(w, 1, new Vector3(offset, 5000, 1500), -SimMath.Forward, 220f, pb);
            return (w, a, b);
        }

        [Test]
        public void HeadOnMidAirKillsBothAndScoresNobody()
        {
            var (w, a, b) = HeadOn(0f, new FixedPilot(), new FixedPilot());
            T.Run(w, 5f);
            Assert.That(a.Alive, Is.False);
            Assert.That(b.Alive, Is.False);
            Assert.That(a.Kills + b.Kills, Is.EqualTo(0));
            StringAssert.Contains("collided with", a.DeathCause);
        }

        /// <summary>Ramming doesn't win (owner, 2026-12-30), however far ahead the jet that does it.</summary>
        [Test]
        public void AMidAirBetweenTheLastJetsIsADraw()
        {
            var (w, a, b) = HeadOn(0f, new FixedPilot(), new FixedPilot());
            a.Health = 10f;
            var events = T.Record(w, 5);
            Assert.That(a.Alive || b.Alive, Is.False);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            Assert.That(w.Winner, Is.EqualTo(-1));
            Assert.That(events.Any(e => e.Type == SimEventType.MatchOver && e.Text == "Draw"), Is.True);
        }

        [Test]
        public void AMidAirThatLeavesOneTeamFlyingIsThatTeamsWin()
        {
            var (w, a, b) = HeadOn(0f, new FixedPilot(), new FixedPilot());
            T.Jet(w, 1, new Vector3(3000, 5000, 0), SimMath.Forward, 220f, new FixedPilot());
            T.Run(w, 5f);
            Assert.That(a.Alive || b.Alive, Is.False);
            Assert.That(w.Winner, Is.EqualTo(1));
        }

        [Test]
        public void APassAWingspanApartIsNotAMidAir()
        {
            var (w, a, b) = HeadOn(20f, new FixedPilot(), new FixedPilot());
            T.Run(w, 5f);
            Assert.That(a.Alive && b.Alive, Is.True);
        }

        [Test]
        public void CollisionsCanBeTurnedOff()
        {
            float saved = SimConfig.CollisionScale;
            SimConfig.CollisionScale = 0f;
            try
            {
                var (w, a, b) = HeadOn(0f, new FixedPilot(), new FixedPilot());
                T.Run(w, 5f);
                Assert.That(a.Alive && b.Alive, Is.True);
            }
            finally { SimConfig.CollisionScale = saved; }
        }

        [Test]
        public void ABotPullsToMissAJetFlyingStraightAtIt()
        {
            // The other jet holds its line; the bot has no gun shot worth dying for and pulls off.
            var bot = new BotBrain(11) { Style = BotStyle.GunsOnly };
            var (w, a, b) = HeadOn(0f, bot, new FixedPilot());
            T.Run(w, 6f, () => w.Events.Clear());
            Assert.That(a.DeathCause ?? "", Does.Not.Contain("collided"));
            Assert.That(b.DeathCause ?? "", Does.Not.Contain("collided"));
        }
    }
}
