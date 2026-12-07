using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Harness;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// Harness-only jet variants (issues #21, #58): does a triangle emerge from the physics? Each variant is the default airframe with
/// a few physics numbers changed, buying one thing and paying for it in the same physics. Nothing here is in the game.
/// The tuning file, if any, is applied to the default first, so every variant moves with it.
/// </summary>
static class Jets
{
    public sealed class Variant
    {
        public string Name, Buys, Pays;
        public Func<Airframe, Airframe> Change = f => f;
        /// <summary>Missiles on the pylons (the standard loadout carries 4: two pairs).</summary>
        public int Missiles = 4;
        /// <summary>Changes to the shared missile for this jet's pylons (null: the shared missile itself).</summary>
        public Func<MissileDef, MissileDef> ChangeMissile;

        /// <summary>A copy of the shared airframe with this variant's changes.</summary>
        public Airframe Frame() => Change(FlightDefaults.Frame.Clone());

        /// <summary>Fly this jet: before the match starts, after the world has armed and fuelled it.</summary>
        public void Apply(Aircraft a)
        {
            a.Body.Frame = Frame();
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
            Change = f => { f.WingArea *= 1.25f; f.InducedDrag *= 1.25f; f.EmptyMass += 300f; return f; },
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
    };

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
        public float Mass, WingLoading, TopSpeed, DryTopSpeed, SustainedTurn, SustainedSpeed, BestTurn, BestTurnSpeed, BurnerHeat, SeekerRange, BurnerSeconds;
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

        // Sustained turn: full burner, full aft stick, bank set to hold the height, until speed settles; then averaged.
        a = Jet(v, 250f);
        Fly(a, 60f, hard: true);
        float rate = 0f, speed = 0f;
        int steps = (int)(20f * FlightBody.StepRate);
        for (int i = 0; i < steps; i++) { Step(a, true); rate += a.Body.TurnRate; speed += a.Speed; }
        p.SustainedTurn = rate / steps * SimMath.Rad2Deg;
        p.SustainedSpeed = speed / steps;
        return p;
    }

    static Aircraft Jet(Variant v, float speed)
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
    static void Step(Aircraft a, bool hard, float throttle = 1f)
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
            input.Pitch = 1f;
            input.Roll = SimMath.Clamp(3f * (want - bank), -1f, 1f);
        }
        else input.Pitch = SimMath.Clamp(-0.02f * climb - 0.002f * high, -0.5f, 0.5f);
        b.Input = input;
        b.Fuel = a.StartFuel;
        b.Step();
    }

    /// <summary>Prints the performance table and adds it to the JSON report.</summary>
    public static void PrintPerformance(Report report)
    {
        Console.WriteLine($"JETS: what the physics makes of each variant at {TestAltitude:0} m, start fuel, its missiles and 24 flares, full burner\n");
        Console.WriteLine($"{"jet",-9} {"mass",6} {"kg/m2",6} {"top m/s",8} {"dry m/s",8} {"sust deg/s",11} {"at m/s",7} {"best deg/s",11} {"at m/s",7} {"heat",5} {"seeker m",9} {"burner s",9}");
        foreach (var v in All)
        {
            var p = Measure(v);
            Console.WriteLine($"{v.Name,-9} {p.Mass,6:0} {p.WingLoading,6:0} {p.TopSpeed,8:0} {p.DryTopSpeed,8:0} {p.SustainedTurn,11:0.0} {p.SustainedSpeed,7:0} {p.BestTurn,11:0.0} {p.BestTurnSpeed,7:0} {p.BurnerHeat,5:0.0} {p.SeekerRange,9:0} {p.BurnerSeconds,9:0}");
            report.Add("jets performance", v.Name, "", new Dictionary<string, double>
            {
                ["massKg"] = p.Mass, ["wingLoading"] = p.WingLoading, ["topSpeed"] = p.TopSpeed, ["dryTopSpeed"] = p.DryTopSpeed,
                ["sustainedTurnDeg"] = p.SustainedTurn, ["sustainedSpeed"] = p.SustainedSpeed,
                ["bestTurnDeg"] = p.BestTurn, ["bestTurnSpeed"] = p.BestTurnSpeed,
                ["burnerHeat"] = p.BurnerHeat, ["seekerRange"] = p.SeekerRange, ["burnerSeconds"] = p.BurnerSeconds,
            });
        }
        Console.WriteLine();
        foreach (var v in All) if (v.Buys != "-") Console.WriteLine($"  {v.Name}: buys {v.Buys}; pays {v.Pays}");
        Console.WriteLine();
    }
}
