using System;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    // The dev menu's network play-test (issue #20): one local player played through simulated links.
    public class NetSessionTests
    {
        private static readonly AircraftType[] One = { AircraftType.Fighter };

        private static NetSession Make(float latency, float jitter = 0f, float loss = 0f, int seed = 7919)
        {
            var server = World.CreateMatch(One, One, seed);
            server.Aircraft[0].IsPlayer = true;
            server.Aircraft[0].Name = "You";
            return new NetSession(server, World.CreateMatch(One, One, seed), server.Aircraft[0].Id, new BotBrain(1), latency, jitter, loss, seed);
        }

        [Test]
        public void SettingsDefaultOffAndConvertToSeconds()
        {
            var s = new LinkSettings();
            Assert.That(s.On, Is.False, "the toggle defaults off");
            s.LatencyMs = 150f; s.JitterMs = 15f; s.LossPercent = 2f;
            Assert.That(s.Latency, Is.EqualTo(0.15f).Within(1e-6f));
            Assert.That(s.Jitter, Is.EqualTo(0.015f).Within(1e-6f));
            Assert.That(s.Loss, Is.EqualTo(0.02f).Within(1e-6f));
            Assert.That(s.Label, Does.Contain("150 ms"));
            s.LossPercent = 500f; s.LatencyMs = -5f;
            Assert.That(s.Loss, Is.EqualTo(1f));
            Assert.That(s.Latency, Is.Zero);
        }

        [Test]
        public void ThePlayerFliesThroughTheLinkAndIsPredicted()
        {
            var n = Make(0.1f, 0.01f, 0.02f);
            Assert.That(n.Server.Get(n.PlayerId).Pilot, Is.InstanceOf<RemotePilot>(), "the server flies the player's jet from inputs");
            Assert.That(n.View.Get(n.PlayerId).Name, Is.EqualTo("You"));
            Assert.That(n.View.Get(n.PlayerId).IsPlayer, Is.True);
            for (int i = 0; i < 900 && n.Server.State == MatchState.Running; i++) n.Step();

            Assert.That(n.Remote.AppliedTick, Is.GreaterThan(800), "the server is flying the player's inputs");
            Assert.That(n.Remote.Delay * SimConfig.Dt, Is.InRange(0.1f, 0.1f + 0.01f + 2 * SimConfig.Dt), "inputs arrive one trip late");
            Assert.That(n.RoundTrip, Is.InRange(0.2f, 0.3f));
            var fix = n.Client.Corrections.OrderBy(x => x).ToList();
            Assert.That(fix.Count, Is.GreaterThan(200));
            Assert.That(fix[(int)(0.95f * fix.Count)], Is.LessThan(1f), "the predicted jet agrees with the server");
            // The other jet is shown about a trip plus the interpolation delay in the past, not where it is now.
            float behind = n.Tick * SimConfig.Dt - n.Client.RenderTime;
            Assert.That(behind, Is.InRange(0.1f + SimConfig.InterpolationDelay - 1e-3f, 0.1f + 0.01f + SimConfig.Dt + SimConfig.InterpolationDelay + 1e-3f));
            Assert.That(n.View.Get(1).Position, Is.Not.EqualTo(n.Server.Get(1).Position));
        }

        [Test]
        public void TheSessionServerRewindsGunRoundsLikeNetMatchDoes()
        {
            var n = Make(0.15f);
            Assert.That(n.Server.History, Is.SameAs(n.History), "step 3's lag compensation is on in the play-test");
            for (int i = 0; i < 300 && n.Server.State == MatchState.Running; i++) n.Step();
            Assert.That(n.Remote.Delay, Is.GreaterThan(0));
            Assert.That(n.Server.Get(n.PlayerId).ViewDelay, Is.GreaterThan(0.15f), "the shooter's view lag reaches the server");
        }

        [Test]
        public void EventsReachTheClientOnceAndOneTripLate()
        {
            var n = Make(0.1f);
            n.Server.Events.Add(new SimEvent { Type = SimEventType.MissileLaunched, ActorId = 1, Text = "test" });
            int arrived = -1, count = 0;
            for (int i = 0; i < 60; i++)
            {
                n.Step();
                count += n.View.Events.Count(e => e.Text == "test");
                if (count > 0 && arrived < 0) arrived = n.Tick;
                n.View.Events.Clear(); // as the game does each tick
            }
            Assert.That(count, Is.EqualTo(1));
            Assert.That(arrived * SimConfig.Dt, Is.InRange(0.1f, 0.1f + SimConfig.SnapshotInterval * SimConfig.Dt + 1e-3f),
                "with the first snapshot after it, a trip later");
        }

        [Test]
        public void TheEndOfTheMatchReachesTheClientATripLater()
        {
            var n = Make(0.1f);
            n.Server.TimeLimit = 0.51f; // ends inside a server tick, as a real match does
            while (n.Server.State == MatchState.Running) n.Step();
            int ended = n.Tick;
            Assert.That(ended % SimConfig.SnapshotInterval, Is.Not.Zero, "a match that ends between snapshots still sends its last one");
            Assert.That(n.View.State, Is.EqualTo(MatchState.Running), "not yet: the last snapshot is on its way");
            while (n.View.State == MatchState.Running && n.Tick < ended + 60) n.Step();
            Assert.That(n.View.State, Is.EqualTo(MatchState.Over));
            Assert.That((n.Tick - ended) * SimConfig.Dt, Is.InRange(0.1f - 1e-3f, 0.1f + 2 * SimConfig.Dt));
        }

        [Test]
        public void MapOrdersOnTheClientReachTheServer()
        {
            var types = new[] { AircraftType.Fighter, AircraftType.Fighter };
            var server = World.CreateMatch(types, types, 5);
            server.Aircraft[0].IsPlayer = true;
            var n = new NetSession(server, World.CreateMatch(types, types, 5), 0, new BotBrain(1), 0.05f, 0f, 0f, 5);
            var wing = n.View.Aircraft.First(a => a.Team == 0 && !a.IsPlayer);
            wing.Order = Order.MoveTo(new Vector3(1000f, 3000f, 2000f), 3000f);
            n.Step();
            Assert.That(n.Server.Get(wing.Id).Order.Kind, Is.EqualTo(OrderKind.MoveTo));
        }

        [Test]
        public void TheSlidersChangeBothLinks()
        {
            var n = Make(0.1f);
            n.SetLink(0.2f, 0.03f, 0.05f);
            foreach (var l in new[] { (SimulatedLink)n.Client.Up, (SimulatedLink)n.Client.Down })
            {
                Assert.That(l.Latency, Is.EqualTo(0.2f));
                Assert.That(l.Jitter, Is.EqualTo(0.03f));
                Assert.That(l.Loss, Is.EqualTo(0.05f));
            }
        }

        [Test]
        public void TheClientWorldMustMatchTheServer()
        {
            var server = World.CreateMatch(One, One, 1);
            var twoVtwo = new[] { AircraftType.Fighter, AircraftType.Fighter };
            Assert.Throws<ArgumentException>(() =>
                new NetSession(server, World.CreateMatch(twoVtwo, twoVtwo, 1), 0, new BotBrain(1), 0.1f, 0f, 0f, 1));
        }
    }
}
