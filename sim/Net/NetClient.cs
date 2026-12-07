using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// A friend's side of online play. In the lobby it says who you are and what you picked. In a match it keeps a mirror
    /// <see cref="World"/> that the game draws exactly as it draws its own offline: your jet flown here at once (predicted)
    /// and corrected by the host's snapshots, everything else placed 100 ms in the past between two snapshots. The mirror is
    /// never ticked: nothing here decides a hit, a kill or the winner.
    /// </summary>
    public sealed class NetClient : IDisposable
    {
        public enum Status { Connecting, Lobby, InMatch, Closed }

        private const int Ring = 128;
        private const int MaxFrames = 32;

        private sealed class JetSnap
        {
            public bool Alive, Firing, Overheated, InRange, Person;
            public Vector3 Position, Velocity;
            public Quaternion Rotation;
            public float Elevator, Aileron, Rudder, Power, Fuel, Alpha, G, Buffet, Health, LockProgress, GunHeat, OutOfBounds;
            public int Missiles, Flares, LockTarget, Kills;
            public Order Order;
        }

        private struct MissileSnap
        {
            public int Id, Shooter, Target, TrackId;
            public TrackKind Track;
            public Vector3 Position, Velocity;
            public float Age;
            public bool Detected;
        }

        private struct FlareSnap { public int Id, Owner; public Vector3 Position, Velocity; public float Age; }

        private sealed class Frame
        {
            public uint Tick;
            public float Time;
            public int JetCount;
            public readonly JetSnap[] Jets = new JetSnap[2 * NetConfig.MaxPerTeam];
            public readonly List<MissileSnap> Missiles = new List<MissileSnap>();
            public readonly List<FlareSnap> Flares = new List<FlareSnap>();

            public Frame() { for (int i = 0; i < Jets.Length; i++) Jets[i] = new JetSnap(); }

            public bool FindMissile(int id, out MissileSnap m)
            {
                foreach (var x in Missiles) if (x.Id == id) { m = x; return true; }
                m = default;
                return false;
            }

            public bool FindFlare(int id, out FlareSnap f)
            {
                foreach (var x in Flares) if (x.Id == id) { f = x; return true; }
                f = default;
                return false;
            }
        }

        private readonly ITransport _transport;
        private readonly Terrain _terrain;
        private readonly ByteWriter _w = new ByteWriter();
        private double _now, _lastHeard, _nextHello, _started;

        public Status State { get; private set; } = Status.Connecting;
        public string CloseReason { get; private set; }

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

        // ---- the match
        public MatchStart Match { get; private set; }
        public World World { get; private set; }
        public Aircraft Jet { get; private set; }
        /// <summary>The game writes the stick here every frame, exactly as it would offline.</summary>
        public readonly PlayerPilot Pilot = new PlayerPilot { FollowOrder = true };
        /// <summary>Let a bot fly our jet (testing without hands).</summary>
        public bool BotSeat;
        /// <summary>0..1: how far drawing is between the last two ticks.</summary>
        public float Alpha { get; private set; }
        /// <summary>How far the drawn jet is from where it really is, after a correction; it shrinks to nothing in a moment.</summary>
        public Vector3 VisualOffset { get; private set; }

        // ---- stats for --netstats
        /// <summary>Seconds from a tick of stick to the host's answer for it: the delay you feel on your own jet's state.</summary>
        public float Delay { get; private set; }
        public float LastCorrection { get; private set; }
        public float MaxCorrection;
        public int LastSnapshotBytes { get; private set; }
        public int Snapshots { get; private set; }

        private MatchStart _pendingStart;
        private string _savedTuning;
        private readonly PlayerPilot _fly = new PlayerPilot();
        private BotBrain _bot;
        private readonly NetRequest[] _requests = new NetRequest[Ring];
        private uint _tick;
        private float _accumulator;
        private bool _predicting;
        private uint _eventSeq;
        private bool _eventsFresh;
        private ushort _orderSeq;
        private readonly List<NetOrder> _orders = new List<NetOrder>();
        private readonly List<Frame> _frames = new List<Frame>();
        private readonly Stack<Frame> _spare = new Stack<Frame>();
        private Frame _latest;
        private float _serverTick;
        private bool _haveSnapshot;
        private readonly float[] _gunClock = new float[2 * NetConfig.MaxPerTeam];
        private readonly SimRandom _spread = new SimRandom(1);
        private readonly Dictionary<int, Missile> _missiles = new Dictionary<int, Missile>();
        private readonly Dictionary<int, Flare> _flares = new Dictionary<int, Flare>();
        private readonly List<int> _gone = new List<int>();

        public NetClient(ITransport transport, string name, Terrain terrain)
        {
            _transport = transport;
            _terrain = terrain;
            Name = LobbyPlayer.CleanName(name, "Pilot");
            _started = -1;
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Call every frame: reads packets, keeps the connection alive, says hello while in the lobby.</summary>
        public void Poll(double now)
        {
            _now = now;
            if (_started < 0) { _started = now; _lastHeard = now; }
            if (State == Status.Closed) return;
            _transport.Update(now);
            while (State != Status.Closed && _transport.Receive(out _, out byte[] data, out int length))
            {
                var r = new ByteReader(data, length);
                switch ((PacketType)r.U8())
                {
                    case PacketType.Lobby: _lastHeard = now; OnLobby(ref r); break;
                    case PacketType.Snapshot: _lastHeard = now; OnSnapshot(ref r); break;
                    case PacketType.Reject: Close(r.Str()); break;
                    case PacketType.Closed: Close("The host stopped hosting"); break;
                }
            }
            if (State == Status.Closed) return;
            if (now - _lastHeard > NetConfig.Timeout)
            {
                Close(State == Status.Connecting ? "No answer from the host. Check the address, and that UDP port " + NetConfig.DefaultPort + " is open on the host." : "Lost connection to the host");
                return;
            }
            if (State != Status.InMatch && now >= _nextHello) SendHello();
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
            _w.Str(Name);
            _w.I8(WantTeam);
            _w.U8((int)Outer);
            _w.U8((int)Inner);
            _transport.Send(0, _w.Buffer, _w.Length);
        }

        private void OnLobby(ref ByteReader r)
        {
            int version = r.U16();
            int myId = r.U8();
            int teamSize = r.U8();
            bool inMatch = r.Bool();
            string host = r.Str();
            int n = r.U8();
            var players = new List<LobbyPlayer>();
            for (int i = 0; i < n && r.Ok; i++) players.Add(LobbyPlayer.Read(ref r));
            MatchStart start = r.Bool() ? MatchStart.Read(ref r) : null;
            if (!r.Ok || version != NetConfig.ProtocolVersion) return;

            MyId = myId;
            TeamSize = teamSize;
            HostInMatch = inMatch;
            HostName = host;
            Players.Clear();
            Players.AddRange(players);
            if (State == Status.Connecting) State = Status.Lobby;
            if (WantTeam < 0 && Me != null) WantTeam = Me.Team;

            if (!inMatch && State == Status.InMatch) LeaveMatch(); // the host went back to the lobby
            if (start != null && start.SlotOf(MyId) >= 0 && (Match == null || start.MatchId != Match.MatchId))
                _pendingStart = start;
        }

        /// <summary>Back to the lobby: forget the match and put our own dev-menu values back.</summary>
        private void LeaveMatch()
        {
            State = Status.Lobby;
            Match = null;
            World = null;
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

        /// <summary>
        /// True once when a match we have a seat in has started: <see cref="World"/> and <see cref="Jet"/> are then ready to draw.
        /// </summary>
        public bool TakeMatch()
        {
            if (_pendingStart == null || State == Status.Closed) return false;
            Match = _pendingStart;
            _pendingStart = null;
            _savedTuning ??= Tuning.ExportShared();
            Tuning.ImportShared(Match.Tuning); // fly the host's jet, or prediction would disagree with it

            World = MatchSetup.Create(Match, _terrain);
            foreach (var a in World.Aircraft) a.Pilot = null; // the mirror is never ticked
            World.Events.Clear(); // events come from the host
            Jet = World.Get(Match.SlotOf(MyId));
            _bot = new BotBrain(MyId * 31 + Match.Seed);
            _tick = 0;
            _accumulator = 0f;
            _predicting = false;
            _eventsFresh = true;
            _eventSeq = 0;
            _orders.Clear();
            foreach (var f in _frames) _spare.Push(f);
            _frames.Clear();
            _latest = null;
            _haveSnapshot = false;
            _missiles.Clear();
            _flares.Clear();
            Array.Clear(_gunClock, 0, _gunClock.Length);
            Pilot.FollowOrder = true;
            VisualOffset = Vector3.Zero;
            MaxCorrection = 0f;
            State = Status.InMatch;
            return true;
        }

        /// <summary>Runs the mirror forward by a frame: 60 ticks a second, like the host.</summary>
        public void Update(float frameDt)
        {
            if (State != Status.InMatch || World == null) return;
            const float dt = SimConfig.Dt;
            _accumulator += Math.Min(frameDt, 0.1f);
            while (_accumulator >= dt)
            {
                _accumulator -= dt;
                Tick();
            }
            Alpha = _accumulator / dt;
            float keep = MathF.Exp(-Math.Min(frameDt, 0.1f) / NetConfig.ErrorBlendTime);
            VisualOffset = VisualOffset.LengthSquared() < 1e-6f ? Vector3.Zero : VisualOffset * keep;
        }

        private void Tick()
        {
            const float dt = SimConfig.Dt;
            _tick++;

            // Where the host is now, smoothed, and the moment a little behind it that everyone else is drawn at.
            if (_haveSnapshot)
            {
                _serverTick += 1f;
                float err = _latest.Tick - _serverTick;
                _serverTick = Math.Abs(err) > 30f ? _latest.Tick : _serverTick + err * 0.05f;
                PlaceOthers(_serverTick - NetConfig.InterpDelayTicks);
            }

            // Our own jet, now.
            NetRequest req;
            if (BotSeat && Jet != null && Jet.Alive)
            {
                var ci = new ControlInput();
                _bot.Think(World, Jet, dt, ref ci);
                req = NetRequest.From(ci);
            }
            else
            {
                req = NetRequest.From(Pilot);
                Pilot.FireMissilePressed = false;
            }
            _requests[_tick % Ring] = req;
            if (_predicting && Jet != null && Jet.Alive)
            {
                Jet.PrevPosition = Jet.Position;
                Jet.PrevRotation = Jet.Rotation;
                Fly(req);
            }
            SendInput();

            Tracers(dt);
            Sensors.Update(World);
        }

        /// <summary>One tick of our own jet, as the host flies it: the same pilot code, the same physics.</summary>
        private void Fly(in NetRequest req)
        {
            const float dt = SimConfig.Dt;
            req.ApplyTo(_fly);
            var input = Jet.Input;
            _fly.Think(World, Jet, dt, ref input);
            Jet.Input = input;
            Vector3 v0 = Jet.Velocity;
            Jet.Body.Input = input.Stick;
            for (int i = 0; i < World.FlightSteps; i++) Jet.Body.Step();
            Jet.Acceleration = (Jet.Velocity - v0) / dt;
            Jet.Clearance = Jet.Position.Y - World.Surface(Jet.Position);
        }

        private void SendInput()
        {
            _w.Reset();
            _w.U8((int)PacketType.Input);
            _w.U8(Match.MatchId);
            _w.U32(_eventSeq);
            _w.U32(_tick);
            int n = (int)Math.Min(NetConfig.InputRedundancy, _tick);
            _w.U8(n);
            for (int i = n - 1; i >= 0; i--) _requests[(_tick - (uint)i) % Ring].Write(_w);
            _w.U8(_orders.Count);
            foreach (var o in _orders) o.Write(_w);
            _transport.Send(0, _w.Buffer, _w.Length);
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

        private Frame NewFrame() => _spare.Count > 0 ? _spare.Pop() : new Frame();

        private void OnSnapshot(ref ByteReader r)
        {
            if (State != Status.InMatch || World == null) return;
            int matchId = r.U8();
            if (matchId != Match.MatchId) return;
            LastSnapshotBytes = r.Remaining + 2;
            Snapshots++;

            var f = NewFrame();
            f.Tick = r.U32();
            f.Time = r.F32();
            var state = (MatchState)r.U8();
            int winner = r.I8();
            uint processed = r.U32();
            ushort orderApplied = (ushort)r.U16();

            f.JetCount = Math.Min(r.U8(), f.Jets.Length);
            for (int i = 0; i < f.JetCount; i++)
            {
                var j = f.Jets[Math.Min(r.U8(), f.Jets.Length - 1)];
                var fl = (NetServer.JetFlags)r.U8();
                j.Alive = (fl & NetServer.JetFlags.Alive) != 0;
                j.Firing = (fl & NetServer.JetFlags.Firing) != 0;
                j.Overheated = (fl & NetServer.JetFlags.Overheated) != 0;
                j.InRange = (fl & NetServer.JetFlags.InRange) != 0;
                j.Person = (fl & NetServer.JetFlags.Person) != 0;
                j.Position = r.Vec3();
                j.Rotation = r.Quat();
                j.Velocity = r.Vec3();
                j.Elevator = r.Small(0.6f);
                j.Aileron = r.Small(0.6f);
                j.Rudder = r.Small(0.6f);
                j.Power = r.Unit(2f);
                j.Fuel = r.U16();
                j.Alpha = r.Small(1f);
                j.G = r.I16() / 500f;
                j.Buffet = r.Unit(1f);
                j.Health = r.I16() / 10f;
                j.Missiles = r.U8();
                j.Flares = r.U8();
                j.LockTarget = r.I8();
                j.LockProgress = r.Unit(1f);
                j.GunHeat = r.Unit(1f);
                j.Kills = r.U8();
                j.OutOfBounds = r.Unit(SimConfig.OutOfBoundsKillTime);
                j.Order = NetOrder.ReadOrder(ref r);
            }

            bool own = r.Bool();
            FlightBody.State body = default;
            float health = 0, gunHeat = 0, gunCd = 0, missileCd = 0, flareCd = 0, lockProgress = 0;
            if (own)
            {
                body.Position = r.Vec3(); body.Velocity = r.Vec3(); body.Rates = r.Vec3();
                body.Rotation = new Quaternion(r.F32(), r.F32(), r.F32(), r.F32());
                body.Elevator = r.F32(); body.Aileron = r.F32(); body.Rudder = r.F32(); body.Power = r.F32(); body.Fuel = r.F32();
                body.Input = new PilotInput { Pitch = r.F32(), Roll = r.F32(), Yaw = r.F32(), Throttle = r.F32() };
                body.Pitch = r.F32(); body.Roll = r.F32(); body.Slip = r.F32(); body.RollCmd = r.F32(); body.BetaRef = r.F32(); body.BetaRefRate = r.F32();
                body.Alpha = r.F32(); body.Beta = r.F32(); body.G = r.F32(); body.Mach = r.F32(); body.Buffet = r.F32(); body.RequestedG = r.F32(); body.TurnRate = r.F32();
                health = r.F32(); gunHeat = r.F32(); gunCd = r.F32(); missileCd = r.F32(); flareCd = r.F32(); lockProgress = r.F32();
            }

            f.Missiles.Clear();
            int nm = r.U8();
            for (int i = 0; i < nm && r.Ok; i++)
                f.Missiles.Add(new MissileSnap
                {
                    Id = r.I32(), Shooter = r.U8(), Target = r.U8(), Track = (TrackKind)r.U8(), TrackId = r.I32(),
                    Position = r.Vec3(), Velocity = r.Vec3(), Age = r.F32(), Detected = r.Bool(),
                });

            f.Flares.Clear();
            int nf = r.U8();
            for (int i = 0; i < nf && r.Ok; i++)
                f.Flares.Add(new FlareSnap { Id = r.I32(), Owner = r.U8(), Position = r.Vec3(), Velocity = r.Vec3(), Age = r.Unit(10f) });

            int myTeam = Jet != null ? Jet.Team : 0;
            var blips = World.Sweep[myTeam];
            int nb = r.U8();
            var newBlips = new List<(int, SweepBlip)>(nb);
            for (int i = 0; i < nb && r.Ok; i++)
            {
                int id = r.U8();
                var b = new SweepBlip { Position = new Vector3(r.F32(), 0f, r.F32()) };
                b.Heading = SimMath.SafeNormalize(new Vector3(r.Small(1f), 0f, r.Small(1f)), SimMath.Forward);
                b.Time = r.F32();
                newBlips.Add((id, b));
            }

            uint firstSeq = r.U32();
            int ne = r.U8();
            var events = new List<SimEvent>(ne);
            for (int i = 0; i < ne && r.Ok; i++)
                events.Add(new SimEvent { Type = (SimEventType)r.U8(), Time = r.F32(), ActorId = r.I8(), TargetId = r.I8(), Position = r.Vec3(), Text = NullIfEmpty(r.Str()) });

            if (!r.Ok) { _spare.Push(f); return; } // a broken packet: ignore all of it

            // ---- apply: everything we trust as of the newest snapshot
            World.State = state;
            World.Winner = winner;
            blips.Clear();
            foreach (var (id, b) in newBlips) blips[id] = b;

            if (ne > 0)
            {
                if (_eventsFresh) { _eventSeq = firstSeq - 1; _eventsFresh = false; }
                for (int i = 0; i < events.Count; i++)
                {
                    uint seq = firstSeq + (uint)i;
                    if (seq != _eventSeq + 1) continue; // already had it (or a gap: it will come again)
                    _eventSeq = seq;
                    World.Events.Add(events[i]);
                }
            }

            while (_orders.Count > 0 && !Seq.Newer(_orders[0].Seq, orderApplied)) _orders.RemoveAt(0);

            bool newer = _latest == null || f.Tick > _latest.Tick;
            if (newer)
            {
                _frames.Add(f);
                while (_frames.Count > MaxFrames) { _spare.Push(_frames[0]); _frames.RemoveAt(0); }
                _latest = f;
                if (!_haveSnapshot) { _haveSnapshot = true; _serverTick = f.Tick; }
            }

            ApplyStatus(f);

            if (Jet != null)
            {
                var mine = f.Jets[Jet.Id];
                if (own && mine.Alive) Reconcile(body, processed, health, gunHeat, gunCd, missileCd, flareCd, lockProgress);
                else if (!mine.Alive) _predicting = false;
            }

            if (!newer) _spare.Push(f);
        }

        /// <summary>Fields that aren't drawn smoothly: health, stores, lock, orders. Taken from the newest snapshot.</summary>
        private void ApplyStatus(Frame f)
        {
            foreach (var a in World.Aircraft)
            {
                if (a.Id >= f.JetCount) continue;
                var j = f.Jets[a.Id];
                a.Alive = j.Alive;
                a.IsPlayer = j.Person;
                a.Health = j.Health;
                if (a.Missiles != j.Missiles || a.Flares != j.Flares)
                {
                    a.Missiles = j.Missiles;
                    a.Flares = j.Flares;
                    a.UpdateStores();
                }
                a.LockTargetId = j.LockTarget;
                a.LockProgress = j.LockProgress;
                a.LockInRange = j.InRange;
                a.GunHeat = j.GunHeat;
                a.GunOverheated = j.Overheated;
                a.Kills = j.Kills;
                a.OutOfBoundsTime = j.OutOfBounds;
                a.Order = j.Order;
            }
            // Orders the host hasn't confirmed yet stay as we gave them, so the map doesn't flick back.
            foreach (var o in _orders)
            {
                var a = World.Get(o.AircraftId);
                if (a != null) a.Order = o.Order;
            }
        }

        /// <summary>
        /// The host's state for our jet, as of the last tick of ours it has used. Put the jet there and fly our newer ticks
        /// again. Same code, same inputs: usually it lands exactly where it was.
        /// </summary>
        private void Reconcile(in FlightBody.State body, uint processed, float health, float gunHeat, float gunCd, float missileCd, float flareCd, float lockProgress)
        {
            Jet.Health = health;
            Jet.GunHeat = gunHeat;
            Jet.GunCooldown = gunCd;
            Jet.MissileCooldown = missileCd;
            Jet.FlareCooldown = flareCd;
            Jet.LockProgress = lockProgress;

            // Until the host has used some of our stick, the jet is drawn like everyone else's.
            if (processed == 0 || processed > _tick) return;
            if (_tick - processed >= Ring - 1)
            {
                // Hopelessly behind: take the host's jet as it is.
                Jet.Body.Restore(body);
                Jet.PrevPosition = Jet.Position;
                Jet.PrevRotation = Jet.Rotation;
                VisualOffset = Vector3.Zero;
                _predicting = true;
                return;
            }

            Delay = (_tick - processed) * SimConfig.Dt;
            Vector3 was = Jet.Position;
            Jet.Body.Restore(body);
            for (uint t = processed + 1; t <= _tick; t++) Fly(_requests[t % Ring]);
            Jet.Rotation = Quaternion.Normalize(Jet.Rotation);
            Vector3 err = was - Jet.Position;
            LastCorrection = _predicting ? err.Length() : 0f;
            MaxCorrection = Math.Max(MaxCorrection, LastCorrection);
            if (!_predicting || LastCorrection > NetConfig.SnapError)
            {
                VisualOffset = Vector3.Zero;
                Jet.PrevPosition = Jet.Position;
                Jet.PrevRotation = Jet.Rotation;
            }
            else
            {
                VisualOffset += err;
                // Keep drawing between the right two ticks: shift last tick's place by the same correction.
                Jet.PrevPosition -= err;
            }
            _predicting = true;
        }

        // ------------------------------------------------------------------ drawing the others

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Puts every jet, missile and flare we don't fly ourselves where it was at <paramref name="renderTick"/>.</summary>
        private void PlaceOthers(float renderTick)
        {
            if (_frames.Count == 0) return;
            Frame a = _frames[0], b = _frames[0];
            for (int i = 0; i < _frames.Count; i++)
            {
                if (_frames[i].Tick <= renderTick) { a = _frames[i]; b = i + 1 < _frames.Count ? _frames[i + 1] : _frames[i]; }
            }
            float t = b.Tick > a.Tick ? SimMath.Clamp01((renderTick - a.Tick) / (b.Tick - a.Tick)) : 0f;
            World.Time = Lerp(a.Time, b.Time, t);

            foreach (var jet in World.Aircraft)
            {
                if (jet.Id >= a.JetCount || jet.Id >= b.JetCount) continue;
                if (jet == Jet && _predicting && jet.Alive) continue;
                var sa = a.Jets[jet.Id];
                var sb = b.Jets[jet.Id];
                jet.PrevPosition = jet.Position;
                jet.PrevRotation = jet.Rotation;
                var s = jet.Body.Capture();
                s.Position = Vector3.Lerp(sa.Position, sb.Position, t);
                s.Rotation = Quaternion.Slerp(sa.Rotation, sb.Rotation, t);
                s.Velocity = Vector3.Lerp(sa.Velocity, sb.Velocity, t);
                s.Elevator = Lerp(sa.Elevator, sb.Elevator, t);
                s.Aileron = Lerp(sa.Aileron, sb.Aileron, t);
                s.Rudder = Lerp(sa.Rudder, sb.Rudder, t);
                s.Power = Lerp(sa.Power, sb.Power, t);
                s.Fuel = sb.Fuel;
                s.Alpha = Lerp(sa.Alpha, sb.Alpha, t);
                s.G = Lerp(sa.G, sb.G, t);
                s.Buffet = Lerp(sa.Buffet, sb.Buffet, t);
                jet.Body.Restore(s);
                if (b.Tick > a.Tick) jet.Acceleration = (sb.Velocity - sa.Velocity) / ((b.Tick - a.Tick) * SimConfig.Dt);
                jet.Clearance = jet.Position.Y - World.Surface(jet.Position);
                if (Math.Abs(jet.Position.X - jet.PrevPosition.X) > 500f) { jet.PrevPosition = jet.Position; jet.PrevRotation = jet.Rotation; }
            }

            // Missiles: shown while both snapshots and the newest have them.
            _gone.Clear();
            foreach (var kv in _missiles) _gone.Add(kv.Key);
            World.Missiles.Clear();
            foreach (var ma in a.Missiles)
            {
                if (!b.FindMissile(ma.Id, out var mb) || !_latest.FindMissile(ma.Id, out var ml)) continue;
                if (!_missiles.TryGetValue(ma.Id, out var m))
                {
                    m = new Missile { Id = ma.Id, Def = WeaponDefs.Missile, ShooterId = ma.Shooter, TargetId = ma.Target, Team = World.Get(ma.Shooter)?.Team ?? 0 };
                    m.Position = m.PrevPosition = Vector3.Lerp(ma.Position, mb.Position, t);
                    _missiles[ma.Id] = m;
                }
                _gone.Remove(ma.Id);
                m.PrevPosition = m.Position;
                m.Position = Vector3.Lerp(ma.Position, mb.Position, t);
                m.Velocity = Vector3.Lerp(ma.Velocity, mb.Velocity, t);
                m.Age = Lerp(ma.Age, mb.Age, t);
                m.Track = ml.Track;
                m.TrackId = ml.TrackId;
                m.Detected = ml.Detected;
                m.Alive = true;
                World.Missiles.Add(m);
            }
            foreach (int id in _gone) _missiles.Remove(id);

            _gone.Clear();
            foreach (var kv in _flares) _gone.Add(kv.Key);
            World.Flares.Clear();
            foreach (var fa in a.Flares)
            {
                if (!b.FindFlare(fa.Id, out var fb)) continue;
                if (!_flares.TryGetValue(fa.Id, out var fl))
                {
                    fl = new Flare { Id = fa.Id, OwnerId = fa.Owner };
                    fl.Position = fl.PrevPosition = Vector3.Lerp(fa.Position, fb.Position, t);
                    _flares[fa.Id] = fl;
                }
                _gone.Remove(fa.Id);
                fl.PrevPosition = fl.Position;
                fl.Position = Vector3.Lerp(fa.Position, fb.Position, t);
                fl.Velocity = Vector3.Lerp(fa.Velocity, fb.Velocity, t);
                fl.Age = Lerp(fa.Age, fb.Age, t);
                World.Flares.Add(fl);
            }
            foreach (int id in _gone) _flares.Remove(id);
        }

        /// <summary>Gun rounds, drawn here from who is firing. They can't hit anything: only the host's rounds do.</summary>
        private void Tracers(float dt)
        {
            var g = WeaponDefs.Gun;
            foreach (var a in World.Aircraft)
            {
                if (a.Id >= _gunClock.Length) continue;
                bool firing = false;
                if (a.Alive)
                {
                    if (a == Jet && _predicting) firing = Jet.Input.FireGun && !a.GunOverheated;
                    else if (_latest != null && a.Id < _latest.JetCount) firing = _latest.Jets[a.Id].Firing;
                }
                if (!firing) { _gunClock[a.Id] = Math.Max(_gunClock[a.Id] - dt, 0f); continue; }
                _gunClock[a.Id] -= dt;
                while (_gunClock[a.Id] <= 0f)
                {
                    float late = -_gunClock[a.Id];
                    Vector3 dir = Vector3.Normalize(a.Forward + a.Right * _spread.Range(-g.SpreadRadians, g.SpreadRadians) + a.Up * _spread.Range(-g.SpreadRadians, g.SpreadRadians));
                    var vel = a.Velocity + dir * g.MuzzleSpeed;
                    var pos = a.Position + a.Forward * 8f + vel * late;
                    World.Bullets.Add(new Bullet { Position = pos, PrevPosition = pos, Velocity = vel, Age = late, OwnerId = a.Id, Team = a.Team });
                    _gunClock[a.Id] += 1f / g.RoundsPerSecond;
                }
            }

            for (int i = World.Bullets.Count - 1; i >= 0; i--)
            {
                var b = World.Bullets[i];
                b.PrevPosition = b.Position;
                float k = g.Drag * Atmosphere.Density(b.Position.Y) / Atmosphere.SeaLevelDensity;
                float v = b.Velocity.Length();
                b.Velocity -= b.Velocity * (k * v * dt / (1f + k * v * dt));
                b.Velocity.Y -= SimMath.G * dt;
                b.Position += b.Velocity * dt;
                b.Age += dt;
                if (b.Age > g.Lifetime || b.Position.Y < World.Surface(b.Position)) World.Bullets.RemoveAt(i);
                else World.Bullets[i] = b;
            }
        }
    }
}
