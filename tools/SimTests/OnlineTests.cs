using System;
using System.Collections.Generic;
using System.Linq;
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
            /// <summary>Set to record the match on the host as the game does (issue #94), and its net log.</summary>
            public ReplayRecorder Recorder;
            public HostNetLog Log;
            public readonly List<string> LogLines = new List<string>();
            private readonly float _lag, _loss, _duplicate, _reorder;
            /// <summary>Frames client <paramref name="i"/>'s game stands still for (a hitch): no packets read or sent, and its clock loses them.</summary>
            public readonly Dictionary<int, int> Frozen = new Dictionary<int, int>();

            /// <param name="duplicate">Chance each datagram is sent twice (each copy with its own delay).</param>
            /// <param name="reorder">Chance each datagram is held back by up to 0.15 s more, so later ones overtake it.</param>
            public Session(int clients, float lag = 0f, float loss = 0f, float duplicate = 0f, float reorder = 0f)
            {
                _lag = lag;
                _loss = loss;
                _duplicate = duplicate;
                _reorder = reorder;
                ServerTransport = Wrap(Net.Host, 1);
                Server = new OnlineHost(ServerTransport, "Host");
                for (int i = 0; i < clients; i++)
                {
                    var wire = Net.NewClient();
                    Wires.Add(wire);
                    var t = (Meter)Wrap(wire, 10 + i);
                    ClientTransports.Add(t);
                    Clients.Add(new OnlineClient(t, "Friend" + i, null, TokenOf(i)) { BotSeat = true });
                    ClientEvents.Add(new List<SimEvent>());
                }
            }

            /// <summary>Each test client's seat key: distinct, as two installs' are.</summary>
            public static ulong TokenOf(int i) => 0xA11C1C1E5000UL + (ulong)i;

            /// <summary>
            /// The game on client <paramref name="i"/> starts again (a crash, a new network): the old one goes silent for good and a
            /// fresh client with <paramref name="token"/> joins from a new address in its place.
            /// </summary>
            public OnlineClient Restart(int i, ulong token)
            {
                Wires[i].Closed = true;
                var wire = Net.NewClient();
                Wires[i] = wire;
                var t = (Meter)Wrap(wire, 100 + i);
                ClientTransports[i] = t;
                Clients[i] = new OnlineClient(t, "Friend" + i, null, token) { BotSeat = true };
                ClientEvents[i] = new List<SimEvent>();
                return Clients[i];
            }

            /// <summary>Another friend joins, from a new address.</summary>
            public OnlineClient Add(ulong token, string name = "Late")
            {
                var wire = Net.NewClient();
                Wires.Add(wire);
                var t = (Meter)Wrap(wire, 200 + Clients.Count);
                ClientTransports.Add(t);
                var c = new OnlineClient(t, name, null, token) { BotSeat = true };
                Clients.Add(c);
                ClientEvents.Add(new List<SimEvent>());
                return c;
            }

            private ITransport Wrap(ITransport t, int seed) => new Meter(_lag > 0f || _loss > 0f || _duplicate > 0f || _reorder > 0f
                ? new LaggyTransport(t, _lag, _loss, seed, _lag * 0.3f) { Duplicate = _duplicate, Reorder = _reorder, ReorderDelay = 0.15f }
                : t);

            /// <summary>The largest datagram the host sent, and the largest any client sent.</summary>
            public int MaxDown => ((Meter)ServerTransport).Max;
            public int MaxUp { get { int m = 0; foreach (var c in ClientTransports) m = Math.Max(m, c.Max); return m; } }
            public ITransport ServerTransport;
            public readonly List<Meter> ClientTransports = new List<Meter>();

            /// <summary>The clients' games stop stepping them, as on the results screen's way into the debrief: only polled.</summary>
            public bool PollOnly;

            public void Frame()
            {
                Now += SimConfig.Dt;
                Server.Poll(Now);
                if (World != null && World.State == MatchState.Running)
                {
                    Server.BeforeTick();
                    World.Tick(SimConfig.Dt);
                    Server.AfterTick();
                    Recorder?.Capture();
                    foreach (var e in World.Events) if (e.Type != SimEventType.Sweep) HostEvents.Add(e);
                    World.Events.Clear();
                }
                if (Log != null) { Log.Sample(Now, World?.Ticks ?? 0); LogLines.AddRange(Log.Take()); }
                for (int i = 0; i < Clients.Count; i++)
                {
                    var c = Clients[i];
                    if (Frozen.TryGetValue(i, out int left) && left > 0) { Frozen[i] = left - 1; continue; }
                    c.Poll(Now);
                    c.TakeMatch();
                    if (!PollOnly) c.Update(SimConfig.Dt);
                    if (c.World != null)
                    {
                        foreach (var e in c.World.Events) if (e.Type != SimEventType.Sweep) ClientEvents[i].Add(e);
                        c.World.Events.Clear();
                    }
                }
            }

            public void Run(float seconds) { for (int i = 0; i < (int)(seconds * SimConfig.TickRate); i++) Frame(); }

            public void Launch(int seed = 11, int teamSize = 2, bool record = false, int freeForAll = 0, bool airfield = false)
            {
                Server.FreeForAll = freeForAll;
                Server.Airfield = airfield;
                Server.TeamSize = teamSize;
                var s = Server.CreateMatch(seed);
                World = MatchSetup.Create(s, null);
                var host = World.Get(s.SlotOf(0));
                host.Pilot = new BotBrain(5);
                Server.BeginMatch(World, s);
                if (record) Recorder = new ReplayRecorder(s, World);
                Log?.Begin(s, Recorder);
            }

            /// <summary>Attack and defend's second round, as the game begins it.</summary>
            public void LaunchRound()
            {
                var s = Server.CreateRound(World);
                World = MatchSetup.Create(s, null);
                World.Get(s.SlotOf(0)).Pilot = new BotBrain(5);
                Server.BeginMatch(World, s);
            }

            /// <summary>The host's recording taken for writing, with the host's seat changes in it (as the game's recorder does).</summary>
            public Replay Recording() => Recorder?.Finish(Server.SessionEvents);

            public void Dispose()
            {
                foreach (var c in Clients) c.Dispose();
                Server.Dispose();
            }
        }

        /// <summary>
        /// Every datagram any test sends goes through here: none may be over the budget (NetConfig.MaxDatagram), in either
        /// direction, or it would travel as IP fragments.
        /// </summary>
        private sealed class Meter : ITransport
        {
            private readonly ITransport _inner;
            public ITransport Inner => _inner;
            public int Max, Count;
            public long Bytes;
            /// <summary>Per peer: datagrams sent to it, and the largest.</summary>
            public readonly Dictionary<int, (int Count, int Max)> ToPeer = new Dictionary<int, (int, int)>();
            /// <summary>Copies of datagrams sent lately (every few), to fuzz with.</summary>
            public readonly List<byte[]> Samples = new List<byte[]>();
            /// <summary>Datagrams sent per peer and packet type (the first byte).</summary>
            public readonly Dictionary<(int Peer, int Type), int> Types = new Dictionary<(int, int), int>();
            public int CountOf(int peer, PacketType type) => Types.TryGetValue((peer, (int)type), out int n) ? n : 0;
            public int CountOf(PacketType type) { int n = 0; foreach (var kv in Types) if (kv.Key.Type == (int)type) n += kv.Value; return n; }
            public Meter(ITransport inner) { _inner = inner; }
            public bool Receive(out int peer, out byte[] data, out int length) => _inner.Receive(out peer, out data, out length);
            public void Send(int peer, byte[] data, int length)
            {
                Assert.That(length, Is.LessThanOrEqualTo(NetConfig.MaxDatagram), "a datagram over the budget");
                Max = Math.Max(Max, length);
                Count++;
                Bytes += length;
                ToPeer.TryGetValue(peer, out var to);
                ToPeer[peer] = (to.Count + 1, Math.Max(to.Max, length));
                if (length > 0) { Types.TryGetValue((peer, data[0]), out int tn); Types[(peer, data[0])] = tn + 1; }
                if (Count % 7 == 0)
                {
                    if (Samples.Count >= 64) Samples.RemoveAt(0);
                    Samples.Add(data.AsSpan(0, length).ToArray());
                }
                _inner.Send(peer, data, length);
            }
            public void Drop(int peer) => _inner.Drop(peer);
            public void Update(double now) => _inner.Update(now);
            public void Dispose() => _inner.Dispose();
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

            // The host's jet for this player has flown the client's stick (the autopilot is not holding its course).
            var hostJet = s.World.Get(c.Jet.Id);
            Assert.That(Vector3.Distance(hostJet.Position, c.Jet.Position), Is.LessThan(c.Jet.Speed * 0.2f + 5f));
        }

        /// <summary>Host and client work out the gate a full pull is caught at (<see cref="PullGate"/>), its pull and its throttle by themselves, and must agree.</summary>
        [Test]
        public void TheGatesOfAFullPullAgreeWithTheHost([Values(0f, 1f)] float throttle)
        {
            using var s = new Session(1);
            s.Clients[0].BotSeat = false;
            s.Run(0.5f);
            s.Launch();
            s.Run(1f);
            var c = s.Clients[0];
            float held = 0f;
            for (int k = 0; k < 12 * SimConfig.TickRate && c.Jet.Alive; k++)
            {
                c.Pilot.HoldCourse = false;
                c.Pilot.Stick = new ControlInput { Pitch = 1f, Roll = k < SimConfig.TickRate / 2 ? 0.6f : 0f, Throttle = throttle, HoldTurn = true, OverPull = k > 5 * SimConfig.TickRate && k < 5.3f * SimConfig.TickRate };
                s.Frame();
                if (c.Jet.Body.PullNow < c.Jet.Body.PullLimit) held += SimConfig.Dt;
            }
            TestContext.WriteLine($"max correction {c.MaxCorrection:0.000} m, {held:0.0} s short of the fixed limit");
            Assert.That(s.World.Get(c.Jet.Id).Input.HoldTurn, Is.True, "the host flies it too");
            Assert.That((c.Jet.Body.Gate, s.World.Get(c.Jet.Id).Body.Gate), Is.EqualTo((PullGate.RadiusLocked, PullGate.RadiusLocked)), "the limiter was off for a moment");
            Assert.That(held, Is.GreaterThan(3f));
            Assert.That(c.MaxCorrection, Is.LessThan(0.5f));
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
            s.Launch(seed: 4, teamSize: 2); // a match with things happening in it
            s.Run(200f);
            s.Run(3f); // let the last snapshots land
            AssertEveryEventOnce(s);
        }

        /// <summary>Every event the host had reached every client once, in the host's order (a flare pair's when it is drawn).</summary>
        private static void AssertEveryEventOnce(Session s)
        {
            // A match still running can make an event in its last moment, too late to have crossed the link: run on until it has.
            for (int i = 0; i < 20 && s.World.State == MatchState.Running && s.World.Time - s.HostEvents[^1].Time < 1f; i++) s.Run(1f);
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

        /// <summary>
        /// Seeds 2, 21, 23 and 28 have several jets dropping bursts at once. While events had 240 bytes of an envelope and no more,
        /// their pairs waited on the host for round trips and came up to 53 ticks after the drop; now 11 to 14 ticks with any seed of 32.
        /// </summary>
        [Test]
        public void FlaresAreDrawnOnClientsWhereTheHostHasThem([Values(2, 7, 21, 23, 28)] int seed) => FlaresAreDrawnOnClients(seed);

        private static void FlaresAreDrawnOnClients(int seed)
        {
            const float lag = 0.06f, jitter = lag * 0.3f;
            // Stated tolerance on top of the link and the interpolation delay: three lost snapshots in a row (5% loss each).
            const float tolerance = 3f * SimConfig.SnapshotInterval * SimConfig.Dt;
            int lateTicks = (int)MathF.Ceiling((lag + jitter + SimConfig.InterpolationDelay + tolerance) / SimConfig.Dt);

            using var s = new Session(2, lag: lag, loss: 0.05f);
            s.Run(1f);
            s.Launch(seed: seed, teamSize: 3);
            // The host's jet and its bots press the flare button on a script (the friends' jets fly from their inputs).
            int scripted = 0;
            var teams = new HashSet<int>();
            foreach (var a in s.World.Aircraft)
            {
                if (a.Pilot == null || a.Pilot is RemotePilot) continue;
                a.Pilot = new ScriptedFlares(a.Pilot);
                scripted++;
                teams.Add(a.Team);
            }
            Assert.That(scripted, Is.GreaterThanOrEqualTo(3));
            Assert.That(teams.Count, Is.EqualTo(2));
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
            TestContext.WriteLine($"seed {seed}: state {s.World.State} at {overAt * SimConfig.Dt:0} s, host flares {host.Released.Count} ({scripted} jets scripted), positions checked {checkedPositions} (+{aheadChecked} of our own drawn ahead of the host), worst miss {worstMiss:0.0000} m, worst late {worstLate * 1000:0} ms (bound {lateTicks * SimConfig.Dt * 1000:0} ms)");
            Assert.That(host.Released.Count, Is.GreaterThanOrEqualTo(2 * ScriptedFlares.Pairs * scripted), "every scripted pair was released");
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

            // After the last drop nothing is left burning on the clients. The match may still be on: its bots drop no more.
            foreach (var a in s.World.Aircraft) if (a.Pilot is not RemotePilot) a.Pilot = null;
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
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(seed: 5, teamSize: 4);
            s.Run(3f);
            int without = 0, n = 0;
            for (int k = 0; k < 60; k++) { s.Frame(); if (s.World.Ticks % SimConfig.SnapshotInterval == 0) { without += s.Server.LastPacketBytes; n++; } }
            float meanWithout = (float)without / n;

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

        /// <summary>
        /// A free-for-all online: friends see it in the lobby, everyone is seated in it whatever team they had picked, bots fill
        /// it, and each client's mirror has the host's jets, missiles and result.
        /// </summary>
        // ------------------------------------------------------------------ attack and defend

        /// <summary>Flies a client's jet at the airfield from what that client sees, through the game's own player pilot.</summary>
        private static void Strike(OnlineClient c, Striker pilot)
        {
            if (!c.Running || c.Jet == null || !c.Jet.Alive || c.World.State != MatchState.Running) return;
            var input = new ControlInput();
            pilot.Think(c.World, c.Jet, SimConfig.Dt, ref input);
            c.Pilot.HoldCourse = false;
            c.Pilot.Stick = input;
            c.Pilot.GunHeld = input.FireGun;
            c.Pilot.DesignatedId = input.Designated - 1;
            c.Pilot.FireMissilePressed |= input.FireMissile;
        }

        /// <summary>
        /// Friends attack the airfield over a bad link, one of them from a second address after a crash, to its destruction by bombs
        /// and guns. Every end agrees all along who defends, where the field is and how it does, and on how it ended.
        /// </summary>
        [Test]
        public void AnAirfieldMatchOverABadLinkEndsTheSameOnEveryEnd()
        {
            Tuning.Import("Airfield.Health = 130"); // the host's value: their two bombs alone don't do it
            try
            {
                using var s = new Session(3, lag: 0.08f, loss: 0.05f, duplicate: 0.05f, reorder: 0.05f);
                foreach (var c in s.Clients) c.BotSeat = false;
                s.Run(1f);
                int seed = 1;
                while (World.DefenderOf(seed) != 0) seed++; // team 1 attacks
                s.Launch(seed, teamSize: 2, record: true, airfield: true);
                Assert.That(s.World.DefendingTeam, Is.Zero);
                s.World.Get(s.Server.Match.SlotOf(0)).Pilot = new PlayerPilot { HoldCourse = true }; // the host defends, and only flies on
                s.Run(1f);
                Assert.That(s.Clients.All(c => c.Airfield && c.Match.Airfield), Is.True, "in the lobby and in the start");

                var pilots = new Dictionary<int, Striker>();
                int attacker = s.Clients.FindIndex(c => c.Jet.Team == 1), shots = 0, clientRounds = 0;
                float worst = 0f;
                bool back = false;
                var truth = new Dictionary<int, float>(); // by tick, from here on
                for (int k = 0; k < 400 * 60 && s.World.State == MatchState.Running; k++)
                {
                    if (k == 40 * 60) s.Wires[attacker].Closed = true;
                    if (k == 47 * 60) s.Restart(attacker, Session.TokenOf(attacker)).BotSeat = false;
                    for (int i = 0; i < s.Clients.Count; i++)
                        if (s.Clients[i].Jet?.Team == 1) { if (!pilots.ContainsKey(i)) pilots[i] = new Striker(); Strike(s.Clients[i], pilots[i]); }
                    s.Frame();
                    truth[s.World.Ticks] = s.World.Airfield.Health;
                    back |= k > 47 * 60 && s.Clients[attacker].Running;
                    foreach (var c in s.Clients)
                    {
                        if (!c.Running || c.Net.SnapshotTick < 0 || c.World.State != MatchState.Running) continue;
                        var g = c.World.Airfield;
                        Assert.That((g.Team, g.Position, g.MaxHealth), Is.EqualTo((0, s.World.Airfield.Position, s.World.Airfield.MaxHealth)));
                        if (truth.TryGetValue(c.Net.SnapshotTick, out float then)) worst = Math.Max(worst, Math.Abs(g.Health - then));
                        shots = Math.Max(shots, c.World.Missiles.Count(m => m.IsBomb && m.TargetId == World.FirstGroundId));
                        foreach (var b in c.World.Bullets) { clientRounds++; Assert.That(b.Position.Y, Is.GreaterThanOrEqualTo(0f)); }
                    }
                }
                Assert.That((s.World.State, s.World.Winner, s.World.Airfield.Alive), Is.EqualTo((MatchState.Over, 1, false)), $"after {s.World.Time:0} s, {s.World.Airfield.Health} left");
                var end = s.HostEvents[^1];
                double over = s.Now;
                var told = new double[s.Clients.Count];
                for (int k = 0; k < 180; k++)
                {
                    s.Frame();
                    for (int i = 0; i < told.Length; i++) if (told[i] == 0 && s.ClientEvents[i].Any(e => e.Type == SimEventType.MatchOver)) told[i] = s.Now - over;
                }
                var events = s.HostEvents.Where(e => World.IsGround(e.TargetId)).ToList();
                TestContext.WriteLine($"REPORT airfield over a bad link: {s.World.Time:0} s, {events.Count(e => e.Type == SimEventType.BombBurst)} bombs and {events.Count(e => e.Type == SimEventType.GunHit)} rounds hit it; " +
                    $"clients' health off by at most {worst:0.000}, saw {shots} bombs falling at once, told of the end after {string.Join(", ", told.Select(t => $"{t:0.00}"))} s; at most {s.MaxDown} B a packet");
                Assert.That(back, Is.True, "the friend who crashed is back in it");
                Assert.That(events.Count(e => e.Type == SimEventType.GunHit), Is.GreaterThan(10), "guns too");
                Assert.That(events.Count(e => e.Type == SimEventType.BombBurst), Is.GreaterThan(0), "bombs");
                Assert.That(shots, Is.GreaterThan(0));
                Assert.That(clientRounds, Is.GreaterThan(100));
                Assert.That(worst, Is.LessThan(0.01f));
                for (int i = 0; i < s.Clients.Count; i++)
                {
                    var w = s.Clients[i].World;
                    Assert.That((w.State, w.Winner, w.Airfield.Health, w.Airfield.Alive), Is.EqualTo((MatchState.Over, 1, 0f, false)), $"client {i}");
                    Assert.That(s.ClientEvents[i].Single(e => e.Type == SimEventType.GroundKill).Text, Is.EqualTo(events.Single(e => e.Type == SimEventType.GroundKill).Text));
                    Assert.That(told[i], Is.InRange(0.001, 1.0));
                    Assert.That(s.Clients[i].Net.Tape?.FinalKill(out _) ?? false, Is.False);
                }
                Assert.That(s.Server.Faults + s.Clients.Sum(c => c.Faults) + s.Server.Oversized, Is.Zero);

                // And the host's recording of it, lag compensation and seat changes included, plays back true.
                var p = Replay.FromBytes(s.Recording().ToBytes()).Play(null);
                Assert.That((p.Held, p.World.Winner, p.World.Airfield.Alive), Is.EqualTo((true, 1, false)));
                Assert.That(StateHash.Of(p.World), Is.EqualTo(StateHash.Of(s.World)));
            }
            finally { Tuning.Reset("Airfield"); }
        }

        /// <summary>
        /// The second round follows the first with nobody back in the lobby: the same seats, the other side. A friend who dropped out
        /// has a bot in theirs until they are back; one who came in meanwhile waits for the next match.
        /// </summary>
        [Test]
        public void TheSecondRoundFollowsWithEveryoneInTheirSeats()
        {
            using var s = new Session(3, lag: 0.05f, loss: 0.03f);
            s.Run(1f);
            s.Launch(4, teamSize: 2, airfield: true);
            s.Run(3f);
            int id = s.Clients[0].Match.MatchId;
            var seats = s.Clients.Select(c => c.Jet.Id).ToList();
            int defended = s.World.DefendingTeam;
            s.Server.Notices.Clear();
            s.Wires[2].Closed = true; // gone before the round ends
            s.Run((float)NetConfig.Timeout + 1f);
            Assert.That(s.World.State, Is.EqualTo(MatchState.Running));
            var late = s.Add(0xabcdef);
            s.World.TimeLimit = s.World.Time;
            s.Run(2f);
            Assert.That(s.World.RoundToCome && s.Clients[0].World.RoundToCome, Is.True, "both ends know another is coming");
            Assert.That(late.State, Is.EqualTo(OnlineClient.Status.Lobby));

            s.LaunchRound();
            s.Run(3f);
            Assert.That((s.World.Round, s.World.DefendingTeam), Is.EqualTo((1, 1 - defended)));
            for (int i = 0; i < 2; i++)
            {
                var c = s.Clients[i];
                Assert.That((c.Running, c.Jet.Id, c.World.Round, c.World.DefendingTeam, c.World.FirstRound), Is.EqualTo((true, seats[i], 1, 1 - defended, s.World.FirstRound)), $"client {i}");
                Assert.That(c.Match.MatchId, Is.Not.EqualTo(id));
                Assert.That(s.World.Get(seats[i]).Pilot, Is.TypeOf<RemotePilot>());
            }
            var empty = s.World.Get(seats[2]);
            Assert.That((empty.Pilot is BotBrain, empty.IsPlayer), Is.EqualTo((true, false)), "a bot keeps the seat warm");
            Assert.That(late.State, Is.EqualTo(OnlineClient.Status.Lobby), "no seat in this match");

            var back = s.Restart(2, Session.TokenOf(2));
            s.Run(3f);
            Assert.That((back.Running, back.Jet?.Id, back.World?.Round), Is.EqualTo((true, (int?)seats[2], (int?)1)));
            Assert.That(empty.Pilot, Is.TypeOf<RemotePilot>());
            Assert.That(s.Server.Faults + s.Clients.Sum(c => c.Faults) + s.Server.Oversized, Is.Zero);
        }

        /// <summary>
        /// Both teams take the base, the second sooner. A client keeps saying so however long its results are up, and the seat of
        /// a friend without a key who left in the first round is a bot's in the second.
        /// </summary>
        [Test]
        public void AClientsResultOfTwoRoundsStaysTheHosts()
        {
            using var s = new Session(1, lag: 0.05f, loss: 0.03f);
            s.Add(0, "Keyless");
            s.Run(1f);
            s.Launch(4, teamSize: 2, airfield: true);
            s.Run(3f);
            int seat = s.Clients[1].Jet.Id;
            s.Wires[1].Closed = true;
            s.Run((float)NetConfig.Timeout + 1f);
            s.World.Airfield.Health = 0f;
            s.Run(1f);
            Assert.That(s.World.RoundToCome, Is.True);

            s.LaunchRound();
            var empty = s.World.Get(seat);
            Assert.That((empty.Pilot is BotBrain, empty.IsPlayer), Is.EqualTo((true, false)), "nobody is there to fly it");
            s.Run(4f);
            s.World.Airfield.Health = 0f;
            s.Run(1f);
            var c = s.Clients[0].World;
            Assert.That((s.World.State, s.World.FinalWinner), Is.EqualTo((MatchState.Over, s.World.Winner)), "sooner than the first");
            var told = (c.State, c.FinalWinner, c.Ticks);
            Assert.That(told, Is.EqualTo((s.World.State, s.World.FinalWinner, s.World.Ticks)));
            s.Run(15f);
            Assert.That((c.State, c.FinalWinner, c.Ticks), Is.EqualTo(told), "long after");
        }

        /// <summary>
        /// Four attackers hold their guns on the field for three seconds over a slow link. A client still hears of what comes after
        /// within a moment (every hit an event of its own, it was 6 s), and its rounds stop where the host's hit.
        /// </summary>
        [Test]
        public void AFieldFullOfGunHitsDoesNotHoldUpTheNews()
        {
            Tuning.Import("Gun.Seconds to overheat = 15\nGun.Spread (x0.001 rad, 0 = none) = 28"); // the most there is, and a cone that keeps most rounds on the field
            try
            {
                using var s = new Session(1, lag: 0.15f, loss: 0.05f);
                s.Run(1f);
                int seed = 1;
                while (World.DefenderOf(seed) != 0) seed++;
                s.Launch(seed, teamSize: 4, airfield: true);
                s.World.Airfield.Health = s.World.Airfield.MaxHealth = 1e6f;
                s.Run(1f);
                foreach (var a in s.World.Aircraft)
                {
                    a.Pilot = null;
                    a.Frozen = true;
                    if (a.Team == 0) continue;
                    var at = new Vector3((a.Id - 5.5f) * 200f, 400f, 1200f);
                    a.Body.Reset(at, s.World.Airfield.AimPoint - at, 250f);
                    a.Rotation = SimMath.LookRotation(s.World.Airfield.AimPoint - at, SimMath.Up);
                    a.Pilot = new FixedPilot { Input = new ControlInput { FireGun = true, Designated = World.FirstGroundId + 1 } };
                }
                var spent = new Dictionary<(int, int), int>();
                var drawn = new List<(int Owner, int Serial, float Tick)>();
                for (int k = 0; k < 3 * 60; k++)
                {
                    s.Frame();
                    foreach (var (owner, serial, tick) in s.World.SpentRounds) spent[(owner, serial)] = tick;
                    foreach (var b in s.Clients[0].World.Bullets) if (b.OwnerId != s.Clients[0].Jet.Id) drawn.Add((b.OwnerId, b.Serial, b.Tick - 1 + b.Age * SimConfig.TickRate));
                }
                int past = drawn.Count(d => spent.TryGetValue((d.Owner, d.Serial), out int end) && d.Tick > end + 0.5f);
                Assert.That(drawn.Count, Is.GreaterThan(1000));
                Assert.That(past, Is.LessThan(drawn.Count * 0.01f), "drawn past where they hit (only one whose hit was lost twice)");
                int hits = s.HostEvents.Count(e => e.Type == SimEventType.GunHit);
                var news = new SimEvent { Type = SimEventType.FlaresEmpty, Time = s.World.Time, ActorId = 4, TargetId = -1, Text = "news" };
                s.World.Events.Add(news);
                double from = s.Now;
                Assert.That(RunUntil(s, 10f, () => s.ClientEvents[0].Any(e => e.Text == "news")), Is.True, "the news came");
                int got = s.ClientEvents[0].Count(e => e.Type == SimEventType.GunHit);
                TestContext.WriteLine($"REPORT {hits} gun hits on the field in 3 s: the next event reached the client after {s.Now - from:0.00} s; it heard {got} hits; {past} of {drawn.Count} rounds drawn were past their hit");
                Assert.That(hits, Is.GreaterThan(200));
                Assert.That(s.Now - from, Is.LessThan(1.0));
                Assert.That(got, Is.GreaterThanOrEqualTo(4 * 3 * 5), "each shooter still sees it is hitting");
            }
            finally { Tuning.Reset("Gun"); }
        }

        [Test]
        public void AFreeForAllSeatsEveryoneAgainstEveryone()
        {
            using var s = new Session(4, lag: 0.05f, loss: 0.03f);
            s.Server.FreeForAll = 3;
            s.Server.Level = 2;
            s.Run(1.5f);
            Assert.That(s.Clients.Select(c => c.Level), Is.All.EqualTo(2), "the bots the host picked");
            Assert.That(s.Clients.Select(c => c.FreeForAll), Is.All.EqualTo(3));
            Assert.That(s.Server.CreateMatch(1).FreeForAll, Is.EqualTo(5), "raised to seat all five");
            s.Launch(seed: 5, freeForAll: 7);
            Assert.That((s.World.Get(6).Pilot as BotBrain)?.Level, Is.SameAs(BotLevels.Hard));
            Assert.That(s.World.Aircraft.Count, Is.EqualTo(7));
            Assert.That(s.World.Aircraft.Count(a => a.IsPlayer), Is.EqualTo(5));
            var shooter = s.World.Get(6);
            s.World.NextSweep = 0f;
            s.Run(SimConfig.SweepTurn + 1f);
            s.World.Missiles.Add(new Missile
            {
                Id = 20000, Def = WeaponDefs.Missile, ShooterId = 6, Team = 6, TargetId = 5, TrackId = -1, Track = TrackKind.None,
                Position = new Vector3(0, 9000, 0), PrevPosition = new Vector3(0, 9000, 0), Velocity = new Vector3(0, 0, 400), Mass = WeaponDefs.Missile.LaunchMass,
            });
            s.Run(1f);
            foreach (var c in s.Clients)
            {
                Assert.That(c.World.FreeForAll, Is.True);
                Assert.That(c.World.Aircraft.Select(a => a.Team), Is.EqualTo(Enumerable.Range(0, 7)));
                Assert.That(c.World.Aircraft.Select(a => a.Name), Is.EqualTo(s.World.Aircraft.Select(a => a.Name)));
                Assert.That(c.World.Missiles.Find(m => m.Id == 20000)?.Team, Is.EqualTo(6));
                Assert.That(c.World.Sweep.Select((b, t) => (b.Count, t)).Where(x => x.Count > 0).Select(x => x.t), Is.EqualTo(new[] { c.Jet.Team }), "only its own radar picture is sent");
            }
            foreach (var a in s.World.Aircraft) if (a != shooter) a.Alive = false;
            s.Run(1f);
            Assert.That(s.World.Winner, Is.EqualTo(6));
            foreach (var c in s.Clients) Assert.That((c.World.State, c.World.Winner), Is.EqualTo((MatchState.Over, 6)));
            Assert.That(s.Server.Faults + s.Clients.Sum(c => c.Faults), Is.Zero);
        }

        /// <summary>Shot down in a free-for-all, a friend is back in a fresh jet and flies it: twice, over a bad link.</summary>
        [Test]
        public void AFriendShotDownInAFreeForAllFliesAgain()
        {
            using var s = new Session(2, lag: 0.05f, loss: 0.05f);
            s.Run(1.5f);
            s.Launch(seed: 5, freeForAll: 4);
            s.Run(5f);
            var c = s.Clients[0];
            var other = s.Clients[1];
            var host = s.World.Get(c.Jet.Id);
            for (int life = 1; life <= 2; life++)
            {
                host.Missiles = 0;
                host.Health = 0.01f;
                var from = host.Position - host.Forward * 20f;
                s.World.Bullets.Add(new Bullet { OwnerId = 3, Team = 3, Position = from, PrevPosition = from, Fired = from, Velocity = host.Forward * 1500f });
                s.Run(1f);
                Assert.That((host.Alive, c.Jet.Alive), Is.EqualTo((false, false)));
                Assert.That(c.World.ComesBack(c.Jet), Is.True, "its HUD can say when it is back");
                Assert.That(c.Jet.RespawnAt, Is.EqualTo(host.RespawnAt).Within(0.05f));
                var fell = c.Jet.Position;
                s.Run(SimConfig.RespawnDelay + 0.5f);
                Assert.That((host.Alive, c.Jet.Alive), Is.EqualTo((true, true)));
                Assert.That(c.Jet.Missiles, Is.EqualTo(c.Jet.Def.Missiles));
                Assert.That(c.Jet.DeathCause, Is.Null);
                var seen = other.World.Get(host.Id);
                Assert.That(seen.Alive, Is.True);
                Assert.That(Vector3.Distance(seen.Position, seen.PrevPosition), Is.LessThan(20f), "drawn at its new place, not swept across the map");
                s.Run(3f);
                Assert.That(Vector3.Distance(host.Position, c.Jet.Position), Is.LessThan(c.Jet.Speed * 0.35f + 10f), "it flies its own jet again");
                Assert.That(s.World.Get(3).Kills, Is.GreaterThanOrEqualTo(life));
                Assert.That(other.World.Get(3).Kills, Is.EqualTo(s.World.Get(3).Kills));
            }
            Assert.That(s.Server.Faults + s.Clients.Sum(x => x.Faults), Is.Zero);
        }

        /// <summary>Flies as its pilot would, with the gun and the flare button held.</summary>
        private sealed class HoldEverything : IPilot
        {
            private readonly IPilot _inner;
            public HoldEverything(IPilot inner) { _inner = inner; }
            public void Think(World w, Aircraft me, float dt, ref ControlInput input) { _inner?.Think(w, me, dt, ref input); input.FireGun = true; input.Flares = true; }
        }

        /// <summary>
        /// The worst case for the snapshot budget: 4v4, eight people (the host and seven friends), every jet holding its gun
        /// (no overheating, nobody dies of it) and its flare button, 32 missiles in the air, and a backlog of long events
        /// (more than <see cref="NetConfig.MaxEventsPerSnapshot"/> waiting all the time), over a link with lag and loss. No
        /// datagram goes over the budget (the Meter asserts it), prediction stays as close as in the lag-and-loss test, the
        /// other jets are drawn where the host had them, and the rounds where the host has them.
        /// </summary>
        private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = ab.LengthSquared() > 0f ? Math.Clamp(Vector3.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        [TestCase(32, true, TestName = "EverySnapshotFitsOneDatagramAt4v4InTheWorstCase")]
        [TestCase(32, true, 8, TestName = "EverySnapshotFitsOneDatagramInAFreeForAllInTheWorstCase")]
        [TestCase(32, true, 0, true, TestName = "EverySnapshotFitsOneDatagramAt4v4OverAnAirfieldInTheWorstCase")]
        [TestCase(8, false, TestName = "EverySnapshotFitsOneDatagramAt4v4WithEveryGunFiring")]
        [TestCase(0, false, TestName = "EverySnapshotFitsOneDatagramAt4v4WithOnlyGunsAndFlares")]
        public void EverySnapshotFitsOneDatagramAt4v4(int missiles, bool backlog, int freeForAll = 0, bool airfield = false)
        {
            var gun = WeaponDefs.Gun;
            var def = AircraftDefs.Base;
            float overheat = gun.SecondsToOverheat, health = def.Health;
            try
            {
                gun.SecondsToOverheat = 1e6f;
                def.Health = 1e5f;
                using var s = new Session(NetConfig.MaxPlayers - 1, lag: 0.06f, loss: 0.05f);
                s.Run(1f);
                Assert.That(s.Server.Players.Count, Is.EqualTo(NetConfig.MaxPlayers));
                s.Launch(seed: 5, teamSize: 4, freeForAll: freeForAll, airfield: airfield);
                Assert.That(s.World.Ground.Count, Is.EqualTo(airfield ? 1 : 0));
                foreach (var a in s.World.Aircraft) a.Pilot = new HoldEverything(a.Pilot);
                var history = new PoseHistory(s.World);

                var hostRounds = new Dictionary<(int, int), List<Vector3>>();
                var interp = new List<float>();
                var drawnRounds = new List<(int, int, Vector3)>();
                var everDrawn = new List<HashSet<(int, int)>>();
                for (int i = 0; i < s.Clients.Count; i++) everDrawn.Add(new HashSet<(int, int)>());
                var firedAt = new Dictionary<(int, int), int>();
                float worstRoundMiss = 0f;
                int roundsChecked = 0, maxHostRounds = 0, maxClientRounds = 0, maxMissiles = 0;
                string text = new string('x', 100); // clipped to NetConfig.MaxEventText on the wire
                int frames = (int)(25f * SimConfig.TickRate);
                for (int k = 0; k < frames && s.World.State == MatchState.Running; k++)
                {
                    // Missiles in the air: 32, twice what eight jets carry, flying on without a seeker so the match goes on.
                    for (int id = 20000; s.World.Missiles.Count < missiles; id++)
                        if (!s.World.Missiles.Exists(m => m.Id == id))
                        {
                            var at = new Vector3(id % 8 * 2000f - 8000f, 6000f, id % 5 * 1500f);
                            s.World.Missiles.Add(new Missile
                            {
                                Id = id, Def = WeaponDefs.Missile, ShooterId = id % 8, Team = s.World.FreeForAll ? id % 8 : id % 2, TargetId = (id + 1) % 8, TrackId = -1,
                                Track = TrackKind.None, Position = at, PrevPosition = at, Velocity = new Vector3(0, 0, 400), Mass = WeaponDefs.Missile.LaunchMass,
                            });
                        }
                    // A backlog of long events: a burst at the start, then one a tick.
                    int burst = !backlog ? 0 : k == 60 ? 80 : 1;
                    for (int i = 0; i < burst; i++) s.World.Events.Add(new SimEvent { Type = SimEventType.FlaresEmpty, Time = s.World.Time, ActorId = i % 8, TargetId = -1, Text = text });

                    s.Frame();
                    history.Record();
                    maxMissiles = Math.Max(maxMissiles, s.World.Missiles.Count);
                    maxHostRounds = Math.Max(maxHostRounds, s.World.Bullets.Count);
                    foreach (var b in s.World.Bullets)
                    {
                        if (!hostRounds.TryGetValue((b.OwnerId, b.Serial), out var path)) { hostRounds[(b.OwnerId, b.Serial)] = path = new List<Vector3> { b.PrevPosition }; firedAt[(b.OwnerId, b.Serial)] = k; }
                        path.Add(b.Position);
                    }
                    if (k < 120) continue;
                    for (int i = 0; i < s.Clients.Count; i++)
                    {
                        var c = s.Clients[i];
                        if (c.World == null || !c.Running) continue;
                        // Which rounds each client ever drew (every frame, so a round that hits early is still seen).
                        foreach (var b in c.World.Bullets) everDrawn[i].Add((b.OwnerId, b.Serial));
                        if (k % 15 != 0) continue;
                        maxClientRounds = Math.Max(maxClientRounds, c.World.Bullets.Count);
                        // Checked at the end: our own rounds are drawn ahead of the host, on the tick our predicted jet stands for.
                        // (A round's last tick of life may differ by one: its firing time travels rounded to a 255th of a tick.)
                        foreach (var b in c.World.Bullets) if (b.Age < gun.Lifetime - 2f * SimConfig.Dt) drawnRounds.Add((b.OwnerId, b.Serial, b.Position));
                        // The other jets, against where the host had them at the moment shown.
                        if (c.Net.RenderTime < 0f) continue;
                        foreach (var a in c.World.Aircraft)
                        {
                            var truth = s.World.Get(a.Id);
                            if (a == c.Jet || !truth.Alive) continue;
                            if (history.PositionAt(truth, c.Net.RenderTime / SimConfig.Dt, out var then)) interp.Add(Vector3.Distance(a.Position, then));
                        }
                    }
                }

                // Of the rounds fired from 3 s in to 1 s before the end, the share each client drew.
                float worstShare = 1f;
                for (int i = 0; i < s.Clients.Count; i++)
                {
                    int fired = 0, drew = 0;
                    foreach (var kv in firedAt)
                    {
                        if (kv.Value < 180 || kv.Value > frames - 60) continue;
                        fired++;
                        if (everDrawn[i].Contains(kv.Key)) drew++;
                    }
                    worstShare = MathF.Min(worstShare, (float)drew / Math.Max(1, fired));
                }

                var misses = new List<float>();
                // A round on a client is on the path the host's round with that owner and serial took.
                foreach (var (owner, serial, pos) in drawnRounds)
                {
                    if (!hostRounds.TryGetValue((owner, serial), out var path)) { worstRoundMiss = float.MaxValue; continue; }
                    float best = float.MaxValue;
                    for (int j = 0; j + 1 < path.Count; j++) best = MathF.Min(best, SegmentDistance(pos, path[j], path[j + 1]));
                    misses.Add(best);
                    worstRoundMiss = MathF.Max(worstRoundMiss, best);
                    roundsChecked++;
                }
                interp.Sort();
                float interpMean = interp.Count > 0 ? interp.Average() : 0f, interpP95 = interp.Count > 0 ? interp[(int)(interp.Count * 0.95f)] : 0f;
                var corr = new List<float>();
                foreach (var c in s.Clients) corr.AddRange(c.Net.Corrections);
                corr.Sort();
                float median = corr[corr.Count / 2], p95 = corr[(int)(corr.Count * 0.95f)];
                TestContext.WriteLine($"{(freeForAll > 0 ? "free-for-all" : airfield ? "4v4 over an airfield" : "4v4")}, every gun firing, {missiles} missiles{(backlog ? ", an event backlog" : "")}, {s.World.Time:0} s: host sent at most {s.MaxDown} B (mean {s.Server.MeanPacketBytes:0} B), clients at most {s.MaxUp} B; " +
                    $"{s.Server.LeftOut} missiles or rounds left out ({(float)s.Server.LeftOut / (frames / SimConfig.SnapshotInterval * s.Clients.Count):0.0} a snapshot); up to {maxMissiles} missiles, {maxHostRounds} rounds on the host, {maxClientRounds} drawn on a client");
                misses.Sort();
                float missP99 = misses.Count > 0 ? misses[(int)(misses.Count * 0.99f)] : 0f;
                TestContext.WriteLine($"rounds drawn by the worst client {worstShare:P0}; rounds checked {roundsChecked}, miss 99% {missP99:0.000} m, worst {worstRoundMiss:0.000} m; interpolation error mean {interpMean:0.000} m, 95% {interpP95:0.000} m; corrections median {median:0.00} m, 95% {p95:0.00} m");

                Assert.That(s.World.State, Is.EqualTo(MatchState.Running), "the worst case held for the whole test");
                Assert.That(s.Server.Oversized, Is.Zero);
                foreach (var c in s.Clients) Assert.That(c.Oversized, Is.Zero);
                Assert.That(s.MaxDown, Is.LessThanOrEqualTo(NetConfig.MaxDatagram));
                Assert.That(s.MaxUp, Is.LessThanOrEqualTo(NetConfig.MaxDatagram));
                Assert.That(maxHostRounds, Is.GreaterThan(300), "every gun firing");
                // In the worst case the farthest rounds are left out (Snapshot.Write); with only the guns firing nearly all arrive.
                Assert.That(maxClientRounds, Is.GreaterThan(400), "and the clients draw them");
                Assert.That(worstShare, Is.GreaterThan(0.9f), "nearly every round (a round left out of both snapshots it could ride in, or lost in both, is never drawn)");
                Assert.That(roundsChecked, Is.GreaterThan(1000));
                // Made from the shooter's pose between two snapshots (as it is drawn): off by the interpolation's attitude error
                // times the range (0.1 m for 99% of them since the attitude is drawn with its turn rates, 0.8 before); carried
                // past them after a run of losses, a couple of metres.
                Assert.That(missP99, Is.LessThan(0.5f), "a client's round is where the host's was");
                Assert.That(worstRoundMiss, Is.LessThan(5f));
                Assert.That(median, Is.LessThan(1f));
                Assert.That(p95, Is.LessThan(15f));
                Assert.That(interpMean, Is.LessThan(0.05f), "the other jets are drawn where the host had them");
            }
            finally
            {
                gun.SecondsToOverheat = overheat;
                def.Health = health;
            }
        }

        [Test]
        public void TheLobbyFitsOneDatagramWithEveryDevMenuValueChanged()
        {
            var saved = new List<(Tunable, float)>();
            foreach (var t in Tuning.All) if (!t.Local) saved.Add((t, t.Get()));
            try
            {
                foreach (var (t, _) in saved) t.Set(t.Default == t.Max ? t.Min : t.Max); // every shared value changed
                using var s = new Session(NetConfig.MaxPlayers - 1);
                foreach (var c in s.Clients) c.Name = "Sixteen-letters!";
                s.Run(1f);
                s.Launch(seed: 7, teamSize: 4); // the start goes in the lobby packet, with the host's values
                s.Run(1f);
                TestContext.WriteLine($"{saved.Count} shared values changed: host sent at most {s.MaxDown} B");
                foreach (var c in s.Clients) Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch));
                Assert.That(s.Server.Oversized, Is.Zero);
                var export = Tuning.ExportShared();
                Assert.That(Tuning.SharedText(Tuning.SharedPairs(export)), Is.EqualTo(export), "the values arrive as the host had them");
                Assert.That(s.Clients[0].Match.Tuning, Is.EqualTo(export));
            }
            finally { foreach (var (t, v) in saved) t.Apply(v); }
        }

        [Test]
        public void BotWingmenFlyOnTheirLeaderUntilTheLeaderIsDown()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(teamSize: 3);
            s.Run(1f);
            foreach (int team in new[] { 0, 1 })
            {
                var lead = s.World.Aircraft.Find(a => a.Team == team && a.IsPlayer);
                var bots = s.World.Aircraft.FindAll(a => a.Team == team && !a.IsPlayer);
                Assert.That(bots.Count, Is.EqualTo(2));
                Assert.That(bots.TrueForAll(b => b.LeaderId == lead.Id), Is.True, "each side's bots follow the person on it");
                lead.Alive = false;
                s.Run(0.2f);
                Assert.That(bots.TrueForAll(b => b.LeaderId == -1), Is.True, "nobody left to follow: they hunt");
            }
        }

        [Test]
        public void TheHostRecordsWhereAFriendLooksUntilABotTakesTheSeat()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(record: true);
            var looking = new PilotView { Person = true, Padlock = true, TsdZoom = 1, DesignatedId = 2, Yaw = 9000, Pitch = -1500 };
            s.Run(0.1f);
            s.Clients[0].Jet.PilotView = looking; // as the friend's game writes it every frame
            s.Run(2f);
            int id = s.Clients[0].Jet.Id;
            looking.DesignatedId = s.Clients[0].Jet.Input.Designated - 1; // the pilot's own pick is what is sent
            Assert.That(s.World.Get(id).PilotView, Is.EqualTo(looking));
            s.Wires[0].Closed = true;
            s.Run((float)NetConfig.Timeout + 1f);
            Assert.That(s.World.Get(id).Pilot, Is.InstanceOf<BotBrain>());
            var views = Replay.FromBytes(s.Recording().ToBytes()).Views[id];
            Assert.That(views, Does.Contain(looking));
            Assert.That(views[^1], Is.EqualTo(PilotView.None), "a bot has no HUD");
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

        // ------------------------------------------------------------------ packets nobody should trust (#77)

        /// <summary>A broken copy of <paramref name="src"/>, or random bytes: what a fuzzer, a bad router or an attacker sends.</summary>
        private static byte[] Mutate(Random rng, byte[] src)
        {
            int kind = src == null || src.Length == 0 ? 0 : rng.Next(5);
            byte[] b;
            switch (kind)
            {
                case 0: // random bytes, half of them starting with a real packet type
                    b = new byte[rng.Next(0, 1300)];
                    rng.NextBytes(b);
                    if (b.Length > 0 && rng.Next(2) == 0) b[0] = (byte)new[] { 1, 2, 3, 4, 5, 10, 11, 12, 13, 14, 15 }[rng.Next(11)];
                    return b;
                case 1: // a few bytes flipped
                    b = (byte[])src.Clone();
                    for (int k = rng.Next(1, 5); k > 0; k--) b[rng.Next(b.Length)] ^= (byte)rng.Next(1, 256);
                    return b;
                case 2: // cut short
                    return src.AsSpan(0, rng.Next(src.Length)).ToArray();
                case 3: // a length or count inflated
                    b = (byte[])src.Clone();
                    for (int k = rng.Next(1, 3); k > 0; k--) b[rng.Next(1, Math.Max(2, b.Length))  % b.Length] = 0xFF;
                    return b;
                default: // junk on the end
                    b = new byte[Math.Min(1300, src.Length + rng.Next(1, 600))];
                    rng.NextBytes(b);
                    src.CopyTo(b, 0);
                    return b;
            }
        }

        private static byte[] Pick(Random rng, params List<byte[]>[] pools)
        {
            var pool = pools[rng.Next(pools.Length)];
            return pool.Count > 0 ? pool[rng.Next(pool.Count)] : null;
        }

        private static List<(Tunable, float)> SaveShared()
        {
            var saved = new List<(Tunable, float)>();
            foreach (var t in Tuning.All) if (!t.Local) saved.Add((t, t.Get()));
            return saved;
        }

        /// <summary>
        /// A seeded fuzz: before and during a match the host gets thousands of broken packets from addresses that never joined
        /// and from a friend who did, and that friend's game gets thousands as if from the host. Nothing throws, the host's match
        /// carries on, the other friend's prediction stays as close as on a clean link, and nobody who didn't join is kept.
        /// </summary>
        [Test]
        public void TheHostAndAClientSurviveAFuzz()
        {
            var saved = SaveShared(); // a broken start could hand the fuzzed client other dev-menu values
            try
            {
                using var s = new Session(2);
                var rng = new Random(77);
                var honest = s.Clients[0];
                var fuzzed = s.Clients[1];
                var attackerWire = s.Wires[1];
                var hostMeter = (Meter)s.ServerTransport;
                int sentToHost = 0, sentToClient = 0, maxRemote = 0;
                void Fuzz(bool match)
                {
                    var down = hostMeter.Samples;
                    var up = s.ClientTransports[0].Samples;
                    for (int k = 0; k < 12; k++)
                    {
                        var b = Mutate(rng, Pick(rng, up, down));
                        s.Net.Host.Inject(1000 + rng.Next(5000), b, b.Length); // an address that never joined
                        sentToHost++;
                    }
                    for (int k = 0; k < 6; k++)
                    {
                        var b = Mutate(rng, Pick(rng, up, down));
                        if (b.Length > 0 && b[0] == (byte)PacketType.Bye) b[0] = 0; // leaving is the friend's right; keep them in
                        attackerWire.Send(0, b, b.Length); // from the friend's own address
                        sentToHost++;
                    }
                    if (!match || !fuzzed.Running) return;
                    for (int k = 0; k < 6; k++)
                    {
                        var b = Mutate(rng, Pick(rng, down));
                        // The host may turn a client away or close; a fake one needs a forged address (docs/network.md).
                        if (b.Length > 0 && (b[0] == (byte)PacketType.Reject || b[0] == (byte)PacketType.Closed)) b[0] = 0;
                        if (b.Length > 5 && b[0] == (byte)PacketType.Lobby && b[5] == 0) b[5] = 1; // nor may a forged lobby say the match is over
                        attackerWire.Inject(0, b, b.Length);
                        sentToClient++;
                    }
                }
                void Frame(bool match)
                {
                    Fuzz(match);
                    s.Frame();
                    maxRemote = Math.Max(maxRemote, s.Server.RemoteCount);
                    Assert.That(s.Net.Host.PeerCount, Is.LessThanOrEqualTo(s.Server.RemoteCount), "an address that didn't join is forgotten");
                    Assert.That(s.Server.Players.Count, Is.LessThanOrEqualTo(NetConfig.MaxPlayers));
                }

                for (int k = 0; k < 90; k++) Frame(false);
                Assert.That(honest.State, Is.EqualTo(OnlineClient.Status.Lobby));
                s.Launch(seed: 11, teamSize: 4);
                int start = s.World.Ticks;
                for (int k = 0; k < 20 * SimConfig.TickRate; k++) Frame(true);

                TestContext.WriteLine($"{sentToHost} broken packets to the host ({s.Server.Dropped} dropped), {sentToClient} to a client ({fuzzed.Dropped} dropped); " +
                    $"players at most {maxRemote + 1}; honest client: max correction {honest.MaxCorrection:0.000} m, {honest.Snapshots} snapshots");
                Assert.That(sentToHost, Is.GreaterThan(5000));
                Assert.That(sentToClient, Is.GreaterThan(5000));
                Assert.That(s.Server.Faults, Is.Zero, "no packet made the host throw");
                Assert.That(fuzzed.Faults, Is.Zero, "no packet made the client throw");
                Assert.That(honest.Faults, Is.Zero);
                Assert.That(s.Server.Dropped, Is.GreaterThan(sentToHost / 2));
                Assert.That(fuzzed.Dropped, Is.GreaterThan(sentToClient / 4));
                Assert.That(s.World.Ticks - start, Is.GreaterThan(19 * SimConfig.TickRate), "the match carried on");
                Assert.That(honest.State, Is.EqualTo(OnlineClient.Status.InMatch));
                Assert.That(s.World.Get(honest.Jet.Id).Pilot, Is.InstanceOf<RemotePilot>(), "the honest friend still flies their jet");
                Assert.That(honest.Snapshots, Is.GreaterThan(350));
                Assert.That(honest.MaxCorrection, Is.LessThan(0.5f), "as close as on a clean link (PredictionAgreesWithTheHostOnAPerfectNetwork)");
                Assert.That(s.Server.Oversized, Is.Zero);

                // Once the garbage stops, the fuzzed client is still in the match and showing the host's newest snapshots.
                s.Run(2f);
                TestContext.WriteLine($"fuzzed client: {fuzzed.State}, snapshot tick {fuzzed.Net?.SnapshotTick}, host tick {s.World.Ticks}");
                Assert.That(fuzzed.State, Is.EqualTo(OnlineClient.Status.InMatch));
                Assert.That(fuzzed.Match.MatchId, Is.EqualTo(s.Server.Match.MatchId));
                Assert.That(s.World.Ticks - fuzzed.Net.SnapshotTick, Is.InRange(0, 2 * SimConfig.SnapshotInterval));
            }
            finally { foreach (var (t, v) in saved) t.Apply(v); }
        }

        /// <summary>
        /// An input whose view lag is NaN or infinite is dropped whole by the host: it is not taken, so it cannot reach the
        /// rewind (a NaN would get through a clamp), and nothing throws. The same input with a finite view lag is taken.
        /// </summary>
        [Test]
        public void AnInputWithANonFiniteViewLagIsDropped()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(seed: 3, teamSize: 1);
            s.Run(1f);
            var c = s.Clients[0];
            int matchId = s.Server.Match.MatchId;
            s.Frozen[0] = 1000; // the friend's own game stays quiet; only these packets come from its address
            s.Frame(); // its last input, already sent, arrives
            var peers = new List<OnlineHost.PeerStatus>();
            int Taken() { s.Server.PeerStatuses(peers); return peers.Single().InputsTaken; }

            int taken = Taken(), tick = s.World.Ticks + 20;
            foreach (float lag in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var bad = InputPacket(matchId, new[] { new InputMessage { Tick = tick++, AircraftId = c.Jet.Id, ViewLag = lag } });
                s.Wires[0].Send(0, bad, bad.Length);
                s.Frame();
                Assert.That(Taken(), Is.EqualTo(taken), $"a view lag of {lag} is not taken");
            }
            var good = InputPacket(matchId, new[] { new InputMessage { Tick = tick, AircraftId = c.Jet.Id, ViewLag = -5f } });
            s.Wires[0].Send(0, good, good.Length);
            s.Frame();
            Assert.That(Taken(), Is.EqualTo(taken + 1), "the same input with a finite (negative) view lag is");
            Assert.That(s.Server.Faults, Is.Zero, "nothing thrown");
            Assert.That(float.IsFinite(s.World.Get(c.Jet.Id).ViewDelay), Is.True);
        }

        /// <summary>The slow-down button is a throttle below idle: the host must take it whole, and nothing past it.</summary>
        [TestCase(-2f)]
        [TestCase(-50f)]
        public void AFriendsSpeedBrakeReachesTheHost(float sent)
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(seed: 3, teamSize: 1);
            s.Run(1f);
            var c = s.Clients[0];
            int matchId = s.Server.Match.MatchId;
            s.Frozen[0] = 1000; // only these packets come from its address
            s.Frame();
            for (int i = 0; i < 30; i++)
            {
                var p = InputPacket(matchId, new[] { new InputMessage { Tick = s.World.Ticks + 5, AircraftId = c.Jet.Id, Input = new ControlInput { Throttle = sent } } });
                s.Wires[0].Send(0, p, p.Length);
                s.Frame();
            }
            var jet = s.World.Get(c.Jet.Id);
            Assert.That(jet.Input.Throttle, Is.EqualTo(PilotInput.SlowDown));
            Assert.That(jet.Body.BrakeDeceleration, Is.GreaterThan(5f));
        }

        /// <summary>An Input packet as a client writes it (OnlineClient.SendInput), with whatever it claims.</summary>
        private static byte[] InputPacket(int matchId, IEnumerable<InputMessage> inputs)
        {
            var w = new ByteWriter();
            w.U8((int)PacketType.Input);
            w.U8(matchId);
            w.U32(0);
            var list = inputs.ToList();
            w.U8(list.Count);
            foreach (var m in list) { var b = m.ToBytes(); w.U8(b.Length); w.Raw(b); }
            return w.Buffer.AsSpan(0, w.Length).ToArray();
        }

        private static byte[] HelloPacket(string name, int team, ulong token = 0, BuildId? build = null)
        {
            var w = new ByteWriter();
            w.U8((int)PacketType.Hello);
            w.U16(NetConfig.ProtocolVersion);
            (build ?? BuildInfo.Current).Write(w);
            w.Str(name);
            w.I8(team);
            w.U8(0); // the rate jet
            w.U64(token);
            return w.Buffer.AsSpan(0, w.Length).ToArray();
        }

        /// <summary>
        /// A friend on an older build is refused with where to get the new one (issue #127): the host writes the text, so even
        /// old clients see the link, whole (the reject's string is clipped at 255 bytes). A friend on a newer build gets no link.
        /// </summary>
        [Test]
        public void RefusalOfAnOlderBuildSaysWhereToGetTheNewOne()
        {
            using var s = new Session(0);
            string RejectFor(int version)
            {
                var wire = s.Net.NewClient();
                var w = new ByteWriter();
                w.U8((int)PacketType.Hello);
                w.U16(version);
                w.Str("Old");
                w.I8(0);
                w.U8(0);
                w.U8(0);
                w.U64(0);
                wire.Send(0, w.Buffer, w.Length);
                s.Frame();
                Assert.That(wire.Receive(out _, out var data, out int length), Is.True, "the host answered");
                var r = new ByteReader(data, length);
                Assert.That((PacketType)r.U8(), Is.EqualTo(PacketType.Reject));
                string why = r.Str();
                Assert.That(r.Ok, Is.True);
                return why;
            }
            string older = RejectFor(NetConfig.ProtocolVersion - 1);
            Assert.That(older, Does.StartWith("The host has a newer version of the game"));
            Assert.That(older, Does.EndWith(UpdateCheck.ReleasesUrl), "the link arrives unclipped");
            string newer = RejectFor(NetConfig.ProtocolVersion + 1);
            Assert.That(newer, Is.EqualTo("The host has an older version of the game"));
            Assert.That(newer, Does.Not.Contain("github"));
        }

        // ------------------------------------------------------------------ same build only (issue #128)

        private static readonly BuildId Mid = new BuildId("0.2.0", "aaaaaaaaaaaa", 2_000_000_000);
        private static readonly BuildId Later = new BuildId("0.3.0", "bbbbbbbbbbbb", 2_000_100_000);
        private static readonly BuildId DevA = new BuildId("dev", "dddddddddddd", 0);
        private static readonly BuildId DevB = new BuildId("dev", "eeeeeeeeeeee", 0);

        /// <summary>A session whose host is on <paramref name="host"/> and one friend on <paramref name="friend"/>, run for a second.</summary>
        private static Session Builds(BuildId host, BuildId friend)
        {
            var s = new Session(1);
            s.Server.Build = host;
            s.Clients[0].Build = friend;
            s.Run(1f);
            return s;
        }

        private static List<string> Refusals(Session s) => s.Server.Notices.FindAll(n => n.StartsWith("Refused"));

        [Test]
        public void TheSameBuildJoins()
        {
            using var s = Builds(Mid, Mid);
            Assert.That(s.Clients[0].State, Is.EqualTo(OnlineClient.Status.Lobby));
            Assert.That(s.Clients[0].RefusedBy, Is.Null);
            Assert.That(s.Server.Players.Count, Is.EqualTo(2));
            Assert.That(Refusals(s), Is.Empty);
        }

        /// <summary>The friend is behind: refused, told so in full (past the 120 characters other reasons get) and offered the update.</summary>
        [Test]
        public void AnOlderFriendIsRefusedAndToldToUpdate()
        {
            using var s = Builds(Later, Mid);
            var c = s.Clients[0];
            Assert.That(c.State, Is.EqualTo(OnlineClient.Status.Closed));
            Assert.That(c.RefusedBy, Is.EqualTo(Later));
            Assert.That(c.CloseReason, Is.EqualTo(SameBuild.FriendReason(Later, Mid)));
            Assert.That(c.CloseReason, Does.Contain(Later.Label).And.Contain(Mid.Label).And.Contain("newer build").And.Contain(SameBuild.HowToUpdate));
            Assert.That(c.CloseReason.Length, Is.GreaterThan(120), "written by the client, not cut");
            Assert.That(c.ShouldUpdate, Is.True);
            Assert.That(s.Server.Players.Count, Is.EqualTo(1), "nobody joined");
            var notes = Refusals(s);
            Assert.That(notes.Count, Is.EqualTo(1));
            Assert.That(notes[0], Does.Contain("Friend0").And.Contain(Mid.Label).And.Contain("need to update"));
            Assert.That(s.Server.NewerBuildSeen, Is.Null, "the host is not the one behind");
        }

        /// <summary>The host is behind: the friend is told the host needs to update, and the host gets the update prompt.</summary>
        [Test]
        public void AnOlderHostRefusesAndIsToldToUpdate()
        {
            using var s = Builds(Mid, Later);
            var c = s.Clients[0];
            Assert.That(c.State, Is.EqualTo(OnlineClient.Status.Closed));
            Assert.That(c.CloseReason, Does.Contain("The host is on an older build").And.Contain(Mid.Label).And.Contain(Later.Label).And.Contain("the host needs to update"));
            Assert.That(c.ShouldUpdate, Is.False);
            Assert.That(s.Server.NewerBuildSeen, Is.EqualTo(Later.Label));
            Assert.That(Refusals(s).Single(), Does.Contain("newer build").And.Contain("Update your game"));
        }

        /// <summary>Two dev builds with no commit times: nobody can tell who is behind, so both are told, and the friend gets the button.</summary>
        [Test]
        public void TwoDevBuildsThatCantBeOrderedAreRefusedAndBothTold()
        {
            using var s = Builds(DevA, DevB);
            var c = s.Clients[0];
            Assert.That(c.State, Is.EqualTo(OnlineClient.Status.Closed));
            Assert.That(c.CloseReason, Does.Contain("dev build dddddddddddd").And.Contain("dev build eeeeeeeeeeee").And.Contain("whoever is behind updates"));
            Assert.That(c.ShouldUpdate, Is.True);
            Assert.That(s.Server.NewerBuildSeen, Is.Null);
            Assert.That(Refusals(s).Single(), Does.Contain("Whoever is behind updates"));
        }

        /// <summary>Uncommitted changes are another build, either way round (the owner's call: different builds can't play together).</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ADirtyBuildIsAnotherBuild(bool hostDirty)
        {
            var dirty = new BuildId("dev", "dddddddddddd-dirty", 0);
            using var s = hostDirty ? Builds(dirty, DevA) : Builds(DevA, dirty);
            Assert.That(s.Clients[0].State, Is.EqualTo(OnlineClient.Status.Closed));
            Assert.That(s.Clients[0].CloseReason, Does.Contain("dddddddddddd-dirty"));
            Assert.That(s.Server.Players.Count, Is.EqualTo(1));
        }

        /// <summary>A refused friend's hellos keep coming (4 a second, and some already in flight): the host notes them once.</summary>
        [TestCase(0UL)]
        [TestCase(0xB0BUL)]
        public void RepeatedHellosOfARefusedFriendGiveOneNotice(ulong token)
        {
            using var s = new Session(0);
            s.Server.Build = Mid;
            var wire = s.Net.NewClient();
            var hello = HelloPacket("Bo<b>b</b>", 0, token, Later);
            for (int i = 0; i < 6; i++) { wire.Send(0, hello, hello.Length); s.Run(0.25f); }
            int rejects = 0;
            while (wire.Receive(out _, out var data, out int length))
            {
                var r = new ByteReader(data, length);
                Assert.That((PacketType)r.U8(), Is.EqualTo(PacketType.Reject));
                string why = r.Str();
                Assert.That(why.Length, Is.LessThan(120), "an older client shows it whole");
                Assert.That(BuildId.Read(ref r), Is.EqualTo(Mid));
                Assert.That(r.Ok, Is.True);
                rejects++;
            }
            Assert.That(rejects, Is.EqualTo(6), "every hello is answered");
            var notes = Refusals(s);
            Assert.That(notes.Count, Is.EqualTo(1));
            Assert.That(notes[0], Does.StartWith("Refused Bobb/b:"), "the name is cleaned as a join's is: no markup brackets");
            Assert.That(s.Server.Players.Count, Is.EqualTo(1));
        }

        /// <summary>The short reason in the Reject fits an older client's 120 characters with real labels, dirty marks and all.</summary>
        [Test]
        public void TheShortReasonFitsAnOlderClient()
        {
            var a = new BuildId("10.20.30", "0123456789ab-dirty", 1);
            var b = new BuildId("dev", "ba9876543210-dirty", 2);
            Assert.That(SameBuild.ShortReason(a, b).Length, Is.LessThan(120));
            Assert.That(SameBuild.ShortReason(a, b), Does.Contain(a.Label).And.Contain(b.Label));
        }

        /// <summary>
        /// A later protocol's hello starts with its build (the frozen prefix): its refusal names both builds. An older one
        /// (protocol 6, the name where the build now is) gets the old refusal and is never read as a build.
        /// </summary>
        [Test]
        public void OtherProtocolsAreRefusedAndOnlyALaterOnesBuildIsRead()
        {
            using var s = new Session(0);
            s.Server.Build = Mid;
            (string Why, BuildId? Host) Send(byte[] packet)
            {
                var wire = s.Net.NewClient();
                wire.Send(0, packet, packet.Length);
                s.Frame();
                Assert.That(wire.Receive(out _, out var data, out int length), Is.True, "the host answered");
                var r = new ByteReader(data, length);
                Assert.That((PacketType)r.U8(), Is.EqualTo(PacketType.Reject));
                string why = r.Str();
                var host = BuildId.Read(ref r);
                return (why, r.Ok ? host : null);
            }
            var w = new ByteWriter();
            w.U8((int)PacketType.Hello);
            w.U16(NetConfig.ProtocolVersion + 1);
            Later.Write(w);
            w.U8(99); // whatever a later layout has next: not read
            var later = Send(w.Buffer.AsSpan(0, w.Length).ToArray());
            Assert.That(later.Why, Is.EqualTo(SameBuild.ShortReason(Mid, Later)));
            Assert.That(later.Host, Is.EqualTo(Mid));
            Assert.That(s.Server.NewerBuildSeen, Is.EqualTo(Later.Label));

            w.Reset();
            w.U8((int)PacketType.Hello);
            w.U16(NetConfig.ProtocolVersion - 1);
            w.Str("0.9.0"); // a protocol-6 name that would read as a version...
            w.Str("abcdefabcdef"); // ...and this as a commit, if it were read as a build
            var old = Send(w.Buffer.AsSpan(0, w.Length).ToArray());
            Assert.That(old.Why, Does.StartWith("The host has a newer version of the game"));
            Assert.That(old.Why.Length, Is.LessThan(120));
            Assert.That(Refusals(s).Count, Is.EqualTo(1), "only the later build was noted");
            Assert.That(s.Server.Players.Count, Is.EqualTo(1));
        }

        /// <summary>An over-long or impossible build in a hello is a broken packet: dropped, no answer, no notice.</summary>
        [TestCase("0.2.0", "aaaaaaaaaaaaaaaaaaaaaaaaa")]
        [TestCase("dev", "zzzzzzzzzzzz")]
        [TestCase("dev<", "aaaaaaaaaaaa")]
        public void AGarbageBuildInAHelloIsDropped(string version, string commit)
        {
            using var s = new Session(0);
            var wire = s.Net.NewClient();
            var w = new ByteWriter();
            w.U8((int)PacketType.Hello);
            w.U16(NetConfig.ProtocolVersion);
            w.Str(version);
            w.Str(commit);
            w.U32(0);
            w.Str("Eve");
            w.I8(0);
            w.U8(0); // the rate jet
            w.U64(0);
            wire.Send(0, w.Buffer, w.Length);
            int dropped = s.Server.Dropped;
            s.Frame();
            Assert.That(s.Server.Dropped, Is.EqualTo(dropped + 1));
            Assert.That(wire.Receive(out _, out _, out _), Is.False, "no answer");
            Assert.That(s.Server.Notices, Is.Empty);
            Assert.That(s.Server.Faults, Is.Zero);
        }

        /// <summary>A Reject with a garbage build after its reason is a broken packet to the client: dropped, still connecting.</summary>
        [Test]
        public void AGarbageBuildInARejectIsDropped()
        {
            var net = new LoopbackNetwork();
            var client = new OnlineClient(net.NewClient(), "Me", null) { Build = Mid };
            client.Poll(0);
            Assert.That(net.Host.Receive(out int peer, out _, out _), Is.True, "the hello");
            var w = new ByteWriter();
            w.U8((int)PacketType.Reject);
            w.Str("Go away");
            w.Str("0.3.0");
            w.Str("<color=red>x</color>");
            w.U32(0);
            net.Host.Send(peer, w.Buffer, w.Length);
            client.Poll(0.01);
            Assert.That(client.State, Is.EqualTo(OnlineClient.Status.Connecting));
            Assert.That(client.Dropped, Is.EqualTo(1));
            // A Reject with only a reason (an older host's) is still taken as it was.
            w.Reset();
            w.U8((int)PacketType.Reject);
            w.Str("The game is full");
            net.Host.Send(peer, w.Buffer, w.Length);
            client.Poll(0.02);
            Assert.That(client.State, Is.EqualTo(OnlineClient.Status.Closed));
            Assert.That(client.CloseReason, Is.EqualTo("The game is full"));
            Assert.That(client.RefusedBy, Is.Null);
            client.Dispose();
        }

        /// <summary>Which build is behind: two releases by version, otherwise by commit time when both are known.</summary>
        [Test]
        public void WhichBuildIsNewer()
        {
            Assert.That(BuildId.Newer(Later, Mid), Is.EqualTo(1));
            Assert.That(BuildId.Newer(Mid, Later), Is.EqualTo(-1));
            Assert.That(BuildId.Newer(new BuildId("0.10.0", "aaaa", 1), new BuildId("0.9.0", "bbbb", 5)), Is.EqualTo(1), "a release's version beats its time");
            Assert.That(BuildId.Newer(new BuildId("dev", "aaaa", 5), new BuildId("0.9.0", "bbbb", 1)), Is.EqualTo(1), "a dev build against a release: by time");
            Assert.That(BuildId.Newer(DevA, DevB), Is.Zero, "no times: can't tell");
            Assert.That(BuildId.Newer(new BuildId("dev", "aaaa", 5), new BuildId("dev", "aaaa-dirty", 5)), Is.Zero);
            Assert.That(Mid == new BuildId("0.2.0", "aaaaaaaaaaaa", 1), Is.True, "the time is not part of the build");
        }

        /// <summary>This build knows when its commit was made (stamped by Directory.Build.targets from git), so it can tell who is behind.</summary>
        [Test]
        public void ThisBuildKnowsItsCommitTime()
        {
            if (BuildInfo.Commit == "unknown") Assert.Ignore("built without git");
            Assert.That(BuildInfo.CommitTime, Is.GreaterThan(1_700_000_000L));
            var w = new ByteWriter();
            BuildInfo.Current.Write(w);
            var r = new ByteReader(w.Buffer, w.Length);
            Assert.That(BuildId.Read(ref r), Is.EqualTo(BuildInfo.Current), "this build reads back as itself");
            Assert.That(r.Ok, Is.True);
        }

        [Test]
        public void TheTitleTellsAReleaseFromADevBuild()
        {
            Assert.That(new BuildId("0.4.0", "3f2c9a1b7e04", 1_798_000_000).Title, Is.EqualTo("Version 0.4.0"));
            Assert.That(new BuildId("0.4.0", "3f2c9a1b7e04-dirty", 1_798_000_000).Title, Is.EqualTo("Version 0.4.0 with local changes"));
            Assert.That(new BuildId("dev", "3f2c9a1b7e04", 1_798_000_000).Title, Is.EqualTo("Dev build, 23 Dec 2026 (3f2c9a1b7e04)"));
            Assert.That(new BuildId("dev", "unknown", 0).Title, Is.EqualTo("Dev build (unknown)"));
        }

        /// <summary>Stick nobody flies: if a jet on the host ever has it, a forged input reached it.</summary>
        private const float MarkPitch = 0.123456f, MarkRoll = -0.654321f;

        /// <summary>
        /// A packet claiming to be another player's input or leave, sent from a different address (one that joined,
        /// one that never did), changes nothing of that player's: the host decides whose a packet is by where it came from.
        /// </summary>
        [Test]
        public void PacketsClaimingToBeAnotherPlayerChangeNothing()
        {
            using var s = new Session(2);
            s.Run(1f);
            var victim = s.Clients[0];
            var attacker = s.Clients[1];
            Assert.That(victim.Me.Team, Is.Not.EqualTo(attacker.Me.Team), "on opposite teams");
            string victimName = victim.Me.Name;
            int victimTeam = victim.Me.Team;
            const int stranger = 4242;

            // In the lobby: a hello with the victim's name and the other team, from the attacker and from a stranger.
            var hello = HelloPacket(victimName, 1 - victimTeam);
            s.Wires[1].Send(0, hello, hello.Length);
            s.Net.Host.Inject(stranger, hello, hello.Length);
            s.Run(0.5f);
            var hostVictim = s.Server.Players.Find(p => p.Id == victim.MyId);
            Assert.That(hostVictim.Name, Is.EqualTo(victimName));
            Assert.That(hostVictim.Team, Is.EqualTo(victimTeam));
            Assert.That(s.Server.Players.FindAll(p => p.Name == victimName).Count, Is.EqualTo(1), "nobody else takes the name");
            s.Run((float)NetConfig.Timeout + 1f); // the stranger who joined with it goes quiet and is dropped
            Assert.That(s.Server.Players.Count, Is.EqualTo(3));

            s.Launch(seed: 11, teamSize: 3);
            s.Run(2f);
            var victimJet = s.World.Get(victim.Jet.Id);
            var attackerJet = s.World.Get(attacker.Jet.Id);
            int matchId = s.Server.Match.MatchId;
            bool victimMarked = false, attackerMarked = false, anyMarked = false;
            for (int k = 0; k < 4 * SimConfig.TickRate; k++)
            {
                // Inputs for the victim's jet, a little ahead of the host (so they're the first for their ticks):
                // from the attacker's address, and from the stranger's.
                int tick = s.World.Ticks + 20;
                var inputs = new[] { new InputMessage { Tick = tick, AircraftId = victimJet.Id, Input = new ControlInput { Pitch = MarkPitch, Roll = MarkRoll, Throttle = 1f }, MissileShots = 1000 } };
                var forged = InputPacket(matchId, inputs);
                var fromStranger = InputPacket(matchId, new[] { inputs[0] with { Tick = tick + 1 } });
                s.Wires[1].Send(0, forged, forged.Length);
                s.Net.Host.Inject(stranger, fromStranger, fromStranger.Length);
                var bye = new[] { (byte)PacketType.Bye };
                s.Net.Host.Inject(stranger + 1, bye, 1); // a leave from an address that isn't the victim's
                s.Frame();
                foreach (var a in s.World.Aircraft)
                {
                    bool marked = a.Input.Pitch == MarkPitch && a.Input.Roll == MarkRoll;
                    anyMarked |= marked && a != attackerJet;
                    if (a == victimJet) victimMarked |= marked;
                    if (a == attackerJet) attackerMarked |= marked;
                }
            }
            Assert.That(victimMarked, Is.False, "the victim's jet never flew a forged input");
            Assert.That(anyMarked, Is.False, "nor did anyone else's but the attacker's own");
            Assert.That(attackerMarked, Is.True, "the attacker's packets were taken, as the attacker's own stick");
            Assert.That(victimJet.Pilot, Is.InstanceOf<RemotePilot>());
            Assert.That(s.Server.Players.Exists(p => p.Id == victim.MyId), Is.True, "a leave from another address doesn't remove the victim");
            Assert.That(victim.State, Is.EqualTo(OnlineClient.Status.InMatch));
            Assert.That(s.Server.Faults, Is.Zero);

            // The attacker leaving is the attacker's own business: only the attacker goes.
            var leave = new[] { (byte)PacketType.Bye };
            s.Wires[1].Send(0, leave, 1);
            s.Run(0.2f);
            Assert.That(s.Server.Players.Exists(p => p.Id == attacker.MyId), Is.False);
            Assert.That(s.Server.Players.Exists(p => p.Id == victim.MyId), Is.True);
            Assert.That(victimJet.Pilot, Is.InstanceOf<RemotePilot>());
        }

        /// <summary>
        /// Strangers cost little: with the lobby full, a join gets one short refusal; a LAN search one short answer; anything
        /// else from an address that never joined, nothing. None of it is remembered, in the lobby or during a match.
        /// </summary>
        [Test]
        public void StrangersGetAShortAnswerAndAreNotRemembered()
        {
            using var s = new Session(NetConfig.MaxPlayers - 1);
            s.Run(1.5f);
            Assert.That(s.Server.Players.Count, Is.EqualTo(NetConfig.MaxPlayers));
            var hostMeter = (Meter)s.ServerTransport;
            var rng = new Random(5);
            var discover = new byte[] { (byte)PacketType.Discover, NetConfig.ProtocolVersion & 0xFF, NetConfig.ProtocolVersion >> 8 };
            var hello = HelloPacket("Stranger", 0);
            var input = InputPacket(1, new[] { new InputMessage { Tick = 1 } });
            int asked = 0;
            void Strangers(int frames)
            {
                for (int f = 0; f < frames; f++)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        int peer = 10000 + rng.Next(100000);
                        var p = new[] { discover, hello, input, new[] { (byte)PacketType.Bye } }[k % 4];
                        s.Net.Host.Inject(peer, p, p.Length);
                        if (k % 4 < 2) asked++;
                    }
                    s.Frame();
                    Assert.That(s.Net.Host.PeerCount, Is.LessThanOrEqualTo(NetConfig.MaxPlayers - 1));
                }
            }
            Strangers(120);
            s.Launch(seed: 3, teamSize: 4);
            Strangers(240);

            int replies = 0, biggest = 0;
            foreach (var kv in hostMeter.ToPeer)
                if (kv.Key >= 10000) { replies += kv.Value.Count; biggest = Math.Max(biggest, kv.Value.Max); }
            TestContext.WriteLine($"{asked} joins and searches from strangers: {replies} replies, the largest {biggest} B");
            Assert.That(s.Server.Players.Count, Is.EqualTo(NetConfig.MaxPlayers));
            Assert.That(s.Server.RemoteCount, Is.EqualTo(NetConfig.MaxPlayers - 1));
            Assert.That(replies, Is.LessThanOrEqualTo(asked), "one answer to a join or a search, nothing to the rest");
            Assert.That(biggest, Is.LessThanOrEqualTo(64), "and a short one");
            foreach (var c in s.Clients) Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch));
            Assert.That(s.Server.Faults, Is.Zero);
        }

        /// <summary>
        /// One in five datagrams arrives twice and nearly a third are held back up to 150 ms more (on top of 40 ms of lag, its
        /// jitter and 5% loss), both ways: every event still arrives once, every input is taken once, and prediction stays within a stated tolerance.
        /// </summary>
        [Test]
        public void DuplicatedAndReorderedPacketsChangeNothing()
        {
            using var s = new Session(2, lag: 0.04f, loss: 0.05f, duplicate: 0.2f, reorder: 0.3f);
            s.Run(1f);
            s.Launch(seed: 3, teamSize: 3);
            var c = s.Clients[0];
            for (int k = 0; k < 200 * SimConfig.TickRate; k++) s.Frame();
            var peers = new List<OnlineHost.PeerStatus>();
            s.Server.PeerStatuses(peers);
            s.Run(3f);
            TestContext.WriteLine($"match {s.World.State} at {s.World.Time:0} s, my jet {c.Jet?.Id} team {c.Jet?.Team}, alive {c.Jet?.Alive}");
            var corr = new List<float>(c.Net.Corrections);
            corr.Sort();
            float median = corr[corr.Count / 2], p95 = corr[(int)(corr.Count * 0.95f)];
            TestContext.WriteLine($"inputs taken {string.Join(", ", peers.Select(p => p.InputsTaken))} in {s.World.Ticks} ticks; corrections median {median:0.00} m, 95% {p95:0.00} m, max {c.MaxCorrection:0.0} m; {c.Net.StaleSnapshots} stale snapshots");
            AssertEveryEventOnce(s);
            foreach (var p in peers) Assert.That(p.InputsTaken, Is.InRange(1000, s.World.Ticks + NetConfig.MaxInputLead), "each input taken once, though it came several times");
            Assert.That(c.Net.StaleSnapshots, Is.GreaterThan(100), "the network did repeat and reorder");
            // Stated tolerance: as with lag and loss alone (PredictionStaysCloseWithLagAndLoss).
            Assert.That(median, Is.LessThan(1f));
            Assert.That(p95, Is.LessThan(15f));
            foreach (var cl in s.Clients) Assert.That(cl.Faults, Is.Zero);
            Assert.That(s.Server.Faults, Is.Zero);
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

                // Garbage from addresses that never joined: the socket keeps no address for any of them.
                var rng = new Random(3);
                for (int k = 0; k < 20; k++)
                {
                    using var stranger = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
                    var junk = new byte[rng.Next(1, 200)];
                    rng.NextBytes(junk);
                    junk[0] = (byte)(k % 2 == 0 ? PacketType.Input : PacketType.Bye);
                    stranger.SendTo(junk, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port));
                }
                for (int i = 0; i < 20; i++)
                {
                    now += 0.02;
                    server.Poll(now);
                    client.Poll(now);
                    System.Threading.Thread.Sleep(5);
                }
                Assert.That(server.Dropped, Is.GreaterThanOrEqualTo(20));
                Assert.That(hostSocket.PeerCount, Is.EqualTo(1), "only the friend who joined");
                Assert.That(server.Players.Count, Is.EqualTo(2));
            }
            finally
            {
                client.Dispose();
                server.Dispose();
            }
        }

        // ------------------------------------------------------------------ a friend who drops out (docs/network.md)

        /// <summary>Runs until <paramref name="done"/> or <paramref name="seconds"/> pass; true if it came true.</summary>
        private static bool RunUntil(Session s, float seconds, Func<bool> done)
        {
            for (int i = 0; i < (int)(seconds * SimConfig.TickRate); i++)
            {
                if (done()) return true;
                s.Frame();
            }
            return done();
        }

        /// <summary>Runs until <paramref name="c"/> flies again and the host has its first input (a person flies the seat).</summary>
        private static bool Back(Session s, OnlineClient c, int jet) => RunUntil(s, 3f, () => c.Running && s.World.Get(jet).IsPlayer);

        private static void Seated(Session s, OnlineClient c, int jetId, string because)
        {
            Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch), because);
            Assert.That(c.Jet, Is.Not.Null, because);
            Assert.That(c.Jet.Id, Is.EqualTo(jetId), because + ": the same jet");
            var hostJet = s.World.Get(jetId);
            Assert.That(hostJet.IsPlayer, Is.True, because + ": a person flies it again");
            if (hostJet.Alive) Assert.That(hostJet.Pilot, Is.InstanceOf<RemotePilot>(), because + ": no longer a bot");
        }

        /// <summary>
        /// The game crashed: a fresh client with the same token, from a new address, after the bot took the seat, flies the same
        /// jet on, predicted as closely as on a clean link, and hears only what happened after it came back.
        /// </summary>
        [Test]
        public void ACrashedFriendRejoinsFromANewAddressAndFliesTheSameJet()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch();
            s.Run(3f);
            var old = s.Clients[0];
            int jet = old.Jet.Id, id = old.MyId;
            string name = old.Me.Name;
            s.Wires[0].Closed = true;
            s.Run((float)NetConfig.Timeout + 1f);
            Assert.That(s.World.Get(jet).Pilot, Is.InstanceOf<BotBrain>(), "the bot took the seat");
            Assert.That(s.Server.Players.Exists(p => p.Id == id), Is.False);

            float back = s.World.Time;
            var c = s.Restart(0, Session.TokenOf(0));
            Assert.That(Back(s, c, jet), Is.True, "the fresh client is flying");
            Seated(s, c, jet, "after the rejoin");
            Assert.That(c.MyId, Is.EqualTo(id), "the same lobby player");
            Assert.That(s.Server.Players.Find(p => p.Id == id).Name, Is.EqualTo(name));
            Assert.That(s.Server.Notices, Has.Some.Contains("is back"));
            s.Run(15f);
            Seated(s, c, jet, "15 s on");
            TestContext.WriteLine($"after the rejoin: max correction {c.MaxCorrection:0.000} m, {c.Snapshots} snapshots, {s.ClientEvents[0].Count} events");
            Assert.That(c.MaxCorrection, Is.LessThan(0.5f), "the clean-link tolerance");
            foreach (var e in s.ClientEvents[0]) Assert.That(e.Time, Is.GreaterThanOrEqualTo(back - 1e-3f), $"no event from before the rejoin ({e.Type})");
            Assert.That(s.Server.Faults + c.Faults, Is.Zero);
        }

        /// <summary>A friend drops out of a free-for-all, the bot in the seat is shot down, and they are back before the jet is: they fly the fresh one.</summary>
        [Test]
        public void AFriendWhoRejoinsWhileTheirJetIsDownFliesTheFreshOne()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(seed: 5, freeForAll: 4);
            s.Run(3f);
            int jet = s.Clients[0].Jet.Id;
            s.Wires[0].Closed = true;
            s.Run((float)NetConfig.Timeout + 1f);
            var host = s.World.Get(jet);
            Assert.That(host.Pilot, Is.InstanceOf<BotBrain>(), "the bot took the seat");
            host.Health = 0.01f;
            var from = host.Position - host.Forward * 20f;
            s.World.Bullets.Add(new Bullet { OwnerId = 3, Team = 3, Position = from, PrevPosition = from, Fired = from, Velocity = host.Forward * 1500f });
            s.Run(0.5f);
            Assert.That(host.Alive, Is.False);

            var c = s.Restart(0, Session.TokenOf(0));
            Assert.That(RunUntil(s, 3f, () => c.Running && c.Net.Snapshots > 0), Is.True, "back in the match");
            Assert.That((host.Alive, c.Jet.Alive), Is.EqualTo((false, false)), "before the jet is");
            Assert.That(c.World.ComesBack(c.Jet), Is.True, "and told that it will be");
            s.Run(SimConfig.RespawnDelay + 2f);
            Assert.That((host.Alive, c.Jet.Alive), Is.EqualTo((true, true)));
            Seated(s, c, jet, "in the fresh jet");
            Assert.That(Vector3.Distance(host.Position, c.Jet.Position), Is.LessThan(c.Jet.Speed * 0.2f + 5f));
            Assert.That(s.Server.Faults + c.Faults, Is.Zero);
        }

        /// <summary>
        /// The same client object rides out a cut: 10 s both ways (the host lets go and takes it back), 10 s of only the host's
        /// packets lost (the host never lets go), and one longer than the rejoin window (it gives up).
        /// </summary>
        [Test]
        public void TheSameClientReconnectsByItselfAfterACut()
        {
            foreach (bool deaf in new[] { false, true })
            {
                using var s = new Session(1);
                s.Run(0.5f);
                s.Launch();
                s.Run(3f);
                var c = s.Clients[0];
                int jet = c.Jet.Id;
                if (deaf) s.Wires[0].Deaf = true; else s.Wires[0].Closed = true;
                s.Run((float)NetConfig.Timeout + 1f);
                Assert.That(c.State, Is.EqualTo(OnlineClient.Status.Reconnecting), $"deaf {deaf}: it noticed");
                Assert.That(c.World, Is.Null);
                Assert.That(c.ReconnectSecondsLeft, Is.InRange(NetConfig.RejoinWindow - NetConfig.Timeout - 2.0, NetConfig.RejoinWindow - NetConfig.Timeout));
                Assert.That(s.World.Get(jet).Pilot, Is.InstanceOf<BotBrain>(), $"deaf {deaf}: a bot flies the seat meanwhile");
                if (deaf) Assert.That(s.Server.Players.Count, Is.EqualTo(2), "the host still hears it and never let go");
                s.Run(3f);
                s.Wires[0].Deaf = s.Wires[0].Closed = false;
                Assert.That(Back(s, c, jet), Is.True, $"deaf {deaf}: back in");
                Seated(s, c, jet, $"deaf {deaf}");
                s.Run(5f);
                Seated(s, c, jet, $"deaf {deaf}, 5 s on");
                Assert.That(c.MaxCorrection, Is.LessThan(0.5f));
                Assert.That(s.Server.Faults + c.Faults, Is.Zero);
            }

            using var t = new Session(1);
            t.Run(0.5f);
            t.Launch();
            t.Run(3f);
            t.Wires[0].Closed = true;
            t.Run((float)NetConfig.RejoinWindow + 1f);
            Assert.That(t.Clients[0].State, Is.EqualTo(OnlineClient.Status.Closed), "a cut past the window ends it");
            Assert.That(t.Clients[0].CloseReason, Does.Contain("Lost connection"));
        }

        /// <summary>
        /// Back from a new address before the host noticed the old one went quiet: no answer (the old peer still holds the seat)
        /// until it times out; then the seat, not a newcomer's place.
        /// </summary>
        [Test]
        public void ANewAddressWaitsForTheOldPeerToTimeOutThenGetsTheJet()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch();
            s.Run(3f);
            int jet = s.Clients[0].Jet.Id, id = s.Clients[0].MyId;
            s.Wires[0].Closed = true; // the old address goes quiet...
            s.Run(1f);
            var c = s.Restart(0, Session.TokenOf(0)); // ...and the same player says hello from a new one
            s.Run((float)NetConfig.Timeout - 2f);
            Assert.That(c.State, Is.EqualTo(OnlineClient.Status.Connecting), "no reply while the old peer holds the seat");
            Assert.That(s.Server.Players.Count, Is.EqualTo(2), "and nothing created");
            Assert.That(s.World.Get(jet).Pilot, Is.InstanceOf<RemotePilot>(), "the old peer's");
            Assert.That(RunUntil(s, 4f, () => c.Running && s.World.Get(jet).IsPlayer), Is.True, "after the timeout it gets in");
            Seated(s, c, jet, "the seat, not a newcomer's place");
            Assert.That(c.MyId, Is.EqualTo(id));
            Assert.That(s.Server.Faults, Is.Zero);
        }

        /// <summary>A gap shorter than the timeout changes nothing: no rejoin, the same pilot, still a person's jet.</summary>
        [Test]
        public void AShortGapNeedsNoRejoin()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch();
            s.Run(3f);
            var c = s.Clients[0];
            int jet = c.Jet.Id;
            var pilot = s.World.Get(jet).Pilot;
            s.Wires[0].Closed = true;
            for (int i = 0; i < 3 * SimConfig.TickRate; i++) { s.Frame(); Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch)); }
            s.Wires[0].Closed = false;
            for (int i = 0; i < 3 * SimConfig.TickRate; i++) { s.Frame(); Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch)); }
            Assert.That(s.World.Get(jet).Pilot, Is.SameAs(pilot));
            Assert.That(s.World.Get(jet).IsPlayer, Is.True);
            Assert.That(s.Server.Notices, Has.None.Contains("is back"));
        }

        public enum Slip { Hitch, Hitches, SlowerRoute }

        /// <summary>
        /// Inputs that all start arriving later than they did must still fly the jet: after the friend's game hitches (its clock
        /// loses the time), keeps hitching, or the route gets slower. The host once dropped every one of them as too late, for
        /// good, and the jet held its last stick (play-test of v0.2.0).
        /// </summary>
        [TestCase(Slip.Hitch)]
        [TestCase(Slip.Hitches)]
        [TestCase(Slip.SlowerRoute)]
        public void InputsThatStartComingLaterStillFlyTheJet(Slip slip)
        {
            using var s = new Session(1, lag: 0.04f, loss: 0.02f);
            s.Run(1f);
            s.Launch(seed: 3, teamSize: 1);
            s.World.Get(0).Pilot = null; // the host's jet only flies straight, so the match lasts
            s.Run(5f);
            var c = s.Clients[0];
            var jet = s.World.Get(c.Jet.Id);
            var pilot = (RemotePilot)jet.Pilot;
            int delay = pilot.Delay;

            if (slip == Slip.SlowerRoute) ((LaggyTransport)s.ClientTransports[0].Inner).LagSeconds += 0.1f;
            int longest = 0, run = 0, freshest = pilot.FreshestTick;
            for (int k = 0; k < 6 * SimConfig.TickRate; k++)
            {
                if (slip == Slip.Hitch && k == 0) s.Frozen[0] = 20;
                if (slip == Slip.Hitches && k % 30 == 0 && k < 240) s.Frozen[0] = 5;
                s.Frame();
                // The host keeps getting a newer stick to fly: it never holds an old one.
                run = pilot.FreshestTick > freshest ? 0 : run + 1;
                freshest = pilot.FreshestTick;
                longest = Math.Max(longest, run);
            }
            int stood = pilot.StoodIn, corrections = c.Net.Corrections.Count;
            s.Run(3f);
            Assert.That(jet.Alive && c.Jet.Alive && s.World.State == MatchState.Running, Is.True, "still flying");
            var after = c.Net.Corrections.Skip(corrections).OrderBy(x => x).ToList();
            TestContext.WriteLine($"delay {delay} -> {pilot.Delay} ticks, {pilot.StoodIn - stood} stood in over the last 3 s, longest without a fresh stick {longest} ticks; " +
                                  $"corrections after: median {after[after.Count / 2]:0.00} m, max {after[^1]:0.0} m");
            Assert.That(pilot.Delay, Is.GreaterThan(delay), "the inputs do come later");
            Assert.That(longest, Is.LessThan(25), "only as long as the friend's game stood still (20 ticks at most)");
            Assert.That(pilot.StoodIn - stood, Is.LessThan(10), "each input flies its own slot again");
            Assert.That(after[after.Count / 2], Is.LessThan(1f), "and prediction agrees with the host again");
        }

        /// <summary>
        /// After the friend's game hitches, its clock stays behind the host's, so the view lag its inputs carry goes negative.
        /// The host must still rewind each round by the true age of the picture the pilot aimed at, not that age plus the lost
        /// time (before #179 the host clamped the view lag at 0, and a friend who hitched once was rewound too far for the rest
        /// of the match). The true age is measured on the test's own clocks: the host tick that flies an input, less the
        /// client's render time when it made that input.
        /// </summary>
        [Test]
        public void ANegativeViewLagRewindsByTheTrueAge()
        {
            using var s = new Session(1, lag: 0.04f, loss: 0.02f);
            s.Run(1f);
            s.Launch(seed: 3, teamSize: 1);
            s.World.Get(0).Pilot = null; // the host's jet only flies straight, so the match lasts
            s.Run(1f);
            var c = s.Clients[0];
            var jet = s.World.Get(c.Jet.Id);
            var pilot = (RemotePilot)jet.Pilot;
            // The client's tick is private; a rename makes this throw here rather than pass quietly.
            var tickField = typeof(OnlineClient).GetField("_tick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(tickField, Is.Not.Null, "OnlineClient keeps its tick in _tick");
            var renderAt = new Dictionary<int, float>(); // client tick -> its render time, s, as the input made on it was sent

            var before = new List<float>();
            var after = new List<float>();
            var lastLags = new List<float>();
            int lastApplied = pilot.AppliedTick, lastStood = pilot.StoodIn;
            int beforeFrames = (int)(4 * SimConfig.TickRate), afterFrames = (int)(6 * SimConfig.TickRate), tail = (int)(2 * SimConfig.TickRate);
            float worst = 0f;
            for (int k = 0; k < beforeFrames + afterFrames; k++)
            {
                if (k == beforeFrames) s.Frozen[0] = 20;
                int flown = s.World.Ticks; // the host tick this frame flies
                s.Frame();
                // Net.Step updates RenderTime and then sends the input with it, so after the frame it is the newest input's.
                if (c.Net != null && c.Net.RenderTime >= 0f) renderAt[(int)tickField.GetValue(c)] = c.Net.RenderTime;
                // Only a slot flown on its own input: the applied tick moved on, and nothing stood in.
                bool own = pilot.AppliedTick > lastApplied && pilot.StoodIn == lastStood;
                lastApplied = pilot.AppliedTick;
                lastStood = pilot.StoodIn;
                if (!own || !renderAt.TryGetValue(pilot.AppliedTick, out float render)) continue;
                float trueAge = flown - render / SimConfig.Dt;   // ticks from the picture the pilot saw to the tick it flies on
                float error = jet.ViewDelay / SimConfig.Dt - trueAge;
                worst = Math.Max(worst, Math.Abs(error));
                (k < beforeFrames ? before : after).Add(error);
                if (k >= beforeFrames + afterFrames - tail) lastLags.Add(pilot.AppliedTick - render / SimConfig.Dt);
            }

            static float Median(List<float> v) { var o = v.OrderBy(x => x).ToList(); return o[o.Count / 2]; }
            TestContext.WriteLine($"own-input slots: {before.Count} before the hitch, {after.Count} after; view lag over the last 2 s " +
                                  $"{lastLags.Min():0.0}..{lastLags.Max():0.0} ticks; error median {Median(before):0.00} before, " +
                                  $"{Median(after):0.00} after, worst {worst:0.00} ticks");
            Assert.That(before.Count, Is.GreaterThan(2 * SimConfig.TickRate), "the client's own inputs fly the jet before the hitch");
            Assert.That(after.Count, Is.GreaterThan(4 * SimConfig.TickRate), "and after it");
            Assert.That(lastLags.Count, Is.GreaterThan(SimConfig.TickRate));
            Assert.That(lastLags.Max(), Is.LessThan(0f), "the client stayed behind: its view lag is negative over the last 2 s");
            Assert.That(Math.Abs(Median(before)), Is.LessThanOrEqualTo(1f), "the rewind is the true age before the hitch");
            Assert.That(Math.Abs(Median(after)), Is.LessThanOrEqualTo(1f), "and after it, with the view lag below 0");
            Assert.That(worst, Is.LessThanOrEqualTo(2f), "on every own-input slot");
        }

        /// <summary>Who gets a seat back, and who doesn't: newcomers, a full game, a dead jet, the next match, forged and duplicate tokens.</summary>
        [Test]
        public void OnlyTheSeatsOwnTokenTakesItBack()
        {
            // A newcomer mid-match gets another id and no start; with every other place taken, the returning token still gets in.
            using (var s = new Session(1))
            {
                s.Run(0.5f);
                s.Launch();
                s.Run(2f);
                int jet = s.Clients[0].Jet.Id, id = s.Clients[0].MyId;
                s.Wires[0].Closed = true;
                s.Run((float)NetConfig.Timeout + 1f);
                var late = new List<OnlineClient>();
                for (int k = 0; k < NetConfig.MaxPlayers - 1; k++) late.Add(s.Add(0xBEEF00UL + (ulong)k, "Late" + k));
                s.Run(1.5f);
                for (int k = 0; k < late.Count - 1; k++)
                {
                    Assert.That(late[k].State, Is.EqualTo(OnlineClient.Status.Lobby), "a newcomer waits in the lobby");
                    Assert.That(late[k].MyId, Is.Not.EqualTo(id), "the dropped player's id is kept for them");
                    Assert.That(late[k].Match, Is.Null, "and gets no start");
                }
                Assert.That(late[late.Count - 1].State, Is.EqualTo(OnlineClient.Status.Closed), "the returning seat counts toward full");
                var c = s.Restart(0, Session.TokenOf(0));
                Assert.That(Back(s, c, jet), Is.True, "the seat's own token is still admitted");
                Seated(s, c, jet, "into a full game");
                Assert.That(s.Server.Players.Count, Is.EqualTo(NetConfig.MaxPlayers));
            }

            // A rejoin to a jet shot down while away: the start and snapshots, spectating, inputs still flowing, no faults.
            using (var s = new Session(1))
            {
                s.Run(0.5f);
                s.Launch();
                s.Run(2f);
                int jet = s.Clients[0].Jet.Id;
                s.Wires[0].Closed = true;
                s.Run((float)NetConfig.Timeout + 1f);
                var hostJet = s.World.Get(jet);
                hostJet.Alive = false;
                hostJet.Health = 0f;
                var c = s.Restart(0, Session.TokenOf(0));
                Assert.That(Back(s, c, jet), Is.True);
                s.Run(5f);
                Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch));
                Assert.That(c.Jet.Id, Is.EqualTo(jet));
                Assert.That(c.Jet.Alive, Is.False, "it spectates");
                Assert.That(hostJet.IsPlayer, Is.True);
                Assert.That(s.ClientTransports[0].Count, Is.GreaterThan(4 * SimConfig.TickRate), "and keeps sending");
                Assert.That(s.Server.Faults + c.Faults, Is.Zero);
            }

            // After the match ends an old token is just a lobby join; a client reconnecting into a lobby goes there at once.
            using (var s = new Session(1))
            {
                s.Run(0.5f);
                s.Launch();
                s.Run(2f);
                var c = s.Clients[0];
                s.Wires[0].Closed = true;
                s.Run((float)NetConfig.Timeout + 1f);
                Assert.That(c.State, Is.EqualTo(OnlineClient.Status.Reconnecting));
                s.Server.EndMatch();
                s.World = null;
                s.Wires[0].Closed = false;
                Assert.That(RunUntil(s, 1f, () => c.State == OnlineClient.Status.Lobby), Is.True, "answered by a lobby with no match");
                Assert.That(s.Server.Players.Count, Is.EqualTo(2));
                s.Launch(seed: 5);
                Assert.That(RunUntil(s, 2f, () => c.Running), Is.True, "and seated in the next match as anyone");
            }

            // A forged hello with no token or a wrong one takes no seat; a duplicate token can't claim the first holder's seat.
            using (var s = new Session(2))
            {
                s.Clients[1] = new OnlineClient(s.ClientTransports[1], "Twin", null, Session.TokenOf(0)) { BotSeat = true };
                s.Run(1f);
                Assert.That(s.Server.Players.Count, Is.EqualTo(3), "a duplicate token still plays");
                s.Launch(teamSize: 2);
                s.Run(2f);
                int jet0 = s.Clients[0].Jet.Id, jet1 = s.Clients[1].Jet.Id;
                var pilot0 = s.World.Get(jet0).Pilot;
                s.Wires[1].Closed = true; // the twin drops out: its seat has no key
                s.Run((float)NetConfig.Timeout + 1f);
                Assert.That(s.World.Get(jet1).Pilot, Is.InstanceOf<BotBrain>());
                var noToken = HelloPacket("Forger", 0);
                var wrong = HelloPacket("Forger", 0, 0xDEADUL);
                s.Net.Host.Inject(9001, noToken, noToken.Length);
                s.Net.Host.Inject(9002, wrong, wrong.Length);
                var claimant = s.Add(Session.TokenOf(0), "Claimant"); // the shared token, from a new address
                s.Run(2f);
                foreach (var p in s.Server.Players)
                    if (p.Id != 0 && p.Id != s.Clients[0].MyId) Assert.That(s.Server.Match.SlotOf(p.Id), Is.LessThan(0), $"{p.Name} took no seat");
                Assert.That(claimant.Match, Is.Null, "the token's holder flies its seat: nothing for a second address");
                Assert.That(s.World.Get(jet1).Pilot, Is.InstanceOf<BotBrain>(), "the keyless seat stays the bot's");
                Assert.That(s.World.Get(jet0).Pilot, Is.SameAs(pilot0), "the holder's jet is untouched");
                Assert.That(s.Clients[0].State, Is.EqualTo(OnlineClient.Status.InMatch));
                Assert.That(s.Server.Faults, Is.Zero);
            }
        }

        /// <summary>Everyone else hears a friend drop out and come back, by the seat changing hands in the snapshots.</summary>
        [Test]
        public void OthersAreToldWhenAFriendDropsAndComesBack()
        {
            using var s = new Session(2);
            s.Run(1f);
            s.Launch();
            s.Run(2f);
            var other = s.Clients[1];
            other.Notices.Clear();
            string name = s.Clients[0].Me.Name;
            s.Wires[0].Closed = true;
            s.Run((float)NetConfig.Timeout + 1f);
            Assert.That(other.Notices, Has.Some.EqualTo($"{name} lost connection"));
            s.Wires[0].Closed = false;
            s.Run(3f);
            Assert.That(other.Notices, Has.Some.EqualTo($"{name} is back"));
            Assert.That(s.Clients[0].Notices, Has.None.Contains(name), "nobody is told about themselves");
        }

        // ------------------------------------------------------------------ play-test evidence (#94)

        /// <summary>
        /// Two friends on a bad link, one drops (a bot takes the seat) and comes back from a new address: the host's recording
        /// of all of it plays back after a round trip through bytes with every once-a-second state hash holding, and recording
        /// changes nothing: the same match unrecorded ends on the same hash. The replay carries the drop, the return and
        /// the player flying again at the world's tick of each (#152), and the debrief lists them for that seat.
        /// </summary>
        [Test]
        public void AnOnlineMatchRecordedOnTheHostPlaysBackTrue()
        {
            ulong Fly(bool record, out Replay replay, out List<string> log, out List<(int Tick, SessionEventKind Kind)> noted, out int seat)
            {
                using var s = new Session(2, lag: 0.06f, loss: 0.03f);
                var seen = new List<(int, SessionEventKind)>();
                // The world's ticks when each seat change happened: the host makes them in Poll, before the frame's tick.
                void Frames(float seconds)
                {
                    for (int i = 0; i < (int)(seconds * SimConfig.TickRate); i++)
                    {
                        int before = s.World?.Ticks ?? 0, had = s.Server.SessionEvents.Count;
                        s.Frame();
                        for (int k = had; k < s.Server.SessionEvents.Count; k++) seen.Add((before, s.Server.SessionEvents[k].Kind));
                    }
                }
                if (record) s.Log = new HostNetLog(s.Server, new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc));
                Frames(0.5f);
                s.Launch(seed: 23, record: record);
                seat = s.Server.Match.SlotOf(1); // Friend0 is lobby player 1 (the host is 0)
                Frames(4f);
                s.Wires[0].Closed = true;
                Frames((float)NetConfig.Timeout + 1f);
                var c = s.Restart(0, Session.TokenOf(0));
                Frames(12f);
                Assert.That(c.Running, Is.True, "the friend is back");
                Assert.That(s.Server.Faults, Is.Zero);
                replay = s.Recording();
                log = s.LogLines;
                noted = seen;
                return StateHash.Of(s.World);
            }

            ulong recordedEnd = Fly(true, out var recorded, out var lines, out var noted, out int seat);
            ulong plainEnd = Fly(false, out _, out _, out _, out _);
            Assert.That(recordedEnd, Is.EqualTo(plainEnd), "recording changed the match");
            Assert.That(noted.Select(n => n.Kind), Is.EqualTo(new[] { SessionEventKind.Drop, SessionEventKind.Rejoin, SessionEventKind.FlyingAgain }),
                        "a drop (the bot already flies the seat when Friend0 is back, so no takeover), the return, flying again");

            var bytes = recorded.ToBytes();
            var loaded = Replay.FromBytes(bytes);
            Assert.That(loaded.LagCompensation, Is.True, "the host's world has lag compensation; the playback needs it too");
            var p = loaded.Play(null);
            TestContext.WriteLine($"REPORT online replay: {loaded.Ticks} ticks, {bytes.Length} bytes, {p.Compared} checkpoints, first diverged {p.FirstDiverged}");
            Assert.That(p.Compared, Is.EqualTo(loaded.Ticks / Replay.CheckpointTicks + 1));
            Assert.That(p.FirstDiverged, Is.EqualTo(-1), "a checkpoint differed");
            Assert.That(StateHash.Of(p.World), Is.EqualTo(recordedEnd), "the playback ends where the match did");

            foreach (var l in lines.Take(8)) TestContext.WriteLine(l);
            Assert.That(lines[0], Does.StartWith("# All the Circles net log, host"));
            Assert.That(lines[1], Does.Contain(BuildInfo.Commit));
            Assert.That(lines.Count(l => l.Contains(": join: ")), Is.EqualTo(2), "two friends (the one who came back rejoins: no new join)");
            Assert.That(lines.Count(l => l.Contains(": drop: Friend0 lost connection; a bot flies seat")), Is.EqualTo(1));
            Assert.That(lines.Count(l => l.Contains(": rejoin: Friend0")), Is.EqualTo(1));
            Assert.That(lines.Count(l => l.Contains(": flying: Friend0 flies seat")), Is.EqualTo(1));

            // The seat changes came through the bytes as the host had them, at the world's ticks.
            Assert.That(loaded.Session.Select(e => (e.Tick, e.Kind)), Is.EqualTo(noted));
            Assert.That(loaded.Session.All(e => e.Seat == seat && e.Name == "Friend0"), Is.True, string.Join("; ", loaded.Session));
            Assert.That(loaded.Session[0].BotFlies, Is.True, "a bot took the live jet");
            Assert.That(lines.Single(l => l.Contains(": drop: Friend0")), Does.StartWith($"tick {noted[0].Tick + 1}: "),
                        "the net log stamps the next sample's tick, one after the record's");

            // The debrief lists them for Friend0's seat, at those ticks, where the jet was then.
            var d = Debrief.Build(loaded, null);
            Assert.That(d.Held, Is.True);
            var positions = new Dictionary<int, Vector3>();
            loaded.Play(null, w => { if (noted.Exists(n => n.Tick == w.Ticks)) positions[w.Ticks] = w.Aircraft[seat].Position; });
            var kinds = new[] { DebriefEventKind.Dropped, DebriefEventKind.BotTakeover, DebriefEventKind.Rejoined, DebriefEventKind.FlyingAgain };
            var listed = d.Events.Where(e => kinds.Contains(e.Kind)).ToList();
            Assert.That(listed.Select(e => (e.Tick, e.Kind)), Is.EqualTo(new[]
            {
                (noted[0].Tick, DebriefEventKind.Dropped), (noted[1].Tick, DebriefEventKind.Rejoined), (noted[2].Tick, DebriefEventKind.FlyingAgain),
            }));
            foreach (var e in listed)
            {
                Assert.That(e.ActorId, Is.EqualTo(seat));
                Assert.That(e.Position, Is.EqualTo(positions[e.Tick]));
                TestContext.WriteLine($"REPORT debrief: {e.Tick} {e.Text}");
            }
            Assert.That(listed[0].Text, Is.EqualTo($"Friend0 dropped out, a bot flies seat {seat}"));
            Assert.That(listed[1].Text, Is.EqualTo($"Friend0 is back for seat {seat}"));
            Assert.That(listed[2].Text, Is.EqualTo($"Friend0 flies seat {seat} again"));
            for (int i = 1; i < d.Events.Count; i++) Assert.That(d.Events[i].Tick, Is.GreaterThanOrEqualTo(d.Events[i - 1].Tick), "the list is in tick order");
        }

        /// <summary>
        /// A recorded online match nobody dropped from has no seat changes in its replay, and its debrief has the events it
        /// had before #152; a change after a recording stopped by a tuning change is left out, one before it kept.
        /// </summary>
        [Test]
        public void SeatChangesOnlyWhereTheRecordingHasTheirTicks()
        {
            using (var quiet = new Session(1))
            {
                quiet.Run(0.5f);
                quiet.Launch(seed: 9, record: true);
                quiet.Run(6f);
                Assert.That(quiet.Server.SessionEvents, Is.Empty);
                var bytes = quiet.Recording().ToBytes();
                var loaded = Replay.FromBytes(bytes);
                Assert.That(loaded.Session, Is.Empty);
                var before = Debrief.Build(quiet.Recorder.Replay, null).Events.Select(e => $"{e.Kind} {e.Tick} {e.ActorId} {e.Text}");
                Assert.That(Debrief.Build(loaded, null).Events.Select(e => $"{e.Kind} {e.Tick} {e.ActorId} {e.Text}"), Is.EqualTo(before));
            }

            using var s = new Session(2);
            s.Run(0.5f);
            s.Launch(seed: 5, record: true);
            s.Run(3f);
            s.Wires[0].Closed = true;
            s.Run((float)NetConfig.Timeout + 1f);
            Assert.That(s.Server.SessionEvents, Has.Count.EqualTo(1));
            var t = Tuning.All.First(x => !x.Local && x.Key.StartsWith("Missile."));
            float old = t.Get();
            try
            {
                t.Set(old + t.Step);
                s.Run(1f);
                Assert.That(s.Recorder.StoppedByTuning, Is.True);
                s.Wires[1].Closed = true;
                s.Run((float)NetConfig.Timeout + 1f);
            }
            finally { t.Apply(old); }
            Assert.That(s.Server.SessionEvents, Has.Count.EqualTo(2));
            Assert.That(s.Server.SessionEvents[1].Tick, Is.GreaterThan(s.Recorder.Replay.Ticks));
            var r = s.Recording();
            Assert.That(r.Session, Has.Count.EqualTo(1), "the drop after the recording stopped is not in it");
            Assert.That(r.Session[0].Name, Is.EqualTo("Friend0"));
            Assert.That(Replay.FromBytes(r.ToBytes()).Session.Single().Tick, Is.EqualTo(s.Server.SessionEvents[0].Tick));
            // A new match starts a new list; the last one's stays whole for whoever holds it.
            var last = s.Server.SessionEvents;
            s.Server.EndMatch();
            s.Launch(seed: 6);
            Assert.That(s.Server.SessionEvents, Is.Empty);
            Assert.That(last, Has.Count.EqualTo(2));
        }

        /// <summary>
        /// The host's log: one line a second per remote player and one for the host, with the host's own figures; each event
        /// once, at the tick it happened.
        /// </summary>
        [Test]
        public void TheHostLogsEachPeerOnceASecondAndEachEventAtItsTick()
        {
            using var s = new Session(2, lag: 0.05f);
            s.Log = new HostNetLog(s.Server, DateTime.UtcNow);
            s.Run(0.5f);
            s.Launch(seed: 5, record: true);
            s.Run(10f);
            int before = s.LogLines.Count(l => l.Contains(" peer "));
            int tick = s.World.Ticks;
            var status = new List<OnlineHost.PeerStatus>();
            int checkedLines = 0;
            for (int i = 0; i < SimConfig.TickRate; i++)
            {
                int had = s.LogLines.Count;
                s.Frame();
                // Clients don't touch the host's counters, so after the frame they still read as the log saw them.
                s.Server.PeerStatuses(status);
                foreach (var line in s.LogLines.Skip(had).Where(l => l.Contains(" peer ")))
                {
                    var st = status.Single(x => line.Contains($" peer {x.PlayerId} {x.Name} "));
                    Assert.That(line, Does.StartWith($"tick {s.World.Ticks}: "));
                    Assert.That(line, Does.Contain($"seat {st.Seat}: heard {NetLog.F(st.SecondsSinceHeard, "0.00")} s ago"));
                    Assert.That(line, Does.Contain($"delay {st.Delay} ticks"));
                    Assert.That(line, Does.Contain($"snapshot {st.LastSnapshotBytes} B (max {st.MaxSnapshotBytes})"));
                    int inputs = int.Parse(System.Text.RegularExpressions.Regex.Match(line, @"inputs (\d+)/s").Groups[1].Value);
                    Assert.That(inputs, Is.InRange(50, 70), "about one input a tick");
                    checkedLines++;
                }
            }
            var peerLines = s.LogLines.Where(l => l.Contains(" peer ")).ToList();
            var hostLines = s.LogLines.Where(l => l.Contains(": host: ")).ToList();
            Assert.That(peerLines.Count, Is.InRange(2 * 10, 2 * 12), "two friends, about 11.5 s");
            Assert.That(hostLines.Count, Is.InRange(peerLines.Count / 2, peerLines.Count / 2 + 1), "one a second (the first before anyone joined)");
            Assert.That(checkedLines, Is.EqualTo(2), "one line each in the last second");
            Assert.That(peerLines.Count - before, Is.EqualTo(2));

            // A drop: one line, at the tick the host let go.
            s.Wires[1].Closed = true;
            int dropTick = -1;
            for (int i = 0; i < (NetConfig.Timeout + 1) * SimConfig.TickRate && dropTick < 0; i++)
            {
                s.Frame();
                if (s.LogLines.Exists(l => l.Contains(": drop: Friend1"))) dropTick = s.World.Ticks;
            }
            Assert.That(dropTick, Is.GreaterThan(tick));
            Assert.That(s.LogLines.Single(l => l.Contains(": drop: Friend1")), Does.StartWith($"tick {dropTick}: drop: Friend1 lost connection; a bot flies seat"));

            // A change to the shared tuning: one line, and the recording stops on the tick before.
            var t = Tuning.All.First(x => !x.Local && x.Key.StartsWith("Missile."));
            float old = t.Get();
            try
            {
                int recordedBefore = s.Recorder.Replay.Ticks;
                t.Set(old + t.Step);
                s.Run(2f);
                Assert.That(s.Recorder.StoppedByTuning, Is.True);
                Assert.That(s.Recorder.Replay.Ticks, Is.EqualTo(recordedBefore));
                Assert.That(s.LogLines.Single(l => l.Contains("shared tuning changed")), Does.StartWith($"tick {recordedBefore + 1}: shared tuning changed: the replay ends at tick {recordedBefore}"));
            }
            finally { t.Apply(old); }
        }

        /// <summary>A client's log: one line a second with its figures, and a line when the host goes quiet and when it is back.</summary>
        [Test]
        public void AClientLogsItsFiguresOnceASecondAndItsReconnects()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            var c = s.Clients[0];
            var log = new ClientNetLog(c, DateTime.UtcNow);
            var lines = new List<string>();
            int figures = 0;
            void Frames(float seconds)
            {
                for (int i = 0; i < (int)(seconds * SimConfig.TickRate); i++)
                {
                    s.Frame();
                    log.Sample(s.Now);
                    foreach (var l in log.Take())
                    {
                        lines.Add(l);
                        if (!l.Contains("round trip")) continue;
                        figures++;
                        Assert.That(l, Does.Contain($"{c.State}, round trip {NetLog.F(c.RoundTrip * 1000f, "0")} ms, correction {NetLog.F(c.LastCorrection, "0.00")} m (max {NetLog.F(c.MaxCorrection, "0.00")})"));
                        Assert.That(l, Does.Contain($"snapshot {c.LastSnapshotBytes} B (mean {NetLog.F(c.MeanSnapshotBytes, "0")}, max {c.MaxSnapshotBytes})"));
                        Assert.That(l, Does.Contain($"({c.Snapshots} in all)"));
                    }
                }
            }
            s.Launch();
            Frames(5f);
            Assert.That(figures, Is.InRange(5, 6), "one line a second");
            s.Wires[0].Closed = true;
            Frames((float)NetConfig.Timeout + 1f);
            s.Wires[0].Closed = false;
            Frames(3f);
            Assert.That(lines.Count(l => l.Contains("reconnecting")), Is.EqualTo(1));
            Assert.That(lines.Count(l => l.EndsWith(": reconnected")), Is.EqualTo(1));
            Assert.That(c.Running, Is.True);
        }

        // ------------------------------------------------------------------ the debrief online (#139)

        /// <summary>The match as the host's game ends it: recorded so far, over, its replay offered to the clients.</summary>
        private static byte[] EndAndShare(Session s)
        {
            var bytes = s.Recording().ToBytes();
            s.World.State = MatchState.Over; // the host stops ticking and repeats its last snapshot, as after a real end
            s.Server.ShareReplay(s.Server.Match.MatchId, bytes);
            return bytes;
        }

        private static bool Fetched(OnlineClient c) => c.Replay != null && c.Replay.State == ReplayDownload.Status.Done;

        /// <summary>Kind, tick, who and to whom of every event of the debrief built from <paramref name="bytes"/>.</summary>
        private static List<string> DebriefEvents(byte[] bytes)
        {
            Assert.That(Debrief.TryBuild(bytes, null, out var d, out string error), Is.True, error);
            Assert.That(d.Held, Is.True, "the playback held");
            return d.Events.Select(e => $"{e.Kind} {e.Tick} {e.ActorId} {e.TargetId} {e.Rounds} {e.Hits}").ToList();
        }

        /// <summary>
        /// Two friends on a link with delay and 5% loss each way ask for the host's replay after the match: both get it whole,
        /// its hash matches, and the debrief each builds has the host's events. A third who never asks is sent nothing.
        /// </summary>
        [Test]
        public void ClientsGetTheHostsReplayWholeOverALossyLink()
        {
            var saved = SaveShared();
            Tuning.Import("General.Team start distance (m) = 4000\n"); // the merge in seconds: a debrief with events
            try { HostsReplayToTwoFriends(); }
            finally { foreach (var (t, v) in saved) t.Apply(v); }
        }

        private static void HostsReplayToTwoFriends()
        {
            using var s = new Session(3, lag: 0.06f, loss: 0.05f);
            s.Run(0.5f);
            s.Launch(seed: 32, teamSize: 2, record: true);
            s.Run(40f);
            var bytes = EndAndShare(s);
            var asking = new[] { s.Clients[0], s.Clients[1] };
            foreach (var c in asking) Assert.That(c.FetchReplay(), Is.True);
            double from = s.Now;
            Assert.That(RunUntil(s, 30f, () => asking.All(Fetched)), Is.True,
                "both downloads finished: " + string.Join(", ", asking.Select(c => $"{c.Replay.State} {c.Replay.Received}/{c.Replay.ChunkCount} {c.Replay.Error}")));
            var host = (Meter)s.ServerTransport;
            TestContext.WriteLine($"REPORT replay of {bytes.Length} B ({ReplayShare.ChunkCount(bytes.Length)} chunks) to two friends at 60 ms and 5% loss: " +
                $"{s.Now - from:0.0} s; {s.Server.ReplayChunksSent} chunks sent, {asking.Sum(c => c.Replay.Duplicates)} repeats; " +
                $"largest datagram down {s.MaxDown} B, up {s.MaxUp} B");
            var hostEvents = DebriefEvents(bytes);
            Assert.That(hostEvents, Is.Not.Empty);
            foreach (var c in asking)
            {
                Assert.That(c.Replay.Bytes, Is.EqualTo(bytes), "the host's file, byte for byte");
                Assert.That(ReplayShare.Hash(c.Replay.Bytes), Is.EqualTo(ReplayShare.Hash(bytes)));
                Assert.That(DebriefEvents(c.Replay.Bytes), Is.EqualTo(hostEvents), "the same debrief");
                Assert.That(c.Faults, Is.Zero);
            }
            Assert.That(s.Clients[2].Replay, Is.Null);
            Assert.That(host.CountOf(3, PacketType.ReplayData), Is.Zero, "a friend who never asks costs the host nothing"); // peer 3: the third client
            Assert.That(s.MaxDown, Is.LessThanOrEqualTo(NetConfig.MaxDatagram));
            Assert.That(s.MaxUp, Is.LessThanOrEqualTo(NetConfig.MaxDatagram));
            Assert.That(s.Server.Faults, Is.Zero);
            Assert.That(s.Server.ReplayChunksSent, Is.LessThan(2.6 * ReplayShare.ChunkCount(bytes.Length)), "lost chunks are resent, not everything");
        }

        /// <summary>
        /// The host's debrief online (2026-12-13): friends whose games stop stepping them (in the debrief) keep their seats
        /// well past the timeout, are sent the host's viewer whole and mirror it, see it close, and a new match forgets it.
        /// Before the keep-alive the host dropped a friend 6 s into their debrief, which is what broke it in a real game.
        /// </summary>
        [Test]
        public void FriendsWatchTheHostsDebriefAndKeepTheirSeats()
        {
            using var s = new Session(2, lag: 0.05f, loss: 0.05f);
            s.Run(0.5f);
            s.Launch(seed: 53, teamSize: 2, record: true);
            s.Run(8f);
            var bytes = EndAndShare(s);
            foreach (var c in s.Clients) Assert.That(c.FetchReplay(), Is.True);
            Assert.That(RunUntil(s, 20f, () => s.Clients.All(Fetched)), Is.True);
            Assert.That(s.Clients.All(c => c.HostDebrief == null), Is.True, "nothing until the host opens it");

            s.PollOnly = true; // the friends are in their debriefs now
            Assert.That(Debrief.TryBuild(bytes, null, out var d, out string error), Is.True, error);
            var host = new DebriefPlayer(d, 1);
            host.SetSpeed(2f);
            host.Seek(2f);
            host.Camera = DebriefCamera.TopDown;
            host.PanX = 300f;
            host.ZoomTopDown(0.5f);
            s.Server.ShowDebrief(host);
            Assert.That(s.Server.ShowingDebrief, Is.True);
            s.Run((float)NetConfig.Timeout * 2f);
            Assert.That(s.Server.RemoteCount, Is.EqualTo(2), "nobody was dropped while watching");
            foreach (var c in s.Clients)
            {
                Assert.That(c.State, Is.EqualTo(OnlineClient.Status.InMatch), "not reconnecting either");
                Assert.That(c.HostDebrief, Is.Not.Null);
                Assert.That(c.HostDebrief.Open, Is.True);
                var mine = new DebriefPlayer(Debrief.Build(Replay.FromBytes(c.Replay.Bytes), null), 0);
                mine.Mirror(c.HostDebrief);
                Assert.That((mine.Time, mine.Speed, mine.Camera, mine.FollowJet, mine.PanX, mine.TopZoom),
                    Is.EqualTo((2f, 2f, DebriefCamera.TopDown, 1, 300f, 0.5f)));
            }

            // The host moves on: the friends see it within a few frames.
            host.Seek(5f);
            host.Follow(3);
            s.Server.ShowDebrief(host);
            s.Run(0.5f);
            Assert.That(s.Clients.All(c => c.HostDebrief.Time == 5f && c.HostDebrief.FollowJet == 3 && c.HostDebrief.Camera == DebriefCamera.Follow), Is.True);

            s.Server.ShowDebrief(null);
            s.Run(0.5f);
            Assert.That(s.Clients.All(c => !c.HostDebrief.Open), Is.True, "closed for everyone");
            Assert.That(s.Server.Faults + s.Clients.Sum(c => c.Faults), Is.Zero);

            s.PollOnly = false;
            s.Server.EndMatch();
            s.Run(1f);
            s.Launch(seed: 59, teamSize: 2);
            Assert.That(RunUntil(s, 3f, () => s.Clients.All(c => c.Running)), Is.True);
            Assert.That(s.Clients.All(c => c.HostDebrief == null), Is.True, "a new match: the last debrief is gone");
        }

        /// <summary>
        /// A host just launched, whose gun spread has never been set: its friends' copies of the match's values must have the
        /// same fingerprint, or their game refuses its replay (0.7.0's debrief online). The same with every value changed.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void AFriendsValuesHaveTheHostsFingerprint(bool changed)
        {
            var saved = SaveShared();
            try
            {
                using var host = new OnlineHost(new LoopbackNetwork().Host, "Host");
                if (changed) foreach (var t in Tuning.All) { if (!t.Local) t.Set(t.Get() + (t.Get() + t.Step <= t.Max ? t.Step : -t.Step)); }
                WeaponDefs.Gun.SpreadRadians = MathF.BitDecrement(WeaponDefs.Gun.SpreadRadians); // as launched, a last bit off what importing gives
                var start = host.CreateMatch(5);
                var w = MatchSetup.Create(start, null);
                var rec = new ReplayRecorder(start, w);
                for (int i = 0; i < 120; i++) { w.Tick(SimConfig.Dt); rec.Capture(); w.Events.Clear(); }
                var bytes = rec.Replay.ToBytes();

                Tuning.ImportShared(start.Tuning); // the friend
                Assert.That(Replay.TuningFingerprint(), Is.EqualTo(rec.Replay.Fingerprint));
                Assert.That(Debrief.TryBuild(bytes, null, out var d, out string error), Is.True, error);
                Assert.That(d.Held, Is.True);
            }
            finally { foreach (var (t, v) in saved) t.Apply(v); }
        }

        /// <summary>A recording whose fingerprint is a last bit off what its own values give still opens once they are in place.</summary>
        [Test]
        public void AFingerprintOffByABitDoesNotKeepAFriendOutOfTheDebrief()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(seed: 61, record: true);
            s.Run(3f);
            var replay = Replay.FromBytes(EndAndShare(s));
            replay.Fingerprint ^= 1;
            Assert.That(Debrief.TryBuild(replay, null, out _, out _), Is.False, "values nobody vouches for are still refused");
            replay.UseItsTuning();
            Assert.That(Debrief.TryBuild(replay, null, out var d, out string error), Is.True, error);
            Assert.That(d.Held, Is.True);
        }

        /// <summary>A friend who dropped out and came back (from a new address) gets the replay of the match they rejoined.</summary>
        [Test]
        public void ARejoinedFriendGetsTheReplayToo()
        {
            using var s = new Session(1, lag: 0.04f, loss: 0.05f);
            s.Run(0.5f);
            s.Launch(seed: 37, record: true);
            s.Run(3f);
            int jet = s.Clients[0].Jet.Id;
            s.Wires[0].Closed = true;
            s.Run((float)NetConfig.Timeout + 1f);
            var c = s.Restart(0, Session.TokenOf(0));
            Assert.That(Back(s, c, jet), Is.True, "the friend is back");
            s.Run(4f);
            var bytes = EndAndShare(s);
            Assert.That(c.LastMatchId, Is.EqualTo(s.Server.Match.MatchId));
            Assert.That(c.FetchReplay(), Is.True);
            Assert.That(RunUntil(s, 20f, () => Fetched(c)), Is.True, $"{c.Replay.State} {c.Replay.Received}/{c.Replay.ChunkCount} {c.Replay.Error}");
            Assert.That(c.Replay.Bytes, Is.EqualTo(bytes));
            Assert.That(s.Server.Faults + c.Faults, Is.Zero);
        }

        /// <summary>
        /// Before the host has the replay the client is told the match isn't over and keeps asking; once it is offered the
        /// download goes on. A host that recorded nothing says so and the download fails with that reason; after the host
        /// goes back to the lobby the last match's replay can still be fetched; the next match drops it.
        /// </summary>
        [Test]
        public void TheClientWaitsForTheHostAndIsToldWhenThereIsNone()
        {
            using var s = new Session(1);
            s.Run(0.5f);
            s.Launch(seed: 41, record: true);
            s.Run(3f);
            var c = s.Clients[0];
            Assert.That(c.FetchReplay(), Is.True);
            s.Run(1f);
            Assert.That(c.Replay.State, Is.EqualTo(ReplayDownload.Status.Waiting));
            Assert.That(c.Replay.HostNotReady, Is.True, "the host says the match isn't over");
            var bytes = EndAndShare(s);
            Assert.That(RunUntil(s, 10f, () => Fetched(c)), Is.True);
            Assert.That(c.Replay.Bytes, Is.EqualTo(bytes));

            // Back to the lobby: still offered.
            s.Server.EndMatch();
            s.Run(1f);
            Assert.That(c.State, Is.EqualTo(OnlineClient.Status.Lobby));
            Assert.That(c.FetchReplay(), Is.True, "done already: nothing new");
            Assert.That(Fetched(c), Is.True);

            // The next match isn't recorded: the host says there is none.
            s.Launch(seed: 43);
            Assert.That(RunUntil(s, 3f, () => c.Running), Is.True);
            Assert.That(c.Replay, Is.Null, "a new match: the last one's download is gone");
            s.World.State = MatchState.Over;
            s.Server.ShareReplay(s.Server.Match.MatchId, null);
            Assert.That(c.FetchReplay(), Is.True);
            Assert.That(RunUntil(s, 3f, () => c.Replay.State == ReplayDownload.Status.Failed), Is.True);
            Assert.That(c.Replay.Error, Does.Contain("no recording"));
            Assert.That(s.Server.Faults + c.Faults, Is.Zero);
        }

        /// <summary>
        /// A full 4v4 match's replay (recorded offline to its end) to one friend, then to seven at once, over 50 ms and 5% loss,
        /// after the match: how long it takes (the PR quotes it), within the host's rate, and the lobby's own packets keep
        /// their rate meanwhile.
        /// </summary>
        [Test]
        public void AFull4v4ReplayGoesToSevenFriendsWithinTheRate()
        {
            var start = new MatchStart { Seed = 1, TeamSize = 4, Plan = new[] { 0, 1 }, Tuning = Tuning.ShareForMatch() };
            var w = MatchSetup.Create(start, null);
            var rec = new ReplayRecorder(start, w);
            while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); rec.Capture(); w.Events.Clear(); }
            var bytes = rec.Replay.ToBytes();
            int chunks = ReplayShare.ChunkCount(bytes.Length);
            Assert.That(bytes.Length, Is.LessThan(NetConfig.MaxReplayBytes));

            foreach (int friends in new[] { 1, 7 })
            {
                using var s = new Session(friends, lag: 0.05f, loss: 0.05f);
                s.Run(0.5f);
                s.Launch(seed: 5, teamSize: 4);
                s.Run(2f);
                s.World.State = MatchState.Over;
                s.Server.ShareReplay(s.Server.Match.MatchId, bytes);
                var host = (Meter)s.ServerTransport;
                int lobbyBefore = host.CountOf(PacketType.Lobby), snapsBefore = host.CountOf(PacketType.Snapshot);
                foreach (var c in s.Clients) Assert.That(c.FetchReplay(), Is.True);
                double from = s.Now;
                Assert.That(RunUntil(s, 180f, () => s.Clients.All(Fetched)), Is.True,
                    string.Join(", ", s.Clients.Select(c => $"{c.Replay.State} {c.Replay.Received}/{c.Replay.ChunkCount}")));
                double took = s.Now - from;
                double lobbyRate = (host.CountOf(PacketType.Lobby) - lobbyBefore) / took / friends;
                double snapRate = (host.CountOf(PacketType.Snapshot) - snapsBefore) / took / friends;
                double rate = s.Server.ReplayBytesSent / took;
                TestContext.WriteLine($"REPORT full 4v4 replay ({rec.Replay.Ticks / SimConfig.TickRate:0} s of match, {bytes.Length} B, {chunks} chunks) " +
                    $"to {friends} friend(s) at 50 ms and 5% loss: {took:0.0} s, {rate / 1024:0} KB/s from the host, " +
                    $"{s.Server.ReplayChunksSent} chunks sent ({s.Clients.Sum(c => c.Replay.Duplicates)} repeats); " +
                    $"meanwhile {lobbyRate:0.0} lobby and {snapRate:0.0} snapshot packets a second to each friend");
                foreach (var c in s.Clients) Assert.That(c.Replay.Bytes, Is.EqualTo(bytes));
                Assert.That(rate, Is.LessThanOrEqualTo(NetConfig.ReplayHostRate * (NetConfig.ReplayChunkBytes + ReplayShare.DataHeader) * 1.05), "within the host's rate");
                Assert.That(lobbyRate, Is.GreaterThan(NetConfig.LobbyRate * 0.9), "the lobby keeps its rate");
                Assert.That(snapRate, Is.GreaterThan(9.0), "the last snapshot keeps repeating");
                Assert.That(s.Server.Faults, Is.Zero);
                Assert.That(s.MaxDown, Is.LessThanOrEqualTo(NetConfig.MaxDatagram));
                double floor = (double)chunks * friends / Math.Min(NetConfig.ReplayHostRate, NetConfig.ReplayPeerRate * friends);
                Assert.That(took, Is.LessThan(floor * 1.6 + 2.0), "close to what the rate allows");
            }
        }

        private static byte[] AskPacket(int matchId, params int[] indices)
        {
            var w = new ByteWriter();
            ReplayShare.WriteAsk(w, matchId, indices);
            return w.Buffer.AsSpan(0, w.Length).ToArray();
        }

        /// <summary>
        /// Broken and forged replay packets: asks from an address that never joined get nothing, asks too long, too short or
        /// for too many chunks are dropped, chunks past the end or of the wrong length or size are dropped by the client and
        /// leave its download as it was, and a fuzz of the real packets during a transfer makes nothing throw while the honest
        /// friend's download finishes with the host's bytes.
        /// </summary>
        [Test]
        public void BrokenAndForgedReplayPacketsChangeNothing()
        {
            using var s = new Session(2);
            s.Run(0.5f);
            s.Launch(seed: 47, record: true);
            s.Run(15f);
            var bytes = EndAndShare(s);
            int id = s.Server.Match.MatchId;
            var host = (Meter)s.ServerTransport;

            // Asks nobody should answer.
            int dropped = s.Server.Dropped;
            void ToHost(int peer, byte[] b) { s.Net.Host.Inject(peer, b, b.Length); }
            ToHost(9001, AskPacket(id, 0, 1, 2)); // a stranger
            var many = Enumerable.Range(0, NetConfig.ReplayWindow + 1).ToArray();
            s.Wires[1].Send(0, AskPacket(id, many), AskPacket(id, many).Length); // too many
            var cut = AskPacket(id, 0, 1); s.Wires[1].Send(0, cut, cut.Length - 1); // cut short
            var junk = AskPacket(id, 0).Concat(new byte[] { 7 }).ToArray(); s.Wires[1].Send(0, junk, junk.Length); // junk on the end
            s.Frame();
            s.Frame();
            Assert.That(s.Server.Dropped - dropped, Is.EqualTo(4));
            Assert.That(host.CountOf(9001, PacketType.ReplayData), Is.Zero, "a stranger gets nothing");
            Assert.That(host.CountOf(PacketType.ReplayData), Is.Zero, "nothing was a real ask");

            // Chunks no host would send, to a client fetching.
            var honest = s.Clients[0];
            honest.FetchReplay();
            Assert.That(RunUntil(s, 5f, () => honest.Replay.Received > 0), Is.True);
            int got = honest.Replay.Received, clientDropped = honest.Dropped;
            void ToClient(Action<ByteWriter> write) { var w = new ByteWriter(); write(w); s.Wires[0].Inject(0, w.Buffer.AsSpan(0, w.Length).ToArray(), w.Length); }
            ulong hash = ReplayShare.Hash(bytes);
            int last = ReplayShare.ChunkCount(bytes.Length) - 1;
            ToClient(w => { ReplayShare.WriteStatus(w, id, ReplayShare.Ready); w.U32((uint)bytes.Length); w.U64(hash); w.U16(last + 1); w.Raw(new byte[10]); }); // past the end
            ToClient(w => { ReplayShare.WriteStatus(w, id, ReplayShare.Ready); w.U32((uint)bytes.Length); w.U64(hash); w.U16(0); w.Raw(new byte[10]); }); // wrong length
            ToClient(w => { ReplayShare.WriteStatus(w, id, ReplayShare.Ready); w.U32(NetConfig.MaxReplayBytes + 1u); w.U64(hash); w.U16(0); w.Raw(new byte[NetConfig.ReplayChunkBytes]); }); // over the cap
            ToClient(w => { ReplayShare.WriteStatus(w, id, ReplayShare.Ready); w.U32((uint)bytes.Length); w.U64(hash ^ 1); w.U16(1); w.Raw(new byte[NetConfig.ReplayChunkBytes]); }); // another file
            ToClient(w => { ReplayShare.WriteStatus(w, id, 9); }); // no such status
            ToClient(w => { ReplayShare.WriteStatus(w, id, ReplayShare.None); w.U8(0); }); // junk after a status
            honest.Poll(s.Now);
            Assert.That(honest.Dropped - clientDropped, Is.EqualTo(6));
            Assert.That(honest.Replay.State, Is.EqualTo(ReplayDownload.Status.Fetching), "the download goes on");
            Assert.That(honest.Replay.Received, Is.GreaterThanOrEqualTo(got));

            // A fuzz of real replay packets (and others) at the host and at the other friend, who also fetches.
            var other = s.Clients[1];
            other.FetchReplay();
            var rng = new Random(139);
            var asks = new List<byte[]>();
            var data = new List<byte[]>();
            for (int k = 0; k < 40 * (int)SimConfig.TickRate && !(Fetched(honest) && !other.Replay.Active); k++)
            {
                foreach (var b in host.Samples) if (b.Length > 0 && b[0] == (byte)PacketType.ReplayData && data.Count < 64) data.Add(b);
                foreach (var b in s.ClientTransports[0].Samples) if (b.Length > 0 && b[0] == (byte)PacketType.ReplayAsk && asks.Count < 64) asks.Add(b);
                for (int j = 0; j < 4; j++)
                {
                    var b = Mutate(rng, Pick(rng, asks, data));
                    if (b.Length > 0 && b[0] == (byte)PacketType.Bye) b[0] = 0;
                    if (rng.Next(2) == 0) s.Wires[1].Send(0, b, b.Length); else s.Net.Host.Inject(5000 + rng.Next(100), b, b.Length);
                    var d = Mutate(rng, Pick(rng, data));
                    if (d.Length > 0 && (d[0] == (byte)PacketType.Reject || d[0] == (byte)PacketType.Closed)) d[0] = 0;
                    s.Wires[1].Inject(0, d, d.Length);
                }
                s.Frame();
            }
            TestContext.WriteLine($"fuzzed: host dropped {s.Server.Dropped}, the fuzzed friend dropped {other.Dropped}; its download {other.Replay.State} " +
                $"{other.Replay.Received}/{other.Replay.ChunkCount} {other.Replay.Error}");
            Assert.That(Fetched(honest), Is.True);
            Assert.That(honest.Replay.Bytes, Is.EqualTo(bytes));
            if (Fetched(other)) Assert.That(other.Replay.Bytes, Is.EqualTo(bytes), "whatever got through, never wrong bytes");
            Assert.That(s.Server.Faults + honest.Faults + other.Faults, Is.Zero);
            Assert.That(asks.Count + data.Count, Is.GreaterThan(10), "the fuzz had real packets to break");
            Assert.That(s.Net.Host.PeerCount, Is.LessThanOrEqualTo(s.Server.RemoteCount), "a stranger is forgotten");
        }
    }
}
