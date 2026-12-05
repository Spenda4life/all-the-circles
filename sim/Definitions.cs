using System.Collections.Generic;

namespace AllTheCircles.Sim
{
    /// <summary>Only one jet flies for now; the others come back with the "jets and balance" step.</summary>
    public enum AircraftType
    {
        Fighter = 0,
    }

    /// <summary>What the engine is doing, read back from the flight model. Nobody sets it.</summary>
    public enum EngineState
    {
        Cruise = 0,
        Burner = 1,
        Brake = 2,
    }

    /// <summary>
    /// What a jet carries. How it flies is physics: <see cref="Flight.Airframe"/> and <see cref="Flight.FlyByWire"/>.
    /// </summary>
    public sealed class AircraftDef
    {
        public AircraftType Type;
        public string Name;
        public string Description;

        public int Missiles = 4;
        public int Flares = 24;   // dropped in pairs
        /// <summary>kg on board at the start. The tank holds more (Airframe.MaxFuel); jets arrive on station part full, so fuel is the match clock.</summary>
        public float Fuel = 1500f;
        public float Health = 100f;
    }

    /// <summary>
    /// A heat-seeking missile, flown as a point mass: a motor that burns for a few seconds, drag that rises through the sound
    /// barrier, and fins whose turning force grows with dynamic pressure, so it is agile fast and low and sluggish slow and high.
    /// Range is whatever it has the energy for.
    /// </summary>
    public sealed class MissileDef
    {
        public string Name = "missile";
        public float LaunchMass = 86f;     // kg
        public float RailDrag = 0.0004f;   // drag coefficient each one adds to the jet while it hangs on its rail
        public float Propellant = 27f;     // kg, burnt evenly over BurnTime
        public float BurnTime = 5.5f;      // s
        public float Thrust = 9000f;       // N
        public float DragArea = 0.0127f;   // m², reference area for the drag coefficient
        public float LiftArea = 0.12f;     // m², fins and body: lateral force = q * this * pull (pull 0..1)
        public float InducedArea = 0.55f;  // m²: induced drag = lateral force² / (q * this)
        public float MaxG = 35f;           // structural limit
        public float NavConstant = 4f;     // proportional navigation gain
        public float MaxAge = 30f;         // s, self-destruct
        public float MinSpeed = 160f;      // m/s: slower than this after the motor is out, it falls away
        public float ArmTime = 0.6f;       // s before the fuse is live

        // Seeker
        public float GimbalHalfAngle = 40f;   // degrees the seeker head can look off the missile's nose
        public float TrackGate = 5f;          // degrees around the tracked source where a brighter one can steal the track
        public float RailHalfAngle = 25f;     // degrees off the jet's nose the seeker can lock before launch
        public float LockTime = 0.6f;         // s of steady tone before it will launch
        public float RangeAtUnitHeat = 7000f; // m: a full-dry-power jet seen from behind is detected this far out
        public float Memory = 0.4f;           // s it keeps flying on the last line of sight after losing everything
        public float FlareRejection = 4f;     // a flare must outshine the jet by 1 to 1 + this (each seeker differs) to decoy it

        // Warhead
        public float FuseRadius = 14f;      // m: bursts at closest approach inside this
        public float LethalRadius = 6f;     // m: full damage inside this
        public float BlastRadius = 22f;     // m: no damage beyond this
        public float Damage = 130f;
    }

    public sealed class GunDef
    {
        public float RoundsPerSecond = 30f;
        public float MuzzleSpeed = 1000f;
        public float Drag = 2e-4f;          // per metre at sea-level density: speed loss = Drag * density ratio * v²
        public float Lifetime = 2f;
        public float HitRadius = 6f;        // about the jet's size
        public float Damage = 12f;
        public float SpreadRadians = 0.003f;
        public float SecondsToOverheat = 4f;
        public float SecondsToCool = 4f;
        public float ResumeHeat = 0.3f;     // an overheated gun fires again below this
    }

