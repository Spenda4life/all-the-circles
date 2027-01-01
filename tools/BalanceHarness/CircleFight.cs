using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// The two jets themselves in a classic one-circle and a classic two-circle fight: they pass head on, level, at the same height, each
/// at its own preferred speed, and turn. No bots, no weapons, no seeds, so the same jets always give the same fight. circles_gif.py draws it.
///   ... -- circlefight [out.json] [kt=0] [ft=13000] [secs=40] [over=0] [fly=dry|burner|max]
/// Preferred speed (owner's ask, 2026-12-31), from each version's own turn numbers at this height: the rate jet's best held turn; the
/// radius jet's corner, where its circle is tightest. The same for both fights. kt= passes both at that speed instead.
/// One rule for both jets, on the normal pull and through the stick. One-circle: the full pull, throttle back while faster than
/// the corner (where the circle is tightest) and burner when slower. Two-circle: burner, and the pull that settles at the speed
/// which gets this jet through a full circle soonest, found for each jet flying alone; throttle back only to get down to it. over= holds the override
/// that long from the pass, in both fights.
/// fly= has both jets do the same in both fights instead (owner's ask): the full normal pull held all the way, at full dry power or on
/// the burner; or max, everything they have: burner and override, the stick eased only to stay short of the stall.
/// </summary>
static class CircleFight
{
    private const float Kt = 1.94384f, Ft = 3.28084f, Deg = SimMath.Rad2Deg;
    private const float Dry = 0.6f; // FlightBody.Engine: the rest of the travel lights the burner
    /// <summary>The normal pull is the game's, which finds the best held turn; CIRCLE_PULL=fixed flies the old fixed limit.</summary>
    private static readonly bool BestTurn = Environment.GetEnvironmentVariable("CIRCLE_PULL") != "fixed";
    private const int Every = 12; // steps a sample: 20 a second

    private sealed class Pilot
    {
        public readonly FlightBody Body;
        private readonly int _side;
        private readonly float _height, _over;
        /// <summary>m/s the two-circle turn settles at; 0 flies the one-circle turn.</summary>
        private readonly float _hold;
        private readonly float _corner;
        private float _pull = 1f, _lastSpeed, _time;
        /// <summary>The throttle to keep instead of the one the turn asks for: 0.6 is full dry power, 1 full burner.</summary>
        private readonly float? _fixed;
        /// <summary>With the override: ease the stick to stay at <see cref="FlyByWire.MaxAlpha"/>, the most angle that doesn't stall the wing.</summary>
        public bool Edge;
        private float _lastAlpha;
        public float Turned;

        public Pilot(AircraftDef d, Vector3 at, float heading, float speed, int side, float hold, float over, float? fixedThrottle = null)
        {
            _fixed = fixedThrottle;
            (_side, _height, _hold, _over) = (side, at.Y, hold, over);
            Body = new FlightBody { Frame = d.Frame, Fbw = d.Fbw };
            Body.Reset(at, new Vector3(MathF.Sin(heading), 0f, MathF.Cos(heading)), speed);
            Body.Power = fixedThrottle == Dry ? 1f : 2f;
            _lastSpeed = speed;
            _corner = EmDiagram.For(d.Frame, d.Fbw, at.Y, 0f, 0f).CornerSpeed;
        }

