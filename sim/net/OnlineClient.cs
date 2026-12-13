using System;
using System.Collections.Generic;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// A friend's side of online play (docs/network.md): the lobby, then the match. The match is a <see cref="NetClient"/>
    /// (the same prediction and smoothing the simulated-link play-test uses) fed by real packets: snapshots arrive inside an
    /// envelope that also carries what snapshots leave out (orders, who is a person, events), and the inputs it sends go
    /// out a few to a packet, so a lost one is usually covered by the next. Engine-free.
    /// </summary>
    public sealed class OnlineClient : IDisposable
    {
        /// <summary><see cref="Status.Reconnecting"/>: the host went quiet mid-match; we keep asking for our seat back.</summary>
        public enum Status { Connecting, Lobby, InMatch, Reconnecting, Closed }

        /// <summary>The <see cref="NetClient"/>'s two links, fed and drained by the packets.</summary>
        private sealed class Pipe : INetLink
        {
            public readonly List<byte[]> Queue = new List<byte[]>();
            public long BytesSent { get; private set; }
            public void Send(byte[] data, float now) { Queue.Add(data); BytesSent += data.Length; }
            public void Receive(float now, List<byte[]> into) { into.AddRange(Queue); Queue.Clear(); }
        }

        private readonly ITransport _transport;
        private readonly Terrain _terrain;
        private readonly ByteWriter _w = new ByteWriter();
        private double _now, _lastHeard, _nextHello, _started = -1;

        public Status State { get; private set; } = Status.Connecting;
        public string CloseReason { get; private set; }
        /// <summary>This copy's build, sent with every hello; the host refuses any other (issue #128). Tests set another.</summary>
        public BuildId Build = BuildInfo.Current;
        /// <summary>The host's build, when it refused us for being on another one; null otherwise.</summary>
        public BuildId? RefusedBy { get; private set; }
        /// <summary>Refused for our build, and we are the one behind (or nobody can tell): offer the update.</summary>
        public bool ShouldUpdate => RefusedBy is BuildId host && SameBuild.FriendShouldUpdate(host, Build);
        /// <summary>This install's seat key, sent with every hello, so the host can give our jet back after a drop (0: none).</summary>
        public readonly ulong Token;
        /// <summary>While <see cref="Status.Reconnecting"/>: seconds left before we give up.</summary>
        public double ReconnectSecondsLeft => State == Status.Reconnecting ? Math.Max(0.0, NetConfig.RejoinWindow - (_now - _lastHeard)) : 0.0;
        /// <summary>Things worth telling the player ("Sam lost connection", "Sam is back"). The game takes them.</summary>
        public readonly List<string> Notices = new List<string>();

        // ---- lobby, as the host last told us
        public int MyId { get; private set; } = -1;
        public string HostName { get; private set; } = "";
        public int TeamSize { get; private set; } = 4;
        public bool HostInMatch { get; private set; }
        public readonly List<LobbyPlayer> Players = new List<LobbyPlayer>();
        public LobbyPlayer Me => Players.Find(p => p.Id == MyId);

        // ---- what we ask for in the lobby
        public string Name;
        public int WantTeam = -1;
        public Store Outer = Store.Missiles, Inner = Store.Missiles;
        public AircraftType JetType = AircraftType.RateJet;

        // ---- the match
        public MatchStart Match { get; private set; }
        public World World => Net?.View;
        public Aircraft Jet { get; private set; }
        public NetClient Net { get; private set; }
        /// <summary>The game writes the stick here every frame, exactly as it would offline.</summary>
        public readonly PlayerPilot Pilot = new PlayerPilot { FollowOrder = true };
        /// <summary>Let a bot fly our jet (testing without hands).</summary>
        public bool BotSeat;
        /// <summary>0..1: how far drawing is between the last two ticks.</summary>
        public float Alpha { get; private set; }
        /// <summary>True once the first snapshot is in and the mirror runs.</summary>
        public bool Running => State == Status.InMatch && _ticking;

        // ---- the debrief (issue #139)
        /// <summary>The download of the host's replay of the last match we flew (<see cref="FetchReplay"/>), or null.</summary>
        public ReplayDownload Replay { get; private set; }
        /// <summary>The id of the last match we had a seat in (-1: none yet): the one <see cref="FetchReplay"/> asks for.</summary>
        public int LastMatchId { get; private set; } = -1;
        private readonly List<int> _askBuf = new List<int>(NetConfig.ReplayWindow);
        /// <summary>The host's debrief viewer for the last match we flew (DebriefSync), or null when the host hasn't opened one.</summary>
        public DebriefSync HostDebrief { get; private set; }
        /// <summary>Counts <see cref="HostDebrief"/> packets taken, so the game can tell a fresh one.</summary>
        public int HostDebriefCount { get; private set; }
        private double _lastSent = double.NegativeInfinity;

        // ---- stats for --netstats
        /// <summary>Seconds from a tick of stick to seeing the host's answer for it.</summary>
        public float RoundTrip => Net != null && Net.RoundTrips.Count > 0 ? Net.RoundTrips[Net.RoundTrips.Count - 1] : 0f;
        public float LastCorrection => Net != null && Net.Corrections.Count > 0 ? Net.Corrections[Net.Corrections.Count - 1] : 0f;
        public float MaxCorrection;
        public int LastSnapshotBytes { get; private set; }
        /// <summary>The largest snapshot envelope received this session, and the mean (bytes of UDP payload).</summary>
        public int MaxSnapshotBytes { get; private set; }
        public float MeanSnapshotBytes => Snapshots > 0 ? (float)_snapshotBytes / Snapshots : 0f;
        public int Snapshots { get; private set; }
        /// <summary>Packets not sent because they were over <see cref="NetConfig.MaxDatagram"/> (none, by design).</summary>
        public int Oversized { get; private set; }
        /// <summary>Datagrams dropped as broken this session, and those whose handling threw (a bug: the tests require none).</summary>
        public int Dropped { get; private set; }
        public int Faults { get; private set; }
        private long _snapshotBytes;

        private MatchStart _pendingStart;
        private string _savedTuning;
        private readonly Pipe _down = new Pipe(), _up = new Pipe();
        private readonly List<byte[]> _recent = new List<byte[]>(); // the last few inputs, newest last, resent with each packet
        private int _tick, _envelopeTick;
        private float _accumulator;
        private bool _ticking, _eventsFresh;
        private uint _eventSeq;
        private ushort _orderSeq;
        private readonly List<NetOrder> _orders = new List<NetOrder>();
        private int _corrections;

        public OnlineClient(ITransport transport, string name, Terrain terrain, ulong token = 0)
        {
            _transport = transport;
            _terrain = terrain;
            Token = token;
            Name = LobbyPlayer.CleanName(name, "Pilot");
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Call every frame: reads packets, keeps the connection alive, says hello while in the lobby.</summary>
        public void Poll(double now)
        {
            _now = now;
            if (_started < 0) { _started = now; _lastHeard = now; }
            if (State == Status.Closed) return;
            _transport.Update(now);
            for (int k = 0; k < NetConfig.MaxPacketsPerPoll && State != Status.Closed && _transport.Receive(out _, out byte[] data, out int length); k++)
            {
                bool taken;
                try { taken = Handle(data, length); }
                catch (Exception) { Faults++; taken = false; }
                if (taken) _lastHeard = now;
                else Dropped++;
            }
            if (State == Status.Closed) return;
            if (State == Status.InMatch && now - _lastHeard > NetConfig.Timeout) Reconnect();
            if (State == Status.Reconnecting)
            {
                if (now - _lastHeard > NetConfig.RejoinWindow) { Close("Lost connection to the host"); return; }
            }
            else if (now - _lastHeard > NetConfig.Timeout)
            {
                Close(State == Status.Connecting ? "No answer from the host. Check the address, and that UDP port " + NetConfig.DefaultPort + " is open on the host." : "Lost connection to the host");
                return;
            }
            if (State != Status.InMatch && now >= _nextHello) SendHello();
            // In a match the inputs are what keeps our seat; once the game stops stepping us (the results screen and the
            // debrief after it), keep sending the last of them, or the host drops us after NetConfig.Timeout.
            else if (State == Status.InMatch && Match != null && now - _lastSent > NetConfig.KeepAlive) SendInput();
            if (Replay != null && Replay.Active)
            {
                var due = Replay.Due(now);
                if (due.Count > 0)
                {
                    _askBuf.Clear();
                    _askBuf.AddRange(due);
                    _w.Reset();
                    ReplayShare.WriteAsk(_w, Replay.MatchId, _askBuf);
                    Send();
                }
            }
        }

        /// <summary>
        /// Starts fetching the host's replay of the last match we had a seat in (the player picked Debrief); false if there
        /// is none to ask for. Asking again while one is under way or done changes nothing; after a failure it starts over.
        /// Follow it on <see cref="Replay"/>.
        /// </summary>
        public bool FetchReplay()
        {
            if (State == Status.Closed || LastMatchId < 0) return false;
            if (Replay != null && Replay.MatchId == LastMatchId && Replay.State != ReplayDownload.Status.Failed) return true;
            Replay = new ReplayDownload(LastMatchId, _now);
            return true;
        }

        /// <summary>
        /// A chunk of the replay, or the host's word that there is none (yet). Checked whole: false if it can't be one. One
        /// for another match than the download's, or with no download under way, changes nothing.
        /// </summary>
        private bool OnReplayData(ref ByteReader r)
        {
            int matchId = r.U8();
            int status = r.U8();
            if (!r.Ok) return false;
            bool ours = Replay != null && Replay.MatchId == matchId;
            if (status != ReplayShare.Ready)
            {
                if (r.Remaining != 0 || (status != ReplayShare.NotYet && status != ReplayShare.None)) return false;
                if (ours) Replay.OnStatus(status, _now);
                return true;
            }
            int size = (int)Math.Min(r.U32(), int.MaxValue);
            ulong hash = r.U64();
            int index = r.U16();
            byte[] chunk = r.Rest();
            if (!r.Ok || size <= 0 || size > NetConfig.MaxReplayBytes || index >= ReplayShare.ChunkCount(size)
                || chunk.Length != ReplayShare.ChunkLength(size, index)) return false;
            return !ours || Replay.OnChunk(size, hash, index, chunk, _now);
        }

        /// <summary>One datagram from the host; false if it was broken (it then changes nothing).</summary>
        private bool Handle(byte[] data, int length)
        {
            var r = new ByteReader(data, length);
            switch ((PacketType)r.U8())
            {
                case PacketType.Lobby: return OnLobby(ref r);
                case PacketType.Snapshot: return OnSnapshot(ref r, length);
                case PacketType.ReplayData: return OnReplayData(ref r);
                case PacketType.DebriefSync:
                {
                    var d = DebriefSync.Read(ref r);
                    if (d == null) return false;
                    if (d.MatchId == LastMatchId) { HostDebrief = d; HostDebriefCount++; }
                    return true;
                }
                case PacketType.Reject:
                    string why = r.Str();
                    if (!r.Ok) return false;
                    // From protocol 7 on the host's build follows the reason (the frozen prefix). Another build than ours: we
                    // write the text ourselves, whole, saying who is behind.
                    if (r.Remaining > 0)
                    {
                        var host = BuildId.Read(ref r);
                        if (!r.Ok) return false;
                        if (host != Build)
                        {
                            RefusedBy = host;
                            Close(SameBuild.FriendReason(host, Build));
                            return true;
                        }
                    }
                    Close(LobbyPlayer.CleanText(why, "The host turned us away"));
                    return true;
                case PacketType.Closed: Close("The host stopped hosting"); return true;
                default: return false;
            }
        }

        private void Close(string why)
        {
            if (State == Status.Closed) return;
            State = Status.Closed;
            CloseReason = why;
            RestoreTuning();
        }

        private void SendHello()
        {
            _nextHello = _now + 1.0 / NetConfig.LobbyRate;
            _w.Reset();
            _w.U8((int)PacketType.Hello);
            _w.U16(NetConfig.ProtocolVersion);
            Build.Write(_w); // the frozen prefix (protocol 7 on), so any later host can name our build when it refuses it
            _w.Str(Name);
            _w.I8(WantTeam);
            _w.U8((int)Outer);
            _w.U8((int)Inner);
            _w.U8((int)JetType);
            _w.U64(Token);
            Send();
        }

        /// <summary>Sends what <see cref="_w"/> holds, unless it is over the budget (it never is: at most 3 inputs and 32 orders).</summary>
        private void Send()
        {
            if (_w.Length > NetConfig.MaxDatagram) { Oversized++; return; }
            _transport.Send(0, _w.Buffer, _w.Length);
            _lastSent = _now;
        }

        private bool OnLobby(ref ByteReader r)
        {
            int version = r.U16();
            int myId = r.U8();
            int teamSize = r.U8();
            bool inMatch = r.Bool();
            string host = r.Str();
            int n = r.U8();
            if (n > NetConfig.MaxPlayers) return false;
            var players = new List<LobbyPlayer>(n);
            for (int i = 0; i < n && r.Ok; i++) players.Add(LobbyPlayer.Read(ref r));
            MatchStart start = r.Bool() ? MatchStart.Read(ref r) : null;
            if (!r.Ok || version != NetConfig.ProtocolVersion || teamSize < 1 || teamSize > NetConfig.MaxPerTeam) return false;
            if (start != null && !start.Valid()) return false;

            MyId = myId;
            TeamSize = teamSize;
            HostInMatch = inMatch;
            HostName = host;
            Players.Clear();
            Players.AddRange(players);
            if (State == Status.Connecting) State = Status.Lobby;
            if (WantTeam < 0 && Me != null) WantTeam = Me.Team;

            if (!inMatch && State == Status.InMatch) LeaveMatch(); // the host went back to the lobby
            bool ours = start != null && start.SlotOf(MyId) >= 0 && (Match == null || start.MatchId != Match.MatchId);
            if (ours) _pendingStart = start;
            // Back in touch but given no seat (the match is over, or the host didn't know our token): wait in the lobby.
            else if (State == Status.Reconnecting) LeaveMatch();
            return true;
        }

        /// <summary>
        /// The host has been silent too long mid-match: drop the match (keeping our own dev-menu values aside) and ask for our
        /// seat back with hellos until <see cref="NetConfig.RejoinWindow"/>. The host's start, same match id or not, then begins
        /// the match afresh.
        /// </summary>
        private void Reconnect()
        {
            State = Status.Reconnecting;
            Match = null;
            Net = null;
            Jet = null;
            _pendingStart = null;
            _ticking = false;
            _nextHello = _now;
        }

        /// <summary>Back to the lobby: forget the match and put our own dev-menu values back.</summary>
        private void LeaveMatch()
        {
            State = Status.Lobby;
            Match = null;
            Net = null;
            Jet = null;
            _pendingStart = null;
            RestoreTuning();
        }

        private void RestoreTuning()
        {
            if (_savedTuning == null) return;
            Tuning.ImportShared(_savedTuning);
            _savedTuning = null;
        }

        /// <summary>A match we have a seat in has started and <see cref="TakeMatch"/> will take it.</summary>
        public bool MatchWaiting => _pendingStart != null && State != Status.Closed;

        /// <summary>
        /// True once when a match we have a seat in has started: <see cref="World"/> and <see cref="Jet"/> are then ready to draw.
        /// </summary>
        public bool TakeMatch()
        {
            if (_pendingStart == null || State == Status.Closed) return false;
            var start = _pendingStart;
            _pendingStart = null;
            _savedTuning ??= Tuning.ExportShared();
            Tuning.ImportShared(start.Tuning); // fly the host's jet, or prediction would disagree with it

            var view = MatchSetup.Create(start, _terrain);
            int slot = start.SlotOf(MyId);
            var jet = view.Get(slot);
            if (jet == null)
            {
                // A start without our seat in it (a broken packet that got past MatchStart.Valid): carry on as we were.
                if (Match != null) Tuning.ImportShared(Match.Tuning);
                else RestoreTuning();
                return false;
            }
            Match = start;
            Jet = jet;
            if (LastMatchId != start.MatchId) { Replay = null; HostDebrief = null; } // a new match: the last one's debrief is moot
            LastMatchId = start.MatchId;
            foreach (var a in view.Aircraft) a.Pilot = null; // the mirror is never ticked
            view.Events.Clear(); // events come from the host
            IPilot pilot = BotSeat ? new BotBrain(MyId * 31 + Match.Seed) : Pilot;
            Jet.Pilot = pilot;
            Pilot.FollowOrder = true;
            _down.Queue.Clear();
            _up.Queue.Clear();
            Net = new NetClient(view, slot, pilot, _down, _up);
            _recent.Clear();
            _tick = 0;
            _envelopeTick = -1;
            _accumulator = 0f;
            _ticking = false;
            _eventsFresh = true;
            _eventSeq = 0;
            _orders.Clear();
            _corrections = 0;
            MaxCorrection = 0f;
            State = Status.InMatch;
            return true;
        }

        /// <summary>Runs the mirror forward by a frame, 60 ticks a second like the host, from the first snapshot on.</summary>
        public void Update(float frameDt)
        {
            if (State != Status.InMatch || Net == null || !_ticking) return;
            const float dt = SimConfig.Dt;
            _accumulator += Math.Min(frameDt, 0.25f);
            while (_accumulator >= dt)
            {
                _accumulator -= dt;
                _tick++;
                Net.Step(_tick * dt, _tick, dt); // flies the flare pairs handed over too
                SendInput();
            }
            Alpha = _accumulator / dt;
            for (; _corrections < Net.Corrections.Count; _corrections++) MaxCorrection = Math.Max(MaxCorrection, Net.Corrections[_corrections]);
        }

        /// <summary>The newest input with the couple before it, the events we have, and the orders the host hasn't confirmed.</summary>
        private void SendInput()
        {
            foreach (var m in _up.Queue) _recent.Add(m);
            _up.Queue.Clear();
            while (_recent.Count > NetConfig.InputRedundancy + 1) _recent.RemoveAt(0);
            _w.Reset();
            _w.U8((int)PacketType.Input);
            _w.U8(Match.MatchId);
            _w.U32(_eventSeq);
            _w.U8(_recent.Count);
            foreach (var m in _recent) { _w.U8(m.Length); _w.Raw(m); }
            _w.U8(_orders.Count);
            foreach (var o in _orders) o.Write(_w);
            Send();
        }

        /// <summary>A map order. Shown at once; the host has the last word.</summary>
        public void SendOrder(Aircraft a, Order o)
        {
            if (World == null || a == null) return;
            if (_orders.Count >= 32) _orders.RemoveAt(0);
            _orders.Add(new NetOrder { Seq = ++_orderSeq, AircraftId = a.Id, Order = o });
            a.Order = o;
        }

        /// <summary>Leave the game: tell the host, close the socket.</summary>
        public void Dispose()
        {
            if (State != Status.Closed)
            {
                _w.Reset();
                _w.U8((int)PacketType.Bye);
                for (int k = 0; k < 3; k++) _transport.Send(0, _w.Buffer, _w.Length);
            }
            Close("Left the game");
            _transport.Update(double.MaxValue);
            _transport.Dispose();
        }

        // ------------------------------------------------------------------ snapshots

        private static string NullIfEmpty(string s) => string.IsNullOrEmpty(s) ? null : s;

        /// <summary>A flare-pair event's pair (OnlineHost.WriteFlares): the host tick and its flares as they were then.</summary>
        private static (int Tick, Flare[] Flares) ReadFlares(ref ByteReader r, SimEvent e)
        {
            int tick = r.I32();
            int n = r.U8();
            if (n > 2) { r.Ok = false; n = 0; } // a pair at most: anything else is a broken packet
            var flares = new Flare[n];
            float age = n > 0 ? r.F32() : 0f;
            for (int i = 0; i < n; i++)
            {
                var f = new Flare { Id = r.I32(), OwnerId = e.ActorId, Position = r.Vec3(), Velocity = r.Vec3(), Age = age };
                f.PrevPosition = f.Position;
                flares[i] = f;
            }
            return (tick, flares);
        }

        private struct Status8 { public int Id; public bool Person; public Order Order; }

        private bool OnSnapshot(ref ByteReader r, int length)
        {
            int matchId = r.U8();
            if (!r.Ok) return false;
            // Snapshots of a match we aren't flying (the last one's, or one we haven't started yet) are ignored, not broken.
            if (State != Status.InMatch || Net == null || matchId != Match.MatchId) return true;
            ushort orderApplied = (ushort)r.U16();
            int jets = r.U8();
            var status = new Status8[jets];
            for (int i = 0; i < jets && r.Ok; i++) status[i] = new Status8 { Id = r.U8(), Person = r.Bool(), Order = NetOrder.ReadOrder(ref r) };
            uint firstSeq = r.U32();
            int ne = r.U8();
            if (ne > NetConfig.MaxEventsPerSnapshot) return false;
            var events = new List<(SimEvent Event, string Cause, (int Tick, Flare[] Flares)? Pair)>(ne);
            for (int i = 0; i < ne && r.Ok; i++)
            {
                int type = r.U8();
                if (type > (int)SimEventType.MatchOver) { r.Ok = false; break; } // a kind of event this build doesn't know
                var e = new SimEvent { Type = (SimEventType)type, Time = r.F32(), ActorId = r.I8(), TargetId = r.I8(), Position = r.Vec3(), Text = NullIfEmpty(r.Str()) };
                string cause = NullIfEmpty(r.Str());
                events.Add((e, cause, e.Type == SimEventType.Flares ? ReadFlares(ref r, e) : ((int, Flare[])?)null));
            }
            byte[] snapshot = r.Rest();
            if (!r.Ok || snapshot.Length < 4) return false;
            int tick = BitConverter.ToInt32(snapshot, 0);
            // A tick before the match or far past the newest we have can only be a broken packet; taking it would stop the clock.
            if (tick < 0 || (_envelopeTick >= 0 && tick > _envelopeTick + NetConfig.MaxSnapshotJump)) return false;
            LastSnapshotBytes = length;
            MaxSnapshotBytes = Math.Max(MaxSnapshotBytes, length);
            _snapshotBytes += length;
            Snapshots++;
            var view = World;

            // Events in order, each once: the host repeats them until we say we have them.
            if (ne > 0)
            {
                if (_eventsFresh) { _eventSeq = firstSeq - 1; _eventsFresh = false; }
                for (int i = 0; i < events.Count; i++)
                {
                    uint seq = firstSeq + (uint)i;
                    if (seq != _eventSeq + 1) continue; // already had it (or a gap: it will come again)
                    _eventSeq = seq;
                    var (e, cause, pair) = events[i];
                    if (pair is (int flareTick, Flare[] flares))
                    {
                        Net.AddFlares(flareTick, flares, e); // its event goes out when the pair is drawn
                        continue;
                    }
                    view.Events.Add(e);
                    if (e.Type == SimEventType.Kill && view.Get(e.TargetId) is Aircraft dead) dead.DeathCause = cause;
                }
            }

            // Orders the host has confirmed stop being resent; until then ours stand over what it says.
            while (_orders.Count > 0 && !Seq.Newer(_orders[0].Seq, orderApplied)) _orders.RemoveAt(0);
            if (tick > _envelopeTick)
            {
                bool first = _envelopeTick < 0; // the set-up's flags aren't news
                _envelopeTick = tick;
                foreach (var s in status)
                {
                    var a = view.Get(s.Id);
                    if (a == null) continue;
                    // A seat changing hands between a person and a bot is a friend dropping out or coming back.
                    if (!first && a != Jet && a.IsPlayer != s.Person && Notices.Count < 16) Notices.Add(s.Person ? $"{a.Name} is back" : $"{a.Name} lost connection");
                    a.IsPlayer = s.Person;
                    if (!_orders.Exists(o => o.AircraftId == s.Id)) a.Order = s.Order;
                }
            }

            _down.Queue.Add(snapshot);
            if (!_ticking)
            {
                // Our clock starts at the host's: every delay is then a trip, and the host's pilot absorbs whatever is left.
                _ticking = true;
                _tick = tick;
                _accumulator = 0f;
            }
            return true;
        }
    }
}
