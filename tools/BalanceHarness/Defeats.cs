using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// What it takes to beat a missile with flying alone (owner's ask, 2026-12-29): real jets fly real defences in the real World,
/// without flares, and each flight says how much lock the defence takes off. The missile starts with more lock than any
/// can take, so one flight answers for every lock it could have been fired with.
/// </summary>
static class Defeats
{
    const float NM = 1852f, Knots = 1.94384f, Feet = 3.28084f, Plenty = 10000f;
    public const float Speed = 430f / Knots; // the speed a match starts at
    /// <summary>A defence that no lock survives: the missile missed or ran out of energy.</summary>
    public const float Outflown = 999f;

    /// <summary>Where the shot comes from, in degrees off the target's nose: 180 dead astern, 90 abeam, 0 head-on; and how far ahead of the jet the shooter's nose is.</summary>
    public readonly record struct Shot(AircraftType Jet, float Range, float Off, float FeetUp, float Lead = 0f);
    public enum Way { Straight, Into, Away, Down, Beam, Run, RunBurner, DiveAway, Reverse }
    /// <summary>A defence: which way, the most g it pulls (99: all the jet has), and how long before impact it starts (99: at launch).</summary>
    public readonly record struct Defence(Way Way, float G = 99f, float Start = 99f);
    public sealed record Flight(string End, float Taken, float PeakG, float Seconds);

