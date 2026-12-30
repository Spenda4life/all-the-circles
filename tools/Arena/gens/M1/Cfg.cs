using System;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.M1
{
    /// <summary>This generation's numbers: one set for each bot. <see cref="Now"/> is the set of the bot that is thinking.</summary>
    public sealed class Cfg
    {
        [ThreadStatic] public static Cfg Now;

        /// <summary>
        /// A pilot's numbers for each fight: our jet, then theirs (RX: the rate jet against the radius jet). In a settings file
        /// "RX.BotPatience" is one fight's, "Rate.BotPatience" both of our rate jet's, "Radius.…" the radius jet's, bare: all four.
        /// Only the root has them; its own numbers are never flown.
        /// </summary>
        public Cfg RR, RX, XR, XX;
        public Cfg() : this(true) { }
        private Cfg(bool root) { if (root) { RR = new Cfg(false); RX = new Cfg(false); XR = new Cfg(false); XX = new Cfg(false); } }
        public Cfg For(AircraftType mine, AircraftType theirs) => mine == AircraftType.RadiusJet ? theirs == AircraftType.RadiusJet ? XX : XR : theirs == AircraftType.RadiusJet ? RX : RR;
        /// <summary>The Hard bot of the day it was frozen.</summary>
        public BotLevel Level = new BotLevel { Name = "Hard", Skill = 1f, GunCone = 3f, AimAhead = 0.6f, PressOn = 15f, DefendsEarly = true };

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

        // The autopilot's hands
        public float TurnGain = 2.2f;    // 1/s: turn rate asked per radian of nose error
        public float RollGain = 4.5f;    // 1/s: roll rate asked per radian of bank error
        public float PullRolling = 0.25f; // share of the pull kept while the wings are still rolling the wrong way

        // Maneuvers (Maneuvers.cs). Off: we are behind them, Even: neither is, Def: they are behind us.
        public float ManRange = 3500f;   // m: inside this they are flown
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
        // The limiter off to bring the nose on: inside this lead angle (deg) and range, above this speed (x best), to this share of the way to the critical angle.
        public float DeepCone = 0f, DeepRange = 1200f, DeepFloor = 0.5f, DeepShare = 0.7f;
        public float HoldWay = 1f;       // 0: never keeps turning the way it goes round against the aim
        public float GunRange = 1100f;   // m: opens fire inside this
    }

    public static class Entry
    {
        private static readonly string[] Fights = { "RR", "RX", "XR", "XX" };

        public static AllTheCircles.Arena.IBot Make(int seed, AllTheCircles.Arena.Settings s)
        {
            // The widest first, so a number for one fight wins over one for the jet, and that over one for all.
            var all = new AllTheCircles.Arena.Settings();
            for (int pass = 0; pass < 3; pass++)
                foreach (var (k, v) in s.Values)
                {
                    int dot = k.IndexOf('.');
                    string head = dot < 0 ? "" : k[..dot], rest = k[(dot + 1)..];
                    int kind = Array.IndexOf(Fights, head) >= 0 ? 2 : head is "Rate" or "Radius" ? 1 : 0;
                    if (kind != pass) continue;
                    if (kind == 2) all.Values[k] = v;
                    else foreach (var f in Fights)
                        if (kind == 0) all.Values[f + "." + k] = v;
                        else if (f[0] == (head == "Rate" ? 'R' : 'X')) all.Values[f + "." + rest] = v;
                }
            return new BotBrain(seed, all.Fill(new Cfg()));
        }
    }
}
