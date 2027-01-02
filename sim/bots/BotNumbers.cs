using System;

namespace AllTheCircles.Sim
{
    /// <summary>This generation's numbers: one set for each bot. <see cref="Now"/> is the set of the bot that is thinking.</summary>
    public sealed partial class BotNumbers
    {
        [ThreadStatic] private static BotNumbers _now;
        /// <summary>The numbers of the bot that is thinking; outside a bot, SimConfig's.</summary>
        public static BotNumbers Now { get => _now ??= new BotNumbers(); set => _now = value; }
        /// <summary>The numbers for each pairing of jets (RR, RX, XR, XX), ours first.</summary>
        public BotNumbers[] ForDuel;
        /// <summary>The same in a match of teams: <see cref="ForDuel"/> with the numbers under TRR, TRX, TXR, TXX on top.</summary>
        public BotNumbers[] ForTeam;
        /// <summary>
        /// The numbers with an enemy on our tail (Tail.x): this set with those on top; null: the same as ever. So defence can be flown, and
        /// evolved from a start with the enemy behind, without touching how the rest of the fight goes.
        /// </summary>
        public BotNumbers Tail;
        public float TailAt = 0.45f, TailOut = 0.25f, TailRange = 2500f; // in from this far behind in angles (as DefAt) inside this range (m), out again at TailOut
        /// <summary>The same for the other way about, with us behind them (Ahead.x): attack, flown and evolved by itself.</summary>
        public BotNumbers Ahead;
        /// <summary>Two of us on one enemy: the one it is turning on ties it up (Pin.x), the other comes in for the shot (Free.x). As Ahead; null: the same as ever.</summary>
        public BotNumbers Pin, Free;
        public float PinRange = 5000f; // m: both of us this near it
        public float AheadAt = 0.45f, AheadOut = 0.25f, AheadRange = 2500f; // as TailAt, TailOut and TailRange
        public float AheadUntil = 0f; // s into the match: later, never (the SAM sites come in, and speed is worth more than a position); 0: always
        /// <summary>In teams: another enemy behind us, nearer than this (m), becomes the one we fight (0: never), unless our nose is within TailGive deg of the one we have.</summary>
        public float TailPick = 0f, TailGive = 15f;
        /// <summary>In teams, by time rather than distance: an enemy we are not fighting, its nose within SoonNose deg of us and ours more than SoonOff off it, this many s or less from gun
        /// range at the speed it closes (0: never), is the one to fight for SoonHold s at least. Only our own gun comes first: the one we have inside gun range and within SoonGive deg of the nose.</summary>
        public float TailSoon = 0f, SoonNose = 40f, SoonOff = 60f, SoonHold = 3f, SoonGive = 10f;
        /// <summary>In teams: pointed at the one we fight but out of gun range this long (s; 0: as long as it likes) without closing, another enemy we know of counts ChaseDrop x as near for 8 s.</summary>
        public float ChaseMost = 0f, ChaseDrop = 0.3f;
        /// <summary>In teams: break into an enemy we are not fighting for TailDodgeHold s once its gun is this near its lead on us (deg; 0: never) inside TailDodgeRange m, unless our own is within TailDodgePress deg.</summary>
        public float TailDodge = 0f, TailDodgeRange = 1100f, TailDodgeHold = 1.2f, TailDodgePress = 8f;
        public float TailAny = 0f;       // 1: in teams the Tail numbers go for any enemy behind us, also while we fight another
        public float TailMoves = 0f;     // the look ahead also thinks of barrel rolls and a spiral at idle, while their nose is this much nearer us than ours them (0 never, 0.6: s under -0.4, 2 always)
        public float TailSpin = 55f;     // deg: how far ahead of the wings a barrel roll pulls: more is a quicker, tighter roll
        public BotNumbers Copy() { var c = (BotNumbers)MemberwiseClone(); c.Rate = Rate.Copy(); c.Radius = Radius.Copy(); c.Level = new BotLevel { Name = Level.Name, Reaction = Level.Reaction, Skill = Level.Skill, GunCone = Level.GunCone, GunDelay = Level.GunDelay, AimAhead = Level.AimAhead, PressOn = Level.PressOn, Wobble = Level.Wobble, MaxG = Level.MaxG, LimiterOff = Level.LimiterOff, MissileThink = Level.MissileThink, LooksAway = Level.LooksAway, FlareChance = Level.FlareChance, DefendsEarly = Level.DefendsEarly }; return c; }
        /// <summary>How good a pilot; the evolved numbers may set parts of it for one pairing.</summary>
        public BotLevel Level = BotLevels.All[BotLevels.Default];
        /// <summary>Full pulls are caught at the PullGate of the player too, in the look ahead as well, and the limiter comes off for a shot by the Cash numbers.</summary>
        public bool Gates;
        /// <summary>The level these were made for.</summary>
        public BotLevel Of;

        public Arms Rate = new Arms(), Radius = new Arms();

