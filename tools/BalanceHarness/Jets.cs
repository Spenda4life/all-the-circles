using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Harness;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// Harness-only jet variants (issues #21, #58, #63): does a triangle emerge from the physics? Each variant is the default airframe with
/// a few physics or flight-computer numbers changed, buying one thing and paying for it in the same physics. Nothing here is in the game.
/// The tuning file, if any, is applied to the default first, so every variant moves with it.
/// </summary>
static class Jets
{
    public sealed class Variant
    {
        public string Name, Buys, Pays;
        public Func<Airframe, Airframe> Change = f => f;
        /// <summary>Changes to the flight computer's limits for this jet (null: the shared, tunable one itself).</summary>
        public Func<FlyByWire, FlyByWire> ChangeFbw;
        /// <summary>Missiles on the pylons (the standard loadout carries 4: two pairs).</summary>
        public int Missiles = 4;
        /// <summary>Changes to the shared missile for this jet's pylons (null: the shared missile itself).</summary>
        public Func<MissileDef, MissileDef> ChangeMissile;

        /// <summary>A copy of the shared airframe with this variant's changes.</summary>
        public Airframe Frame() => Change(FlightDefaults.Frame.Clone());

        /// <summary>This variant's flight computer: the shared one, or a copy with its changes.</summary>
        public FlyByWire Fbw() => ChangeFbw == null ? FlightDefaults.Fbw : ChangeFbw(FlightDefaults.Fbw.Clone());

        /// <summary>Fly this jet: before the match starts, after the world has armed and fuelled it.</summary>
        public void Apply(Aircraft a)
        {
            a.Body.Frame = Frame();
            // Copied at apply time, so a tuning file moves it too; the standard jets keep the shared reference.
            a.Body.Fbw = Fbw();
            a.Fuel = a.StartFuel = Math.Min(a.Def.Fuel, a.Body.Frame.MaxFuel);
            a.Missiles = Missiles;
            // Copied from the shared missile at apply time, so a tuning file moves it too.
            a.MissileKind = ChangeMissile == null ? WeaponDefs.Missile : ChangeMissile(WeaponDefs.Missile.Clone());
            a.UpdateStores();
        }
    }