        public void Step()
        {
            var b = Body;
            float dt = FlightBody.StepTime, throttle = 1f;
            bool over = _time < _over;
            if (_hold > 0f)
            {
                // Faster than the target speed comes off, slower it comes back, over about 3 s; the pull follows.
                float gain = (b.Speed - _lastSpeed) / dt, want = Math.Clamp((_hold - b.Speed) / 3f, -30f, 6f);
                if (_time > 0.5f) _pull = Math.Clamp(_pull + (gain - want) * 0.08f * dt, 0.2f, 1f);
                // The full pull alone doesn't slow a jet that is at its g limit, so throttle does.
                if (_pull > 0.99f) throttle = Math.Clamp((_hold - b.Speed) * 0.1f + 1f, -1f, 1f);
            }
            else throttle = Math.Clamp((_corner - b.Speed) * 0.1f, -1f, 1f);
            if (Edge)
            {
                float rising = (b.Alpha - _lastAlpha) / dt;
                _pull = Math.Clamp(_pull + (b.Fbw.MaxAlpha - b.Alpha - 0.25f * rising) * 8f * dt, 0f, 1f);
                _lastAlpha = b.Alpha;
            }
            _lastSpeed = b.Speed;
            // The bank that holds the height at this g, flown with the stick.
            float up = 1f - (b.Velocity.Y * 0.05f + (b.Position.Y - _height) * 0.004f);
            float bank = _side * MathF.Acos(Math.Clamp(up / Math.Max(b.G, 1.02f), -0.6f, 1f));
            float off = bank - MathF.Atan2(-b.Right.Y, b.Up.Y);
            b.Input = new PilotInput { Pitch = over && !Edge ? 1f : _pull, Throttle = _fixed ?? throttle, OverPull = over, HoldTurn = BestTurn && !over, Roll = Math.Clamp(off * 2.5f, -1f, 1f) };
            Vector3 was = SimMath.Flat(b.Velocity);
            b.Step();
            Turned += SimMath.Angle(was, SimMath.Flat(b.Velocity)) * Deg;
            _time += dt;
        }
    }

    /// <summary>m/s: the speed to settle at that takes this jet through 360 degrees soonest, flying alone.</summary>
    private static float BestHold(AircraftDef d, float speed, float height, float over)
    {
        var tries = Enumerable.Range(0, 26).Select(i => 110f + 10f * i).ToArray();
        var took = new int[tries.Length];
        Parallel.For(0, tries.Length, i =>
        {
            var p = new Pilot(d, new Vector3(0f, height, 0f), 0f, speed, 1, tries[i], over);
            while (p.Turned < 360f && took[i] < 60 * FlightBody.StepRate) { p.Step(); took[i]++; }
        });
        return tries[Array.IndexOf(took, took.Min())];
    }