        public float CashRange = 1000f, CashAngle = 20f, CashFloor = 0f; // limiter off for the shot (BOT_GATES=1; a full pull is caught at a gate then): inside this range (m), with the nose this near the aim point (deg), above this x best turn speed
        public float GateCool = 0f;       // burner off on a full pull faster than this x the gate's speed, where the burner keeps the jet from slowing to it (low and fast it runs away); 0: never
        public float PlanSell = 0f;       // 1: the look ahead thinks a move with the limiter off on to the end with it off (selling all the speed for the shot), not back on the limiter after PlanFirst; 2: and after every move
        public bool PlanCash = false;     // the look ahead knows of that: a chase inside CashRange and CashAngle pulls with the limiter off there too
        /// <summary>In a team match with one enemy left: fly the 1v1 numbers 0 never, 1 when this jet is alone too, 2 also with a teammate alive.</summary>
        public float SoloLast = 0f;
        public float SoloFar = 0f, SoloAhead = 3f; // m: in teams, the 1v1 numbers too while every other enemy is farther than this, now and (at 0.6 of it) SoloAhead s from now; 0: never
        public float MergeRange = SimConfig.MergeRange;
        public float FireNear = 0f, FireNose = 180f, FireFast = 99f; // no missile from nearer than this (m), with our nose farther than this off them (deg), or at a jet flying faster than this x its best turn speed: those only waste it
        public float TurnShare = 0f;      // no missile with less lock than this share of what their turn would take off it on the way (0: don't ask): a jet at 8 g beats one in a second
        public float TurnReady = 0.3f;    // ...the turn: 0 the one it flies now, 1 the hardest its speed gives it
        public float FireTone = 1f;       // x the lock of the tone: from here it may fire; below 1 changes nothing since a missile needs the tone
        public float BotAvoidTime = SimConfig.BotAvoidTime;
        public float BotAvoidMiss = SimConfig.BotAvoidMiss;
        public float DodgeMiss = 0f;      // m of room between centres a dodge of an enemy makes, at the last moment that still does (0: the two above decide)
        public float TeamDodgeMiss = 0f;  // m: the same for a teammate, on top of the straight-line rule (TeamAvoidMiss), which misses two jets that turn onto one enemy (0: off)
        public float DodgeEarly = 0.15f;  // s before that last moment
        public float AloneDodgeMiss = 0f; // m: the same room in a free-for-all, if more: there are more jets to meet, and two that collide only help the rest
        public float MinClearance = SimConfig.MinClearance;
        public float SlowUnloadShare = SimConfig.SlowUnloadShare;
        public float SlowUnloadHeight = SimConfig.SlowUnloadHeight;
        public float SlowUnloadAlpha = SimConfig.SlowUnloadAlpha;
        public float SlowEscapeShare = SimConfig.SlowEscapeShare;
        public float SlowEscapeSpeed = SimConfig.SlowEscapeSpeed;
        public float SlowEscapeRange = SimConfig.SlowEscapeRange;
        public float SlowLevelShare = SimConfig.SlowLevelShare;
        public float BotShotSlow = SimConfig.BotShotSlow;
        public float BotShotSlowCone = SimConfig.BotShotSlowCone;
        public float BotShotSlowRange = SimConfig.BotShotSlowRange;
        public float RoomTime = SimConfig.RoomTime;
        public float SlowClimbShare = SimConfig.SlowClimbShare;
        public float SlowClimb = SimConfig.SlowClimb;
        public float SlowSink = SimConfig.SlowSink;
        public float SlowPowerHeight = SimConfig.SlowPowerHeight;
        public float BotPatience = SimConfig.BotPatience;
        public float BotDefendTime = SimConfig.BotDefendTime;
        public float BotBreakTime = SimConfig.BotBreakTime;
        public float BotBreakRange = SimConfig.BotBreakRange;
        public float ExtendRange = SimConfig.ExtendRange;
        public float ExtendTime = SimConfig.ExtendTime;
        public float BotLagRange = SimConfig.BotLagRange;
        public float BotLagClosure = SimConfig.BotLagClosure;
        public float BotLagTime = SimConfig.BotLagTime;
        public float BotLagTurnG = SimConfig.BotLagTurnG;
        public float BotExtendAngle = SimConfig.BotExtendAngle;
        public float BotExtendWait = SimConfig.BotExtendWait;
        public float BotExtendRunAngle = SimConfig.BotExtendRunAngle;
        public float BotExtendPitch = SimConfig.BotExtendPitch;
        public float BotExtendDryRange = SimConfig.BotExtendDryRange;
        public float BotExtendG = SimConfig.BotExtendG;
        public float BotExtendRunRange = SimConfig.BotExtendRunRange;
        public float BotDeepFloor = SimConfig.BotDeepFloor;
        public float BotSlowShare = SimConfig.BotSlowShare;
        public float BotPullDepth = SimConfig.BotPullDepth;
        public bool BotMatchupRate = SimConfig.BotMatchupRate;
        public float BotRateFloor = SimConfig.BotRateFloor;
        public float BotRateResume = SimConfig.BotRateResume;
        public float BotPunishSlow = SimConfig.BotPunishSlow;
        public float BotPunishCone = SimConfig.BotPunishCone;
        public float BotPunishClimb = SimConfig.BotPunishClimb;
        public float BotNoHeadOn = SimConfig.BotNoHeadOn;
        public float BotCircleRelease = SimConfig.BotCircleRelease;
        public float BotCircleRange = SimConfig.BotCircleRange;
        public float BotManageSpeed = SimConfig.BotManageSpeed;
        public float BotSellOutTime = SimConfig.BotSellOutTime;
        public float BotSellOutRange = SimConfig.BotSellOutRange;
        public float BotNoseLow = SimConfig.BotNoseLow;
        public float BotVerticalFloor = SimConfig.BotVerticalFloor;
        public float BotShotCone = SimConfig.BotShotCone;
        public float BotAimAhead = SimConfig.BotAimAhead;
        public float BotJinkRange = SimConfig.BotJinkRange;
        public float BotJinkHold = SimConfig.BotJinkHold;
        public float BotJinkCone = SimConfig.BotJinkCone;
        public float BotNearShot = SimConfig.BotNearShot;
        public float BotRemergeAngle = SimConfig.BotRemergeAngle;
        public float BotRemergeRange = SimConfig.BotRemergeRange;
        public float BotEdge = SimConfig.BotEdge;
        public float BotSlashEdge = SimConfig.BotSlashEdge;
        public float BotSlashPass = SimConfig.BotSlashPass;
        public float BotSlashAngle = SimConfig.BotSlashAngle;
        public float BotSlashRunAngle = SimConfig.BotSlashRunAngle;
        public float BotSlashTally = SimConfig.BotSlashTally;
        public float BotSlashRunMin = SimConfig.BotSlashRunMin;
        public float BotSlashSpeed = SimConfig.BotSlashSpeed;
        public float BotSlashClimb = SimConfig.BotSlashClimb;
        public float BotCircleSettle = SimConfig.BotCircleSettle;
        public float BotCircleHold = SimConfig.BotCircleHold;
        public float BotCircleSense = SimConfig.BotCircleSense;
        public float BotCircleSure = SimConfig.BotCircleSure;
        public float BotCircleAgain = SimConfig.BotCircleAgain;
        public float BotCircleSwitch = SimConfig.BotCircleSwitch;
        public float BotCircleSwitchNose = SimConfig.BotCircleSwitchNose;
        public float BotLeadTurnOff = SimConfig.BotLeadTurnOff;
        public float BotRateLeadTurn = SimConfig.BotRateLeadTurn;
        public float BotTightLeadTurn = SimConfig.BotTightLeadTurn;
        public float BotRateArrive = SimConfig.BotRateArrive;
        public float BotTightArrive = SimConfig.BotTightArrive;
        public float BotRateHold = SimConfig.BotRateHold;
        public float BotRateEase = SimConfig.BotRateEase;
        public float BotRateZoom = SimConfig.BotRateZoom;
        public float BotTrapRange = SimConfig.BotTrapRange;
        public float BotTrapTime = SimConfig.BotTrapTime;
        public float BotTrapRun = SimConfig.BotTrapRun;
        public float BotTrapClimb = SimConfig.BotTrapClimb;
        public float BotBurnerOff = SimConfig.BotBurnerOff;
        public float BotBurnerOffRange = SimConfig.BotBurnerOffRange;
        public float BotLimiterOff = SimConfig.BotLimiterOff;
        public float BotLimiterFloor = SimConfig.BotLimiterFloor;
        public float BotFieldSpeed = SimConfig.BotFieldSpeed;
        public float BotFieldEscortSpeed = SimConfig.BotFieldEscortSpeed;
        public float BotFieldFlank = SimConfig.BotFieldFlank;
        public float BotFieldHeight = SimConfig.BotFieldHeight;
        public float BotFieldBombError = SimConfig.BotFieldBombError;
        public float BotFieldBombDive = SimConfig.BotFieldBombDive;
        public float BotFieldDive = SimConfig.BotFieldDive;
        public float BotFieldClearance = SimConfig.BotFieldClearance;
        public float BotFieldTurnBack = SimConfig.BotFieldTurnBack;
        public float BotFieldThreat = SimConfig.BotFieldThreat;
        public float BotFieldEscortFrom = 3f; // attackers still flying from which one in three escorts the others
        public float BotFieldAbreast = 0f;    // m between attackers side by side on the way in, no wider than BotFieldFlank in all; 0: always that wide
        public float BotFieldPress = 0f;      // m from the field within which an attacker with a bomb no longer turns on a defender; with it, one without a bomb fights as an escort does; 0: neither
        public float BotFieldThreatAngle = SimConfig.BotFieldThreatAngle;
        public float BotFieldFight = SimConfig.BotFieldFight;
        public float BotFieldJoin = SimConfig.BotFieldJoin;
        public float BotFieldLeash = SimConfig.BotFieldLeash;
        public float BotFieldLook = SimConfig.BotFieldLook;
        public float BotFieldNotMine = SimConfig.BotFieldNotMine;
        public float BotFieldGunFight = SimConfig.BotFieldGunFight;
        public float BotFieldMemory = SimConfig.BotFieldMemory;
        public float BotFieldLookout = SimConfig.BotFieldLookout;
        public float BotFieldAlarm = SimConfig.BotFieldAlarm;
        public float BotFieldPostHeight = SimConfig.BotFieldPostHeight;
        public float SilentUntil = SimConfig.SilentUntil;
        public float BotAdvanceLow = SimConfig.BotAdvanceLow;
        public float BotAdvanceMid = SimConfig.BotAdvanceMid;
        public float BotAdvanceHigh = SimConfig.BotAdvanceHigh;

