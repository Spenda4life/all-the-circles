using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Harness;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// The two-circle stalemate (issue #155), flown apart from the mixed set like Energy edge. Two equal always-pull tactics
/// jets start 180° apart on one circle, banked and pulling the sustained-turn g the same way round, at the best sustained
/// turn's speed (within 5 m/s of each other): a tail chase with nobody ahead. It asks two things. Does it lock up (both
/// jets never leave: <see cref="BotStyle.Patience"/> infinite)? And what does leaving cost (one jet's patience 25 s, the
/// other's infinite), for the run out as it is and for up to nine other ways to go (<see cref="Settings"/>)?
/// </summary>
static class Stalemate
{
    /// <summary>The circle both jets start on: the best sustained level turn at <see cref="Jets.TestAltitude"/>, start fuel, full burner.</summary>
    public sealed class Circle
    {
        /// <summary>m/s, deg/s, m, g, and the bank (deg) that carries the weight at that g.</summary>
        public float Speed, Rate, Radius, G, Bank;
        /// <summary>One jet's state on the circle after settling, its centre at the origin (x, z) and its height as flown.</summary>
        public Vector3 Position, Velocity, Rates;
        public Quaternion Rotation;
        public FlightBody.ControlState Controls;
        public PilotInput Input;
        public float Power;
    }

    static readonly Lazy<Circle> Shared = new Lazy<Circle>(FlyIn);

    /// <summary>The start's circle, measured once (deterministic: the same flight every time).</summary>
    public static Circle Start => Shared.Value;

