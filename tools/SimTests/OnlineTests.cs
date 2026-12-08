using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Online play (docs/network.md): a host and clients talking over an in-memory network (with lag and loss where it matters), driven the
    /// way the game drives them. Bots fly every seat, so the sticks keep moving.
    /// </summary>
    public class OnlineTests
    {
        /// <summary>The game's frame loop for a host and its clients, on a fake clock.</summary>
        private sealed class Session : IDisposable
        {
            public readonly LoopbackNetwork Net = new LoopbackNetwork();
            public readonly OnlineHost Server;
            public readonly List<OnlineClient> Clients = new List<OnlineClient>();
            public readonly List<LoopbackTransport> Wires = new List<LoopbackTransport>();
            public World World;
            public double Now;
            public readonly List<SimEvent> HostEvents = new List<SimEvent>();
            public readonly List<List<SimEvent>> ClientEvents = new List<List<SimEvent>>();
            private readonly float _lag, _loss;

            public Session(int clients, float lag = 0f, float loss = 0f)
            {
                _lag = lag;
                _loss = loss;
                Server = new OnlineHost(Wrap(Net.Host, 1), "Host");
                for (int i = 0; i < clients; i++)
                {
                    var wire = Net.NewClient();
                    Wires.Add(wire);
                    Clients.Add(new OnlineClient(Wrap(wire, 10 + i), "Friend" + i, null) { BotSeat = true });
                    ClientEvents.Add(new List<SimEvent>());
                }
            }

            private ITransport Wrap(ITransport t, int seed) => _lag > 0f || _loss > 0f ? new LaggyTransport(t, _lag, _loss, seed, _lag * 0.3f) : t;

            public void Frame()
            {
                Now += SimConfig.Dt;
                Server.Poll(Now);
                if (World != null && World.State == MatchState.Running)
                {
                    Server.BeforeTick();
                    World.Tick(SimConfig.Dt);
                    Server.AfterTick();
                    foreach (var e in World.Events) if (e.Type != SimEventType.Sweep) HostEvents.Add(e);
                    World.Events.Clear();
                }
                for (int i = 0; i < Clients.Count; i++)
                {
                    var c = Clients[i];
                    c.Poll(Now);
                    c.TakeMatch();
                    c.Update(SimConfig.Dt);
                    if (c.World != null)
                    {
                        foreach (var e in c.World.Events) if (e.Type != SimEventType.Sweep) ClientEvents[i].Add(e);
                        c.World.Events.Clear();
                    }
                }
            }

            public void Run(float seconds) { for (int i = 0; i < (int)(seconds * SimConfig.TickRate); i++) Frame(); }

            public void Launch(int seed = 11, int teamSize = 2)
            {
                Server.TeamSize = teamSize;
                var s = Server.CreateMatch(seed);
                World = MatchSetup.Create(s, null);
                var host = World.Get(s.SlotOf(0));
                host.Pilot = new BotBrain(5);
                Server.BeginMatch(World, s);
            }

            public void Dispose()
            {
                foreach (var c in Clients) c.Dispose();
                Server.Dispose();
            }
        }

        [Test]
        public void PacketsReadBackWhatWasWritten()
        {
            var w = new ByteWriter();
            var q = Quaternion.Normalize(new Quaternion(0.3f, -0.5f, 0.1f, 0.8f));
            w.U8(200); w.I8(-5); w.U16(60000); w.I16(-1234); w.U32(4000000000u); w.F32(3.25f);
            w.Vec3(new Vector3(1, -2, 3)); w.Quat(q); w.Str("Mäverick"); w.LongStr(new string('x', 3000)); w.Small(0.3f, 0.6f);
            var r = new ByteReader(w.Buffer, w.Length);
            Assert.That(r.U8(), Is.EqualTo(200));
            Assert.That(r.I8(), Is.EqualTo(-5));
            Assert.That(r.U16(), Is.EqualTo(60000));
            Assert.That(r.I16(), Is.EqualTo(-1234));
            Assert.That(r.U32(), Is.EqualTo(4000000000u));
            Assert.That(r.F32(), Is.EqualTo(3.25f));
            Assert.That(r.Vec3(), Is.EqualTo(new Vector3(1, -2, 3)));
            var q2 = r.Quat();
            Assert.That(MathF.Abs(Quaternion.Dot(q, q2)), Is.GreaterThan(0.99999f));
            Assert.That(r.Str(), Is.EqualTo("Mäverick"));
            Assert.That(r.LongStr().Length, Is.EqualTo(3000));
            Assert.That(r.Small(0.6f), Is.EqualTo(0.3f).Within(0.005f));
            Assert.That(r.Ok, Is.True);
            r.U32();
            Assert.That(r.Ok, Is.False, "reading past the end is caught, not a crash");
        }

        [Test]
        public void FriendsJoinTheLobbyOnSeparateTeams()
        {
            using var s = new Session(2);
            s.Run(1f);
            Assert.That(s.Server.Players.Count, Is.EqualTo(3));
            foreach (var c in s.Clients)
            {
                Assert.That(c.State, Is.EqualTo(OnlineClient.Status.Lobby));
                Assert.That(c.Players.Count, Is.EqualTo(3));
                Assert.That(c.MyId, Is.GreaterThan(0));
            }
            Assert.That(s.Server.CountOnTeam(0), Is.EqualTo(2));
            Assert.That(s.Server.CountOnTeam(1), Is.EqualTo(1));

            // A friend asks to switch: the host moves them while there's room.
            var c1 = s.Clients[1];
            int was = c1.Me.Team;
            c1.WantTeam = 1 - was;
            s.Run(1f);
            Assert.That(c1.Me.Team, Is.EqualTo(1 - was));
        }

        [Test]
        public void TooManyPlayersAreTurnedAway()
        {
            using var s = new Session(NetConfig.MaxPlayers);
            s.Run(1.5f);
            Assert.That(s.Server.Players.Count, Is.EqualTo(NetConfig.MaxPlayers));
            var last = s.Clients[s.Clients.Count - 1];
            Assert.That(last.State, Is.EqualTo(OnlineClient.Status.Closed));
            Assert.That(last.CloseReason, Does.Contain("full"));
        }

        [Test]
        public void PredictionAgreesWithTheHostOnAPerfectNetwork()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch();
            s.Run(20f);
            var c = s.Clients[0];
            Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch));
            Assert.That(c.Snapshots, Is.GreaterThan(350));
            Assert.That(c.Jet.Alive, Is.True);
            TestContext.WriteLine($"max correction {c.MaxCorrection:0.000} m, snapshot {c.LastSnapshotBytes} B, delay {c.RoundTrip * 1000:0} ms");
            Assert.That(c.MaxCorrection, Is.LessThan(0.5f), "same code, same stick: the replay lands where the prediction did");

            // The host's jet for this player has flown the client's stick (it is not flying its map order).
            var hostJet = s.World.Get(c.Jet.Id);
            Assert.That(Vector3.Distance(hostJet.Position, c.Jet.Position), Is.LessThan(c.Jet.Speed * 0.2f + 5f));
        }

        [Test]
        public void PredictionStaysCloseWithLagAndLoss()
        {
            using var s = new Session(1, lag: 0.06f, loss: 0.05f);
            s.Run(1f);
            s.Launch();
            s.Run(40f);
            var c = s.Clients[0];
            Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch));
            var corr = new List<float>(c.Net.Corrections);
            corr.Sort();
            float median = corr.Count > 0 ? corr[corr.Count / 2] : 0f;
            float p95 = corr.Count > 0 ? corr[(int)(corr.Count * 0.95f)] : 0f;
            TestContext.WriteLine($"corrections: median {median:0.00} m, 95% {p95:0.00} m, max {c.MaxCorrection:0.0} m, delay {c.RoundTrip * 1000:0} ms, {c.Snapshots} snapshots");
            Assert.That(median, Is.LessThan(1f));
            Assert.That(p95, Is.LessThan(15f));
            Assert.That(c.RoundTrip, Is.LessThan(0.35f));
        }

        [Test]
        public void EveryEventReachesEveryClientOnce()
        {
            using var s = new Session(2, lag: 0.04f, loss: 0.1f);
            s.Run(1f);
            s.Launch(seed: 3, teamSize: 2);
            s.Run(200f);
            s.Run(3f); // let the last snapshots land
            TestContext.WriteLine($"host events {s.HostEvents.Count}, state {s.World.State}");
            Assert.That(s.HostEvents.Count, Is.GreaterThan(5));
            for (int i = 0; i < s.Clients.Count; i++)
            {
                var got = s.ClientEvents[i];
                if (got.Count != s.HostEvents.Count)
                {
                    for (int k = 0; k < Math.Max(got.Count, s.HostEvents.Count); k++)
                        TestContext.WriteLine($"{k}: host {(k < s.HostEvents.Count ? s.HostEvents[k].Type + " " + s.HostEvents[k].Text : "-")} | client {(k < got.Count ? got[k].Type + " " + got[k].Text : "-")}");
                }
                Assert.That(got.Count, Is.EqualTo(s.HostEvents.Count), $"client {i}");
                // A flare pair's event is played when the pair is drawn (the dropping jet's clock), so those may come later;
                // everything else comes in the host's order.
                var hostRest = s.HostEvents.FindAll(e => e.Type != SimEventType.Flares);
                var gotRest = got.FindAll(e => e.Type != SimEventType.Flares);
                Assert.That(gotRest.Count, Is.EqualTo(hostRest.Count), $"client {i}");
                for (int k = 0; k < gotRest.Count; k++)
                {
                    Assert.That(gotRest[k].Type, Is.EqualTo(hostRest[k].Type));
                    Assert.That(gotRest[k].Text, Is.EqualTo(hostRest[k].Text));
                }
                foreach (var a in s.World.Aircraft)
                    Assert.That(got.FindAll(e => e.Type == SimEventType.Flares && e.ActorId == a.Id).Count,
                        Is.EqualTo(s.HostEvents.FindAll(e => e.Type == SimEventType.Flares && e.ActorId == a.Id).Count), $"client {i}, flares of jet {a.Id}");
            }
        }

        /// <summary>Where the host had each flare, by flare id and age (both sides add the same dt, so ages match exactly).</summary>
        private sealed class FlareLog
        {
            public readonly Dictionary<(int Id, float Age), (int Tick, Vector3 Position)> At = new Dictionary<(int, float), (int, Vector3)>();
            public readonly Dictionary<int, int> Released = new Dictionary<int, int>(), LastSeen = new Dictionary<int, int>();
            public readonly Dictionary<int, Flare> Objects = new Dictionary<int, Flare>(); // once gone, its Age is the age it went out at

            public void Record(World w)
            {
                foreach (var f in w.Flares)
                {
                    At[(f.Id, f.Age)] = (w.Ticks, f.Position);
                    if (!Released.ContainsKey(f.Id)) Released[f.Id] = w.Ticks;
                    LastSeen[f.Id] = w.Ticks;
                    Objects[f.Id] = f;
                }
            }
        }

        [Test]
        public void FlaresAreDrawnOnClientsWhereTheHostHasThem()
        {
            const float lag = 0.06f, jitter = lag * 0.3f;
            // Stated tolerance on top of the link and the interpolation delay: three lost snapshots in a row (5% loss each).
            const float tolerance = 3f * SimConfig.SnapshotInterval * SimConfig.Dt;
            int lateTicks = (int)MathF.Ceiling((lag + jitter + SimConfig.InterpolationDelay + tolerance) / SimConfig.Dt);

            using var s = new Session(2, lag: lag, loss: 0.05f);
            s.Run(1f);
            s.Launch(seed: 3, teamSize: 3);
            var host = new FlareLog();
            var firstShown = new List<Dictionary<int, int>> { new Dictionary<int, int>(), new Dictionary<int, int>() };
            var drawn = new List<Dictionary<int, Flare>> { new Dictionary<int, Flare>(), new Dictionary<int, Flare>() };
            var ahead = new List<(int Id, float Age, Vector3 Position)>(); // our own, drawn ahead of the host: checked at the end
            int checkedPositions = 0;
            float worstMiss = 0f, worstLate = 0f;
            int frames = (int)(240f * SimConfig.TickRate);
            for (int k = 0; k < frames && s.World.State == MatchState.Running; k++)
            {
                s.Frame();
                host.Record(s.World);
                for (int i = 0; i < s.Clients.Count; i++)
                {
                    if (s.Clients[i].World == null) continue;
                    var seen = new HashSet<int>();
                    foreach (var f in s.Clients[i].World.Flares)
                    {
                        Assert.That(seen.Add(f.Id), Is.True, $"client {i} draws flare {f.Id} twice");
                        if (!firstShown[i].ContainsKey(f.Id)) firstShown[i][f.Id] = s.World.Ticks;
                        drawn[i][f.Id] = f;
                        if (!host.At.TryGetValue((f.Id, f.Age), out var h)) { ahead.Add((f.Id, f.Age, f.Position)); continue; }
                        checkedPositions++;
                        worstMiss = MathF.Max(worstMiss, Vector3.Distance(f.Position, h.Position));
                        worstLate = MathF.Max(worstLate, (s.World.Ticks - h.Tick) * SimConfig.Dt);
                    }
                }
            }
            var overAt = s.World.Ticks;
            int aheadChecked = 0;
            foreach (var (id, age, pos) in ahead)
            {
                if (!host.At.TryGetValue((id, age), out var h)) continue; // the match ended first
                aheadChecked++;
                worstMiss = MathF.Max(worstMiss, Vector3.Distance(pos, h.Position));
            }
            TestContext.WriteLine($"state {s.World.State} at {overAt * SimConfig.Dt:0} s, host flares {host.Released.Count}, positions checked {checkedPositions} (+{aheadChecked} of our own drawn ahead of the host), worst miss {worstMiss:0.0000} m, worst late {worstLate * 1000:0} ms (bound {lateTicks * SimConfig.Dt * 1000:0} ms)");
            Assert.That(host.Released.Count, Is.GreaterThan(20), "the match had flares in it");
            Assert.That(worstMiss, Is.LessThan(0.01f), "the same ballistic steps from the same start");
            Assert.That(worstLate, Is.LessThanOrEqualTo(lateTicks * SimConfig.Dt + 1e-4f), "drawn no further behind the host than the link, the interpolation delay and the tolerance");

            for (int i = 0; i < s.Clients.Count; i++)
            {
                foreach (var kv in host.Released)
                {
                    int id = kv.Key, released = kv.Value;
                    if (released > overAt - lateTicks) continue; // too late in the match to have arrived
                    Assert.That(firstShown[i].ContainsKey(id), Is.True, $"client {i} never drew flare {id}");
                    Assert.That(firstShown[i][id] - released, Is.LessThanOrEqualTo(lateTicks), $"client {i}, flare {id}: appeared late");
                    // Burnt out (or in the ground) on the host while the match ran: it went out on the client at the same age.
                    var hostFlare = host.Objects[id];
                    if (host.LastSeen[id] < overAt - 1 && !s.Clients[i].World.Flares.Contains(drawn[i][id]))
                        Assert.That(drawn[i][id].Age, Is.EqualTo(hostFlare.Age), $"client {i}, flare {id}: went out at another time");
                }
            }

            // After the match nothing is left burning on the clients.
            s.Run(WeaponDefs.Flare.BurnTime + 1f);
            foreach (var c in s.Clients) Assert.That(c.World.Flares, Is.Empty);
        }

        /// <summary>Flies a jet as its pilot would, with the flare button held (with automatic flares off, a pair every interval).</summary>
        private sealed class HoldFlares : IPilot
        {
            private readonly IPilot _inner;
            public HoldFlares(IPilot inner) { _inner = inner; }
            public void Think(World w, Aircraft me, float dt, ref ControlInput input) { _inner?.Think(w, me, dt, ref input); input.Flares = true; }
        }

        [Test]
        public void EnvelopeBytesWithAndWithoutFlares()
        {
            var fl = WeaponDefs.Flare;
            bool auto = fl.Auto;
            try
            {
                using var s = new Session(1);
                s.Run(0.5f);
                s.Launch(seed: 5, teamSize: 4);
                s.Run(3f);
                int without = 0, n = 0;
                for (int k = 0; k < 60; k++) { s.Frame(); if (s.World.Ticks % SimConfig.SnapshotInterval == 0) { without += s.Server.LastPacketBytes; n++; } }
                float meanWithout = (float)without / n;

                fl.Auto = false;
                foreach (var a in s.World.Aircraft) a.Pilot = new HoldFlares(a.Pilot);
                int with = 0, max = 0, maxFlares = 0;
                n = 0;
                for (int k = 0; k < 120; k++)
                {
                    s.Frame();
                    if (s.World.Ticks % SimConfig.SnapshotInterval != 0) continue;
                    with += s.Server.LastPacketBytes; n++;
                    max = Math.Max(max, s.Server.LastPacketBytes);
                    maxFlares = Math.Max(maxFlares, s.World.Flares.Count);
                }
                float meanWith = (float)with / n;
                TestContext.WriteLine($"4v4 envelope: {meanWithout:0} B without flares; every jet flaring: {meanWith:0} B mean, {max} B at most ({maxFlares} flares in the air)");
                Assert.That(s.Clients[0].World.Flares.Count, Is.GreaterThan(0));
                Assert.That(max - meanWithout, Is.LessThan(8 * 100), "at most one pair a jet in an envelope, each under 100 B");
            }
            finally { fl.Auto = auto; }
        }

        [Test]
        public void MapOrdersGoToTheHostAndOnlyForYourSide()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(teamSize: 3);
            s.Run(1f);
            var c = s.Clients[0];
            var me = c.Jet;
            Aircraft mate = null, enemy = null;
            foreach (var a in c.World.Aircraft)
            {
                if (a.Team == me.Team && !a.IsPlayer && mate == null) mate = a;
                if (a.Team != me.Team && enemy == null) enemy = a;
            }
            Assert.That(mate, Is.Not.Null);
            c.SendOrder(mate, Order.MoveTo(new Vector3(5000, 0, 2000), 7000f));
            c.SendOrder(enemy, Order.MoveTo(new Vector3(-5000, 0, 0), 600f));
            s.Run(0.5f);
            var hostMate = s.World.Get(mate.Id);
            Assert.That(hostMate.Order.Kind, Is.EqualTo(OrderKind.MoveTo));
            Assert.That(hostMate.Order.Point.Y, Is.EqualTo(7000f));
            Assert.That(s.World.Get(enemy.Id).Order.Point.Y, Is.Not.EqualTo(600f), "no orders to the other team");
            Assert.That(mate.Order.Point.Y, Is.EqualTo(7000f), "the client's map shows the order the host took");
        }

        [Test]
        public void ADroppedPlayerIsReplacedByABot()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch();
            s.Run(2f);
            int id = s.Clients[0].Jet.Id;
            Assert.That(s.World.Get(id).Pilot, Is.InstanceOf<RemotePilot>());
            s.Wires[0].Closed = true; // pulled the cable
            s.Run((float)NetConfig.Timeout + 1f);
            Assert.That(s.World.Get(id).Pilot, Is.InstanceOf<BotBrain>());
            Assert.That(s.World.Get(id).IsPlayer, Is.False);
            Assert.That(s.Server.Players.Count, Is.EqualTo(1));
            Assert.That(s.Server.Notices, Has.Some.Contains("lost connection"));
        }

        [Test]
        public void TheHostEndingTheMatchSendsClientsToTheLobby()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch();
            s.Run(2f);
            s.Server.EndMatch();
            s.World = null;
            s.Run(1f);
            Assert.That(s.Clients[0].State, Is.EqualTo(OnlineClient.Status.Lobby));
            s.Launch(seed: 99);
            s.Run(1f);
            Assert.That(s.Clients[0].State, Is.EqualTo(OnlineClient.Status.InMatch));
            Assert.That(s.Clients[0].Match.Seed, Is.EqualTo(99));
        }

        [Test]
        public void TheHostsDevMenuValuesAreUsedForTheMatchThenPutBack()
        {
            var t = Tuning.All.Find(x => x.Key == "Missile.Max turn (g)");
            float def = t.Default;
            try
            {
                using var s = new Session(1);
                s.Run(0.5f);
                t.Set(def + 5f); // the host's change
                s.Launch();
                t.Set(def);      // pretend the client is another PC with defaults
                s.Run(1f);
                Assert.That(t.Get(), Is.EqualTo(def + 5f), "the client flies the host's numbers");
                s.Clients[0].Dispose();
                Assert.That(t.Get(), Is.EqualTo(def), "and gets its own back after");
            }
            finally { t.Apply(def); }
        }

        [Test]
        public void RealUdpOnThisPc()
        {
            var hostSocket = UdpTransport.Host(0);
            int port = hostSocket.LocalPort;
            var server = new OnlineHost(hostSocket, "Host");
            var client = new OnlineClient(UdpTransport.Join("127.0.0.1:" + port, NetConfig.DefaultPort), "Friend", null);
            try
            {
                double now = 0;
                for (int i = 0; i < 200 && client.State != OnlineClient.Status.Lobby; i++)
                {
                    now += 0.02;
                    server.Poll(now);
                    client.Poll(now);
                    System.Threading.Thread.Sleep(5);
                }
                Assert.That(client.State, Is.EqualTo(OnlineClient.Status.Lobby));
                Assert.That(server.Players.Count, Is.EqualTo(2));
            }
            finally
            {
                client.Dispose();
                server.Dispose();
            }
        }
    }
}
