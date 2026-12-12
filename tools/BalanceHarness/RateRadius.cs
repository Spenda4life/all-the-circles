using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// Rate against radius (thread probe): each jet's turn curve, then a scripted level-turn race from a neutral pass flown
/// one-circle and two-circle. No bots: each jet flies a fixed turn, so the geometry alone says who points first.
/// </summary>
static class RateRadius
{
    const float H = Jets.TestAltitude;

    public static void Run(IReadOnlyList<Jets.Variant> jets)
    {
        Console.WriteLine("TURN CURVES at 4,000 m, start fuel: instantaneous (alpha or g limit) and sustained (full burner, holding the speed)");
        Console.WriteLine($"{"jet",-9} {"speed",5}  {"inst deg/s",10} {"radius m",8}  {"sust deg/s",10} {"radius m",8}");
        foreach (var v in jets)
        {
            var probe = Jets.Jet(v, 200f);
            var b = probe.Body;
            Console.WriteLine($"{v.Name,-9} corner {b.BestTurnSpeed:0} m/s, mass {b.Mass:0} kg, wing loading {b.Mass / b.Frame.WingArea:0} kg/m2, g limit {b.Fbw.MaxG}");
            for (float s = 100f; s <= 280f; s += 20f)
            {
                float rho = Atmosphere.Density(H);
                float n = Math.Min(b.Fbw.MaxG, 0.5f * rho * s * s * b.Frame.WingArea * b.LiftCoefficient(b.Fbw.MaxAlpha) / (b.Mass * SimMath.G));
                float inst = n > 1f ? SimMath.G * MathF.Sqrt(n * n - 1f) / s : 0f;
                var a = Jets.Jet(v, s);
                a.Body.Power = 2f;
                float pull = 0.5f;
                Jets.Hold(a, s, ref pull, 25f, out _, out _);
                Jets.Hold(a, s, ref pull, 8f, out float sr, out float held);
                string sus = Math.Abs(held - s) < 3f ? $"{sr,10:0.0} {s / (sr * SimMath.Deg2Rad),8:0}" : $"{"can't hold",19}";
                Console.WriteLine($"{"",-9} {s,5:0}  {inst * SimMath.Rad2Deg,10:0.0} {(inst > 0 ? s / inst : 0),8:0}  {sus}");
            }
        }

        if (Environment.GetEnvironmentVariable("NORACE") != null) return;
        foreach (float v0 in new[] { 160f, 200f, 240f })
            foreach (float lateral in new[] { 300f, 900f })
            {
                Console.WriteLine($"\nRACE from a neutral pass: both at {v0:0} m/s, {lateral:0} m apart, level, full burner. Seconds until the nose is within 10 deg of the other jet inside 1,500 m (- = not in 90 s).");
                for (int i = 0; i < jets.Count; i++)
                    for (int j = i + 1; j < jets.Count; j++)
                        Race(jets[i], jets[j], v0, lateral);
            }
    }

    enum Rule { Pull, Hold }

    static void Race(Jets.Variant p, Jets.Variant q, float v0, float lateral)
    {
        Console.WriteLine($"  {p.Name} v {q.Name}           {"pilots",-12} {p.Name + " first",12} {q.Name + " first",12}  winner");
        foreach (var (geo, pTurn, qTurn) in new[] { ("two-circle", 1, 1), ($"one-circle, {q.Name} turns away", 1, -1), ($"one-circle, {p.Name} turns away", -1, 1) })
            foreach (var pr in new[] { Rule.Pull, Rule.Hold })
                foreach (var qr in new[] { Rule.Pull, Rule.Hold })
                {
                    var (tp, tq) = Fly(p, q, v0, lateral, pTurn, qTurn, pr, qr);
                    string win = tp < tq ? p.Name : tq < tp ? q.Name : "-";
                    Console.WriteLine($"  {geo,-34} {pr + "/" + qr,-12} {Fmt(tp),12} {Fmt(tq),12}  {win}");
                }
    }

    static string Fmt(float t) => t < 1e6f ? t.ToString("0.0") : "-";

