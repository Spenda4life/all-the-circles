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
        /// <summary>
        /// Ticks the other jets were shown behind <see cref="Tick"/> when this input was made (the client's render time), so
        /// the server can hit-test its gun rounds against what the pilot aimed at. 0: not known (the server rewinds by the trip alone).
        /// </summary>
        public float ViewLag;

        private const byte GunBit = 1, FlareBit = 2, OverPullBit = 4;
        /// <summary>Bytes of <see cref="ToBytes"/>: anything else is not an input.</summary>
        public const int Size = 4 + 4 + 3 * 4 + 1 + 4 + 4;

        public byte[] ToBytes()
        {
            using var ms = new MemoryStream(40);
            using var w = new BinaryWriter(ms);
            w.Write(Tick);
            w.Write(AircraftId);
            w.Write(Input.Pitch);
            w.Write(Input.Roll);
            w.Write(Input.Throttle);
            w.Write((byte)((Input.FireGun ? GunBit : 0) | (Input.Flares ? FlareBit : 0) | (Input.OverPull ? OverPullBit : 0)));
            w.Write(MissileShots);
            w.Write(ViewLag);
            w.Flush();
            return ms.ToArray();
        }

        public static InputMessage FromBytes(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data));
            var m = new InputMessage { Tick = r.ReadInt32(), AircraftId = r.ReadInt32() };
            m.Input.Pitch = r.ReadSingle();
            m.Input.Roll = r.ReadSingle();
            m.Input.Throttle = r.ReadSingle();
            byte bits = r.ReadByte();
            m.Input.FireGun = (bits & GunBit) != 0;
            m.Input.Flares = (bits & FlareBit) != 0;
            m.Input.OverPull = (bits & OverPullBit) != 0;
            m.MissileShots = r.ReadInt32();
            m.ViewLag = r.ReadSingle();
            return m;
        }
    }

    /// <summary>What a client needs of one jet to draw it, to fly it as a bot or player, and to predict it.</summary>
    public struct AircraftState
    {
        public int Id;
        public bool Alive;
        public Vector3 Position, Velocity, Acceleration, Rates;
        public Quaternion Rotation;
        /// <summary>The flight computer's memory, so a client replaying its own inputs from here flies as the server did.</summary>
        public Flight.FlightBody.ControlState Controls;
        /// <summary>The pylons, so the client's jet has the server's weight and drag (and jammers).</summary>
        public Store Outer, Inner;
        public float Power, Fuel, Health, GunHeat;
        public bool GunOverheated;
        public int Missiles, Flares, Kills, Rounds;
        public int LockTargetId;
        public float LockProgress;
        public bool LockInRange;
        /// <summary>The cartoon theme's threat meter: the jet's heat, and the threat it has built on its lock target.</summary>
        public float Temperature, LockThreat;
        /// <summary>The newest input tick from this jet's remote pilot the server has applied (-1: none).</summary>
        public int AckInputTick;

        public static AircraftState Of(Aircraft a, int ack)
        {
            var l = a.Loadout ?? Loadouts.Standard;
            return new AircraftState
            {
                Id = a.Id, Alive = a.Alive,
                Position = a.Position, Velocity = a.Velocity, Acceleration = a.Acceleration, Rates = a.Body.Rates,
                Rotation = a.Rotation, Controls = a.Body.Controls, Outer = l.Outer, Inner = l.Inner,
                Power = a.Body.Power, Fuel = a.Fuel, Health = a.Health, GunHeat = a.GunHeat,
                GunOverheated = a.GunOverheated,
                Missiles = a.Missiles, Flares = a.Flares, Kills = a.Kills, Rounds = a.Rounds,
                LockTargetId = a.LockTargetId, LockProgress = a.LockProgress, LockInRange = a.LockInRange,
                Temperature = a.Temperature, LockThreat = a.LockThreat,
                AckInputTick = ack,
            };
        }

        /// <summary>Overwrites the jet with this state: where it is and how it moves, its stores and its status.</summary>
        public void ApplyTo(Aircraft a, World w)
        {
            a.Alive = Alive;
            ApplyPose(a, w);
            a.Body.Controls = Controls;
            a.Body.Power = Power;
            a.Body.Fuel = Fuel;
            a.PrevPosition = Position;
            a.PrevRotation = Rotation;
            if (a.Loadout == null || a.Loadout.Outer != Outer || a.Loadout.Inner != Inner)
            {
                a.Loadout = Loadouts.Of(Outer, Inner);
                a.JammerPairs = a.Loadout.JammerPairs;
                a.StartFlares = a.Def.Flares + a.Loadout.ExtraFlares;
            }
            a.Health = Health;
            a.GunHeat = GunHeat;
            a.GunOverheated = GunOverheated;
            a.Missiles = Missiles;
            a.Rounds = Rounds;
            a.Flares = Flares;
            a.UpdateStores();
            a.Kills = Kills;
            a.LockTargetId = LockTargetId;
            a.LockProgress = LockProgress;
            a.LockInRange = LockInRange;
            a.Temperature = Temperature;
            a.LockThreat = LockThreat;
            if (LockTargetId >= 0 && LockThreat > 0f) a.Built[LockTargetId] = LockThreat; // the pair that matters; the rest the host keeps
        }

        /// <summary>Just where the jet is and how it moves (an interpolated jet gets only this each tick).</summary>
        public void ApplyPose(Aircraft a, World w)
        {
            a.Body.Position = Position;
            a.Body.Velocity = Velocity;
            a.Body.Rotation = Rotation;
            a.Body.Rates = Rates;
            a.Acceleration = Acceleration;
            a.Clearance = Position.Y - w.Surface(Position);
        }
    }

    /// <summary>
    /// A gun round fired since the last <see cref="NetConfig.RoundRepeat"/> snapshots, as fired: who, which of theirs, on
    /// which tick and how. With the shooter's pose at that tick the client makes the round itself
    /// (<see cref="World.NewRound"/>) and flies it (a round is ballistic; the host decides hits).
    /// </summary>
    public struct RoundState
    {
        public int OwnerId, Serial, Tick;
        public float Late, SpreadX, SpreadY;
    }

    public struct MissileState
    {
        public int Id, ShooterId, Team, TargetId, TrackId;
        public TrackKind Track;
        public Vector3 Position, Velocity;
        public float Age;
        public bool Detected;
        public float Grip; // the cartoon theme's lock points; a byte on the wire (whole points)
    }

    /// <summary>
    /// The server's world at one tick: every jet and missile, the gun rounds fired lately and those that hit, the match state
    /// and the ground-radar blips. Flares are left out (nothing a client does reads them; each released pair rides once on
    /// its event and the client flies it, see <see cref="NetClient.AddFlares"/>, online and in the dev menu's network test),
    /// and so are events.
    /// <para>
    /// On the wire (<see cref="Write"/>) a snapshot is made for one client and fits a byte budget: that client's own jet in
    /// full (prediction replays inputs from it), every other jet packed for drawing and interpolation, only its own team's
    /// radar blips. Missiles and rounds then fill what is left, the most important first (docs/network.md).
    /// </para>
    /// </summary>
    public sealed class Snapshot
    {
        public int Tick;
        public float Time;
        public MatchState State;
        public int Winner;
        public readonly List<AircraftState> Aircraft = new List<AircraftState>();
        public readonly List<MissileState> Missiles = new List<MissileState>();
        public readonly List<RoundState> Rounds = new List<RoundState>();
        /// <summary>Rounds that hit a jet lately: owner, serial and the host tick (the client stops flying them there).</summary>
        public readonly List<(int OwnerId, int Serial, int Tick)> Spent = new List<(int, int, int)>();
        public readonly List<(int Team, int Id, SweepBlip Blip)> Sweep = new List<(int, int, SweepBlip)>();
        /// <summary>Missiles and rounds the last <see cref="Write"/> left out for want of room.</summary>
        public int LeftOut { get; private set; }

        // Sizes on the wire, for the budget.
        private const int HeaderBytes = 4 + 4 + 1 + 1 + 1;   // tick, time, state, winner, jet count
        private const int FullJetBytes = 2 + 12 * 4 + 16 + 6 * 4 + 1 + 4 * 4 + 4 * 2 + 1 + 4 + 8 + 4; // ... lock, temperature and threat, ack
        private const int PackedJetBytes = 2 + 12 + 6 * 3 + 8 + 3 + 1 + 1 + 2 + 2 + 1 + 3 + 2 + 1 + 1 + 2; // ... stores, rounds, lock, temperature and threat
        private const float GripUnit = 255f, TemperatureUnit = 5f; // a byte each: whole lock points; engine heat to 5
        private const int BlipBytes = 1 + 1 + 8 + 2 + 4;
        private const int MissileBytes = 2 + 1 + 1 + 2 + 1 + 12 + 6 + 2 + 1;
        private const int SpentBytes = 4;
        private const int RoundGroupBytes = 4, RoundBytes = 5;
        // Steps of the packed numbers. A packed jet is only drawn and interpolated; its errors are millimetres.
        private const float VelUnit = 0.05f, AccUnit = 0.02f, RateUnit = 0.001f, FastVelUnit = 0.1f;

        /// <param name="acks">Per aircraft id, the newest applied remote input tick; null for none.</param>
        public static Snapshot Capture(World w, int tick, IReadOnlyDictionary<int, int> acks = null)
        {
            var s = new Snapshot { Tick = tick, Time = w.Time, State = w.State, Winner = w.Winner };
            foreach (var a in w.Aircraft)
                s.Aircraft.Add(AircraftState.Of(a, acks != null && acks.TryGetValue(a.Id, out int ack) ? ack : -1));
            foreach (var m in w.Missiles)
            {
                if (!m.Alive) continue;
                s.Missiles.Add(new MissileState
                {
                    Id = m.Id, ShooterId = m.ShooterId, Team = m.Team, TargetId = m.TargetId, TrackId = m.TrackId, Track = m.Track,
                    Position = m.Position, Velocity = m.Velocity, Age = m.Age, Detected = m.Detected, Grip = m.Grip,
                });
            }
            int since = tick - NetConfig.RoundRepeat * SimConfig.SnapshotInterval;
            foreach (var b in w.Bullets)
                if (b.Tick > since)
                    s.Rounds.Add(new RoundState { OwnerId = b.OwnerId, Serial = b.Serial, Tick = b.Tick, Late = b.Late, SpreadX = b.SpreadX, SpreadY = b.SpreadY });
            s.Rounds.Sort((x, y) => x.OwnerId != y.OwnerId ? x.OwnerId.CompareTo(y.OwnerId) : x.Serial.CompareTo(y.Serial));
            foreach (var sp in w.SpentRounds) if (sp.Tick > since) s.Spent.Add(sp);
            for (int team = 0; team < w.Sweep.Length; team++)
                foreach (var kv in w.Sweep[team]) s.Sweep.Add((team, kv.Key, kv.Value));
            return s;
        }

        /// <summary>
        /// Overwrites a client's world with this snapshot: the match, every jet, the missiles and the radar. Gun rounds are
        /// the client's to fly (<see cref="NetClient"/>). The client world must come from the same
        /// <see cref="World.CreateMatch"/> call (same seed and teams), so the aircraft ids match.
        /// </summary>
        public void ApplyTo(World w)
        {
            w.Time = Time;
            w.State = State;
            w.Winner = Winner;
            foreach (var s in Aircraft) { var a = w.Get(s.Id); if (a != null) s.ApplyTo(a, w); }
            w.Missiles.Clear();
            foreach (var s in Missiles)
            {
                w.Missiles.Add(new Missile
                {
                    Id = s.Id, Def = WeaponDefs.Missile, ShooterId = s.ShooterId, Team = s.Team, TargetId = s.TargetId,
                    TrackId = s.TrackId, Track = s.Track, Position = s.Position, PrevPosition = s.Position, Velocity = s.Velocity,
                    Age = s.Age, Detected = s.Detected, Grip = s.Grip,
                    LastSeen = SimMath.SafeNormalize(s.Velocity, SimMath.Forward),
                });
            }
            foreach (var blips in w.Sweep) blips.Clear();
            foreach (var (team, id, blip) in Sweep) if (team >= 0 && team < w.Sweep.Length) w.Sweep[team][id] = blip;
            Sensors.Update(w);
        }

        /// <summary>The bytes <see cref="Write"/> always writes for this client, whatever the budget.</summary>
        public int MandatoryBytes(int forId, int team)
        {
            int n = HeaderBytes;
            foreach (var a in Aircraft) n += a.Id == forId || forId < 0 ? FullJetBytes : PackedJetBytes;
            n += 1;
            foreach (var (t, _, _) in Sweep) if (team < 0 || t == team) n += BlipBytes;
            return n + 3; // the missile, spent and round-group counts
        }

        public byte[] ToBytes(int forId = -1, int team = -1, int budget = NetConfig.MaxDatagram)
        {
            var w = new ByteWriter();
            Write(w, forId, team, budget);
            var b = new byte[w.Length];
            Array.Copy(w.Buffer, b, w.Length);
            return b;
        }

        /// <summary>
        /// Writes the snapshot as client <paramref name="forId"/> (its jet; -1: none, every jet in full) of
        /// <paramref name="team"/> (its radar blips; -1: both) needs it, in at most <paramref name="budget"/> bytes, unless
        /// the jets and blips alone take more (they never do at 4v4: see the tests). Then, while there is room: the rounds
        /// that hit lately, then missiles and young rounds, the most important first (see below). What doesn't fit is left
        /// out (<see cref="LeftOut"/>): a left-out missile is missing from this snapshot only, a left-out round is missing
        /// on the client unless an earlier snapshot brought it. Ids go as 16 bits: a match makes a few hundred.
        /// </summary>
        public void Write(ByteWriter w, int forId, int team, int budget)
        {
            int limit = w.Length + budget;
            LeftOut = 0;
            Vector3 me = default;
            bool haveMe = false;
            foreach (var a in Aircraft) if (a.Id == forId) { me = a.Position; haveMe = true; }

            w.I32(Tick);
            w.F32(Time);
            w.U8((int)State);
            w.I8(Winner);
            w.U8(Aircraft.Count);
            foreach (var a in Aircraft)
            {
                bool full = forId < 0 || a.Id == forId;
                w.U8(a.Id);
                w.U8((a.Alive ? 1 : 0) | (a.GunOverheated ? 2 : 0) | (a.LockInRange ? 4 : 0) | (full ? 8 : 0));
                if (full) WriteFull(w, a);
                else WritePacked(w, a);
            }
            int blips = w.Length;
            w.U8(0);
            int nb = 0;
            foreach (var (t, id, b) in Sweep)
            {
                if (team >= 0 && t != team) continue;
                w.U8(t); w.U8(id);
                w.F32(b.Position.X); w.F32(b.Position.Z);
                w.Small(b.Heading.X, 1f); w.Small(b.Heading.Z, 1f);
                w.F32(b.Time);
                nb++;
            }
            w.SetU8(blips, nb);

            // The hits first (a few bytes each, and without them a round flies on through its target).
            int countAt = w.Length;
            w.U8(0);
            int ns = 0;
            foreach (var (owner, serial, tick) in Spent)
            {
                if (ns == 255 || w.Length + SpentBytes + 2 > limit) break;
                w.U8(owner);
                w.U16(serial);
                w.U8(Math.Clamp(Tick - tick, 0, 255));
                ns++;
            }
            w.SetU8(countAt, ns);

            // Then missiles and rounds, the most important first, while they fit (the missile and round-group counts are
            // still to come): missiles chasing or fired by this client's jet; rounds fired since the last snapshot (a few bytes
            // each, and one left out of every snapshot it could ride in is never drawn); the other missiles; the repeats of
            // older rounds. Within each, nearest first (a round by its shooter). Without a jet, in order.
            int fresh = Tick - SimConfig.SnapshotInterval; // fired after this: new since the last snapshot
            var items = new List<(int Tier, float Distance, int Kind, int Index)>(Missiles.Count + Rounds.Count);
            for (int i = 0; i < Missiles.Count; i++)
            {
                var m = Missiles[i];
                bool ours = haveMe && (m.TargetId == forId || m.ShooterId == forId);
                items.Add((ours ? 0 : 2, haveMe ? Vector3.Distance(m.Position, me) : i, 0, i));
            }
            for (int i = 0; i < Rounds.Count; i++)
            {
                var r = Rounds[i];
                items.Add((r.Tick > fresh ? 1 : 3, haveMe ? Vector3.Distance(PositionOf(r.OwnerId), me) : i, 1, i));
            }
            items.Sort((a, b) => a.Tier != b.Tier ? a.Tier.CompareTo(b.Tier) : a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : a.Index.CompareTo(b.Index));
            var missiles = new List<int>();
            var groups = new List<(int Owner, bool Fresh, List<int> Rounds)>();
            int room = limit - w.Length - 2;
            foreach (var (_, _, kind, i) in items)
            {
                if (kind == 0)
                {
                    if (missiles.Count == 255 || room < MissileBytes) { LeftOut++; continue; }
                    missiles.Add(i);
                    room -= MissileBytes;
                    continue;
                }
                var r = Rounds[i];
                bool isFresh = r.Tick > fresh;
                int g = groups.FindIndex(x => x.Owner == r.OwnerId && x.Fresh == isFresh);
                int need = RoundBytes + (g < 0 ? RoundGroupBytes : 0);
                if (room < need || (g < 0 && groups.Count == 255) || (g >= 0 && groups[g].Rounds.Count == 255)) { LeftOut++; continue; }
                if (g < 0) { groups.Add((r.OwnerId, isFresh, new List<int>())); g = groups.Count - 1; }
                groups[g].Rounds.Add(i);
                room -= need;
            }

            w.U8(missiles.Count);
            foreach (int i in missiles)
            {
                var m = Missiles[i];
                w.U16(m.Id);
                w.U8(m.ShooterId);
                w.I8(m.TargetId);
                w.I16(m.TrackId);
                w.U8(((int)m.Track & 0x3F) | (m.Team != 0 ? 0x40 : 0) | (m.Detected ? 0x80 : 0));
                w.Vec3(m.Position);
                w.Vec16(m.Velocity, FastVelUnit);
                w.U16(Math.Clamp((int)MathF.Round(m.Age * 1000f), 0, 65535));
                w.Unit(m.Grip, GripUnit);
            }
            // A group: the shooter, its first serial, the count; then per round the step from the previous serial, how many
            // ticks before this snapshot it was fired, how late in that tick, and its spread.
            float spread = MathF.Max(WeaponDefs.Gun.SpreadRadians, 1e-6f);
            w.U8(groups.Count);
            foreach (var (owner, _, list) in groups)
            {
                list.Sort(); // Rounds are in serial order per shooter
                w.U8(owner);
                w.U16(Rounds[list[0]].Serial);
                w.U8(list.Count);
                int prev = Rounds[list[0]].Serial;
                foreach (int i in list)
                {
                    var r = Rounds[i];
                    w.U8(Math.Clamp(r.Serial - prev, 0, 255));
                    prev = r.Serial;
                    w.U8(Math.Clamp(Tick - r.Tick, 0, 255));
                    w.Unit(r.Late, SimConfig.Dt);
                    w.Small(r.SpreadX, spread);
                    w.Small(r.SpreadY, spread);
                }
            }
        }

        private Vector3 PositionOf(int id)
        {
            foreach (var a in Aircraft) if (a.Id == id) return a.Position;
            return Vector3.Zero;
        }

        /// <summary>The client's own jet: every number as the server has it, so replaying inputs from here flies as the server did.</summary>
        private static void WriteFull(ByteWriter w, in AircraftState a)
        {
            w.Vec3(a.Position); w.Vec3(a.Velocity); w.Vec3(a.Acceleration); w.Vec3(a.Rates);
            w.F32(a.Rotation.X); w.F32(a.Rotation.Y); w.F32(a.Rotation.Z); w.F32(a.Rotation.W);
            var c = a.Controls;
            w.F32(c.Elevator); w.F32(c.Aileron); w.F32(c.Rudder); w.F32(c.Pitch); w.F32(c.Roll); w.F32(c.RollCmd);
            w.U8((int)a.Outer | (int)a.Inner << 4);
            w.F32(a.Power); w.F32(a.Fuel); w.F32(a.Health); w.F32(a.GunHeat);
            w.I16(a.Missiles); w.I16(a.Flares); w.I16(a.Kills); w.I16(a.Rounds);
            w.I8(a.LockTargetId); w.F32(a.LockProgress);
            w.F32(a.Temperature); w.F32(a.LockThreat);
            w.I32(a.AckInputTick);
        }

        /// <summary>
        /// Anyone else's jet, for drawing and interpolation only: position exact, motion and attitude in small steps, the
        /// control surfaces (the model moves them) and the stores, but not the flight computer's memory.
        /// </summary>
        private static void WritePacked(ByteWriter w, in AircraftState a)
        {
            w.Vec3(a.Position);
            w.Vec16(a.Velocity, VelUnit); w.Vec16(a.Acceleration, AccUnit); w.Vec16(a.Rates, RateUnit);
            w.Quat(a.Rotation);
            var c = a.Controls;
            w.Small(c.Elevator, 1f); w.Small(c.Aileron, 1f); w.Small(c.Rudder, 1f);
            w.U8((int)a.Outer | (int)a.Inner << 4);
            w.Unit(a.Power, 2f);
            w.U16(Math.Clamp((int)MathF.Ceiling(a.Fuel), 0, 65535)); // rounded up: a jet with fuel never reads empty
            w.U16(Math.Clamp((int)MathF.Ceiling(a.Health * 10f), 0, 65535));
            w.Unit(a.GunHeat, 1f);
            w.U8(Math.Clamp(a.Missiles, 0, 255)); w.U8(Math.Clamp(a.Flares, 0, 255)); w.U8(Math.Clamp(a.Kills, 0, 255));
            w.I16(Math.Clamp(a.Rounds, -1, short.MaxValue)); // for a spectator's HUD
            w.I8(a.LockTargetId);
            w.Unit(a.LockProgress, 1f);
            w.Unit(a.Temperature, TemperatureUnit); w.Unit(a.LockThreat, GripUnit);
        }

        /// <summary>Reads <see cref="Write"/>'s bytes; null if they are broken.</summary>
        public static Snapshot FromBytes(byte[] data)
        {
            var r = new ByteReader(data, data.Length);
            var s = new Snapshot { Tick = r.I32(), Time = r.F32(), State = (MatchState)r.U8(), Winner = r.I8() };
            int n = r.U8();
            for (int i = 0; i < n && r.Ok; i++)
            {
                var a = new AircraftState { Id = r.U8() };
                int bits = r.U8();
                a.Alive = (bits & 1) != 0; a.GunOverheated = (bits & 2) != 0; a.LockInRange = (bits & 4) != 0;
                if ((bits & 8) != 0) ReadFull(ref r, ref a);
                else ReadPacked(ref r, ref a);
                s.Aircraft.Add(a);
            }
            n = r.U8();
            for (int i = 0; i < n && r.Ok; i++)
            {
                int team = r.U8(), id = r.U8();
                var b = new SweepBlip { Position = new Vector3(r.F32(), 0f, r.F32()) };
                b.Heading = SimMath.SafeNormalize(new Vector3(r.Small(1f), 0f, r.Small(1f)), SimMath.Forward);
                b.Time = r.F32();
                s.Sweep.Add((team, id, b));
            }
            n = r.U8();
            for (int i = 0; i < n && r.Ok; i++)
            {
                int owner = r.U8(), serial = r.U16();
                s.Spent.Add((owner, serial, s.Tick - r.U8()));
            }
            n = r.U8();
            for (int i = 0; i < n && r.Ok; i++)
            {
                var m = new MissileState { Id = r.U16(), ShooterId = r.U8(), TargetId = r.I8(), TrackId = r.I16() };
                int bits = r.U8();
                m.Track = (TrackKind)(bits & 0x3F); m.Team = (bits & 0x40) != 0 ? 1 : 0; m.Detected = (bits & 0x80) != 0;
                m.Position = r.Vec3();
                m.Velocity = r.Vec16(FastVelUnit);
                m.Age = r.U16() / 1000f;
                m.Grip = r.Unit(GripUnit);
                s.Missiles.Add(m);
            }
            int groups = r.U8();
            float spread = MathF.Max(WeaponDefs.Gun.SpreadRadians, 1e-6f);
            for (int g = 0; g < groups && r.Ok; g++)
            {
                int owner = r.U8(), serial = r.U16();
                n = r.U8();
                for (int i = 0; i < n && r.Ok; i++)
                {
                    serial += r.U8();
                    s.Rounds.Add(new RoundState
                    {
                        OwnerId = owner, Serial = serial, Tick = s.Tick - r.U8(), Late = r.Unit(SimConfig.Dt),
                        SpreadX = r.Small(spread), SpreadY = r.Small(spread),
                    });
                }
            }
            return r.Ok ? s : null;
        }

        private static void ReadFull(ref ByteReader r, ref AircraftState a)
        {
            a.Position = r.Vec3(); a.Velocity = r.Vec3(); a.Acceleration = r.Vec3(); a.Rates = r.Vec3();
            a.Rotation = new Quaternion(r.F32(), r.F32(), r.F32(), r.F32());
            a.Controls = new Flight.FlightBody.ControlState
            {
                Elevator = r.F32(), Aileron = r.F32(), Rudder = r.F32(), Pitch = r.F32(), Roll = r.F32(), RollCmd = r.F32(),
            };
            int pylons = r.U8();
            a.Outer = MatchSetup.StoreOf(pylons & 0xF); a.Inner = MatchSetup.StoreOf(pylons >> 4);
            a.Power = r.F32(); a.Fuel = r.F32(); a.Health = r.F32(); a.GunHeat = r.F32();
            a.Missiles = r.I16(); a.Flares = r.I16(); a.Kills = r.I16(); a.Rounds = r.I16();
            a.LockTargetId = r.I8(); a.LockProgress = r.F32();
            a.Temperature = r.F32(); a.LockThreat = r.F32();
            a.AckInputTick = r.I32();
        }

        private static void ReadPacked(ref ByteReader r, ref AircraftState a)
        {
            a.Position = r.Vec3();
            a.Velocity = r.Vec16(VelUnit); a.Acceleration = r.Vec16(AccUnit); a.Rates = r.Vec16(RateUnit);
            a.Rotation = r.Quat();
            a.Controls = new Flight.FlightBody.ControlState { Elevator = r.Small(1f), Aileron = r.Small(1f), Rudder = r.Small(1f) };
            int pylons = r.U8();
            a.Outer = MatchSetup.StoreOf(pylons & 0xF); a.Inner = MatchSetup.StoreOf(pylons >> 4);
            a.Power = r.Unit(2f);
            a.Fuel = r.U16();
            a.Health = r.U16() / 10f;
            a.GunHeat = r.Unit(1f);
            a.Missiles = r.U8(); a.Flares = r.U8(); a.Kills = r.U8();
            a.Rounds = r.I16();
            a.LockTargetId = r.I8();
            a.LockProgress = r.Unit(1f);
            a.Temperature = r.Unit(TemperatureUnit); a.LockThreat = r.Unit(GripUnit);
            a.AckInputTick = -1;
        }
    }
}
