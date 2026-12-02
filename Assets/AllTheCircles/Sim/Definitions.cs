using System.Collections.Generic;

namespace AllTheCircles.Sim
{
    public enum AircraftType
    {
        Interceptor = 0,
        Dogfighter = 1,
        MissileTruck = 2,
        Awacs = 3,
        Stealth = 4,
    }

    public enum MissileKind
    {
        Radar = 0,
        IR = 1,
    }

    /// <summary>
    /// Stat block for one aircraft. All balance numbers live here (and in <see cref="WeaponDefs"/>)
    /// so tuning never means touching behaviour code. Units: metres, seconds, m/s, m/s², degrees.
    /// </summary>
    public sealed class AircraftDef
    {
        public AircraftType Type;
        public string Name;
        public string Role;
        public string Analogue;
        public string Description;

        // --- Flight / energy ---
        public float MaxSpeed;        // level, full-throttle top speed
        public float Thrust;          // m/s² of acceleration at full throttle
        public float CornerSpeed;     // speed with the best instantaneous turn rate
        public float MaxTurnRate;     // deg/s at corner speed
        public float RollRate;        // deg/s
        public float StallSpeed;      // below this the nose drops and controls go soft
        public float TurnBleed;       // m/s² of speed lost while pulling max at/above corner speed

        // --- Sensors ---
        public float RadarRange;      // vs a signature-1.0 target
        public float RadarHalfAngle;  // degrees off the nose (180 = all-round)
        public float Signature;       // how visible we are to radar (1 = normal fighter)
        public float LowBandFloor;    // minimum signature this radar sees (lets AWACS see stealth)
        public bool LpiRadar;         // our locks don't set off enemy RWR
        public bool DatalinkHub;      // shares the whole team's picture (and missile warnings) while alive
        public bool IgnoresNotch;     // big look-down radar: targets can't hide in the clutter from it

        // --- Survivability / loadout ---
        public float Health = 100f;
        public int RadarMissiles;
        public int IrMissiles;
        public int GunRounds;
        public int Flares;
        public int Chaff;
        public bool CanJam;

        // --- Bot hints (how the AI flies this role) ---
        public float BotRadarShootFraction = 0.7f; // fire radar missiles at this fraction of max range
        public int BotMaxMissilesInFlight = 1;
        public bool BotPrefersDrag;               // defend radar missiles by running rather than notching
        public bool BotKeepsDistance;             // extend away instead of merging
    }

    public sealed class MissileDef
    {
        public MissileKind Kind;
        public string Name;
        public float MaxLaunchRange;
        public float MinLaunchRange;
        public float BoostTime;
        public float BoostAccel;
        public float DragK;            // speed loss = DragK * v²
        public float MaxG;             // turn limit
        public float TurnBleed;        // m/s² lost at full-g pull
        public float MinSpeed;         // below this (after boost) the missile is defeated
        public float MaxAge;
        public float SeekerHalfAngle;  // degrees
        public float ActiveRange;      // radar: goes autonomous ("pitbull") inside this
        public float FuseRadius;
        public float Damage;
        public float NotchSpeed;       // radar: target radial speed below this = hidden in clutter
        public float NotchTimeToBreak; // radar: seconds in the notch before the missile loses track
        public float DecoyChance;      // chance one countermeasure breaks the lock (base)
    }

    public sealed class GunDef
    {
        public float RoundsPerSecond = 15f;
        public float MuzzleSpeed = 950f;
        public float Lifetime = 1.3f;
        public float HitRadius = 12f;
        public float Damage = 10f;
        public float SpreadRadians = 0.004f;
    }

    public static class WeaponDefs
    {
        public static readonly MissileDef Radar = new MissileDef
        {
            Kind = MissileKind.Radar,
            Name = "Lance (radar)",
            MaxLaunchRange = 16000f,
            MinLaunchRange = 600f,
            BoostTime = 6f,
            BoostAccel = 70f,
            DragK = 8e-5f,
            MaxG = 30f,
            TurnBleed = 30f,
            MinSpeed = 230f,
            MaxAge = 45f,
            SeekerHalfAngle = 55f,
            ActiveRange = 6000f,
            FuseRadius = 20f,
            Damage = 100f,
            NotchSpeed = 25f,
            NotchTimeToBreak = 1.5f,
            DecoyChance = 0.03f,
        };

        public static readonly MissileDef IR = new MissileDef
        {
            Kind = MissileKind.IR,
            Name = "Viper (IR)",
            MaxLaunchRange = 3200f,
            MinLaunchRange = 300f,
            BoostTime = 2.5f,
            BoostAccel = 110f,
            DragK = 2.5e-4f,
            MaxG = 40f,
            TurnBleed = 30f,
            MinSpeed = 200f,
            MaxAge = 12f,
            SeekerHalfAngle = 30f,
            ActiveRange = 0f,
            FuseRadius = 12f,
            Damage = 100f,
            NotchSpeed = 0f,
            NotchTimeToBreak = 0f,
            DecoyChance = 0.3f,
        };

        public static readonly GunDef Gun = new GunDef();

        public static MissileDef For(MissileKind kind) => kind == MissileKind.Radar ? Radar : IR;
    }