    public static readonly IReadOnlyList<Variant> All = new[]
    {
        new Variant { Name = "Standard", Buys = "-", Pays = "-" },
        new Variant
        {
            // Same specific fuel use: a quarter more burner thrust burns a quarter more fuel. The bigger plume is hotter.
            Name = "Burner", Buys = "+25% burner thrust", Pays = "+300 kg engine, +25% burner fuel flow, burner heat 3 -> 4.5",
            Change = f => { f.BurnerThrust *= 1.25f; f.BurnerFuelFlow *= 1.25f; f.BurnerHeat = 4.5f; f.EmptyMass += 300f; return f; },
        },
        new Variant
        {
            // A bigger wing: lower wing loading turns tighter and slower, but it weighs more and drags more at any speed.
            Name = "Turner", Buys = "+25% wing area", Pays = "+300 kg wing, drag scales with the area",
            Change = f => { f.WingArea *= 1.25f; f.EmptyMass += 300f; return f; },
        },
        new Variant
        {
            // A third pair of pylons on a heavier airframe: two more shots, more weight and rail drag on the same wing.
            Name = "Carrier", Buys = "6 missiles (third pylon pair)", Pays = "+500 kg structure, +2 missiles' weight and rail drag",
            Change = f => { f.EmptyMass += 500f; return f; }, Missiles = 6,
        },
        // The candidates of #58: each changes one physics or weapon number the #52 decision named.
        new Variant
        {
            // Speed without the plume: a bigger core engine, so it is fast on dry power, which a seeker hears four times less.
            // Same fuel per newton dry; the burner's total thrust is the standard one's, so it adds less on top.
            Name = "Cruiser", Buys = "+40% dry thrust (burner total unchanged)", Pays = "+300 kg engine, +40% dry fuel flow",
            Change = f => { f.DryThrust *= 1.4f; f.DryFuelFlow *= 1.4f; f.EmptyMass += 300f; return f; },
        },
        new Variant
        {
            // The Turner's wing kept to the standard span: a quarter more area is a quarter lower aspect ratio, and induced
            // drag goes as one over aspect ratio. The Turner as it stands gets its area at no induced-drag cost (a longer span).
            Name = "Delta", Buys = "+25% wing area", Pays = "+300 kg wing, drag scales with the area, induced drag x1.25 (same span)",
            Change = DeltaWing,
        },
        new Variant
        {
            // The Turner whose bigger wing root takes the tank volume: it starts with 900 kg of fuel, not 1,500.
            Name = "Dry", Buys = "+25% wing area", Pays = "+300 kg wing, drag scales with the area, 900 kg of fuel (from 1,500)",
            Change = f => { f.WingArea *= 1.25f; f.EmptyMass += 300f; f.MaxFuel = 900f; return f; },
        },
        new Variant
        {
            // Per-jet missile energy instead of more missiles: the same four pylons, a motor that burns 60% longer at the same
            // thrust, so its missiles keep their speed on a tail chase. Paid in the missiles' weight and drag on the rails.
            Name = "Striker", Buys = "missiles burn 60% longer (8.8 s)", Pays = "+16 kg propellant a missile (102 kg each), rail drag x1.2",
            ChangeMissile = LongBurn,
        },
        // The candidates of #63: make the turner's best turn itself cost something, starting from the Delta (the honest turner).
        new Variant
        {
            // A bigger wing at the same span means a deeper, heavier structure stressed to the same weight: the flight
            // computer holds it to 8 g. The best turn rate goes as sqrt(n^2 - 1) / sqrt(n): a ninth less g, a tenth less rate.
            Name = "Delta8g", Buys = "+25% wing area (the Delta)", Pays = "the Delta's costs, and a g limit of 8 (from 9)",
            Change = DeltaWing, ChangeFbw = c => { c.MaxG = 8f; return c; },
        },
        new Variant
        {
            // The g limit where the Delta's best turn rate comes down to the Standard's (29.8 against 29.7 deg/s), at a lower
            // speed (141 m/s against 169): what is left of the bigger wing is its sustained turn and its slower best turn.
            Name = "Delta7.5g", Buys = "+25% wing area (the Delta)", Pays = "the Delta's costs, and a g limit of 7.5 (from 9)",
            Change = DeltaWing, ChangeFbw = c => { c.MaxG = 7.5f; return c; },
        },
        new Variant
        {
            // A probe, not a design: how far the g limit has to fall before the bigger wing stops winning the turning fight.
            Name = "Delta6g", Buys = "+25% wing area (the Delta)", Pays = "the Delta's costs, and a g limit of 6 (from 9)",
            Change = DeltaWing, ChangeFbw = c => { c.MaxG = 6f; return c; },
        },
        new Variant
        {
            // The bigger wing's mass sits out along the span: more roll inertia, and a flight computer that rolls a quarter
            // slower so the coupling it starts stays within the rudder. Getting the lift vector onto the enemy takes longer.
            Name = "DeltaRoll", Buys = "+25% wing area (the Delta)", Pays = "the Delta's costs, roll inertia x1.4, roll rate x0.75 (4.9 -> 3.7 rad/s)",
            Change = f => { DeltaWing(f); f.RollInertia *= 1.4f; return f; }, ChangeFbw = c => { c.RollRate *= 0.75f; return c; },
        },
        new Variant
        {
            // Speed from shape, not thrust: an area-ruled fuselage halves the drag rise through the sound barrier, so the
            // same burner goes faster without a bigger plume. The pinched, longer fuselage weighs more for the same volume.
            Name = "AreaRule", Buys = "transonic wave drag x0.5 (area rule)", Pays = "+300 kg (a longer fuselage)",
            Change = f => { f.WaveDrag *= 0.5f; f.EmptyMass += 300f; return f; },
        },
        // Thread "rate vs radius" (Michael's two-jet picture): blue sweeps angle faster on a bigger circle, red turns
        // tighter but slower. Harness-only probes.
        new Variant
        {
            Name = "Blue", Buys = "rate: +40% thrust, 10.5 g", Pays = "15% less wing, +40% fuel flow",
            Change = f => { f.WingArea *= BlueWing; f.DryThrust *= BlueThrust; f.BurnerThrust *= BlueThrust; f.DryFuelFlow *= BlueThrust; f.BurnerFuelFlow *= BlueThrust; return f; },
            ChangeFbw = c => { c.MaxG = BlueG; return c; },
        },
        new Variant
        {
            Name = "Red", Buys = "radius: +30% wing", Pays = "+300 kg, 6.5 g, -20% thrust, induced drag x1.3",
            Change = f => { f.WingArea *= RedWing; f.InducedDrag *= RedInduced; f.EmptyMass += 300f; f.DryThrust *= RedThrust; f.BurnerThrust *= RedThrust; return f; },
            ChangeFbw = c => { c.MaxG = RedG; return c; },
        },
    };

