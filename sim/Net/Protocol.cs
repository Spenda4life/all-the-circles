using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace AllTheCircles.Sim.Net
{
    /// <summary>Numbers for online play. See docs/network.md.</summary>
    public static class NetConfig
    {
        /// <summary>Bump whenever a packet changes shape or the sim changes in a way that breaks prediction.</summary>
        public const ushort ProtocolVersion = 1;
        public const int DefaultPort = 47800;
        public const int MaxPlayers = 8;
        public const int MaxPerTeam = 4;
        public const int MaxNameLength = 16;

        /// <summary>The host sends a snapshot every this many ticks (2 = 30 a second).</summary>
        public const int SnapshotEvery = 2;
        /// <summary>Other jets are drawn this many ticks in the past, so there is usually a snapshot on each side (6 = 100 ms).</summary>
        public const float InterpDelayTicks = 6f;
        /// <summary>Each input packet repeats this many of the latest ticks, so a lost packet costs nothing.</summary>
        public const int InputRedundancy = 8;
        /// <summary>The host keeps at most this many of a player's ticks waiting; more means the client has run ahead.</summary>
        public const int MaxInputBuffer = 6;
        /// <summary>Seconds of silence before a peer counts as gone.</summary>
        public const double Timeout = 6.0;
        /// <summary>Lobby and hello packets per second (they repeat until things change).</summary>
        public const double LobbyRate = 4.0;
        /// <summary>A prediction error bigger than this (m) snaps instead of blending.</summary>
        public const float SnapError = 60f;
        /// <summary>How fast a small prediction error is blended out (s).</summary>
        public const float ErrorBlendTime = 0.15f;
        public const int MaxEventsPerSnapshot = 24;
    }

    public enum PacketType : byte
    {
        // client -> host
        Hello = 1,      // join, and the player's lobby choices; repeated while in the lobby
        Input = 2,      // the latest ticks of stick, acks, map orders
        Bye = 3,
        Discover = 4,   // broadcast on the LAN: is anyone hosting?
        // host -> client
        Lobby = 10,
        Snapshot = 11,
        Reject = 12,
        Closed = 13,    // the host stopped hosting
        DiscoverReply = 14,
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
        public void I8(int v) => Take(1)[0] = (byte)(sbyte)Math.Clamp(v, -128, 127);
        public void Bool(bool v) => U8(v ? 1 : 0);
        public void U16(int v) => BinaryPrimitives.WriteUInt16LittleEndian(Take(2), (ushort)v);
        public void I16(int v) => BinaryPrimitives.WriteInt16LittleEndian(Take(2), (short)Math.Clamp(v, short.MinValue, short.MaxValue));
        public void U32(uint v) => BinaryPrimitives.WriteUInt32LittleEndian(Take(4), v);
        public void I32(int v) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), v);
        public void F32(float v) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), BitConverter.SingleToInt32Bits(v));
        public void Vec3(Vector3 v) { F32(v.X); F32(v.Y); F32(v.Z); }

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
        public void Str(string s)
        {
            s ??= "";
            int n = Math.Min(Encoding.UTF8.GetByteCount(s), 255);
            if (n < Encoding.UTF8.GetByteCount(s)) s = Clip(s, 255);
            n = Encoding.UTF8.GetByteCount(s);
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
        public int I8() { if (!Have(1)) return 0; return (sbyte)_buf[_pos++]; }
        public bool Bool() => U8() != 0;
        public int U16() { if (!Have(2)) return 0; int v = BinaryPrimitives.ReadUInt16LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 2)); _pos += 2; return v; }
        public int I16() { if (!Have(2)) return 0; int v = BinaryPrimitives.ReadInt16LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 2)); _pos += 2; return v; }
        public uint U32() { if (!Have(4)) return 0; uint v = BinaryPrimitives.ReadUInt32LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 4)); _pos += 4; return v; }
        public int I32() { if (!Have(4)) return 0; int v = BinaryPrimitives.ReadInt32LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 4)); _pos += 4; return v; }

        public float F32()
        {
            if (!Have(4)) return 0f;
            float v = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(new ReadOnlySpan<byte>(_buf, _pos, 4)));
            _pos += 4;
            if (!float.IsFinite(v)) { Ok = false; return 0f; }
            return v;
        }

        public Vector3 Vec3() => new Vector3(F32(), F32(), F32());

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

    /// <summary>
    /// What a player asks of their jet on one tick, rounded to what goes over the wire. The client flies exactly these
    /// numbers too, so its prediction and the host agree.
    /// </summary>
    public struct NetRequest
    {
        public short Pitch, Roll, Yaw, Throttle; // -32767..32767 for -1..1
        public bool Gun, Missile, FollowOrder;

        public static NetRequest From(PlayerPilot p)
        {
            return new NetRequest
            {
                Pitch = Q(p.Stick.Pitch), Roll = Q(p.Stick.Roll), Yaw = Q(p.Stick.Yaw), Throttle = Q(p.Stick.Throttle),
                Gun = p.GunHeld, Missile = p.FireMissilePressed, FollowOrder = p.FollowOrder,
            };
        }

        public static NetRequest From(in ControlInput c) => new NetRequest
        {
            Pitch = Q(c.Pitch), Roll = Q(c.Roll), Yaw = Q(c.Yaw), Throttle = Q(c.Throttle), Gun = c.FireGun, Missile = c.FireMissile,
        };

        private static short Q(float v) => (short)MathF.Round(Math.Clamp(v, -1f, 1f) * 32767f);

        /// <summary>Puts this tick's request into a pilot, as the local keyboard would.</summary>
        public void ApplyTo(PlayerPilot p)
        {
            p.Stick = new ControlInput { Pitch = Pitch / 32767f, Roll = Roll / 32767f, Yaw = Yaw / 32767f, Throttle = Throttle / 32767f };
            p.GunHeld = Gun;
            p.FireMissilePressed = Missile;
            p.FollowOrder = FollowOrder;
        }

        public void Write(ByteWriter w)
        {
            w.I16(Pitch); w.I16(Roll); w.I16(Yaw); w.I16(Throttle);
            w.U8((Gun ? 1 : 0) | (Missile ? 2 : 0) | (FollowOrder ? 4 : 0));
        }

        public static NetRequest Read(ref ByteReader r)
        {
            var q = new NetRequest { Pitch = (short)r.I16(), Roll = (short)r.I16(), Yaw = (short)r.I16(), Throttle = (short)r.I16() };
            int f = r.U8();
            q.Gun = (f & 1) != 0; q.Missile = (f & 2) != 0; q.FollowOrder = (f & 4) != 0;
            return q;
        }
    }

    /// <summary>A map order from a client, numbered so the host applies each one once.</summary>
    public struct NetOrder
    {
        public ushort Seq;
        public int AircraftId;
        public Order Order;

        public void Write(ByteWriter w)
        {
            w.U16(Seq);
            w.U8(AircraftId);
            WriteOrder(w, Order);
        }

        public static NetOrder Read(ref ByteReader r) => new NetOrder { Seq = (ushort)r.U16(), AircraftId = r.U8(), Order = ReadOrder(ref r) };

        public static void WriteOrder(ByteWriter w, in Order o)
        {
            w.U8((int)o.Kind);
            if (o.Kind == OrderKind.MoveTo) w.Vec3(o.Point);
            else if (o.Kind == OrderKind.Follow) w.U8(o.LeaderId);
        }

        public static Order ReadOrder(ref ByteReader r)
        {
            var o = new Order { Kind = (OrderKind)r.U8() };
            if (o.Kind == OrderKind.MoveTo) o.Point = r.Vec3();
            else if (o.Kind == OrderKind.Follow) o.LeaderId = r.U8();
            else o.Kind = OrderKind.None;
            return o;
        }
    }

    /// <summary>Sequence numbers that wrap: is a newer than b?</summary>
    public static class Seq
    {
        public static bool Newer(ushort a, ushort b) => (short)(a - b) > 0;
    }
}
