using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// One tick of pilot intent: the same stick and throttle the flight test reads, plus the weapons.
    /// FireMissile is one-shot and consumed on the tick it is set; the gun and flares are held. With an enemy base designated it drops a bomb.
    /// </summary>
    public struct ControlInput
    {
        public float Pitch;     // -1..1, + pulls the nose up (asks the flight computer for g)
        public float Roll;      // -1..1, + rolls right
        public float Throttle;  // 0 = cruise power, 0.6 = full dry, 1 = full burner; below 0 to idle at -1, and the speed brake out at -2 (PilotInput.Brake)
        public bool FireGun;
        public bool FireMissile;
        public bool Flares;
        public bool OverPull;   // limiter off, held: pull past the g limit when fast, past the alpha limit into the stall when slow
        public bool HoldTurn;   // a full pull is caught at the best rate or best radius gate (PilotInput.HoldTurn): a player's own setting
        /// <summary>The enemy jet or ground target the pilot has designated, as its id + 1 (0: none). Missiles lock that jet only; bombs are for ground targets.</summary>
        public int Designated;

        public PilotInput Stick => new PilotInput { Pitch = Pitch, Roll = Roll, Throttle = Throttle, OverPull = OverPull, HoldTurn = HoldTurn };
    }

    /// <summary>Anything that flies a plane: a bot, a local player, later a network peer.</summary>
    public interface IPilot
    {
        void Think(World world, Aircraft self, float dt, ref ControlInput input);
        /// <summary><paramref name="who"/>, the pilot's own jet or another, went down and is back in a fresh one: what the pilot knew about it no longer holds.</summary>
        void Respawned(Aircraft self, Aircraft who) { }
    }

    /// <summary>Where the jets were: lets the server hit-test a round against the past its shooter saw (lag compensation).</summary>
    public interface IPoseHistory
    {
        /// <summary>
        /// Where <paramref name="a"/> was and how it was turned at <paramref name="tick"/> (fractional, on the world's tick
        /// count); false if not kept. The gun hits the jet's shape, so the orientation matters as much as the position.
        /// </summary>
        bool PoseAt(Aircraft a, float tick, out Vector3 position, out Quaternion rotation);
    }

    public sealed class Aircraft
    {
        public int Id;
        public int Team;
        public string Name;
        public AircraftDef Def;
        /// <summary>The missile it carries: the shared one, which the dev menu tunes. Harness jet variants (#58) may carry another.</summary>
        public MissileDef MissileKind = WeaponDefs.Missile;
        public IPilot Pilot;
        public bool IsPlayer;
        /// <summary>The jet a bot wingman flies formation on (the person leading its team), or -1. Never sent to clients.</summary>
        public int LeaderId = -1;

        /// <summary>What a bot in this seat flies through; idle under a person.</summary>
        public readonly BotHands Hands = new BotHands();
        /// <summary>The physics. Everything about where the jet is and how it moves is read from here.</summary>
        public readonly FlightBody Body = new FlightBody { Frame = FlightDefaults.Frame, Fbw = FlightDefaults.Fbw };
        /// <summary>Tests only: a jet that hangs still and is never stepped.</summary>
        public bool Frozen;

        public Vector3 Position { get => Body.Position; set => Body.Position = value; }
        public Quaternion Rotation { get => Body.Rotation; set => Body.Rotation = value; }
        public Vector3 Velocity => Body.Velocity;
        public float Speed => Body.Speed;
        public float LoadFactor => Body.G;
        public float TurnRate => Body.TurnRate;
        public Vector3 PrevPosition;
        public Quaternion PrevRotation = Quaternion.Identity;
        /// <summary>
        /// s the pilot's picture of the other jets is behind the world: 0 for a pilot in the world, the round trip plus the
        /// interpolation delay for one at the far end of a link. Gun rounds it fires are hit-tested against the other jets as
        /// they were that long ago when the world has a <see cref="World.History"/> (lag compensation).
        /// </summary>
        public float ViewDelay;
        /// <summary>
        /// What the person flying it is looking at, for the recording: the debrief shows a jet as its player saw it. The game
        /// writes the local player's, <see cref="Net.RemotePilot"/> a friend's. The sim never reads it (the designated enemy it flies by is
        /// <see cref="ControlInput.Designated"/>), so it is not in the state hash.
        /// </summary>
        public PilotView PilotView;
        /// <summary>World acceleration over the last tick, gravity included (for gun lead).</summary>
        public Vector3 Acceleration;
        /// <summary>Height above the ground or sea under the jet.</summary>
        public float Clearance;

        public EngineState Engine => Body.Burner ? EngineState.Burner : EngineState.Cruise;

        // Status
        public float Health;
        public bool Alive = true;
        public int Kills;
        /// <summary>Gun rounds fired this match (for accuracy in the test tools).</summary>
        public int RoundsFired;
        public string DeathCause;
        /// <summary>When it last went down (match time, s), and when it is back in a free-for-all: 0 for never.</summary>
        public float DownAt, RespawnAt;
        /// <summary>Seconds within the SAM sites' reach and sight, without a break; counted once for each truck firing at it.</summary>
        public float SamTime;
        /// <summary>The pair being fired at it: s until the second (0: none due), which site, and how many pairs went before.</summary>
        public float SamSecond;
        public int SamSite, SamPairs;
        internal Autopilot.SamPushAnswer SamPushKept;
        internal Autopilot.RoomAnswer RoomKept;
        internal Gunnery.AimAnswer AimKept;
        /// <summary>Seconds since one last fired at it, while it is hunted (<see cref="SamSites.Hunted"/>).</summary>
        public float SamQuiet;

        // Stores
        public int Missiles;
        /// <summary>Attack and defend's attackers have them (<see cref="AirfieldDef.Bombs"/>).</summary>
        public int Bombs;
        public int Flares;
        /// <summary>Gun rounds left; -1 is unlimited (the game's own rule).</summary>
        public int Rounds = -1;
        public float GunHeat;         // 0..1
        public bool GunOverheated;
        /// <summary>The gun's own lock (<see cref="GunDef.AimHelp"/>): on whom, and how far along, 0..1.</summary>
        public int GunLockId = -1;
        public float GunLock;
        public float GunCooldown, MissileCooldown, FlareCooldown;

        // Lock (WeaponDefs.Lock). Missiles lock the designated enemy only (ControlInput.Designated): its id once anything is built on it.
        public int LockTargetId = -1;
        /// <summary>The lock on that enemy: what a missile fired now would carry. Firing does not use it up.</summary>
        public float Lock;
        /// <summary>Lock over the tone line, 0..1: 1 is the lock tone (and when bots fire).</summary>
        public float LockProgress;
        /// <summary>1 when cold, more the longer the afterburner has been held: it multiplies how fast every enemy builds lock on this jet.</summary>
        public float Heat = 1f;
        /// <summary>The lock this jet has built on each enemy, by id (host only: a client gets Lock).</summary>
        public readonly Dictionary<int, float> Built = new Dictionary<int, float>();
        /// <summary>Whether a missile fired now would reach the locked jet if it flew straight on.</summary>
        public bool LockInRange;
        public float NextEnvelope;

        // Sensors and warnings (rebuilt every tick by Sensors.Update)
        public readonly HashSet<int> OwnContacts = new HashSet<int>();
        /// <summary>When this jet's radar or eyes last had each enemy in the open (World.Time), for SimConfig.RadarHold.</summary>
        public readonly Dictionary<int, float> RadarSaw = new Dictionary<int, float>();
        public readonly HashSet<int> KnownContacts = new HashSet<int>();
        /// <summary>Enemies our radars can't tell from another beside them (SimConfig.JetRadarCell): their id, and the id of the contact standing for them all.</summary>
        public readonly Dictionary<int, int> Merged = new Dictionary<int, int>();
        /// <summary>The contact an enemy shows as: itself, or the one standing for its group.</summary>
        public int ContactId(int id) => Merged.TryGetValue(id, out int contact) ? contact : id;
        /// <summary>The formation this jet is in, one blip to the ground radar (SimConfig.GroundRadarCell): the lowest id in it (its own when alone), and how many jets.</summary>
        public int FormationId = -1, FormationSize = 1;
        /// <summary>The same for the jets a jet's radar shows as one contact (SimConfig.JetRadarCell).</summary>
        public int TightId = -1, TightSize = 1;
        /// <summary>Whether this jet's radar is on. Only a bot flying a silent role turns it off, and only with SimConfig.RadarWarning.</summary>
        public bool RadarOn = true;
        /// <summary>
        /// Radar warning (SimConfig.RadarWarning): a flat unit direction toward each enemy radar whose cone has us in reach, in
        /// aircraft order. A bearing only: no range, no height, no track, and never shared with the team.
        /// </summary>
        public readonly List<Vector3> Heard = new List<Vector3>();
        public Missile Incoming;      // most urgent missile homing on us that we know about
        public float IncomingTime;    // its seconds to impact
        public Vector3 IncomingDirection;
        public readonly List<Missile> AllIncoming = new List<Missile>(); // every one we know of, most urgent first
        /// <summary>
        /// The most lock an armed enemy has on this jet right now, counting only enemies our team can see: heat seekers give no
        /// warning, so a jet sneaking up is not given away. The HUD's arc under the tail shows it; bots do not use it.
        /// </summary>
        public float LockOnMe;

        public ControlInput Input;

        public AircraftType Type => Def.Type;
        public Vector3 Forward => Body.Forward;
        public Vector3 Up => Body.Up;
        public Vector3 Right => Body.Right;
        public float Altitude => Position.Y;
        /// <summary>The speed of the best turn here and now (see <see cref="FlightBody.BestTurnSpeed"/>).</summary>
        public float BestTurnSpeed => Body.BestTurnSpeed;

        /// <summary>Specific energy as an "energy height" in metres: altitude + v²/2g.</summary>
        public float EnergyHeight => Position.Y + Speed * Speed / (2f * SimMath.G);

        public Aircraft(int id, int team, AircraftDef def)
        {
            Id = id;
            Team = team;
            Def = def;
            Body.Frame = def.Frame;
            Body.Fbw = def.Fbw;
            Name = def.Name;
            Health = def.Health;
            Missiles = def.Missiles;
            Flares = def.Flares;
        }

        /// <summary>A fresh jet for the same pilot: whole, cold and full, at a new place. The score and the count of rounds fired (it names rounds online) go on.</summary>
        public void Renew(Vector3 position, Vector3 forward, float speed)
        {
            Alive = true;
            DeathCause = null;
            RespawnAt = 0f;
            Health = Def.Health;
            Missiles = Def.Missiles;
            Flares = Def.Flares;
            Rounds = WeaponDefs.Gun.Rounds > 0 ? WeaponDefs.Gun.Rounds : -1;
            GunHeat = GunCooldown = MissileCooldown = FlareCooldown = 0f;
            GunOverheated = false;
            SamTime = SamSecond = SamQuiet = 0f;
            Heat = 1f;
            Built.Clear();
            RadarSaw.Clear();
            LockTargetId = -1;
            Lock = LockProgress = 0f;
            Input = default;
            Hands.Reset();
            Body.Reset(position, forward, speed);
            UpdateStores(); // after Reset, as World.Spawn does
            Acceleration = Vector3.Zero;
            PrevPosition = Position;
            PrevRotation = Rotation;
        }

        /// <summary>
        /// The weight and drag of the bombs still on board. Missiles and flares have neither (owner, 2026-12-30): with them, a jet
        /// that threw its missiles away flew better than one that kept them. Call once the jet is made, and after anything
        /// changes the bomb count.
        /// </summary>
        public void UpdateStores()
        {
            Body.StoresMass = Bombs * WeaponDefs.Bomb.LaunchMass;
            Body.StoresDrag = Bombs * WeaponDefs.Bomb.RailDrag;
        }

        /// <summary>
        /// Flies one tick on <see cref="Input"/>'s stick: <see cref="World.FlightSteps"/> steps of the body. The server's
        /// world does this for every jet; a client does it to predict its own (sim/net).
        /// </summary>
        public void Fly(float dt)
        {
            PrevPosition = Position;
            PrevRotation = Rotation;
            if (Frozen) return;
            Vector3 v0 = Velocity;
            Body.Input = Input.Stick;
            for (int i = 0; i < World.FlightSteps; i++) Body.Step(i == World.FlightSteps - 1);
            Acceleration = (Velocity - v0) / dt;
        }
    }

    /// <summary>What a missile follows. Bomb: nothing, ever; it is a bomb, and falls.</summary>
    public enum TrackKind { None, Aircraft, Flare, Bomb }

    public sealed class Missile
    {
        public int Id;
        public MissileDef Def;
        public int ShooterId;
        public int Team;
        public int TargetId;       // the jet or ground target it was fired at

        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
        public float Mass;
        public float Age;
        public bool Alive = true;

        // Seeker
        public TrackKind Track = TrackKind.Aircraft;
        public int TrackId;        // aircraft or flare id; a bomb's ground target
        public bool IsBomb => Track == TrackKind.Bomb;
        /// <summary>
        /// The missile's lock: at 0 it stops tracking; any left at impact is a kill (WeaponDefs.Lock). A launch sets it; a
        /// missile made any other way (tests, the harness) starts at this.
        /// </summary>
        public float Lock = 100f;
        /// <summary>The flare burst on this missile (<see cref="World.FlareChunks"/>): its pairs so far, and the world's time at the last.</summary>
        public float Burst, BurstAt;
        public bool Detected;      // the target's team knows it is there

        public bool Tracking => Track != TrackKind.None;
        public float Speed => Velocity.Length();
        public Vector3 Direction => SimMath.SafeNormalize(Velocity, SimMath.Forward);
        public bool MotorBurning => Age < Def.BurnTime;
        /// <summary>Its target took its lock to zero. It can't hurt that jet any more; any other enemy it passes, it can.</summary>
        public bool Beaten => Lock <= 0f;
        /// <summary>Following this jet.</summary>
        public bool Homing(int targetId) => Track == TrackKind.Aircraft && TrackId == targetId;

        /// <summary>Estimated seconds until it reaches the target.</summary>
        public float TimeToImpact(Aircraft target)
        {
            Vector3 to = target.Position - Position;
            float d = to.Length();
            if (d < 1f) return 0f;
            float closing = Vector3.Dot(Velocity - target.Velocity, to / d);
            return closing < 20f ? 99f : d / closing;
        }

        /// <summary>
        /// The debrief's: its age and lock when the target was first warned of it. Null in a match, where the HUD notes them
        /// itself (snapshots don't carry them).
        /// </summary>
        public (float Age, float Lock)? Warned;

        /// <summary>
        /// The HUD's time marker, in points of lock: the lock it had when first shown, running down to 0 at impact. Less
        /// lock than this means that, drained as fast as so far, it is gone before the missile arrives.
        /// </summary>
        public float LockPace(float timeToImpact, float shownAge, float shownLock) =>
            shownLock * timeToImpact / Math.Max(timeToImpact + Math.Max(Age - shownAge, 0f), 0.01f);
    }

    /// <summary>A burning decoy: bright at first, fading out over a few seconds, falling away behind the jet.</summary>
    public sealed class Flare
    {
        public int Id;
        public int OwnerId;
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
        public float Age;

        public float Glow(FlareDef d) => SimMath.Clamp01(1f - Age / d.BurnTime);
    }

    public struct Bullet
    {
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
        /// <summary>Where it left the gun: how far off its target was then sets its damage.</summary>
        public Vector3 Fired;
        public float Age;
        public int OwnerId;
        /// <summary>Which of its owner's rounds this is (the owner's <see cref="Aircraft.RoundsFired"/> when it fired): with the owner, it names the round online.</summary>
        public int Serial;
        /// <summary>
        /// How it was fired: on world tick <see cref="Tick"/>, <see cref="Late"/> s into it, off the boresight by
        /// <see cref="SpreadX"/> (right) and <see cref="SpreadY"/> (up). With the shooter's pose then, that is the whole
        /// round (<see cref="World.NewRound"/>), so online a client can make it from a few bytes.
        /// </summary>
        public int Tick;
        public float Late, SpreadX, SpreadY;
        public int Team;
        /// <summary>s back in time the round looks for the jets it can hit: its shooter's <see cref="Aircraft.ViewDelay"/> when it fired.</summary>
        public float Rewind;
        /// <summary>How much of the jet's size doesn't count for it: 0, all of it does (<see cref="GunDef.HitShare"/> when it was fired).</summary>
        public float Shrink;
    }

    /// <summary>Last ground-radar return on an enemy: no type, no altitude.</summary>
    public struct SweepBlip
    {
        public Vector3 Position; // Y is always 0
        public Vector3 Heading;
        public float Time;
    }

    public enum SimEventType
    {
        MissileLaunched,
        MissileHit,       // burst close enough to hurt
        MissileDefeated,  // stopped chasing its target (Text says why)
        GunHit,
        Kill,
        Flares,           // a pair dropped
        FlaresEmpty,
        MissileBurst,     // went off at the flare that beat it: hurts nobody
        Sweep,
        GroundKill,       // a ground target destroyed
        BombDropped,
        BombBurst,        // on the ground; its target is the ground target it hurt, or -1
        MatchOver,
    }

    public struct SimEvent
    {
        public SimEventType Type;
        public float Time;
        public int ActorId;
        public int TargetId;
        public Vector3 Position;
        public string Text;
    }
}
