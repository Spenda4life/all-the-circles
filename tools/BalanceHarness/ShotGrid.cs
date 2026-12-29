using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// One missile at one turning jet, over a grid of ranges, aspects and turns, and what the turn takes off its lock under each
/// rule (owner's ask, 2026-12-29). A missile flies the same whatever its lock until that is gone, so every shot is flown once
/// and all the rules read the same flight. No flares, and no heat.
/// </summary>
static class ShotGrid
{
    const float NM = 1852f, Knots = 1.94384f, Feet = 3.28084f, StartLock = 100f, Speed = 420f / Knots;
    static readonly float[] Ranges = { 0.5f, 1f, 2f, 3f, 5f, 8f };
    static readonly string[] Aspects = { "From behind", "Across", "Head-on" };

    /// <summary>One step of a missile's flight: its age, distance to the jet, the g it needs and the most it can make.</summary>
    public readonly record struct Moment(float Age, float Distance, float Need, float Most, float Mach, float Tgo);
    public sealed record Flight(string End, List<Moment> Path);
    /// <summary>Lock a second taken at a moment.</summary>
    public sealed record Rule(string Name, string Words, Func<Moment, float> Taken);

    public static readonly Rule[] Rules =
    {
        new("0.8.0", "share of the most it can pull just then", m => 100f * Sq(Math.Min(m.Need / m.Most, 1f))),
        new("With distance", "g it needs / 20, and the distance", m => 100f * Sq(Math.Min(m.Need / 20f, 1f)) / (1f + Sq(Math.Max(m.Distance / NM - 0.5f, 0f) / 0.5f))),
        new("G alone", "g it needs / 20, no distance", m => 100f * Sq(Math.Min(m.Need / 20f, 1f))),
        new("The game", $"(g it needs / {WeaponDefs.Lock.PullG:0.#}) cubed, no distance", m => World.PullTaken(m.Need)), // the live rule, with a tuning file's values
    };
    static float Sq(float x) => x * x;

    /// <summary>What a turn does, by name: a steady g on a level circle, or a real jet's full pull on dry power.</summary>
    sealed record Turn(string Name, float G, AircraftType? Jet, float LateSeconds = 0f);
    static readonly Turn[] Turns =
    {
        new("2 G", 2f, null), new("5 G", 5f, null), new("10 G", 10f, null),
        new("Rate jet, all it has", 0f, AircraftType.RateJet), new("Radius jet, all it has", 0f, AircraftType.RadiusJet),
        new("Rate jet, last 3 s", 0f, AircraftType.RateJet, 3f), new("Radius jet, last 3 s", 0f, AircraftType.RadiusJet, 3f),
    };

    sealed class Pull : IPilot
    {
        public bool On;
        public void Think(World world, Aircraft self, float dt, ref ControlInput input) { input.Throttle = 0f; input.Pitch = On ? 1f : 0f; }
    }

    static Flight Fly(int aspect, Turn turn, float nm, float feet)
    {
        float h = feet / Feet;
        Vector3 at = new(0, h, nm * NM), way = aspect == 0 ? SimMath.Forward : aspect == 1 ? SimMath.Right : -SimMath.Forward;
        // Across, it turns into the shot, as a defender does.
        float side = 1f; // to its right: for a jet flying +X that is toward the shooter at the origin
        Vector3 pos = at, vel = way * Speed;
        World w = null; Aircraft jet = null; Pull pilot = null;
        if (turn.Jet is { } type)
        {
            w = new World(1);
            var other = w.Spawn(type, 0, new Vector3(0, 100000f, -30000f), SimMath.Up, 0f, null);
            other.Frozen = true; // keeps the match going, far above it
            pilot = new Pull();
            jet = w.Spawn(type, 1, at, way, Speed, pilot);
            jet.Rotation = SimMath.LookRotation(way, Banked(way, side));
        }
        Vector3 aim = SimMath.SafeNormalize(at - new Vector3(0, h, 0), SimMath.Forward);
        return FlyMissile(new Vector3(0, h, 0), aim * (Speed + 15f), (age, tti) =>
        {
            bool on = turn.LateSeconds <= 0f || tti <= turn.LateSeconds;
            if (jet == null)
            {
                float rate = MathF.Sqrt(Math.Max(turn.G * turn.G - 1f, 0f)) * SimMath.G / Speed; // a level turn at that load
                vel = SimMath.Yaw(vel, side * rate * SimConfig.Dt);
                pos += vel * SimConfig.Dt;
                return (pos, vel);
            }
            pilot.On |= on;
            if (!pilot.On) { jet.Rotation = SimMath.LookRotation(way, Banked(way, side)); jet.Body.Velocity = way * Speed; }
            w.Tick(SimConfig.Dt);
            w.Events.Clear();
            return (jet.Position, jet.Velocity);
        });
    }

