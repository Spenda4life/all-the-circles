using System.Collections.Generic;

namespace AllTheCircles.Sim
{
    public enum AircraftType
    {
        Interceptor = 0,
        Fighter = 1,
        Truck = 2,
    }

    public enum EngineState
    {
        Cruise = 0,
        Burner = 1,
        Brake = 2,
    }

    /// <summary>
    /// Stat block for one aircraft. All balance numbers live in this file, so tuning never means
    /// touching behaviour code. Units: metres, seconds, m/s, m/s², degrees.
    /// </summary>
    public sealed class AircraftDef
    {
        public AircraftType Type;
        public string Name;
        public string Lean;
        public string Description;

        // --- The headline knobs ---
        public int Missiles;
        public float Fuel;          // units
        public float CruiseSpeed;   // level top speed without the burner
        public float CruiseBurn;    // fuel units per second
        public float BurnerSpeed;   // level top speed on the burner
        public float BurnerBurn;    // fuel units per second

        // --- Handling ---
        public float MaxTurnRate;   // deg/s at corner speed
        public float CornerSpeed;   // speed with the best turn rate
        public float CruiseThrust;  // m/s²; drag follows from thrust and top speed
        public float BurnerThrust;  // m/s²
        public float TurnBleed;     // m/s² lost at a full pull at corner speed
        public float RollRate;      // deg/s
        public float StallSpeed;    // below this the nose drops

        public int Countermeasures = 6;
        public float Health = 100f;

        /// <summary>Drag coefficient that makes level flight settle at the engine state's top speed.</summary>
        public float DragK(EngineState e) => e == EngineState.Burner
            ? BurnerThrust / (BurnerSpeed * BurnerSpeed)
            : CruiseThrust / (CruiseSpeed * CruiseSpeed);

        /// <summary>Tightest turn circle, flown at corner speed.</summary>
        public float TurnRadius => CornerSpeed / (MaxTurnRate * SimMath.Deg2Rad);
    }

    public sealed class MissileDef
    {
        public string Name = "missile";
        public float MaxLaunchRange = 6000f;
        public float MinLaunchRange = 1000f;
        public float BoostTime = 14f;
        public float BoostAccel = 150f;
        public float DragK = 2.1e-4f;         // speed loss = DragK * v²
        public float MaxG = 35f;
        public float TurnBleed = 30f;       // m/s² lost at a full pull
        public float MinSpeed = 220f;       // below this after boost, the missile is spent
        public float MaxAge = 18f;
        public float SeekerHalfAngle = 45f; // degrees
        public float SeekerMemory = 0.5f;   // seconds it coasts on a target outside the seeker
        public float FuseRadius = 15f;
        public float Damage = 100f;
        public float NavConstant = 4f;      // proportional navigation gain
    }

    public sealed class GunDef
    {
        public float RoundsPerSecond = 15f;
        public float MuzzleSpeed = 950f;
        public float Lifetime = 1.5f;
        public float HitRadius = 18f;
        public float Damage = 20f;
        public float HeadOnDamage = 0.25f;  // damage multiplier from dead ahead, 1 from the side or behind: guns want a tail
        public float SpreadRadians = 0.004f;
        public float SecondsToOverheat = 3f;
        public float SecondsToCool = 4f;
        public float ResumeHeat = 0.3f;     // an overheated gun fires again below this
    }

    public static class WeaponDefs
    {
        public static readonly MissileDef Missile = new MissileDef();
        public static readonly GunDef Gun = new GunDef();
    }

    public static class AircraftDefs
    {
        public static readonly AircraftDef Interceptor = new AircraftDef
        {
            Type = AircraftType.Interceptor, Name = "Interceptor", Lean = "BOOST",
            Description = "Fastest jet. Runs down anyone who has spent their speed and guns them. Its burner lights it up for missiles.",
            Missiles = 4, Fuel = 660f, CruiseSpeed = 250f, CruiseBurn = 1.1f, BurnerSpeed = 420f, BurnerBurn = 6f,
            MaxTurnRate = 15.5f, CornerSpeed = 205f, CruiseThrust = 15f, BurnerThrust = 50f, TurnBleed = 36f, RollRate = 180f, StallSpeed = 95f, Countermeasures = 6,
        };