        // Looking ahead (Foresight)
        public float PlanRange = 0f;   // m: inside this it flies the best of its moves
        public float PlanEvery = 0.2f;    // s between thinking it over
        public float PlanStep = 0.25f, PlanAhead = 4f, PlanFirst = 1.6f; // s: a step, how far it looks, and how long the move lasts before it pursues
        public float PlanFade = 4f;       // s: what comes later counts less
        public float PlanWary = 0.4f;     // 0 to 1: how much the worse of the enemy's two answers counts over their mean
        public float PlanDeep = 9f;       // moves thought through against an enemy that turns to fight
        public float PlanBrake = 0f;      // looks at moves that slow down too, at idle with the speed brake out, above this share of the best turn speed (0 never)
        public float PlanEdge = -1f;      // looks ahead only when this far ahead in angles (-1 always, 1 never); else flies the rules (Maneuvers.cs)...
        public float PlanFast = 0f;       // ...and at least this fast (x best turn speed)
        // Offence: getting behind and staying there (Foresight.Trails). The control point is TrailBack m behind them on the circle they fly.
        public float PlanTrail = 0f;      // looks at the moves that fly there too (0: never)
        public float TrailBack = 600f, TrailUp = 300f; // m
        public float PlanBehind = 0f;     // m: inside this it looks ahead whenever it is the one behind, whatever PlanRange and PlanEdge say (0: no)
        // What being behind is worth to the look ahead, most of it at ZoneAt m and half ZoneWide m nearer or farther (the control zone), and what coming in on
        // them faster than the distance left can stop costs: more than what is left to ZoneAt over PastTime s (an overshoot in the making).
        public float WZone = 0f, ZoneAt = 500f, ZoneWide = 500f, WPast = 0f, PastTime = 4f;
        // Closure: behind them, inside CloseFar, coming in faster than the room left to CloseAt over CloseTime s (and CloseLeast m/s): idle and the speed brake
        // whatever the move, and the nose up by CloseUp (a high yo-yo), down to CloseSlow x the best turn speed. CloseTime 0: never.
        public float CloseTime = 0f, CloseAt = 250f, CloseFar = 1200f, CloseLeast = 30f, CloseSlow = 0.6f, CloseUp = 0f;
        public float CloseAlong = 180f;   // deg: only with the two flight paths this near each other: a fast crossing is a pass, not an overshoot, and braking in it only gives the speed away (180: always)
        // The same farther out, a high yo-yo: behind them, between HighNear and HighFar m, coming in faster than the room left to HighAt over HighTime s: nose up by HighUp,
        // burner off, and the speed brake above HighSlow x the best turn speed. It gives up closure for height, so it comes down behind them and not across the tight circle. HighTime 0: never.
        public float HighTime = 0f, HighAt = 400f, HighNear = 700f, HighFar = 1500f, HighUp = 0.7f, HighSlow = 0.8f;
        // Turning back: chased this long (s; 0: never) with the range hardly changing and this much energy on them (m of height), between
        // these ranges and at this speed (x best turn speed) or more: one committed hard turn into them, tilted up by BackUp, until the nose is within BackNose deg.
        public float BackAfter = 0f, BackEnergy = 1000f, BackNear = 1200f, BackFar = 6000f, BackSpeed = 0.8f, BackUp = 0.3f, BackNose = 45f, BackOver = 0f;
        // Which way round, for the fight past the few seconds looked ahead, while the nose is well off them:
        // Spending the lead in energy: first out-turn them and stay fast, then, with SpendAt m more energy (height and speed) than they and they slower than SpendSlow x their best
        // turn speed, turn it into angle: the energy and speed weights go to SpendKeep of what they are and the angle's to SpendAngle, all of it from SpendOver m more on. SpendAt 0: never.
        // Tried 2027-01-01 from 1,500 and 2,000 m: no gain, and fewer two-circle turns won (15 to 17 of 100 against 33).
        public float SpendAt = 0f, SpendOver = 800f, SpendSlow = 0.9f, SpendKeep = 0.3f, SpendAngle = 1.5f;
        public float WStay = 0f;          // for the moves that keep the turn going the way it goes (a reversal costs speed and sight)
        public float WCircle = 0f;        // for turning the same way round as they do, two circles (below 0: the other way, one circle)
        public float GroundLead = 0f, GroundMiss = 60f; // s, m: pull up when flying on this long would leave no pull-up that clears the ground by this much; 0 s: the old margins (MinClearance)
        public float PlanReserve = 0f;    // m: a look ahead that ends with less than this in height over the ground and speed together counts against the move (slow and low it can't climb over the next slope); 0: off
        public float PlanFloor = 300f;    // m: a look ahead that comes nearer the ground than this counts against the move
        /// <summary>FoeSeat 1: the guess at their move weighs it by what we would want in their jet against ours (our own numbers for that pairing), not by what we want in this one. 1v1 numbers only.</summary>
        public float FoeSeat = 0f;
        public BotNumbers Seat;
        public BotNumbers Seated(BotNumbers o)
        {
            var c = Copy(); c.Seat = null;
            c.WAngle = o.WAngle; c.WRange = o.WRange; c.WGun = o.WGun; c.WThreat = o.WThreat; c.WLock = o.WLock; c.WLocked = o.WLocked; c.WEnergy = o.WEnergy; c.WSpeed = o.WSpeed; c.WZone = o.WZone; c.WPast = o.WPast; c.ZoneAt = o.ZoneAt; c.ZoneWide = o.ZoneWide; c.PastTime = o.PastTime;
            c.OffAngle = o.OffAngle; c.OffRange = o.OffRange; c.OffGun = o.OffGun; c.OffThreat = o.OffThreat; c.OffEnergy = o.OffEnergy; c.OffSpeed = o.OffSpeed;
            c.DefAngle = o.DefAngle; c.DefRange = o.DefRange; c.DefGun = o.DefGun; c.DefThreat = o.DefThreat; c.DefEnergy = o.DefEnergy; c.DefSpeed = o.DefSpeed;
            c.SpeedWant = o.SpeedWant; c.GunFar = o.GunFar; c.GunFade = o.GunFade; c.GunWide = o.GunWide; c.GunClose = o.GunClose; c.ThreatFar = o.ThreatFar; c.ThreatWide = o.ThreatWide; c.PlanNear = o.PlanNear; c.BurnBelow = o.BurnBelow; c.ThenKeep = o.ThenKeep; c.LagTime = o.LagTime; c.YoYo = o.YoYo; c.BotNoHeadOn = o.BotNoHeadOn;
            return c;
        }
        public float FoeThinks = 1f;      // how much the enemy flying its own best move counts beside its other two answers; 0: not thought of
        // The gun as it is (Foresight.Hits): a round's chance to hit from the jet's size as seen from there, the cone, and the auto aim that only builds close behind. 0: the plain reckoning
        // above (GunFar, GunFade, GunClose), which takes a head-on pass for as deadly as a seat behind them; 1: all of it; between: a mix. Ours, and theirs on us.
        public float GunReal = 0f, ThreatReal = 0f;
        // The lock by the rules of 2027-01-02 (Foresight.LockNow): the same anywhere in the cone, falling with the angle between the two noses to nothing at 135 deg, slower from farther. 0: the
        // old reckoning (from behind, nose right on it); 1: all of it. Ours, and theirs on us.
        public float LockReal = 0f, LockedReal = 0f;
        // The bar itself, carried along each way looked at from where the HUD has it now: how full ours gets on them, and theirs on us, full at BarFull, counted as its square: the last of
        // it is worth the most. 0: not thought of.
        public float WBar = 0f, WBarred = 0f, BarFull = 60f;
        // What is left on the wings and in the dispensers (the look ahead). Stores 1: a lock is worth nothing without a missile to fire on it, ours or theirs. ShortLock: ours is worth up to this
        // many times more as their flares (those seen burning) run out, ShortFear: theirs as ours do. A missile kills 1 in 2 under 40 flares, 1 in 20 over 100.
        public float Stores = 0f, ShortLock = 0f, ShortFear = 0f;
        public float PlanKeep = 0.02f;    // what staying with a move is worth
        public float PlanNear = 1500f;    // m: angles count half this far away
        /// <summary>1: what a lock is worth in the look ahead (WLock, WLocked), which enemy locks fastest and when to flare before a launch go by the lock rules since 2027-01-02:
        /// a 35 deg cone with no aim penalty, by the angle between the two noses, none from 135 deg. 0: by the old ones (20 deg, mostly from behind), as every set before that was trained.</summary>
        public float LockNow = 0f;
        public float LockBar = 0f;        // x WLocked more for each tone's worth of lock on us, up to two, as the HUD's bar shows it: a bar that is up has to be stopped now
        public float LockOwn = 0f;        // x WLock more as our own lock nears the tone, and nothing with no missile left
        public float WAngle = 1f, WRange = 0.1f, WGun = 3f, WThreat = 3f, WLock = 0.3f, WLocked = 0.3f, WEnergy = 0.2f, WSpeed = 0.5f;
        // x the weight above when it is winning (Off: its nose nearer them than theirs is to it) and when it is losing (Def)
        public float OffAngle = 1f, OffRange = 1f, OffGun = 1f, OffThreat = 1f, OffEnergy = 1f, OffSpeed = 1f;
        public float DefAngle = 1f, DefRange = 1f, DefGun = 1f, DefThreat = 1f, DefEnergy = 1f, DefSpeed = 1f;
        public bool ThenKeep = false;     // after the move it chases at the pull the engine holds, not at full pull
        public float DarkMost = 0.4f;     // 0 to 1: how far its own sight may go in an over-pull (Blackout), as a player's does
        public float SpeedWant = 0.8f;    // x best turn speed: slower costs WSpeed
        public float ThreatWide = 0f, ThreatFar = 0f; // the same two for their gun on us: how far off its lead (deg) counts half, and from what range (m); 0: as ours
        public float GunWide = 6f;        // deg off the lead at which a gun counts half
        public float BurnBelow = 1.1f;    // x best turn speed under which the pursuits burn
        public float LagTime = 0.8f, YoYo = 0.6f;
        public float PlanShot = 8f;       // deg: the lead this near the nose, it is all aiming
        public bool PlanLeaves = true;    // the old run out of a stalemate stays

