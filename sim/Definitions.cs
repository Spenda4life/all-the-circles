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
        public float MinLaunchRange = 700f;
        public float BoostTime = 14f;
        public float BoostAccel = 150f;
        public float DragK = 0.8e-4f;         // speed loss = DragK * v²
        public float MaxG = 60f;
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
            Missiles = 4, Fuel = 660f, CruiseSpeed = 200f, CruiseBurn = 1.1f, BurnerSpeed = 650f, BurnerBurn = 6f,
            MaxTurnRate = 34f, CornerSpeed = 140f, CruiseThrust = 11f, BurnerThrust = 34f, TurnBleed = 17f, RollRate = 220f, StallSpeed = 70f, Countermeasures = 6,
        };

        public static readonly AircraftDef Fighter = new AircraftDef
        {
            Type = AircraftType.Fighter, Name = "Fighter", Lean = "TURN",
            Description = "Tightest turn. Breaks missiles and out-turns anything close in. Every turn costs speed, so don't get caught slow.",
            Missiles = 4, Fuel = 600f, CruiseSpeed = 180f, CruiseBurn = 1.0f, BurnerSpeed = 500f, BurnerBurn = 5f,
            MaxTurnRate = 38f, CornerSpeed = 125f, CruiseThrust = 9f, BurnerThrust = 24f, TurnBleed = 24f, RollRate = 300f, StallSpeed = 55f, Countermeasures = 5,
        };

        public static readonly AircraftDef Truck = new AircraftDef
        {
            Type = AircraftType.Truck, Name = "Truck", Lean = "MISSILE",
            Description = "Eight missiles. Punishes anyone on the burner and drains countermeasures. Slow, and clumsy up close.",
            Missiles = 8, Fuel = 630f, CruiseSpeed = 170f, CruiseBurn = 1.05f, BurnerSpeed = 440f, BurnerBurn = 5f,
            MaxTurnRate = 33f, CornerSpeed = 128f, CruiseThrust = 9.5f, BurnerThrust = 22f, TurnBleed = 19f, RollRate = 220f, StallSpeed = 60f, Countermeasures = 8,
        };

        public static readonly IReadOnlyList<AircraftDef> All = new[] { Interceptor, Fighter, Truck };

        public static AircraftDef Get(AircraftType type) => All[(int)type];
    }

    /// <summary>Global tuning that isn't tied to one aircraft. The static (not const) ones can be changed in the dev menu.</summary>
    public static class SimConfig
    {
        public const float TickRate = 60f;
        public const float Dt = 1f / TickRate;

        // Match
        public const float ArenaRadius = 35000f;
        public const float OutOfBoundsKillTime = 15f;
        public const float ServiceCeiling = 12000f;
        public const float TimeLimit = 720f;      // backstop: fuel normally ends a match first
        public static float SpawnDepth = 15000f;   // teams start twice this far apart
        public const float SpawnAltitude = 4000f;
        public static float MergeRange = 8000f;

        // Flight
        public static float BrakeDrag = 14f;       // m/s²
        public static float FastTurnLoss = 0.5f;  // turn rate above corner speed ∝ speed^-this (1 = a hard G limit, 0 = none)
        public static float CoastDrag = 0.35f;    // how fast speed above cruise fades (1 = as drag says; lower lasts longer)
        public const float BingoFraction = 0.25f;

        public static float LevelAngle = 0.15f; // rad: the wings bank 45° at this aim error, far less below it
        public static float MaxAimLead = 45f;   // degrees the player's aim may lead the nose

        // Sensors
        public static float VisualRange = 3000f;
        public static float RadarRange = 15000f;
        public static float RadarHalfAngle = 45f;  // degrees
        public static float SweepPeriod = 45f;      // ground radar refresh on the map
        public static float SweepFloor = 1000f;    // jets below this don't show up on it
        public static float SweepMemory = 60f;     // an old blip fades after this

        public static float BlindHalfAngle = 45f;  // degrees behind the tail where eyes see nothing...
        public static float BlindRange = 800f;     // ...beyond this
        public static float LowRadarRange = 5000f; // radar loses jets under SweepFloor beyond this
        public static float LateWarning = 2f;      // seconds of warning from a missile whose shooter your team can't see

        // Auto-lock
        public static float LockHalfAngle = 20f;   // degrees
        public static float LockTime = 2.5f;       // seconds at neutral heat, aspect and angle
        public static float LockDrainTime = 0.75f;
        public static float LockAfterShot = 0.5f;
        public static float LockHeatBurner = 2.5f;
        public static float LockHeatCold = 0.6f;   // braking or out of fuel
        public static float LockAspectFront = 0.7f;
        public static float LockAspectRear = 1.3f;
        public const float LockAngleEdge = 0.6f;
        public const float LockAngleCentre = 1.2f;
        public static float MissileLaunchCooldown = 1f;

        // Shot quality, 0..1, set by aspect and range at launch. A poor shot can be shaken by a hard turn alone.
        public static float ShotSolid = 0.6f;      // at or above this, only a countermeasure beats it
        public static float ShakeWindow = 4.5f;    // a turn counts in the missile's last seconds only
        public static float ShakeMin = 0.3f;       // seconds of hard turn that shake the worst shot...
        public static float ShakeMax = 3f;         // ...and one just short of solid
        public static float ShotFront = 0.15f;     // a cruising target, nose-on
        public static float ShotSide = 0.7f;
        public static float ShotHeight = 0.3f;     // added when ShotFullHeight above the target, taken away when below
        public static float ShotFullHeight = 2000f;
        public static float ShotLong = 0.4f;       // multiplier at ShotLongRange
        public static float ShotCloseRange = 2000f; // no range penalty inside this
        public static float ShotLongRange = 8000f;
        public static float ShotBurner = 0.9f;     // while the target burns, the missile gets at least this, whatever the shot

        // Countermeasures
        public static float CmWindow = 3f;       // works on missiles this many seconds from impact
        public static float CmTurnFraction = 0.6f; // of the turn rate available right now
        public const float CmCooldown = 0.75f;

        // Map altitude presets
        public const float AltLow = 800f, AltMid = 4000f, AltHigh = 9000f;
    }
}
