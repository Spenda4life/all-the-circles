using System;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.D1
{
    /// <summary>This generation's numbers: one set for each bot. <see cref="Now"/> is the set of the bot that is thinking.</summary>
    public sealed class Cfg
    {
        [ThreadStatic] public static Cfg Now;
        /// <summary>The Hard bot of the day it was frozen.</summary>
        public BotLevel Level = new BotLevel { Name = "Hard", Skill = 1f, GunCone = 3f, AimAhead = 0.6f, PressOn = 15f, DefendsEarly = true };

        public Arms Rate = new Arms(), Radius = new Arms();

        public float MergeRange = 8000f;
        public float BotAvoidTime = 1.5f;
        public float BotAvoidMiss = 40f;
        public float MinClearance = 350f;
        public float SlowUnloadShare = 0.6f;
        public float SlowUnloadHeight = 1500f;
        public float SlowUnloadAlpha = 0.5f;
        public float SlowEscapeShare = 0.6f;
        public float SlowEscapeSpeed = 90f;
        public float SlowEscapeRange = 1000f;
        public float SlowLevelShare = 0.55f;
        public float BotShotSlow = 0.4f;
        public float BotShotSlowCone = 15f;
        public float BotShotSlowRange = 1600f;
        public float RoomTime = 6f;
        public float SlowClimbShare = 0.4f;
        public float SlowClimb = 0.6f;
        public float SlowSink = 0.25f;
        public float SlowPowerHeight = 500f;
        public float BotPatience = 25f;
        public float BotDefendTime = 3f;
        public float BotBreakTime = 8f;
        public float BotBreakRange = 4000f;
        public float ExtendRange = 4000f;
        public float ExtendTime = 30f;
        public float BotLagRange = 1500f;
        public float BotLagClosure = 40f;
        public float BotLagTime = 0.8f;
        public float BotLagTurnG = 3f;
        public float BotExtendAngle = 150f;
        public float BotExtendWait = 1.5f;
        public float BotExtendRunAngle = 180f;
        public float BotExtendPitch = 0f;
        public float BotExtendDryRange = 0f;
        public float BotExtendG = 4f;
        public float BotExtendRunRange = 4000f;
        public float BotDeepFloor = 0.6f;
        public float BotSlowShare = 0.85f;
        public float BotPullDepth = 0f;
        public bool BotMatchupRate = true;
        public float BotRateFloor = 0.85f;
        public float BotRateResume = 1.05f;
        public float BotPunishSlow = 0.6f;
        public float BotPunishCone = 30f;
        public float BotPunishClimb = 0.3f;
        public float BotNoHeadOn = 0f;
        public float BotCircleRelease = 90f;
        public float BotCircleRange = 3000f;
        public float BotManageSpeed = 1.07f;
        public float BotSellOutTime = 4f;
        public float BotSellOutRange = 2500f;
        public float BotNoseLow = 0.25f;
        public float BotVerticalFloor = 1500f;
        public float BotShotCone = 30f;
        public float BotAimAhead = 0.9f;
        public float BotJinkRange = 1800f;
        public float BotJinkHold = 0.5f;
        public float BotJinkCone = 3f;
        public float BotNearShot = 10f;
        public float BotRemergeAngle = 90f;
        public float BotRemergeRange = 3000f;
        public float BotEdge = 0.02f;
        public float BotSlashEdge = 0.07f;
        public float BotSlashPass = 1000f;
        public float BotSlashAngle = 90f;
        public float BotSlashRunAngle = 120f;
        public float BotSlashTally = 8f;
        public float BotSlashRunMin = 2f;
        public float BotSlashSpeed = 2f;
        public float BotSlashClimb = 0.6f;
        public float BotCircleSettle = 1.5f;
        public float BotCircleHold = 45f;
        public float BotCircleSense = 2f;
        public float BotCircleSure = 0.3f;
        public float BotCircleAgain = 4f;
        public float BotCircleSwitch = 1f;
        public float BotCircleSwitchNose = 70f;
        public float BotLeadTurnOff = 45f;
        public float BotRateLeadTurn = 1.5f;
        public float BotTightLeadTurn = 3f;
        public float BotRateArrive = 1.5f;
        public float BotTightArrive = 1.8f;
        public float BotRateHold = 1.6f;
        public float BotRateEase = 0.75f;
        public float BotRateZoom = 0.8f;
        public float BotTrapRange = 600f;
        public float BotTrapTime = 0.5f;
        public float BotTrapRun = 4f;
        public float BotTrapClimb = 0.8f;
        public float BotBurnerOff = 20f;
        public float BotBurnerOffRange = 9000f;
        public float BotLimiterOff = 8f;
        public float BotLimiterFloor = 1.02f;
        public float BotFieldSpeed = 250f;
        public float BotFieldEscortSpeed = 300f;
        public float BotFieldFlank = 6000f;
        public float BotFieldHeight = 1000f;
        public float BotFieldBombError = 60f;
        public float BotFieldBombDive = 1200f;
        public float BotFieldDive = 2600f;
        public float BotFieldClearance = 120f;
        public float BotFieldTurnBack = 4000f;
        public float BotFieldThreat = 1250f;
        public float BotFieldThreatAngle = 60f;
        public float BotFieldFight = 60f;
        public float BotFieldJoin = 6000f;
        public float BotFieldLeash = 18000f;
        public float BotFieldLook = 25000f;
        public float BotFieldNotMine = 3f;
        public float BotFieldGunFight = 900f;
        public float BotFieldMemory = 30f;
        public float BotFieldLookout = 3000f;
        public float BotFieldAlarm = 20f;
        public float BotFieldPostHeight = 2500f;
        public float SilentUntil = 10000f;
        public float BotAdvanceLow = 1500f;
        public float BotAdvanceMid = 4000f;
        public float BotAdvanceHigh = 9000f;
    }

    /// <summary>One jet's missile and defence numbers. As they stand: Gen1's.</summary>
    public sealed class Arms
    {
        // Shooting
        public float FireLock = 35f;       // lock a missile needs before it is worth firing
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
        public float PreLock = 1000f, PreRange = 1200f, PreEvery = 0.5f; // before a launch: enemy's lock on us, its distance, s between pairs
        public float AlertLock = 1000f;    // with this much lock on us (the bar on the HUD) the pilot is watching for the launch, never looking away
        // Turning
        public float BreakTime = 8f, BreakRange = 4000f, DefendTime = 3f;
        public float FightOn = 0f;         // fight on while our flares can take off this many times the missile's lock (0: always break)
        public float BreakSpeed = 0.9f;    // x the best turn speed
        public float BreakNose = 0f, LateTime = 1.3f, LateNose = 0.7f, BreakUp = -0.12f;
        public float SnapCone = 2f;        // deg: the gun, when the break swings across them
        // Heat
        public float ColdRange = 9000f, ColdCone = 20f, ColdLock = 1000f;
    }

    public static class Entry
    {
        public static AllTheCircles.Arena.IBot Make(int seed, AllTheCircles.Arena.Settings s) => new BotBrain(seed, s.Fill(new Cfg()));
    }
}