        // The autopilot's hands
        public float GroundRollBy = 0f; // share of the roll rate the ground watch counts on (0: as the look ahead, 0.27): rolling upright from its back takes longer than that
        public float GroundRoll = 0f, GroundHold = 15f; // m: more height over the ground the watch wants the more the jet is on its back; what another way out must be better by
        public bool GroundOver = false;   // the ground watch pulls with the limiter off, and counts on it
        public bool GroundSpare = false;  // it pulls with the limiter off but counts only on the limited pull: the rest is margin
        public float GroundSpareSpeed = 0.5f; // x best turn speed: slower, it stays on the limiter: past it a slow jet only loses the speed it needs to climb away
        public bool DodgeOver = false;    // a dodge pulls with the limiter off
        public float OverRoom = 600f;     // m of height it wants under it for the moves with the limiter off
        public float SamShy = 1f;         // how much of the push away from the SAM sites it heeds while they are still some way off...
        public float SamLast = 1f;        // ...and once it is about to be in their reach
        public float TurnGain = 2.2f;    // 1/s: turn rate asked per radian of nose error
        public float RollGain = 4.5f;    // 1/s: roll rate asked per radian of bank error
        public float PullRolling = 0.25f; // share of the pull kept while the wings are still rolling the wrong way

        // Maneuvers (Maneuvers.cs). Off: we are behind them, Even: neither is, Def: they are behind us.
        public float ManRange = 0f;   // m: inside this they are flown
        public float OffAt = 0.35f, DefAt = 0.35f; // how far ahead in angles (their nose off us less ours off them, over 180 deg) either is
        // How deep a pull: share of the normal pull's lift, 1 all of it. Easing keeps energy.
        public float PullOff = 1f, PullEven = 1f, PullDef = 1f;
        // Speed held, x best turn speed (0: as before), and the burner under BurnAt x that.
        public float SpeedOff = 0f, SpeedEven = 0f, SpeedDef = 0f;
        public float BurnAt = 0.905f;
        // The vertical: how much the turn is tilted up (yo-yo high) or down (low), and more of it for each share of speed over the best turn's.
        public float UpOff = 0f, UpEven = 0f, UpDef = 0f, UpFastOff = 0f, UpFastEven = 0f, UpFastDef = 0f;
        // Pursuit: s along their path the aim point is moved, ahead (lead) or behind (lag), while the gun isn't near.
        public float PursueOff = 0f, PursueEven = 0f, PursueDef = 0f;
        public float ManShot = 25f;      // deg: the lead this near the nose, none of the above: shoot
        // Guns defence: their gun this near its lead on us (deg), inside this range: roll the lift this far round and pull, for so long.
        public float GunsDCone = 0f, GunsDRange = 900f, GunsDRoll = 90f, GunsDHold = 0.6f, GunsDPress = 10f;
        // In teams, the gun of an enemy we are not fighting: its nose within SideCone deg of its lead on us and SideRange m (0: off) no more than SideTime s off at the speed it
        // closes: break into it, the lift rolled SideRoll deg out of that plane, for SideHold s, limiter off if SideOver. Not with our own gun within SidePress deg.
        public float SideRange = 0f, SideCone = 12f, SideTime = 1f, SideRoll = 30f, SideHold = 1f, SidePress = 4f, SideOver = 1f, SideSpeed = 1f;
        public float GunsDPlan = 0f;     // 1: it comes before the look ahead too, not only when the rules fly
        public float GunsDOver = 0f;     // and pulls with the limiter off, above this x best turn speed (0: never): a held turn moves too little in the time a burst takes
        // Extension: slower than this (x best turn speed) with their nose this far off us, unload to this g for the speed.
        public float UnloadBelow = 0f, UnloadNose = 110f, UnloadG = 2f, UnloadUntil = 0.9f, UnloadDown = 0.15f;
        // Scissors: they are behind and closing inside this range: slow to this share of their speed and turn into them.
        public float ScissorRange = 0f, ScissorSpeed = 0.7f;
        // The limiter off to bring the nose on: inside this lead angle (deg) and range, above this speed (x best turn speed).
        public float DeepCone = 0f, DeepRange = 1200f, DeepFloor = 0.5f;
        // The way in to a head-on pass: from PassFrom to PassTo m the enemy is held this far off the nose (deg, 0: not), so its gun has to track a crossing jet; PassUp tilts it up (or down).
        public float PassMin = 0f, PassClose = 200f; // wide only against one whose own nose is this far off us on the way in (deg; 0: against all whose nose is on us), closing this fast (m/s)
        public float PassVary = 0f;        // deg: each pass takes an angle up to this much either side of PassAngle, so that no enemy can be trained against the one pass; 0: always the same
        public float PassShare = 1f;       // the share of fights flown with the wide pass, straight in for the rest: 1: always wide (where PassAngle is set)
        public float PassAngle = 0f, PassFrom = 2500f, PassTo = 500f, PassUp = 0f, PassSpeed = 0f, PassFast = 0f; // PassFast: only when faster than this x best turn speed (1.4: the first pass alone); PassSpeed: x best turn speed on the way (0: as it was)
        public float Careful = 1f, CarefulTime = 120f; // the look ahead: x WThreat early in the match, back to WThreat from CarefulTime to twice that (s): careful for ever ends among the SAM sites
        public float HoldWay = 1f;       // 0: never keeps turning the way it goes round against the aim
        public float GunRange = 1100f;   // m: opens fire inside this
        // Where the gun is worth having. As they stand: the gun with the same damage at any range.
        public float SnapRange = 1100f;  // m: a snap shot in a break, and "a shot is near" (no running out of a stalemate), inside this
        public float ShotRange = 1300f;  // m: the lead near the nose inside this, it is all aiming (PlanShot)
        public float GunFar = 1300f, GunFade = 500f; // m: the look ahead counts a gun (ours and theirs) from GunFar, all of it GunFade nearer...
        public float GunClose = 0f;      // ...and this much more of it again at 500 ft (152 m), evenly from GunFar: 1.5 is damage by distance as it is
    }