    sealed class Pilot : IPilot
    {
        public Defence Does;
        public Missile Threat;
        public bool On;
        public float OnFor, PeakG;
        private float _side, _height;
        private Vector3 _course;
        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            if (_side == 0f) { _course = me.Forward; _height = me.Altitude; }
            Vector3 to = Threat.Position - me.Position, from = SimMath.SafeNormalize(SimMath.Flat(to), SimMath.Forward);
            float range = to.Length(), closing = Vector3.Dot(Threat.Velocity - me.Velocity, -to / Math.Max(range, 1f));
            if (!On && (Does.Start >= 99f || closing > 20f && range / closing <= Does.Start)) On = true;
            if (_side == 0f || !On) _side = Vector3.Cross(SimMath.Flat(me.Forward), from).Y >= 0f ? 1f : -1f; // the side the missile is on
            input.Throttle = Does.Way == Way.RunBurner && On ? 1f : 0.6f;
            if (!On || Does.Way == Way.Straight)
            {
                input.Throttle = 0f;
                Autopilot.Steer(me, Autopilot.HoldAltitude(w, me, _course, _height), ref input);
                return;
            }
            OnFor += dt;
            PeakG = Math.Max(PeakG, me.Body.G);
            Vector3 nose = SimMath.SafeNormalize(SimMath.Flat(me.Velocity), _course);
            float side = Does.Way == Way.Away ? -_side : Does.Way == Way.Reverse && OnFor > 1.5f ? -_side : _side;
            Vector3 beam = SimMath.Yaw(from, MathF.PI / 2f);
            if (Vector3.Dot(beam, nose) < 0f) beam = -beam;
            Vector3 want = Does.Way switch
            {
                Way.Down when OnFor < 5f => SimMath.SafeNormalize(SimMath.Yaw(nose, side * 1.5f) + new Vector3(0, -1.2f, 0), nose),
                Way.Beam => beam,
                Way.Run or Way.RunBurner => -from,
                Way.DiveAway => Vector3.Normalize(-from + new Vector3(0, -0.6f, 0)),
                // Always further round, and up by what holds the height at this g.
                _ => SimMath.SafeNormalize(SimMath.Yaw(nose, side * 1.5f) + new Vector3(0, 1f / MathF.Sqrt(Math.Max(Does.G * Does.G - 1f, 0.5f)) + SimMath.Clamp((_height - me.Altitude) / 1000f, -0.3f, 0.3f), 0), nose),
            };
            if (me.Altitude < 900f && want.Y < 0f) want = SimMath.SafeNormalize(SimMath.Flat(want), nose);
            Autopilot.Steer(me, want, ref input, Does.G, deep: Does.G >= 99f);
        }
    }

    public static Flight Fly(Shot shot, Defence does)
    {
        var w = new World(1);
        float h = shot.FeetUp / Feet, off = shot.Off * SimMath.Deg2Rad;
        var other = w.Spawn(shot.Jet, 0, new Vector3(0, 100000f, -30000f), SimMath.Up, 0f, null);
        other.Frozen = true; // keeps the match going, far above it
        var pilot = new Pilot { Does = does };
        Vector3 at = new(0, h, shot.Range * NM);
        // The missile flies +Z at the jet; a jet flying at it goes -Z.
        var jet = w.Spawn(shot.Jet, 1, at, SimMath.Yaw(-SimMath.Forward, off), Speed, pilot);
        Vector3 pos = new(0, h, 0);
        float ahead = jet.Forward.X >= 0f ? 1f : -1f; // the side it is crossing to
        var m = new Missile
        {
            Id = 900, Def = WeaponDefs.Missile, ShooterId = other.Id, Team = 0, TargetId = jet.Id, TrackId = jet.Id,
            Position = pos, PrevPosition = pos, Velocity = SimMath.Yaw(SimMath.Forward, shot.Lead * SimMath.Deg2Rad * ahead) * (Speed + 15f), Mass = WeaponDefs.Missile.LaunchMass, Lock = Plenty,
        };
        w.Missiles.Add(m);
        pilot.Threat = m;
        float least = Plenty;
        string end = null;
        while (end == null && w.Time < 60f)
        {
            w.Tick(SimConfig.Dt);
            least = Math.Min(least, m.Lock);
            foreach (var e in w.Events)
                if (e.Type == SimEventType.MissileHit) end = "hit";
                else if (e.Type == SimEventType.MissileDefeated) end = e.Text;
                else if (e.Type == SimEventType.Kill && e.TargetId == jet.Id && end == null) end = "crashed";
            w.Events.Clear();
        }
        if (end == "crashed") System.Threading.Interlocked.Increment(ref _crashes);
        return new Flight(end ?? "timed out", Plenty - least, pilot.PeakG, m.Age);
    }

    /// <summary>The most lock this defence beats.</summary>
    public static float Beats(Flight f) => f.End == "crashed" ? 0f : f.End == "hit" ? f.Taken : Outflown;

    // ---- the report

    /// <summary>What a row flies, in words, for a report a player reads.</summary>
    static string Name(Defence d) => d.Way switch
    {
        Way.Straight => "Fly straight on",
        Way.Into when d.G < 90f => $"Lazy {d.G:0} G turn from launch",
        Way.Into when d.Start >= 99f => "Hard turn from launch",
        Way.Into => $"Break toward it, {When(d)}",
        Way.Away => $"Break away from it, {When(d)}",
        Way.Down => $"Break down and in, {When(d)}",
        Way.Reverse => $"Break, then reverse, {When(d)}",
        Way.Beam => "Hold it on the beam",
        Way.Run => "Run, dry power",
        Way.RunBurner => "Run, burner",
        _ => "Dive away",
    };
    static string When(Defence d) => FormattableString.Invariant($"{d.Start:0.#} s out");
    /// <summary>The same in a cell's second line.</summary>
    static string Short(Defence d) => d.Way switch
    {
        Way.Straight => "straight", Way.Beam => "beam", Way.Run => "run", Way.RunBurner => "run", Way.DiveAway => "dive away",
        Way.Into when d.Start >= 99f => "turn at once",
        _ => (d.Way switch { Way.Into => "toward ", Way.Away => "away ", Way.Down => "down ", _ => "reverse " }) + FormattableString.Invariant($"{d.Start:0.#} s"),
    };

    static readonly (string Name, float Off)[] From = { ("From behind", 180f), ("Rear quarter", 135f), ("Across", 90f), ("Front quarter", 45f), ("Head-on", 0f) };
    static readonly float[] Ranges = { 0.5f, 0.75f, 1f, 2f, 3f };
    static readonly Defence Straight = new(Way.Straight);
    /// <summary>Every defence the best is picked from: each break from 1 to 5 s out, and what is flown from the launch.</summary>
    static readonly Defence[] Everything = new[] { Way.Into, Way.Away, Way.Down, Way.Reverse }
        .SelectMany(w => new[] { 1f, 1.5f, 2f, 2.5f, 3f, 4f, 5f }.Select(t => new Defence(w, 99f, t)))
        .Concat(new[] { new Defence(Way.Into), new Defence(Way.Beam), new Defence(Way.Run), new Defence(Way.DiveAway) }).ToArray();

    sealed record Cell(float Beats, string Under = null);
    sealed record Block(string Title, string[] Columns, (string Name, Cell[] Cells)[] Rows);

    static int _crashes;
    static string Lock(float beats) => beats > WeaponDefs.Lock.Max ? "any" : MathF.Round(beats).ToString("0", CultureInfo.InvariantCulture);
    static string Nm(float nm) => nm.ToString("0.##", CultureInfo.InvariantCulture) + " NM";

    static Block BestBlock(string title, AircraftType jet, float feet, bool straight) => new(title, Ranges.Select(Nm).ToArray(),
        From.Select(a => (a.Name, Ranges.AsParallel().AsOrdered().Select(r =>
        {
            var shot = new Shot(jet, r, a.Off, feet);
            if (straight) return new Cell(Beats(Fly(shot, Straight)));
            var best = Everything.Select(d => (d, Beats: Beats(Fly(shot, d)))).MaxBy(x => x.Beats);
            return new Cell(best.Beats, Short(best.d));
        }).ToArray())).ToArray());

    /// <summary>defeats [folder] [tuning.txt]: the pictures and the same numbers as text.</summary>
    public static int Run(List<string> args)
    {
        string folder = args.Count > 0 ? args[0] : "defeats-out";
        Directory.CreateDirectory(folder);
        float max = WeaponDefs.Lock.Max;
        var pictures = new List<(string File, string Title, string Under, Block[] Blocks)>();
        WeaponDefs.Lock.Max = Plenty; // so that one flight measures any lock
        try
        {
            pictures.Add(("1-best", "The most lock you can beat with no flares", "10,000 ft, 430 kt. Under each number: the defence that does it.", new[]
            {
                BestBlock("If you don't dodge", AircraftType.RateJet, 10000f, true),
                BestBlock("Rate jet, best defence", AircraftType.RateJet, 10000f, false),
                BestBlock("Radius jet, best defence", AircraftType.RadiusJet, 10000f, false),
            }));
            var shots = new (string Name, float Off, float Range)[] { ("Behind 0.5", 180f, 0.5f), ("Behind 1", 180f, 1f), ("Behind 2", 180f, 2f), ("Rear qtr 1", 135f, 1f), ("Across 1", 90f, 1f), ("Across 2", 90f, 2f) };
            var rows = new[]
            {
                Straight, new Defence(Way.Into, 3f), new Defence(Way.Into), new Defence(Way.Beam), new Defence(Way.Run), new Defence(Way.RunBurner), new Defence(Way.DiveAway),
                new Defence(Way.Into, 99f, 3f), new Defence(Way.Into, 99f, 1f), new Defence(Way.Away, 99f, 3f), new Defence(Way.Down, 99f, 3f), new Defence(Way.Reverse, 99f, 4f),
            };
            Block Moves(string title, AircraftType jet) => new(title, shots.Select(x => x.Name).ToArray(), rows.AsParallel().AsOrdered().Select(d =>
                (Name(d), shots.Select(x => new Cell(Beats(Fly(new Shot(jet, x.Range, x.Off, 10000f), d)))).ToArray())).ToArray());
            pictures.Add(("2-moves", "What each move is worth", "The most lock it beats, at 10,000 ft and 430 kt. Shots by angle and range in NM.",
                new[] { Moves("Rate jet", AircraftType.RateJet), Moves("Radius jet", AircraftType.RadiusJet) }));
            float[] starts = { 1f, 2f, 3f, 4f, 6f, 99f }, gs = { 3f, 4.5f, 6f, 7.5f, 9f };
            Block Timing(string title, float off, float range, Way way) => new(title, starts.Select(t => t >= 99f ? "at launch" : $"{t:0} s out").ToArray(), gs.AsParallel().AsOrdered().Select(g =>
                ($"{g.ToString("0.#", CultureInfo.InvariantCulture)} G", starts.Select(t => new Cell(Beats(Fly(new Shot(AircraftType.RateJet, range, off, 10000f), new Defence(way, g, t))))).ToArray())).ToArray());
            pictures.Add(("3-g-and-timing", "How many G, and when to start", "The most lock it beats. Rate jet, level turn, 10,000 ft. Columns: seconds before impact.", new[]
            {
                Timing("From behind, 1 NM, turning toward it", 180f, 1f, Way.Into), Timing("From behind, 2 NM, turning toward it", 180f, 2f, Way.Into),
                Timing("Rear quarter, 1 NM, turning away from it", 135f, 1f, Way.Away), Timing("Across, 2 NM, turning toward it", 90f, 2f, Way.Into),
            }));
            pictures.Add(("4-height", "The same, low and high", "The most lock you can beat with no flares. Rate jet, 430 kt.", new[]
            {
                BestBlock("5,000 ft, best defence", AircraftType.RateJet, 5000f, false), BestBlock("20,000 ft, best defence", AircraftType.RateJet, 20000f, false),
            }));
            float[] near = { 0.35f, 0.5f, 0.75f, 1f, 2f };
            var crossing = new[] { Straight, new Defence(Way.Into, 3f), new Defence(Way.Into), new Defence(Way.Into, 99f, 2f), new Defence(Way.Down, 99f, 3f) };
            Block Aimed(string title, float lead) => new(title, near.Select(Nm).ToArray(), crossing.AsParallel().AsOrdered().Select(d =>
                (Name(d), near.Select(r => new Cell(Beats(Fly(new Shot(AircraftType.RateJet, r, 90f, 10000f, lead), d)))).ToArray())).ToArray());
            pictures.Add(("5-crossing", "Crossing shots: aim ahead up close", "The most lock the target beats. Rate jet crossing at 90 degrees, 10,000 ft. Pale: a shot worth taking.", new[]
            {
                Aimed("Nose on the target", 0f), Aimed("Nose 15 degrees ahead of it", 15f),
            }));
        }
        finally { WeaponDefs.Lock.Max = max; }
        if (_crashes > 0) Console.WriteLine($"{_crashes} flights ended in the ground and count as beating nothing");
        foreach (var (file, title, under, blocks) in pictures)
        {
            Console.WriteLine($"\n{title}. {under}");
            foreach (var b in blocks)
            {
                Console.WriteLine($"  {b.Title,-34}" + string.Join("", b.Columns.Select(c => c.PadLeft(16))));
                foreach (var r in b.Rows) Console.WriteLine($"    {r.Name,-32}" + string.Join("", r.Cells.Select(c => (Lock(c.Beats) + (c.Under == null ? "" : $" {c.Under}")).PadLeft(16))));
            }
            string svg = Path.Combine(folder, file + ".svg");
            File.WriteAllText(svg, Picture(title, under, blocks));
        }
        Parallel.ForEach(pictures, x => BalancePicture.Png(Path.Combine(folder, x.File + ".svg")));
        return 0;
    }

    // One hue, light to dark: the more lock beaten, the darker. Steps at the bots' weakest shot, a usual one, and a strong one.
    static readonly (float From, string Fill, string Ink, string Words)[] Steps =
    {
        (0f, "#eeeeee", "#555555", "under 35: too little"), (35f, "#b6d5f8", "#191919", "35: a snap shot"), (62f, "#6aabf1", "#191919", "62: a usual shot"),
        (100f, "#1b64be", "#ffffff", "100: a strong lock"), (150f, "#0e3d7e", "#ffffff", "any lock"),
    };

    static string Picture(string title, string under, Block[] blocks)
    {
        const int left = 30, right = 970;
        var s = new StringBuilder();
        void Text(float x, float y, string t, int size, string anchor = "start", string fill = "#191919", string weight = "400") =>
            s.AppendLine(FormattableString.Invariant($"<text x=\"{x}\" y=\"{y}\" font-size=\"{size}\" text-anchor=\"{anchor}\" fill=\"{fill}\" font-weight=\"{weight}\">{t}</text>"));
        float y = 52;
        Text(left, y, title, 34, weight: "600");
        Text(left, y += 36, under, 20, fill: "#555555");
        y += 18;
        float wide = (right - left) / (float)Steps.Length;
        for (int i = 0; i < Steps.Length; i++)
        {
            s.AppendLine(FormattableString.Invariant($"<rect x=\"{left + i * wide}\" y=\"{y}\" width=\"{wide - 2}\" height=\"34\" rx=\"4\" fill=\"{Steps[i].Fill}\"/>"));
            Text(left + (i + 0.5f) * wide, y + 23, Steps[i].Words, 16, "middle", Steps[i].Ink);
        }
        y += 34;
        foreach (var b in blocks)
        {
            int names = b.Rows.Max(r => r.Name.Length) > 16 ? 340 : 175;
            bool two = b.Rows.Any(r => r.Cells.Any(c => c.Under != null));
            float cell = (right - left - names) / (float)b.Columns.Length, high = two ? 58 : 42;
            y += 50;
            Text(left, y, b.Title, 26, weight: "600");
            y += 32;
            for (int c = 0; c < b.Columns.Length; c++) Text(left + names + (c + 0.5f) * cell, y, b.Columns[c], 19, "middle", "#555555");
            y += 8;
            foreach (var r in b.Rows)
            {
                Text(left, y + high / 2 + 7, r.Name, 20);
                for (int c = 0; c < r.Cells.Length; c++)
                {
                    var step = Steps.Last(k => MathF.Round(r.Cells[c].Beats) >= k.From);
                    float x = left + names + c * cell;
                    s.AppendLine(FormattableString.Invariant($"<rect x=\"{x + 1}\" y=\"{y + 1}\" width=\"{cell - 2}\" height=\"{high - 2}\" rx=\"4\" fill=\"{step.Fill}\"/>"));
                    Text(x + cell / 2f, y + (two ? 26 : 28), Lock(r.Cells[c].Beats), 22, "middle", step.Ink, "600");
                    if (r.Cells[c].Under is { } u) Text(x + cell / 2f, y + 47, u, 17, "middle", step.Ink);
                }
                y += high;
            }
        }
        int height = (int)y + 30;
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1000\" height=\"{height}\" viewBox=\"0 0 1000 {height}\" font-family=\"Segoe UI, Arial, sans-serif\"><rect width=\"1000\" height=\"{height}\" fill=\"white\"/>\n{s}</svg>\n";
    }
}
