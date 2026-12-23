using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// One tick of pilot intent: the same stick and throttle the flight test reads, plus the weapons.
    /// FireMissile is one-shot and consumed on the tick it is set; the gun and flares are held.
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
        /// <summary>The enemy the pilot has designated, as its id + 1 (0: none). Missiles lock that one only.</summary>
        public int Designated;

        public PilotInput Stick => new PilotInput { Pitch = Pitch, Roll = Roll, Throttle = Throttle, OverPull = OverPull };
    }

    /// <summary>Anything that flies a plane: a bot, a local player, later a network peer.</summary>
    public interface IPilot
    {
        void Think(World world, Aircraft self, float dt, ref ControlInput input);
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
        /// <summary>What it took into the match (null: the aircraft's defaults).</summary>
        public Loadout Loadout;
        /// <summary>Pairs of jammer pods: each makes its radar reach further, enemy radar reach it less far, and seekers see less of its heat.</summary>
        public int JammerPairs;
        public int StartFlares;
        /// <summary>The missile on its pylons: the shared one, which the dev menu tunes. Harness jet variants (#58) may carry another.</summary>
        public MissileDef MissileKind = WeaponDefs.Missile;
        public IPilot Pilot;
        public bool IsPlayer;
        /// <summary>The jet a bot wingman flies formation on (the person leading its team), or -1. Never sent to clients.</summary>
        public int LeaderId = -1;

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
        public float OutOfBoundsTime;

        // Stores
        public int Missiles;
        public int Flares;
        /// <summary>Gun rounds left; -1 is unlimited (the game's own rule).</summary>
        public int Rounds = -1;
        public float GunHeat;         // 0..1
        public bool GunOverheated;
        public float GunCooldown, MissileCooldown, FlareCooldown;

        // Threat (WeaponDefs.Threat). Missiles lock the designated enemy only (ControlInput.Designated): its id once anything is built on it.
        public int LockTargetId = -1;
        /// <summary>The threat a shot fired now would carry: the lock target's base threat plus what we have built on it.</summary>
        public float LockThreat;
        /// <summary>LockThreat over the good-shot line, 0..1: 1 is the lock tone (and when bots fire).</summary>
        public float LockProgress;
        /// <summary>This jet's own base threat, from its afterburner: every enemy sees the same.</summary>
        public float BaseThreat;
        /// <summary>The threat this jet has built on each enemy, by id (host only: a client gets LockThreat).</summary>
        public readonly Dictionary<int, float> Built = new Dictionary<int, float>();
        /// <summary>What this jet's flying took off each missile on it this tick, per second (turning plus energy bled).</summary>
        public float DefendRate;
        public Vector3 ThreatPrevVelocity;
        public float ThreatPrevEnergy;
        /// <summary>Whether a missile fired now would reach the locked jet if it flew straight on.</summary>
        public bool LockInRange;
        public float NextEnvelope;

        // Sensors and warnings (rebuilt every tick by Sensors.Update)
        public readonly HashSet<int> OwnContacts = new HashSet<int>();
        public readonly HashSet<int> KnownContacts = new HashSet<int>();
        /// <summary>Enemies radar can't tell from another in the same tight formation: their id, and the id of the contact standing for them all.</summary>
        public readonly Dictionary<int, int> Merged = new Dictionary<int, int>();
        /// <summary>The contact an enemy shows as: itself, or the one standing for its formation.</summary>
        public int ContactId(int id) => Merged.TryGetValue(id, out int contact) ? contact : id;
        /// <summary>The tight formation this jet is in: the lowest id in it (its own when alone), and how many jets.</summary>
        public int FormationId = -1, FormationSize = 1;
        /// <summary>Whether this jet's radar is on. Only a bot flying a silent role turns it off, and only with SimConfig.RadarWarning.</summary>
        public bool RadarOn = true;
        /// <summary>
        /// Radar warning (SimConfig.RadarWarning): a flat unit direction toward each enemy radar whose cone has us in reach, in
        /// aircraft order. A bearing only: no range, no height, no track, and never shared with the team.
        /// </summary>
        public readonly List<Vector3> Heard = new List<Vector3>();
        public Missile Threat;        // most urgent missile homing on us that we know about
        public float ThreatTime;      // its seconds to impact
        public Vector3 ThreatDirection;
        public readonly List<Missile> Threats = new List<Missile>(); // every one we know of, most urgent first
        /// <summary>
        /// How easy a missile target this jet is right now: the most threat a missile fired at it this moment would carry.
        /// Its own base threat always, plus what an armed enemy that has its seeker on it has built, but only an enemy our
        /// team can see: heat seekers give no warning, so a jet sneaking up is not given away. The HUD's threat arc shows it;
        /// bots do not use it.
        /// </summary>
        public float ThreatOnMe;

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
            Flares = StartFlares = def.Flares;
        }

        /// <summary>The weight and drag of what's still on board. Call after anything changes the missile or flare count.</summary>
        public void UpdateStores()
        {
            var p = WeaponDefs.Pods;
            int cm = Loadout != null ? 2 * Loadout.Count(Store.Countermeasures) : 0, jam = 2 * JammerPairs;
            Body.StoresMass = Missiles * MissileKind.LaunchMass + Flares * WeaponDefs.Flare.Mass + cm * p.CountermeasureMass + jam * p.JammerMass;
            Body.StoresDrag = Missiles * MissileKind.RailDrag + cm * p.CountermeasureDrag + jam * p.JammerDrag;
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
            for (int i = 0; i < World.FlightSteps; i++) Body.Step();
            Acceleration = (Velocity - v0) / dt;
        }

        /// <summary>Arm the jet for the match. Only before it starts: weapons are reset.</summary>
        public void Apply(Loadout l)
        {
            Loadout = l;
            Missiles = l.Missiles;
            Flares = StartFlares = Def.Flares + l.ExtraFlares;
            JammerPairs = l.JammerPairs;
            UpdateStores();
        }
    }

    public enum TrackKind { None, Aircraft, Flare }

    public sealed class Missile
    {
        public int Id;
        public MissileDef Def;
        public int ShooterId;
        public int Team;
        public int TargetId;       // the jet it was fired at

        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
        public float Mass;
        public float Age;
        public bool Alive = true;

        // Seeker
        public TrackKind Track = TrackKind.Aircraft;
        public int TrackId;        // aircraft or flare id
        public Vector3 LastSeen;   // line of sight when the seeker last had something
        public float Blind;        // seconds with nothing in view
        /// <summary>
        /// The missile's threat: at 0 the lock breaks; any left at impact is a kill (WeaponDefs.Threat). A launch sets it; a
        /// missile made any other way (tests, the harness) starts at a full built threat.
        /// </summary>
        public float Threat = 100f;
        public bool Detected;      // the target's team knows it is there
        public float LastG;        // lateral g it pulled last step

        public bool Tracking => Track != TrackKind.None;
        public float Speed => Velocity.Length();
        public Vector3 Direction => SimMath.SafeNormalize(Velocity, SimMath.Forward);
        public bool MotorBurning => Age < Def.BurnTime;
        /// <summary>Its target took its threat to zero. It can't hurt that jet any more; any other enemy it passes, it can.</summary>
        public bool Beaten => Threat <= 0f;
        public bool Homing(int aircraftId) => Track == TrackKind.Aircraft && TrackId == aircraftId;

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
        /// The debrief's: its age and threat when the target was first warned of it. Null in a match, where the HUD notes them
        /// itself (snapshots don't carry them).
        /// </summary>
        public (float Age, float Threat)? Warned;

        /// <summary>
        /// The HUD's time marker, in points of threat: the threat it had when first shown, running down to 0 at impact. Less
        /// threat than this means that, drained as fast as so far, it is gone before the missile arrives.
        /// </summary>
        public float ThreatPace(float timeToImpact, float shownAge, float shownThreat) =>
            shownThreat * timeToImpact / Math.Max(timeToImpact + Math.Max(Age - shownAge, 0f), 0.01f);
    }

    /// <summary>A burning decoy: hot at first, fading out over a few seconds, falling away behind the jet.</summary>
    public sealed class Flare
    {
        public int Id;
        public int OwnerId;
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
        public float Age;

        public float Heat(FlareDef d) => d.Heat * SimMath.Clamp01(1f - Age / d.BurnTime);
    }

    public struct Bullet
    {
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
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