    public static class AircraftDefs
    {
        public static readonly AircraftDef Interceptor = new AircraftDef
        {
            Type = AircraftType.Interceptor,
            Name = "Interceptor",
            Role = "Fast",
            Analogue = "MiG-25 / F-14",
            Description = "Fastest plane in the sky. Picks its fights, drags missiles out of energy, runs down slow targets. Hates a turning fight.",
            MaxSpeed = 360f, Thrust = 42f, CornerSpeed = 230f, MaxTurnRate = 13f, RollRate = 150f, StallSpeed = 110f, TurnBleed = 50f,
            RadarRange = 12000f, RadarHalfAngle = 60f, Signature = 1.0f,
            RadarMissiles = 4, IrMissiles = 0, GunRounds = 300, Flares = 8, Chaff = 8,
            BotRadarShootFraction = 0.7f, BotMaxMissilesInFlight = 1, BotPrefersDrag = true,
        };

        public static readonly AircraftDef Dogfighter = new AircraftDef
        {
            Type = AircraftType.Dogfighter,
            Name = "Dogfighter",
            Role = "High turn rate",
            Analogue = "F-16 / Su-27",
            Description = "Best turn rate in the game. Gun and heat-seekers. Short radar, so it has to survive the approach to reach the merge, but once it's there, nothing out-turns it.",
            MaxSpeed = 300f, Thrust = 36f, CornerSpeed = 170f, MaxTurnRate = 22f, RollRate = 240f, StallSpeed = 70f, TurnBleed = 28f,
            RadarRange = 9000f, RadarHalfAngle = 60f, Signature = 0.55f,
            RadarMissiles = 2, IrMissiles = 4, GunRounds = 500, Flares = 12, Chaff = 6,
            BotRadarShootFraction = 0.5f, BotMaxMissilesInFlight = 1,
        };

        public static readonly AircraftDef MissileTruck = new AircraftDef
        {
            Type = AircraftType.MissileTruck,
            Name = "Missile Truck",
            Role = "Missile truck",
            Analogue = "F-15E / Su-30",
            Description = "Big radar, eight long-range missiles. Wins by volume of fire at range. Wallows in a turning fight and can't shoot what it can't see.",
            MaxSpeed = 300f, Thrust = 30f, CornerSpeed = 200f, MaxTurnRate = 14f, RollRate = 150f, StallSpeed = 95f, TurnBleed = 40f,
            RadarRange = 18000f, RadarHalfAngle = 60f, Signature = 1.3f,
            RadarMissiles = 8, IrMissiles = 0, GunRounds = 300, Flares = 8, Chaff = 10,
            BotRadarShootFraction = 0.65f, BotMaxMissilesInFlight = 2, BotKeepsDistance = true,
        };

        public static readonly AircraftDef Awacs = new AircraftDef
        {
            Type = AircraftType.Awacs,
            Name = "AWACS",
            Role = "Radar command",
            Analogue = "E-2 / E-3",
            Description = "No weapons. A 360° radar that even sees stealth at medium range, and a datalink that shares the whole picture with the team. Guides teammates' missiles and jams enemy radars. Keep it alive.",
            MaxSpeed = 190f, Thrust = 14f, CornerSpeed = 140f, MaxTurnRate = 8f, RollRate = 70f, StallSpeed = 70f, TurnBleed = 20f,
            RadarRange = 30000f, RadarHalfAngle = 180f, Signature = 2.0f, LowBandFloor = 0.5f, DatalinkHub = true, IgnoresNotch = true,
            Health = 160f, RadarMissiles = 0, IrMissiles = 0, GunRounds = 0, Flares = 12, Chaff = 12, CanJam = true,
            BotKeepsDistance = true,
        };

        public static readonly AircraftDef Stealth = new AircraftDef
        {
            Type = AircraftType.Stealth,
            Name = "Stealth",
            Role = "Stealth",
            Analogue = "F-22 / F-35",
            Description = "Enemy radars see it at a quarter of normal range, and its own locks are silent. Only four missiles, and opening the bays to fire makes it easier to see for a moment.",
            MaxSpeed = 320f, Thrust = 36f, CornerSpeed = 200f, MaxTurnRate = 17f, RollRate = 200f, StallSpeed = 85f, TurnBleed = 34f,
            RadarRange = 13000f, RadarHalfAngle = 60f, Signature = 0.25f, LpiRadar = true,
            RadarMissiles = 2, IrMissiles = 2, GunRounds = 300, Flares = 8, Chaff = 8,
            BotRadarShootFraction = 0.4f, BotMaxMissilesInFlight = 1,
        };

        public static readonly IReadOnlyList<AircraftDef> All = new[] { Interceptor, Dogfighter, MissileTruck, Awacs, Stealth };

        public static AircraftDef Get(AircraftType type) => All[(int)type];
    }

    /// <summary>Global tuning that isn't tied to one aircraft.</summary>
    public static class SimConfig
    {
        public const float TickRate = 60f;
        public const float Dt = 1f / TickRate;

        public const float VisualRange = 3000f;
        public const float NotchMinRange = 3000f;   // inside this, radars burn through the notch
        public const float NotchMaxSignature = 1.5f; // targets this big can't notch at all
        public const float ArenaRadius = 35000f;
        public const float OutOfBoundsKillTime = 15f;
        public const float ServiceCeiling = 12000f;
        public const float TimeLimit = 600f;

        public const float JamDuration = 8f;
        public const float JamCooldown = 30f;
        public const float JamRadius = 30000f;
        public const float JamRangeFactor = 0.6f;

        public const float BayOpenTime = 3f;
        public const float BayOpenSignature = 0.6f; // stealth signature while the bays are open
        public const float MissileLaunchCooldown = 1f;
        public const float CountermeasureCooldown = 0.4f;
        public const float IrMaxSeekerRange = 6000f;
        public const float SeekerMemory = 0.75f;
        public const float AwacsMissileTrackFraction = 0.5f; // AWACS sees missiles within this fraction of its radar range
        public const float NavConstant = 4f;        // proportional navigation gain
    }
}
