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
        public string Key, Label, Page;
        public float Min, Max, Step, Default;
        public Func<float> Get;
        public Action<float> Apply;

        public bool Changed => Math.Abs(Get() - Default) > Step * 0.01f;

        public void Set(float v)
        {
            // Snap to whole steps, counted from the default so the default is always reachable.
            v = Default + MathF.Round((v - Default) / Step) * Step;
            Apply(Math.Clamp(v, Min, Max));
        }
    }

    /// <summary>
    /// Everything the dev menu can tweak. Only values that differ from the code's defaults are saved,
    /// so changing a default in code still takes effect for anyone who hasn't overridden it.
    /// </summary>
    public static class Tuning
    {
        public static readonly List<Tunable> All = new List<Tunable>();
        public static readonly List<string> Pages = new List<string>();

        static Tuning()
        {
            AddFlight();
            foreach (var d in AircraftDefs.All)
            {
                string p = d.Name;
                Add(p, "Missiles", 0, 16, 1, () => d.Missiles, v => d.Missiles = (int)MathF.Round(v));
                Add(p, "Countermeasures", 0, 20, 1, () => d.Countermeasures, v => d.Countermeasures = (int)MathF.Round(v));
                Add(p, "Fuel", 60, 2000, 10, () => d.Fuel, v => d.Fuel = v);
                Add(p, "Cruise speed (m/s)", 80, 400, 5, () => d.CruiseSpeed, v => d.CruiseSpeed = v);
                Add(p, "Cruise fuel burn (/s)", 0.1f, 5, 0.05f, () => d.CruiseBurn, v => d.CruiseBurn = v);
                Add(p, "Burner speed (m/s)", 150, 1200, 10, () => d.BurnerSpeed, v => d.BurnerSpeed = v);
                Add(p, "Burner fuel burn (/s)", 0.5f, 20, 0.25f, () => d.BurnerBurn, v => d.BurnerBurn = v);
                Add(p, "Turn rate (deg/s)", 5, 90, 1, () => d.MaxTurnRate, v => d.MaxTurnRate = v);
                Add(p, "Best turning speed (m/s)", 60, 350, 5, () => d.CornerSpeed, v => d.CornerSpeed = v);
                Add(p, "Speed lost in a hard turn", 0, 120, 1, () => d.TurnBleed, v => d.TurnBleed = v);
                Add(p, "Cruise acceleration", 2, 60, 1, () => d.CruiseThrust, v => d.CruiseThrust = v);
                Add(p, "Burner acceleration", 5, 200, 1, () => d.BurnerThrust, v => d.BurnerThrust = v);
                Add(p, "Roll rate (deg/s)", 60, 500, 10, () => d.RollRate, v => d.RollRate = v);
                Add(p, "Stall speed (m/s)", 20, 150, 5, () => d.StallSpeed, v => d.StallSpeed = v);
                Add(p, "Health", 20, 400, 10, () => d.Health, v => d.Health = v);
            }

            var m = WeaponDefs.Missile;
            Add("Missile", "Max range (m)", 1000, 15000, 100, () => m.MaxLaunchRange, v => m.MaxLaunchRange = v);
            Add("Missile", "Min range (m)", 0, 3000, 50, () => m.MinLaunchRange, v => m.MinLaunchRange = v);
            Add("Missile", "Motor time (s)", 1, 30, 0.5f, () => m.BoostTime, v => m.BoostTime = v);
            Add("Missile", "Motor acceleration", 30, 400, 5, () => m.BoostAccel, v => m.BoostAccel = v);
            Add("Missile", "Drag (x0.00001)", 1, 60, 0.5f, () => m.DragK * 1e5f, v => m.DragK = v * 1e-5f);
            Add("Missile", "Max turn (g)", 5, 120, 1, () => m.MaxG, v => m.MaxG = v);
            Add("Missile", "Seeker half-angle (deg)", 10, 120, 1, () => m.SeekerHalfAngle, v => m.SeekerHalfAngle = v);
            Add("Missile", "Lifetime (s)", 5, 60, 1, () => m.MaxAge, v => m.MaxAge = v);
            Add("Missile", "Hit radius (m)", 2, 60, 1, () => m.FuseRadius, v => m.FuseRadius = v);
            Add("Missile", "Damage", 10, 300, 5, () => m.Damage, v => m.Damage = v);

            Add("Missile", "Quality a turn can't shake", 0, 1, 0.05f, () => SimConfig.ShotSolid, v => SimConfig.ShotSolid = v);
            Add("Missile", "Turn to shake worst shot (s)", 0.1f, 5, 0.1f, () => SimConfig.ShakeMin, v => SimConfig.ShakeMin = v);
            Add("Missile", "Turn to shake fair shot (s)", 0.1f, 8, 0.1f, () => SimConfig.ShakeMax, v => SimConfig.ShakeMax = v);
            Add("Missile", "Shake: within seconds of impact", 1, 10, 0.5f, () => SimConfig.ShakeWindow, v => SimConfig.ShakeWindow = v);
            Add("Missile", "Shot quality: head-on", 0, 1, 0.05f, () => SimConfig.ShotFront, v => SimConfig.ShotFront = v);
            Add("Missile", "Shot quality: from the side", 0, 1, 0.05f, () => SimConfig.ShotSide, v => SimConfig.ShotSide = v);
            Add("Missile", "Shot quality: from above, +", 0, 1, 0.05f, () => SimConfig.ShotHeight, v => SimConfig.ShotHeight = v);
            Add("Missile", "Full height advantage (m)", 200, 8000, 100, () => SimConfig.ShotFullHeight, v => SimConfig.ShotFullHeight = v);
            Add("Missile", "Shot quality: long range x", 0, 1, 0.05f, () => SimConfig.ShotLong, v => SimConfig.ShotLong = v);
            Add("Missile", "Close range, no penalty (m)", 500, 10000, 250, () => SimConfig.ShotCloseRange, v => SimConfig.ShotCloseRange = v);
            Add("Missile", "Long range, full penalty (m)", 1000, 20000, 250, () => SimConfig.ShotLongRange, v => SimConfig.ShotLongRange = v);
            Add("Missile", "Shot quality: target on burner", 0, 1, 0.05f, () => SimConfig.ShotBurner, v => SimConfig.ShotBurner = v);

            Add("Lock", "Lock cone half-angle (deg)", 5, 60, 1, () => SimConfig.LockHalfAngle, v => SimConfig.LockHalfAngle = v);
            Add("Lock", "Lock time (s)", 0.25f, 8, 0.25f, () => SimConfig.LockTime, v => SimConfig.LockTime = v);
            Add("Lock", "Burner target: lock speed x", 0.5f, 6, 0.1f, () => SimConfig.LockHeatBurner, v => SimConfig.LockHeatBurner = v);
            Add("Lock", "Cold target: lock speed x", 0.1f, 2, 0.05f, () => SimConfig.LockHeatCold, v => SimConfig.LockHeatCold = v);
            Add("Lock", "From the front: lock speed x", 0.1f, 3, 0.05f, () => SimConfig.LockAspectFront, v => SimConfig.LockAspectFront = v);
            Add("Lock", "From behind: lock speed x", 0.1f, 3, 0.05f, () => SimConfig.LockAspectRear, v => SimConfig.LockAspectRear = v);
            Add("Lock", "Lock kept after a shot", 0, 1, 0.05f, () => SimConfig.LockAfterShot, v => SimConfig.LockAfterShot = v);
            Add("Lock", "Time between shots (s)", 0.1f, 10, 0.1f, () => SimConfig.MissileLaunchCooldown, v => SimConfig.MissileLaunchCooldown = v);
            Add("Lock", "Lock drain time (s)", 0.1f, 5, 0.05f, () => SimConfig.LockDrainTime, v => SimConfig.LockDrainTime = v);
            Add("Lock", "Countermeasure window (s)", 0.5f, 8, 0.25f, () => SimConfig.CmWindow, v => SimConfig.CmWindow = v);
            Add("Lock", "Countermeasure: turn needed", 0, 1, 0.05f, () => SimConfig.CmTurnFraction, v => SimConfig.CmTurnFraction = v);

            var g = WeaponDefs.Gun;
            Add("Gun", "Damage per hit", 1, 100, 1, () => g.Damage, v => g.Damage = v);
            Add("Gun", "Head-on damage x", 0, 1, 0.05f, () => g.HeadOnDamage, v => g.HeadOnDamage = v);
            Add("Gun", "Hit radius (m)", 3, 50, 1, () => g.HitRadius, v => g.HitRadius = v);
            Add("Gun", "Rounds per second", 2, 40, 1, () => g.RoundsPerSecond, v => g.RoundsPerSecond = v);
            Add("Gun", "Muzzle speed (m/s)", 300, 2000, 50, () => g.MuzzleSpeed, v => g.MuzzleSpeed = v);
            Add("Gun", "Round lifetime (s)", 0.3f, 4, 0.1f, () => g.Lifetime, v => g.Lifetime = v);
            Add("Gun", "Seconds to overheat", 0.5f, 15, 0.5f, () => g.SecondsToOverheat, v => g.SecondsToOverheat = v);
            Add("Gun", "Seconds to cool", 0.5f, 15, 0.5f, () => g.SecondsToCool, v => g.SecondsToCool = v);

            Add("General", "Wings-level pull (deg)", 1, 30, 0.5f, () => SimConfig.LevelAngle * SimMath.Rad2Deg, v => SimConfig.LevelAngle = v * SimMath.Deg2Rad);
            Add("General", "Aim lead limit (deg)", 10, 120, 5, () => SimConfig.MaxAimLead, v => SimConfig.MaxAimLead = v);
            Add("General", "Fast turn penalty", 0, 1, 0.05f, () => SimConfig.FastTurnLoss, v => SimConfig.FastTurnLoss = v);
            Add("General", "Speed above cruise fades x", 0, 1, 0.05f, () => SimConfig.CoastDrag, v => SimConfig.CoastDrag = v);
            Add("General", "Air brake strength", 0, 60, 1, () => SimConfig.BrakeDrag, v => SimConfig.BrakeDrag = v);
            Add("General", "Team start distance (m)", 4000, 50000, 1000, () => SimConfig.SpawnDepth * 2f, v => SimConfig.SpawnDepth = v / 2f);
            Add("General", "Merge range (m)", 1000, 15000, 500, () => SimConfig.MergeRange, v => SimConfig.MergeRange = v);
            Add("General", "Visual range (m)", 500, 15000, 250, () => SimConfig.VisualRange, v => SimConfig.VisualRange = v);
            Add("General", "Blind spot half-angle (deg)", 0, 90, 5, () => SimConfig.BlindHalfAngle, v => SimConfig.BlindHalfAngle = v);
            Add("General", "Blind spot starts at (m)", 0, 5000, 100, () => SimConfig.BlindRange, v => SimConfig.BlindRange = v);
            Add("General", "Radar range vs low jets (m)", 500, 40000, 500, () => SimConfig.LowRadarRange, v => SimConfig.LowRadarRange = v);
            Add("General", "Low means under (m)", 0, 5000, 100, () => SimConfig.SweepFloor, v => SimConfig.SweepFloor = v);
            Add("General", "Ground radar every (s)", 2, 300, 1, () => SimConfig.SweepPeriod, v => SimConfig.SweepPeriod = v);
            Add("General", "Unseen missile warning (s)", 0, 20, 0.5f, () => SimConfig.LateWarning, v => SimConfig.LateWarning = v);
            Add("General", "Radar range (m)", 2000, 40000, 500, () => SimConfig.RadarRange, v => SimConfig.RadarRange = v);
            Add("General", "Radar half-angle (deg)", 10, 180, 5, () => SimConfig.RadarHalfAngle, v => SimConfig.RadarHalfAngle = v);
        }

        private static void AddFlight()
        {
            var c = FlightDefaults.Fbw;
            const float d = SimMath.Rad2Deg;
            const string feel = "Flight feel", jet = "Flight jet";
            Add(feel, "Max g", 3, 20, 0.5f, () => c.MaxG, v => c.MaxG = v);
            Add(feel, "Max push g (negative)", 0, 8, 0.5f, () => -c.MinG, v => c.MinG = -v);
            Add(feel, "Max angle of attack (deg)", 8, 40, 0.5f, () => c.MaxAlpha * d, v => c.MaxAlpha = v / d);
            Add(feel, "Roll rate (deg/s)", 40, 500, 5, () => c.RollRate * d, v => c.RollRate = v / d);
            Add(feel, "Pitch sharpness", 1, 15, 0.25f, () => c.PitchSharpness, v => c.PitchSharpness = v);
            Add(feel, "Roll sharpness", 2, 25, 0.5f, () => c.RollSharpness, v => c.RollSharpness = v);
            Add(feel, "Stick curve (1 = linear)", 1, 3, 0.1f, () => c.StickExpo, v => c.StickExpo = v);
            Add(feel, "Stick smoothing (ms)", 0, 300, 5, () => c.StickSmoothing * 1000f, v => c.StickSmoothing = v / 1000f);
            Add(feel, "Yaw: max sideslip (deg)", 0, 25, 0.5f, () => c.SlipLimit * d, v => c.SlipLimit = v / d);
            Add(feel, "Yaw: ramp in (s)", 0.05f, 2, 0.05f, () => c.SlipRampUp, v => c.SlipRampUp = v);
            Add(feel, "Yaw: ease out (s)", 0.05f, 2, 0.05f, () => c.SlipRampDown, v => c.SlipRampDown = v);
            Add(feel, "Yaw: sharpness", 0.5f, 8, 0.1f, () => c.SlipSharpness, v => c.SlipSharpness = v);
            Add(feel, "Yaw: full up to (m/s)", 60, 400, 5, () => c.SlipReferenceSpeed, v => c.SlipReferenceSpeed = v);
            Add(feel, "Self-levelling strength", 0, 5, 0.1f, () => c.LevelStrength, v => c.LevelStrength = v);
            Add(feel, "Self-levelling up to bank (deg)", 5, 180, 5, () => c.LevelMaxBank * d, v => c.LevelMaxBank = v / d);
            Add(feel, "Cruise power, triggers released", 0, 1, 0.02f, () => c.CruiseThrottle, v => c.CruiseThrottle = v);

            var f = FlightDefaults.Frame;
            Add(jet, "Empty mass (kg)", 3000, 25000, 100, () => f.EmptyMass, v => f.EmptyMass = v);
            Add(jet, "Fuel (kg)", 200, 8000, 100, () => f.MaxFuel, v => f.MaxFuel = v);
            Add(jet, "Wing area (m2)", 15, 120, 1, () => f.WingArea, v => f.WingArea = v);
            Add(jet, "Lift slope (per rad)", 1, 6, 0.1f, () => f.LiftSlope, v => f.LiftSlope = v);
            Add(jet, "Stall angle (deg)", 10, 45, 0.5f, () => f.StallAngle * d, v => f.StallAngle = v / d);
            Add(jet, "Clean drag (x0.001)", 5, 60, 0.5f, () => f.ZeroLiftDrag * 1000f, v => f.ZeroLiftDrag = v / 1000f);
            Add(jet, "Turning drag", 0.02f, 0.5f, 0.01f, () => f.InducedDrag, v => f.InducedDrag = v);
            Add(jet, "Sound barrier drag (x0.001)", 0, 80, 1, () => f.WaveDrag * 1000f, v => f.WaveDrag = v / 1000f);
            Add(jet, "Air brake drag (x0.001)", 0, 400, 5, () => f.BrakeDrag * 1000f, v => f.BrakeDrag = v / 1000f);
            Add(jet, "Dry thrust (kN)", 10, 300, 1, () => f.DryThrust / 1000f, v => f.DryThrust = v * 1000f);
            Add(jet, "Burner thrust (kN)", 10, 500, 1, () => f.BurnerThrust / 1000f, v => f.BurnerThrust = v * 1000f);
            Add(jet, "Engine spool time (s)", 0.1f, 6, 0.1f, () => f.SpoolTime, v => f.SpoolTime = v);
            Add(jet, "Burner fuel flow (kg/s)", 0.5f, 30, 0.5f, () => f.BurnerFuelFlow, v => f.BurnerFuelFlow = v);
            Add(jet, "Control surface speed (deg/s)", 20, 300, 5, () => f.SurfaceRate * d, v => f.SurfaceRate = v / d);
        }

        /// <summary>Extra values owned by the game layer (the camera).</summary>
        public static void AddExternal(string page, string label, float min, float max, float step, Func<float> get, Action<float> apply)
        {
            foreach (var t in All) if (t.Key == page + "." + label) return;
            Add(page, label, min, max, step, get, apply);
        }

        private static void Add(string page, string label, float min, float max, float step, Func<float> get, Action<float> apply)
        {
            if (!Pages.Contains(page)) Pages.Add(page);
            All.Add(new Tunable { Key = page + "." + label, Page = page, Label = label, Min = min, Max = max, Step = step, Default = get(), Get = get, Apply = apply });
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

        public static string Format(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