    public static int Run(string[] args)
    {
        float O(string k, float d) => args.FirstOrDefault(x => x.StartsWith(k + "=")) is { } s ? float.Parse(s[(k.Length + 1)..], CultureInfo.InvariantCulture) : d;
        float kt = O("kt", 0f), ft = O("ft", 13000f), secs = O("secs", 40f), over = O("over", 0f);
        float height = ft / Ft;
        string fly = args.FirstOrDefault(a => a.StartsWith("fly="))?[4..] ?? "";
        if (fly is not ("" or "dry" or "burner" or "max")) throw new ArgumentException("fly=dry, burner or max");
        foreach (var d in new[] { AircraftDefs.RateJet, AircraftDefs.RadiusJet })
        {
            var b = new FlightBody { Frame = d.Frame, Fbw = d.Fbw }; b.Reset(new Vector3(0f, height, 0f), SimMath.Forward, 200f); b.Power = 2f; b.Input = new PilotInput { Throttle = 1f, HoldTurn = true, Pitch = 1f }; b.Step();
            var g = b.BestHeld; float W(HeldTurn.Best t) => EmDiagram.TurnRate(t.G, t.Speed) * Deg;
            Console.WriteLine(FormattableString.Invariant($"GATES {d.Name}: Rate {g.Rate.Speed * Kt:0} kt {W(g.Rate):0.0} deg/s {g.Rate.Speed / W(g.Rate) * Deg * Ft:0} ft, switch {g.Switch * Kt:0}, Radius {g.Radius.Speed * Kt:0} kt {W(g.Radius):0.0} deg/s {g.Radius.Speed / W(g.Radius) * Deg * Ft:0} ft"));
        }
        float? power = fly == "" ? null : fly == "dry" ? Dry : 1f;
        if (fly == "max") over = 1000f;
        var defs = new[] { AircraftDefs.RateJet, AircraftDefs.RadiusJet };
        var turns = defs.Select(d => EmDiagram.For(d.Frame, d.Fbw, height, 0f, 0f)).ToArray();
        var speed = O("kt0", 0f) > 0f ? new[] { O("kt0", 0f) / Kt, O("kt1", 0f) / Kt } : kt > 0f ? new[] { kt / Kt, kt / Kt } : new[] { turns[0].SustainedSpeed, turns[1].CornerSpeed };
        var json = new StringBuilder(FormattableString.Invariant($"{{\"kt\":[{speed[0] * Kt:0.0},{speed[1] * Kt:0.0}],\"asked\":{kt},\"ft\":{ft},\"secs\":{secs},\"over\":{(fly == "" ? over : 0f)},\"fly\":\"{fly}\",\"fights\":{{"));
        foreach (string kind in new[] { "one", "two" })
        {
            var hold = defs.Select((d, k) => kind == "two" && fly == "" ? BestHold(d, speed[k], height, over) : 0f).ToArray();
            // Nose to nose on one line, passing at 0. Both turn the same way over the ground in a one-circle fight, and each to its own right in a two-circle fight.
            var p = new[]
            {
                new Pilot(defs[0], new Vector3(0f, height, 0f), 0f, speed[0], 1, hold[0], over, power) { Edge = fly == "max" },
                new Pilot(defs[1], new Vector3(0f, height, 0f), MathF.PI, speed[1], kind == "two" ? 1 : -1, hold[1], over, power) { Edge = fly == "max" },
            };
            json.Append(kind == "one" ? "" : ",").Append($"\"{kind}\":[");
            var text = new StringBuilder(FormattableString.Invariant($"{kind}-circle, pass at {speed[0] * Kt:0} v {speed[1] * Kt:0} kt, {ft:0} ft"));
            if (kind == "two" && fly == "") text.Append(FormattableString.Invariant($"; settling at {hold[0] * Kt:0} v {hold[1] * Kt:0} kt"));
            text.AppendLine();
            int steps = (int)(secs * FlightBody.StepRate);
            for (int i = 0; i <= steps; i++)
            {
                if (i % Every == 0)
                {
                    if (i > 0) json.Append(',');
                    json.Append('[');
                    string line = FormattableString.Invariant($"{i * FlightBody.StepTime,5:0.0} s");
                    for (int k = 0; k < 2; k++)
                    {
                        var b = p[k].Body; var gap = p[1 - k].Body.Position - b.Position;
                        // Seen from above, as drawn: slow and deep in the pull the nose rides 10 degrees over the path, and would count or not by chance.
                        float off = i == 0 ? 180f : SimMath.Angle(SimMath.Flat(b.Forward), SimMath.Flat(gap)) * Deg;
                        json.Append(k == 0 ? "" : ",").Append(FormattableString.Invariant($"[{b.Position.X:0.0},{b.Position.Z:0.0},{b.Forward.X:0.000},{b.Forward.Z:0.000},{b.Speed * Kt:0.0},{b.TurnRate * Deg:0.00},{p[k].Turned:0.0},{off:0.0},{b.Position.Y * Ft:0},{b.G:0.00},{(b.InStall ? 1 : 0)}]"));
                        line += FormattableString.Invariant($"  | {b.Speed * Kt,4:0} kt {b.G,4:0.0} g {b.TurnRate * Deg,5:0.0} deg/s {p[k].Turned,4:0} round, {off,4:0} off, {b.Speed / Math.Max(b.TurnRate, 0.01f) * Ft,5:0} ft radius, {(b.Position.Y - height) * Ft,4:0} ft up{(b.InStall ? " STALL" : "")}");
                    }
                    json.Append(']');
                    if (i % (2 * (int)FlightBody.StepRate) == 0) text.AppendLine(line);
                }
                if (i < steps) { p[0].Step(); p[1].Step(); }
            }
            json.Append(']');
            Console.Write(text);
        }
        json.Append("}}");
        if (args.Skip(1).FirstOrDefault(a => !a.Contains('=')) is { } path) File.WriteAllText(path, json.ToString());
        return 0;
    }
}