        public static readonly AircraftDef Fighter = new AircraftDef
        {
            Type = AircraftType.Fighter, Name = "Fighter", Lean = "TURN",
            Description = "Tightest turn. Breaks missiles and out-turns anything close in. Every turn costs speed, so don't get caught slow.",
            Missiles = 4, Fuel = 600f, CruiseSpeed = 230f, CruiseBurn = 1.0f, BurnerSpeed = 340f, BurnerBurn = 5f,
            MaxTurnRate = 21f, CornerSpeed = 160f, CruiseThrust = 15f, BurnerThrust = 28f, TurnBleed = 50f, RollRate = 240f, StallSpeed = 75f, Countermeasures = 5,
        };

        public static readonly AircraftDef Truck = new AircraftDef
        {
            Type = AircraftType.Truck, Name = "Truck", Lean = "MISSILE",
            Description = "Eight missiles. Punishes anyone on the burner and drains countermeasures. Slow, and clumsy up close.",
            Missiles = 8, Fuel = 630f, CruiseSpeed = 220f, CruiseBurn = 1.05f, BurnerSpeed = 310f, BurnerBurn = 5f,
            MaxTurnRate = 15f, CornerSpeed = 190f, CruiseThrust = 14f, BurnerThrust = 35f, TurnBleed = 46f, RollRate = 180f, StallSpeed = 85f, Countermeasures = 8,
        };

        public static readonly IReadOnlyList<AircraftDef> All = new[] { Interceptor, Fighter, Truck };

        public static AircraftDef Get(AircraftType type) => All[(int)type];
    }

    /// <summary>Global tuning that isn't tied to one aircraft.</summary>
    public static class SimConfig
    {
        public const float TickRate = 60f;
        public const float Dt = 1f / TickRate;

        // Match
        public const float ArenaRadius = 35000f;
        public const float OutOfBoundsKillTime = 15f;
        public const float ServiceCeiling = 12000f;
        public const float TimeLimit = 720f;      // backstop: fuel normally ends a match first
        public const float SpawnDepth = 15000f;   // teams start twice this far apart
        public const float SpawnAltitude = 4000f;
        public const float MergeRange = 8000f;

        // Flight
        public const float BrakeDrag = 14f;       // m/s²
        public const float BingoFraction = 0.25f;

        // Sensors
        public const float VisualRange = 4000f;
        public const float RadarRange = 15000f;
        public const float RadarHalfAngle = 60f;  // degrees
        public const float SweepPeriod = 6f;      // ground radar refresh on the map
        public const float SweepFloor = 1000f;    // jets below this don't show up on it
        public const float SweepMemory = 18f;     // an old blip fades after this

        // Auto-lock
        public const float LockHalfAngle = 20f;   // degrees
        public const float LockTime = 2.5f;       // seconds at neutral heat, aspect and angle
        public const float LockDrainTime = 0.75f;
        public const float LockAfterShot = 0.5f;
        public const float LockHeatBurner = 2.5f;
        public const float LockHeatCold = 0.6f;   // braking or out of fuel
        public const float LockAspectFront = 0.7f;
        public const float LockAspectRear = 1.3f;
        public const float LockAngleEdge = 0.6f;
        public const float LockAngleCentre = 1.2f;
        public const float MissileLaunchCooldown = 1f;

        // Countermeasures
        public const float CmWindow = 3f;       // works on missiles this many seconds from impact
        public const float CmTurnFraction = 0.6f; // of the turn rate available right now
        public const float CmCooldown = 0.75f;

        // Map altitude presets
        public const float AltLow = 800f, AltMid = 4000f, AltHigh = 9000f;
    }
}
