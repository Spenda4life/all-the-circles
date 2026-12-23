using System;
using System.Collections.Generic;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The two jets: the rate jet turns faster on a bigger circle, the radius jet tighter and slower (docs/sims). Each is the
    /// shared default airframe (<see cref="Flight.FlightDefaults"/>) with the numbers of the standard sim spec
    /// (tools/BalanceHarness/sims/rate-radius-circles.json) applied, so the game flies what the sim measured.
    /// </summary>
    public enum AircraftType
    {
        RateJet = 0,
        RadiusJet = 1,
        /// <summary>
        /// Not flown in the game: the shared default airframe itself, both jets' starting point. The harness's general modes
        /// and the tests fly it, so their numbers stay comparable with everything measured before the two jets.
        /// </summary>
        Base = 2,
    }

    /// <summary>How a jet is drawn: only the picture, never how it flies (that is the airframe). The rate jet is drawn as
    /// an F-16 and the radius jet as a Super Hornet, each from a model file (Michael's, 2026-12-23). The looks built in
    /// code are kept until he has flown the new ones: to go back, change <c>Look</c> in <see cref="AircraftDefs"/>.</summary>
    public enum JetLook
    {
        F16 = 0,
        SuperHornet = 1,
        Mirage2000 = 2,
        /// <summary>game/models/f16.jet: the rate jet.</summary>
        F16Model = 3,
        /// <summary>game/models/f18f.jet: the radius jet.</summary>
        SuperHornetModel = 4,
    }

    /// <summary>What the engine is doing, read back from the flight model. Nobody sets it.</summary>
    public enum EngineState
    {
        Cruise = 0,
        Burner = 1,
    }

    /// <summary>
    /// What a jet carries. How it flies is physics: <see cref="Flight.Airframe"/> and <see cref="Flight.FlyByWire"/>.
    /// </summary>
    public sealed class AircraftDef
    {
        public AircraftType Type;
        public string Name;
        public string Description;
        public JetLook Look = JetLook.F16;

        // How it differs from the shared default airframe, as the sim spec writes it (tools/BalanceHarness/SimRun.cs JetSpec).
        public float WingScale = 1f, ThrustScale = 1f, InducedDragScale = 1f;
        public float ExtraMass = 0f;   // kg on the empty jet
        /// <summary>Burner boost on top of the shared <see cref="Flight.Airframe.BurnerBoost"/>, so the dev menu's slider still moves both jets.</summary>
        public float ExtraBoost = 0f;
        /// <summary>g on top of the shared flight computer's limit (9 g by default), so the dev menu's Max g still moves both jets.</summary>
        public float ExtraG = 0f;

        /// <summary>
        /// How it flies: a fresh copy of the shared airframe with this jet's changes. Built each time it is asked for, so dev-menu
        /// and host tuning of the shared airframe reaches both jets (the EM diagram follows from it).
        /// </summary>
        public Flight.Airframe Frame
        {
            get
            {
                var f = Flight.FlightDefaults.Frame.Clone();
                f.WingArea *= WingScale; f.InducedDrag *= InducedDragScale; f.EmptyMass += ExtraMass;
                f.DryThrust *= ThrustScale; f.BurnerThrust *= ThrustScale; f.BurnerBoost += ExtraBoost;
                return f;
            }
        }

        /// <summary>The flight computer: the shared one, or a copy with this jet's g limit.</summary>
        public Flight.FlyByWire Fbw
        {
            get
            {
                if (ExtraG == 0f) return Flight.FlightDefaults.Fbw;
                var c = Flight.FlightDefaults.Fbw.Clone();
                c.MaxG += ExtraG;
                return c;
            }
        }

        public int Flares = 60;   // in the fuselage, dropped in pairs (a held button empties it in 3 s); countermeasure pods add more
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
        public float RailHalfAngle = 25f;     // degrees off the jet's nose the seeker can lock before launch
        public float RangeAtUnitHeat = 7000f; // m: a full-dry-power jet seen from behind is detected this far out
        // Rear-aspect seeker: it sees the hot tailpipe, barely the nose or the warm skin, so a missile shot has to be
        // earned behind the target and the head-on pass is a gun pass, not a lock (was 0.1 and 0.04: front locks to ~2 km).
        public float NoseHeat = 0.005f;       // heat seen from dead ahead, as a share of the tail's
        public float SkinHeat = 0.01f;        // skin heat at Mach 1 (grows with Mach squared)
        public float Memory = 0.4f;           // s it keeps flying on the last line of sight after losing everything

        /// <summary>
        /// A missile a flare has beaten turns for that flare this many times harder than its fins allow, and only once it is
        /// <see cref="FlareSnap"/> s short of it, so the save shows (owner's ask, 2026-12-23): steering all the way, it
        /// bends too gently to see.
        /// </summary>
        public float FlareWhip = 8f;
        public float FlareSnap = 0.35f;

        // Warhead
        public float FuseRadius = 14f;      // m: bursts at closest approach inside this
        public float LethalRadius = 6f;     // m: full damage inside this
        public float BlastRadius = 22f;     // m: no damage beyond this
        public float Damage = 130f;

        /// <summary>A separate copy to change (the harness's jet variants); the shared missile stays as it is.</summary>
        public MissileDef Clone() => (MissileDef)MemberwiseClone();
    }

    public sealed class GunDef
    {
        public float RoundsPerSecond = 30f;
        public float MuzzleSpeed = 1000f;
        public float Drag = 2e-4f;          // per metre at sea-level density: speed loss = Drag * density ratio * v²
        public float Lifetime = 2f;
        /// <summary>
        /// Rounds hit the jet's shape: an ellipsoid of the airframe's length, span and height (<see cref="Flight.Airframe"/>),
        /// times this. A jet seen from above or the side is a big target, nose-on or from dead astern a small one.
        /// </summary>
        public float HitScale = 1f;
        public float Damage = 4f;           // 25 hits kill (owner's ask, 2026-12-23; four, eight, then sixteen before)
        public float SpreadRadians = 0.0039f; // each round is off by up to this, right or left and up or down (owner's ask, 2026-12-23: 30% more than 0.003)
        public float SecondsToOverheat = 2f; // 60 rounds: heat, not a drum, is what rations the gun (owner's ask, 2026-12-23)
        public float SecondsToCool = 4f;
        public float ResumeHeat = 0.3f;     // an overheated gun fires again below this
        /// <summary>Rounds in the drum in a match: when they are gone the gun is gone. 0 is unlimited (owner's ask, 2026-12-23; 300 before).</summary>
        public int Rounds = 0;
    }

    public sealed class FlareDef
    {
        public float Heat = 1.2f;     // a jet at full dry power seen from behind is 1, on full burner about 4
        public float BurnTime = 3f;   // s; heat falls to nothing over this
        public float Eject = 30f;     // m/s, out of the jet in a fan (World.DropFlares)
        public float Drag = 0.02f;    // per metre: they slow quickly and fall behind
        public float Interval = 0.1f; // s between pairs while the button is held: a rapid stream, 20 flares a second
        public float Mass = 0.5f;     // kg each, in the dispenser (60 weigh about what the old 24 did)

        /// <summary>
        /// Flares are a held button (ControlInput.Flares): every Interval a pair goes out. On: the automatic dispenser drops a
        /// pair every Interval while a seen missile is between AutoLast and AutoFirst seconds from impact (dev menu only).
        /// The same window is when bots hold the button: flares only work late, so that's when a good pilot presses.
        /// </summary>
        public bool Auto = false;
        public float AutoFirst = 1.5f, AutoLast = 0.3f;
    }

    /// <summary>
    /// The missile game as one number, threat (owner, 2026-12-16; docs/decisions.md). A jet builds threat on one enemy by
    /// holding it in a cone off the nose from behind its beam; the enemy's own afterburner adds a base threat everyone sees.
    /// A shot carries its threat, and the defender must take it to zero by turning hard, bleeding energy and flaring, or be hit.
    /// </summary>
    public sealed class ThreatDef
    {
        public float Cone = 12f;           // deg off the shooter's nose where threat builds
        public float Range = 10000f;       // m: farther than this, nothing builds (a burner seen from behind is in reach to ~14 km)
        public float BuildAstern = 30f;    // per s from dead astern, right behind
        public float BuildNose = 0.05f;    // share of it from head-on; the target's burner counts by the same share
        public float BuildCurve = 3f;      // how the share rises from head-on to dead astern: 1 is a straight line, 3 keeps most of it for the rear (17% on the beam, 45% at 45° off the tail)
        public float BuildFar = 0.35f;     // share of it at Range, in a straight line with distance between: 21 a second at 2.5 NM
        public float Drain = 15f;          // per s once the target is out of the cone
        public float MaxBuilt = 100f;
        // Base threat: the afterburner's, the same for every enemy. It builds for as long as the burner is held (owner, 2026-12-22):
        // a burst is cheap, a long burn hands any jet behind a shot that can't be shaken.
        public float MaxBase = 150f;       // as much as a missile can carry, so there is no early limit
        public float BurnerBuild = 5f;     // per s on the burner: the good-shot line after 7 s, all of it after 30
        public float BurnerCool = 5f;      // per s off it
        public float ShotLine = 35f;       // the growl turns to the lock tone here; bots fire from here
        public float MaxMissile = 150f;    // a shot's or missile's threat never passes this: the full length of the HUD's threat bars

        // In flight
        public float BurnerFeed = 30f;     // per s added to each missile on you at full base threat, less in proportion below it
        public float TurnDrain = 0.4f;     // per s for each degree a second of turn
        public float EnergyDrain = 0.35f;  // per s for each m/s a second of energy bled (speed lost, climbs counted as speed)
        public float FlareChunk = 1f;      // a flare pair's chunk before distance and stacking
        public float FlareNear = 1f, FlareFar = 6f; // s to impact: full closeness (x FlareClose) inside Near, x1 past Far
        public float FlareClose = 3f;
        public float FlareStack = 1.3f;    // each of your flare pairs still burning in the last StackWindow multiplies a new one's chunk by this
        public float StackWindow = 1f;     // s
        public float StackCap = 4f;
    }

    /// <summary>What a pair of pylons (one under each wing, always the same) can carry.</summary>
    public enum Store { Missiles, Countermeasures, Jammer, Empty }

    /// <summary>
    /// Pods: their weight and drag, and what electronic warfare does. Missiles are in <see cref="MissileDef"/>.
    /// Every effect is per pair of jammer pods, multiplied: two pairs is the effect squared.
    /// </summary>
    public sealed class PodDef
    {
        public int FlaresPerPod = 30;          // a countermeasure pod: a pair adds 60
        public float CountermeasureMass = 40f; // kg each, empty
        public float CountermeasureDrag = 0.0003f;
        public float JammerMass = 110f;        // kg each
        public float JammerDrag = 0.0005f;
        /// <summary>Own radar reach, per pair: a stronger, smarter radar.</summary>
        public float JammerRadarBoost = 1.3f;
        /// <summary>How far enemy radar can pick this jet up, per pair: it jams them.</summary>
        public float JammerRadarHide = 0.75f;
        /// <summary>How much of this jet's heat a seeker sees, per pair: an infrared jammer. Harder to lock, and flares outshine it sooner.</summary>
        public float JammerHeatMask = 0.7f;
    }

    /// <summary>
    /// What a jet takes into the match: four pylons, filled in mirrored pairs. Everything has weight, and what hangs under the
    /// wings has drag, so a jet with more on it turns wider and climbs slower. The gun and 24 flares in the fuselage are always there.
    /// </summary>
    public sealed class Loadout
    {
        public Store Outer, Inner;

        public int Count(Store s) => (Outer == s ? 1 : 0) + (Inner == s ? 1 : 0); // pairs of this store
        public int Missiles => 2 * Count(Store.Missiles);
        public int ExtraFlares => 2 * Count(Store.Countermeasures) * WeaponDefs.Pods.FlaresPerPod;
        public int JammerPairs => Count(Store.Jammer);

        public string Name => Outer == Inner ? $"{Short(Outer)} x2" : $"{Short(Outer)} + {Short(Inner)}";
        public string Summary => $"{Missiles} missiles · {AircraftDefs.RateJet.Flares + ExtraFlares} flares" + (JammerPairs > 0 ? $" · {JammerPairs} jammer pair{(JammerPairs > 1 ? "s" : "")}" : "");
        public static string Short(Store s) => s == Store.Missiles ? "Missiles" : s == Store.Countermeasures ? "Flares" : s == Store.Jammer ? "Jammers" : "Empty";
        public override string ToString() => Name;
    }

    public static class Loadouts
    {
        public static Loadout Of(Store a, Store b)
        {
            foreach (var l in All) if ((l.Outer == a && l.Inner == b) || (l.Outer == b && l.Inner == a)) return l;
            if ((Game.Outer == a && Game.Inner == b) || (Game.Outer == b && Game.Inner == a)) return Game;
            return null;
        }

        /// <summary>Every combination: which pair is outer doesn't matter.</summary>
        public static readonly IReadOnlyList<Loadout> All = new[]
        {
            new Loadout { Outer = Store.Missiles, Inner = Store.Missiles },
            new Loadout { Outer = Store.Missiles, Inner = Store.Countermeasures },
            new Loadout { Outer = Store.Missiles, Inner = Store.Jammer },
            new Loadout { Outer = Store.Countermeasures, Inner = Store.Countermeasures },
            new Loadout { Outer = Store.Countermeasures, Inner = Store.Jammer },
            new Loadout { Outer = Store.Jammer, Inner = Store.Jammer },
        };

        public static Loadout Standard => All[0];

        /// <summary>
        /// What every jet carries in a match while the jet is the only pre-match choice: one pair of missiles, the other
        /// pylons empty (no weight, no drag). The harness's loadout modes keep <see cref="All"/>, which leaves it out.
        /// </summary>
        public static readonly Loadout Game = new Loadout { Outer = Store.Missiles, Inner = Store.Empty };
    }

    public static class WeaponDefs
    {
        public static readonly PodDef Pods = new PodDef();
        public static readonly MissileDef Missile = new MissileDef();
        public static readonly GunDef Gun = new GunDef();
        public static readonly FlareDef Flare = new FlareDef();
        public static readonly ThreatDef Threat = new ThreatDef();
    }

    public static class AircraftDefs
    {
        // The standard sim spec's two jets (campaign iteration 13): change them there and here together.
        public static readonly AircraftDef RateJet = new AircraftDef
        {
            Type = AircraftType.RateJet, Name = "Rate jet", Look = JetLook.F16Model,
            Description = "Small wing, big engine, 10.5 g: sweeps the nose round fastest on a wide circle. Wins two-circle fights.",
            WingScale = 0.85f, ThrustScale = 1.4f, ExtraG = 1.5f,
        };

        public static readonly AircraftDef RadiusJet = new AircraftDef
        {
            Type = AircraftType.RadiusJet, Name = "Radius jet", Look = JetLook.SuperHornetModel,
            Description = "Big wing, smaller engine, 6.5 g: turns on the tightest circle, slower. Wins one-circle fights.",
            WingScale = 1.3f, ThrustScale = 0.8f, InducedDragScale = 1.3f, ExtraMass = 300f, ExtraG = -2.5f, ExtraBoost = 1f,
        };

        public static readonly AircraftDef Base = new AircraftDef
        {
            Type = AircraftType.Base, Name = "Base jet", Look = JetLook.F16,
            Description = "The default airframe both jets are built from (harness and tests only).",
        };

        /// <summary>The jets a player can pick.</summary>
        public static readonly IReadOnlyList<AircraftDef> All = new[] { RateJet, RadiusJet };

        /// <summary>A jet type read from the network or a file: anything that isn't a playable jet is the rate jet.</summary>
        public static AircraftType TypeOf(int v) => v >= 0 && v < All.Count ? (AircraftType)v : AircraftType.RateJet;

        public static AircraftDef Get(AircraftType type) => type == AircraftType.Base ? Base : All[(int)type];
    }

    /// <summary>
    /// How good a pilot a bot is: the match's bot setting (Easy, Medium, Hard). Only flying and shooting differ; the jets,
    /// weapons, damage and rules are the same at every level. The defaults are Medium, the bots every balance number is
    /// measured with. What each value is worth in bot matches is in docs/decisions.md (2026-12-22, bot difficulty).
    /// </summary>
    public sealed class BotLevel
    {
        public string Name;
        public float? Skill;            // 0 to 1: aim, steadiness and watchfulness; null: each bot draws its own
        public float GunCone = 1f;      // x how far off the lead it opens fire
        public float GunDelay = 0f;     // s its gun must bear before it fires
        public float AimAhead = 1f;     // x SimConfig.BotAimAhead
        public float PressOn = 0f;      // deg: head-on with its own lead this close to the nose it shoots it out rather than jinks
        public float Wobble = 1f;       // x the wander of its aim
        public float MaxG = float.MaxValue; // g it pulls at most, except to miss the ground or another jet
        public bool LimiterOff = true;  // may switch the g limiter off in a radius jet's first turn
        public float MissileThink = 1f; // x the wait between a good tone and the shot
        public float LooksAway = 1f;    // x the chance it notices a missile late
        public float FlareChance = 1f;  // chance it answers a missile with flares at all
    }

    public static class BotLevels
    {
        public static readonly BotLevel Easy = new BotLevel
        {
            Name = "Easy", GunCone = 2f, GunDelay = 0.3f, Wobble = 3f, MaxG = 4.5f, LimiterOff = false, MissileThink = 4f, LooksAway = 2f, FlareChance = 0.6f,
        };
        public static readonly BotLevel Medium = new BotLevel { Name = "Medium" };
        public static readonly BotLevel Hard = new BotLevel { Name = "Hard", Skill = 1f, GunCone = 3f, AimAhead = 0.6f, PressOn = 15f };

        /// <summary>In the order the menu shows them; the match start sends the index.</summary>
        public static readonly System.Collections.Generic.IReadOnlyList<BotLevel> All = new[] { Easy, Medium, Hard };
        public const int Default = 1;
        /// <summary>Whether a level read from the network or a file is one.</summary>
        public static bool Ok(int level) => level >= 0 && level < All.Count;
    }

    /// <summary>Global tuning that isn't tied to one aircraft. The static (not const) ones can be changed in the dev menu.</summary>
    public static class SimConfig
    {
        public const float TickRate = 60f;
        public const float Dt = 1f / TickRate;

        // Match
        public const float ArenaRadius = 35000f;     // m: the ring's radius until RingStart
        public const float OutOfBoundsKillTime = 15f; // s outside the ring before the SAMs get you
        // SAM ring (#113): the arena edge closes in a straight line from ArenaRadius at RingStart to RingEndRadius at RingEnd,
        // so two teams that both wait at home are pushed into each other's commit range with time left to fight. Outside it
        // is SAM cover: no missile is flown, nothing beats it (docs/decisions.md 2026-12-12). RingStart at or past TimeLimit
        // means no ring. Bounds pinned by RingTests: closing at most 0.75 of CruiseSpeed, RingEndRadius at least half of
        // MergeRange, RingEnd at least 60 s before TimeLimit, and the ring inside 7.5 km (half of Cap's commit range) by
        // TimeLimit - 180.
        public static float RingStart = 60f;
        public static float RingEnd = 330f;
        public static float RingEndRadius = 4000f;

        /// <summary>The arena's radius (m) at match time <paramref name="time"/>: outside it the SAMs kill in OutOfBoundsKillTime.</summary>
        public static float ArenaRadiusAt(float time)
        {
            if (RingStart >= TimeLimit || time <= RingStart) return ArenaRadius;
            if (time >= RingEnd || RingEnd <= RingStart) return Math.Min(ArenaRadius, RingEndRadius);
            return ArenaRadius + (Math.Min(ArenaRadius, RingEndRadius) - ArenaRadius) * (time - RingStart) / (RingEnd - RingStart);
        }

        /// <summary>The match time the ring reaches <paramref name="radius"/>, or infinity if it never does.</summary>
        public static float RingTimeAt(float radius)
        {
            if (radius >= ArenaRadius) return 0f;
            if (RingStart >= TimeLimit || radius < Math.Min(ArenaRadius, RingEndRadius)) return float.PositiveInfinity;
            if (RingEnd <= RingStart) return RingStart;
            return RingStart + (ArenaRadius - radius) / (ArenaRadius - RingEndRadius) * (RingEnd - RingStart);
        }
        public const float ServiceCeiling = 12000f;
        public const float TimeLimit = 480f;  // backstop; the SAM ring should end matches sooner
        public static float SpawnDepth = 15000f;   // teams start twice this far apart
        public const float SpawnAltitude = 2438f;  // 8,000 ft: a dive from here gets under SweepFloor before the first ground sweep
        public static float SpawnSpeed = 220f;
        public const float SpawnSpacing = 300f;    // m between teammates abreast: close enough to slide into a tight formation before the first sweep
        public const float SpawnClearRun = 4000f;  // m ahead of a jet's start...
        public const float SpawnClearance = 900f;  // ...with at least this much height over the ground
        public static float MergeRange = 8000f;
        public const float CrashClearance = 2f;     // m above the ground or sea
        // Mid-air: two jets collide when their hulls touch (Flight.JetHull: the drawn jet, wings, fin and all), each scaled
        // by this. 1 is the jet as drawn; 0 turns mid-airs off.
        public static float CollisionScale = 1f;
        public static float BotAvoidTime = 1.5f;    // s: bots look this far ahead for a collision course...
        public static float BotAvoidMiss = 40f;     // m: ...passing closer than this, and pull to miss

        // Autopilot
        public static float CruiseSpeed = 220f;     // m/s the autopilot and bots travel at
        public const float MinClearance = 350f;     // m: the autopilot keeps this much ground under it
        public const float HoldCourseFloor = 800f; // m: the lowest height it holds for a player who isn't at the stick
        public static float SlowUnloadShare = 0.6f;   // x best turn speed: slower than this and low, the autopilot unloads to get speed back (#60)...
        public static float SlowUnloadHeight = 1500f; // ...under this height over the ground...
        public static float SlowUnloadAlpha = 0.5f;   // ...pulling no more than the lift of the alpha limit, down to this share of it at 3/4 of that speed
        public static float SlowEscapeShare = 0.6f;   // x best turn speed: slower than this, rising ground it can't zoom over is turned away from, not climbed (#71)...
        public const float SlowEscapeSpeed = 90f;    // m/s: ...or slower than this, where a zoom gains under 400 m whatever the jet...
        public static float SlowEscapeRange = 1000f;  // ...looking this far along each heading for the lowest ground: about a slow jet's turning circle, so a mountain further off doesn't pull it out of its fight
        public const float RoomTime = 6f;           // s of flight ahead whose ground counts when a bot asks how high it is
        public const float SlowClimbShare = 0.4f;   // x best turn speed: slower than this with the ground near, the climb is held to what the speed can pay for...
        public const float SlowClimb = 0.6f;        // ...this steep (sine of the angle) at that speed...
        public const float SlowSink = 0.25f;        // ...down to a descent this steep at half of it, to get the speed back
        public const float SlowPowerHeight = 500f;  // m over the ground: slow and under this, the burner

        // Bots
        public static float BotPatience = 25f;      // s of turning fight without a shot before a bot extends (each bot ±30%)
        public static float BotDefendTime = 1.5f;   // s to impact when a bot breaks across a missile; before that it keeps fighting (the flare button goes down at FlareDef.AutoFirst)
        public static float ExtendRange = 4000f;    // m: an extending bot turns back in at this range
        public static float ExtendTime = 30f;       // s: or after this long
        // Turning-fight tactics (BotStyle.Tactics)
        public static float BotLagRange = 1500f;    // m: inside this, behind the target, a bot may fly lag pursuit
        public static float BotLagClosure = 40f;    // m/s of closure above which it does, rather than chase the lead into an overshoot
        public static float BotLagTime = 0.8f;      // s: the lag point is where the target was this long ago
        public static float BotLagTurnG = 3f;       // g: only a target turning at least this hard is lagged; one running away is chased
        public static float BotExtendAngle = 150f;  // deg: a tactics bot leaves a stalemate only with the enemy's nose at least this far off it...
        public static float BotExtendWait = 1.5f;   // ...or once the stalemate has lasted this many times its patience
        // How a stalemate run out goes (#155; the slash run has its own, below). The defaults are the run as it always was.
        public static float BotExtendRunAngle = 180f; // deg off its nose it keeps the enemy as it runs: 180 straight away, 120 the slash run's geometry, 90 across the circle
        public static float BotExtendPitch = 0f;    // vertical share of the run's heading: up is a zoom, down an unloaded dive; 0 the level run (as always)
        public static float BotExtendDryRange = 0f; // m: the run stays on dry power (no plume for a seeker) until this far from the enemy, then the burner
        public static float BotExtendG = 4f;        // g: the most the run pulls
        public static float BotExtendRunRange = 4000f; // m: the run turns back in at this range (or after ExtendTime)
        public static float BotSlowShare = 0.85f;   // x best turn speed: slower than this, with no shot near, the nose goes low
        public static float BotPullDepth = 0f;      // a managed turn pulls this share of the way from the buffet onset to the alpha limit (PullRule.Manage, #125)
        /// <summary>Bots take their plan role's pylons (jammers, flare pods). Off: everyone flies the standard four missiles, while the jet is the only pre-match choice.</summary>
        public static bool RoleLoadouts = false;
        public static bool BotMatchupRate = true; // read the turn edge from the best rate (Matchup.BestRate), not 1 / corner speed
        public static float BotRateFloor = 0.85f, BotRateResume = 1.05f; // harness probe: x corner speed where a rate fighter unloads, and where it fights again
        public static float SlowAlphaQ0 = 2000f, SlowAlphaQ1 = 0f, SlowAlphaShare = 0.5f; // harness probe: slow-flight alpha limit (Q1 0: off)
        public static float DepartSpeed = 0f, DepartTime = 2.5f; // harness probe: x 1 g stall speed below which a hard pull departs (0: off)
        public static float BotPunishSlow = 0.6f, BotPunishCone = 30f, BotPunishClimb = 0.3f; // harness probe: PunishSlow
        public static float BotNoHeadOn = 0f; // harness probe: no gun shot while the target's nose is within this of us (deg; 0: off)
        public static float BotCircleRelease = 90f; // harness probe: CircleOnce lets go once the nose is this close to the other jet
        public static float BotCircleRange = 3000f, BotCircleOff = 60f; // harness probe: where a bot picks its circle (BotStyle.Circle)
        public static float BotManageSpeed = 1.07f; // x best turn speed: a managed turn holds this (about the best sustained speed, #116); faster, the pull is free
        public static float BotSellOutTime = 4f;    // s: a situational bot sells out when its nose (or theirs) can reach the lead this soon at the limit
        public static float BotSellOutRange = 2500f; // m: and only this close
        public static float BotNoseLow = 0.25f;     // how far a slow bot drops the nose to get speed back (vertical share of the aim)
        public static float BotVerticalFloor = 1500f; // m over the ground a bot wants before dropping the nose for speed
        public static float BotShotCone = 30f;      // deg: with the lead this close to the nose (inside 1,600 m), a bot pulls for the shot whatever its speed
        public static float BotAimAhead = 0.9f;     // s: the nose goes where the aim point is moving to this far ahead; pointed at it, the steering lags behind the lead
        public static float BotJinkRange = 1800f;   // m: inside this, head-on with their lead on us, a tactics bot jinks out of the line of fire (before their gun reaches, at 1,100)
        public static float BotJinkHold = 0.5f;     // s a jink goes on after their gun is off us
        public static float BotJinkCone = 3f;       // deg: their lead this close to their nose counts as their gun on us (bots fire inside 0.9 to 1.6; a little more sees it coming)
        public static float BotNearShot = 10f;      // deg: either jet's lead this close to its nose inside 1,100 m means the fight is still going somewhere, not a stalemate
        public static float BotRemergeAngle = 90f;  // deg: in a fight, the other jet's nose this close to us (inside BotRemergeRange) is a fresh merge: a tactics bot points at it
        public static float BotRemergeRange = 3000f; // m
        // Flying to the jet's strength (sim/Matchup.cs): read from both airframes, so two jets of one type fight as above
        public static float BotEdge = 0.02f;        // share: a jet must turn worse, or be faster, by more than this to change how it fights
        public static float BotSlashPass = 1000f;   // m: a slashing bot has made its pass once inside this...
        public static float BotSlashAngle = 90f;    // deg: ...and runs as the range opens, with the enemy's nose at least this far off it
        public static float BotSlashRunAngle = 120f; // deg off its nose it keeps the enemy while it runs (the blind cone behind is 45 deg)
        public static float BotSlashTally = 8f;     // s a slashing bot keeps fighting a jet it has lost sight of (running, it may sit in the blind cone)
        public static float BotSlashRunMin = 2f;    // s: after this, a slashing run that no longer opens the range turns back in
        public static float BotSlashSpeed = 2f;     // x best turn speed a slashing bot keeps up in the fight, on the burner below it
        public static float BotSlashClimb = 0.6f;   // how steeply a slashing bot climbs as it runs (vertical share of its heading): a zoom
        // Two jets that differ this way (Matchup.Rate, Matchup.Tight) each fly their own circle (owner, 2026-12-22)
        public static float BotCircleSettle = 1.5f;     // s after the first pass, at most, before a bot has read which way the other jet turns and answers with its own circle
        public static float BotCircleHold = 45f;        // deg: with the other jet further off the nose than this, it keeps turning the way it is going round
        public static float BotCircleSense = 2f;        // s: how quickly it notices the two jets now turn the same way round, or opposite ways...
        public static float BotCircleSure = 0.3f;       // ...and how sure it must be (0 to 1) before it flies its jet's plan for that circle
        public static float BotLeadTurnOff = 45f;       // deg: with their nose at least this far off it, it starts round before the next pass...
        public static float BotRateLeadTurn = 1.5f;     // ...a rate fighter this many s before it
        public static float BotTightLeadTurn = 3f;      // ...and a radius fighter this many
        public static float BotRateArrive = 1.3f;       // x best turn speed a rate fighter brings to the first pass: about the speed of its quickest level 180
        public static float BotTightArrive = 1.8f;      // x best turn speed a radius fighter brings to it: its quickest 180 with the limiter off
        public static float BotRateHold = 1.6f;         // x best turn speed a rate fighter wants going round two circles
        public static float BotRateEase = 1.1f;         // x best turn speed below which it eases the pull to the buffet onset, to keep its speed
        public static float BotRateZoom = 0.6f;         // how far it tilts the turn upward with speed to spare (vertical share of the aim)
        public static float BotTrapRange = 600f;        // m: slow, inside this, with their nose coming round behind it, a rate fighter is trapped in the radius fighter's turn...
        public static float BotTrapTime = 0.5f;         // s: ...and after this long leaves it...
        public static float BotTrapRun = 4f;            // s: ...on the burner for this long...
        public static float BotTrapClimb = 0.8f;        // ...climbing this steeply (vertical share of its heading)
        public static float BotBurnerOff = 20f;        // deg: an enemy with a missile behind us and its nose this close to us gets no burner to lock on to
        public const float BotBurnerOffRange = 9000f;  // m: ...from this near
        public static float BotLimiterOff = 8f;         // s after the first pass a radius fighter may switch its limiter off while the fight is one-circle (0: never)
        public static float BotLimiterFloor = 1.02f;    // x best turn speed: slower than this the limiter goes back on, short of the stall

        // Sensors
        public static float VisualRange = 3000f;
        public static float RadarRange = 15000f;
        public static float RadarHalfAngle = 45f;  // degrees
        public static float SweepFirst = 10f;       // s into the match of the first ground sweep: time to form up, or to go high or low
        public static float SweepPeriod = 45f;      // ground radar refresh on the TSD after that
        public static float SweepFloor = 1524f;    // jets below this (5,000 ft) don't show up on it
        public static float SweepMemory = 60f;     // an old blip fades after this

        public static float BlindHalfAngle = 45f;  // degrees behind the tail where eyes see nothing...
        public static float BlindRange = 800f;     // ...beyond this
        public static float LowRadarRange = 5000f; // radar loses jets under SweepFloor beyond this
        public static float TightFormation = 200f; // m, about 650 ft, close enough to hold by hand: teammates this near (or joined by others this near) are one contact to radar, until an enemy is near enough to see them

        // Radar warning (strategy.md round 14, #67): off by default, measured and kept as a switch. On, a jet inside an enemy
        // radar's cone and RadarWarningRange hears it as a bearing only (no range, no height, no track; never shared), and
        // the plans' silent roles (Role.Silent) fly with their radar off until near, seeing through eyes and the datalink.
        public static bool RadarWarning = false;
        public static float RadarWarningRange = 30000f; // m: a radar is heard this far inside its cone (twice its reach)
        public static float SilentUntil = 10000f;       // m: a silent role switches its radar on this close to where the enemy should be, or once it fights

        // Missile warning: an ultraviolet sensor sees a burning motor, and anyone sees a missile close by.
        public static float WarnMotorRange = 10000f;
        public static float WarnVisualRange = 2500f;

        public static float MissileLaunchCooldown = 1f;

        // Network: the server sends a snapshot every this many ticks (3 = 20 Hz at 60 Hz ticks).
        public const int SnapshotInterval = 3;
        /// <summary>s a client shows other jets behind its estimate of the server's clock: two snapshots, so one can be lost or late.</summary>
        public const float InterpolationDelay = 0.1f;
        /// <summary>s past the newest snapshot a client dead-reckons another jet before it holds it still.</summary>
        public const float MaxExtrapolation = 0.25f;
        /// <summary>
        /// s at most the server rewinds the other jets for a remote pilot's gun rounds (lag compensation). Covers 250 ms one
        /// way with jitter (2 x 0.275 + 0.1 + a tick); past it the shooter has to lead the present a little.
        /// </summary>
        public const float MaxRewind = 0.7f;

        /// <summary>m: the heights a bot with no plan picks from to close on the enemy.</summary>
        public const float BotAdvanceLow = 1500f, BotAdvanceMid = 4000f, BotAdvanceHigh = 9000f;
    }
}