    public sealed partial class BotNumbers
    {
        private static readonly Rows ForRate = Rows.Read(HardNumbers.Rate), ForRadius = Rows.Read(HardNumbers.Radius);

        /// <summary>The numbers a bot of this level flies by. Made anew for each bot, so the dev menu's changes count from the next one made.</summary>
        public static BotNumbers For(BotLevel level, AircraftType jet = AircraftType.RateJet, int seed = 0)
        {
            if (level != BotLevels.Hard) return new BotNumbers { Level = level, Of = level };
            var s = jet == AircraftType.RadiusJet ? ForRadius : ForRate;
            if (!s.Values.TryGetValue("MixRead", out float gain)) return All(Mixed(s, seed), level);
            var plain = Pick(s, k => k != "MixShare" && k != "MixRead" && !k.StartsWith("Mix.", StringComparison.Ordinal));
            var all = All(plain, level);
            all.Other = All(Both(plain, Under(s, "Mix.")), level); all.RunGain = gain;
            return all;
        }

        /// <summary>The other way to fight in 1v1 and what it takes to change to it (ReadRun.cs); null: there is one way only.</summary>
        public BotNumbers Other;
        public float RunGain;

        private static BotNumbers All(Rows s, BotLevel level)
        {
            var all = new BotNumbers { Level = level, Of = level, Gates = true };
            Own(s.Part(null)).Fill(all);
            all.ForDuel = new BotNumbers[4]; all.ForTeam = new BotNumbers[4];
            for (int i = 0; i < 4; i++)
            {
                var when = Both(When(s.Part(null)), When(s.Part(Pairings[i])));
                all.ForDuel[i] = With(s.Part(Pairings[i]), all, when);
                all.ForTeam[i] = With(s.Part("T" + Pairings[i]), all.ForDuel[i], when);
            }
            int[] theirs = { 0, 2, 1, 3 };
            for (int i = 0; i < 4; i++) foreach (var c in new[] { all.ForDuel[i], all.ForDuel[i].Tail, all.ForDuel[i].Ahead, all.ForDuel[i].Fast }) if (c != null && c.FoeSeat > 0f) c.Seat = c.Seated(all.ForDuel[theirs[i]]);
            return all;
        }

