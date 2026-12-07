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
    /// Online play: a host and clients talking over an in-memory network (with lag and loss where it matters), driven the
    /// way the game drives them. Bots fly every seat, so the sticks keep moving.
    /// </summary>
    public class NetTests
    {
        /// <summary>The game's frame loop for a host and its clients, on a fake clock.</summary>
        private sealed class Session : IDisposable
        {
            public readonly LoopbackNetwork Net = new LoopbackNetwork();
            public readonly NetServer Server;
            public readonly List<NetClient> Clients = new List<NetClient>();
            public readonly List<LoopbackTransport> Wires = new List<LoopbackTransport>();
            public World World;
            public double Now;
            public readonly List<SimEvent> HostEvents = new List<SimEvent>();
            public readonly List<List<SimEvent>> ClientEvents = new List<List<SimEvent>>();
            public readonly List<float> Corrections = new List<float>();
            private readonly float _lag, _loss;

            public Session(int clients, float lag = 0f, float loss = 0f)
            {
                _lag = lag;
                _loss = loss;
                Server = new NetServer(Wrap(Net.Host, 1), "Host");
                for (int i = 0; i < clients; i++)
                {
                    var wire = Net.NewClient();
                    Wires.Add(wire);
                    Clients.Add(new NetClient(Wrap(wire, 10 + i), "Friend" + i, null) { BotSeat = true });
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
                    if (c.LastCorrection > 0f) { Corrections.Add(c.LastCorrection); }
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
        public void RestoredBodyFliesTheSameToTheBit()
        {
            var a = new FlightBody();
            a.Reset(new Vector3(0, 3000, 0), SimMath.Forward, 220f);
            a.Input = new PilotInput { Pitch = 0.6f, Roll = 0.4f, Throttle = 0.8f };
            for (int i = 0; i < 300; i++) a.Step();
            var saved = a.Capture();
            for (int i = 0; i < 400; i++) a.Step();
            var b = new FlightBody();
            b.Restore(saved);
            for (int i = 0; i < 400; i++) b.Step();
            Assert.That(b.Position, Is.EqualTo(a.Position));
            Assert.That(b.Rotation, Is.EqualTo(a.Rotation));
            Assert.That(b.G, Is.EqualTo(a.G));
        }

        [Test]
        public void FriendsJoinTheLobbyOnSeparateTeams()
        {
            using var s = new Session(2);
            s.Run(1f);
            Assert.That(s.Server.Players.Count, Is.EqualTo(3));
            foreach (var c in s.Clients)
            {
                Assert.That(c.State, Is.EqualTo(NetClient.Status.Lobby));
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
            Assert.That(last.State, Is.EqualTo(NetClient.Status.Closed));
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
            Assert.That(c.State, Is.EqualTo(NetClient.Status.InMatch));
            Assert.That(c.Snapshots, Is.GreaterThan(500));
            Assert.That(c.Jet.Alive, Is.True);
            TestContext.WriteLine($"max correction {c.MaxCorrection:0.000} m, snapshot {c.LastSnapshotBytes} B, delay {c.Delay * 1000:0} ms");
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
            Assert.That(c.State, Is.EqualTo(NetClient.Status.InMatch));
            s.Corrections.Sort();
            float median = s.Corrections.Count > 0 ? s.Corrections[s.Corrections.Count / 2] : 0f;
            float p95 = s.Corrections.Count > 0 ? s.Corrections[(int)(s.Corrections.Count * 0.95f)] : 0f;
            TestContext.WriteLine($"corrections: median {median:0.00} m, 95% {p95:0.00} m, max {c.MaxCorrection:0.0} m, delay {c.Delay * 1000:0} ms, {c.Snapshots} snapshots");
            Assert.That(median, Is.LessThan(1f));
            Assert.That(p95, Is.LessThan(15f));
            Assert.That(c.Delay, Is.LessThan(0.3f));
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
                for (int k = 0; k < got.Count; k++)
                {
                    Assert.That(got[k].Type, Is.EqualTo(s.HostEvents[k].Type));
                    Assert.That(got[k].Text, Is.EqualTo(s.HostEvents[k].Text));
                }
            }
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
            Assert.That(s.World.Get(id).Pilot, Is.InstanceOf<PlayerPilot>());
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
            Assert.That(s.Clients[0].State, Is.EqualTo(NetClient.Status.Lobby));
            s.Launch(seed: 99);
            s.Run(1f);
            Assert.That(s.Clients[0].State, Is.EqualTo(NetClient.Status.InMatch));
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
            var server = new NetServer(hostSocket, "Host");
            var client = new NetClient(UdpTransport.Join("127.0.0.1:" + port, NetConfig.DefaultPort), "Friend", null);
            try
            {
                double now = 0;
                for (int i = 0; i < 200 && client.State != NetClient.Status.Lobby; i++)
                {
                    now += 0.02;
                    server.Poll(now);
                    client.Poll(now);
                    System.Threading.Thread.Sleep(5);
                }
                Assert.That(client.State, Is.EqualTo(NetClient.Status.Lobby));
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
