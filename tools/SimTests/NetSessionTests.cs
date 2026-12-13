using System;
using System.Collections.Generic;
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
        private static readonly AircraftType[] One = { AircraftType.Base };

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
            var types = new[] { AircraftType.Base, AircraftType.Base };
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
            var twoVtwo = new[] { AircraftType.Base, AircraftType.Base };
            Assert.Throws<ArgumentException>(() =>
                new NetSession(server, World.CreateMatch(twoVtwo, twoVtwo, 1), 0, new BotBrain(1), 0.1f, 0f, 0f, 1));
        }

        /// <summary>Where the server had each flare, by flare id and age (both sides add the same dt, so ages match exactly).</summary>
        private sealed class FlareLog
        {
            public readonly Dictionary<(int Id, float Age), (int Tick, Vector3 Position)> At = new Dictionary<(int, float), (int, Vector3)>();
            public readonly Dictionary<int, int> Released = new Dictionary<int, int>(), LastSeen = new Dictionary<int, int>();
            public readonly Dictionary<int, Flare> Objects = new Dictionary<int, Flare>(); // once gone, its Age is the age it went out at

            public void Record(World w, int tick)
            {
                foreach (var f in w.Flares)
                {
                    At[(f.Id, f.Age)] = (tick, f.Position);
                    if (!Released.ContainsKey(f.Id)) Released[f.Id] = tick;
                    LastSeen[f.Id] = tick;
                    Objects[f.Id] = f;
                }
            }
        }

        [Test]
        public void FlaresAreDrawnAndHeardOnTheClockTheirJetIsDrawnOn()
        {
            var fl = WeaponDefs.Flare;
            bool auto = fl.Auto;
            fl.Auto = false; // the button releases flares: the script's, and the bots' own
            try { FlaresAreDrawnAndHeard(seed: 1); }
            finally { fl.Auto = auto; }
        }

        private static void FlaresAreDrawnAndHeard(int seed)
        {
            const float lag = 0.08f, jitter = 0.02f, loss = 0.05f;
            // On top of the link and the interpolation delay: three lost snapshots in a row.
            const float tolerance = 3f * SimConfig.SnapshotInterval * SimConfig.Dt;
            int lateTicks = (int)MathF.Ceiling((lag + jitter + SimConfig.InterpolationDelay + tolerance) / SimConfig.Dt);
            var types = new[] { AircraftType.Base, AircraftType.Base, AircraftType.Base };
            var server = World.CreateMatch(types, types, seed);
            server.Aircraft[0].IsPlayer = true;
            // The player's flares go up the input link and are predicted; two server bots, one on each side, flare too.
            var n = new NetSession(server, World.CreateMatch(types, types, seed), server.Aircraft[0].Id, new ScriptedFlares(new BotBrain(1)), lag, jitter, loss, seed);
            var bots = server.Aircraft.Where(a => a.Id != n.PlayerId).GroupBy(a => a.Team).Select(g => g.First()).ToList();
            foreach (var a in bots) a.Pilot = new ScriptedFlares(a.Pilot);
            int scripted = 1 + bots.Count;
            Assert.That(bots.Select(a => a.Team).Distinct().Count(), Is.EqualTo(2));

            var log = new FlareLog();
            var firstShown = new Dictionary<int, int>();
            var drawn = new Dictionary<int, Flare>();
            var ahead = new List<(int Id, float Age, Vector3 Position)>(); // our own, drawn ahead of the server: checked at the end
            var heard = new List<(int Actor, int Tick)>();
            int checkedOwn = 0, checkedOthers = 0;
            float worstMiss = 0f;
            int steps = (int)(240f * SimConfig.TickRate);
            for (int k = 0; k < steps && n.Server.State == MatchState.Running; k++)
            {
                n.Step();
                Assert.That(n.Server.Ticks, Is.EqualTo(n.Tick).Or.EqualTo(n.Tick - 1), "the server's tick is the session's while it runs");
                log.Record(n.Server, n.Server.Ticks);
                Look();
            }
            int overAt = n.Tick;
            for (int k = 0; k < (int)((WeaponDefs.Flare.BurnTime + 1f) * SimConfig.TickRate); k++) { n.Step(); Look(); }

            void Look()
            {
                var seen = new HashSet<int>();
                foreach (var f in n.View.Flares)
                {
                    Assert.That(seen.Add(f.Id), Is.True, $"flare {f.Id} drawn twice");
                    if (!firstShown.ContainsKey(f.Id)) firstShown[f.Id] = n.Tick;
                    drawn[f.Id] = f;
                    if (!log.At.TryGetValue((f.Id, f.Age), out var h)) { ahead.Add((f.Id, f.Age, f.Position)); continue; }
                    if (f.OwnerId == n.PlayerId) checkedOwn++; else checkedOthers++;
                    worstMiss = MathF.Max(worstMiss, Vector3.Distance(f.Position, h.Position));
                }
                foreach (var e in n.View.Events) if (e.Type == SimEventType.Flares) heard.Add((e.ActorId, n.Tick));
                n.View.Events.Clear(); // as the game does each tick
            }

            foreach (var (id, age, pos) in ahead)
            {
                if (!log.At.TryGetValue((id, age), out var h)) continue; // the match ended first
                if (log.Objects[id].OwnerId == n.PlayerId) checkedOwn++; else checkedOthers++;
                worstMiss = MathF.Max(worstMiss, Vector3.Distance(pos, h.Position));
            }
            TestContext.WriteLine($"seed {seed}: over at {overAt * SimConfig.Dt:0} s, server flares {log.Released.Count}, positions checked {checkedOwn} own + {checkedOthers} others, worst miss {worstMiss:0.0000} m");
            Assert.That(log.Released.Count, Is.GreaterThanOrEqualTo(2 * ScriptedFlares.Pairs * scripted), "every scripted pair was released");
            Assert.That(checkedOwn, Is.GreaterThan(0), "the player's own flares are drawn");
            Assert.That(checkedOthers, Is.GreaterThan(0), "other jets' flares are drawn");
            Assert.That(worstMiss, Is.LessThan(0.01f), "the same ballistic steps from the same start");

            foreach (var kv in log.Released)
            {
                int id = kv.Key, released = kv.Value;
                if (released > overAt - lateTicks) continue; // too late in the match to have arrived
                Assert.That(firstShown.ContainsKey(id), Is.True, $"flare {id} never drawn");
                Assert.That(firstShown[id] - released, Is.LessThanOrEqualTo(lateTicks), $"flare {id}: appeared late");
                // Burnt out (or in the ground) on the server while the match ran: it went out in the view at the same age.
                if (log.LastSeen[id] < overAt - 1 && !n.View.Flares.Contains(drawn[id]))
                    Assert.That(drawn[id].Age, Is.EqualTo(log.Objects[id].Age), $"flare {id}: went out at another time");
            }
            Assert.That(n.View.Flares, Is.Empty, "nothing left burning after the match");

            // One Flares event per pair the server released (each releases two, the last maybe one), heard when it is drawn.
            foreach (var a in n.Server.Aircraft)
            {
                int pairs = (a.StartFlares - a.Flares + 1) / 2;
                Assert.That(heard.Count(h => h.Actor == a.Id), Is.EqualTo(pairs), $"flare events of jet {a.Id}");
            }
            var shownPairs = log.Released.Where(kv => firstShown.ContainsKey(kv.Key))
                .GroupBy(kv => (Owner: log.Objects[kv.Key].OwnerId, Released: kv.Value))
                .Select(g => (g.Key.Owner, Tick: g.Min(kv => firstShown[kv.Key])));
            foreach (var grp in shownPairs.GroupBy(p => p))
                Assert.That(heard.Count(h => h.Actor == grp.Key.Owner && h.Tick == grp.Key.Tick), Is.GreaterThanOrEqualTo(grp.Count()),
                    $"jet {grp.Key.Owner}: a pair first drawn on tick {grp.Key.Tick} was heard then");
        }
    }
}