        private static readonly string[] Pairings = { "RR", "RX", "XR", "XX" };

        /// <summary>Two ways to fight in one set, so that nobody learns the one by heart: MixShare of the bots (by their seed) take the numbers under Mix. on top (Mix.XR.FireNear=0).</summary>
        private static Rows Mixed(Rows s, int seed)
        {
            if (!s.Values.TryGetValue("MixShare", out float share)) return s;
            bool mix = ((uint)seed * 2654435761u >> 8) % 1000u < share * 1000f;
            return Both(Pick(s, k => k != "MixShare" && !k.StartsWith("Mix.", StringComparison.Ordinal)), mix ? Under(s, "Mix.") : new Rows());
        }

        // Numbers for a situation: an enemy on the tail, us on theirs, and an enemy that kept its speed.
        private const string TailKey = "Tail.", AheadKey = "Ahead.";
        /// <summary>The other situations, each a field of that name (without the dot): a more particular set does not inherit these.</summary>
        private static readonly string[] Cases = { "Fast.", "Pin.", "Free.", "Low.", "Two.", "Bare.", "Open.", "Empty." };
        private static bool Situation(string k) => k.StartsWith(TailKey, StringComparison.Ordinal) || k.StartsWith(AheadKey, StringComparison.Ordinal);
        private static Rows Pick(Rows s, Func<string, bool> which, int cut = 0)
        {
            var a = new Rows();
            foreach (var (k, v) in s.Values) if (which(k)) a.Values[k[cut..]] = v;
            return a;
        }
        private static Rows Own(Rows s) => Pick(s, k => !Situation(k));
        /// <summary>The numbers for the tail and for the attack, which a more particular set inherits.</summary>
        private static Rows When(Rows s) => Pick(s, Situation);
        private static Rows Under(Rows s, string key) => Pick(s, k => k.StartsWith(key, StringComparison.Ordinal), key.Length);
        private static Rows Both(Rows under, Rows over)
        {
            var a = new Rows();
            foreach (var (k, v) in under.Values) a.Values[k] = v;
            foreach (var (k, v) in over.Values) a.Values[k] = v;
            return a;
        }
        private static BotNumbers With(Rows s, BotNumbers under, Rows when)
        {
            under = under.Copy(); under.Tail = under.Ahead = null;
            foreach (var k in Cases) typeof(BotNumbers).GetField(k[..^1])?.SetValue(under, null);
            when = Both(when, When(s));
            var c = Pick(s, k => !Situation(k) && !System.Array.Exists(Cases, x => k.StartsWith(x, StringComparison.Ordinal))).Fill(under);
            var plain = c.Copy();
            BotNumbers On(string key, Rows of) { var n = Under(of, key); return n.Values.Count > 0 ? n.Fill(plain.Copy()) : null; }
            c.Tail = On(TailKey, when); c.Ahead = On(AheadKey, when);
            foreach (var k in Cases) typeof(BotNumbers).GetField(k[..^1])?.SetValue(c, On(k, s));
            return c;
        }

