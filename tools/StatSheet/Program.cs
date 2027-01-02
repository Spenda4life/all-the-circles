using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// Every number on a jet's stat sheet (sheet.py draws it), measured on the sim this is compiled with: read off the jet's own
/// settings, worked out from its thrust, lift and drag in level flight, or flown on the flight model through the stick.
/// Prints JSON: feet, knots (true airspeed), pounds, degrees. It only uses what other versions of the sim have too.
/// </summary>
static class Program
{
    private const float Kt = 1.943844f, Ft = 3.28084f, Lb = 2.204623f, Deg = SimMath.Rad2Deg;
    private const float FightHeight = 13000f / Ft; // where the circle fight pictures are flown too
    private const float FullDry = 0.6f;            // FlightBody.Engine: the rest of the throttle's travel lights the burner

    /// <summary>The real jets' sheets: a full pull goes to their own limiter, not to the game's best held turn.</summary>
    private static bool FixedPull;

    private sealed class Jet
    {
        public AircraftDef Def; public float Height, Rho, Sound;
        public FlightBody Body(float power) { var b = new FlightBody { Frame = Def.Frame, Fbw = Def.Fbw, Power = power }; b.Position.Y = Height; return b; }

        /// <summary>m/s² along the path, and g across it, in level flight at this angle of attack.</summary>
        public (float Along, float G) At(FlightBody b, float v, float alpha)
        {
            float mach = v / Sound, qs = 0.5f * Rho * v * v * b.Frame.WingArea, thrust = b.Thrust(Rho, mach, alpha);
            float cl = b.Frame.CL(new AeroState { Alpha = alpha, Mach = mach, Attached = b.Frame.Lift.SteadyAttached(alpha) });
            return ((thrust * MathF.Cos(alpha) - qs * b.DragCoefficient(alpha, 0f, mach)) / b.Mass, (qs * cl + thrust * MathF.Sin(alpha)) / (b.Mass * SimMath.G));
        }

        /// <summary>m/s² it gains flying straight and level at this speed; NaN when too slow to.</summary>
        public float Gain(FlightBody b, float v)
        {
            float lo = 0f, hi = b.Frame.Lift.CriticalAngle;
            if (At(b, v, hi).G < 1f) return float.NaN;
            for (int i = 0; i < 25; i++) { float mid = 0.5f * (lo + hi); if (At(b, v, mid).G < 1f) lo = mid; else hi = mid; }
            return At(b, v, hi).Along;
        }

        /// <summary>g of the hardest normal pull this power holds without losing speed or height; 0 when it can't hold level flight.</summary>
        public float HeldG(FlightBody b, float v)
        {
            float lo = 0f, hi = b.PullLimit;
            if (At(b, v, 0f).Along < 0f) return 0f;
            if (At(b, v, hi).Along >= 0f) lo = hi;
            else for (int i = 0; i < 25; i++) { float mid = 0.5f * (lo + hi); if (At(b, v, mid).Along >= 0f) lo = mid; else hi = mid; }
            return Math.Min(At(b, v, lo).G, b.Fbw.MaxG);
        }
    }

    private static Jet At(AircraftDef d, float height) => new Jet { Def = d, Height = height, Rho = Atmosphere.Density(height), Sound = Atmosphere.SpeedOfSound(height) };

    private static object Turn(float v, float rate, float g) => new { kt = v * Kt, rate = rate * Deg, ft = v / rate * Ft, g };

    private static (object Fastest, object Tightest, float Fast, float Tight, List<float[]> Curve) Held(Jet j, float power)
    {
        var b = j.Body(power);
        (float V, float Rate, float G) fast = default, tight = default;
        var curve = new List<float[]>();
        for (float v = 40f; v < 700f; v += 0.5f)
        {
            float g = j.HeldG(b, v), rate = EmDiagram.TurnRate(g, v);
            if (g <= 1f) continue;
            if (rate > fast.Rate) fast = (v, rate, g);
            if (tight.V == 0f || rate / v > tight.Rate / tight.V) tight = (v, rate, g);
            if (v % 5f == 0f) curve.Add(new[] { v * Kt, rate * Deg });
        }
        return (Turn(fast.V, fast.Rate, fast.G), Turn(tight.V, tight.Rate, tight.G), fast.V, tight.V, curve);
    }

