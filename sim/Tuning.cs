using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Sim
{
    /// <summary>One number the dev menu can change while the game runs.</summary>
    public sealed class Tunable
    {
        /// <summary>What saved files, replays and online play know it by, so it stays when a slider moves to another page.</summary>
        public string Key;
        public string Label, Page;
        public float Min, Max, Step, Default;
        public Func<float> Get;
        public Action<float> Apply;
        /// <summary>Owned by this machine's game layer (the camera): never sent to other players online.</summary>
        public bool Local;

        /// <summary>How the dev menu writes the value, when the bare number doesn't say enough.</summary>
        public Func<float, string> Reads = Tuning.Format;

        public bool Changed => Math.Abs(Get() - Default) > Step * 0.01f;

        /// <summary>Snaps to whole steps, counted from the default so the default is always reachable.</summary>
        public void Set(float v) => Apply(At(StepsOf(v)));

        /// <summary><paramref name="v"/> as whole steps from the default: what goes to a friend's PC (MatchStart), and exact there.</summary>
        public int StepsOf(float v) => (int)Math.Clamp(MathF.Round((v - Default) / Step), -1e6f, 1e6f);
        /// <summary><paramref name="n"/> steps from the default, the same float on every PC.</summary>
        public float At(int n) => n == 0 ? Default : Math.Clamp(Default + n * Step, Min, Max);
    }

    /// <summary>
    /// Everything the dev menu can tweak. Only values that differ from the code's defaults are saved,
    /// so changing a default in code still takes effect for anyone who hasn't overridden it.
    /// </summary>
    public static class Tuning
    {
        public static readonly List<Tunable> All = new List<Tunable>();
        public static readonly List<string> Pages = new List<string>();
        /// <summary>The dev menu's tab for everything that is not one jet's own. The other tabs are the jets, by name.</summary>
        public const string GameplayTab = "Gameplay";

        static Tuning()
        {
            foreach (var jet in AircraftDefs.All) AddJet(jet);
            var m = WeaponDefs.Missile;
            Add("Missile", "Motor thrust (kN)", 2, 40, 0.5f, () => m.Thrust / 1000f, v => m.Thrust = v * 1000f);
            Add("Missile", "Motor burn time (s)", 1, 20, 0.5f, () => m.BurnTime, v => m.BurnTime = v);
            Add("Missile", "Drag area (cm2)", 20, 400, 5, () => m.DragArea * 1e4f, v => m.DragArea = v * 1e-4f);
            Add("Missile", "Fin lift area (m2 x100)", 1, 60, 0.5f, () => m.LiftArea * 100f, v => m.LiftArea = v / 100f);
            Add("Missile", "Max turn (g)", 5, 80, 1, () => m.MaxG, v => m.MaxG = v);
            Add("Missile", "Guidance gain", 2, 6, 0.25f, () => m.NavConstant, v => m.NavConstant = v);
            Add("Missile", "Fuse radius (m)", 2, 40, 1, () => m.FuseRadius, v => m.FuseRadius = v);
            Add("Missile", "Blast radius (m)", 5, 60, 1, () => m.BlastRadius, v => m.BlastRadius = v);
            Add("Missile", "Damage", 10, 300, 5, () => m.Damage, v => m.Damage = v);
            Add("Missile", "Carried", 0, 12, 1, () => AircraftDefs.RateJet.Missiles, v => { foreach (var j in Jets()) j.Missiles = (int)MathF.Round(v); });
            Add("Missile", "Time between shots (s)", 0.1f, 10, 0.1f, () => SimConfig.MissileLaunchCooldown, v => SimConfig.MissileLaunchCooldown = v);

            // The lock's main levers only: every shared value costs a byte or two of the lobby packet (OnlineTests).
            var k = WeaponDefs.Lock;
            Add("Lock", "Build: astern, on the nose, cold (/s)", 1, 100, 1, () => k.Build, v => k.Build = v);
            Add("Lock", "Aspect: head-on (share)", 0, 1, 0.05f, () => k.Nose, v => k.Nose = v);
            Add("Lock", "Aspect curve (1 even, more: rear)", 1, 6, 0.5f, () => k.AspectCurve, v => k.AspectCurve = v);
            Add("Lock", "Boresight: cone (deg)", 2, 60, 1, () => k.Cone, v => k.Cone = v);
            Add("Lock", "Boresight: at the edge (share)", 0, 1, 0.05f, () => k.Edge, v => k.Edge = v);
            Add("Lock", "Heat: the most (x the rate)", 1, 5, 0.1f, () => k.MaxHeat, v => k.MaxHeat = v);
            Add("Lock", "Heat: build on the burner (/s)", 0, 1, 0.01f, () => k.HeatBuild, v => k.HeatBuild = v);
            Add("Lock", "Heat: cool once off (/s)", 0, 1, 0.01f, () => k.HeatCool, v => k.HeatCool = v);
            Add("Lock", "Tone at", 1, 150, 1, () => k.Tone, v => k.Tone = v);
            Add("Lock", "In flight: added by heat (/s per point)", 0, 60, 1, () => k.HeatFeed, v => k.HeatFeed = v);
            Add("Lock", "In flight: most a turn takes (/s)", 0, 300, 5, () => k.PullDrain, v => k.PullDrain = v);
            Add("Lock", "In flight: the missile's g that takes it", 5, 60, 1, () => k.PullG, v => k.PullG = v);
            Add("Lock", "In flight: most it can count, x your own g", 0.5f, 10, 0.25f, () => k.PullShare, v => k.PullShare = v);
            Add("Lock", "Flare chunk (a pair, up close)", 0, 20, 0.25f, () => k.FlareChunk, v => k.FlareChunk = v);
            Add("Lock", "Flares: each pair x the last", 1, 1.4f, 0.01f, () => k.FlareBurst, v => k.FlareBurst = v);
            Add("Lock", "Flares: full strength inside (NM)", 0, 2, 0.05f, () => k.FlareFull / 1852f, v => k.FlareFull = v * 1852f);
            Add("Lock", "Flares: nothing from (NM)", 0.1f, 5, 0.05f, () => k.FlareNone / 1852f, v => k.FlareNone = v * 1852f);

            // What a jet carries, the same for both: read from the rate jet, set on every jet.
            var d = AircraftDefs.RateJet;
            var fl = WeaponDefs.Flare;
            Add("Flares", "Carried", 0, 240, 2, () => d.Flares, v => { foreach (var j in Jets()) j.Flares = (int)MathF.Round(v); });
            Add("Flares", "Burn time (s)", 0.5f, 8, 0.25f, () => fl.BurnTime, v => fl.BurnTime = v);
            Add("Flares", "Ejection speed (m/s)", 0, 80, 1, () => fl.Eject, v => fl.Eject = v);
            Add("Flares", "Drag (x0.001)", 1, 100, 1, () => fl.Drag * 1000f, v => fl.Drag = v / 1000f);
            Add("Flares", "Seconds between pairs", 0.05f, 2, 0.05f, () => fl.Interval, v => fl.Interval = v);
            Add("Flares", "Bots: start at seconds to impact", 0.5f, 6, 0.1f, () => fl.BotFirst, v => fl.BotFirst = v);
            Add("Flares", "Bots: stop at seconds to impact", 0, 2, 0.1f, () => fl.BotLast, v => fl.BotLast = v);
            Add("Flares", "Hard bots: start early by (x the lock to take off)", 0, 4, 0.1f, () => fl.BotMargin, v => fl.BotMargin = v);
            Add("Flares", "Hard bots: never early from beyond (NM)", 0, 5, 0.1f, () => fl.BotFarthest / 1852f, v => fl.BotFarthest = v * 1852f);

            var g = WeaponDefs.Gun;
            Add("Gun", "Damage per hit up close", 1, 100, 0.25f, () => g.Damage, v => g.Damage = v);
            Add("Gun", "Damage per hit at its reach", 0, 100, 0.25f, () => g.DamageFar, v => g.DamageFar = v);
            Add("Gun", "Close is inside (ft)", 100, 3000, 50, () => g.CloseRange / 0.3048f, v => g.CloseRange = v * 0.3048f);
            Add("Gun", "Reach: no damage beyond (ft)", 200, 6000, 50, () => g.FarRange / 0.3048f, v => g.FarRange = v * 0.3048f);
            Add("Gun", "Hit shape scale (1 = the jet's size)", 0.25f, 4, 0.05f, () => g.HitScale, v => g.HitScale = v);
            Add("Gun", "Spread (x0.001 rad, 0 = none)", 0, 20, 0.1f, () => g.SpreadRadians * 1e3f, v => g.SpreadRadians = v * 1e-3f);
            Add("Gun", "Rounds per second", 2, 100, 1, () => g.RoundsPerSecond, v => g.RoundsPerSecond = v);
            Add("Gun", "Muzzle speed (m/s)", 300, 2000, 50, () => g.MuzzleSpeed, v => g.MuzzleSpeed = v);
            Add("Gun", "Round drag (x0.0001)", 0, 20, 0.25f, () => g.Drag * 1e4f, v => g.Drag = v * 1e-4f);
            Add("Gun", "Round lifetime (s)", 0.3f, 4, 0.1f, () => g.Lifetime, v => g.Lifetime = v);
            Add("Gun", "Rounds in a match (0 = unlimited)", 0, 2000, 10, () => g.Rounds, v => g.Rounds = (int)MathF.Round(v));
            Add("Gun", "Seconds to overheat", 0.25f, 15, 0.25f, () => g.SecondsToOverheat, v => g.SecondsToOverheat = v);
            Add("Gun", "Seconds to cool", 0.5f, 15, 0.5f, () => g.SecondsToCool, v => g.SecondsToCool = v);

            Add("Gun", "Version (1 spread, 2 to 4 auto aim, 5 bigger target)", 0, GunDef.Versions.Length - 1, 1, () => g.Version, v => g.Version = (int)MathF.Round(v));
            Add("Gun", "Bigger target: x size up close", 1, 4, 0.1f, () => g.CloseHitScale, v => g.CloseHitScale = v);
            Add("Gun", "Spread grows: up close (x0.001 rad)", 0, 40, 0.5f, () => g.CloseSpread * 1e3f, v => g.CloseSpread = v * 1e-3f);
            Add("Gun", "Spread grows: x by its reach", 1, 10, 0.1f, () => g.SpreadGrowth, v => g.SpreadGrowth = v);
            Add("Gun", "Auto aim: strength (x)", 0.25f, 4, 0.25f, () => g.AimStrength, v => g.AimStrength = v);
            Add("Gun", "Auto aim: time to lock (x)", 0.25f, 4, 0.25f, () => g.AimSlow, v => g.AimSlow = v);
            Add("Gun", "Auto aim: fastest within (deg of dead astern)", 5, 180, 5, () => g.AimTail * SimMath.Rad2Deg, v => g.AimTail = v * SimMath.Deg2Rad);

            var af = GroundDefs.Airfield;
            Add("Airfield", "Health", 10, 1000, 10, () => af.Health, v => af.Health = v);
            Add("Airfield", "Damage per bomb", 1, 500, 1, () => af.BombDamage, v => af.BombDamage = v);
            Add("Airfield", "Damage per gun hit", 0.05f, 10, 0.05f, () => af.GunDamage, v => af.GunDamage = v);
            Add("Airfield", "Defenders start behind it (m)", 0, 20000, 500, () => af.DefenderDepth, v => af.DefenderDepth = v);
            Add("Airfield", "Attackers start this far out (m)", 5000, 45000, 20, () => af.AttackerDepth, v => af.AttackerDepth = v);

            Add("General", "Health", 20, 400, 10, () => d.Health, v => { foreach (var j in Jets()) j.Health = v; });
            Add("General", "Autopilot cruise speed (m/s)", 120, 350, 5, () => SimConfig.CruiseSpeed, v => SimConfig.CruiseSpeed = v);
            Add("General", "Start speed (m/s)", 120, 400, 5, () => SimConfig.SpawnSpeed, v => SimConfig.SpawnSpeed = v);
            Add("General", "Team start distance (m)", 4000, 50000, 1000, () => SimConfig.SpawnDepth * 2f, v => SimConfig.SpawnDepth = v / 2f);
            Add("General", "Mid-air hull scale (0 = off)", 0, 3, 0.1f, () => SimConfig.CollisionScale, v => SimConfig.CollisionScale = v);
            Add("Bots", "Hard bots: turn across a missile from (s)", 0, 20, 0.5f, () => SimConfig.BotBreakTime, v => SimConfig.BotBreakTime = v);
            Add("Bots", "Hard bots: turn across a missile nearer than (m)", 0, 10000, 100, () => SimConfig.BotBreakRange, v => SimConfig.BotBreakRange = v);
            Add("Bots", "Collision: look ahead (s)", 0, 5, 0.1f, () => SimConfig.BotAvoidTime, v => SimConfig.BotAvoidTime = v);
            Add("Bots", "Collision: pull if passing closer than (m)", 0, 200, 5, () => SimConfig.BotAvoidMiss, v => SimConfig.BotAvoidMiss = v);
            Add("General", "Merge range (m)", 1000, 15000, 500, () => SimConfig.MergeRange, v => SimConfig.MergeRange = v);
            Add("General", "Visual range (m)", 500, 15000, 250, () => SimConfig.VisualRange, v => SimConfig.VisualRange = v);
            Add("General", "Blind spot half-angle (deg)", 0, 90, 5, () => SimConfig.BlindHalfAngle, v => SimConfig.BlindHalfAngle = v);
            Add("General", "Blind spot starts at (m)", 0, 5000, 100, () => SimConfig.BlindRange, v => SimConfig.BlindRange = v);
            Add("General", "Radar range vs low jets (m)", 500, 40000, 500, () => SimConfig.LowRadarRange, v => SimConfig.LowRadarRange = v);
            Add("General", "Radar: low is under, over the ground (m)", 0, 3000, 5, () => SimConfig.RadarFloor, v => SimConfig.RadarFloor = v);
            Add("General", "Slow: unload below best turn speed x", 0, 1, 0.05f, () => SimConfig.SlowUnloadShare, v => SimConfig.SlowUnloadShare = v);
            Add("General", "Slow: unload under height (m)", 0, 6000, 100, () => SimConfig.SlowUnloadHeight, v => SimConfig.SlowUnloadHeight = v);
            Add("General", "Slow: unload to alpha limit x", 0.1f, 1, 0.05f, () => SimConfig.SlowUnloadAlpha, v => SimConfig.SlowUnloadAlpha = v);
            Add("General", "Slow: turn from high ground below best turn speed x", 0, 1, 0.05f, () => SimConfig.SlowEscapeShare, v => SimConfig.SlowEscapeShare = v);
            Add("General", "Slow: look for low ground to (m)", 500, 10000, 250, () => SimConfig.SlowEscapeRange, v => SimConfig.SlowEscapeRange = v);
            Add("General", "Low means under (m)", 0, 5000, 100, () => SimConfig.SweepFloor, v => SimConfig.SweepFloor = v);
            Add("General", "Ground radar first at (s)", 0, 60, 1, () => SimConfig.SweepFirst, v => SimConfig.SweepFirst = v);
            Add("General", "Ground radar every (s)", 2, 300, 1, () => SimConfig.SweepPeriod, v => SimConfig.SweepPeriod = v);
            Add("General", "Missile warning: motor seen to (m)", 0, 30000, 500, () => SimConfig.WarnMotorRange, v => SimConfig.WarnMotorRange = v);
            Add("General", "Missile warning: coasting seen to (m)", 0, 10000, 100, () => SimConfig.WarnVisualRange, v => SimConfig.WarnVisualRange = v);
            Add("General", "Ground radar: one return within (m)", 0, 500, 10, () => SimConfig.GroundRadarCell, v => SimConfig.GroundRadarCell = v);
            Add("General", "Jet radar: one return within (m)", 0, 500, 5, () => SimConfig.JetRadarCell, v => SimConfig.JetRadarCell = v);
            Add("General", "Radar range (m)", 2000, 40000, 500, () => SimConfig.RadarRange, v => SimConfig.RadarRange = v);
            Add("General", "Radar half-angle (deg)", 10, 180, 5, () => SimConfig.RadarHalfAngle, v => SimConfig.RadarHalfAngle = v);
            Add("General", "Radar warning, silent roles (1 = on)", 0, 1, 1, () => SimConfig.RadarWarning ? 1f : 0f, v => SimConfig.RadarWarning = v > 0.5f);
            Add("General", "Radar warning: heard to (m)", 2000, 60000, 1000, () => SimConfig.RadarWarningRange, v => SimConfig.RadarWarningRange = v);
            Add("General", "Silent roles: radar on inside (m)", 0, 40000, 500, () => SimConfig.SilentUntil, v => SimConfig.SilentUntil = v);

            // Turning-fight tactics (BotStyle.Tactics)
            Add("Bots", "Lag pursuit inside (m)", 0, 5000, 100, () => SimConfig.BotLagRange, v => SimConfig.BotLagRange = v);
            Add("Bots", "Lag pursuit above closure (m/s)", 0, 300, 5, () => SimConfig.BotLagClosure, v => SimConfig.BotLagClosure = v);
            Add("Bots", "Lag point behind target (s)", 0, 3, 0.1f, () => SimConfig.BotLagTime, v => SimConfig.BotLagTime = v);
            Add("Bots", "Lag only a target pulling (g)", 0, 9, 0.5f, () => SimConfig.BotLagTurnG, v => SimConfig.BotLagTurnG = v);
            Add("Bots", "Extend only with their nose off us by (deg)", 0, 180, 5, () => SimConfig.BotExtendAngle, v => SimConfig.BotExtendAngle = v);
            Add("Bots", "Or extend anyway after patience x", 1, 10, 0.25f, () => SimConfig.BotExtendWait, v => SimConfig.BotExtendWait = v);
            Add("Bots", "Extend: run with them off the nose by (deg)", 90, 180, 5, () => SimConfig.BotExtendRunAngle, v => SimConfig.BotExtendRunAngle = v);
            Add("Bots", "Extend: climb (+) or dive (-) as it runs (share)", -1, 2, 0.05f, () => SimConfig.BotExtendPitch, v => SimConfig.BotExtendPitch = v);
            Add("Bots", "Extend: dry power until this far (m)", 0, 8000, 250, () => SimConfig.BotExtendDryRange, v => SimConfig.BotExtendDryRange = v);
            Add("Bots", "Extend: pull no more than (g)", 1, 9, 0.5f, () => SimConfig.BotExtendG, v => SimConfig.BotExtendG = v);
            Add("Bots", "Extend: turn back in at (m)", 1000, 10000, 250, () => SimConfig.BotExtendRunRange, v => SimConfig.BotExtendRunRange = v);
            Add("Bots", "Nose low below best turn speed x", 0, 1, 0.05f, () => SimConfig.BotSlowShare, v => SimConfig.BotSlowShare = v);
            Add("Bots", "Managed pull: buffet onset 0, alpha limit 1", 0, 1, 0.05f, () => SimConfig.BotPullDepth, v => SimConfig.BotPullDepth = v);
            Add("Bots", "Managed turn holds best turn speed x", 0.3f, 1.5f, 0.01f, () => SimConfig.BotManageSpeed, v => SimConfig.BotManageSpeed = v);
            Add("Bots", "Sell out when the lead is this near (s)", 0, 20, 0.5f, () => SimConfig.BotSellOutTime, v => SimConfig.BotSellOutTime = v);
            Add("Bots", "Sell out only inside (m)", 0, 8000, 100, () => SimConfig.BotSellOutRange, v => SimConfig.BotSellOutRange = v);
            Add("Bots", "Nose low when slow (share)", 0, 1, 0.05f, () => SimConfig.BotNoseLow, v => SimConfig.BotNoseLow = v);
            Add("Bots", "Pull for the shot with the lead inside (deg)", 0, 180, 5, () => SimConfig.BotShotCone, v => SimConfig.BotShotCone = v);
            Add("Bots", "Nose low only above ground (m)", 0, 6000, 100, () => SimConfig.BotVerticalFloor, v => SimConfig.BotVerticalFloor = v);
            Add("Bots", "Aim ahead of a moving lead (s)", 0, 3, 0.05f, () => SimConfig.BotAimAhead, v => SimConfig.BotAimAhead = v);
            Add("Bots", "Jink a head-on gun inside (m)", 0, 3000, 50, () => SimConfig.BotJinkRange, v => SimConfig.BotJinkRange = v);
            Add("Bots", "Jink on after their gun is off (s)", 0, 3, 0.05f, () => SimConfig.BotJinkHold, v => SimConfig.BotJinkHold = v);
            Add("Bots", "Jink when their lead is inside (deg)", 0, 30, 0.5f, () => SimConfig.BotJinkCone, v => SimConfig.BotJinkCone = v);
            Add("Bots", "Not a stalemate with a lead inside (deg)", 0, 90, 1, () => SimConfig.BotNearShot, v => SimConfig.BotNearShot = v);
            Add("Bots", "Re-merge: their nose on us inside (deg)", 0, 180, 5, () => SimConfig.BotRemergeAngle, v => SimConfig.BotRemergeAngle = v);
            Add("Bots", "Re-merge inside (m)", 0, 8000, 100, () => SimConfig.BotRemergeRange, v => SimConfig.BotRemergeRange = v);
            Add("Bots", "Fly to the jet's edge beyond (share)", 0, 0.5f, 0.01f, () => SimConfig.BotEdge, v => SimConfig.BotEdge = v);
            Add("Bots", "Slash: pass made inside (m)", 0, 5000, 100, () => SimConfig.BotSlashPass, v => SimConfig.BotSlashPass = v);
            Add("Bots", "Slash: run with their nose off by (deg)", 0, 180, 5, () => SimConfig.BotSlashAngle, v => SimConfig.BotSlashAngle = v);
            Add("Bots", "Slash: run with them off the nose by (deg)", 90, 180, 5, () => SimConfig.BotSlashRunAngle, v => SimConfig.BotSlashRunAngle = v);
            Add("Bots", "Slash: keep the tally out of sight (s)", 0, 30, 1, () => SimConfig.BotSlashTally, v => SimConfig.BotSlashTally = v);
            Add("Bots", "Slash: turn back if not opening after (s)", 0, 30, 0.5f, () => SimConfig.BotSlashRunMin, v => SimConfig.BotSlashRunMin = v);
            Add("Bots", "Slash: fight speed x best turn", 1, 3, 0.05f, () => SimConfig.BotSlashSpeed, v => SimConfig.BotSlashSpeed = v);
            Add("Bots", "Slash: climb as it runs (share)", 0, 2, 0.05f, () => SimConfig.BotSlashClimb, v => SimConfig.BotSlashClimb = v);

            // SAM sites. Last, so the shared values before them keep their wire index.
            Add("General", "SAM sites: reach (NM)", 2, 12, 0.5f, () => SimConfig.SamReach / 1852f, v => SimConfig.SamReach = v * 1852f);
            Add("General", "SAM sites: overlap at most (%)", 0, 100, 5, () => SimConfig.SamOverlap * 100f, v => SimConfig.SamOverlap = v / 100f);
            string[] ring = { "past 25 NM", "15 to 25 NM", "10 to 15 NM" };
            for (int j = 0; j < ring.Length; j++)
            {
                int which = j;
                Add("General", $"SAM sites: {ring[which]}, first at (s)", 5, 1200, 5, () => SimConfig.SamFirst[which], v => SimConfig.SamFirst[which] = v);
                Add("General", $"SAM sites: {ring[which]}, then every (s)", 5, 600, 5, () => SimConfig.SamEvery[which], v => SimConfig.SamEvery[which] = v);
            }
            Add("General", "SAM sites: within 10 NM once nowhere else fits, every (s)", 5, 600, 5, () => SimConfig.SamEvery[3], v => SimConfig.SamEvery[3] = v);
            // Each jet's own circle, on that jet's tab. After the SAM sites for the same reason, and the main levers only: every shared value costs lobby bytes.
            Add("Bots", "Rate jet: arrive at x best turn", 1, 3, 0.05f, () => SimConfig.BotRateArrive, v => SimConfig.BotRateArrive = v, JetPage(AircraftDefs.RateJet, BotsPage));
            Add("Bots", "Rate jet: two-circle speed x best turn", 1, 3, 0.05f, () => SimConfig.BotRateHold, v => SimConfig.BotRateHold = v, JetPage(AircraftDefs.RateJet, BotsPage));
            Add("Bots", "Radius jet: arrive at x best turn", 1, 3, 0.05f, () => SimConfig.BotTightArrive, v => SimConfig.BotTightArrive = v, JetPage(AircraftDefs.RadiusJet, BotsPage));
            Add("Bots", "Radius jet: limiter off after the pass (s)", 0, 30, 1, () => SimConfig.BotLimiterOff, v => SimConfig.BotLimiterOff = v, JetPage(AircraftDefs.RadiusJet, BotsPage));
            Add("Bots", "No burner with an armed nose behind within (deg)", 0, 90, 5, () => SimConfig.BotBurnerOff, v => SimConfig.BotBurnerOff = v);
            // Attack and defend: the bots' two main levers (sim/BotAirfield.cs), and no more: the lobby packet has room for one more shared value (OnlineTests).
            Add("Airfield", "Carrier group arrives after (s)", 60, 1200, 10, () => af.Reinforcements, v => af.Reinforcements = v);
            Add("Airfield", "Bombs an attacker carries", 0, 8, 1, () => af.Bombs, v => af.Bombs = (int)MathF.Round(v));
            Add("Airfield", "Bots: a striker turns on a defender inside (m)", 0, 15000, 250, () => SimConfig.BotFieldThreat, v => SimConfig.BotFieldThreat = v);
            // Each jet's stability and control curves, last for the same reason.
            foreach (var jet in AircraftDefs.All) AddCurves(jet);
        }

        private static IEnumerable<AircraftDef> Jets()
        {
            foreach (var j in AircraftDefs.All) yield return j;
            yield return AircraftDefs.Base;
        }

        /// <summary>The dev menu page of a jet's own numbers of one kind: "Rate lift".</summary>
        public static string JetPage(AircraftDef jet, string kind) => jet.Name.Split(' ')[0] + " " + kind;

        /// <summary>The dev menu's tabs, in order: each jet, then gameplay.</summary>
        public static IEnumerable<string> Tabs()
        {
            foreach (var jet in AircraftDefs.All) yield return jet.Name;
            yield return GameplayTab;
        }

        /// <summary>The tab a page is on: the jet it belongs to, or gameplay.</summary>
        public static string TabOf(string page)
        {
            foreach (var jet in AircraftDefs.All) if (page.StartsWith(JetPage(jet, ""), StringComparison.Ordinal)) return jet.Name;
            return GameplayTab;
        }

        /// <summary>A page's name on its tab, where the jet's goes without saying: "Rate lift" is "Lift".</summary>
        public static string ShortName(string page)
        {
            foreach (var jet in AircraftDefs.All)
            {
                string own = JetPage(jet, "");
                if (page.StartsWith(own, StringComparison.Ordinal)) return char.ToUpperInvariant(page[own.Length]) + page.Substring(own.Length + 1);
            }
            return page;
        }

        /// <summary>One jet's every flight number, on its own pages: "Rate lift", "Rate drag"...</summary>
        private static void AddJet(AircraftDef def)
        {
            const float d = SimMath.Rad2Deg;
            var f = def.Frame;
            var c = def.Fbw;
            void On(string page, string label, float min, float max, float step, Func<float> get, Action<float> apply) => Add(JetPage(def, page), label, min, max, step, get, apply);

            const string lift = LiftPage;
            On(lift, "Lift slope, flow attached (CL per rad)", 1, 7, 0.05f, () => f.Lift.Slope, v => f.Lift.Slope = v);
            for (int i = 0; i < LiftCurve.PointAngles.Length; i++)
            {
                int k = i;
                On(lift, $"CL at {LiftCurve.PointAngles[k]:0} deg", 0, 3, 0.01f, () => f.Lift[k], v => f.Lift[k] = v);
            }
            On(lift, "CL of the separated wing (x sin 2 alpha)", 0, 1.2f, 0.01f, () => f.Lift.SeparatedLift, v => f.Lift.SeparatedLift = v);
            On(lift, "CLq: lift from pitch rate", -10, 40, 0.5f, () => f.CLq, v => f.CLq = v);
            On(lift, "CLde: lift from elevator (/rad)", -2, 2, 0.05f, () => f.CLde, v => f.CLde = v);
            On(lift, "Wing area (m2)", 15, 120, 0.2f, () => f.WingArea, v => f.WingArea = v);

            const string drag = "drag, thrust";
            On(drag, "CD0: clean drag (x0.001)", 5, 60, 0.5f, () => f.CD0 * 1000f, v => f.CD0 = v / 1000f);
            On(drag, "K: turning drag (x CL squared)", 0.02f, 0.6f, 0.001f, () => f.InducedDrag, v => f.InducedDrag = v);
            On(drag, "Sound barrier drag (x0.001)", 0, 80, 1, () => f.WaveDrag * 1000f, v => f.WaveDrag = v / 1000f);
            On(drag, "Drag from sideslip (/rad2)", 0, 3, 0.05f, () => f.CDb2, v => f.CDb2 = v);
            On(drag, "Drag of the separated wing (x sin2 alpha)", 0, 3, 0.05f, () => f.SeparatedDrag, v => f.SeparatedDrag = v);
            On(drag, "Speed brake (m2 of drag)", 0, 20, 0.5f, () => f.BrakeArea, v => f.BrakeArea = v);
            On(drag, "Mass without weapons (kg)", 3000, 25000, 100, () => f.EmptyMass, v => f.EmptyMass = v);
            On(drag, "Dry thrust (kN)", 10, 300, 0.2f, () => f.DryThrust / 1000f, v => f.DryThrust = v * 1000f);
            On(drag, "Burner thrust (kN)", 10, 500, 0.2f, () => f.BurnerThrust / 1000f, v => f.BurnerThrust = v * 1000f);
            On(drag, "Dry thrust standing still (share)", 0, 1, 0.02f, () => f.StaticDryShare, v => f.StaticDryShare = v);
            On(drag, "Burner's thrust standing still (share)", 0, 1, 0.02f, () => f.StaticBurnerShare, v => f.StaticBurnerShare = v);
            On(drag, "Full thrust from Mach", 0.3f, 2, 0.05f, () => f.RamMach, v => f.RamMach = v);
            On(drag, "Burner boost: climb and speed up", 0, 4, 0.05f, () => f.BurnerBoost, v => f.BurnerBoost = v);
            On(drag, "Burner boost fades from alpha (deg)", 0, 20, 0.5f, () => f.BoostFadeAlpha * d, v => f.BoostFadeAlpha = v / d);
            On(drag, "Engine spool time (s)", 0.1f, 6, 0.1f, () => f.SpoolTime, v => f.SpoolTime = v);

            // The first point of each curve (at 0 degrees); the rest are on the curves page (AddCurves).
            const string moments = MomentsPage;
            On(moments, "CYb: side force from sideslip (/rad)", -3, 0, 0.05f, () => f.CYb, v => f.CYb = v);
            On(moments, "CYp: from roll rate", -2, 2, 0.05f, () => f.CYp, v => f.CYp = v);
            On(moments, "CYr: from yaw rate", -2, 2, 0.05f, () => f.CYr, v => f.CYr = v);
            On(moments, "CYda: from ailerons (/rad)", -1, 1, 0.01f, () => f.CYda, v => f.CYda = v);
            On(moments, "CYdr: from rudder (/rad)", -1, 1, 0.01f, () => f.CYdr, v => f.CYdr = v);
            On(moments, "Clb: roll from sideslip (/rad)", -0.4f, 0.2f, 0.005f, () => f.Clb[0], v => f.Clb[0] = v);
            On(moments, "Clp: roll damping", -1.5f, 0, 0.01f, () => f.Clp[0], v => f.Clp[0] = v);
            On(moments, "Clr: roll from yaw rate", -1, 1, 0.01f, () => f.Clr, v => f.Clr = v);
            On(moments, "Clda: aileron power (/rad)", 0.02f, 1, 0.01f, () => f.Clda[0], v => f.Clda[0] = v);
            On(moments, "Cldr: roll from rudder (/rad)", -0.2f, 0.2f, 0.005f, () => f.Cldr, v => f.Cldr = v);
            On(moments, "Cm0: nose-up trim", -0.1f, 0.1f, 0.002f, () => f.Cm0, v => f.Cm0 = v);
            On(moments, "Cma: pitch stability (/rad, - is stable)", -2, 0.5f, 0.01f, () => f.Cma[0], v => f.Cma[0] = v);
            On(moments, "Cmq: pitch damping", -20, 0, 0.1f, () => f.Cmq[0], v => f.Cmq[0] = v);
            On(moments, "Cmde: elevator power (/rad)", 0.1f, 3, 0.05f, () => f.Cmde[0], v => f.Cmde[0] = v);
            On(moments, "Cnb: yaw stability (/rad, + is stable)", -0.1f, 0.6f, 0.01f, () => f.Cnb[0], v => f.Cnb[0] = v);
            On(moments, "Cnp: yaw from roll rate", -1, 1, 0.01f, () => f.Cnp, v => f.Cnp = v);
            On(moments, "Cnr: yaw damping", -3, 0, 0.05f, () => f.Cnr[0], v => f.Cnr[0] = v);
            On(moments, "Cnda: yaw from ailerons (/rad)", -0.2f, 0.2f, 0.005f, () => f.Cnda, v => f.Cnda = v);
            On(moments, "Cndr: rudder power (/rad)", 0.02f, 0.5f, 0.01f, () => f.Cndr[0], v => f.Cndr[0] = v);
            On(moments, "Roll inertia (t m2)", 2, 100, 0.5f, () => f.RollInertia / 1000f, v => f.RollInertia = v * 1000f);
            On(moments, "Pitch inertia (t m2)", 10, 400, 1, () => f.PitchInertia / 1000f, v => f.PitchInertia = v * 1000f);
            On(moments, "Yaw inertia (t m2)", 10, 400, 1, () => f.YawInertia / 1000f, v => f.YawInertia = v * 1000f);
            On(moments, "Control surface travel (deg)", 5, 45, 0.5f, () => f.SurfaceLimit * d, v => f.SurfaceLimit = v / d);
            On(moments, "Control surface speed (deg/s)", 20, 300, 5, () => f.SurfaceRate * d, v => f.SurfaceRate = v / d);

            const string stall = "stall";
            On(stall, "Leading edge starts to separate (deg)", 2, 40, 0.5f, () => f.LeadingEdgeStart * d, v => f.LeadingEdgeStart = v / d);
            On(stall, "Leading edge all separated (deg)", 3, 45, 0.5f, () => f.LeadingEdgeFull * d, v => f.LeadingEdgeFull = v / d);
            On(stall, "Suction lost by then (share)", 0, 1, 0.05f, () => f.SuctionLost, v => f.SuctionLost = v);
            On(stall, "The wing lets go at (deg)", 15, 80, 0.5f, () => f.BreakAngle * d, v => f.BreakAngle = v / d);
            On(stall, "Flow comes back below (deg)", 2, 60, 0.5f, () => f.ReattachAngle * d, v => f.ReattachAngle = v / d);
            On(stall, "The wing lets go over (s)", 0.02f, 1, 0.02f, () => f.BreakTime, v => f.BreakTime = v);
            On(stall, "Flow back above x stall speed", 0.8f, 4, 0.05f, () => f.RecoverSpeed, v => f.RecoverSpeed = v);
            On(stall, "Flow back no sooner than (s)", 0, 10, 0.1f, () => f.StallMinTime, v => f.StallMinTime = v);
            On(stall, "Flow back at any speed after (s)", 0.5f, 15, 0.5f, () => f.LongestHang, v => f.LongestHang = v);
            On(stall, "Separation lag (chords flown)", 0, 20, 0.2f, () => f.SeparationLag, v => f.SeparationLag = v);
            On(stall, "Separation delay in a pull (chords flown)", 0, 20, 0.2f, () => f.SeparationDelay, v => f.SeparationDelay = v);
            On(stall, "Tail power left, stalled (share)", 0.05f, 1, 0.05f, () => f.StallElevator, v => f.StallElevator = v);
            On(stall, "Aileron power left, stalled (share)", 0.05f, 1, 0.05f, () => f.StallAileron, v => f.StallAileron = v);
            On(stall, "Computer flies the stall (0: the stick)", 0, 1, 1, () => c.StallControl, v => c.StallControl = v);
            On(stall, "Nose-down break", 0, 1, 0.01f, () => f.StallPitchBreak, v => f.StallPitchBreak = v);
            On(stall, "Nose falls to (deg below the horizon)", 10, 90, 1, () => f.StallDive * d, v => f.StallDive = v / d);
            On(stall, "Wing drop (roll)", 0, 0.2f, 0.005f, () => f.WingDrop, v => f.WingDrop = v);
            On(stall, "Wing drop dies away over (s)", 0.05f, 3, 0.05f, () => f.WingDropTime, v => f.WingDropTime = v);
            On(stall, "Stall horn from alpha, limiter off (deg)", 5, 60, 0.5f, () => c.StallWarnAlpha * d, v => c.StallWarnAlpha = v / d);

            const string computer = ComputerPage;
            // In place of "Max angle of attack (deg)", so a value saved for that is left out: it would move the limiter-off pull instead.
            On(computer, PullLabel, 30, 100, 1, () => c.PullShare * 100f, v => c.PullShare = v / 100f);
            All[All.Count - 1].Reads = v => $"{Format(v)} = {v / 100f * f.Lift.CriticalAngle * d:0.#}°";
            On(computer, "Max g", 3, 20, 0.5f, () => c.MaxG, v => c.MaxG = v);
            On(computer, "Limiter-off g (x max g)", 1, 2, 0.05f, () => c.OverG, v => c.OverG = v);
            On(computer, "Max push g (negative)", 0, 8, 0.5f, () => -c.MinG, v => c.MinG = -v);
            On(computer, "Limiter-off angle of attack (deg)", 25, 90, 1f, () => c.OverAlpha * d, v => c.OverAlpha = v / d);
            On(computer, "Nose speed past the limit (deg/s)", 2, 60, 0.5f, () => c.PastLimitRate * d, v => c.PastLimitRate = v / d);
            On(computer, "Roll rate (deg/s)", 40, 500, 5, () => c.RollRate * d, v => c.RollRate = v / d);
            On(computer, "Pitch sharpness", 1, 15, 0.25f, () => c.PitchSharpness, v => c.PitchSharpness = v);
            On(computer, "Pitch braking share", 0.1f, 1, 0.05f, () => c.PitchBrakeShare, v => c.PitchBrakeShare = v);
            On(computer, "Roll sharpness", 2, 25, 0.5f, () => c.RollSharpness, v => c.RollSharpness = v);
            On(computer, "Stick curve (1 = linear)", 1, 3, 0.1f, () => c.StickExpo, v => c.StickExpo = v);
            On(computer, "Stick smoothing (ms)", 0, 300, 5, () => c.StickSmoothing * 1000f, v => c.StickSmoothing = v / 1000f);
            On(computer, "Sideslip correction sharpness", 0.5f, 8, 0.1f, () => c.SlipSharpness, v => c.SlipSharpness = v);
            On(computer, "Rudder braking share", 0.1f, 1, 0.05f, () => c.YawBrakeShare, v => c.YawBrakeShare = v);
            On(computer, "Self-levelling strength", 0, 5, 0.1f, () => c.LevelStrength, v => c.LevelStrength = v);
            On(computer, "Self-levelling up to bank (deg)", 5, 180, 5, () => c.LevelMaxBank * d, v => c.LevelMaxBank = v / d);
            On(computer, "Cruise power, triggers released", 0, 1, 0.02f, () => c.CruiseThrottle, v => c.CruiseThrottle = v);
        }

        /// <summary>The name, after the jet's, of the page that sets its lift plot (the dev menu draws the plot there).</summary>
        public const string LiftPage = "lift";
        public const string ComputerPage = "computer";
        /// <summary>The one normal pull's slider, on each jet's computer page.</summary>
        public const string PullLabel = "Full pull (% of critical angle)";
        /// <summary>The page that sets each stability and control curve past its first point, and draws them.</summary>
        public const string CurvesPage = "curves";
        private const string MomentsPage = "moments";
        private const string BotsPage = "bots";

        /// <summary>The points of a jet's curves past the first. A step is coarse enough that a point costs the lobby packet a byte.</summary>
        private static void AddCurves(AircraftDef def)
        {
            var f = def.Frame;
            foreach (string name in Airframe.CurveNames)
            {
                (float min, float max, float step) = name switch
                {
                    "Cma" => (-1.5f, 0.5f, 0.02f), "Cmq" => (-15f, 0f, 0.2f), "Cmde" => (0.1f, 1.5f, 0.02f),
                    "Clb" => (-0.3f, 0.1f, 0.005f), "Clp" => (-1f, 0.5f, 0.02f), "Clda" => (0.02f, 0.5f, 0.01f),
                    "Cnb" => (-0.7f, 0.5f, 0.02f), "Cnr" => (-3f, 0f, 0.05f),
                    _ => (0.02f, 0.5f, 0.01f), // Cndr
                };
                for (int i = 1; i < Derivative.PointAngles.Length; i++)
                {
                    int k = i;
                    Add(JetPage(def, CurvesPage), $"{name} at {Derivative.PointAngles[k]:0} deg", min, max, step, () => f.Curve(name)[k], v => f.Curve(name)[k] = v);
                }
            }
        }

        /// <summary>The sliders that set one curve of a jet, from its first point on.</summary>
        public static List<Tunable> CurvePoints(AircraftDef jet, string name)
        {
            string first = JetPage(jet, MomentsPage), rest = JetPage(jet, CurvesPage);
            return All.FindAll(t => t.Page == first && t.Label.StartsWith(name + ":", StringComparison.Ordinal)
                                 || t.Page == rest && t.Label.StartsWith(name + " at ", StringComparison.Ordinal));
        }

        /// <summary>Extra values owned by the game layer (the camera).</summary>
        public static void AddExternal(string page, string label, float min, float max, float step, Func<float> get, Action<float> apply)
        {
            foreach (var t in All) if (t.Key == page + "." + label) return;
            Add(page, label, min, max, step, get, apply);
            All[All.Count - 1].Local = true;
        }

        /// <summary><paramref name="shownOn"/> is the page it is shown on, when that is not the one in its key.</summary>
        private static void Add(string page, string label, float min, float max, float step, Func<float> get, Action<float> apply, string shownOn = null)
        {
            shownOn ??= page;
            if (!Pages.Contains(shownOn)) Pages.Add(shownOn);
            All.Add(new Tunable { Key = page + "." + label, Page = shownOn, Label = label, Min = min, Max = max, Step = step, Default = get(), Get = get, Apply = apply });
        }

        public static int ChangedCount
        {
            get { int n = 0; foreach (var t in All) if (t.Changed) n++; return n; }
        }

        public static void Reset(string page = null)
        {
            foreach (var t in All) if (page == null || t.Page == page) t.Apply(t.Default);
        }

        /// <summary>Changed values only, one "key = value" per line. <paramref name="withDefaults"/> adds the old value for reading.</summary>
        public static string Export(bool withDefaults = false)
        {
            var sb = new StringBuilder();
            foreach (var t in All)
                if (t.Changed)
                {
                    sb.Append(t.Key).Append(" = ").Append(Format(t.Get()));
                    if (withDefaults) sb.Append("   (was ").Append(Format(t.Default)).Append(')');
                    sb.Append('\n');
                }
            return sb.ToString();
        }

        /// <summary>Reads <see cref="Export"/> text. Unknown or broken lines are skipped.</summary>
        public static void Import(string text)
        {
            foreach (var line in (text ?? "").Split('\n'))
            {
                int eq = line.LastIndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim();
                if (!float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || !float.IsFinite(v)) continue;
                foreach (var t in All) if (t.Key == key) t.Set(v);
            }
        }

        /// <summary>
        /// Every value that changes the match (not the camera), as "key = value" lines. The host sends this at the start of an
        /// online match so every client flies the same jet; <see cref="ImportShared"/> puts it in place of the client's own.
        /// </summary>
        public static string ExportShared()
        {
            var sb = new StringBuilder();
            foreach (var t in All)
                if (!t.Local && t.Changed) sb.Append(t.Key).Append(" = ").Append(FormatExact(t.At(t.StepsOf(t.Get())))).Append('\n');
            return sb.ToString();
        }

        /// <summary>Resets every shared value to its default, then applies <paramref name="text"/> (from <see cref="ExportShared"/>).</summary>
        public static void ImportShared(string text)
        {
            foreach (var t in All) if (!t.Local) t.Apply(t.Default);
            Import(text);
        }

        /// <summary>
        /// The text a match starts with (<see cref="ExportShared"/>), taken in here as every friend and playback will take it.
        /// Some values change by a float's last bit when set from what they read as (gun spread: 3.8999999, then 3.9), so
        /// without this a host that never imported anything would fly, and fingerprint, other values than its friends.
        /// </summary>
        public static string ShareForMatch()
        {
            string text = ExportShared();
            ImportShared(text);
            return text;
        }

        public static string Format(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>
        /// The shortest text that reads back as the same float bits. The shared values (<see cref="ExportShared"/>, the online
        /// start, a replay's start) use it so what a client or a playback applies is exactly what the host flew (issue #94).
        /// </summary>
        public static string FormatExact(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>
        /// <see cref="ExportShared"/> text as (index, steps from the default) pairs in index order, the index counting only the
        /// shared values in registration order (the same in every copy of one build), so the host's values fit one packet
        /// however many it changed.
        /// </summary>
        public static List<(int Index, int Steps)> SharedPairs(string text)
        {
            var values = new Dictionary<string, float>();
            foreach (var line in (text ?? "").Split('\n'))
            {
                int eq = line.LastIndexOf('=');
                if (eq >= 0 && float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v))
                    values[line.Substring(0, eq).Trim()] = v;
            }
            var pairs = new List<(int, int)>();
            int i = 0;
            foreach (var t in All)
            {
                if (t.Local) continue;
                if (values.TryGetValue(t.Key, out float v)) pairs.Add((i, t.StepsOf(v)));
                i++;
            }
            return pairs;
        }

        /// <summary>The <see cref="ExportShared"/> text <see cref="SharedPairs"/> came from. Unknown indexes are skipped.</summary>
        public static string SharedText(IEnumerable<(int Index, int Steps)> pairs)
        {
            var shared = new List<Tunable>();
            foreach (var t in All) if (!t.Local) shared.Add(t);
            var sb = new StringBuilder();
            foreach (var (i, n) in pairs)
                if (i >= 0 && i < shared.Count) sb.Append(shared[i].Key).Append(" = ").Append(FormatExact(shared[i].At(n))).Append('\n');
            return sb.ToString();
        }
    }
}