    /// <summary>The up of a jet banked 80 degrees to that side.</summary>
    static Vector3 Banked(Vector3 way, float side) =>
        SimMath.Up * MathF.Cos(1.4f) + Vector3.Normalize(SimMath.Yaw(way, side * MathF.PI / 2f)) * MathF.Sin(1.4f);

    /// <summary>World.StepMissiles for one missile that keeps its lock, after a jet that <paramref name="target"/> moves a tick.</summary>
    static Flight FlyMissile(Vector3 pos, Vector3 vel, Func<float, float, (Vector3 Pos, Vector3 Vel)> target)
    {
        var d = WeaponDefs.Missile;
        float mass = d.LaunchMass, tti = 99f;
        var path = new List<Moment>();
        Vector3? before = null;
        for (float age = 0f; ; age += SimConfig.Dt)
        {
            var (tp, tv) = target(age, tti);
            Vector3 to = tp - pos;
            float dist = to.Length(), closing = Vector3.Dot(vel - tv, to / Math.Max(dist, 1f));
            tti = closing < 20f ? 99f : dist / closing;
            Vector3 want = MissileFlight.Guidance(d, pos, vel, tp, tv);
            float rho = Atmosphere.Density(pos.Y);
            path.Add(new Moment(age, dist, MissileFlight.NeededG(vel, want - new Vector3(0, SimMath.G, 0)),
                MissileFlight.MaxLateral(d, 0.5f * rho * vel.LengthSquared(), mass) / SimMath.G, vel.Length() / Atmosphere.SpeedOfSound(pos.Y), tti));
            Vector3 was = pos;
            MissileFlight.Step(d, ref pos, ref vel, ref mass, age, want, SimConfig.Dt);
            if (age >= d.ArmTime && before is { } tb && SimMath.ClosestApproach(was, pos, tb, tp) is var miss && miss <= d.FuseRadius
                && (miss <= d.LethalRadius || Vector3.Dot(tp - pos, vel - tv) <= 0f)) return new Flight("hit", path); // as World.Fuse: the closest point
            before = tp;
            if (age > d.BurnTime && vel.Length() < d.MinSpeed) return new Flight("out of reach", path);
            if (age > d.MaxAge) return new Flight("out of reach", path);
            if (Vector3.Dot(tp - pos, vel) < 0f && age > 1f) return new Flight("missed", path); // gone past; the game lets it turn back
        }
    }

    /// <summary>What a rule makes of a flight: the lock left at the end, or how far off the missile was when it ran out.</summary>
    public static (float Left, float BeatenAt, float FarLoss) Judge(Flight f, Rule rule, float lockAtStart, Func<float, float> heat = null)
    {
        float left = lockAtStart, far = 0f;
        foreach (var m in f.Path)
        {
            if (heat != null) left = Math.Min(WeaponDefs.Lock.Max, left + WeaponDefs.Lock.HeatFeed * (heat(m.Age) - 1f) * SimConfig.Dt);
            if (m.Age < WeaponDefs.Lock.PullFrom) continue;
            float taken = rule.Taken(m) * SimConfig.Dt;
            left -= taken;
            if (m.Distance > NM) far += taken;
            if (left <= 0f) return (0f, m.Distance / NM, far);
        }
        return (left, -1f, far);
    }

    /// <summary>A shot from a match: the missile's start, then the jet's path as it was flown, with its heat.</summary>
    static (Flight Flight, float Lock, Func<float, float> Heat) Recorded(string file)
    {
        static float[] Numbers(string line) => line.Split(' ').Where(x => char.IsDigit(x[^1])).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        var rows = File.ReadAllLines(file).Select(Numbers).ToList();
        var start = rows[0];
        var path = rows.Skip(1).ToList();
        float[] At(float age)
        {
            int i = Math.Max(1, path.FindIndex(r => r[0] >= age));
            if (age >= path[^1][0]) return path[^1];
            float u = (age - path[i - 1][0]) / (path[i][0] - path[i - 1][0]);
            return path[i].Select((v, k) => SimMath.Lerp(path[i - 1][k], v, u)).ToArray();
        }
        var flight = FlyMissile(new Vector3(start[0], start[1], start[2]), new Vector3(start[3], start[4], start[5]), (age, _) =>
        {
            var r = At(age);
            return (new Vector3(r[1], r[2], r[3]), new Vector3(r[4], r[5], r[6]));
        });
        return (flight, start[6], age => At(age)[7]);
    }

