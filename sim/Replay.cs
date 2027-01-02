using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Sim
{
    /// <summary>A recording this build can't play: a different format version or tuning, or broken bytes.</summary>
    public sealed class ReplayException : Exception
    {
        public ReplayException(string message) : base(message) { }
    }

    /// <summary>
    /// A match as its start plus every jet's input on every tick (issue #65). The sim is deterministic on one machine, so
    /// rebuilding the world from <see cref="Start"/> and flying each jet from its inputs gives the same match bit for bit:
    /// no bot brain runs on playback, and the state is not stored, only a hash of it once a second (<see cref="Checkpoints"/>,
    /// issue #94) so a playback can tell whether it stayed true. Same build only: the header names the commit that made it
    /// (docs/decisions.md).
    /// </summary>
    public sealed class Replay
    {
        /// <summary>Format version, first thing after the magic. A change to the bytes or to what a tick means bumps it.</summary>
        public const int Version = 73; // 73: a trial copy, 104 flares as well; 72: a trial copy, a jet's missile has a live fuse only from 1.75 s; 71: a missile swings onto its target in a launch phase; 68: lock builds by the angle between the two noses, none near nose to nose, and as fast anywhere in a wider cone (66, 67 and 70 are other branches'); 66: the rate jet's lift curve rounds over smoothly past 24 degrees, and a stalled wing keeps more of its lift, and the rate jet pulls 12 g with the limiter off; 65: the rate jet rolls at 300 deg/s; 64: too slow for its gate, a full pull always wins speed back; 63: a gate never touches the pilot's burner, and the limiter off gives full dry power; 62: a player's full pull is caught at the best rate or best radius gate; 61: the radius jet 12% heavier, with more dry thrust, and thrust set by weight; 60: the radius jet's normal pull holds its tightest circle; 59: both jets heavier and the rate jet at 9.5 g; 58: stronger flares: 60 beat a full lock however the jet flies, about 24 in a hard pull; 57: a normal pull may find the best held turn; 54: the new map and its start spots; 53: a missile needs the lock tone to fire; 52: the rate jet's 20% weaker engine; 51: a flare burst grows on each missile by itself, flares go by how hard the jet pulls, and lock by distance; 50: 25 gun hits kill, and the auto aim locks on in half the time and draws the cone in tighter; 48: flares weigh nothing on the jet, and a mid-air between the last jets is a draw; 46: a gun round does the same damage at any distance, in a cone the auto aim draws in; 45: a free-for-all's jets come back, first to 5 kills wins; 44: the gun's auto aim; 43: every enemy within 2 NM in line of sight is known, all round, with no blind spot behind the tail, and ground hides one that near too; 42: a gun round's damage falls with distance and ends at 2,000 ft, and bots hold fire beyond its reach; 41: missiles weigh nothing and have no drag while the jet carries them; 40: the rate jet's 10% weaker engine and the radius jet's 10% stronger one, and thrust fading faster from 36,000 ft; 39: the nose answers more gently at low speed; 38: a full pull stops at a share of the jet's own critical angle; 37: bombs with a braking tail; 36: attack and defend's defenders and carrier group start on headings of their own, its first ground sweep at 30 s, and a full second round; 35: attack and defend's bombs, island chain and nearer start; 34: SAM sites come up ring by ring and stay; 33: flares do nothing from 1.5 NM; 32: a missile loses lock only to the g its target's own turn makes it need, and its target moves between its steps; 31: ground blocks the jets' radar and their locks, a resolution cell for each kind of radar, a ground radar beam that goes round, and bot wingmen closer in; 30: lock builds out to 8.1 NM; 29: flares fade with the missile's distance and a held burst keeps growing; 28: each jet's main derivatives as curves over angle of attack; 26: SAM trucks need line of sight, and hunt a jet the ground hides; 25: no time limit, SAM trucks that come up nearer and nearer the middle, and a winner when the last jets go down together; 24: the radius jet's wing back to 22's; 23: the radius jet's wing 10% smaller than it was before 22; 22: the radius jet's 5% smaller wing; 21: the heavier jets and the rate jet's smaller wing; 20: the radius jet's higher critical angle; 19: each jet's own aerodynamics and flight computer, the stall from flow separation, and the rate jet's faster roll; 18: the rate jet's stronger engine; 17: the match start says which round of attack and defend and how the first ended; 16: the match start says attack and defend; 15: the lock rework, four missiles, 120 flares; and mobile SAM sites; 14: no wing rock, and the slow rudder does not overshoot; 13: the gradual stall; 12: no pylons in the match start; 11: a missile beaten by a flare flies at it, and can't hurt the jet that beat it; 10: an input names the designated enemy, the only one missiles lock; 9: the match start says how good the bots are; 8: the match start says a free-for-all's size; 7: where each player looked and what they designated (Views); 6: the match start names each person's jet
        private const uint Magic = 0x52435441; // "ATCR"
        /// <summary>Ticks between two <see cref="Checkpoints"/>: one a second.</summary>
        public const int CheckpointTicks = (int)SimConfig.TickRate;

        /// <summary>More session records than any match could make: a guard against broken bytes.</summary>
        private const int MaxSessionRecords = 1 << 16;

        private const byte PitchBit = 1, RollBit = 2, ThrottleBit = 8, OverPullBit = 4 /* yaw before version 3 */, GunBit = 16, MissileBit = 32, FlareBit = 64, DelayBit = 128;
        private const int DesignatedBit = 256, HoldTurnBit = 512;

        /// <summary>What builds the match: seed, team size, plans, people's jets (as online, <see cref="MatchSetup"/>).</summary>
        public MatchStart Start;
        /// <summary><see cref="TuningFingerprint"/> when it was recorded.</summary>
        public ulong Fingerprint;
        /// <summary>The git commit of the build that recorded it (<see cref="BuildInfo.Commit"/>).</summary>
        public string Commit = BuildInfo.Commit;
        /// <summary>The network protocol version of that build (<see cref="NetConfig.ProtocolVersion"/>).</summary>
        public int Protocol = NetConfig.ProtocolVersion;
        /// <summary>Ticks recorded.</summary>
        public int Ticks;
        /// <summary>The world had a <see cref="PoseHistory"/> (the online host's lag compensation): playback keeps one too.</summary>
        public bool LagCompensation;
        /// <summary>Each jet's name as it flew (they appear in event texts, which the state hash covers).</summary>
        public readonly List<string> Names = new List<string>();
        /// <summary>Per jet (index in <see cref="World.Aircraft"/>, which is its id): its input on each tick it was alive at the start of.</summary>
        public readonly List<List<ControlInput>> Inputs = new List<List<ControlInput>>();
        /// <summary>
        /// Alongside <see cref="Inputs"/>: the jet's <see cref="Aircraft.ViewDelay"/> after that tick (how far back its gun
        /// rounds look for hits; set by a remote player's pilot on the host, 0 otherwise).
        /// </summary>
        public readonly List<List<float>> ViewDelays = new List<List<float>>();
        /// <summary>
        /// Per jet, every <see cref="ViewTicks"/> ticks from tick 0: where its player looked and what they had designated
        /// (version 7). Playback ignores it; the debrief shows each jet's HUD with it. A bot's, or a dead jet's, has no
        /// <see cref="PilotView.Person"/>.
        /// </summary>
        public readonly List<List<PilotView>> Views = new List<List<PilotView>>();
        /// <summary>Ticks between two <see cref="Views"/>: the debrief's own samples, 10 a second.</summary>
        public const int ViewTicks = Debrief.SampleTicks;
        /// <summary><see cref="StateHash"/> of the world after every <see cref="CheckpointTicks"/> ticks, the first at tick 0.</summary>
        public readonly List<ulong> Checkpoints = new List<ulong>();
        /// <summary>
        /// The online host's changes of who flies a seat, in the order they happened (version 5, issue #152): what the debrief
        /// lists as drops, bot takeovers and returns. Empty offline. Never fed to the sim: playback ignores it.
        /// </summary>
        public readonly List<SessionRecord> Session = new List<SessionRecord>();

        /// <summary>
        /// Every value that changes a match (the dev menu's shared tunables, by key, and the tick rate) folded into a hash. A
        /// recording made with other values would diverge, so playback refuses it.
        /// </summary>
        public static ulong TuningFingerprint()
        {
            var h = new Fnv();
            h.Add(SimConfig.TickRate);
            foreach (var t in Tuning.All)
                if (!t.Local) { h.Add(t.Key); h.Add(t.Get()); }
            return h.Value;
        }

        /// <summary>
        /// Builds the recorded match with every jet flown from the recording. Refuses a recording made with other tuning,
        /// rather than play one that silently diverges: <see cref="UseItsTuning"/> first puts the recording's own in place.
        /// </summary>
        public World Build(Terrain terrain)
        {
            ulong now = TuningFingerprint();
            if (!TuningInPlace)
                throw new ReplayException($"replay was recorded with other tuning (fingerprint {Fingerprint:x16}, this build has {now:x16}); " +
                                          $"its shared tuned values were: {(string.IsNullOrEmpty(Start.Tuning) ? "(none, all defaults)" : Start.Tuning.Replace('\n', ';'))}");
            var w = MatchSetup.Create(Start, terrain);
            if (w.Aircraft.Count != Inputs.Count)
                throw new ReplayException($"replay has inputs for {Inputs.Count} jets, its start builds {w.Aircraft.Count}");
            for (int i = 0; i < w.Aircraft.Count; i++)
            {
                var a = w.Aircraft[i];
                if (i < Names.Count && Names[i] != null) a.Name = Names[i];
                a.Pilot = new ReplayPilot(Inputs[i], i < ViewDelays.Count ? ViewDelays[i] : null);
            }
            if (LagCompensation) w.History = new PoseHistory(w);
            return w;
        }

        /// <summary>Puts the recording's shared tuning in place of this process's (as an online client takes the host's).</summary>
        public void UseItsTuning()
        {
            Tuning.ImportShared(Start.Tuning);
            _taken = TuningFingerprint();
        }
        private ulong? _taken;

        /// <summary>
        /// This process flies the recording's values: the same fingerprint, or its own values as <see cref="UseItsTuning"/>
        /// put them in. Those are the host's even if a last bit differs, so that never keeps a friend out of a debrief; the
        /// checkpoints say whether the playback is the match.
        /// </summary>
        public bool TuningInPlace => TuningFingerprint() is var now && (now == Fingerprint || now == _taken);

        /// <summary>What <see cref="Play"/> found.</summary>
        public sealed class Playback
        {
            /// <summary>The world at the end of the playback.</summary>
            public World World;
            /// <summary>Checkpoints compared, and the index (= second) of the first that differed, or -1.</summary>
            public int Compared, FirstDiverged = -1;
            /// <summary>Every event of the playback with the tick it happened on (radar sweeps left out).</summary>
            public readonly List<(int Tick, SimEvent Event)> Events = new List<(int, SimEvent)>();
            public bool Held => FirstDiverged < 0;
        }

        /// <summary>
        /// Builds the match (<see cref="Build"/>), flies every recorded tick and compares each checkpoint. Goes on past a
        /// difference, so the events of a playback that diverged are still there to read. <paramref name="begin"/> sees the
        /// world as built, <paramref name="afterTick"/> the world after each tick with that tick's events still in it (the
        /// debrief reads the match this way); neither may change it.
        /// </summary>
        public Playback Play(Terrain terrain, Action<World> afterTick = null, Action<World> begin = null)
        {
            var p = new Playback { World = Build(terrain) };
            var w = p.World;
            Check(p, 0);
            begin?.Invoke(w);
            for (int i = 0; i < Ticks && w.State == MatchState.Running; i++)
            {
                w.Tick(SimConfig.Dt);
                (w.History as PoseHistory)?.Record();
                if (w.Ticks % CheckpointTicks == 0) Check(p, w.Ticks / CheckpointTicks);
                afterTick?.Invoke(w);
                foreach (var e in w.Events) if (e.Type != SimEventType.Sweep) p.Events.Add((w.Ticks, e));
                w.Events.Clear();
            }
            return p;
        }

        private void Check(Playback p, int k)
        {
            if (k >= Checkpoints.Count) return;
            p.Compared++;
            if (p.FirstDiverged < 0 && StateHash.Of(p.World) != Checkpoints[k]) p.FirstDiverged = k;
        }

        // ------------------------------------------------------------------ bytes

        /// <summary>
        /// Header (magic, version, tuning fingerprint, protocol version, commit, ticks, checkpoint interval, flags, the match
        /// start, the jets' names), then deflated: each jet's inputs, each jet's views (a byte that says what changed, then
        /// that), then the session records (tick, kind, seat, a flag byte, name), then the checkpoints. An input is two bytes of flags (which
        /// stick axes and whether the view delay and the designated enemy changed since the jet's last tick, and the buttons) and the changed
        /// values as raw float bits: lossless, since a rounded stick would fly a different match.
        /// </summary>
        public byte[] ToBytes()
        {
            var body = new MemoryStream();
            using (var z = new DeflateStream(body, CompressionLevel.Optimal, leaveOpen: true))
            using (var w = new BinaryWriter(z))
            {
                for (int j = 0; j < Inputs.Count; j++)
                {
                    var jet = Inputs[j];
                    var delays = j < ViewDelays.Count ? ViewDelays[j] : null;
                    w.Write(jet.Count);
                    var prev = new ControlInput();
                    float prevDelay = 0f;
                    for (int i = 0; i < jet.Count; i++)
                    {
                        var c = jet[i];
                        float delay = delays != null && i < delays.Count ? delays[i] : 0f;
                        int flags = (Changed(c.Pitch, prev.Pitch) ? PitchBit : 0) | (Changed(c.Roll, prev.Roll) ? RollBit : 0)
                                  | (Changed(c.Throttle, prev.Throttle) ? ThrottleBit : 0)
                                  | (c.FireGun ? GunBit : 0) | (c.FireMissile ? MissileBit : 0) | (c.Flares ? FlareBit : 0) | (c.OverPull ? OverPullBit : 0)
                                  | (Changed(delay, prevDelay) ? DelayBit : 0) | (c.Designated != prev.Designated ? DesignatedBit : 0) | (c.HoldTurn ? HoldTurnBit : 0);
                        w.Write((ushort)flags);
                        if ((flags & PitchBit) != 0) w.Write(Bits(c.Pitch) ^ Bits(prev.Pitch));
                        if ((flags & RollBit) != 0) w.Write(Bits(c.Roll) ^ Bits(prev.Roll));
                        if ((flags & ThrottleBit) != 0) w.Write(Bits(c.Throttle) ^ Bits(prev.Throttle));
                        if ((flags & DelayBit) != 0) w.Write(Bits(delay) ^ Bits(prevDelay));
                        if ((flags & DesignatedBit) != 0) w.Write((byte)c.Designated);
                        prev = c;
                        prevDelay = delay;
                    }
                }
                for (int j = 0; j < Inputs.Count; j++)
                {
                    int n = j < Views.Count ? Views[j].Count : 0;
                    w.Write(n);
                    var prev = PilotView.None;
                    for (int i = 0; i < n; i++)
                    {
                        var v = Views[j][i];
                        int changed = (v.Picks != prev.Picks ? 1 : 0) | (v.Yaw != prev.Yaw ? 2 : 0) | (v.Pitch != prev.Pitch ? 4 : 0) | (v.Camera != prev.Camera ? 8 : 0);
                        w.Write((byte)changed);
                        if ((changed & 1) != 0) w.Write(v.Picks);
                        if ((changed & 2) != 0) w.Write(v.Yaw);
                        if ((changed & 4) != 0) w.Write(v.Pitch);
                        if ((changed & 8) != 0) w.Write(v.Camera);
                        prev = v;
                    }
                }
                w.Write(Session.Count);
                foreach (var e in Session)
                {
                    w.Write(e.Tick);
                    w.Write((byte)e.Kind);
                    w.Write((byte)e.Seat);
                    w.Write((byte)(e.BotFlies ? 1 : 0));
                    w.Write(e.Name ?? "");
                }
                w.Write(Checkpoints.Count);
                foreach (ulong h in Checkpoints) w.Write(h);
            }

            var start = new ByteWriter();
            Start.Write(start);
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Magic);
                w.Write((ushort)Version);
                w.Write(Fingerprint);
                w.Write((ushort)Protocol);
                w.Write(Commit ?? "unknown");
                w.Write(Ticks);
                w.Write(CheckpointTicks);
                w.Write((byte)(LagCompensation ? 1 : 0));
                w.Write(start.Length);
                w.Write(start.Buffer, 0, start.Length);
                w.Write((byte)Inputs.Count);
                for (int j = 0; j < Inputs.Count; j++) w.Write(j < Names.Count && Names[j] != null ? Names[j] : "");
                body.Position = 0;
                body.CopyTo(ms);
            }
            return ms.ToArray();
        }

        /// <summary>Reads <see cref="ToBytes"/>. Refuses another format version, and bytes that aren't a whole recording.</summary>
        public static Replay FromBytes(byte[] data)
        {
            try
            {
                using var r = new BinaryReader(new MemoryStream(data));
                if (r.ReadUInt32() != Magic) throw new ReplayException("not a replay (no ATCR header)");
                int version = r.ReadUInt16();
                if (version != Version) throw new ReplayException($"replay format version {version}; this build plays version {Version} only");
                var replay = new Replay { Fingerprint = r.ReadUInt64(), Protocol = r.ReadUInt16(), Commit = r.ReadString(), Ticks = r.ReadInt32() };
                int every = r.ReadInt32();
                if (every != CheckpointTicks) throw new ReplayException($"replay has a checkpoint every {every} ticks; this build checks every {CheckpointTicks}");
                replay.LagCompensation = (r.ReadByte() & 1) != 0;
                int startLength = r.ReadInt32();
                var startBytes = r.ReadBytes(startLength);
                var sr = new ByteReader(startBytes, startBytes.Length);
                replay.Start = MatchStart.Read(ref sr);
                if (startBytes.Length != startLength || !sr.Ok) throw new ReplayException("replay is cut short (in its match start)");
                int jets = r.ReadByte();
                for (int j = 0; j < jets; j++) replay.Names.Add(r.ReadString());

                using var z = new BinaryReader(new DeflateStream(r.BaseStream, CompressionMode.Decompress));
                for (int j = 0; j < jets; j++)
                {
                    int n = z.ReadInt32();
                    if (n < 0 || n > replay.Ticks) throw new ReplayException($"replay jet {j} has {n} inputs for {replay.Ticks} ticks");
                    var list = new List<ControlInput>(n);
                    var delays = new List<float>(n);
                    var c = new ControlInput();
                    float delay = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        int flags = z.ReadUInt16();
                        if ((flags & PitchBit) != 0) c.Pitch = BitConverter.Int32BitsToSingle(z.ReadInt32() ^ Bits(c.Pitch));
                        if ((flags & RollBit) != 0) c.Roll = BitConverter.Int32BitsToSingle(z.ReadInt32() ^ Bits(c.Roll));
                        if ((flags & ThrottleBit) != 0) c.Throttle = BitConverter.Int32BitsToSingle(z.ReadInt32() ^ Bits(c.Throttle));
                        if ((flags & DelayBit) != 0) delay = BitConverter.Int32BitsToSingle(z.ReadInt32() ^ Bits(delay));
                        if ((flags & DesignatedBit) != 0) c.Designated = z.ReadByte();
                        c.FireGun = (flags & GunBit) != 0;
                        c.FireMissile = (flags & MissileBit) != 0;
                        c.Flares = (flags & FlareBit) != 0;
                        c.OverPull = (flags & OverPullBit) != 0;
                        c.HoldTurn = (flags & HoldTurnBit) != 0;
                        list.Add(c);
                        delays.Add(delay);
                    }
                    replay.Inputs.Add(list);
                    replay.ViewDelays.Add(delays);
                }
                for (int j = 0; j < jets; j++)
                {
                    int n = z.ReadInt32();
                    if (n < 0 || n > replay.Ticks / ViewTicks + 1) throw new ReplayException($"replay jet {j} has {n} views for {replay.Ticks} ticks");
                    var list = new List<PilotView>(n);
                    var v = PilotView.None;
                    for (int i = 0; i < n; i++)
                    {
                        int changed = z.ReadByte();
                        ushort picks = (changed & 1) != 0 ? z.ReadUInt16() : v.Picks;
                        short yaw = (changed & 2) != 0 ? z.ReadInt16() : v.Yaw, pitch = (changed & 4) != 0 ? z.ReadInt16() : v.Pitch;
                        byte camera = (changed & 8) != 0 ? z.ReadByte() : v.Camera;
                        v = PilotView.Of(picks, yaw, pitch, camera);
                        list.Add(v);
                    }
                    replay.Views.Add(list);
                }
                int records = z.ReadInt32();
                if (records < 0 || records > MaxSessionRecords) throw new ReplayException($"replay has {records} session records");
                for (int i = 0; i < records; i++)
                {
                    var e = new SessionRecord { Tick = z.ReadInt32(), Kind = (SessionEventKind)z.ReadByte(), Seat = z.ReadByte(), BotFlies = (z.ReadByte() & 1) != 0, Name = z.ReadString() };
                    if (e.Tick < 0 || e.Tick > replay.Ticks || e.Kind > SessionEventKind.FlyingAgain || e.Seat >= jets)
                        throw new ReplayException($"replay session record {i} ({e}) does not fit its {replay.Ticks} ticks and {jets} jets");
                    replay.Session.Add(e);
                }
                int checkpoints = z.ReadInt32();
                if (checkpoints < 0 || checkpoints > replay.Ticks / CheckpointTicks + 1)
                    throw new ReplayException($"replay has {checkpoints} checkpoints for {replay.Ticks} ticks");
                for (int i = 0; i < checkpoints; i++) replay.Checkpoints.Add(z.ReadUInt64());
                return replay;
            }
            catch (Exception e) when (e is EndOfStreamException || e is InvalidDataException || e is FormatException)
            {
                throw new ReplayException("replay is cut short or corrupt: " + e.Message);
            }
        }

        private static int Bits(float v) => BitConverter.SingleToInt32Bits(v);
        private static bool Changed(float a, float b) => Bits(a) != Bits(b);
    }

    /// <summary>
    /// Records a match for <see cref="Replay"/>. Make it before the first tick (and after the world gets its
    /// <see cref="World.History"/>, if it has one), and call <see cref="Capture"/> after each <see cref="World.Tick"/>, before
    /// <see cref="World.Events"/> is cleared (it is cleared every tick, as a playback does). It reads each jet's
    /// <see cref="Aircraft.Input"/>, which the tick's pilots just set, so it needs no hook in the world and changes nothing:
    /// no random draws, no writes.
    /// </summary>
    public sealed class ReplayRecorder
    {
        public readonly Replay Replay;
        private readonly World _world;
        private readonly bool[] _alive; // alive at the start of the next tick: only those jets' pilots think in it
        private int _lastTick;
        private readonly int _startTick;

        /// <summary>
        /// The shared tuning changed during the match, so the recording stopped at the last tick flown with the old values
        /// (a playback would diverge after it). <see cref="Capture"/> then records nothing more.
        /// </summary>
        public bool StoppedByTuning { get; private set; }

        public ReplayRecorder(MatchStart start, World world)
        {
            _world = world;
            Replay = new Replay { Start = start, Fingerprint = Replay.TuningFingerprint(), LagCompensation = world.History is PoseHistory };
            _alive = new bool[world.Aircraft.Count];
            for (int i = 0; i < _alive.Length; i++)
            {
                _alive[i] = world.Aircraft[i].Alive;
                Replay.Names.Add(world.Aircraft[i].Name);
                Replay.Inputs.Add(new List<ControlInput>());
                Replay.ViewDelays.Add(new List<float>());
                Replay.Views.Add(new List<PilotView> { ViewOf(world.Aircraft[i]) });
            }
            Replay.Checkpoints.Add(StateHash.Of(world));
            _lastTick = _startTick = world.Ticks;
        }

        /// <summary>
        /// The recording, taken for writing: with the online host's <paramref name="session"/> records
        /// (<see cref="OnlineHost.SessionEvents"/>; null offline) put in it, each at its tick counted from the recording's
        /// start, and those after the last tick recorded (a recording stopped by a tuning change) left out. Call it each time
        /// the recording is written; it replaces what an earlier call put in.
        /// </summary>
        public Replay Finish(IReadOnlyList<SessionRecord> session)
        {
            Replay.Session.Clear();
            if (session != null)
                foreach (var e in session)
                {
                    var r = e;
                    r.Tick -= _startTick;
                    if (r.Tick >= 0 && r.Tick <= Replay.Ticks) Replay.Session.Add(r);
                }
            return Replay;
        }

        /// <summary>Only a person's: a jet nobody ever wrote a view for reads as straight ahead with nothing designated.</summary>
        private static PilotView ViewOf(Aircraft a) => a.Alive && a.PilotView.Person ? a.PilotView : PilotView.None;

        /// <summary>
        /// Stores the inputs the tick just flown used, and the state hash every <see cref="Replay.CheckpointTicks"/> ticks. A
        /// tick that didn't run (the match was over) stores nothing; nor does one flown with other shared tuning than the
        /// recording's (it stops there, <see cref="StoppedByTuning"/>).
        /// </summary>
        public void Capture()
        {
            if (StoppedByTuning || _world.Ticks == _lastTick) return;
            // The dev menu changes values between ticks, so the tick just flown already used the new ones.
            if (Replay.TuningFingerprint() != Replay.Fingerprint) { StoppedByTuning = true; return; }
            _lastTick = _world.Ticks;
            Replay.Ticks++;
            for (int i = 0; i < _alive.Length; i++)
            {
                var a = _world.Aircraft[i];
                if (_alive[i])
                {
                    Replay.Inputs[i].Add(a.Input);
                    Replay.ViewDelays[i].Add(a.ViewDelay);
                }
                _alive[i] = a.Alive;
                if (Replay.Ticks % Replay.ViewTicks == 0) Replay.Views[i].Add(ViewOf(a));
            }
            if (Replay.Ticks % Replay.CheckpointTicks == 0) Replay.Checkpoints.Add(StateHash.Of(_world));
        }
    }

    /// <summary>Flies a jet from a recording: each tick it thinks in, the next recorded input (and view delay). No bot brain runs.</summary>
    public sealed class ReplayPilot : IPilot
    {
        private readonly List<ControlInput> _inputs;
        private readonly List<float> _delays;
        private int _next;

        public ReplayPilot(List<ControlInput> inputs, List<float> viewDelays = null) { _inputs = inputs; _delays = viewDelays; }

        /// <summary>Ticks it was asked for past the end of the recording (only when a playback has diverged).</summary>
        public int Overrun;

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            if (_next < _inputs.Count)
            {
                if (_delays != null && _next < _delays.Count) self.ViewDelay = _delays[_next];
                input = _inputs[_next++];
                return;
            }
            Overrun++; // hold the last stick, fire nothing
            input.FireGun = input.FireMissile = input.Flares = false;
        }
    }
}
