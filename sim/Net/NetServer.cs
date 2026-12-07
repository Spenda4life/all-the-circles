using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The host's side of online play. It keeps the lobby, and during a match it feeds each remote player's stick into their
    /// jet's <see cref="PlayerPilot"/> one tick at a time and sends every client a snapshot 30 times a second. The match itself
    /// is the ordinary <see cref="World"/>, ticked by the game as offline. Engine-free: a headless server can run this as is.
    /// </summary>
    public sealed class NetServer : IDisposable
    {
        private const int Ring = 64;

        private sealed class Peer
        {
            public int PeerId;
            public LobbyPlayer Player;
            public double LastHeard, NextLobby;
            public int AckedMatch = -1;  // the last match id this client has said it is flying
            // match
            public Aircraft Jet;
            public PlayerPilot Pilot;
            public readonly NetRequest[] Requests = new NetRequest[Ring];
            public readonly uint[] TickOf = new uint[Ring];
            public readonly bool[] Has = new bool[Ring];
            public bool Started;
            public uint Expected, Newest, LastProcessed;
            public NetRequest Last;
            public uint AckEvent;
            public ushort OrderApplied;

            public void ResetMatch()
            {
                Jet = null; Pilot = null; Started = false;
                Expected = Newest = LastProcessed = 0;
                Last = default;
                OrderApplied = 0;
                Array.Clear(Has, 0, Ring);
            }
        }

        private struct LoggedEvent { public uint Seq; public SimEvent Event; }

        private readonly ITransport _transport;
        private readonly ByteWriter _w = new ByteWriter();
        private readonly List<Peer> _peers = new List<Peer>();
        private readonly List<LoggedEvent> _events = new List<LoggedEvent>();
        private uint _nextEventSeq = 1;
        private uint _tick;
        private double _now, _nextSnapshot;
        private int _matchCounter;
        private World _world;

        /// <summary>Everyone in the lobby, the host first.</summary>
        public readonly List<LobbyPlayer> Players = new List<LobbyPlayer>();
        public LobbyPlayer HostPlayer => Players[0];
        /// <summary>Jets a side the host asked for; raised if more people are on one team.</summary>
        public int TeamSize = 4;
        /// <summary>The match being played, or null in the lobby.</summary>
        public MatchStart Match { get; private set; }
        /// <summary>Things worth telling the host ("Sam joined"). The game takes them.</summary>
        public readonly List<string> Notices = new List<string>();
        public int LastSnapshotBytes { get; private set; }
        public int RemoteCount => _peers.Count;

        public NetServer(ITransport transport, string hostName)
        {
            _transport = transport;
            Players.Add(new LobbyPlayer { Id = 0, Name = LobbyPlayer.CleanName(hostName, "Host"), Team = 0 });
        }

        // ------------------------------------------------------------------ lobby

        private int FreeId()
        {
            for (int id = 1; id < 255; id++)
            {
                bool used = false;
                foreach (var p in Players) if (p.Id == id) { used = true; break; }
                if (!used) return id;
            }
            return -1;
        }

        public int CountOnTeam(int team, LobbyPlayer except = null)
        {
            int n = 0;
            foreach (var p in Players) if (p.Team == team && p != except) n++;
            return n;
        }

        /// <summary>Moves a player to a team if there is room on it.</summary>
        public void SetTeam(LobbyPlayer p, int team)
        {
            team &= 1;
            if (p.Team != team && CountOnTeam(team, p) < NetConfig.MaxPerTeam) p.Team = team;
        }

        private string UniqueName(string name, LobbyPlayer self)
        {
            string s = name;
            for (int k = 2; ; k++)
            {
                bool clash = false;
                foreach (var p in Players) if (p != self && string.Equals(p.Name, s, StringComparison.OrdinalIgnoreCase)) { clash = true; break; }
                if (!clash) return s;
                s = $"{name} {k}";
            }
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Call every frame (also while the match is paused or over): reads packets, drops the silent, sends.</summary>
        public void Poll(double now)
        {
            _now = now;
            _transport.Update(now);
            while (_transport.Receive(out int peerId, out byte[] data, out int length))
            {
                var r = new ByteReader(data, length);
                var type = (PacketType)r.U8();
                var peer = Find(peerId);
                switch (type)
                {
                    case PacketType.Discover: ReplyDiscover(peerId, peer); break;
                    case PacketType.Hello: OnHello(peerId, peer, ref r); break;
                    case PacketType.Input: if (peer != null) OnInput(peer, ref r); break;
                    case PacketType.Bye: if (peer != null) Remove(peer, "left"); break;
                }
            }

            for (int i = _peers.Count - 1; i >= 0; i--)
                if (now - _peers[i].LastHeard > NetConfig.Timeout) Remove(_peers[i], "lost connection");

            foreach (var p in _peers)
                if (now >= p.NextLobby) SendLobby(p);

            if (Match != null && _world != null && now >= _nextSnapshot)
            {
                _nextSnapshot = Math.Max(_nextSnapshot + NetConfig.SnapshotEvery / SimConfig.TickRate, now - 0.1);
                foreach (var p in _peers) if (p.Jet != null) SendSnapshot(p);
            }
        }

        private Peer Find(int peerId)
        {
            foreach (var p in _peers) if (p.PeerId == peerId) return p;
            return null;
        }

        private void ReplyDiscover(int peerId, Peer known)
        {
            _w.Reset();
            _w.U8((int)PacketType.DiscoverReply);
            _w.U16(NetConfig.ProtocolVersion);
            _w.Str(HostPlayer.Name);
            _w.U8(Players.Count);
            _w.U8(TeamSize);
            _w.Bool(Match != null);
            _transport.Send(peerId, _w.Buffer, _w.Length);
            if (known == null) _transport.Drop(peerId);
        }

        private void Reject(int peerId, string why)
        {
            _w.Reset();
            _w.U8((int)PacketType.Reject);
            _w.Str(why);
            _transport.Send(peerId, _w.Buffer, _w.Length);
            _transport.Drop(peerId);
        }

        private void OnHello(int peerId, Peer peer, ref ByteReader r)
        {
            int version = r.U16();
            string name = r.Str();
            int team = r.I8();
            var outer = MatchSetup.StoreOf(r.U8());
            var inner = MatchSetup.StoreOf(r.U8());
            if (!r.Ok) return;
            if (version != NetConfig.ProtocolVersion)
            {
                Reject(peerId, version < NetConfig.ProtocolVersion ? "The host has a newer version of the game" : "The host has an older version of the game");
                return;
            }
            if (peer == null)
            {
                int id = FreeId();
                if (Players.Count >= NetConfig.MaxPlayers || id < 0) { Reject(peerId, "The game is full"); return; }
                var lp = new LobbyPlayer { Id = id, Team = CountOnTeam(1) < CountOnTeam(0) ? 1 : 0 };
                lp.Name = UniqueName(LobbyPlayer.CleanName(name, "Player " + id), lp);
                if (CountOnTeam(lp.Team) >= NetConfig.MaxPerTeam) lp.Team ^= 1;
                Players.Add(lp);
                peer = new Peer { PeerId = peerId, Player = lp };
                _peers.Add(peer);
                Notices.Add($"{lp.Name} joined");
            }
            peer.LastHeard = _now;
            var p = peer.Player;
            if (Match == null || Match.SlotOf(p.Id) < 0)
            {
                // Choices only change between matches.
                string clean = UniqueName(LobbyPlayer.CleanName(name, p.Name), p);
                if (clean != p.Name) p.Name = clean;
                if (team == 0 || team == 1) SetTeam(p, team);
                p.Outer = outer;
                p.Inner = inner;
            }
            if (peer.NextLobby > _now + 0.05) peer.NextLobby = _now; // answer a join at once
        }

        private void OnInput(Peer p, ref ByteReader r)
        {
            p.LastHeard = _now;
            int matchId = r.U8();
            uint ackEvent = r.U32();
            uint newest = r.U32();
            int n = r.U8();
            if (Match == null || matchId != Match.MatchId || p.Jet == null) return;
            p.AckedMatch = matchId;
            if (ackEvent > p.AckEvent) p.AckEvent = ackEvent;
            n = Math.Min(n, Ring / 2);
            for (int i = 0; i < n; i++)
            {
                uint tick = newest - (uint)(n - 1 - i);
                var req = NetRequest.Read(ref r);
                if (!r.Ok) return;
                if (tick == 0 || (p.Started && tick < p.Expected)) continue;
                int k = (int)(tick % Ring);
                p.Requests[k] = req;
                p.TickOf[k] = tick;
                p.Has[k] = true;
            }
            if (n > 0)
            {
                // Start two ticks behind the newest, so a packet that comes a little late is still in time.
                if (!p.Started) { p.Started = true; p.Expected = newest > 2 ? newest - 2 : 1; p.Newest = newest; }
                if (newest > p.Newest) p.Newest = newest;
                // The client stopped for a while (a frozen window) and we guessed ahead of it: go back to where it is.
                if (p.Newest + NetConfig.InputRedundancy < p.Expected) p.Expected = p.Newest > 2 ? p.Newest - 2 : 1;
            }

            int orders = r.U8();
            for (int i = 0; i < orders; i++)
            {
                var o = NetOrder.Read(ref r);
                if (!r.Ok) return;
                if (!Seq.Newer(o.Seq, p.OrderApplied)) continue;
                p.OrderApplied = o.Seq;
                ApplyOrder(p, o);
            }
        }

        private void ApplyOrder(Peer p, NetOrder o)
        {
            if (_world == null) return;
            var a = _world.Get(o.AircraftId);
            var me = p.Jet;
            if (a == null || me == null || !a.Alive || a.Team != me.Team || (a != me && a.IsPlayer)) return;
            if (o.Order.Kind == OrderKind.MoveTo) a.Order = Order.MoveTo(o.Order.Point, o.Order.Point.Y);
            else if (o.Order.Kind == OrderKind.Follow)
            {
                var l = _world.Get(o.Order.LeaderId);
                if (l != null && l.Team == a.Team && l != a && !OrderPilot.WouldCycle(_world, a, l.Id, out _)) a.Order = Order.Follow(l.Id);
            }
            else a.Order = default;
        }

        private void Remove(Peer p, string why)
        {
            _peers.Remove(p);
            Players.Remove(p.Player);
            _transport.Drop(p.PeerId);
            Notices.Add($"{p.Player.Name} {why}");
            if (p.Jet != null && p.Jet.Alive)
            {
                // A bot takes the seat, so the match goes on with the same numbers.
                p.Jet.Pilot = new BotBrain(p.Jet.Id * 7919 + (int)_tick);
                p.Jet.IsPlayer = false;
            }
        }

        // ------------------------------------------------------------------ match

        /// <summary>The match the lobby would launch now: seats for everyone, bots for the rest, a plan for a team of bots.</summary>
        public MatchStart CreateMatch(int seed)
        {
            int size = TeamSize;
            for (int t = 0; t < 2; t++) size = Math.Max(size, CountOnTeam(t));
            size = Math.Clamp(size, 1, NetConfig.MaxPerTeam);
            _matchCounter = (_matchCounter + 1) & 255;
            var s = new MatchStart { MatchId = _matchCounter, Seed = seed, TeamSize = size, Tuning = Tuning.ExportShared() };
            var pick = new SimRandom(seed ^ 0x5bd1e995);
            for (int t = 0; t < 2; t++)
            {
                int k = 0;
                var onTeam = Players.FindAll(p => p.Team == t);
                onTeam.Sort((a, b) => a.Id.CompareTo(b.Id));
                foreach (var p in onTeam)
                    s.Humans.Add(new MatchHuman { PlayerId = p.Id, Slot = t * size + k++, Name = p.Name, Outer = p.Outer, Inner = p.Inner });
                s.Plan[t] = onTeam.Count > 0 ? -1 : (int)(pick.NextUInt() % (uint)Plans.All.Count);
            }
            return s;
        }

        /// <summary>The game built <paramref name="world"/> from <paramref name="s"/> (with <see cref="MatchSetup.Create"/>): hand the remote seats to the network.</summary>
        public void BeginMatch(World world, MatchStart s)
        {
            Match = s;
            _world = world;
            _tick = 0;
            _nextSnapshot = _now;
            foreach (var p in _peers)
            {
                p.ResetMatch();
                p.AckEvent = _nextEventSeq - 1;
                var a = world.Get(s.SlotOf(p.Player.Id));
                if (a == null) continue;
                p.Jet = a;
                p.Pilot = a.Pilot as PlayerPilot ?? new PlayerPilot();
                p.Pilot.FollowOrder = true; // flies its map order until the first stick arrives
                a.Pilot = p.Pilot;
                p.NextLobby = _now; // tell them now
            }
        }

        /// <summary>Back to the lobby.</summary>
        public void EndMatch()
        {
            Match = null;
            _world = null;
            foreach (var p in _peers) { p.ResetMatch(); p.NextLobby = _now; }
        }

        /// <summary>Before each <see cref="World.Tick"/>: each remote jet gets its player's next tick of stick.</summary>
        public void BeforeTick()
        {
            foreach (var p in _peers)
            {
                if (p.Jet == null || !p.Started || !p.Jet.Alive || !(p.Jet.Pilot is PlayerPilot)) continue;
                if (p.Newest >= p.Expected && p.Newest - p.Expected >= NetConfig.MaxInputBuffer) p.Expected = p.Newest - 2; // ran ahead: catch up
                int k = (int)(p.Expected % Ring);
                NetRequest req;
                if (p.Has[k] && p.TickOf[k] == p.Expected)
                {
                    req = p.Requests[k];
                    p.Has[k] = false;
                    p.Last = req;
                }
                else
                {
                    req = p.Last; // late or lost: guess they held the stick still
                    req.Missile = false;
                }
                p.LastProcessed = p.Expected++;
                req.ApplyTo(p.Pilot);
            }
        }

        /// <summary>After each <see cref="World.Tick"/>, before the game clears <see cref="World.Events"/>.</summary>
        public void AfterTick()
        {
            _tick++;
            if (_world == null) return;
            foreach (var e in _world.Events) _events.Add(new LoggedEvent { Seq = _nextEventSeq++, Event = e });
            if (_events.Count > 2048) _events.RemoveRange(0, _events.Count - 1024);
        }

        // ------------------------------------------------------------------ sending

        private void SendLobby(Peer p)
        {
            p.NextLobby = _now + 1.0 / NetConfig.LobbyRate;
            _w.Reset();
            _w.U8((int)PacketType.Lobby);
            _w.U16(NetConfig.ProtocolVersion);
            _w.U8(p.Player.Id);
            _w.U8(TeamSize);
            _w.Bool(Match != null);
            _w.Str(HostPlayer.Name);
            _w.U8(Players.Count);
            foreach (var lp in Players) lp.Write(_w);
            bool start = Match != null && p.AckedMatch != Match.MatchId;
            _w.Bool(start);
            if (start) Match.Write(_w);
            _transport.Send(p.PeerId, _w.Buffer, _w.Length);
        }

        [Flags]
        internal enum JetFlags : byte { Alive = 1, Firing = 2, Overheated = 4, InRange = 8, Person = 16 }

        private void SendSnapshot(Peer p)
        {
            var w = _world;
            _w.Reset();
            _w.U8((int)PacketType.Snapshot);
            _w.U8(Match.MatchId);
            _w.U32(_tick);
            _w.F32(w.Time);
            _w.U8((int)w.State);
            _w.I8(w.Winner);
            _w.U32(p.Started ? p.LastProcessed : 0);
            _w.U16(p.OrderApplied);

            _w.U8(w.Aircraft.Count);
            foreach (var a in w.Aircraft)
            {
                var b = a.Body;
                var f = (a.Alive ? JetFlags.Alive : 0) | (a.Input.FireGun && !a.GunOverheated ? JetFlags.Firing : 0) |
                        (a.GunOverheated ? JetFlags.Overheated : 0) | (a.LockInRange ? JetFlags.InRange : 0) | (a.IsPlayer ? JetFlags.Person : 0);
                _w.U8(a.Id);
                _w.U8((int)f);
                _w.Vec3(b.Position);
                _w.Quat(b.Rotation);
                _w.Vec3(b.Velocity);
                _w.Small(b.Elevator, 0.6f);
                _w.Small(b.Aileron, 0.6f);
                _w.Small(b.Rudder, 0.6f);
                _w.Unit(b.Power, 2f);
                _w.U16((int)MathF.Round(Math.Max(b.Fuel, 0f)));
                _w.Small(b.Alpha, 1f);
                _w.I16((int)MathF.Round(b.G * 500f));
                _w.Unit(b.Buffet, 1f);
                _w.I16((int)MathF.Round(a.Health * 10f));
                _w.U8(a.Missiles);
                _w.U8(a.Flares);
                _w.I8(a.LockTargetId);
                _w.Unit(a.LockProgress, 1f);
                _w.Unit(a.GunHeat, 1f);
                _w.U8(a.Kills);
                _w.Unit(a.OutOfBoundsTime, SimConfig.OutOfBoundsKillTime);
                NetOrder.WriteOrder(_w, a.Order);
            }

            // Your own jet: the whole physics state, so the client can replay from it exactly.
            bool own = p.Jet != null && p.Jet.Alive;
            _w.Bool(own);
            if (own)
            {
                var s = p.Jet.Body.Capture();
                _w.Vec3(s.Position); _w.Vec3(s.Velocity); _w.Vec3(s.Rates);
                _w.F32(s.Rotation.X); _w.F32(s.Rotation.Y); _w.F32(s.Rotation.Z); _w.F32(s.Rotation.W);
                _w.F32(s.Elevator); _w.F32(s.Aileron); _w.F32(s.Rudder); _w.F32(s.Power); _w.F32(s.Fuel);
                _w.F32(s.Input.Pitch); _w.F32(s.Input.Roll); _w.F32(s.Input.Yaw); _w.F32(s.Input.Throttle);
                _w.F32(s.Pitch); _w.F32(s.Roll); _w.F32(s.Slip); _w.F32(s.RollCmd); _w.F32(s.BetaRef); _w.F32(s.BetaRefRate);
                _w.F32(s.Alpha); _w.F32(s.Beta); _w.F32(s.G); _w.F32(s.Mach); _w.F32(s.Buffet); _w.F32(s.RequestedG); _w.F32(s.TurnRate);
                _w.F32(p.Jet.Health);
                _w.F32(p.Jet.GunHeat); _w.F32(p.Jet.GunCooldown); _w.F32(p.Jet.MissileCooldown); _w.F32(p.Jet.FlareCooldown);
                _w.F32(p.Jet.LockProgress);
            }

            int nm = Math.Min(w.Missiles.Count, 64);
            _w.U8(nm);
            for (int i = 0; i < nm; i++)
            {
                var m = w.Missiles[i];
                _w.I32(m.Id);
                _w.U8(m.ShooterId);
                _w.U8(m.TargetId);
                _w.U8((int)m.Track);
                _w.I32(m.TrackId);
                _w.Vec3(m.Position);
                _w.Vec3(m.Velocity);
                _w.F32(m.Age);
                _w.Bool(m.Detected);
            }

            int nf = Math.Min(w.Flares.Count, 96);
            _w.U8(nf);
            for (int i = 0; i < nf; i++)
            {
                var fl = w.Flares[i];
                _w.I32(fl.Id);
                _w.U8(fl.OwnerId);
                _w.Vec3(fl.Position);
                _w.Vec3(fl.Velocity);
                _w.Unit(fl.Age, 10f);
            }

            // Ground-radar blips this player's team has on the enemy.
            int team = p.Jet != null ? p.Jet.Team : 0;
            var blips = w.Sweep[team];
            _w.U8(blips.Count);
            foreach (var kv in blips)
            {
                _w.U8(kv.Key);
                _w.F32(kv.Value.Position.X);
                _w.F32(kv.Value.Position.Z);
                _w.Small(kv.Value.Heading.X, 1f);
                _w.Small(kv.Value.Heading.Z, 1f);
                _w.F32(kv.Value.Time);
            }

            // Events the client hasn't confirmed, oldest first.
            int first = 0;
            while (first < _events.Count && _events[first].Seq <= p.AckEvent) first++;
            int ne = Math.Min(_events.Count - first, NetConfig.MaxEventsPerSnapshot);
            _w.U32(ne > 0 ? _events[first].Seq : 0);
            _w.U8(ne);
            for (int i = 0; i < ne; i++)
            {
                var e = _events[first + i].Event;
                _w.U8((int)e.Type);
                _w.F32(e.Time);
                _w.I8(e.ActorId);
                _w.I8(e.TargetId);
                _w.Vec3(e.Position);
                _w.Str(e.Text);
            }

            LastSnapshotBytes = _w.Length;
            _transport.Send(p.PeerId, _w.Buffer, _w.Length);
        }

        /// <summary>Tells everyone the host has gone, then closes the socket.</summary>
        public void Dispose()
        {
            _w.Reset();
            _w.U8((int)PacketType.Closed);
            for (int k = 0; k < 3; k++) foreach (var p in _peers) _transport.Send(p.PeerId, _w.Buffer, _w.Length);
            _transport.Update(double.MaxValue); // flush anything a lag wrapper is holding
            _transport.Dispose();
        }
    }
}