        /// <summary>Numbers by name ("Radius.FireLock" reaches into a field).</summary>
        private sealed class Rows
        {
            public readonly System.Collections.Generic.SortedDictionary<string, float> Values = new System.Collections.Generic.SortedDictionary<string, float>(StringComparer.Ordinal);
            /// <summary>The numbers under this pairing's prefix (RR, RX, XR, XX; TRR and so on for matches of teams), without it; null: those with none.</summary>
            public Rows Part(string pairing)
            {
                var s = new Rows();
                foreach (var (k, v) in Values)
                {
                    int t = k[0] is 'T' or 'L' ? 1 : 0;
                    bool has = k.Length > 3 + t && k[2 + t] == '.' && k[t] is ('R' or 'X') && k[1 + t] is ('R' or 'X');
                    if (pairing == null ? !has : has && k.StartsWith(pairing + ".", StringComparison.Ordinal)) s.Values[has ? k[(3 + t)..] : k] = v;
                }
                return s;
            }

            public T Fill<T>(T cfg) where T : class
            {
                foreach (var (k, v) in Values)
                {
                    object at = cfg;
                    var parts = k.Split('.');
                    for (int i = 0; i < parts.Length; i++)
                    {
                        var f = at.GetType().GetField(parts[i]) ?? throw new ArgumentException($"{cfg.GetType()} has no number {k}");
                        if (i < parts.Length - 1) { at = f.GetValue(at); continue; }
                        var t = Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType;
                        f.SetValue(at, t == typeof(bool) ? v > 0.5f : t == typeof(int) ? (int)MathF.Round(v) : (object)v);
                    }
                }
                return cfg;
            }
            public static Rows Read(string text)
            {
                var s = new Rows();
                foreach (var line in text.Split('\n'))
                {
                    int at = line.IndexOf('=');
                    if (at > 0) s.Values[line[..at].Trim()] = float.Parse(line[(at + 1)..], System.Globalization.CultureInfo.InvariantCulture);
                }
                return s;
            }
        }
    }

