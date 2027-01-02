using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace AllTheCircles.Sim.Net
{
    /// <summary>Numbers for online play (docs/network.md). Snapshot rate and interpolation are in <see cref="SimConfig"/>.</summary>
    public static class NetConfig
    {
        /// <summary>Bump whenever a packet changes shape or the sim changes in a way that breaks prediction.</summary>
        public const ushort ProtocolVersion = 93; // 93: a trial copy, 104 flares as well; 92: a trial copy, a jet's missile has a live fuse only from 1.75 s; 91: a missile swings onto its target in a launch phase, and its dev values; 86: lock builds by the angle between the two noses, none near nose to nose, and as fast anywhere in a wider cone, and its dev values (84, 85 and 90 are other branches'); 84: the rate jet's lift curve rounds over smoothly past 24 degrees, and a stalled wing keeps more of its lift, and the rate jet pulls 12 g with the limiter off (both ends must fly the same jet); 83: the rate jet rolls at 300 deg/s (both ends must fly the same jet); 82: too slow for its gate, a full pull always wins speed back (both ends must fly the same jet); 81: a gate never touches the pilot's burner, and the limiter off gives full dry power (both ends must fly the same jet); 80: a player's full pull is caught at the best rate or best radius gate, with the throttle in the computer's hands, and the gate in the own jet's state; 79: the radius jet 12% heavier, with more dry thrust (both ends must fly the same jet), and dev values for thrust to weight in place of thrust; 78: the radius jet's normal pull holds its tightest circle, not its fastest turn (both ends work the pull out); 77: both jets heavier and the rate jet at 9.5 g (both ends must fly the same jet); 76: stronger flares (the shared values travel as steps from the defaults, so both ends must have the same ones); 75: an input says whether its normal pull finds the best held turn, and its dev value; 72: the new map and its start spots (both ends must have the same ground); 71: a missile needs the lock tone to fire; 70: the bots' reaction delays among the dev values, and five sliders nothing read gone; 69: the rate jet's engine 20% weaker (both ends must fly the same jet); 68: a flare burst grows on each missile by itself, flares go by how hard the jet pulls, and lock by distance, and their dev values; 67: 25 gun hits kill, and the auto aim locks on in half the time and draws the cone in tighter (shared F1 values); 65: flares weigh nothing on the jet, and a mid-air between the last jets is a draw; 63: a gun round does the same damage at any distance, in a cone the auto aim draws in; 62: a free-for-all's jets come back, first to 5 kills wins, and its SAM sites leave the middle alone until nobody comes back (both ends must know when a jet is back and where the sites are); 61: the gun's auto aim, its lock in the own jet's state and its F1 values; 60: every enemy within 2 NM in line of sight is known, all round, with no blind spot behind the tail, and ground hides one that near too, and fewer dev values (both ends must work out the same picture); 59: a gun round's damage falls with distance and ends at 2,000 ft (shared F1 values); 58: missiles weigh nothing and have no drag while the jet carries them (both ends must fly the same jet); 57: the rate jet's engine 10% weaker and the radius jet's 10% stronger, and thrust that fades faster from 36,000 ft (both ends must fly the same jet); 56: the nose answers more gently at low speed (both ends must fly the same jet); 55: a full pull stops at a share of the jet's own critical angle, and its dev value in place of the max angle of attack (both ends must fly the same jet); 54: bombs with a braking tail (a client's bomb mark must be the host's fall); 53: attack and defend's defenders and carrier group start on headings of their own, its first ground sweep at 30 s, and a second round that runs its full time (both ends must work out the same start); 52: bombs in attack and defend (a jet's count, a missile that only falls, two events), missiles don't lock its base, its island chain, starts at 15 NM and the carrier group at the island (both ends must have the same ground), and their dev values; 51: SAM sites come up ring by ring and stay, and their dev values; 50: flares do nothing from 1.5 NM, and its dev value; 49: a missile loses lock only to the g its target's own turn makes it need, and its target moves between its steps, and its dev values; 48: ground blocks the jets' radar and their locks, a radar floor over the ground and its dev value; the ground radar and the jets' radar each have their own resolution cell, and its dev value, and the ground radar's beam sees jets as it goes round (both ends must work out the same picture); 47: lock builds out to 8.1 NM; 46: flares fade with the missile's distance and a held burst keeps growing, and their dev values; 45: each jet's main stability and control derivatives as curves over angle of attack, and their dev values (both ends must fly the same jet); 43: SAM trucks need line of sight, and hunt a jet the ground hides; 42: no time limit, SAM trucks that come up nearer and nearer the middle, and their dev values; 41: the radius jet's wing back to 39's; 40: the radius jet's wing 10% smaller than it was before 39; 39: the radius jet's 5% smaller wing; 38: the heavier jets and the rate jet's smaller wing; 37: the radius jet's higher critical angle (both ends must fly the same jet); 36: each jet's own aerodynamics and flight computer (the rate jet rolls 30% faster), the wing's separated share in the own jet's state, and the match's dev values as steps from their defaults; 35: the rate jet's engine is 5% stronger (both ends must fly the same jet); 34: attack and defend over its own island in two rounds (the match start carries the round and how the first ended), a carrier group in place of the SAM trucks there; 33: attack and defend (in the lobby, the LAN reply and the match start), ground targets in a snapshot, missiles that track them and an event for one destroyed; 32: the lock rework (heat multiplies it, distance does not, firing keeps it, the pull it takes to follow the jet drains it), missiles track from any angle, four missiles and 120 flares, new dev values; and mobile SAM sites in place of the closing ring, their missiles and dev values; 31: no wing rock before the stall, a rudder that does not overshoot at low speed, and their dev values (both ends must fly the same jet); 30: past the alpha limit the jet flies through a deep buffet before it stalls, and its dev values (both ends must fly the same jet); 29: no pylons in the hello, the lobby, the match start or a jet's state, and fewer dev values; 28: a missile beaten by a flare turns for it and bursts there (a new event), and a beaten one can't hurt the jet that beat it; 27: the radius jet's stronger burner boost, and its dev value (both ends must fly the same jet); 26: missiles lock only the enemy an input designates, from any aspect, and new threat numbers; 25: the jets drawn from model files, so new mid-air hulls (a replay must play back with the shapes it was flown with); 24: the bots' difficulty, in the lobby and the match start; 23: the burner's boost, and its threat building for as long as it is held (both ends must fly the same jet); 22: an input's throttle goes down to -2, the speed brake (both ends must fly the same jet); 21: the start spot drawn from the seed and the new mountains (both ends must have the same ground); 20: a tight formation is one radar contact, the first ground sweep at 10 s (both ends must work out the same picture); 19: the limiter off pulls past the g limit (both ends must fly the same jet); 18: free-for-all (its size in the lobby, the LAN reply and the match start; eight teams in a missile's bits); 17: an input carries where its player looks, their camera distance and what they designated (PilotView), for the debrief; 16: the stall's new airframe numbers (both ends must fly the same jet); 15: no fuel in a jet's state; 14: no map orders in inputs or snapshots; 13: threat (jets' lock and base threat, each missile's threat) with the stall latch; 12: the stall latch in the own jet's state, dev values indexed by a byte, or threat replaces the lock; 11: the host's debrief is sent to everyone watching (DebriefSync)
        /// <summary>
        /// From this protocol on, the hello, the Reject and the LAN reply start with the same fields in every later version
        /// (docs/network.md, "Same build only"): the protocol number, then the sender's <see cref="BuildId"/>. So a build can
        /// name any later one it refuses, and is refused by name in turn.
        /// </summary>
        public const ushort BuildPrefixSince = 7;
        public const int DefaultPort = 47800;
        public const int MaxPlayers = 8;
        public const int MaxPerTeam = 4;
        /// <summary>Jets in a free-for-all: with fewer than three it is a 1v1.</summary>
        public const int MinFreeForAll = 3, MaxFreeForAll = World.MaxTeams;
        /// <summary>Whether a free-for-all size read from the network can be one (0: a team match).</summary>
        public static bool FreeForAllOk(int jets) => jets == 0 || jets >= MinFreeForAll && jets <= MaxFreeForAll;
        public const int MaxNameLength = 16;
        /// <summary>Each input packet also carries this many earlier ticks, so one lost packet costs nothing.</summary>
        public const int InputRedundancy = 2;
        /// <summary>Seconds of silence before a peer counts as gone.</summary>
        public const double Timeout = 6.0;
        /// <summary>
        /// Seconds of silence a client in a match keeps asking to rejoin before it gives up (docs/network.md, "A friend who
        /// drops out"). It counts from the last packet heard, so it includes the <see cref="Timeout"/> before the retry.
        /// </summary>
        public const double RejoinWindow = 30.0;
        /// <summary>Lobby and hello packets per second (they repeat until things change).</summary>
        public const double LobbyRate = 4.0;
        public const int MaxEventsPerSnapshot = 24;
        /// <summary>
        /// The most UDP payload any packet may carry, either way (docs/decisions.md, 2026-12-07): under the 1,472 B an
        /// Ethernet MTU leaves, with room for VPN and tunnel headers, so no packet is ever split into IP fragments (losing
        /// either fragment loses the packet, and some routers drop fragments outright). A snapshot envelope fills up to here
        /// in a fixed order and leaves out the rest (<see cref="Snapshot.Write"/>).
        /// </summary>
        public const int MaxDatagram = 1200;
        /// <summary>Bytes of a snapshot envelope the events may take from missiles and rounds (room those don't need is theirs too); the first unconfirmed event always goes if it fits at all.</summary>
        public const int EventBytes = 240;
        /// <summary>
        /// Ticks between two gun hits by one jet on a ground target that are sent as events: ten a second, enough to keep its hit
        /// circle on. A jet is down after a few hits; a field takes hundreds, and four guns on it make events faster than a
        /// link confirms them, which would hold up every event behind them by seconds. The health is in the snapshot.
        /// </summary>
        public const int GroundHitTicks = 6;
        /// <summary>Longest event text or cause sent, in bytes (they are names and short phrases).</summary>
        public const int MaxEventText = 64;
        /// <summary>
        /// A gun round rides in this many snapshots after it is fired (it is young enough for all of them), so one lost
        /// snapshot loses no tracers. After that the client flies it alone.
        /// </summary>
        public const int RoundRepeat = 2;

        // Limits on what the host takes from the network (docs/network.md, "Packets the host doesn't trust"; docs/decisions.md).
        /// <summary>Inputs one packet may carry: the newest and the <see cref="InputRedundancy"/> before it. More: the packet is dropped.</summary>
        public const int MaxInputsPerPacket = InputRedundancy + 1;
        /// <summary>Inputs a peer may have waiting for the next tick; the rest of a burst is dropped.</summary>
        public const int MaxArrivedInputs = 64;
        /// <summary>Ticks ahead of the host an input may claim (10 s). Further ahead it could never be flown, so it is dropped.</summary>
        public const int MaxInputLead = 600;
        /// <summary>
        /// A snapshot more than this many ticks after the newest one a client has (10 s, longer than <see cref="Timeout"/>) can
        /// only be broken: dropped, so it can't freeze the client's clock far in the future.
        /// </summary>
        public const int MaxSnapshotJump = 600;
        /// <summary>Datagrams read per <c>Poll</c>; a flood waits in the socket (and overflows there) rather than stall a frame.</summary>
        public const int MaxPacketsPerPoll = 512;
        /// <summary>Games a LAN search lists at once.</summary>
        public const int MaxFoundGames = 32;

        // The host's replay sent to clients for the debrief (issue #139; docs/network.md, "The debrief online"; docs/decisions.md).
        /// <summary>Bytes of replay per <c>ReplayData</c> packet: with its 18-byte header well under <see cref="MaxDatagram"/>.</summary>
        public const int ReplayChunkBytes = 1024;
        /// <summary>The largest replay the host offers or a client takes (a full 4v4 match is under 1 MB).</summary>
        public const int MaxReplayBytes = 8 << 20;
        /// <summary>Chunk numbers in one ask, and chunks a client has in flight at once.</summary>
        public const int ReplayWindow = 32;
        /// <summary>Chunks a peer may have queued on the host; asks past it wait for the client to ask again.</summary>
        public const int ReplayQueue = 64;
        /// <summary>Seconds between a client's asks, and before it asks again for a chunk that didn't come.</summary>
        public const double ReplayAskInterval = 0.1, ReplayResend = 0.6;
        /// <summary>Seconds without a chunk or an answer before a client gives up on the download.</summary>
        public const double ReplayStall = 15.0;
        /// <summary>
        /// Seconds a client in a match goes without sending before it resends its last input: the results screen and the
        /// debrief don't step it, and the host drops a client it hasn't heard for <see cref="Timeout"/>.
        /// </summary>
        public const double KeepAlive = 0.25;
        /// <summary>
        /// Chunks a second the host sends one client (about 83 KB/s), and all clients together (about 125 KB/s, 1 Mbit/s):
        /// what a busy 4v4 match's snapshots took to seven friends (20 a second of up to 930 bytes each), so a link that
        /// carried the match carries this beside the lobby's few packets.
        /// </summary>
        public const double ReplayPeerRate = 80, ReplayHostRate = 120;
    }

    public enum PacketType : byte
    {
        // client -> host
        Hello = 1,      // join, the player's lobby choices and seat token; repeated while in the lobby or reconnecting
        Input = 2,      // the latest ticks of stick (InputMessage), event ack
        Bye = 3,
        Discover = 4,   // broadcast on the LAN: is anyone hosting?
        ReplayAsk = 5,  // chunks of the host's replay of the last match (issue #139)
        Punch = 6,      // host -> a friend's router (HolePunch): opens the host's router for that friend; whoever gets it ignores it
        // host -> client
        Lobby = 10,
        Snapshot = 11,  // who is a person, events, then a Snapshot
        Reject = 12,
        Closed = 13,    // the host stopped hosting
        DiscoverReply = 14,
        ReplayData = 15, // a chunk of the replay, or that there is none (yet)
        DebriefSync = 16, // the host's debrief viewer, which everyone watches (DebriefSync.cs)
    }

    /// <summary>Writes a packet into a buffer it reuses, so sending allocates nothing. Little-endian throughout.</summary>
    public sealed class ByteWriter
    {
        public byte[] Buffer = new byte[2048];
        public int Length;

        public void Reset() => Length = 0;

        private Span<byte> Take(int n)
        {
            if (Length + n > Buffer.Length) Array.Resize(ref Buffer, Math.Max(Buffer.Length * 2, Length + n));
            var s = new Span<byte>(Buffer, Length, n);
            Length += n;
            return s;
        }

        public void U8(int v) => Take(1)[0] = (byte)v;
        /// <summary>Overwrites a byte already written (a count written before its items were known).</summary>
        public void SetU8(int at, int v) => Buffer[at] = (byte)v;
        public void Raw(byte[] data) => data.CopyTo(Take(data.Length));
        public void I8(int v) => Take(1)[0] = (byte)(sbyte)Math.Clamp(v, -128, 127);
        public void Bool(bool v) => U8(v ? 1 : 0);
        public void U16(int v) => BinaryPrimitives.WriteUInt16LittleEndian(Take(2), (ushort)v);
        public void I16(int v) => BinaryPrimitives.WriteInt16LittleEndian(Take(2), (short)Math.Clamp(v, short.MinValue, short.MaxValue));
        public void U32(uint v) => BinaryPrimitives.WriteUInt32LittleEndian(Take(4), v);
        public void U64(ulong v) => BinaryPrimitives.WriteUInt64LittleEndian(Take(8), v);
        public void I32(int v) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), v);
        public void F32(float v) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), BitConverter.SingleToInt32Bits(v));
        /// <summary>A whole number in as few bytes as it needs: one up to 63 either way, two up to 8,191.</summary>
        public void Int(int v)
        {
            uint z = (uint)((v << 1) ^ (v >> 31));
            for (; z > 127; z >>= 7) U8((int)(z & 127) | 128);
            U8((int)z);
        }
        public void Vec3(Vector3 v) { F32(v.X); F32(v.Y); F32(v.Z); }
        /// <summary>A vector in 6 bytes, in steps of <paramref name="unit"/> (each axis clamped to ±32767 steps).</summary>
        public void Vec16(Vector3 v, float unit)
        {
            I16(Q(v.X / unit)); I16(Q(v.Y / unit)); I16(Q(v.Z / unit));
        }

        private static int Q(float x) => float.IsFinite(x) ? (int)MathF.Round(Math.Clamp(x, -32767f, 32767f)) : 0;

        /// <summary>A rotation in 8 bytes, good to about 0.01°: plenty for drawing.</summary>
        public void Quat(Quaternion q)
        {
            q = Quaternion.Normalize(q);
            if (q.W < 0f) q = -q; // q and -q are the same rotation
            I16((int)MathF.Round(q.X * 32767f));
            I16((int)MathF.Round(q.Y * 32767f));
            I16((int)MathF.Round(q.Z * 32767f));
            I16((int)MathF.Round(q.W * 32767f));
        }

        /// <summary>A value in -range..range in one signed byte.</summary>
        public void Small(float v, float range) => I8((int)MathF.Round(v / range * 127f));
        /// <summary>A value in 0..range in one byte.</summary>
        public void Unit(float v, float range) => U8(Math.Clamp((int)MathF.Round(v / range * 255f), 0, 255));

        /// <summary>A short string (up to 255 bytes of UTF-8).</summary>
        public void Str(string s, int max = 255)
        {
            s ??= "";
            max = Math.Clamp(max, 0, 255);
            if (Encoding.UTF8.GetByteCount(s) > max) s = Clip(s, max);
            int n = Encoding.UTF8.GetByteCount(s);
            U8(n);
            Encoding.UTF8.GetBytes(s, Take(n));
        }

        /// <summary>A long string (up to 65535 bytes of UTF-8).</summary>
        public void LongStr(string s)
        {
            s ??= "";
            if (Encoding.UTF8.GetByteCount(s) > 65535) s = Clip(s, 65535);
            int n = Encoding.UTF8.GetByteCount(s);
            U16(n);
            Encoding.UTF8.GetBytes(s, Take(n));
        }

        private static string Clip(string s, int bytes)
        {
            while (s.Length > 0 && Encoding.UTF8.GetByteCount(s) > bytes) s = s.Substring(0, s.Length - 1);
            return s;
        }
    }

    /// <summary>Reads a packet. Reading past the end returns zeros and clears <see cref="Ok"/>, so a broken packet can't crash anything.</summary>
    public struct ByteReader
    {
        private readonly byte[] _buf;
        private int _pos;
        private readonly int _end;
        public bool Ok;

        public ByteReader(byte[] buffer, int length)
        {
            _buf = buffer;
            _pos = 0;
            _end = Math.Min(length, buffer.Length);
            Ok = true;
        }

        public int Remaining => _end - _pos;

        private bool Have(int n)
        {
            if (_pos + n <= _end) return true;
            Ok = false;
            _pos = _end;
            return false;
        }

        public int U8() { if (!Have(1)) return 0; return _buf[_pos++]; }
        /// <summary>The next <paramref name="n"/> bytes, copied (empty if they aren't there).</summary>
        public byte[] Bytes(int n)
        {
            if (n < 0 || !Have(n)) return Array.Empty<byte>();
            var b = new byte[n];
            Array.Copy(_buf, _pos, b, 0, n);
            _pos += n;
            return b;
        }
        /// <summary>Everything left.</summary>
        public byte[] Rest() => Bytes(Remaining);
        public int I8() { if (!Have(1)) return 0; return (sbyte)_buf[_pos++]; }
        public bool Bool() => U8() != 0;
        public int U16() { if (!Have(2)) return 0; int v = BinaryPrimitives.ReadUInt16LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 2)); _pos += 2; return v; }
        public int I16() { if (!Have(2)) return 0; int v = BinaryPrimitives.ReadInt16LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 2)); _pos += 2; return v; }
        public uint U32() { if (!Have(4)) return 0; uint v = BinaryPrimitives.ReadUInt32LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 4)); _pos += 4; return v; }
        public ulong U64() { if (!Have(8)) return 0; ulong v = BinaryPrimitives.ReadUInt64LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 8)); _pos += 8; return v; }
        public int I32() { if (!Have(4)) return 0; int v = BinaryPrimitives.ReadInt32LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 4)); _pos += 4; return v; }

        /// <summary>As <see cref="ByteWriter.Int"/> wrote it.</summary>
        public int Int()
        {
            uint z = 0;
            for (int shift = 0; ; shift += 7)
            {
                if (shift > 28) { Ok = false; return 0; }
                int b = U8();
                z |= (uint)(b & 127) << shift;
                if (b < 128) return (int)(z >> 1) ^ -(int)(z & 1);
            }
        }

        public float F32()
        {
            if (!Have(4)) return 0f;
            float v = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 4)));
            _pos += 4;
            if (!float.IsFinite(v)) { Ok = false; return 0f; }
            return v;
        }

        public Vector3 Vec3() => new Vector3(F32(), F32(), F32());
        public Vector3 Vec16(float unit) => new Vector3(I16() * unit, I16() * unit, I16() * unit);

        public Quaternion Quat()
        {
            var q = new Quaternion(I16() / 32767f, I16() / 32767f, I16() / 32767f, I16() / 32767f);
            float l = q.Length();
            return l > 1e-3f ? Quaternion.Normalize(q) : Quaternion.Identity;
        }

        public float Small(float range) => I8() / 127f * range;
        public float Unit(float range) => U8() / 255f * range;

        public string Str()
        {
            int n = U8();
            if (!Have(n)) return "";
            string s = Encoding.UTF8.GetString(_buf, _pos, n);
            _pos += n;
            return s;
        }

        public string LongStr()
        {
            int n = U16();
            if (!Have(n)) return "";
            string s = Encoding.UTF8.GetString(_buf, _pos, n);
            _pos += n;
            return s;
        }
    }
}
