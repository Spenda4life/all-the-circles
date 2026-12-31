using System;
using System.Collections.Generic;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The host's side of online play (docs/network.md). It keeps the lobby; during a match each remote player's jet is flown
    /// by a <see cref="RemotePilot"/> fed with the inputs that arrive, and every client gets a <see cref="Snapshot"/> each
    /// <see cref="SimConfig.SnapshotInterval"/> ticks, wrapped with the events it hasn't confirmed. The match itself
    /// is the ordinary <see cref="World"/>, ticked by the game as offline, with a <see cref="PoseHistory"/> so gun rounds are
    /// hit-tested where their shooter saw the target. Engine-free: a headless server could run this as is.
    /// </summary>
    public sealed class OnlineHost : IDisposable
    {
        private const int SeenRing = 64;

        private sealed class Peer
        {
            public int PeerId;
            public LobbyPlayer Player;
            /// <summary>The install's seat key (docs/network.md, "A friend who drops out"); 0: none, so no rejoin.</summary>
            public ulong Token;
            public double LastHeard, NextLobby;
            public int AckedMatch = -1;  // the last match id this client has said it is flying
            // match
            public Aircraft Jet;
            public RemotePilot Pilot;
            public readonly List<InputMessage> Arrived = new List<InputMessage>();
            public InputMessage? Late; // the newest since the last tick that missed its slot
            public readonly int[] Seen = new int[SeenRing];
            public uint AckEvent;
            // for the net log (issue #94): this session's counts and sizes
            public int InputsTaken, LastSnapshotBytes, MaxSnapshotBytes, LeftOut;
            // the replay (issue #139): chunks asked for and not yet sent, a status owed, this peer's share of the rate
            public readonly List<int> ReplayQueue = new List<int>();
            public int ReplayMatch = -1, ReplayStatus = -1, ReplayChunksSent;
            public double ReplayCredit;
            /// <summary>When each chunk of the offered replay last went to this peer (made at its first ask).</summary>
            public double[] ReplaySentAt;

            public void ResetMatch()
            {
                Jet = null;
                Pilot = null;
                Arrived.Clear();
                Late = null;
                for (int i = 0; i < SeenRing; i++) Seen[i] = -1;
            }

            /// <summary>True the first time a tick's input turns up (each packet repeats a couple of older ones).</summary>
            public bool FirstSight(int tick)
            {
                int k = (int)((uint)tick % SeenRing);
                if (Seen[k] == tick) return false;
                Seen[k] = tick;
                return true;
            }
        }

        /// <summary>A seated player who dropped out of the running match, kept until it ends so their token can take the seat back.</summary>
        private sealed class Departed { public ulong Token; public LobbyPlayer Player; public int Slot; }

        /// <summary>An event as sent. A flare pair carries the pair as it was at the end of <see cref="FlareTick"/>, so a client can fly it.</summary>
        private struct LoggedEvent { public uint Seq; public SimEvent Event; public string Cause; public int FlareTick; public Flare[] Flares; }

        private readonly ITransport _transport;
        private readonly ByteWriter _w = new ByteWriter();
        private readonly List<Peer> _peers = new List<Peer>();
        private readonly List<LoggedEvent> _events = new List<LoggedEvent>();
        private readonly List<Departed> _departed = new List<Departed>();
        /// <summary>By jet: the tick of its last gun hit on a ground target that went out as an event (<see cref="NetConfig.GroundHitTicks"/>).</summary>
        private readonly Dictionary<int, int> _groundHits = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _acks = new Dictionary<int, int>();
        private readonly List<InputMessage> _inputs = new List<InputMessage>(NetConfig.MaxInputsPerPacket);
        private uint _nextEventSeq = 1;
        private double _now, _nextResend;
        private int _matchCounter;
        private World _world;
        private Snapshot _lastSnapshot;
        private long _snapshotBytes;
        private int _snapshotsSent;
        // The replay offered to clients (issue #139): the match it is of, whether the game has said (the file may be null:
        // not recorded), and the rate's credit.
        private byte[] _replayFile;
        private ulong _replayHash;
        private int _replayMatch = -1, _replayTurn;
        private double _replayCredit, _replayClock = -1;
        // The host's debrief, sent to everyone (DebriefSync): null until the host first opens one for the offered replay.
        private DebriefSync _debrief;
        private double _nextDebrief;

        /// <summary>Everyone in the lobby, the host first.</summary>
        public readonly List<LobbyPlayer> Players = new List<LobbyPlayer>();
        public LobbyPlayer HostPlayer => Players[0];
        /// <summary>Jets a side the host asked for; raised if more people are on one team.</summary>
        public int TeamSize = 4;
        /// <summary>Jets in a free-for-all, raised to one each if more people are here; 0: a team match, on the teams picked.</summary>
        public int FreeForAll;
        /// <summary>A team match is attack and defend, over an airfield. A free-for-all has no airfield, whatever this says.</summary>
        public bool Airfield;
        /// <summary>How good the bots are, for everyone: an index in <see cref="BotLevels.All"/>.</summary>
        public int Level = BotLevels.Default;
        /// <summary>The match being played, or null in the lobby.</summary>
        public MatchStart Match { get; private set; }
        /// <summary>Where the jets were, for lag compensation. Set for the match.</summary>
        public PoseHistory History { get; private set; }
        /// <summary>Things worth telling the host ("Sam joined"). The game takes them.</summary>
        public readonly List<string> Notices = new List<string>();
        public int LastPacketBytes { get; private set; }
        /// <summary>The largest snapshot envelope sent this session, and the mean (bytes of UDP payload).</summary>
        public int MaxPacketBytes { get; private set; }
        public float MeanPacketBytes => _snapshotsSent > 0 ? (float)_snapshotBytes / _snapshotsSent : 0f;
        /// <summary>Missiles and rounds left out of snapshots for want of room, this session.</summary>
        public int LeftOut { get; private set; }
        /// <summary>Packets not sent because they were over <see cref="NetConfig.MaxDatagram"/> (none, by design).</summary>
        public int Oversized { get; private set; }
        public int RemoteCount => _peers.Count;
        /// <summary>Datagrams dropped as broken or unwanted this session (docs/network.md, "Packets the host doesn't trust").</summary>
        public int Dropped { get; private set; }
        /// <summary>Datagrams whose handling threw (a bug: the tests require none). The packet is dropped and the host goes on.</summary>
        public int Faults { get; private set; }
        /// <summary>Replay chunks sent to clients this session, and their bytes (issue #139).</summary>
        public int ReplayChunksSent { get; private set; }
        public long ReplayBytesSent { get; private set; }
        /// <summary>When a client last asked for the replay (the game's clock; -inf: never), so a --quit run waits for it.</summary>
        public double LastReplayAsk { get; private set; } = double.NegativeInfinity;
        /// <summary>
        /// Joins, drops, returns and bot takeovers as one line each, for the host's net log (<see cref="HostNetLog"/>, which
        /// takes them). Unlike <see cref="Notices"/> they name the seat.
        /// </summary>
        public readonly List<string> LogEvents = new List<string>();
        /// <summary>
        /// The running match's changes of who flies a seat (drops, bot takeovers, rejoins, flying again), each at the world's
        /// tick (issue #152), for the replay (<see cref="ReplayRecorder.Finish"/>). A new list when a match begins, so whoever
        /// holds the last one keeps it whole; never cleared by a reader. Lobby joins and seatless drops are not in it.
        /// </summary>
        public List<SessionRecord> SessionEvents { get; private set; } = new List<SessionRecord>();
        /// <summary>This copy's build, which every friend must match (issue #128). Tests set another.</summary>
        public BuildId Build = BuildInfo.Current;
        /// <summary>The label of a newer build a refused friend was on: the host is behind and should update (null: none seen).</summary>
        public string NewerBuildSeen { get; private set; }
        /// <summary>Who has had their "Refused" line: each refused player once, however many hellos they repeat.</summary>
        private readonly HashSet<string> _refusedNoted = new HashSet<string>();
        private const int MaxRefusedNoted = 64;

        /// <summary>What the host can measure of one remote player (<see cref="PeerStatuses"/>).</summary>
        public struct PeerStatus
        {
            public int PlayerId;
            public string Name;
            /// <summary>Their jet's id, or -1 when not seated in the running match.</summary>
            public int Seat;
            public double SecondsSinceHeard;
            /// <summary>Inputs that arrived in time and were new (each tick's once), this session.</summary>
            public int InputsTaken;
            /// <summary>The seat's <see cref="RemotePilot.Delay"/> in ticks (-1: no input yet) and its <see cref="RemotePilot.StoodIn"/>.</summary>
            public int Delay, StoodIn;
            public int LastSnapshotBytes, MaxSnapshotBytes, LeftOut;
        }

        /// <summary>Every remote player's figures, in join order.</summary>
        public void PeerStatuses(List<PeerStatus> into)
        {
            into.Clear();
            foreach (var p in _peers)
                into.Add(new PeerStatus
                {
                    PlayerId = p.Player.Id, Name = p.Player.Name, Seat = p.Jet?.Id ?? -1, SecondsSinceHeard = _now - p.LastHeard,
                    InputsTaken = p.InputsTaken, Delay = p.Pilot?.Delay ?? -1, StoodIn = p.Pilot?.StoodIn ?? 0,
                    LastSnapshotBytes = p.LastSnapshotBytes, MaxSnapshotBytes = p.MaxSnapshotBytes, LeftOut = p.LeftOut,
                });
        }

        public OnlineHost(ITransport transport, string hostName)
        {
            _transport = transport;
            Players.Add(new LobbyPlayer { Id = 0, Name = LobbyPlayer.CleanName(hostName, "Host"), Team = 0 });
        }

        // ------------------------------------------------------------------ lobby

        /// <summary>A free lobby id. While a match runs, the ids seated in it stay reserved for players who may come back.</summary>
        private int FreeId()
        {
            for (int id = 1; id < 255; id++)
                if (!Players.Exists(p => p.Id == id) && (Match == null || Match.SlotOf(id) < 0)) return id;
            return -1;
        }

        /// <summary>Players on a team, counting those who dropped out of the running match (their seat waits for them).</summary>
        public int CountOnTeam(int team, LobbyPlayer except = null)
        {
            int n = 0;
            foreach (var p in Players) if (p.Team == team && p != except) n++;
            foreach (var d in _departed) if (d.Player.Team == team && d.Player != except) n++;
            return n;
        }

        /// <summary>Everyone in the game: the lobby and those who may come back to the running match.</summary>
        private int PlayerCount => Players.Count + _departed.Count;

        /// <summary>Moves a player to a team if there is room on it.</summary>
        public void SetTeam(LobbyPlayer p, int team)
        {
            team &= 1;
            if (p.Team != team && CountOnTeam(team, p) < NetConfig.MaxPerTeam) p.Team = team;
        }

        private string UniqueName(string name, LobbyPlayer self)
        {
            string s = name;
            for (int k = 2; Players.Exists(p => p != self && string.Equals(p.Name, s, StringComparison.OrdinalIgnoreCase))
                || _departed.Exists(d => d.Player != self && string.Equals(d.Player.Name, s, StringComparison.OrdinalIgnoreCase)); k++) s = $"{name} {k}";
            return s;
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Call every frame (also while the match is over): reads packets, drops the silent, sends the lobby.</summary>
        public void Poll(double now)
        {
            _now = now;
            _transport.Update(now);
            for (int k = 0; k < NetConfig.MaxPacketsPerPoll && _transport.Receive(out int peerId, out byte[] data, out int length); k++)
            {
                var peer = _peers.Find(p => p.PeerId == peerId);
                bool taken;
                try { taken = Handle(peerId, peer, data, length); }
                catch (Exception) { Faults++; taken = false; }
                if (!taken) Dropped++;
                // An address that didn't join keeps nothing here, and the transport forgets it too.
                if (peer == null && !_peers.Exists(p => p.PeerId == peerId)) _transport.Drop(peerId);
            }

            for (int i = _peers.Count - 1; i >= 0; i--)
                if (now - _peers[i].LastHeard > NetConfig.Timeout) Remove(_peers[i], "lost connection");

            foreach (var p in _peers)
                if (now >= p.NextLobby) SendLobby(p);

            SendReplay(now);
            SendDebrief(now);

            // Once the match is over the world stops ticking: keep repeating the last snapshot so the final events get through.
            if (_world != null && _world.State != MatchState.Running && _lastSnapshot != null && now >= _nextResend)
            {
                _nextResend = now + 0.1;
                foreach (var p in _peers) if (p.Jet != null) SendSnapshot(p, _lastSnapshot);
            }
        }

        /// <summary>
        /// One datagram from <paramref name="peerId"/> (<paramref name="peer"/> if it joined). False if it was dropped: broken,
        /// of no known type, or something only a joined player may send. Nothing in a packet can name another player: the
        /// address it came from decides whose it is.
        /// </summary>
        private bool Handle(int peerId, Peer peer, byte[] data, int length)
        {
            var r = new ByteReader(data, length);
            var type = (PacketType)r.U8();
            if (!r.Ok) return false;
            switch (type)
            {
                case PacketType.Discover:
                    r.U16(); // the asker's version: the finder shows only games it can join
                    if (!r.Ok) return false;
                    ReplyDiscover(peerId, peer);
                    return true;
                case PacketType.Hello: return OnHello(peerId, peer, ref r);
                case PacketType.Input: return peer != null && OnInput(peer, ref r);
                case PacketType.ReplayAsk: return peer != null && OnReplayAsk(peer, ref r);
                case PacketType.Bye:
                    if (peer == null) return false;
                    Remove(peer, "left");
                    return true;
                default: return false;
            }
        }

        private void ReplyDiscover(int peerId, Peer known)
        {
            _w.Reset();
            _w.U8((int)PacketType.DiscoverReply);
            _w.U16(NetConfig.ProtocolVersion);
            Build.Write(_w); // the frozen prefix (protocol 7 on): any later finder can still say which build this is
            _w.Str(HostPlayer.Name);
            _w.U8(Players.Count);
            _w.U8(TeamSize);
            _w.U8(FreeForAll);
            _w.Bool(Airfield && FreeForAll == 0);
            _w.Bool(Match != null);
            Send(peerId);
            if (known == null) _transport.Drop(peerId);
        }

        /// <summary>
        /// Turns an address away. The reason comes first (all an older client reads), then the host's build, the frozen prefix
        /// from protocol 7 on, so a later client can say which build the host is on.
        /// </summary>
        private void Reject(int peerId, string why)
        {
            _w.Reset();
            _w.U8((int)PacketType.Reject);
            _w.Str(why);
            Build.Write(_w);
            Send(peerId);
            _transport.Drop(peerId);
        }

        private bool OnHello(int peerId, Peer peer, ref ByteReader r)
        {
            int version = r.U16();
            if (!r.Ok) return false;
            if (version != NetConfig.ProtocolVersion)
            {
                if (peer != null) return false; // a player who joined can't change version: a broken packet
                // A later build's hello starts with its build (the frozen prefix): name it. An older one's is never read as one.
                if (version > NetConfig.ProtocolVersion && version >= NetConfig.BuildPrefixSince)
                {
                    var later = BuildId.Read(ref r);
                    if (r.Ok) { Reject(peerId, SameBuild.ShortReason(Build, later)); NoteRefusal("", 0, later); return true; }
                }
                Reject(peerId, version < NetConfig.ProtocolVersion ? "The host has a newer version of the game. Get it: " + UpdateCheck.ReleasesUrl : "The host has an older version of the game");
                return true;
            }
            var build = BuildId.Read(ref r);
            string name = r.Str();
            int team = r.I8();
            var jet = AircraftDefs.TypeOf(r.U8());
            ulong token = r.U64();
            if (!r.Ok) return false;
            if (build != Build)
            {
                // Same build only (issue #128): a different build predicts its jet with other flight code than the host flies.
                if (peer != null) return false; // a player who joined can't change build: a broken packet
                Reject(peerId, SameBuild.ShortReason(Build, build));
                NoteRefusal(name, token, build);
                return true;
            }
            if (peer == null)
            {
                if (Match != null && token != 0)
                {
                    // Its seat is still held by a live peer (the same player on a new address, most likely): nothing until
                    // that peer times out, and the next hello takes the seat back.
                    if (_peers.Exists(q => q.Token == token && q.Jet != null)) return true;
                    int d = _departed.FindIndex(x => x.Token == token);
                    if (d >= 0) { Rejoin(peerId, _departed[d]); _departed.RemoveAt(d); return true; }
                }
                int id = FreeId();
                if (PlayerCount >= NetConfig.MaxPlayers || id < 0) { Reject(peerId, "The game is full"); return true; }
                var lp = new LobbyPlayer { Id = id, Team = CountOnTeam(1) < CountOnTeam(0) ? 1 : 0 };
                lp.Name = UniqueName(LobbyPlayer.CleanName(name, "Player " + id), lp);
                if (CountOnTeam(lp.Team) >= NetConfig.MaxPerTeam) lp.Team ^= 1;
                Players.Add(lp);
                // A token someone here already holds is no key: this player plays but can't rejoin.
                bool held = token == 0 || _peers.Exists(q => q.Token == token) || _departed.Exists(x => x.Token == token);
                peer = new Peer { PeerId = peerId, Player = lp, Token = held ? 0 : token };
                peer.ResetMatch();
                _peers.Add(peer);
                Notices.Add($"{lp.Name} joined");
                LogEvents.Add($"join: {lp.Name} (player {lp.Id}, team {lp.Team})");
            }
            peer.LastHeard = _now;
            // A player with a seat who says hello isn't flying (only the lobby says hello): send the start again.
            if (Match != null && peer.Jet != null)
            {
                // It was flying and isn't now (it lost us for a while): it starts the match over from scratch, so the seat's
                // pilot does too (a fresh client counts its shots from zero) and only new events go out.
                if (peer.AckedMatch == Match.MatchId) Reseat(peer, peer.Player.Id);
                peer.AckedMatch = -1;
            }
            var p = peer.Player;
            if (Match == null || Match.SlotOf(p.Id) < 0)
            {
                // Choices only change between matches.
                p.Name = UniqueName(LobbyPlayer.CleanName(name, p.Name), p);
                if (team == 0 || team == 1) SetTeam(p, team);
                p.Jet = jet;
            }
            if (peer.NextLobby > _now + 0.05) peer.NextLobby = _now; // answer a join at once
            return true;
        }

        /// <summary>
        /// The host's line for a friend refused for their build: once per friend (their seat key, else name and build),
        /// however many hellos arrive before they give up. A newer build marks the host as the one behind.
        /// </summary>
        private void NoteRefusal(string name, ulong token, BuildId friend)
        {
            string clean = LobbyPlayer.CleanName(name, "A friend");
            if (BuildId.Newer(Build, friend) < 0) NewerBuildSeen = friend.Label;
            string key = token != 0 ? token.ToString("x16") : clean + "|" + friend.Label;
            if (_refusedNoted.Count >= MaxRefusedNoted || !_refusedNoted.Add(key)) return;
            Notices.Add(SameBuild.HostNotice(clean, Build, friend));
            LogEvents.Add($"refused: {clean} on {friend.Label} (host {Build.Label})");
        }

        /// <summary>
        /// A joined player's inputs and event ack. The whole packet is read and checked before any of it is used:
        /// a broken one changes nothing. Everything in it is for the sender's own jet.
        /// </summary>
        private bool OnInput(Peer p, ref ByteReader r)
        {
            int matchId = r.U8();
            uint ackEvent = r.U32();
            int n = r.U8();
            if (!r.Ok || n > NetConfig.MaxInputsPerPacket) return false;
            _inputs.Clear();
            for (int i = 0; i < n; i++)
            {
                int len = r.U8();
                var bytes = r.Bytes(len);
                if (!r.Ok || len != InputMessage.Size) return false;
                _inputs.Add(InputMessage.FromBytes(bytes));
            }
            if (!r.Ok || r.Remaining != 0) return false;

            p.LastHeard = _now;
            if (Match == null || p.Jet == null) return true; // not flying
            if (matchId != Match.MatchId)
            {
                // A late one from the last match, or a client flying something else: the lobby packets carry the start again.
                p.AckedMatch = -1;
                return true;
            }
            p.AckedMatch = matchId;
            if (!p.Jet.IsPlayer)
            {
                // Back after a drop: the player flies the seat again from here (a dead jet they spectate).
                p.Jet.IsPlayer = true;
                if (p.Jet.Alive || _world.ComesBack(p.Jet)) p.Jet.Pilot = p.Pilot;
                LogEvents.Add($"flying: {p.Player.Name} flies seat {p.Jet.Id} again");
                RecordSeat(SessionEventKind.FlyingAgain, p.Jet.Id, p.Player.Name);
            }
            // Nobody can confirm an event that hasn't been sent yet (a broken ack would cost the client its events).
            if (ackEvent > p.AckEvent && ackEvent < _nextEventSeq) p.AckEvent = ackEvent;
            int now = _world.Ticks;
            foreach (var input in _inputs)
            {
                var m = input;
                if (!float.IsFinite(m.Input.Pitch) || !float.IsFinite(m.Input.Roll) || !float.IsFinite(m.Input.Throttle) || !float.IsFinite(m.ViewLag)) continue;
                // Client ticks start at a snapshot's tick, so never below 0; one far ahead of the host could never be flown.
                if (m.Tick < 0 || m.Tick > now + NetConfig.MaxInputLead) continue;
                m.Input.Pitch = Math.Clamp(m.Input.Pitch, -1f, 1f);
                m.Input.Roll = Math.Clamp(m.Input.Roll, -1f, 1f);
                m.Input.Throttle = Math.Clamp(m.Input.Throttle, Flight.PilotInput.SlowDown, 1f);
                // Below 0 when the client's clock has fallen behind ours: the pilot's delay then counts that time too.
                m.ViewLag = Math.Clamp(m.ViewLag, -NetConfig.MaxInputLead, SimConfig.MaxRewind / SimConfig.Dt);
                m.AircraftId = p.Jet.Id; // a client flies its own jet and no other
                // A repeat of an input we have, or a straggler, would only make the pilot think the link got slower. But when
                // only late ones come, they are all there is to fly on: the pilot gets the newest (RemotePilot.OfferLate).
                if (!p.FirstSight(m.Tick)) continue;
                if (p.Pilot.Delay >= 0 && m.Tick < p.Pilot.AppliedTick)
                {
                    if (p.Late is not InputMessage late || m.Tick > late.Tick) p.Late = m;
                    continue;
                }
                if (p.Arrived.Count >= NetConfig.MaxArrivedInputs) break;
                p.Arrived.Add(m);
                p.InputsTaken++;
            }

            return true;
        }

        private void Remove(Peer p, string why)
        {
            _peers.Remove(p);
            Players.Remove(p.Player);
            _transport.Drop(p.PeerId);
            Notices.Add($"{p.Player.Name} {why}");
            if (p.Jet == null) { LogEvents.Add($"drop: {p.Player.Name} {why}"); return; }
            // The seat waits for its token until the match ends (one record a seat).
            if (Match != null && p.Token != 0)
            {
                int slot = p.Jet.Id;
                _departed.RemoveAll(d => d.Slot == slot);
                _departed.Add(new Departed { Token = p.Token, Player = p.Player, Slot = slot });
            }
            p.Jet.IsPlayer = false; // clients see the change and say so
            bool flies = p.Jet.Alive || _world != null && _world.ComesBack(p.Jet);
            if (flies)
            {
                // A bot takes the seat, so the match goes on with the same numbers.
                p.Jet.Pilot = new BotBrain(p.Jet.Id * 7919 + (_world?.Ticks ?? 0)) { Level = BotLevels.All[Match?.Level ?? Level] };
                p.Jet.ViewDelay = 0f;
                p.Jet.PilotView = PilotView.None;
            }
            LogEvents.Add($"drop: {p.Player.Name} {why}; " + (flies ? $"a bot flies seat {p.Jet.Id}" : $"seat {p.Jet.Id} was already down"));
            RecordSeat(SessionEventKind.Drop, p.Jet.Id, p.Player.Name, flies);
        }

        /// <summary>
        /// A player who dropped out comes back on <paramref name="peerId"/>: the same lobby player, id, name and team, on a new
        /// peer, and their seat as <see cref="BeginMatch"/> gives it. A live jet is theirs again from where the bot left it; a
        /// dead one they spectate. They get the start, then snapshots, and no event from before.
        /// </summary>
        private void Rejoin(int peerId, Departed d)
        {
            Players.Add(d.Player);
            var peer = new Peer { PeerId = peerId, Player = d.Player, Token = d.Token, LastHeard = _now };
            _peers.Add(peer);
            Reseat(peer, d.Player.Id);
            peer.AckedMatch = -1;
            peer.NextLobby = _now;
            Notices.Add($"{d.Player.Name} is back");
            LogEvents.Add($"rejoin: {d.Player.Name} is back for seat {d.Slot}");
            RecordSeat(SessionEventKind.Rejoin, d.Slot, d.Player.Name);
        }

        /// <summary>
        /// Gives <paramref name="p"/> its seat in the running match afresh, as at the start of a match. A bot flies a live jet
        /// until the player's first input of the match arrives (<see cref="OnInput"/> then hands it over), so a slow return
        /// isn't a jet flying a stale or empty stick.
        /// </summary>
        private void Reseat(Peer p, int playerId)
        {
            p.ResetMatch();
            p.AckEvent = _nextEventSeq - 1;
            var a = _world?.Get(Match.SlotOf(playerId));
            if (a == null) return;
            p.Jet = a;
            p.Pilot = new RemotePilot();
            a.IsPlayer = false;
            if ((a.Alive || _world.ComesBack(a)) && !(a.Pilot is BotBrain))
            {
                a.Pilot = new BotBrain(a.Id * 7919 + _world.Ticks) { Level = BotLevels.All[Match.Level] };
                a.ViewDelay = 0f;
                a.PilotView = PilotView.None;
                LogEvents.Add($"takeover: a bot flies seat {a.Id} until {p.Player.Name}'s first input");
                RecordSeat(SessionEventKind.BotTakeover, a.Id, p.Player.Name);
            }
        }

        /// <summary>A change of who flies a seat, at the tick the world has flown (none outside a match).</summary>
        private void RecordSeat(SessionEventKind kind, int seat, string name, bool botFlies = false)
        {
            if (_world == null) return;
            SessionEvents.Add(new SessionRecord { Tick = _world.Ticks, Kind = kind, Seat = seat, Name = name, BotFlies = botFlies });
        }

        // ------------------------------------------------------------------ match

        /// <summary>The match the lobby would launch now: seats for everyone, bots for the rest, a plan for a team of bots.</summary>
        public MatchStart CreateMatch(int seed)
        {
            int size = TeamSize;
            for (int t = 0; t < 2; t++) size = Math.Max(size, CountOnTeam(t));
            size = Math.Clamp(size, 1, NetConfig.MaxPerTeam);
            _matchCounter = (_matchCounter + 1) & 255;
            var s = new MatchStart { MatchId = _matchCounter, Seed = seed, TeamSize = size, Level = Level, Airfield = Airfield && FreeForAll == 0, Tuning = Tuning.ShareForMatch() };
            if (FreeForAll > 0)
            {
                s.FreeForAll = Math.Clamp(Math.Max(FreeForAll, Players.Count), NetConfig.MinFreeForAll, NetConfig.MaxFreeForAll);
                var all = new List<LobbyPlayer>(Players);
                all.Sort((a, b) => a.Id.CompareTo(b.Id));
                foreach (var p in all)
                    s.Humans.Add(new MatchHuman { PlayerId = p.Id, Slot = s.Humans.Count, Name = p.Name, Jet = p.Jet });
                return s;
            }
            var pick = new SimRandom(seed ^ 0x5bd1e995);
            for (int t = 0; t < 2; t++)
            {
                int k = 0;
                var onTeam = Players.FindAll(p => p.Team == t);
                onTeam.Sort((a, b) => a.Id.CompareTo(b.Id));
                foreach (var p in onTeam)
                    s.Humans.Add(new MatchHuman { PlayerId = p.Id, Slot = t * size + k++, Name = p.Name, Jet = p.Jet });
                s.Plan[t] = onTeam.Count > 0 || s.Airfield ? -1 : (int)(pick.NextUInt() % (uint)Plans.All.Count);
            }
            return s;
        }

        /// <summary>
        /// Attack and defend's second round, straight after the first: the same seats with the sides changed over. Whoever dropped
        /// out keeps theirs, flown by a bot until they are back; whoever came in meanwhile waits for the next match.
        /// </summary>
        public MatchStart CreateRound(World over)
        {
            var s = Match.NextRound(over);
            s.MatchId = _matchCounter = (_matchCounter + 1) & 255;
            return s;
        }

        /// <summary>The game built <paramref name="world"/> from <paramref name="s"/> (with <see cref="MatchSetup.Create"/>): hand the remote seats to the network.</summary>
        public void BeginMatch(World world, MatchStart s)
        {
            Match = s;
            _world = world;
            SessionEvents = new List<SessionRecord>();
            _lastSnapshot = null;
            if (s.Round == 0) _departed.Clear();
            _groundHits.Clear();
            _replayFile = null; // the last match's replay is no longer offered
            _replayMatch = -1;
            _debrief = null;
            History = new PoseHistory(world);
            world.History = History;
            foreach (var p in _peers)
            {
                p.ResetMatch();
                p.ReplayQueue.Clear();
                p.ReplaySentAt = null;
                p.ReplayStatus = -1;
                p.AckEvent = _nextEventSeq - 1;
                p.NextLobby = _now; // tell them now
                var a = world.Get(s.SlotOf(p.Player.Id));
                if (a == null) continue;
                p.Jet = a;
                p.Pilot = new RemotePilot();
                a.Pilot = p.Pilot;
            }
            if (s.Round == 0) return;
            foreach (var h in s.Humans) // whoever left in the first round, whether or not they have a key to come back with
            {
                if (h.PlayerId == Players[0].Id || _peers.Exists(p => p.Player.Id == h.PlayerId)) continue;
                var a = world.Get(h.Slot);
                a.IsPlayer = false;
                a.Pilot = new BotBrain(a.Id * 7919) { Level = BotLevels.All[s.Level] };
                RecordSeat(SessionEventKind.Drop, a.Id, h.Name, true);
            }
        }

        /// <summary>Back to the lobby.</summary>
        public void EndMatch()
        {
            Match = null;
            _world = null;
            History = null;
            _lastSnapshot = null;
            _departed.Clear();
            foreach (var p in _peers) { p.ResetMatch(); p.NextLobby = _now; }
        }

        /// <summary>Before each <see cref="World.Tick"/>: the inputs that have arrived go to their pilots.</summary>
        public void BeforeTick()
        {
            if (_world == null) return;
            foreach (var p in _peers)
            {
                if (p.Pilot == null) continue;
                p.Pilot.Now = _world.Ticks;
                foreach (var m in p.Arrived) p.Pilot.Offer(m);
                p.Arrived.Clear();
                if (p.Late is InputMessage late) p.Pilot.OfferLate(late);
                p.Late = null;
            }
        }

        /// <summary>After each <see cref="World.Tick"/>, before the game clears <see cref="World.Events"/>.</summary>
        public void AfterTick()
        {
            if (_world == null) return;
            History.Record();
            foreach (var e in _world.Events)
            {
                if (e.Type == SimEventType.GunHit && World.IsGround(e.TargetId))
                {
                    if (_groundHits.TryGetValue(e.ActorId, out int last) && _world.Ticks - last < NetConfig.GroundHitTicks) continue;
                    _groundHits[e.ActorId] = _world.Ticks;
                }
                string cause = e.Type == SimEventType.Kill ? _world.Get(e.TargetId)?.DeathCause : null;
                var le = new LoggedEvent { Seq = _nextEventSeq++, Event = e, Cause = cause };
                if (e.Type == SimEventType.Flares) { le.FlareTick = _world.Ticks; le.Flares = NetClient.ReleasedFlares(_world, e.ActorId); }
                _events.Add(le);
            }
            if (_events.Count > 2048) _events.RemoveRange(0, _events.Count - 1024);

            if (_world.Ticks % SimConfig.SnapshotInterval != 0 && _world.State == MatchState.Running) return;
            _acks.Clear();
            foreach (var p in _peers) if (p.Pilot != null && p.Jet != null) _acks[p.Jet.Id] = p.Pilot.AppliedTick;
            _lastSnapshot = Snapshot.Capture(_world, _world.Ticks, _acks);
            foreach (var p in _peers) if (p.Jet != null) SendSnapshot(p, _lastSnapshot);
        }

        // ------------------------------------------------------------------ the replay (issue #139)

        /// <summary>
        /// The match <paramref name="matchId"/> is over and this is the game's recording of it (null: not recorded, or it
        /// could not be saved): clients that ask get it, until the next match starts. Over <see cref="NetConfig.MaxReplayBytes"/>
        /// it is not offered.
        /// </summary>
        public void ShareReplay(int matchId, byte[] file)
        {
            _replayMatch = matchId;
            _replayFile = file != null && file.Length > 0 && file.Length <= NetConfig.MaxReplayBytes ? file : null;
            _replayHash = _replayFile != null ? ReplayShare.Hash(_replayFile) : 0;
            foreach (var p in _peers) { p.ReplayQueue.Clear(); p.ReplaySentAt = null; }
        }

        /// <summary>
        /// The host's debrief viewer now (null: closed). Everyone in the session is sent it ten times a second, from the
        /// first call for the offered replay until the next match starts, so friends watch what the host shows (and a
        /// friend whose packets were lost catches up within a tenth of a second). A debrief of another match than the
        /// one on offer is the host's alone: nobody else has its replay.
        /// </summary>
        public void ShowDebrief(DebriefPlayer player)
        {
            if (_replayMatch < 0 || (_debrief == null && player == null)) return;
            bool was = _debrief != null && _debrief.Open;
            _debrief = DebriefSync.Of(_replayMatch, player);
            if (was != _debrief.Open) _nextDebrief = _now; // opened or closed: say it now
        }

        /// <summary>Whether friends are being shown the host's debrief.</summary>
        public bool ShowingDebrief => _debrief != null && _debrief.Open;

        private void SendDebrief(double now)
        {
            if (_debrief == null || now < _nextDebrief) return;
            _nextDebrief = now + 0.1;
            _w.Reset();
            _debrief.Write(_w);
            foreach (var p in _peers) _transport.Send(p.PeerId, _w.Buffer, _w.Length);
        }

        /// <summary>
        /// A client asks for chunks of the replay of match <c>matchId</c>. Read whole and checked first; then the chunks that
        /// exist join the peer's queue (up to <see cref="NetConfig.ReplayQueue"/>, each once), or the peer is owed an
        /// answer that there is none yet, or none at all. What the host sends is paced in <see cref="SendReplay"/>, so asking
        /// more often gets nothing faster.
        /// </summary>
        private bool OnReplayAsk(Peer p, ref ByteReader r)
        {
            int matchId = r.U8();
            int n = r.U8();
            if (!r.Ok || n > NetConfig.ReplayWindow || r.Remaining != 2 * n) return false;
            p.LastHeard = _now;
            p.ReplayMatch = matchId;
            LastReplayAsk = _now;
            if (_replayMatch != matchId)
            {
                p.ReplayStatus = Match != null && Match.MatchId == matchId ? ReplayShare.NotYet : ReplayShare.None;
                return true;
            }
            if (_replayFile == null) { p.ReplayStatus = ReplayShare.None; return true; }
            int count = ReplayShare.ChunkCount(_replayFile.Length);
            if (p.ReplaySentAt == null || p.ReplaySentAt.Length != count)
            {
                p.ReplaySentAt = new double[count];
                Array.Fill(p.ReplaySentAt, double.NegativeInfinity);
            }
            for (int i = 0; i < n; i++)
            {
                int index = r.U16();
                // A chunk sent a moment ago is most likely still on its way (the ask crossed it): not again yet.
                if (index >= count || _now - p.ReplaySentAt[index] < NetConfig.ReplayResend / 2) continue;
                if (p.ReplayQueue.Count < NetConfig.ReplayQueue && !p.ReplayQueue.Contains(index)) p.ReplayQueue.Add(index);
            }
            return true;
        }

        /// <summary>
        /// Each frame: the answers owed, then queued chunks, a peer at a time in turn, within
        /// <see cref="NetConfig.ReplayPeerRate"/> each and <see cref="NetConfig.ReplayHostRate"/> in all.
        /// </summary>
        private void SendReplay(double now)
        {
            double dt = _replayClock < 0 ? 0 : Math.Clamp(now - _replayClock, 0.0, 0.25);
            _replayClock = now;
            _replayCredit = Math.Min(_replayCredit + dt * NetConfig.ReplayHostRate, NetConfig.ReplayHostRate * 0.25 + 1);
            foreach (var p in _peers)
            {
                p.ReplayCredit = Math.Min(p.ReplayCredit + dt * NetConfig.ReplayPeerRate, NetConfig.ReplayPeerRate * 0.25 + 1);
                if (p.ReplayStatus < 0) continue;
                _w.Reset();
                ReplayShare.WriteStatus(_w, p.ReplayMatch, p.ReplayStatus);
                Send(p.PeerId);
                p.ReplayStatus = -1;
            }
            if (_replayFile == null || _peers.Count == 0) return;
            bool sent = true;
            while (sent && _replayCredit >= 1)
            {
                sent = false;
                for (int k = 0; k < _peers.Count && _replayCredit >= 1; k++)
                {
                    var p = _peers[(_replayTurn + k) % _peers.Count];
                    if (p.ReplayQueue.Count == 0 || p.ReplayCredit < 1) continue;
                    int index = p.ReplayQueue[0];
                    p.ReplayQueue.RemoveAt(0);
                    _w.Reset();
                    ReplayShare.WriteChunk(_w, _replayMatch, _replayFile, _replayHash, index);
                    Send(p.PeerId);
                    if (p.ReplaySentAt != null && index < p.ReplaySentAt.Length) p.ReplaySentAt[index] = now;
                    p.ReplayCredit -= 1;
                    p.ReplayChunksSent++;
                    _replayCredit -= 1;
                    ReplayChunksSent++;
                    ReplayBytesSent += _w.Length;
                    sent = true;
                }
                _replayTurn = (_replayTurn + 1) % Math.Max(1, _peers.Count);
            }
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
            _w.U8(FreeForAll);
            _w.Bool(Airfield && FreeForAll == 0);
            _w.U8(Level);
            _w.Bool(Match != null);
            _w.Str(HostPlayer.Name);
            _w.U8(Players.Count);
            foreach (var lp in Players) lp.Write(_w);
            // The start only to those with a seat in it: someone who joined mid-match waits for the next one.
            bool start = Match != null && p.AckedMatch != Match.MatchId && p.Jet != null;
            _w.Bool(start);
            if (start) Match.Write(_w);
            Send(p.PeerId);
        }

        /// <summary>Sends what <see cref="_w"/> holds, unless it is over the budget (it never is: the tests build the worst case).</summary>
        private void Send(int peerId)
        {
            if (_w.Length > NetConfig.MaxDatagram) { Oversized++; return; }
            _transport.Send(peerId, _w.Buffer, _w.Length);
        }

        /// <summary>
        /// The snapshot made for this client, with what it leaves out: whether a person flies each jet, and the events this client hasn't confirmed (repeated until it does, so none are lost). A
        /// flare-pair event carries the pair, so the client can draw it: flares never go in the snapshot itself. The whole
        /// envelope fits <see cref="NetConfig.MaxDatagram"/>: the header, the jets and the radar always; then the events, up to
        /// <see cref="NetConfig.EventBytes"/> or whatever the missiles and rounds leave free, if that is more (the rest wait
        /// until the client confirms these, a round trip); then missiles and rounds as <see cref="Snapshot.Write"/> says.
        /// </summary>
        private void SendSnapshot(Peer p, Snapshot snapshot)
        {
            var w = _world;
            int team = p.Jet.Team;
            _w.Reset();
            _w.U8((int)PacketType.Snapshot);
            _w.U8(Match.MatchId);

            _w.U8(w.Aircraft.Count);
            foreach (var a in w.Aircraft)
            {
                _w.U8(a.Id);
                _w.Bool(a.IsPlayer);
            }

            int mandatory = snapshot.MandatoryBytes(p.Jet.Id, team);
            int first = 0;
            while (first < _events.Count && _events[first].Seq <= p.AckEvent) first++;
            int avail = Math.Min(_events.Count - first, NetConfig.MaxEventsPerSnapshot);
            _w.U32(avail > 0 ? _events[first].Seq : 0);
            int countAt = _w.Length;
            _w.U8(0);
            int start = _w.Length, ne = 0;
            int eventRoom = Math.Max(NetConfig.EventBytes, NetConfig.MaxDatagram - start - snapshot.FullBytes(p.Jet.Id, team));
            for (int i = 0; i < avail; i++)
            {
                int mark = _w.Length;
                WriteEvent(_events[first + i]);
                bool fits = _w.Length + mandatory <= NetConfig.MaxDatagram && (ne == 0 || _w.Length - start <= eventRoom);
                if (!fits) { _w.Length = mark; break; }
                ne++;
            }
            _w.SetU8(countAt, ne);

            snapshot.Write(_w, p.Jet.Id, team, NetConfig.MaxDatagram - _w.Length);
            LeftOut += snapshot.LeftOut;
            p.LeftOut += snapshot.LeftOut;
            p.LastSnapshotBytes = _w.Length;
            p.MaxSnapshotBytes = Math.Max(p.MaxSnapshotBytes, _w.Length);
            LastPacketBytes = _w.Length;
            MaxPacketBytes = Math.Max(MaxPacketBytes, _w.Length);
            _snapshotBytes += _w.Length;
            _snapshotsSent++;
            Send(p.PeerId);
        }

        private void WriteEvent(in LoggedEvent le)
        {
            var e = le.Event;
            _w.U8((int)e.Type);
            _w.F32(e.Time);
            _w.I8(e.ActorId);
            _w.I8(e.TargetId);
            _w.Vec3(e.Position);
            _w.Str(e.Text, NetConfig.MaxEventText);
            _w.Str(le.Cause, NetConfig.MaxEventText);
            if (e.Type == SimEventType.Flares) WriteFlares(le);
        }

        /// <summary>A released pair: the tick, their age then, and each flare's id, place and speed (docs/network.md, "Flares").</summary>
        private void WriteFlares(in LoggedEvent le)
        {
            int n = le.Flares?.Length ?? 0;
            _w.I32(le.FlareTick);
            _w.U8(n);
            if (n == 0) return;
            _w.F32(le.Flares[0].Age);
            foreach (var f in le.Flares)
            {
                _w.I32(f.Id);
                _w.Vec3(f.Position);
                _w.Vec3(f.Velocity);
            }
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