    public sealed class FlareDef
    {
        public float Heat = 1.2f;     // a jet at full dry power seen from behind is 1, on full burner about 4
        public float BurnTime = 3f;   // s; heat falls to nothing over this
        public float Eject = 25f;     // m/s, down and out of the jet
        public float Drag = 0.02f;    // per metre: they slow quickly and fall behind
        public float Interval = 0.5f; // s between pairs
        public float Mass = 1f;       // kg each, in the dispenser

        /// <summary>
        /// Automatic dispenser: the missile warning sensor drops a pair every Interval while a seen missile is between
        /// AutoLast and AutoFirst seconds from impact. Flares only work late, so this is when a good pilot would press.
        /// Off: flares are a button (ControlInput.Flares), kept for the balance harness.
        /// </summary>
        public bool Auto = true;
        public float AutoFirst = 2.5f, AutoLast = 0.3f;
    }

    /// <summary>
    /// What a jet takes into the match, chosen before it starts. There is no budget: every kilo is carried by the same wing
    /// and engine, and missiles hang in the airflow, so a heavy jet turns wider, climbs slower and tops out lower.
    /// </summary>
    public sealed class Loadout
    {
        public string Name, Summary;
        public int Missiles, Flares;
        public float Fuel; // kg

        public override string ToString() => Name;
    }

    public static class Loadouts
    {
        // Each one changes one thing from Standard.
        public static readonly Loadout Standard = new Loadout { Name = "Standard", Summary = "4 missiles, 24 flares, 1,500 kg of fuel", Missiles = 4, Flares = 24, Fuel = 1500f };
        public static readonly Loadout Heavy = new Loadout { Name = "Heavy", Summary = "6 missiles: two more shots, more weight and drag", Missiles = 6, Flares = 24, Fuel = 1500f };
        public static readonly Loadout LongRange = new Loadout { Name = "Long range", Summary = "A full tank (2,400 kg): burner to spare, heavier", Missiles = 4, Flares = 24, Fuel = 2400f };
        public static readonly Loadout Light = new Loadout { Name = "Light", Summary = "1,000 kg of fuel: the best turner, short legs", Missiles = 4, Flares = 24, Fuel = 1000f };
        public static readonly Loadout Defensive = new Loadout { Name = "Defensive", Summary = "Flare pods on two rails: 48 flares, 2 missiles", Missiles = 2, Flares = 48, Fuel = 1500f };

        public static readonly IReadOnlyList<Loadout> All = new[] { Standard, Heavy, LongRange, Light, Defensive };
    }

    public static class WeaponDefs
    {
        public static readonly MissileDef Missile = new MissileDef();
        public static readonly GunDef Gun = new GunDef();
        public static readonly FlareDef Flare = new FlareDef();
    }

    public static class AircraftDefs
    {
        public static readonly AircraftDef Fighter = new AircraftDef
        {
            Type = AircraftType.Fighter, Name = "Fighter",
            Description = "A light fighter: four heat-seekers, a gun and flares.",
        };

        public static readonly IReadOnlyList<AircraftDef> All = new[] { Fighter };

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
        public const float TimeLimit = 480f;  // backstop; fuel should end most matches sooner
        public static float SpawnDepth = 15000f;   // teams start twice this far apart
        public const float SpawnAltitude = 4000f;
        public static float SpawnSpeed = 220f;
        public static float MergeRange = 8000f;
        public const float BingoFraction = 0.25f;
        public const float CrashClearance = 2f;     // m above the ground or sea

        // Autopilot
        public static float CruiseSpeed = 220f;     // m/s the map orders and bots travel at
        public const float MinClearance = 350f;     // m: the autopilot keeps this much ground under it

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

        // Missile warning: an ultraviolet sensor sees a burning motor, and anyone sees a missile close by.
        public static float WarnMotorRange = 10000f;
        public static float WarnVisualRange = 2500f;

        public static float MissileLaunchCooldown = 1f;

        // Map altitude presets
        public const float AltLow = 800f, AltMid = 4000f, AltHigh = 9000f;
    }
}
