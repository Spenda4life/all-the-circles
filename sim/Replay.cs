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
    /// no bot brain runs on playback, and nothing of the state is stored. Same machine and same build only (docs/decisions.md).
    /// </summary>
    public sealed class Replay
    {
        /// <summary>Format version, first thing after the magic. A change to the bytes or to what a tick means bumps it.</summary>
        public const int Version = 1;
        private const uint Magic = 0x52435441; // "ATCR"

        private const byte PitchBit = 1, RollBit = 2, YawBit = 4, ThrottleBit = 8, GunBit = 16, MissileBit = 32, FlareBit = 64;

        /// <summary>What builds the match: seed, team size, plans, people's jets and loadouts (as online, <see cref="MatchSetup"/>).</summary>
        public MatchStart Start;
        /// <summary><see cref="TuningFingerprint"/> when it was recorded.</summary>
        public ulong Fingerprint;
        /// <summary>Ticks recorded.</summary>
        public int Ticks;
        /// <summary>Per jet (index in <see cref="World.Aircraft"/>, which is its id): its input on each tick it was alive at the start of.</summary>
        public readonly List<List<ControlInput>> Inputs = new List<List<ControlInput>>();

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
        /// rather than play one that silently diverges.
        /// </summary>
        public World Build(Terrain terrain)
        {
            ulong now = TuningFingerprint();
            if (Fingerprint != now)
                throw new ReplayException($"replay was recorded with other tuning (fingerprint {Fingerprint:x16}, this build has {now:x16}); " +
                                          $"its shared tuned values were: {(string.IsNullOrEmpty(Start.Tuning) ? "(none, all defaults)" : Start.Tuning.Replace('\n', ';'))}");
            var w = MatchSetup.Create(Start, terrain);
            if (w.Aircraft.Count != Inputs.Count)
                throw new ReplayException($"replay has inputs for {Inputs.Count} jets, its start builds {w.Aircraft.Count}");
            for (int i = 0; i < w.Aircraft.Count; i++) w.Aircraft[i].Pilot = new ReplayPilot(Inputs[i]);
            return w;
        }

        // ------------------------------------------------------------------ bytes

        /// <summary>
        /// Header (magic, version, tuning fingerprint, ticks, the match start), then each jet's inputs, deflated. An input is a
        /// byte of flags (which stick axes changed since the jet's last tick, and the three buttons) and the changed axes as
        /// raw float bits: lossless, since a rounded stick would fly a different match.
        /// </summary>
        public byte[] ToBytes()
        {
            var body = new MemoryStream();
            using (var z = new DeflateStream(body, CompressionLevel.Optimal, leaveOpen: true))
            using (var w = new BinaryWriter(z))
            {
                foreach (var jet in Inputs)
                {
                    w.Write(jet.Count);
                    var prev = new ControlInput();
                    foreach (var c in jet)
                    {
                        int flags = (Changed(c.Pitch, prev.Pitch) ? PitchBit : 0) | (Changed(c.Roll, prev.Roll) ? RollBit : 0)
                                  | (Changed(c.Yaw, prev.Yaw) ? YawBit : 0) | (Changed(c.Throttle, prev.Throttle) ? ThrottleBit : 0)
                                  | (c.FireGun ? GunBit : 0) | (c.FireMissile ? MissileBit : 0) | (c.Flares ? FlareBit : 0);
                        w.Write((byte)flags);
                        if ((flags & PitchBit) != 0) w.Write(Bits(c.Pitch) ^ Bits(prev.Pitch));
                        if ((flags & RollBit) != 0) w.Write(Bits(c.Roll) ^ Bits(prev.Roll));
                        if ((flags & YawBit) != 0) w.Write(Bits(c.Yaw) ^ Bits(prev.Yaw));
                        if ((flags & ThrottleBit) != 0) w.Write(Bits(c.Throttle) ^ Bits(prev.Throttle));
                        prev = c;
                    }
                }
            }

            var start = new ByteWriter();
            Start.Write(start);
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Magic);
                w.Write((ushort)Version);
                w.Write(Fingerprint);
                w.Write(Ticks);
                w.Write(start.Length);
                w.Write(start.Buffer, 0, start.Length);
                w.Write((byte)Inputs.Count);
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
                var replay = new Replay { Fingerprint = r.ReadUInt64(), Ticks = r.ReadInt32() };
                int startLength = r.ReadInt32();
                var startBytes = r.ReadBytes(startLength);
                var sr = new ByteReader(startBytes, startBytes.Length);
                replay.Start = MatchStart.Read(ref sr);
                if (startBytes.Length != startLength || !sr.Ok) throw new ReplayException("replay is cut short (in its match start)");
                int jets = r.ReadByte();

                using var z = new BinaryReader(new DeflateStream(r.BaseStream, CompressionMode.Decompress));
                for (int j = 0; j < jets; j++)
                {
                    int n = z.ReadInt32();
                    if (n < 0 || n > replay.Ticks) throw new ReplayException($"replay jet {j} has {n} inputs for {replay.Ticks} ticks");
                    var list = new List<ControlInput>(n);
                    var c = new ControlInput();
                    for (int i = 0; i < n; i++)
                    {
                        int flags = z.ReadByte();
                        if ((flags & PitchBit) != 0) c.Pitch = BitConverter.Int32BitsToSingle(z.ReadInt32() ^ Bits(c.Pitch));
                        if ((flags & RollBit) != 0) c.Roll = BitConverter.Int32BitsToSingle(z.ReadInt32() ^ Bits(c.Roll));
                        if ((flags & YawBit) != 0) c.Yaw = BitConverter.Int32BitsToSingle(z.ReadInt32() ^ Bits(c.Yaw));
                        if ((flags & ThrottleBit) != 0) c.Throttle = BitConverter.Int32BitsToSingle(z.ReadInt32() ^ Bits(c.Throttle));
                        c.FireGun = (flags & GunBit) != 0;
                        c.FireMissile = (flags & MissileBit) != 0;
                        c.Flares = (flags & FlareBit) != 0;
                        list.Add(c);
                    }
                    replay.Inputs.Add(list);
                }
                return replay;
            }
            catch (Exception e) when (e is EndOfStreamException || e is InvalidDataException)
            {
                throw new ReplayException("replay is cut short or corrupt: " + e.Message);
            }
        }

        private static int Bits(float v) => BitConverter.SingleToInt32Bits(v);
        private static bool Changed(float a, float b) => Bits(a) != Bits(b);
    }

    /// <summary>
    /// Records a match for <see cref="Replay"/>. Make it before the first tick and call <see cref="Capture"/> after each
    /// <see cref="World.Tick"/>: it reads each jet's <see cref="Aircraft.Input"/>, which the tick's pilots just set, so it
    /// needs no hook in the world and changes nothing with recording off.
    /// </summary>
    public sealed class ReplayRecorder
    {
        public readonly Replay Replay;
        private readonly World _world;
        private readonly bool[] _alive; // alive at the start of the next tick: only those jets' pilots think in it
        private int _lastTick;

        public ReplayRecorder(MatchStart start, World world)
        {
            _world = world;
            Replay = new Replay { Start = start, Fingerprint = Replay.TuningFingerprint() };
            _alive = new bool[world.Aircraft.Count];
            for (int i = 0; i < _alive.Length; i++)
            {
                _alive[i] = world.Aircraft[i].Alive;
                Replay.Inputs.Add(new List<ControlInput>());
            }
            _lastTick = world.Ticks;
        }

        /// <summary>Stores the inputs the tick just flown used. A tick that didn't run (the match was over) stores nothing.</summary>
        public void Capture()
        {
            if (_world.Ticks == _lastTick) return;
            _lastTick = _world.Ticks;
            Replay.Ticks++;
            for (int i = 0; i < _alive.Length; i++)
            {
                var a = _world.Aircraft[i];
                if (_alive[i]) Replay.Inputs[i].Add(a.Input);
                _alive[i] = a.Alive;
            }
        }
    }

    /// <summary>Flies a jet from a recording: each tick it thinks in, the next recorded input. No bot brain runs.</summary>
    public sealed class ReplayPilot : IPilot
    {
        private readonly List<ControlInput> _inputs;
        private int _next;

        public ReplayPilot(List<ControlInput> inputs) { _inputs = inputs; }

        /// <summary>Ticks it was asked for past the end of the recording (only when a playback has diverged).</summary>
        public int Overrun;

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            if (_next < _inputs.Count) { input = _inputs[_next++]; return; }
            Overrun++; // hold the last stick, fire nothing
            input.FireGun = input.FireMissile = input.Flares = false;
        }
    }
}
