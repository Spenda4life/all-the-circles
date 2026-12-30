using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>What spending energy costs each jet, flown on the flight model: 13,000 ft, full burner, holding the height.</summary>
static class EnergyPrice
{
    const float Kt = 1.94384f, H = LevelTurn.Height;

    static (float V, float Sec, float Lost, float Turned) Turn(Airframe f, FlyByWire c, float kt, float degrees, float seconds, bool off)
    {
        var b = new FlightBody { Frame = f, Fbw = c };
        b.Reset(new Vector3(0f, H, 0f), SimMath.Forward, kt / Kt);
        b.Power = 2f;
        b.Rotation = SimMath.RotateLocal(b.Rotation, Quaternion.CreateFromAxisAngle(SimMath.Forward, -1.3f));
        float E() => b.Position.Y + b.Speed * b.Speed / (2f * SimMath.G);
        float e0 = E(), turned = 0f; int i = 0; Vector3 last = SimMath.Flat(b.Velocity);
        while (turned < degrees / 57.29578f && i * FlightBody.StepTime < seconds)
        {
            b.Input = new PilotInput { Pitch = 1f, Throttle = 1f, OverPull = off };
            b.Step(); i++;
            float up = 1f - (b.Velocity.Y * 0.05f + (b.Position.Y - H) * 0.004f);
            float want = MathF.Acos(Math.Clamp(up / Math.Max(b.G, 1.02f), -0.6f, 1f));
            float roll = Math.Clamp(want - MathF.Atan2(-b.Right.Y, b.Up.Y), -0.01f, 0.01f);
            b.Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(SimMath.SafeNormalize(b.Velocity, b.Forward), -roll) * b.Rotation);
            Vector3 now = SimMath.Flat(b.Velocity); turned += SimMath.Angle(last, now); last = now;
        }
        return (b.Speed, i * FlightBody.StepTime, e0 - E(), turned * 57.29578f);
    }

    static float Back(EmDiagram d, float from, float to)
    {
        float t = 0f;
        for (float v = from; v < to; v += 0.25f) { float p = d.ExcessPower(v + 0.125f, 1f); if (p <= 0f) return 999f; t += (v + 0.125f) * 0.25f / (SimMath.G * p); }
        return t;
    }

    public static int Run()
    {
        foreach (var def in new[] { AircraftDefs.RateJet, AircraftDefs.RadiusJet })
        {
            Airframe f = def.Frame; FlyByWire c = def.Fbw;
            var d = EmDiagram.For(f, c, H, 0f, 0f);
            var b = new FlightBody { Frame = f, Fbw = c, Power = 2f };
            float w = b.Mass * SimMath.G, rho = Atmosphere.Density(H), a = Atmosphere.SpeedOfSound(H);
            Console.WriteLine($"{def.Name}: T/W sea level burner {f.BurnerThrust / w:0.00} dry {f.DryThrust / w:0.00}; made at 13,000 ft clean at 300 kt {b.Thrust(rho, 300 / Kt / a, 0.05f) / w:0.00}");
            Console.WriteLine($"  sustained {d.SustainedRate * 57.3f:0.0} deg/s at {d.SustainedSpeed * Kt:0} kt; corner {d.CornerRate * 57.3f:0.0} at {d.CornerSpeed * Kt:0}; top {d.TopSpeed * Kt:0} kt; 200-400 kt {Back(d, 200 / Kt, 400 / Kt):0.0} s, 300-500 {Back(d, 300 / Kt, 500 / Kt):0.0} s; climb rate at 350 kt {d.ExcessPower(350 / Kt, 1f) * 3.28f:0} ft/s");
            foreach (bool off in new[] { false, true }) foreach (float deg in new[] { 90f, 180f }) foreach (float kt in new[] { 400f, 500f })
            {
                var r = Turn(f, c, kt, deg, 30f, off);
                Console.WriteLine($"  {(off ? "limiter off" : "normal pull")} {deg:0} from {kt:0} kt: {r.Sec:0.0} s, ends {r.V * Kt:0} kt, energy {r.Lost * 3.28f:0} ft, back in {Back(d, r.V, kt / Kt):0.0} s");
            }
            foreach (float kt in new[] { 400f, 500f }) { var r = Turn(f, c, kt, 1e6f, 3f, true); Console.WriteLine($"  limiter off for 3 s from {kt:0} kt: {r.Turned:0} deg, ends {r.V * Kt:0} kt, energy {r.Lost * 3.28f:0} ft, back in {Back(d, r.V, kt / Kt):0.0} s"); }
            string s = ""; foreach (float t in new[] { 5f, 10f, 20f, 40f }) { var r = Turn(f, c, 450f, 1e6f, t, false); s += $" {t:0} s {r.V * Kt:0} kt {r.Turned:0} deg;"; }
            Console.WriteLine($"  normal pull held from 450 kt:{s}");
        }
        return 0;
    }
}
