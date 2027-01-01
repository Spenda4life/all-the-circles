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
        public float TailMoves = 0f;     // the look ahead also thinks of barrel rolls and a spiral at idle, while their nose is this much nearer us than ours them (0 never, 0.6: s under -0.4, 2 always)
        public float TailSpin = 55f;     // deg: how far ahead of the wings a barrel roll pulls: more is a quicker, tighter roll
        public BotNumbers Copy() { var c = (BotNumbers)MemberwiseClone(); c.Rate = Rate.Copy(); c.Radius = Radius.Copy(); c.Level = new BotLevel { Name = Level.Name, Reaction = Level.Reaction, Skill = Level.Skill, GunCone = Level.GunCone, GunDelay = Level.GunDelay, AimAhead = Level.AimAhead, PressOn = Level.PressOn, Wobble = Level.Wobble, MaxG = Level.MaxG, LimiterOff = Level.LimiterOff, MissileThink = Level.MissileThink, LooksAway = Level.LooksAway, FlareChance = Level.FlareChance, DefendsEarly = Level.DefendsEarly }; return c; }
        /// <summary>How good a pilot; the evolved numbers may set parts of it for one pairing.</summary>
        public BotLevel Level = BotLevels.All[BotLevels.Default];
        /// <summary>The level these were made for.</summary>
        public BotLevel Of;

        public Arms Rate = new Arms(), Radius = new Arms();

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
        // Turning back: chased this long (s; 0: never) with the range hardly changing and this much energy on them (m of height), between
        // these ranges and at this speed (x best turn speed) or more: one committed hard turn into them, tilted up by BackUp, until the nose is within BackNose deg.
        public float BackAfter = 0f, BackEnergy = 1000f, BackNear = 1200f, BackFar = 6000f, BackSpeed = 0.8f, BackUp = 0.3f, BackNose = 45f, BackOver = 0f;
        // Which way round, for the fight past the few seconds looked ahead, while the nose is well off them:
        public float WStay = 0f;          // for the moves that keep the turn going the way it goes (a reversal costs speed and sight)
        public float WCircle = 0f;        // for turning the same way round as they do, two circles (below 0: the other way, one circle)
        public float GroundLead = 0f, GroundMiss = 60f; // s, m: pull up when flying on this long would leave no pull-up that clears the ground by this much; 0 s: the old margins (MinClearance)
        public float PlanReserve = 0f;    // m: a look ahead that ends with less than this in height over the ground and speed together counts against the move (slow and low it can't climb over the next slope); 0: off
        public float PlanFloor = 300f;    // m: a look ahead that comes nearer the ground than this counts against the move
        public float FoeThinks = 1f;      // how much the enemy flying its own best move counts beside its other two answers; 0: not thought of
        public float PlanKeep = 0.02f;    // what staying with a move is worth
        public float PlanNear = 1500f;    // m: angles count half this far away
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
        // Extension: slower than this (x best turn speed) with their nose this far off us, unload to this g for the speed.
        public float UnloadBelow = 0f, UnloadNose = 110f, UnloadG = 2f, UnloadUntil = 0.9f, UnloadDown = 0.15f;
        // Scissors: they are behind and closing inside this range: slow to this share of their speed and turn into them.
        public float ScissorRange = 0f, ScissorSpeed = 0.7f;
        // The limiter off to bring the nose on: inside this lead angle (deg) and range, above this speed (x best turn speed).
        public float DeepCone = 0f, DeepRange = 1200f, DeepFloor = 0.5f;
        // The way in to a head-on pass: from PassFrom to PassTo m the enemy is held this far off the nose (deg, 0: not), so its gun has to track a crossing jet; PassUp tilts it up (or down).
        public float PassMin = 0f, PassClose = 200f; // wide only against one whose own nose is this far off us on the way in (deg; 0: against all whose nose is on us), closing this fast (m/s)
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
        private static readonly string[] Pairings = { "RR", "RX", "XR", "XX" };
        private static readonly (string Name, float Value)[] Evolved = Read(HardNumbers.Text);

        /// <summary>The numbers a bot of this level flies by. Made anew for each bot, so the dev menu's changes count from the next one made.</summary>
        public static BotNumbers For(BotLevel level)
        {
            var all = new BotNumbers { Level = level, Of = level };
            if (level != BotLevels.Hard) return all;
            all.Set(null);
            if (Environment.GetEnvironmentVariable("LOW_WAY") == "1") all.OwnHighVRate = 0f;
            all.ForDuel = new BotNumbers[4]; all.ForTeam = new BotNumbers[4];
            for (int i = 0; i < 4; i++)
            {
                string own = Pairings[i];
                (all.ForDuel[i] = all.Copy()).Set(own);
                (all.ForTeam[i] = all.ForDuel[i].Copy()).Set("T" + own);
                all.ForDuel[i].Tail = all.ForDuel[i].With(OnTail, own);
                all.ForTeam[i].Tail = all.ForTeam[i].With(OnTail, own, "T" + own);
                all.ForDuel[i].Fast = all.ForDuel[i].With(FastFoe, own);
                all.ForTeam[i].Fast = all.ForTeam[i].With(FastFoe, "T" + own);
            }
            return all;
        }

        private static (string, float)[] Read(string text)
        {
            var rows = new System.Collections.Generic.List<(string, float)>();
            foreach (var line in text.Split('\n'))
            {
                int at = line.IndexOf('=');
                if (at > 0) rows.Add((line[..at].Trim(), float.Parse(line[(at + 1)..], System.Globalization.CultureInfo.InvariantCulture)));
            }
            return rows.ToArray();
        }

        private const string OnTail = "Tail.", FastFoe = "Fast.";
        /// <summary>This set with the numbers for this case (<see cref="OnTail"/>, <see cref="FastFoe"/>) under these prefixes on top; null: there are none.</summary>
        private BotNumbers With(string which, params string[] prefixes)
        {
            var t = Copy(); t.Tail = null; bool any = false;
            foreach (var p in prefixes) any |= t.Set(p, which);
            return any ? t : null;
        }

        /// <summary>Sets the evolved numbers under this prefix (null: those with none), or those of them for one case; false: there are none.</summary>
        private bool Set(string prefix, string which = null)
        {
            bool any = false;
            foreach (var (name, value) in Evolved)
            {
                int dot = name.IndexOf('.');
                string own = dot > 0 && (Array.IndexOf(Pairings, name[..dot]) >= 0 || name[0] == 'T' && Array.IndexOf(Pairings, name[1..dot]) >= 0) ? name[..dot] : null;
                if (own != prefix) continue;
                string rest = own == null ? name : name[(dot + 1)..];
                string of = rest.StartsWith(OnTail, StringComparison.Ordinal) ? OnTail : rest.StartsWith(FastFoe, StringComparison.Ordinal) ? FastFoe : null;
                if (of != which) continue;
                any = true;
                object at = this;
                var parts = (of == null ? rest : rest[of.Length..]).Split('.');
                for (int i = 0; i < parts.Length; i++)
                {
                    var f = at.GetType().GetField(parts[i]) ?? throw new ArgumentException($"no bot number {name}");
                    if (i < parts.Length - 1) { at = f.GetValue(at); continue; }
                    var t = Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType;
                    f.SetValue(at, t == typeof(bool) ? value > 0.5f : t == typeof(int) ? (int)MathF.Round(value) : (object)value);
                }
            }
            return any;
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
        // Flares
        public float FlareFirst = 2f, FlareMargin = 2.5f, FlareFar = 2778f;
        public float FlareSooner = 1.5f;   // x FlareMargin: the margins of generations up to 18 date from stronger flares
        public float FlareOver = 2f, FlareOverSpeed = 0.6f; // flaring, limiter off from this many s to impact, with this share of the best turn speed left
        public float FlareHold = 100000f;  // m: a missile farther than this that has stopped closing gets no more flares
        public float PreLock = 1000f, PreRange = 1200f, PreKeep = 4f; // before a launch: enemy's lock on us, its distance, pairs to keep burning
        public float AlertLock = 1000f;    // with this much lock on us (the bar on the HUD) the pilot is watching for the launch, never looking away
        // Turning
        public float BreakTime = 8f, BreakRange = 4000f, DefendTime = 3f;
        public float FightOn = 0f;         // fight on while our flares can take off this many times the missile's lock (0: always break)
        public float FightOnSam = -1f;     // the same for a missile from a SAM site, whose lock grows with each one it sends (below 0: as FightOn)
        public float BreakSpeed = 0.9f;    // x the best turn speed
        public float BreakNose = 0f, LateTime = 1.3f, LateNose = 0.7f, BreakUp = -0.12f;
        public float QuickTime = 0f;       // s to impact: from here it pulls the way its wings lie, with no roll first
        public float SnapCone = 2f;        // deg: the gun, when the break swings across them
        // Heat
        public float ColdRange = 9000f, ColdCone = 20f, ColdLock = 1000f;
    }
}
