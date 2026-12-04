using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// One tick of pilot intent. Axes are continuous; the one-shot actions (missile, countermeasure)
    /// are consumed by the world on the tick they're set.
    /// </summary>
    public struct ControlInput
    {
        public float Pitch;     // -1..1, positive pulls the nose up
        public float Roll;      // -1..1, positive rolls right
        public float Yaw;       // -1..1, positive yaws right
        public EngineState Engine;
        public bool FireGun;         // held
        public bool FireMissile;     // one-shot
        public bool Countermeasure;  // one-shot
    }

    /// <summary>Anything that flies a plane: a bot, a local player, later a network peer.</summary>
    public interface IPilot
    {
        void Think(World world, Aircraft self, float dt, ref ControlInput input);
    }

    public sealed class Aircraft
    {
        public int Id;
        public int Team;
        public string Name;
        public AircraftDef Def;
        public IPilot Pilot;
        public bool IsPlayer;
        public Order Order;

        // Kinematic state
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Quaternion Rotation = Quaternion.Identity;
        public Quaternion PrevRotation = Quaternion.Identity;
        public float Speed;
        public EngineState Engine;    // what the engine is really doing (no burner without fuel)
        public float LoadFactor = 1f; // G, for the HUD
        public float TurnRate;        // rad/s actually being pulled

        // Status
        public float Health;
        public bool Alive = true;
        public int Kills;
        public string DeathCause;
        public float OutOfBoundsTime;

        // Stores
        public float Fuel;
        public int Missiles;
        public int Countermeasures;
        public float GunHeat;         // 0..1
        public bool GunOverheated;
        public float GunCooldown, MissileCooldown, CmCooldown;

        // Auto-lock
        public int LockTargetId = -1;
        public float LockProgress;    // 0..1, 1 = may fire

        // Sensors and warnings (rebuilt every tick by Sensors.Update)
        public readonly HashSet<int> OwnContacts = new HashSet<int>();
        public readonly HashSet<int> KnownContacts = new HashSet<int>();
        public float LockedOnMe;      // strongest enemy lock on us, 0..1
        public Vector3 LockedFrom;    // direction to whoever has it
        public Missile Threat;        // most urgent missile homing on us
        public float ThreatTime;      // its seconds to impact
        public Vector3 ThreatDirection;
        public readonly List<Missile> Threats = new List<Missile>(); // every missile homing on us, most urgent first

        public ControlInput Input;

        public AircraftType Type => Def.Type;
        public Vector3 Forward => Vector3.Transform(SimMath.Forward, Rotation);
        public Vector3 Up => Vector3.Transform(SimMath.Up, Rotation);
        public Vector3 Right => Vector3.Transform(SimMath.Right, Rotation);
        public Vector3 Velocity => Forward * Speed;
        public float Altitude => Position.Y;
        public float FuelFraction => Def.Fuel > 0 ? Fuel / Def.Fuel : 0f;

        /// <summary>Turning hard enough, and cool enough, for a countermeasure to work.</summary>
        public bool BreakingHard => Engine != EngineState.Burner &&
                                    TurnRate >= SimConfig.CmTurnFraction * FlightModel.MaxTurnRate(Def, Speed);

        /// <summary>Specific energy as an "energy height" in metres: altitude + v²/2g.</summary>
        public float EnergyHeight => Position.Y + Speed * Speed / (2f * SimMath.G);

        public Aircraft(int id, int team, AircraftDef def)
        {
            Id = id;
            Team = team;
            Def = def;
            Name = def.Name;
            Health = def.Health;
            Fuel = def.Fuel;
            Missiles = def.Missiles;
            Countermeasures = def.Countermeasures;
        }
    }

    public sealed class Missile
    {
        public int Id;
        public MissileDef Def;
        public int ShooterId;
        public int Team;
        public int TargetId;

        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Direction;
        public float Speed;
        public float Age;
        public bool Alive = true;
        public bool Tracking = true;
        public float OutOfConeTime;
        public bool Detected;      // the target's team knows it is there
        public float Quality = 1f; // World.ShotQuality at launch
        public float Shake;        // seconds of hard turning it has had to follow

        public Vector3 Velocity => Direction * Speed;

        /// <summary>Estimated seconds until it reaches the target.</summary>
        public float TimeToImpact(Aircraft target)
        {
            Vector3 to = target.Position - Position;
            float d = to.Length();
            if (d < 1f) return 0f;
            float closing = Vector3.Dot(Velocity - target.Velocity, to / d);
            return closing < 20f ? 99f : d / closing;
        }
    }

    public struct Bullet
    {
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
        public float Age;
        public int OwnerId;
        public int Team;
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
        MissileHit,
        MissileDefeated,
        GunHit,
        Kill,
        Countermeasure,       // popped and worked, or popped with nothing to fool
        CountermeasureWasted, // a missile was in the air and it didn't work (Text says why)
        CountermeasureEmpty,
        Flameout,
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