    /// <summary>A level turn flown on the flight model: full stick, the height held by the bank.</summary>
    private sealed class Flown
    {
        public readonly FlightBody B;
        private readonly float _height; private readonly bool _over; private readonly float _throttle;
        private float _pull = 1f, _lastAlpha;
        public Flown(Jet j, float speed, float throttle, bool over)
        {
            (_height, _over, _throttle) = (j.Height, over, throttle);
            B = new FlightBody { Frame = j.Def.Frame, Fbw = j.Def.Fbw };
            B.Reset(new Vector3(0f, j.Height, 0f), SimMath.Forward, speed);
            B.Power = throttle > FullDry ? 2f : 1f;
            _lastAlpha = B.Alpha;
        }
        public void Step()
        {
            // Limiter off, the stick is eased to stay at the edge of the stall, as a good pilot does.
            if (_over)
            {
                float rising = (B.Alpha - _lastAlpha) / FlightBody.StepTime;
                _pull = Math.Clamp(_pull + (B.Fbw.MaxAlpha - B.Alpha - 0.25f * rising) * 8f * FlightBody.StepTime, 0f, 1f);
                _lastAlpha = B.Alpha;
            }
            B.Input = new PilotInput { Pitch = _pull, Throttle = _throttle, OverPull = _over, HoldTurn = !_over && !FixedPull };
            B.Step();
            // The bank that holds the height, set straight about the flight path: rolling is not what is measured.
            float up = 1f - (B.Velocity.Y * 0.05f + (B.Position.Y - _height) * 0.004f);
            float want = MathF.Acos(Math.Clamp(up / Math.Max(B.G, 1.02f), -0.6f, 1f));
            float roll = Math.Clamp(want - MathF.Atan2(-B.Right.Y, B.Up.Y), -0.01f, 0.01f);
            B.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(SimMath.SafeNormalize(B.Velocity, B.Forward), -roll) * B.Rotation);
        }
        /// <summary>Speed, turn rate and g over the next <paramref name="seconds"/>, averaged.</summary>
        public (float V, float Rate, float G) Mean(float seconds)
        {
            int n = (int)(seconds * FlightBody.StepRate); float v = 0f, g = 0f, turned = 0f; Vector3 last = SimMath.Flat(B.Velocity);
            for (int i = 0; i < n; i++) { Step(); v += B.Speed; g += B.G; var now = SimMath.Flat(B.Velocity); turned += MathF.Atan2(MathF.Abs(last.X * now.Z - last.Z * now.X), Vector3.Dot(last, now)); last = now; }
            return (v / n, turned / seconds, g / n);
        }
    }

    /// <summary>What a full pull settles at, held for a minute and a half from this speed (m/s): which gate catches it depends on the speed. 1.3 x the tightest turn is near the Radius gate; much slower without the burner the radius jet does not get up to it.</summary>
    private static object Settles(Jet j, float throttle, float from)
    {
        var f = new Flown(j, from, throttle, false);
        f.Mean(90f);
        var (v, rate, g) = f.Mean(20f);
        return Turn(v, rate, g);
    }

    /// <summary>The hardest turn: pulls begun at every speed on full burner, and the fastest tenth of a second of each.</summary>
    private static (object Best, List<float[]> Curve) Hardest(Jet j, bool over)
    {
        (float V, float Rate, float G) best = default;
        var curve = new List<float[]>();
        for (float kt = 120f; kt <= 900f; kt += 10f)
        {
            var f = new Flown(j, kt / Kt, 1f, over);
            (float V, float Rate, float G) top = default;
            for (int i = 0; i < 30; i++) { var m = f.Mean(0.1f); if (!f.B.InStall && m.Rate > top.Rate) top = m; }
            curve.Add(new[] { top.V * Kt, top.Rate * Deg });
            if (top.Rate > best.Rate) best = top;
        }
        return (Turn(best.V, best.Rate, best.G), curve);
    }

    private static object TopSpeed(Jet j)
    {
        var b = j.Body(2f);
        float top = 0f;
        for (float v = 60f; v < 1000f; v += 0.5f) if (j.Gain(b, v) >= 0f) top = v;
        return new { kt = top * Kt, mach = top / j.Sound };
    }

    private static object Climb(Jet j, float power)
    {
        var b = j.Body(power); float best = 0f, at = 0f;
        for (float v = 40f; v < 700f; v += 1f) { float up = j.Gain(b, v) * v / SimMath.G; if (up > best) (best, at) = (up, v); }
        return new { fpm = best * Ft * 60f, kt = at * Kt };
    }

    /// <summary>s from one speed (kt) to the other, straight and level; null if it never gets there.</summary>
    private static float? SpeedUp(Jet j, float power, float from, float to)
    {
        var b = j.Body(power); float v = from / Kt, t = 0f;
        while (v < to / Kt) { float a = j.Gain(b, v); if (!(a > 0.01f)) return null; v += a * 0.01f; t += 0.01f; }
        return t;
    }

    private static float Roll(Jet j, float kt)
    {
        var b = new FlightBody { Frame = j.Def.Frame, Fbw = j.Def.Fbw }; float most = 0f;
        b.Reset(new Vector3(0f, j.Height, 0f), SimMath.Forward, kt / Kt);
        for (int i = 0; i < 2 * FlightBody.StepRate; i++) { b.Input = new PilotInput { Roll = 1f, Throttle = FullDry }; b.Step(); most = Math.Max(most, b.RollRate); }
        return most * Deg;
    }

    private static object Measure(AircraftDef d)
    {
        Airframe f = d.Frame; FlyByWire c = d.Fbw; Jet j = At(d, FightHeight);
        var held = Held(j, 2f); var dry = Held(j, 1f); var on = Hardest(j, false); var off = Hardest(j, true);
        float weight = f.EmptyMass * Lb, n = f.EmptyMass * SimMath.G;
        return new
        {
            weight, wing = f.WingArea * Ft * Ft, loading = weight / (f.WingArea * Ft * Ft), kg = f.EmptyMass,
            dryThrust = f.DryThrust / 4.448222f, burnerThrust = f.BurnerThrust / 4.448222f, dryRatio = f.DryThrust / n, burnerRatio = f.BurnerThrust / n,
            gOn = c.MaxG, gOff = c.MaxG * c.OverG, critical = f.Lift.CriticalAngle * Deg, pull = c.PullShare * f.Lift.CriticalAngle * Deg, edge = c.MaxAlpha * Deg, stall = f.BreakAngle * Deg,
            held = new { fastest = held.Fastest, tightest = held.Tightest }, heldDry = new { fastest = dry.Fastest, tightest = dry.Tightest },
            settles = new { rate = Settles(j, 1f, held.Fast), radius = Settles(j, 1f, 1.3f * held.Tight) },
            settlesDry = new { rate = Settles(j, FullDry, dry.Fast), radius = Settles(j, FullDry, 1.3f * dry.Tight) }, on = on.Best, off = off.Best,
            top = TopSpeed(j), climb = Climb(At(d, 0f), 2f), climbDry = Climb(At(d, 0f), 1f),
            speedUp = SpeedUp(j, 2f, 250f, 400f), speedUpDry = SpeedUp(j, 1f, 250f, 400f), roll = Roll(j, 350f),
            heights = new[] { 0f, 15000f, 30000f }.Select(ft => { var h = At(d, ft / Ft); var t = Held(h, 2f); return new { ft, fastest = t.Fastest, tightest = t.Tightest, top = TopSpeed(h) }; }).ToArray(),
            missiles = d.Missiles, flares = d.Flares,
            curves = new { held = held.Curve, on = on.Curve, off = off.Curve },
        };
    }

    private static void Main(string[] args)
    {
        FixedPull = args.Contains("fixed");
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.WriteLine(JsonSerializer.Serialize(new { rate = Measure(AircraftDefs.RateJet), radius = Measure(AircraftDefs.RadiusJet) },
            new JsonSerializerOptions { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals }));
    }
}