    /// <summary>The pair abeam on opposite headings. turn +1: toward the other jet (both toward: two-circle), -1: away.</summary>
    static (float, float) Fly(Jets.Variant pv, Jets.Variant qv, float v0, float lateral, int pTurn, int qTurn, Rule pr, Rule qr)
    {
        var p = Jets.Jet(pv, v0); var q = Jets.Jet(qv, v0);
        p.Body.Reset(new Vector3(-lateral / 2f, H, 0f), new Vector3(0, 0, 1), v0);
        q.Body.Reset(new Vector3(lateral / 2f, H, 0f), new Vector3(0, 0, -1), v0);
        foreach (var a in new[] { p, q }) { a.Body.Fuel = a.StartFuel; a.Body.Power = 2f; }
        // Toward the other: p heads +z with q at +x, which is its right; q heads -z with p at -x, also its right.
        int pDir = pTurn, qDir = qTurn;
        float pSus = SustainedSpeed(pv), qSus = SustainedSpeed(qv);
        float pPull = 1f, qPull = 1f, tp = float.MaxValue, tq = float.MaxValue;
        int steps = (int)(90f * FlightBody.StepRate);
        for (int i = 0; i < steps && (tp == float.MaxValue || tq == float.MaxValue); i++)
        {
            Turn(p, pDir, pr, pSus, ref pPull);
            Turn(q, qDir, qr, qSus, ref qPull);
            float t = (i + 1) * FlightBody.StepTime;
            if (tp == float.MaxValue && Pointing(p, q)) tp = t;
            if (tq == float.MaxValue && Pointing(q, p)) tq = t;
        }
        return (tp, tq);
    }

    static readonly Dictionary<string, float> _sus = new Dictionary<string, float>();
    static float SustainedSpeed(Jets.Variant v)
    {
        lock (_sus)
        {
            if (!_sus.TryGetValue(v.Name, out float s)) { Jets.BestSustained(v, out _, out s); _sus[v.Name] = s; }
            return s;
        }
    }

    static bool Pointing(Aircraft a, Aircraft o)
    {
        var d = o.Position - a.Position;
        return d.Length() < 1500f && SimMath.Angle(a.Forward, d) < 10f * SimMath.Deg2Rad;
    }

    /// <summary>A level turn to the right (dir +1) or left (-1): full stick, or the stick that holds the jet's best sustained speed.</summary>
    static void Turn(Aircraft a, int dir, Rule rule, float sus, ref float pull)
    {
        var b = a.Body;
        float stick = 1f;
        if (rule == Rule.Hold)
        {
            float err = a.Speed - sus;
            pull = SimMath.Clamp01(pull + 0.04f * err * FlightBody.StepTime);
            stick = SimMath.Clamp01(pull + 0.06f * err);
        }
        float climb = b.Velocity.Y, high = b.Position.Y - H;
        float bank = MathF.Atan2(-b.Right.Y, b.Up.Y);
        float g = Math.Max(b.G, 1.01f);
        float want = dir * (MathF.Acos(1f / g) + SimMath.Clamp(0.004f * climb + 0.0005f * high, -0.3f, 0.3f));
        b.Input = new PilotInput { Throttle = 1f, Pitch = stick, Roll = SimMath.Clamp(3f * (want - bank), -1f, 1f) };
        b.Fuel = a.StartFuel;
        b.Step();
    }
}
static class RateRadiusCheck
{
    public static void Dir()
    {
        var v = Jets.All[0];
        var a = Jets.Jet(v, 200f);
        a.Body.Reset(new Vector3(0, Jets.TestAltitude, 0), new Vector3(0, 0, 1), 200f);
        a.Body.Power = 2f;
        for (int i = 0; i < 3 * (int)FlightBody.StepRate; i++)
        {
            var b = a.Body;
            float bank = MathF.Atan2(-b.Right.Y, b.Up.Y), g = Math.Max(b.G, 1.01f);
            b.Input = new PilotInput { Throttle = 1f, Pitch = 1f, Roll = SimMath.Clamp(3f * (MathF.Acos(1f / g) - bank), -1f, 1f) };
            b.Step();
        }
        Console.WriteLine($"dir +1 after 3 s heading +z from x=0: x = {a.Body.Position.X:0}");
    }
}