    /// <summary>shots [folder] [tuning.txt]: every shot under every rule, as text and as one picture a rule.</summary>
    public static int Run(List<string> args)
    {
        string folder = args.Count > 0 ? args[0] : "shots-out";
        Directory.CreateDirectory(folder);
        foreach (float feet in new[] { 5000f, 25000f })
        {
            var grid = new Dictionary<(int, int, int), Flight>();
            for (int a = 0; a < Aspects.Length; a++)
                for (int t = 0; t < Turns.Length; t++)
                    for (int r = 0; r < Ranges.Length; r++) grid[(a, t, r)] = Fly(a, Turns[t], Ranges[r], feet);
            foreach (var rule in Rules)
            {
                var ends = grid.Values.Select(f => Judge(f, rule, StartLock)).ToList();
                Console.WriteLine($"{feet:0} ft  {rule.Name,-9} turned off {ends.Count(e => e.BeatenAt >= 0f),3} of {ends.Count}, {ends.Count(e => e.BeatenAt > 1f),2} of them past 1 NM; lock lost past 1 NM {ends.Average(e => e.FarLoss):0.0} a shot");
                string svg = Path.Combine(folder, $"{rule.Name.Replace(' ', '-').ToLowerInvariant()}-{feet / 1000f:0}k.svg");
                File.WriteAllText(svg, Picture(rule, feet, grid));
                BalancePicture.Png(svg);
            }
        }
        string from = Path.Combine("tools", "BalanceHarness", "shots");
        foreach (var file in Directory.Exists(from) ? Directory.GetFiles(from, "*.txt") : Array.Empty<string>())
        {
            var (flight, start, heat) = Recorded(file);
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)}: " + string.Join("; ", Rules.Select(r => $"{r.Name}: {Words(flight, r, start, heat)}")));
        }
        return 0;
    }

    static string Words(Flight f, Rule rule, float start, Func<float, float> heat = null)
    {
        var (left, at, _) = Judge(f, rule, start, heat);
        return at >= 0f ? $"off at {at.ToString("0.0", CultureInfo.InvariantCulture)} NM" : f.End == "hit" ? $"HIT, {left:0} left" : f.End;
    }

    static string Picture(Rule rule, float feet, Dictionary<(int, int, int), Flight> grid)
    {
        const int left = 290, wide = 112, high = 34;
        var s = new StringBuilder();
        void Text(float x, float y, string t, int size, string anchor = "start", string fill = "#191919") =>
            s.AppendLine(FormattableString.Invariant($"<text x=\"{x}\" y=\"{y}\" font-size=\"{size}\" text-anchor=\"{anchor}\" fill=\"{fill}\">{t}</text>"));
        float y = 50;
        Text(30, y, $"{rule.Name}: {rule.Words}", 28);
        Text(30, y += 32, $"100 lock at launch, no flares, 420 kt, {feet:N0} ft. Red: it hits (lock left). Blue: turned off (how far away).", 18, fill: "#666666");
        for (int a = 0; a < Aspects.Length; a++)
        {
            y += 46;
            Text(30, y, Aspects[a], 22);
            for (int r = 0; r < Ranges.Length; r++) Text(left + (r + 0.5f) * wide, y, $"{Ranges[r].ToString(CultureInfo.InvariantCulture)} NM", 18, "middle", "#666666");
            y += 10;
            for (int t = 0; t < Turns.Length; t++, y += high)
            {
                Text(30, y + 23, Turns[t].Name, 18);
                for (int r = 0; r < Ranges.Length; r++)
                {
                    var f = grid[(a, t, r)];
                    string words = Words(f, rule, StartLock);
                    string fill = words.StartsWith("HIT") ? "#f4b8a4" : words.StartsWith("off") ? "#a9cdf5" : "#e2e2e2";
                    s.AppendLine(FormattableString.Invariant($"<rect x=\"{left + r * wide + 2}\" y=\"{y + 2}\" width=\"{wide - 4}\" height=\"{high - 4}\" rx=\"4\" fill=\"{fill}\"/>"));
                    Text(left + (r + 0.5f) * wide, y + 23, words.Replace("HIT, ", "hit, "), 15, "middle");
                }
            }
        }
        int height = (int)y + 30;
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1000\" height=\"{height}\" viewBox=\"0 0 1000 {height}\" font-family=\"Segoe UI, Arial, sans-serif\"><rect width=\"1000\" height=\"{height}\" fill=\"white\"/>\n{s}</svg>\n";
    }
}
