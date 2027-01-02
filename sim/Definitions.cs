using System;
using System.Collections.Generic;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The two jets: the rate jet turns faster on a bigger circle, the radius jet tighter and slower (docs/sims). Each has a
    /// complete set of flight numbers of its own (<see cref="Flight.JetAero"/>).
    /// </summary>
    public enum AircraftType
    {
        RateJet = 0,
        RadiusJet = 1,
        /// <summary>
        /// Not flown in the game: the default airframe (<see cref="Flight.FlightDefaults"/>), which both jets started from. The harness's plans,
        /// duel, jets and situations modes and the tests fly it, so their numbers stay comparable with everything measured before the two jets.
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
        public JetLook Look = JetLook.F16;

        /// <summary>
        /// How it flies: this jet's own airframe, aerodynamics and engine, and its own flight computer (<see cref="Flight.JetAero"/>).
        /// Every jet of the type in a match flies these very objects, so the dev menu's changes are felt at once.
        /// </summary>
        public Flight.Airframe Frame = Flight.FlightDefaults.Frame;
        public Flight.FlyByWire Fbw = Flight.FlightDefaults.Fbw;

        // What every jet of this type takes into a match. None of it weighs anything on the jet (Aircraft.UpdateStores).
        public int Missiles = 4;
        public int Flares = 104;  // dropped in pairs (a held button empties it in about 5 s): half still beat a full lock. A trial, docs/decisions.md (120 on main)
        public float Health = 100f;
    }

    /// <summary>
    /// A heat-seeking missile. While it has any lock left (LockDef) it steers for its target from any angle, flown as a point mass: a motor that burns for a few seconds, drag that rises through the sound
    /// barrier, and fins whose turning force grows with dynamic pressure, so it is agile fast and low and sluggish slow and high.
    /// Range is whatever it has the energy for.
    /// </summary>
    public sealed class MissileDef
    {
        public string Name = "missile";
        public float LaunchMass = 86f;     // kg, for its own flight: on the jet a missile weighs nothing (Aircraft.UpdateStores)
        public float RailDrag = 0f;        // drag coefficient each bomb adds to the jet; missiles add none
        public float Propellant = 27f;     // kg, burnt evenly over BurnTime
        public float BurnTime = 5.5f;      // s
        public float Thrust = 9000f;       // N
        public float DragArea = 0.0127f;   // m², reference area for the drag coefficient
        public float LiftArea = 0.12f;     // m², fins and body: lateral force = q * this * pull (pull 0..1)
        public float InducedArea = 0.55f;  // m²: induced drag = lateral force² / (q * this)
        public float MaxG = 35f;           // structural limit
        // The launch phase (owner, 2027-01-02: "launch and pull hard toward the high aspect jet", "some initial launch / track
        // situation so we don't have to completely redo how the missile lock works"): until LaunchTime the motor's exhaust
        // swings it onto its target, as an AIM-9X's does, where the fins have next to no grip at a jet's speed, and the turn
        // costs it no lock (World.StepLock). Flares work on it as ever. After that it is the plain missile.
        public float LaunchG = 0f;         // g sideways at the most, on top of the fins; 0 is no launch phase
        public float LaunchTime = 0f;      // s after launch that it ends
        public float LaunchFrom = 0.3f;    // s after launch that it starts: first it falls clear and the motor lights (the picture's MissileLaunch.Ignite)
        public float LaunchCost = 0.5f;    // share of the push forward gone while it steers with all of LaunchG
        public float LaunchGain = 200f;    // m/s it counts on gaining on its way, when it works out where it will meet its target
        public float LaunchSettle = 0.15f; // s in which it turns out what is left of the swing: shorter is a harder stop on the line
        public float NavConstant = 4f;     // proportional navigation gain
        public float MaxAge = 30f;         // s, self-destruct
        public float MinSpeed = 160f;      // m/s: slower than this after the motor is out, it falls away
        public float ArmTime = 0.6f;       // s before the fuse is live: nearer than it flies in that, it does nothing
        public float RetardArea = 0f;      // m², drag coefficient and all: a tail that opens to brake it, 0 for none...
        public float RetardTime = 0f;      // ...s after it is let go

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
        /// <summary>
        /// 25 hits kill, from any distance the gun reaches: a bullet is a bullet, and from farther off fewer of them hit (owner's pick,
        /// 2026-12-30, after a day at 10). Beyond FarRange a round is spent (his "no damage beyond that").
        /// </summary>
        public float Damage = 4f;
        public float CloseRange = 152.4f;   // m (500 ft): the auto aim is at its best inside this
        public float FarRange = 609.6f;     // m (2,000 ft)
        /// <summary>
        /// The cone rounds leave in: each is off by up to this, right or left and up or down. The auto aim draws it in to TightSpread as
        /// it locks on. With the pip held as well as can be, 25 rounds kill at 500 ft and at 1,000, where it locks fully; then about
        /// 210 at 1,500 and 630 at 2,000. Out of position: 44, 147, 342 and 630.
        /// </summary>
        public float SpreadRadians = 0.028f;
        public float TightSpread = 0.005f;
        public float SecondsToOverheat = 2f; // 60 rounds: heat, not a drum, is what rations the gun (owner's ask, 2026-12-23)
        public float SecondsToCool = 4f;
        public float ResumeHeat = 0.3f;     // an overheated gun fires again below this
        /// <summary>Rounds in the drum in a match: when they are gone the gun is gone. 0 is unlimited (owner's ask, 2026-12-23; 300 before).</summary>
        public int Rounds = 0;

        /// <summary>
        /// The auto aim (owner's pick of three, 2026-12-30): behind a jet the gun locks on by itself: its cone draws in to TightSpread, and
        /// its rounds bend toward the lead by up to this. 0 is off.
        /// </summary>
        public float AimHelp = 1.5f * SimMath.Deg2Rad;
        public float AimTime = 1f;          // s in the best position to lock on fully, and to lose it once out
        public float AimTail = 45f * SimMath.Deg2Rad;  // this near dead astern builds it fastest; nothing from 30 deg more
        public const float FullLock = 2.25f; // x how good the position is (AimBuild), squared: how far the lock can go there
        public const float AimNose = 15f * SimMath.Deg2Rad;  // this far off the lead it lets go
        private const float AimFullNose = 5f * SimMath.Deg2Rad, TailFade = 30f * SimMath.Deg2Rad;

        /// <summary>How fast the gun locks on, 0..1 of the best: near, behind, and with the nose near the lead. Angles in radians.</summary>
        public float AimBuild(float range, float offTail, float offLead) =>
            (1f - SimMath.InverseLerp(CloseRange, Math.Max(FarRange, CloseRange + 1f), range))
            * (1f - SimMath.InverseLerp(AimTail, AimTail + TailFade, offTail)) * (1f - SimMath.InverseLerp(AimFullNose, AimNose, offLead));

        /// <summary>The cone with the auto aim this far locked on, 0..1.</summary>
        public float SpreadAt(float gunLock) => SimMath.Lerp(SpreadRadians, TightSpread, gunLock);

        /// <summary>The most a round can leave off the boresight each way: the scale its direction is sent in online.</summary>
        public float WidestSpread => Math.Max(SpreadRadians, TightSpread + MathF.Tan(AimHelp));
    }

    public sealed class FlareDef
    {
        public float BurnTime = 3f;   // s; the glow falls to nothing over this
        public float Eject = 30f;     // m/s, out of the jet in a fan (World.DropFlares)
        public float Drag = 0.02f;    // per metre: they slow quickly and fall behind
        public float Interval = 0.1f; // s between pairs while the button is held: a rapid stream, 20 flares a second

        /// <summary>
        /// Flares are a held button (ControlInput.Flares): every Interval a pair goes out. Bots hold it while a missile is
        /// between BotLast and BotFirst seconds from impact. Hard bots start when the missile's lock needs it, if
        /// that is earlier, and hold it until the missile is beaten (BotBrain.FlaresDue).
        /// </summary>
        public float BotFirst = 2f, BotLast = 0.3f;
    }

    /// <summary>
    /// The missile game as one number, lock (owner, 2026-12-24; docs/decisions.md). A jet builds it on the enemy it has
    /// designated, at a rate that is one product: Build x distance x aspect x the target's heat (<see cref="World.LockRate"/>).
    /// A missile leaves with the lock its shooter has, and tracks for as long as any is left. The defender must take it to zero
    /// by pulling g and flaring, or be hit.
    /// </summary>
    public sealed class LockDef
    {
        public float Build = 40f;          // per s: dead astern, a cold jet. Less from farther (BuildFar)
        public float Range = 15000f;       // m: farther than this, nothing builds. As far as the jet's own radar sees (SimConfig.RadarRange; owner, 2026-12-30)
        public float Cone = 35f;           // deg off the nose: a target in here builds lock at the full rate wherever it sits, for lead and lag turns, and nothing builds outside (owner, 2027-01-02)
        // Aspect angle: between the two jets' noses, 0 nose to tail (both point the same way), 90 crossing, 180 nose to nose.
        // The rate falls in a straight line from all of it at 0 to nothing here, and there is none beyond (owner, 2027-01-02).
        public float NoAspect = 135f;
        public float Drain = 15f;          // per s once the target is out of the cone, or is no longer the designated one. Facing you inside the cone it only stops building
        public float Max = 150f;           // the most lock there is: the full length of the HUD's bars
        // Closer builds faster (owner, 2026-12-30): the full rate inside BuildNear, falling in a straight line to this share of it
        // at TopFar, and no lower beyond.
        public float BuildNear = 1852f; // m
        public float BuildFar = 0.4f;
        // The most lock by distance (owner, 2026-12-30: a 5 mile shot is a poor one, so it should only growl): Max out to 3 NM,
        // and from 4 NM, where anyone who simply runs outlasts the missile, less than the tone.
        public float TopNear = 3f * 1852f, TopFar = 4f * 1852f; // m
        public float TopLock = 30f;
        public float Tone = 35f;           // the growl turns to the lock tone here, and no missile leaves with less (owner, 2026-12-31)

        // Heat: a jet's own, 1 when cold. It multiplies the rate every enemy builds lock on it at.
        public float MaxHeat = 3f;
        public float HeatBuild = 0.1f;     // per s on the burner: 20 s from cold to the most
        public float HeatCool = 0.1f;      // per s off it

        // In flight
        public float HeatFeed = 10f;       // per s added to each missile on you, for each point of heat over 1
        // Following you costs a missile lock: PullDrain a second x (the g it needs / PullG)³, at most 1 (World.PullTaken). No
        // distance in it: from far away it needs little g, and the cube makes small corrections nearly free. In thinner air
        // its fins have less to pull with and jets turn wider, so the g that takes all of it falls with the root of the density.
        public float PullDrain = 100f;     // per s, for a missile that needs PullG or more
        public float PullG = 13f;          // g it needs at PullHeight, whether or not its fins can make it yet; half of this takes an eighth
        public const float PullHeight = 3048f; // m: 10,000 ft, where most missiles are fired
        // Only the g your own turn makes it pull counts: at most PullShare x your g across its line of sight. The rest is it
        // lining up after a launch off its lead, the shooter's error, and free. So a jet flying straight takes nothing.
        public float PullShare = 2f;
        public float FlareChunk = 5f;      // a flare pair's chunk at full strength in the normal full turn, before the burst
        // Flares fade with the missile's distance (owner, 2026-12-30): full strength out to 0.5 NM, half at 1 NM, nothing
        // from 1.5 NM. A smooth curve between (World.FlareStrength).
        public float FlareFull = 0.5f * 1852f, FlareNone = 1.5f * 1852f; // m
        // The numbers are set so that 60 flares, half of them, beat a full lock however the jet flies, and 24 in a hard, well
        // timed pull (owner, 2026-12-31).
        // A burst (owner, 2026-12-30): each pair of one hold takes this many times what the one before did, with no cap. It
        // builds on each missile by itself, on the closest one and on those within FlareGroup behind it: four fired together
        // share a burst, one 3 s back meets a fresh one. Let go and it runs down by FlareFade pairs a second, twice as fast as
        // it built, so a second's pause starts over and a slip of the finger does not.
        public float FlareBurst = 1.08f, FlareFade = 20f;
        public float FlareGroup = 0.35f * 1852f; // m
        // A pair's chunk goes by how hard the jet pulls (owner, 2026-12-30: a salvo should take G override): this much of it
        // flying straight, all of it in the normal full turn, FlareOver times it as deep as limiter off goes (World.FlarePull).
        public float FlareStraight = 0.4f, FlareOver = 2f;
        public const float FlareLevel = 0.15f;  // share of the full pull that is still flying straight
        public const float FlarePullG = 8f;     // g that counts as the full pull whatever the angle: fast, the g limit comes first
    }

    public static class GroundDefs
    {
        public static readonly AirfieldDef Airfield = new AirfieldDef();
    }

    public static class WeaponDefs
    {
        public static readonly MissileDef Missile = new MissileDef { LaunchG = 30f, LaunchTime = 1f, ArmTime = 1.75f }; // the late fuse is a trial: docs/decisions.md
        /// <summary>A SAM site's: the same seeker and warhead, bigger, with a motor that carries it to any jet that runs.</summary>
        public static readonly MissileDef Sam = new MissileDef
        {
            Name = "SAM", LaunchMass = 230f, Propellant = 130f, BurnTime = 50f, Thrust = 9000f, DragArea = 0.02f, LiftArea = 0.25f, InducedArea = 1.15f, MaxAge = 75f,
        };
        /// <summary>
        /// The bomb of attack and defend (owner, 2026-12-30): 1,000 lb, no motor, no seeker, no fins to steer, and a tail that opens
        /// to brake it. A smooth bomb hit from 7 NM out when let go high and fast (owner, 2026-12-30), as a real one does; this one has
        /// a Mk 82 Snakeye's drag for its weight (0.0189 ft²/lb), which carries it about a mile at the most. It flies as a missile
        /// that only falls (<see cref="TrackKind.Bomb"/>), so it travels online, in replays and in the debrief as one.
        /// </summary>
        public static readonly MissileDef Bomb = new MissileDef
        {
            Name = "bomb", LaunchMass = 450f, RailDrag = 0.0008f, Propellant = 0f, BurnTime = 0f, Thrust = 0f, DragArea = 0.03f, RetardArea = 1.74f, RetardTime = 1f, MaxAge = 240f,
        };
        /// <summary>The missile this shooter fires, or its bomb, for a copy of the world that is only told who fired it.</summary>
        public static MissileDef MissileOf(int shooterId, bool bomb = false) => bomb ? Bomb : shooterId == SamSites.ShooterId ? Sam : Missile;
        public static readonly GunDef Gun = new GunDef();
        public static readonly FlareDef Flare = new FlareDef();
        public static readonly LockDef Lock = new LockDef();
    }

    public static class AircraftDefs
    {
        public static readonly AircraftDef RateJet = new AircraftDef
        {
            Type = AircraftType.RateJet, Name = "Rate jet", Look = JetLook.F16Model,
            Frame = Flight.JetAero.RateJet(), Fbw = Flight.JetAero.RateJetComputer(),
        };

        public static readonly AircraftDef RadiusJet = new AircraftDef
        {
            Type = AircraftType.RadiusJet, Name = "Radius jet", Look = JetLook.SuperHornetModel,
            Frame = Flight.JetAero.RadiusJet(), Fbw = Flight.JetAero.RadiusJetComputer(),
        };

        public static readonly AircraftDef Base = new AircraftDef
        {
            // The default airframe both jets started from (harness and tests only). Four missiles, as when its numbers were measured.
            Type = AircraftType.Base, Name = "Base jet", Look = JetLook.F16, Missiles = 4,
        };

        /// <summary>The jets a player can pick.</summary>
        public static readonly IReadOnlyList<AircraftDef> All = new[] { RateJet, RadiusJet };

        /// <summary>A jet type read from the network or a file: anything that isn't a playable jet is the rate jet.</summary>
        public static AircraftType TypeOf(int v) => v >= 0 && v < All.Count ? (AircraftType)v : AircraftType.RateJet;

        public static AircraftDef Get(AircraftType type) => type == AircraftType.Base ? Base : All[(int)type];
    }

    /// <summary>
    /// How good a pilot a bot is: the match's bot setting (Easy, Medium, Hard). Only flying and shooting differ; the jets,
    /// weapons, damage and rules are the same at every level. The defaults are Medium; every balance number is
    /// measured with Hard bots (owner, 2026-12-24; Medium before). What each value is worth in bot matches is in docs/decisions.md (2026-12-22, bot difficulty).
    /// </summary>
    public sealed class BotLevel
    {
        public string Name;
        public float Reaction;          // s: it knows what an enemy did this long ago, and guesses the rest (owner, 2026-12-31: bots react as late as a person)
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
        public bool DefendsEarly;       // turns across a missile from SimConfig.BotBreakTime and flares for the lock it has (owner, 2026-12-28: Hard only)
    }

    public static class BotLevels
    {
        /// <summary>For children and first flights (owner, 2026-12-30): gentle turns, a loose aim, seldom a missile and seldom flares.</summary>
        public static readonly BotLevel Easy = new BotLevel
        {
            Name = "Easy", Reaction = 0.5f, GunCone = 2f, GunDelay = 0.8f, Wobble = 6f, MaxG = 3f, LimiterOff = false, MissileThink = 20f, LooksAway = 3f, FlareChance = 0.1f,
        };
        /// <summary>
        /// The Hard bot of version 0.8.1 (owner, 2026-12-30: Hard the best generation, Medium lesser, Easy easy), but for the early
        /// defense against missiles, which stays Hard's alone (owner, 2026-12-28).
        /// </summary>
        public static readonly BotLevel Medium = new BotLevel { Name = "Medium", Reaction = 0.35f, Skill = 1f, GunCone = 3f, AimAhead = 0.6f, PressOn = 15f };
        /// <summary>Looks ahead and flies by the evolved numbers (sim/bots/HardNumbers.cs) on top of these.</summary>
        public static readonly BotLevel Hard = new BotLevel { Name = "Hard", Reaction = 0.25f, Skill = 1f, GunCone = 3f, AimAhead = 0.6f, PressOn = 15f, DefendsEarly = true };

        /// <summary>In the order the menu shows them; the match start sends the index.</summary>
        public static readonly System.Collections.Generic.IReadOnlyList<BotLevel> All = new[] { Easy, Medium, Hard };
        public static int Default = 1; // Medium; only the balance harness changes it, to Hard (owner, 2026-12-24)
        /// <summary>Whether a level read from the network or a file is one.</summary>
        public static bool Ok(int level) => level >= 0 && level < All.Count;
    }

    /// <summary>Global tuning that isn't tied to one aircraft. The static (not const) ones can be changed in the dev menu.</summary>
    public static class SimConfig
    {
        public const float TickRate = 60f;
        public const float Dt = 1f / TickRate;

        // Match
        // SAM sites (SamSites; owner, 2026-12-30): the map is rings round the arena's middle, the outermost going to the map's edge. Each gets
        // its first site at a time of its own and then one every so often, while there is a place for one whose reach would
        // overlap no other's by more than SamOverlap. The innermost, round the middle,
        // opens only when nowhere else fits one. A match has no other clock. A first time of
        // infinity: that ring gets none. Bounds pinned by SamTests.
        public static readonly float[] SamFrom = { 46300f, 27780f, 18520f, 0f }; // m from the middle: 25, 15 and 10 NM
        public static readonly float[] SamFirst = { 15f, 60f, 300f };           // s
        public static readonly float[] SamEvery = { 15f, 60f, 120f, 120f };     // s
        public static float SamOverlap = 0.2f;        // share of its reach a site may have in common with another (owner, 2026-12-30)
        public const int SamMost = 120;               // sites at most: the map is full long before
        public const float SamWarn = 10f;        // s before one comes up that the TSD shows it and bots know of it
        public const int SamHunters = 4;              // sites at most, that come up near a jet that hides or leaves (SamSites.Hunted)...
        public static float SamHuntAfter = 15f;       // ...after this long without a missile fired at it (s); then the oldest moves
        public const int SamMostFiring = 4;           // trucks at most that take turns at one jet
        public static float SamReach = 12964f;        // m along the ground: 7 NM (owner, 2026-12-30)
        public const float SamMast = 10f;             // m above the ground its radar looks from: it fires only at a jet it sees
        public static float SamFirstShot = 4f;        // s in reach before the first pair of missiles...
        public static float SamInterval = 8f;         // ...and between the next ones
        public const float SamSecond = 3f;            // s from the first of a pair to the second (owner, 2026-12-30)
        public static float SamLock = 100f;           // the lock the first pair leaves with...
        public static float SamLockStep = 15f;        // ...and how much more each pair after it has, so nobody can sit out there dodging
        public const float SamLaunchPitch = 10f;      // deg above the horizon at least, to clear the ground round the truck
        public const float SamLaunchSpeed = 350f;     // m/s its booster gives it: slow off the truck, the first turn would cost it its lock
        public const float ServiceCeiling = 12000f;
        public static float SpawnDepth = 15000f;   // teams start twice this far apart
        public const float SpawnAltitude = 2438f;  // 8,000 ft: a dive from here gets under SweepFloor before the first ground sweep
        public static float SpawnSpeed = 220f;
        public const float SpawnSpacing = 300f;    // m between teammates abreast: close enough to slide into a tight formation before the first sweep
        // Free-for-all (World, FreeForAll.cs). Fixed, not on F1: the lobby packet has no room for more shared values.
        public const int KillsToWin = 5;              // owner, 2026-12-30
        public const float RespawnDelay = 5f;         // s down before a fresh jet
        public const float RespawnRadius = 12000f;    // m from the middle at most: inside the start circle, clear of the SAM sites out past 15 NM
        public const float RespawnsEnd = 1500f;       // s: whoever goes down from here on stays down, and the SAM sites close in...
        public const float LastLivesSamEvery = 30f;   // ...with one this often, s
        public const float SpawnClearRun = 4000f;  // m ahead of a jet's start...
        public const float SpawnClearance = 900f;  // ...with at least this much height over the ground
        public static float MergeRange = 8000f;
        public const float CrashClearance = 2f;     // m above the ground or sea
        // Mid-air: two jets collide when their hulls touch (Flight.JetHull: the drawn jet, wings, fin and all), each scaled
        // by this. 1 is the jet as drawn; 0 turns mid-airs off.
        public static float CollisionScale = 1f;
        public static float BotAvoidTime = 1.5f;    // s: bots look this far ahead for a collision course...
        public static float BotStickSpeed = 10f;    // half-throws a second a bot's thumb moves the stick at: a tenth of a second from the centre to the stop
        public static float BotButtonHold = 0.1f;   // s a bot's button stays as it is once pressed or let go
        public const float BotBrakeOver = 3f;       // m/s too fast on the way to a fight or in formation when a bot taps the speed brake
        public static float BotDodgeLate = 60f;     // m of room more in a dodge of an enemy, for each second it is seen late
        public static float BotDodgeHand = 0.1f;     // s sooner that a dodge starts, for the time the stick takes to get there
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
        public const float SlowLevelShare = 0.55f;  // x best turn speed: slower than this it stops climbing and levels off to get its speed back...
        public const float BotShotSlow = 0.4f;      // ...a bot whose shot is nearly on only at this, a little over the stall...
        public const float BotShotSlowCone = 15f, BotShotSlowRange = 1600f; // ...the lead this near its nose (deg) and them this near (m), with BotVerticalFloor under it
        public const float RoomTime = 6f;           // s of flight ahead whose ground counts when a bot asks how high it is
        public const float SlowClimbShare = 0.4f;   // x best turn speed: slower than this with the ground near, the climb is held to what the speed can pay for...
        public const float SlowClimb = 0.6f;        // ...this steep (sine of the angle) at that speed...
        public const float SlowSink = 0.25f;        // ...down to a descent this steep at half of it, to get the speed back
        public const float SlowPowerHeight = 500f;  // m over the ground: slow and under this, the burner

        // Bots
        public static float BotPatience = 25f;      // s of turning fight without a shot before a bot extends (each bot ±30%)
        public static float BotDefendTime = 3f;     // s to impact when a bot that has seen a missile turns across it; the burner goes off as soon as it sees it, the flares go at FlareDef.BotFirst
        public static float BotBreakTime = 8f;      // s: a Hard bot (BotLevel.DefendsEarly) turns from here...
        public static float BotBreakRange = 4000f;  // m: ...or this near, whatever the time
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
        public const float BotDeepFloor = 0.6f;     // x best turn speed: slower than this, no pull past WorkAlpha even for a shot
        public static float BotSlowShare = 0.85f;   // x best turn speed: slower than this, with no shot near, the nose goes low
        public static float BotPullDepth = 0f;      // a managed turn pulls this share of the way from the buffet onset to the alpha limit (PullRule.Manage, #125)
        public static bool BotMatchupRate = true; // read the turn edge from the best rate (Matchup.BestRate), not 1 / corner speed
        public static float BotRateFloor = 0.85f, BotRateResume = 1.05f; // harness probe: x corner speed where a rate fighter unloads, and where it fights again
        public static float SlowAlphaQ0 = 2000f, SlowAlphaQ1 = 0f, SlowAlphaShare = 0.5f; // harness probe: slow-flight alpha limit (Q1 0: off)
        public static float DepartSpeed = 0f, DepartTime = 2.5f; // harness probe: x 1 g stall speed below which a hard pull departs (0: off)
        public static float BotPunishSlow = 0.6f, BotPunishCone = 30f, BotPunishClimb = 0.3f; // harness probe: PunishSlow
        public static float BotNoHeadOn = 0f; // harness probe: no gun shot while the target's nose is within this of us (deg; 0: off)
        public static float BotCircleRelease = 90f; // harness probe: CircleOnce lets go once the nose is this close to the other jet
        public static float BotCircleRange = 3000f; // m: a bot keeps to its circle (its jet's own, or BotStyle.Circle) inside this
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
        public static float BotSlashEdge = 0.085f;  // share: a faster jet slashes only when it turns worse by more than this; the rate jet, 8% behind the radius jet, stays and turns
        public static float BotSlashPass = 1000f;   // m: a slashing bot has made its pass once inside this...
        public static float BotSlashAngle = 90f;    // deg: ...and runs as the range opens, with the enemy's nose at least this far off it
        public static float BotSlashRunAngle = 120f; // deg off its nose it keeps the enemy while it runs
        public static float BotSlashTally = 8f;     // s a slashing bot keeps fighting a jet it has lost sight of (running, off the radar and past 2 NM)
        public static float BotSlashRunMin = 2f;    // s: after this, a slashing run that no longer opens the range turns back in
        public static float BotSlashSpeed = 2f;     // x best turn speed a slashing bot keeps up in the fight, on the burner below it
        public static float BotSlashClimb = 0.6f;   // how steeply a slashing bot climbs as it runs (vertical share of its heading): a zoom
        // Two jets that differ this way (Matchup.Rate, Matchup.Tight) each fly their own circle (owner, 2026-12-22)
        public static float BotCircleSettle = 1.5f;     // s after a pass, at most, before a bot has read which way the other jet turns and answers with its own circle
        public static float BotCircleHold = 45f;        // deg: with the other jet further off the nose than this, it keeps turning the way it is going round
        public static float BotCircleSense = 2f;        // s: how quickly it notices the two jets now turn the same way round, or opposite ways...
        public static float BotCircleSure = 0.3f;       // ...and how sure it must be (0 to 1) before it flies its jet's plan for that circle
        public static float BotCircleAgain = 4f;        // s after the first pass before a bot may choose its circle again
        public static float BotCircleSwitch = 1f;       // s in the other jet's kind of fight before it reverses into its own...
        public static float BotCircleSwitchNose = 70f;  // deg: ...if their nose is at least this far off it
        public static float BotLeadTurnOff = 45f;       // deg: with their nose at least this far off it, it starts round before the next pass...
        public static float BotRateLeadTurn = 1.5f;     // ...a rate fighter this many s before it
        public static float BotTightLeadTurn = 3f;      // ...and a radius fighter this many
        public static float BotRateArrive = 1.5f;       // x best turn speed a rate fighter brings to the first pass: a little over that of its quickest level 180 (1.3), to climb with
        public static float BotTightArrive = 1.8f;      // x best turn speed a radius fighter brings to it: its quickest 180 with the limiter off
        public static float BotRateHold = 1.6f;         // x best turn speed a rate fighter wants going round two circles
        public static float BotRateEase = 0.75f;        // x best turn speed below which it eases the pull to the buffet onset, to keep its speed; faster, it pulls to the limit
        public static float BotRateZoom = 0.8f;         // how far it tilts the turn upward, faster than that (vertical share of the aim)
        public static float BotTrapRange = 600f;        // m: slow, inside this, with their nose coming round behind it, a rate fighter is trapped in the radius fighter's turn...
        public static float BotTrapTime = 0.5f;         // s: ...and after this long leaves it...
        public static float BotTrapRun = 4f;            // s: ...on the burner for this long...
        public static float BotTrapClimb = 0.8f;        // ...climbing this steeply (vertical share of its heading)
        public static float BotBurnerOff = 20f;        // deg: an enemy with a missile behind us and its nose this close to us gets no burner to lock on to
        public const float BotBurnerOffRange = 9000f;  // m: ...from this near
        public static float BotLimiterOff = 8f;         // s after the first pass a radius fighter may switch its limiter off while the fight is one-circle (0: never)
        public static float BotLimiterFloor = 1.02f;    // x best turn speed: slower than this the limiter goes back on, short of the stall

        // Attack and defend (sim/BotAirfield.cs)
        public static float BotFieldSpeed = 250f;       // m/s on the way to the field and in a gun run
        public static float BotFieldEscortSpeed = 300f; // m/s: an escort gets there first, to keep the defenders busy
        public static float BotFieldFlank = 6000f;      // m to either side of the straight way in that a team of attackers fans out
        public static float BotFieldHeight = 1000f;     // m over the ground a high attacker comes down to for its bomb and its dive
        public static float BotFieldBombError = 60f;    // m: a bomb goes when it would land no farther from the field's middle than this
        public static float BotFieldBombDive = 1200f;   // m over the ground from the field: nearer than this in its dive, a jet with a bomb flies the bomb's fall onto it, not the gun
        public static float BotFieldDive = 2600f;       // m: the gun run starts here...
        public static float BotFieldClearance = 120f;   // ...and ends when a pull-out would leave only this much height
        public static float BotFieldTurnBack = 4000f;   // m past the field before it turns in again
        public static float BotFieldThreat = 1250f;     // m: a striker turns to fight a defender inside this...
        public static float BotFieldThreatAngle = 60f;  // deg: ...with its nose this close to it...
        public static float BotFieldFight = 60f;        // s: ...and for this long, longer while the defender's nose is on it
        public static float BotFieldJoin = 6000f;       // m: a person's wingmen attack the field once their leader is this near it
        public static float BotFieldLeash = 18000f;     // m from the field a defender goes after an attacker
        public static float BotFieldLook = 25000f;      // m: ...or to look for one out of sight
        public static float BotFieldNotMine = 3f;       // how much farther a teammate's attacker counts for a defender than its own
        public static float BotFieldGunFight = 900f;    // m: nearer than this it fights an attacker that ignores it as any other
        public static float BotFieldMemory = 30f;       // s it goes on looking where one it lost should be
        public static float BotFieldLookout = 3000f;    // m: the size of the figure of eight it flies over the field while nothing shows
        public static float BotFieldAlarm = 20f;        // s after the field is hit that a defender who sees nobody comes back to it
        public static float BotFieldPostHeight = 2500f; // m over the ground there

        // Sensors
        public static float VisualRange = 3704f;   // 2 NM: every enemy this near is known, all round, unless the ground is in the way (owner, 2026-12-30)
        public static float RadarRange = 15000f;
        public static float RadarHalfAngle = 45f;  // degrees
        public static float SweepFirst = 10f;       // s into the match of the first ground sweep: time to form up, or to go high or low
        public static float SweepPeriod = 45f;      // ground radar refresh on the TSD after that
        public static float SweepTurn = 5f;         // s its beam takes to go once round the map, seeing each jet as it passes
        public static float SweepFloor = 1524f;    // jets below this (5,000 ft) don't show up on it
        public static float SweepMemory = 60f;     // an old blip fades after this

        public static float RadarFloor = 305f;     // m over the ground (1,000 ft): lower jets are lost in its echo...
        public static float LowRadarRange = 5000f; // ...to a jet's radar beyond this
        public const float RadarHold = 1f;         // s a jet keeps a contact that slips behind a ridge or under the radar's floor, so one on the edge doesn't flicker
        // Resolution cells: teammates this near each other (or joined by others this near) are one return to that radar.
        public static float GroundRadarCell = 150f; // m, about 500 ft, close enough to hold by hand: one blip on the ground sweep
        public static float JetRadarCell = 50f;     // m, about 165 ft: one contact to a jet's radar, until an enemy is near enough to see them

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