    /// <summary>One jet's missile and defence numbers.</summary>
    public sealed class Arms
    {
        public Arms Copy() => (Arms)MemberwiseClone();
        // Shooting
        public float PointBlank = 0f;      // m: nearer than this any missile with a lock of PointLock goes, whatever the numbers below say: a second from the pass there is no time to answer it
        public float PointLock = 20f;
        public float PointNose = 180f;     // deg: only while their nose is this near us (45: nose to nose, which is what it is for; from behind it would throw the missiles away at a weak lock)
        public float Reserve = 4f;         // the last this many missiles are kept for the shots below; those before them go at LooseLock
        public float LooseLock = 35f;
        public float LooseAfter = 100000f; // s into the match: from then none is kept
        public float FireLock = 35f;       // lock a kept missile needs before it is worth firing
        public float FireFar = 20000f;     // m
        public float FireAspect = 180f;    // deg off their tail at most
        public float SureShare = 0f;       // fire only with more lock than this share of what their flares could take off on the way (0: don't ask)...
        public float SureReact = 0.5f;     // ...from this long after the launch (s)
        public float DrawLock = 200f;      // or with this much lock anyway, to make them defend
        public float DrawNose = 0f;        // or with their nose this near to us (deg): defending, it can't shoot
        public int InFlight = 1;           // missiles in the air at one jet
        public float SalvoGap = 1f;        // s between them
        // An enemy short of flares, by the count of those it burned in sight of our team: with no more than DryAt left (0: never looked at) a missile goes at DryLock,
        // none kept back, and DryMore more of them may be in the air at it, ours and the team's. Until then the last DryKeep missiles stay on the wings.
        public float DryAt = 0f, DryLock = 60f, DryMore = 0f, DryKeep = 0f;
        // Flares
        public float FlareFirst = 2f, FlareMargin = 2.5f, FlareFar = 2778f;
        public float FlareSooner = 1.5f;   // x FlareMargin: the margins of generations up to 18 date from stronger flares
        public float FlareOver = 2f, FlareOverSpeed = 0.6f; // flaring, limiter off from this many s to impact, with this share of the best turn speed left
        public float FlareHold = 100000f;  // m: a missile farther than this that has stopped closing gets no more flares
        public float PreLock = 1000f, PreRange = 1200f, PreKeep = 4f; // before a launch: enemy's lock on us, its distance, pairs to keep burning
        public float PreHold = 0f;         // 1: a button held before a launch stays held through it (no first look needed to start), for the shot from 600 m nose to nose that is there in a second
        public float PreCone = 20f;        // deg: ...and for one with its nose this near us: its missiles see out to 35
        public float FlareClose = 0f;      // m: a missile from nearer than this gets flares at once: its first second, swinging round, it hardly closes and its time to impact reads far too long; 0: by the time alone
        public float PreAny = 0f;          // 1: before a launch it minds every enemy near with its nose on us, not only the one it fights
        public float PreNose = 180f;       // deg: before a launch, only for an enemy this near our own nose: nose to nose the missile is there in a second, from behind there is time
        public float AlertLock = 1000f;    // with this much lock on us (the bar on the HUD) the pilot is watching for the launch, never looking away
        // Turning
        public float BreakTime = 8f, BreakRange = 4000f, DefendTime = 3f;
        public float FightOn = 0f;         // fight on while our flares can take off this many times the missile's lock (0: always break)
        public float FightOnSam = -1f;     // the same for a missile from a SAM site, whose lock grows with each one it sends (below 0: as FightOn)
        public float BreakSpeed = 0.9f;    // x the best turn speed
        public float BreakNose = 0f, LateTime = 1.3f, LateNose = 0.7f, BreakUp = -0.12f;
        public float QuickTime = 0f;       // s to impact: from here it pulls the way its wings lie, with no roll first
        public float SnapCone = 2f;        // deg: the gun, when the break swings across them
        // Before a launch (BotBrain.EarlyBreak): lock on us (0: never) and range (m) from which the break begins; EarlyInto 1: into the enemy, -1: the way the wings lie
        public float EarlyLock = 0f, EarlyRange = 1100f, EarlyInto = 1f, EarlyUp = 0f, EarlyOver = 0f, EarlyGive = 8f;
        // Heat
        public float ColdMerge = 0f, ColdMergeSpeed = 1.2f; // m: nose to nose inside this, the burner stays off while faster than this x the best turn speed (0: never): 20 s of it is 3 x the lock, and the missile from 500 m in the first pass can't be answered
        public float ColdRange = 9000f, ColdCone = 20f, ColdLock = 1000f;
        public float ColdAll = 0f;         // deg: cold by the lock rule since 2027-01-02, from any side: for an enemy within ColdRange with us in ColdCone of its nose, while the two noses are this much short of or past the 135 deg from which nothing builds; 0: only for one behind us
    }
}