    /// <summary>
    /// Finds the best sustained turn's speed (<see cref="Jets.BestSustained"/>), then flies the speed-holding test pilot at it
    /// for 40 s to settle and 10 s more to measure: the turn rate gives the radius (speed over rate) and the g
    /// (sqrt(1 + (v w / g)^2)). The last state is the one each jet starts in, moved so the circle's centre is the origin.
    /// </summary>
    static Circle FlyIn()
    {
        var std = Jets.All[0];
        Jets.BestSustained(std, out _, out float speed);
        var a = Jets.Jet(std, speed);
        float pull = 0.5f;
        int settle = (int)(40f * FlightBody.StepRate), measure = (int)(10f * FlightBody.StepRate);
        for (int i = 0; i < settle; i++) Jets.HoldStep(a, speed, ref pull);
        double rate = 0, held = 0;
        for (int i = 0; i < measure; i++) { Jets.HoldStep(a, speed, ref pull); rate += a.Body.TurnRate; held += a.Speed; }
        float w = (float)(rate / measure), v = (float)(held / measure);
        var b = a.Body;
        var c = new Circle { Speed = v, Rate = w * SimMath.Rad2Deg, Radius = v / w };
        c.G = MathF.Sqrt(1f + (v * w / SimMath.G) * (v * w / SimMath.G));
        c.Bank = MathF.Acos(1f / c.G) * SimMath.Rad2Deg;
        // The test pilot turns right (it banks right): the centre is to the right of the flight path, level with the jet.
        Vector3 toCentre = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, SimMath.Flat(b.Velocity)), SimMath.Right);
        Vector3 centre = b.Position + toCentre * c.Radius;
        c.Position = new Vector3(b.Position.X - centre.X, b.Position.Y, b.Position.Z - centre.Z);
        c.Velocity = b.Velocity; c.Rotation = b.Rotation; c.Rates = b.Rates;
        c.Controls = b.Controls; c.Input = b.Input; c.Power = b.Power;
        return c;
    }

    /// <summary>
    /// The start: the settled jet and its copy turned 180° round the circle's centre, the circle at a random place on it and
    /// 300 m up or down, each jet's speed moved by up to 2 m/s (so within 4 of each other). Same seed, same start.
    /// </summary>
    public static World Create(int seed, Terrain terrain)
    {
        var c = Start;
        var w = new World(seed * 7919, terrain);
        var r = new SimRandom(seed * 31 + 7);
        float phase = r.Range(0f, 2f * MathF.PI), up = r.Range(-300f, 300f);
        for (int team = 0; team < 2; team++)
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, phase + team * MathF.PI);
            float v = c.Speed + r.Range(-2f, 2f);
            Vector3 pos = Vector3.Transform(c.Position, turn) + new Vector3(0f, up, 0f);
            Vector3 vel = Vector3.Transform(SimMath.SafeNormalize(c.Velocity, SimMath.Forward), turn) * v;
            var a = w.Spawn(AircraftType.Fighter, team, pos, vel, v, new BotBrain(r.NextUInt().GetHashCode()));
            var b = a.Body;
            b.Position = pos; b.Velocity = vel;
            b.Rotation = Quaternion.Normalize(Quaternion.Concatenate(c.Rotation, turn));
            b.Rates = c.Rates; b.Controls = c.Controls; b.Input = c.Input; b.Power = c.Power;
            a.PrevPosition = a.Position;
            a.PrevRotation = a.Rotation;
        }
        Sensors.Update(w);
        return w;
    }

    public static BotStyle Style(string name, bool missiles, float patience) => new BotStyle
    {
        Name = name, Missiles = missiles, Guns = true, Defend = true, Burner = true, Tactics = true, Pull = PullRule.Limit,
        Patience = patience,
    };

    public const float LeaverPatience = 25f, Window = 10f;
    static readonly float[] LockTimes = { 60f, 120f };

    /// <summary>What one fight showed.</summary>
    sealed class Fight
    {
        /// <summary>When the lock broke: the first near shot (<see cref="SimConfig.BotNearShot"/>, the bot's own test) or kill; infinity if never.</summary>
        public float Broke = float.PositiveInfinity, End;
        public bool Timeout, Fuelled;
        public int Winner; // 0 the row (the leaver), 1 the column, -1 none
        /// <summary>Summed over the full turns the row's jet flew with both alive: the angle either jet gained in each (deg, unsigned), and how many.</summary>
        public float Gained;
        public int Turns;
        public bool Left;
        public float LeftAt, LeftNose;
        public int Departures, RunMissiles;
        public bool RunKilled;
    }

    /// <summary>Either jet's lead inside <see cref="SimConfig.BotNearShot"/> of its nose within 1,100 m (the bot's own test).</summary>
    static bool NearShot(Aircraft p, Aircraft q, float d) => d < 1100f
        && (SimMath.Angle(p.Forward, Gunnery.Aim(p, q, out _)) < SimConfig.BotNearShot * SimMath.Deg2Rad
            || SimMath.Angle(q.Forward, Gunnery.Aim(q, p, out _)) < SimConfig.BotNearShot * SimMath.Deg2Rad);

    /// <summary>SITTRACE=3,7 prints those seeds' stalemate fights every second too.</summary>
    static readonly HashSet<int> TraceSeeds = new HashSet<int>((Environment.GetEnvironmentVariable("SITTRACE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse));

    static float Heading(Vector3 v) => MathF.Atan2(v.X, v.Z);

    /// <summary>Flies one start, the row's style on one jet and the column's on the other (sides alternate by seed).</summary>
    static Fight Play(int seed, BotStyle row, BotStyle col, Terrain terrain)
    {
        bool swap = seed % 2 == 0;
        var w = Create(seed, terrain);
        foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? row : col;
        var (p, q) = swap ? (w.Aircraft[1], w.Aircraft[0]) : (w.Aircraft[0], w.Aircraft[1]);
        var pb = (BotBrain)p.Pilot;
        var f = new Fight();
        // The angle: half the difference of the two noses off each other (0 at the start, +90 with p's nose on q's tail).
        float Angle() => 0.5f * (SimMath.Angle(q.Forward, p.Position - q.Position) - SimMath.Angle(p.Forward, q.Position - p.Position)) * SimMath.Rad2Deg;
        float mark = Angle(), turned = 0f, heading = Heading(p.Velocity);
        bool running = false;
        float runEnd = float.NegativeInfinity;
        bool trace = TraceSeeds.Contains(seed);
        var lines = trace ? new List<string> { $"seed {seed} Stalemate: {row.Name} v {col.Name}" } : null;
        float next = 0f;
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            if (trace && w.Time >= next && p.Alive && q.Alive)
            {
                next += 1f;
                string S(Aircraft a, Aircraft o) =>
                    $"off {SimMath.Angle(a.Forward, o.Position - a.Position) * SimMath.Rad2Deg,3:0} v {a.Speed,3:0} h {a.Altitude,5:0} g {a.LoadFactor,4:0.0} m {a.Missiles}{(a.Threat != null ? " DEF" : "    ")}{((a.Pilot as BotBrain)?.Extending == true ? " EXT" : "    ")}";
                lines.Add($"  t {w.Time,4:0} d {Vector3.Distance(p.Position, q.Position),5:0} ang {Angle(),4:0}{(float.IsPositiveInfinity(f.Broke) ? "       " : " broken")} | {S(p, q)} | {S(q, p)}");
            }
            if (trace) foreach (var e in w.Events)
                if (e.Type == SimEventType.Kill || e.Type == SimEventType.MissileLaunched) lines.Add($"  t {w.Time,5:0.0} {e.Type} {e.Text}");
            bool alive = p.Alive && q.Alive;
            if (alive)
            {
                if (float.IsPositiveInfinity(f.Broke) && NearShot(p, q, Vector3.Distance(p.Position, q.Position))) f.Broke = w.Time;
                // Each full turn of the row's heading: how far the angle moved since the last one.
                float h = Heading(p.Velocity), dh = h - heading;
                if (dh > MathF.PI) dh -= 2f * MathF.PI; else if (dh < -MathF.PI) dh += 2f * MathF.PI;
                turned += MathF.Abs(dh) * SimMath.Rad2Deg; heading = h;
                if (turned >= 360f)
                {
                    turned -= 360f;
                    float ang = Angle();
                    f.Gained += MathF.Abs(ang - mark); f.Turns++; mark = ang;
                }
            }
            // The leaver's runs out: from the tick one starts to the tick it ends, and the window after it.
            bool now = p.Alive && pb.ExtendUntil > w.Time;
            if (now && !running)
            {
                f.Departures++;
                if (!f.Left && q.Alive)
                {
                    f.Left = true; f.LeftAt = w.Time;
                    f.LeftNose = SimMath.Angle(q.Forward, p.Position - q.Position) * SimMath.Rad2Deg;
                }
            }
            if (!now && running) runEnd = w.Time;
            running = now;
            bool inWindow = running || w.Time <= runEnd + Window;
            foreach (var e in w.Events)
            {
                if (e.Type == SimEventType.Kill)
                {
                    if (float.IsPositiveInfinity(f.Broke)) f.Broke = w.Time;
                    if (e.TargetId == p.Id && inWindow && f.Left) f.RunKilled = true;
                    var v = w.Get(e.TargetId);
                    if (e.ActorId < 0 && !e.Text.Contains("collided with") && v.Fuel > 0f) f.Fuelled = true;
                }
                if (e.Type == SimEventType.MissileLaunched && e.ActorId == q.Id && inWindow && f.Left) f.RunMissiles++;
            }
            w.Events.Clear();
        }
        f.End = w.Time;
        if (trace) { lines.Add($"  end t {w.Time:0} broke {f.Broke:0.0} winner {w.Winner}"); lock (TraceSeeds) Console.WriteLine(string.Join("\n", lines)); }
        f.Timeout = w.Time >= w.TimeLimit - 0.01f;
        int winner = w.Winner;
        if (swap && winner >= 0) winner = 1 - winner;
        f.Winner = winner;
        return f;
    }

    static Fight[] PlayAll(int matches, BotStyle row, BotStyle col, Terrain terrain)
    {
        var res = new Fight[matches];
        Parallel.For(0, matches, i => res[i] = Play(i + 1, row, col, terrain));
        return res;
    }

    /// <summary>A way to leave a stalemate: a name and the <see cref="SimConfig"/> knobs it sets (the rest at the defaults).</summary>
    public sealed class Setting
    {
        public string Name;
        public Action Apply = () => { };
    }

    /// <summary>The sweep (#155): row 1 the run as it is, row 2 the slash run's geometry, then when, how and how far to go.</summary>
    public static readonly Setting[] Settings =
    {
        new Setting { Name = "1 today: straight away, level, burner" },
        new Setting { Name = "2 slash geometry: 120 deg, zoom", Apply = () => { SimConfig.BotExtendRunAngle = SimConfig.BotSlashRunAngle; SimConfig.BotExtendPitch = SimConfig.BotSlashClimb; } },
        new Setting { Name = "3 across: 90 deg off, level", Apply = () => SimConfig.BotExtendRunAngle = 90f },
        new Setting { Name = "4 away, unloaded dive", Apply = () => SimConfig.BotExtendPitch = -0.35f },
        new Setting { Name = "5 away, dry power to 3 km", Apply = () => SimConfig.BotExtendDryRange = 3000f },
        new Setting { Name = "6 go at patience, any angle", Apply = () => SimConfig.BotExtendWait = 1f },
        new Setting { Name = "7 go with their nose 90+ off", Apply = () => SimConfig.BotExtendAngle = 90f },
        new Setting { Name = "8 away, back in at 2.5 km", Apply = () => SimConfig.BotExtendRunRange = 2500f },
        new Setting { Name = "9 slash geometry, dry to 3 km", Apply = () => { SimConfig.BotExtendRunAngle = SimConfig.BotSlashRunAngle; SimConfig.BotExtendPitch = SimConfig.BotSlashClimb; SimConfig.BotExtendDryRange = 3000f; } },
    };

    /// <summary>Runs <paramref name="body"/> with a setting applied, then puts every knob a setting may touch back.</summary>
    static T With<T>(Setting s, Func<T> body)
    {
        float angle = SimConfig.BotExtendAngle, wait = SimConfig.BotExtendWait, runAngle = SimConfig.BotExtendRunAngle,
            pitch = SimConfig.BotExtendPitch, dry = SimConfig.BotExtendDryRange, g = SimConfig.BotExtendG, range = SimConfig.BotExtendRunRange;
        try { s.Apply(); return body(); }
        finally
        {
            SimConfig.BotExtendAngle = angle; SimConfig.BotExtendWait = wait; SimConfig.BotExtendRunAngle = runAngle;
            SimConfig.BotExtendPitch = pitch; SimConfig.BotExtendDryRange = dry; SimConfig.BotExtendG = g; SimConfig.BotExtendRunRange = range;
        }
    }

    static string Pct(int n, int of) => of == 0 ? "-" : $"{100f * n / of:0}%";

    public static void Run(int matches, Terrain terrain, Report report)
    {
        var c = Start;
        Console.WriteLine($"TWO-CIRCLE STALEMATE (#155), {matches} fights a row: two equal always-pull tactics jets 180 deg apart on one circle,");
        Console.WriteLine($"turning the same way at the best sustained turn: {c.Speed:0} m/s, {c.Rate:0.0} deg/s, {c.G:0.00} g ({c.Bank:0} deg of bank), radius {c.Radius:0} m,");
        Console.WriteLine($"{Jets.TestAltitude:0} m +-300, each jet's speed +-2 m/s");
        report.Add("situations-stalemate", "circle", "-", new Dictionary<string, double>
        {
            ["speed"] = c.Speed, ["rate"] = c.Rate, ["g"] = c.G, ["bank"] = c.Bank, ["radius"] = c.Radius,
        });

        Console.WriteLine($"\nThe lock-up: both jets' patience infinite. Locked: no kill and no near shot (either lead inside {SimConfig.BotNearShot:0} deg within 1,100 m) yet.");
        Console.WriteLine($"Angle gained: half the change in the difference of the two noses off each other over each full turn flown with both alive,");
        Console.WriteLine($"unsigned, mean (turns counted); first near: mean time of the first near shot (s).");
        Console.WriteLine($"{"weapons",-10} {"locked 60 s",12} {"locked 120 s",13} {"locked at end",14} {"deg per turn",13} {"first near",10} {"w/l/d",10} {"timeouts",9} {"secs",5}");
        foreach (bool missiles in new[] { true, false })
        {
            string wpn = missiles ? "missiles" : "guns only";
            var fights = PlayAll(matches, Style("Stayer", missiles, float.PositiveInfinity), Style("Stayer 2", missiles, float.PositiveInfinity), terrain);
            int[] locked = LockTimes.Select(t => fights.Count(f => f.Broke > t && f.End > t)).ToArray();
            int atEnd = fights.Count(f => float.IsPositiveInfinity(f.Broke));
            int turns = fights.Sum(f => f.Turns);
            float gain = turns > 0 ? fights.Sum(f => f.Gained) / turns : 0f;
            var broke = fights.Where(f => !float.IsPositiveInfinity(f.Broke)).ToArray();
            float first = broke.Length > 0 ? broke.Average(f => f.Broke) : 0f;
            int wins = fights.Count(f => f.Winner == 0), losses = fights.Count(f => f.Winner == 1), draws = fights.Count(f => f.Winner < 0);
            Console.WriteLine($"{wpn,-10} {Pct(locked[0], matches),12} {Pct(locked[1], matches),13} {Pct(atEnd, matches),14} {$"{gain:0.0} ({turns})",13} {first,10:0.0} {$"{wins}/{losses}/{draws}",10} {fights.Count(f => f.Timeout),9} {fights.Average(f => f.End),5:0}");
            report.Add("situations-stalemate", $"lock-up, {wpn}", $"1-{matches}", new Dictionary<string, double>
            {
                ["locked60Pct"] = 100.0 * locked[0] / matches, ["locked120Pct"] = 100.0 * locked[1] / matches, ["lockedEndPct"] = 100.0 * atEnd / matches,
                ["degPerTurn"] = gain, ["turns"] = turns, ["firstNearShot"] = first, ["timeouts"] = fights.Count(f => f.Timeout), ["secs"] = fights.Average(f => f.End),
            });
        }

        Console.WriteLine($"\nThe cost of leaving: the leaver's patience {LeaverPatience:0} s, the stayer's infinite. Left: fights it ran out in; at: mean time of its first run");
        Console.WriteLine($"and the stayer's nose off it then; missiles: fired at it during its runs and the {Window:0} s after (total); killed: share of the fights it left");
        Console.WriteLine($"in which it died in that window; decided: fights with a winner; leaver: its share of them.");
        Console.WriteLine($"{"setting",-38} {"weapons",-10} {"left",5} {"at s",6} {"nose",5} {"missiles",9} {"killed",12} {"decided",8} {"leaver",7} {"timeouts",9} {"fuelled",8}");
        foreach (var s in Settings)
            foreach (bool missiles in new[] { true, false })
            {
                string wpn = missiles ? "missiles" : "guns only";
                var fights = With(s, () => PlayAll(matches, Style("Leaver", missiles, LeaverPatience), Style("Stayer", missiles, float.PositiveInfinity), terrain));
                var left = fights.Where(f => f.Left).ToArray();
                int killed = left.Count(f => f.RunKilled), wins = fights.Count(f => f.Winner == 0), losses = fights.Count(f => f.Winner == 1);
                int missilesAt = left.Sum(f => f.RunMissiles);
                float at = left.Length > 0 ? left.Average(f => f.LeftAt) : 0f, nose = left.Length > 0 ? left.Average(f => f.LeftNose) : 0f;
                Console.WriteLine($"{s.Name,-38} {wpn,-10} {left.Length,5} {at,6:0.0} {nose,5:0} {missilesAt,9} {$"{killed} ({Pct(killed, left.Length)})",12} {wins + losses,8} {Pct(wins, wins + losses),7} {fights.Count(f => f.Timeout),9} {fights.Count(f => f.Fuelled),8}");
                report.Add("situations-stalemate", $"leaving: {s.Name}, {wpn}", $"1-{matches}", new Dictionary<string, double>
                {
                    ["left"] = left.Length, ["leftAt"] = at, ["noseOff"] = nose, ["departures"] = fights.Sum(f => f.Departures),
                    ["runMissiles"] = missilesAt, ["runKilled"] = killed, ["runKilledPct"] = left.Length > 0 ? 100.0 * killed / left.Length : 0,
                    ["decided"] = wins + losses, ["leaverWinPct"] = wins + losses > 0 ? 100.0 * wins / (wins + losses) : 50,
                    ["timeouts"] = fights.Count(f => f.Timeout), ["fuelledCrashes"] = fights.Count(f => f.Fuelled),
                });
            }
        Console.WriteLine();
    }
}
