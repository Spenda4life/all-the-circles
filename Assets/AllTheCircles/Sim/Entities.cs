using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// One tick of pilot intent. Axes are continuous; the one-shot actions (missile, target cycle,
    /// countermeasures, ability) are consumed by the world on the tick they're set.
    /// </summary>
    public struct ControlInput
    {
        public float Pitch;     // -1..1, positive pulls the nose up
        public float Roll;      // -1..1, positive rolls right
        public float Yaw;       // -1..1, positive yaws right
        public float Throttle;  // 0..1

        public bool FireGun;        // held
        public bool FireMissile;    // one-shot
        public bool CycleMissile;   // one-shot
        public bool CycleTarget;    // one-shot
        public bool HasTargetRequest;
        public int TargetRequest;   // lock this id (bots use it), -1 = clear
        public bool Flare;          // one-shot
        public bool Chaff;          // one-shot
        public bool Ability;        // one-shot (AWACS jam)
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

        // Kinematic state
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Quaternion Rotation = Quaternion.Identity;
        public Quaternion PrevRotation = Quaternion.Identity;
        public float Speed;
        public float Throttle = 0.85f;
        public float LoadFactor = 1f; // G, for the HUD
        public float TurnRate;        // rad/s actually being pulled

        // Status
        public float Health;
        public bool Alive = true;
        public int Kills;
        public string DeathCause;
        public float OutOfBoundsTime;

        // Stores
        public int RadarMissiles, IrMissiles, GunRounds, Flares, Chaff;
        public MissileKind SelectedMissile;
        public float GunCooldown, MissileCooldown, CountermeasureCooldown;
        public float BayOpenTimer;
        public float JamTimer, JamCooldown;

        // Sensors (rebuilt every tick by Sensors.Update)
        public int LockedTargetId = -1;
        public readonly HashSet<int> RadarContacts = new HashSet<int>();
        public readonly HashSet<int> OwnContacts = new HashSet<int>();
        public readonly HashSet<int> KnownContacts = new HashSet<int>();
        public readonly List<int> LockedBy = new List<int>();
        public bool MissileWarning;
        public Vector3 MissileWarningDirection;
        public bool Jammed;
        public bool DatalinkActive;

        public ControlInput Input;

        public AircraftType Type => Def.Type;
        public Vector3 Forward => Vector3.Transform(SimMath.Forward, Rotation);
        public Vector3 Up => Vector3.Transform(SimMath.Up, Rotation);
        public Vector3 Right => Vector3.Transform(SimMath.Right, Rotation);
        public Vector3 Velocity => Forward * Speed;
        public float Altitude => Position.Y;

        /// <summary>Specific energy as an "energy height" in metres: altitude + v²/2g.</summary>
        public float EnergyHeight => Position.Y + Speed * Speed / (2f * SimMath.G);

        public float CurrentSignature => BayOpenTimer > 0 ? Math.Max(Def.Signature, SimConfig.BayOpenSignature) : Def.Signature;

        public int MissilesOf(MissileKind kind) => kind == MissileKind.Radar ? RadarMissiles : IrMissiles;

        public Aircraft(int id, int team, AircraftDef def)
        {
            Id = id;
            Team = team;
            Def = def;
            Name = def.Name;
            Health = def.Health;
            RadarMissiles = def.RadarMissiles;
            IrMissiles = def.IrMissiles;
            GunRounds = def.GunRounds;
            Flares = def.Flares;
            Chaff = def.Chaff;
            SelectedMissile = def.RadarMissiles > 0 ? MissileKind.Radar : MissileKind.IR;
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

        public bool Tracking = true;   // still has (or remembers) its target
        public bool Active;            // radar: autonomous seeker on ("pitbull")
        public bool Supported;         // radar: shooter or AWACS currently feeding it updates
        public float NotchTime;
        public float OutOfConeTime;    // seekers get a brief memory before giving up
        public Vector3 LastKnownPos;
        public Vector3 LastKnownVel;
        public float LastKnownTime;

        public MissileKind Kind => Def.Kind;
        public Vector3 Velocity => Direction * Speed;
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

    public enum SimEventType
    {
        MissileLaunched,
        MissileHit,
        MissileDefeated,
        GunHit,
        Kill,
        Flare,
        Chaff,
        Jam,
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