    static float Env(string n, float d) => float.TryParse(Environment.GetEnvironmentVariable(n), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
    static readonly float BlueWing = Env("BLUE_WING", 0.85f), BlueThrust = Env("BLUE_THRUST", 1.4f), BlueG = Env("BLUE_G", 10.5f);
    static readonly float RedWing = Env("RED_WING", 1.3f), RedThrust = Env("RED_THRUST", 0.8f), RedG = Env("RED_G", 6.5f), RedInduced = Env("RED_INDUCED", 1.3f);

    /// <summary>The Delta's wing: a quarter more area at the standard span.</summary>
    static Airframe DeltaWing(Airframe f)
    {
        f.WingArea *= 1.25f; f.InducedDrag *= 1.25f; f.EmptyMass += 300f;
        return f;
    }

    static MissileDef LongBurn(MissileDef m)
    {
        m.BurnTime *= 1.6f;
        m.Propellant *= 1.6f;
        m.LaunchMass += m.Propellant - WeaponDefs.Missile.Propellant;
        m.RailDrag *= 1.2f;
        return m;
    }

    /// <summary>What the physics makes of a variant, at 4,000 m with the start fuel, full burner.</summary>
    public struct Performance
    {
        public float Mass, WingLoading, TopSpeed, DryTopSpeed, SustainedTurn, SustainedSpeed, BestTurn, BestTurnSpeed, RollRate, BurnerHeat, SeekerRange, BurnerSeconds;
    }

    public const float TestAltitude = 4000f;

    public static Performance Measure(Variant v)
    {
        var p = new Performance();
        var a = Jet(v, 250f);
        var b = a.Body;
        p.Mass = b.Mass;
        p.WingLoading = b.Mass / b.Frame.WingArea;
        float n = b.Fbw.MaxG;
        p.BestTurnSpeed = b.BestTurnSpeed;
        p.BestTurn = SimMath.G * MathF.Sqrt(n * n - 1f) / p.BestTurnSpeed * SimMath.Rad2Deg;
        // Full burner seen from dead astern, standing still (no skin heating): what a seeker behind it gets.
        b.Power = 2f;
        p.BurnerHeat = Heat.Of(a, a.Position - a.Forward * 1000f);
        p.SeekerRange = Heat.DetectRange(WeaponDefs.Missile, p.BurnerHeat);
        p.BurnerSeconds = a.Fuel / b.Frame.BurnerFuelFlow;

        // Top speed: level, full burner, until the speed stops changing. Fuel is topped up so the weight stays put.
        a = Jet(v, 250f);
        Fly(a, 240f, hard: false);
        p.TopSpeed = a.Speed;

        // The same on full dry power: as fast as it goes without the plume.
        a = Jet(v, 250f);
        Fly(a, 240f, hard: false, throttle: 0.6f);
        p.DryTopSpeed = a.Speed;

        // Roll: full stick from wings level at 200 m/s for a second; the fastest it gets to (the flight computer's limit or the ailerons').
        a = Jet(v, 200f);
        for (int i = 0; i < (int)FlightBody.StepRate; i++)
        {
            a.Body.Input = new PilotInput { Throttle = 1f, Roll = 1f };
            a.Body.Step();
            p.RollRate = Math.Max(p.RollRate, Math.Abs(a.Body.RollRate) * SimMath.Rad2Deg);
        }

        // Sustained turn: the best a pilot holding the speed makes (full aft stick held just bleeds the speed away, #116).
        BestSustained(v, out p.SustainedTurn, out p.SustainedSpeed);
        return p;
    }

    /// <summary>The best steady level turn holding a speed, full burner: every 5 m/s, settled for 30 s, then averaged for 10.</summary>
    public static void BestSustained(Variant v, out float rate, out float speed)
    {
        rate = speed = 0f;
        for (float s = 100f; s <= 320f; s += 5f)
        {
            var a = Jet(v, s);
            float pull = 0.5f;
            Hold(a, s, ref pull, 30f, out _, out _);
            Hold(a, s, ref pull, 10f, out float r, out float held);
            if (Math.Abs(held - s) < 2f && r > rate) { rate = r; speed = s; }
        }
    }

    public static Aircraft Jet(Variant v, float speed)
    {
        var w = new World(1);
        var a = w.Spawn(AircraftType.Fighter, 0, new Vector3(0f, TestAltitude, 0f), SimMath.Forward, speed, null);
        v.Apply(a);
        a.Body.Reset(a.Position, SimMath.Forward, speed);
        a.Body.Fuel = a.StartFuel;
        return a;
    }

    static void Fly(Aircraft a, float seconds, bool hard, float throttle = 1f)
    {
        int steps = (int)(seconds * FlightBody.StepRate);
        for (int i = 0; i < steps; i++) Step(a, hard, throttle);
    }

    /// <summary>One flight step with a test pilot holding the height: by pitch when straight, by bank when pulling hard.</summary>
    static void Step(Aircraft a, bool hard, float throttle = 1f, float stick = 1f)
    {
        var b = a.Body;
        float climb = b.Velocity.Y, high = b.Position.Y - TestAltitude;
        var input = new PilotInput { Throttle = throttle };
        if (hard)
        {
            float bank = MathF.Atan2(-b.Right.Y, b.Up.Y);
            float g = Math.Max(b.G, 1.01f);
            // The bank where lift's vertical share carries the weight, steeper when climbing or high.
            float want = MathF.Acos(1f / g) + SimMath.Clamp(0.004f * climb + 0.0005f * high, -0.3f, 0.3f);
            input.Pitch = stick;
            input.Roll = SimMath.Clamp(3f * (want - bank), -1f, 1f);
        }
        else input.Pitch = SimMath.Clamp(-0.02f * climb - 0.002f * high, -0.5f, 0.5f);
        b.Input = input;
        b.Fuel = a.StartFuel;
        b.Step();
    }

    // ------------------------------------------------------------------ turn performance (issue #116)

    /// <summary>
    /// What full stick costs against a pilot who manages the energy, at <see cref="TestAltitude"/>, start fuel, full burner,
    /// both holding the height by the bank. Speeds in m/s, rates in deg/s, the bleed in knots a second.
    /// </summary>
    public struct Turns
    {
        /// <summary>The flight computer's best turn speed (the speed tape's mark) and the fastest turn measured on full stick from 250 m/s.</summary>
        public float CornerSpeed, PeakTurn, PeakTurnSpeed;
        /// <summary>Speed lost on full stick from 10 m/s above the corner speed to 10 m/s below it.</summary>
        public float Bleed;
        /// <summary>Full stick held from <see cref="RaceStart"/>: the turn rate 20 s after the alpha limit is reached, the most it gets back after that (to 60 s), and the speed then.</summary>
        public float LimiterTurn, LimiterLaterMax, LimiterSpeed;
        /// <summary>The best steady turn a pilot holding the speed by easing the pull makes, and that speed.</summary>
        public float SustainedTurn, SustainedSpeed;
        /// <summary>Degrees turned at <see cref="RaceTimes"/> from <see cref="RaceStart"/>: full stick held, and holding the best sustained speed.</summary>
        public float RaceStart;
        public float[] FullDeg, HoldDeg;
        /// <summary>Level speed with the triggers released (cruise power).</summary>
        public float CruiseSpeed;
    }

    public static readonly float[] RaceTimes = { 10f, 20f, 40f };
    const float RaceAbove = 30f; // m/s above the corner speed the race starts from
    const float MsToKnots = 1.94384f;

    public static Turns MeasureTurns(Variant v)
    {
        var t = new Turns();
        var a = Jet(v, 250f);
        t.CornerSpeed = a.Body.BestTurnSpeed;
        a.Body.Power = 2f; // already on the burner: the bleed is the pull's, not the engine spooling up

        // Full stick from 250 m/s down through the corner: the fastest turn, and how fast the speed goes.
        float hi = t.CornerSpeed + 10f, lo = t.CornerSpeed - 10f, tHi = -1f, tLo = -1f;
        int steps = (int)(40f * FlightBody.StepRate);
        for (int i = 0; i < steps && tLo < 0f; i++)
        {
            Step(a, true);
            float rate = a.Body.TurnRate * SimMath.Rad2Deg, time = i * FlightBody.StepTime;
            if (rate > t.PeakTurn) { t.PeakTurn = rate; t.PeakTurnSpeed = a.Speed; }
            if (tHi < 0f && a.Speed <= hi) tHi = time;
            if (tHi >= 0f && a.Speed <= lo) tLo = time;
        }
        t.Bleed = tLo > tHi ? 20f / (tLo - tHi) * MsToKnots : 0f;

        BestSustained(v, out t.SustainedTurn, out t.SustainedSpeed);

        // The race from 30 m/s above the corner: full stick held against holding the best sustained speed.
        t.RaceStart = t.CornerSpeed + RaceAbove;
        t.FullDeg = new float[RaceTimes.Length];
        t.HoldDeg = new float[RaceTimes.Length];
        a = Jet(v, t.RaceStart);
        a.Body.Power = 2f;
        float turned = 0f, limitAt = -1f, rateSum = 0f;
        int rateN = 0, k = 0;
        steps = (int)(60f * FlightBody.StepRate);
        var second = new Queue<float>(); // the last second's turn rates, to read the rate through the shake
        for (int i = 0; i < steps; i++)
        {
            Step(a, true);
            float time = (i + 1) * FlightBody.StepTime, rate = a.Body.TurnRate * SimMath.Rad2Deg;
            turned += rate * FlightBody.StepTime;
            while (k < RaceTimes.Length && time >= RaceTimes[k] - 1e-4f) t.FullDeg[k++] = turned;
            if (limitAt < 0f && a.Body.Alpha >= a.Body.Fbw.MaxAlpha - 0.5f * SimMath.Deg2Rad) limitAt = time;
            second.Enqueue(rate); rateSum += rate; rateN++;
            if (rateN > (int)FlightBody.StepRate) { rateSum -= second.Dequeue(); rateN--; }
            if (limitAt < 0f) continue;
            float mean = rateSum / rateN;
            if (t.LimiterTurn == 0f && time >= limitAt + 20f) { t.LimiterTurn = mean; t.LimiterSpeed = a.Speed; }
            else if (t.LimiterTurn > 0f) t.LimiterLaterMax = Math.Max(t.LimiterLaterMax, mean);
        }

        a = Jet(v, t.RaceStart);
        a.Body.Power = 2f;
        float hold = 1f;
        turned = 0f; k = 0;
        steps = (int)(RaceTimes[RaceTimes.Length - 1] * FlightBody.StepRate);
        for (int i = 0; i < steps; i++)
        {
            HoldStep(a, t.SustainedSpeed > 0f ? t.SustainedSpeed : t.CornerSpeed, ref hold);
            float time = (i + 1) * FlightBody.StepTime;
            turned += a.Body.TurnRate * SimMath.Rad2Deg * FlightBody.StepTime;
            while (k < RaceTimes.Length && time >= RaceTimes[k] - 1e-4f) t.HoldDeg[k++] = turned;
        }

        a = Jet(v, 200f);
        Fly(a, 240f, hard: false, throttle: 0f);
        t.CruiseSpeed = a.Speed;
        return t;
    }

    /// <summary>Flies the speed-holding pilot for a while: the mean turn rate (deg/s) and speed over that time.</summary>
    public static void Hold(Aircraft a, float speed, ref float pull, float seconds, out float rate, out float held)
    {
        int steps = (int)(seconds * FlightBody.StepRate);
        rate = held = 0f;
        for (int i = 0; i < steps; i++) { HoldStep(a, speed, ref pull); rate += a.Body.TurnRate; held += a.Speed; }
        rate = rate / steps * SimMath.Rad2Deg;
        held /= steps;
    }

    /// <summary>
    /// One step of the pilot who holds a speed in a level turn: full burner, the bank holding the height as in the hard turn,
    /// the pull eased when slower than <paramref name="speed"/> and tightened when faster (proportional and integral on the
    /// speed error, kept in <paramref name="pull"/>). Faster than the speed with the stick full back, it simply pulls.
    /// </summary>
    public static void HoldStep(Aircraft a, float speed, ref float pull)
    {
        float err = a.Speed - speed;
        pull = SimMath.Clamp01(pull + 0.04f * err * FlightBody.StepTime);
        Step(a, true, stick: SimMath.Clamp01(pull + 0.06f * err));
    }

    /// <summary>Prints the turn-performance table (issue #116) and adds it to the JSON report.</summary>
    public static void PrintTurns(Report report, IReadOnlyList<Variant> jets)
    {
        Console.WriteLine($"TURNS: full stick against holding the speed, {TestAltitude:0} m, start fuel, full burner, holding the height (issue #116)");
        Console.WriteLine($"  bleed: kt/s lost on full stick through the corner; limit: deg/s 20 s after reaching the alpha limit on full stick (and the most after);");
        Console.WriteLine($"  race: degrees turned at {string.Join("/", RaceTimes)} s from {RaceAbove:0} m/s above the corner, full stick | holding the best sustained speed\n");
        Console.WriteLine($"{"jet",-9} {"corner",7} {"peak deg/s",11} {"bleed kt/s",11} {"limit deg/s",12} {"after",6} {"at m/s",7} {"sust deg/s",11} {"at m/s",7} {"race full",14} {"race hold",14} {"cruise",7}");
        foreach (var v in jets)
        {
            var t = MeasureTurns(v);
            string full = string.Join("/", Array.ConvertAll(t.FullDeg, d => d.ToString("0"))), hold = string.Join("/", Array.ConvertAll(t.HoldDeg, d => d.ToString("0")));
            Console.WriteLine($"{v.Name,-9} {t.CornerSpeed,7:0} {t.PeakTurn,11:0.0} {t.Bleed,11:0} {t.LimiterTurn,12:0.0} {t.LimiterLaterMax,6:0.0} {t.LimiterSpeed,7:0} {t.SustainedTurn,11:0.0} {t.SustainedSpeed,7:0} {full,14} {hold,14} {t.CruiseSpeed,7:0}");
            var m = new Dictionary<string, double>
            {
                ["cornerSpeed"] = t.CornerSpeed, ["peakTurnDeg"] = t.PeakTurn, ["peakTurnSpeed"] = t.PeakTurnSpeed, ["bleedKts"] = t.Bleed,
                ["limiterTurnDeg"] = t.LimiterTurn, ["limiterLaterMaxDeg"] = t.LimiterLaterMax, ["limiterSpeed"] = t.LimiterSpeed,
                ["sustainedTurnDeg"] = t.SustainedTurn, ["sustainedSpeed"] = t.SustainedSpeed, ["cruiseSpeed"] = t.CruiseSpeed,
            };
            for (int i = 0; i < RaceTimes.Length; i++) { m[$"fullDeg{RaceTimes[i]:0}"] = t.FullDeg[i]; m[$"holdDeg{RaceTimes[i]:0}"] = t.HoldDeg[i]; }
            report.Add("jets turns", v.Name, "", m);
        }
        Console.WriteLine();
    }

    /// <summary>Prints the performance table and adds it to the JSON report.</summary>
    public static void PrintPerformance(Report report, IReadOnlyList<Variant> jets)
    {
        Console.WriteLine($"JETS: what the physics makes of each variant at {TestAltitude:0} m, start fuel, its missiles and 24 flares, full burner\n");
        Console.WriteLine($"{"jet",-9} {"mass",6} {"kg/m2",6} {"top m/s",8} {"dry m/s",8} {"sust deg/s",11} {"at m/s",7} {"best deg/s",11} {"at m/s",7} {"roll deg/s",11} {"heat",5} {"seeker m",9} {"burner s",9}");
        foreach (var v in jets)
        {
            var p = Measure(v);
            Console.WriteLine($"{v.Name,-9} {p.Mass,6:0} {p.WingLoading,6:0} {p.TopSpeed,8:0} {p.DryTopSpeed,8:0} {p.SustainedTurn,11:0.0} {p.SustainedSpeed,7:0} {p.BestTurn,11:0.0} {p.BestTurnSpeed,7:0} {p.RollRate,11:0} {p.BurnerHeat,5:0.0} {p.SeekerRange,9:0} {p.BurnerSeconds,9:0}");
            report.Add("jets performance", v.Name, "", new Dictionary<string, double>
            {
                ["massKg"] = p.Mass, ["wingLoading"] = p.WingLoading, ["topSpeed"] = p.TopSpeed, ["dryTopSpeed"] = p.DryTopSpeed,
                ["sustainedTurnDeg"] = p.SustainedTurn, ["sustainedSpeed"] = p.SustainedSpeed,
                ["bestTurnDeg"] = p.BestTurn, ["bestTurnSpeed"] = p.BestTurnSpeed, ["rollRateDeg"] = p.RollRate,
                ["burnerHeat"] = p.BurnerHeat, ["seekerRange"] = p.SeekerRange, ["burnerSeconds"] = p.BurnerSeconds,
            });
        }
        Console.WriteLine();
        foreach (var v in jets) if (v.Buys != "-") Console.WriteLine($"  {v.Name}: buys {v.Buys}; pays {v.Pays}");
        Console.WriteLine();
    }
}
