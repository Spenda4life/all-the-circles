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
            private readonly float _lag, _loss;

            public Session(int clients, float lag = 0f, float loss = 0f)
            {
                _lag = lag;
                _loss = loss;
                ServerTransport = Wrap(Net.Host, 1);
                Server = new OnlineHost(ServerTransport, "Host");
                for (int i = 0; i < clients; i++)
                {
                    var wire = Net.NewClient();
                    Wires.Add(wire);
                    var t = (Meter)Wrap(wire, 10 + i);
                    ClientTransports.Add(t);
                    Clients.Add(new OnlineClient(t, "Friend" + i, null) { BotSeat = true });
                    ClientEvents.Add(new List<SimEvent>());
                }
            }

            private ITransport Wrap(ITransport t, int seed) => new Meter(_lag > 0f || _loss > 0f ? new LaggyTransport(t, _lag, _loss, seed, _lag * 0.3f) : t);

            /// <summary>The largest datagram the host sent, and the largest any client sent.</summary>
            public int MaxDown => ((Meter)ServerTransport).Max;
            public int MaxUp { get { int m = 0; foreach (var c in ClientTransports) m = Math.Max(m, c.Max); return m; } }
            public ITransport ServerTransport;
            public readonly List<Meter> ClientTransports = new List<Meter>();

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

        /// <summary>
        /// Every datagram any test sends goes through here: none may be over the budget (NetConfig.MaxDatagram), in either
        /// direction, or it would travel as IP fragments.
        /// </summary>
        private sealed class Meter : ITransport
        {
            private readonly ITransport _inner;
            public int Max, Count;
            public long Bytes;
            public Meter(ITransport inner) { _inner = inner; }
            public bool Receive(out int peer, out byte[] data, out int length) => _inner.Receive(out peer, out data, out length);
            public void Send(int peer, byte[] data, int length)
            {
                Assert.That(length, Is.LessThanOrEqualTo(NetConfig.MaxDatagram), "a datagram over the budget");
                Max = Math.Max(Max, length);
                Count++;
                Bytes += length;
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
            s.Launch(seed: 4, teamSize: 3); // a match with flares in it (seed 3 had 30 before #76's packed snapshots changed what the bots see, 18 after)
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
        [TestCase(8, false, TestName = "EverySnapshotFitsOneDatagramAt4v4WithEveryGunFiring")]
        [TestCase(0, false, TestName = "EverySnapshotFitsOneDatagramAt4v4WithOnlyGunsAndFlares")]
        public void EverySnapshotFitsOneDatagramAt4v4(int missiles, bool backlog)
        {
            var gun = WeaponDefs.Gun;
            var fl = WeaponDefs.Flare;
            var def = AircraftDefs.Fighter;
            float overheat = gun.SecondsToOverheat, health = def.Health;
            bool auto = fl.Auto;
            try
            {
                gun.SecondsToOverheat = 1e6f;
                def.Health = 1e5f;
                fl.Auto = false;
                using var s = new Session(NetConfig.MaxPlayers - 1, lag: 0.06f, loss: 0.05f);
                s.Run(1f);
                Assert.That(s.Server.Players.Count, Is.EqualTo(NetConfig.MaxPlayers));
                s.Launch(seed: 5, teamSize: 4);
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
                    // Missiles in the air: 32, the most eight jets can carry, flying on without a seeker so the match goes on.
                    for (int id = 20000; s.World.Missiles.Count < missiles; id++)
                        if (!s.World.Missiles.Exists(m => m.Id == id))
                        {
                            var at = new Vector3(id % 8 * 2000f - 8000f, 6000f, id % 5 * 1500f);
                            s.World.Missiles.Add(new Missile
                            {
                                Id = id, Def = WeaponDefs.Missile, ShooterId = id % 8, Team = id % 2, TargetId = (id + 1) % 8, TrackId = -1,
                                Track = TrackKind.None, Position = at, PrevPosition = at, Velocity = new Vector3(0, 0, 400), Mass = WeaponDefs.Missile.LaunchMass,
                            });
                        }
                    // A backlog of long events: a burst at the start, then one a tick.
                    int burst = !backlog ? 0 : k == 60 ? 80 : 1;
                    for (int i = 0; i < burst; i++) s.World.Events.Add(new SimEvent { Type = SimEventType.Flameout, Time = s.World.Time, ActorId = i % 8, TargetId = -1, Text = text });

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
                TestContext.WriteLine($"4v4, every gun firing, {missiles} missiles{(backlog ? ", an event backlog" : "")}, {s.World.Time:0} s: host sent at most {s.MaxDown} B (mean {s.Server.MeanPacketBytes:0} B), clients at most {s.MaxUp} B; " +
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
                // times the range, under a metre for nearly every round; carried past them after a run of losses, a few metres.
                Assert.That(missP99, Is.LessThan(1f), "a client's round is where the host's was");
                Assert.That(worstRoundMiss, Is.LessThan(10f));
                Assert.That(median, Is.LessThan(1f));
                Assert.That(p95, Is.LessThan(15f));
                Assert.That(interpMean, Is.LessThan(0.05f), "the other jets are drawn where the host had them");
            }
            finally
            {
                gun.SecondsToOverheat = overheat;
                def.Health = health;
                fl.Auto = auto;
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
