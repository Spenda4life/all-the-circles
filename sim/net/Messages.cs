using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// One tick of a remote pilot's stick and buttons, client to server. Sent every tick; a lost one is simply replaced by the
    /// next. The missile button is one-shot, so instead of a flag it carries a running count of shots asked for: the server
    /// fires once each time the count goes up, and a lost message cannot swallow a shot.
    /// </summary>
    public struct InputMessage
    {
        public int Tick;          // client tick the input was made on (its clock: Tick * SimConfig.Dt)
        public int AircraftId;
        public ControlInput Input; // FireMissile is ignored here; MissileShots carries it
        public int MissileShots;

        private const byte GunBit = 1, FlareBit = 2;

        public byte[] ToBytes()
        {
            using var ms = new MemoryStream(40);
            using var w = new BinaryWriter(ms);
            w.Write(Tick);
            w.Write(AircraftId);
            w.Write(Input.Pitch);
            w.Write(Input.Roll);
            w.Write(Input.Yaw);
            w.Write(Input.Throttle);
            w.Write(Input.Brake);
            w.Write((byte)((Input.FireGun ? GunBit : 0) | (Input.Flares ? FlareBit : 0)));
            w.Write(MissileShots);
            w.Flush();
            return ms.ToArray();
        }

        public static InputMessage FromBytes(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data));
            var m = new InputMessage { Tick = r.ReadInt32(), AircraftId = r.ReadInt32() };
            m.Input.Pitch = r.ReadSingle();
            m.Input.Roll = r.ReadSingle();
            m.Input.Yaw = r.ReadSingle();
            m.Input.Throttle = r.ReadSingle();
            m.Input.Brake = r.ReadSingle();
            byte bits = r.ReadByte();
            m.Input.FireGun = (bits & GunBit) != 0;
            m.Input.Flares = (bits & FlareBit) != 0;
            m.MissileShots = r.ReadInt32();
            return m;
        }
    }

    /// <summary>What a client needs of one jet to draw it and to fly it as a bot or player.</summary>
    public struct AircraftState
    {
        public int Id;
        public bool Alive;
        public Vector3 Position, Velocity, Acceleration, Rates;
        public Quaternion Rotation;
        public float Power, Brake, Fuel, Health, GunHeat;
        public bool GunOverheated;
        public int Missiles, Flares, Kills;
        public int LockTargetId;
        public float LockProgress;
        public bool LockInRange;
        /// <summary>The newest input tick from this jet's remote pilot the server has applied (-1: none).</summary>
        public int AckInputTick;
    }

    public struct MissileState
    {
        public int Id, ShooterId, Team, TargetId, TrackId;
        public TrackKind Track;
        public Vector3 Position, Velocity;
        public float Age;
        public bool Detected;
    }

    /// <summary>
    /// The server's world at one tick: every jet, every missile, the match state and the ground-radar blips. Flares and
    /// bullets are left out for now (no bot or HUD reading needs them from the network yet); events are not sent either.
    /// </summary>
    public sealed class Snapshot
    {
        public int Tick;
        public float Time;
        public MatchState State;
        public int Winner;
        public readonly List<AircraftState> Aircraft = new List<AircraftState>();
        public readonly List<MissileState> Missiles = new List<MissileState>();
        public readonly List<(int Team, int Id, SweepBlip Blip)> Sweep = new List<(int, int, SweepBlip)>();

        /// <param name="acks">Per aircraft id, the newest applied remote input tick; null for none.</param>
        public static Snapshot Capture(World w, int tick, IReadOnlyDictionary<int, int> acks = null)
        {
            var s = new Snapshot { Tick = tick, Time = w.Time, State = w.State, Winner = w.Winner };
            foreach (var a in w.Aircraft)
            {
                s.Aircraft.Add(new AircraftState
                {
                    Id = a.Id, Alive = a.Alive,
                    Position = a.Position, Velocity = a.Velocity, Acceleration = a.Acceleration, Rates = a.Body.Rates,
                    Rotation = a.Rotation,
                    Power = a.Body.Power, Brake = a.Body.Brake, Fuel = a.Fuel, Health = a.Health, GunHeat = a.GunHeat,
                    GunOverheated = a.GunOverheated,
                    Missiles = a.Missiles, Flares = a.Flares, Kills = a.Kills,
                    LockTargetId = a.LockTargetId, LockProgress = a.LockProgress, LockInRange = a.LockInRange,
                    AckInputTick = acks != null && acks.TryGetValue(a.Id, out int ack) ? ack : -1,
                });
            }
            foreach (var m in w.Missiles)
            {
                if (!m.Alive) continue;
                s.Missiles.Add(new MissileState
                {
                    Id = m.Id, ShooterId = m.ShooterId, Team = m.Team, TargetId = m.TargetId, TrackId = m.TrackId, Track = m.Track,
                    Position = m.Position, Velocity = m.Velocity, Age = m.Age, Detected = m.Detected,
                });
            }
            for (int team = 0; team < w.Sweep.Length; team++)
                foreach (var kv in w.Sweep[team]) s.Sweep.Add((team, kv.Key, kv.Value));
            return s;
        }

        /// <summary>
        /// Overwrites a client's world with this snapshot. The client world must come from the same
        /// <see cref="World.CreateMatch"/> call (same seed and teams), so the aircraft ids match.
        /// </summary>
        public void ApplyTo(World w)
        {
            w.Time = Time;
            w.State = State;
            w.Winner = Winner;
            foreach (var s in Aircraft)
            {
                var a = w.Get(s.Id);
                if (a == null) continue;
                a.Alive = s.Alive;
                a.Body.Position = s.Position;
                a.Body.Velocity = s.Velocity;
                a.Body.Rotation = s.Rotation;
                a.Body.Rates = s.Rates;
                a.Body.Power = s.Power;
                a.Body.Brake = s.Brake;
                a.Body.Fuel = s.Fuel;
                a.PrevPosition = s.Position;
                a.PrevRotation = s.Rotation;
                a.Acceleration = s.Acceleration;
                a.Clearance = s.Position.Y - w.Surface(s.Position);
                a.Health = s.Health;
                a.GunHeat = s.GunHeat;
                a.GunOverheated = s.GunOverheated;
                a.Missiles = s.Missiles;
                a.Flares = s.Flares;
                a.Kills = s.Kills;
                a.LockTargetId = s.LockTargetId;
                a.LockProgress = s.LockProgress;
                a.LockInRange = s.LockInRange;
            }
            w.Missiles.Clear();
            foreach (var s in Missiles)
            {
                w.Missiles.Add(new Missile
                {
                    Id = s.Id, Def = WeaponDefs.Missile, ShooterId = s.ShooterId, Team = s.Team, TargetId = s.TargetId,
                    TrackId = s.TrackId, Track = s.Track, Position = s.Position, PrevPosition = s.Position, Velocity = s.Velocity,
                    Age = s.Age, Detected = s.Detected,
                    LastSeen = SimMath.SafeNormalize(s.Velocity, SimMath.Forward),
                });
            }
            foreach (var blips in w.Sweep) blips.Clear();
            foreach (var (team, id, blip) in Sweep) w.Sweep[team][id] = blip;
            Sensors.Update(w);
        }

        public byte[] ToBytes()
        {
            using var ms = new MemoryStream(64 + Aircraft.Count * 128 + Missiles.Count * 48);
            using var w = new BinaryWriter(ms);
            w.Write(Tick);
            w.Write(Time);
            w.Write((byte)State);
            w.Write(Winner);
            w.Write((ushort)Aircraft.Count);
            foreach (var a in Aircraft)
            {
                w.Write(a.Id);
                w.Write((byte)((a.Alive ? 1 : 0) | (a.GunOverheated ? 2 : 0) | (a.LockInRange ? 4 : 0)));
                Write(w, a.Position); Write(w, a.Velocity); Write(w, a.Acceleration); Write(w, a.Rates);
                Write(w, a.Rotation);
                w.Write(a.Power); w.Write(a.Brake); w.Write(a.Fuel); w.Write(a.Health); w.Write(a.GunHeat);
                w.Write((short)a.Missiles); w.Write((short)a.Flares); w.Write((short)a.Kills);
                w.Write(a.LockTargetId); w.Write(a.LockProgress);
                w.Write(a.AckInputTick);
            }
            w.Write((ushort)Missiles.Count);
            foreach (var m in Missiles)
            {
                w.Write(m.Id); w.Write(m.ShooterId); w.Write((byte)m.Team); w.Write(m.TargetId); w.Write(m.TrackId);
                w.Write((byte)((int)m.Track | (m.Detected ? 0x80 : 0)));
                Write(w, m.Position); Write(w, m.Velocity);
                w.Write(m.Age);
            }
            w.Write((ushort)Sweep.Count);
            foreach (var (team, id, b) in Sweep)
            {
                w.Write((byte)team); w.Write(id);
                Write(w, b.Position); Write(w, b.Heading);
                w.Write(b.Time);
            }
            w.Flush();
            return ms.ToArray();
        }

        public static Snapshot FromBytes(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data));
            var s = new Snapshot { Tick = r.ReadInt32(), Time = r.ReadSingle(), State = (MatchState)r.ReadByte(), Winner = r.ReadInt32() };
            int n = r.ReadUInt16();
            for (int i = 0; i < n; i++)
            {
                var a = new AircraftState { Id = r.ReadInt32() };
                byte bits = r.ReadByte();
                a.Alive = (bits & 1) != 0; a.GunOverheated = (bits & 2) != 0; a.LockInRange = (bits & 4) != 0;
                a.Position = ReadV(r); a.Velocity = ReadV(r); a.Acceleration = ReadV(r); a.Rates = ReadV(r);
                a.Rotation = ReadQ(r);
                a.Power = r.ReadSingle(); a.Brake = r.ReadSingle(); a.Fuel = r.ReadSingle(); a.Health = r.ReadSingle(); a.GunHeat = r.ReadSingle();
                a.Missiles = r.ReadInt16(); a.Flares = r.ReadInt16(); a.Kills = r.ReadInt16();
                a.LockTargetId = r.ReadInt32(); a.LockProgress = r.ReadSingle();
                a.AckInputTick = r.ReadInt32();
                s.Aircraft.Add(a);
            }
            n = r.ReadUInt16();
            for (int i = 0; i < n; i++)
            {
                var m = new MissileState { Id = r.ReadInt32(), ShooterId = r.ReadInt32(), Team = r.ReadByte(), TargetId = r.ReadInt32(), TrackId = r.ReadInt32() };
                byte bits = r.ReadByte();
                m.Track = (TrackKind)(bits & 0x7F); m.Detected = (bits & 0x80) != 0;
                m.Position = ReadV(r); m.Velocity = ReadV(r);
                m.Age = r.ReadSingle();
                s.Missiles.Add(m);
            }
            n = r.ReadUInt16();
            for (int i = 0; i < n; i++)
            {
                int team = r.ReadByte(), id = r.ReadInt32();
                var b = new SweepBlip { Position = ReadV(r), Heading = ReadV(r), Time = r.ReadSingle() };
                s.Sweep.Add((team, id, b));
            }
            return s;
        }

        private static void Write(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        private static void Write(BinaryWriter w, Quaternion q) { w.Write(q.X); w.Write(q.Y); w.Write(q.Z); w.Write(q.W); }
        private static Vector3 ReadV(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static Quaternion ReadQ(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
