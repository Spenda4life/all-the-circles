using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Harness;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// Scripted BFM situations (issue #125): starting geometries where basic fighter manoeuvring says which way to spend the
/// energy, flown 1v1 by bots that differ only in their pull rule (<see cref="PullRule"/>). The always-pull bot sells out
/// every turn, the always-manage bot never does, the situational bot picks. In a sell-out situation the full pull should win;
/// in a manage situation the jet that holds its energy should. Every jet has the full loadout and the same tactics otherwise.
/// SITGUNS=1 takes the missiles off every jet (the gun fight alone); SITMIRROR=1 flies each rule against itself instead (the
/// noise floor); SITTRACE=seeds prints those fights second by second; SITPROFILE=1 flies only Pull v Manage on the four
/// starts and profiles them by speed band (#188, SitProfile.cs).
/// One more start, Energy edge (#133), is flown apart from the rest: the row is always a fast jet against a slow always-pull
/// jet, so it asks whether a jet that already has an energy edge can use it. It is not part of the mixed set.
/// Last, the two-circle stalemate (#155, Stalemate.cs), also apart: does a tail chase lock up, and what does leaving it cost.
/// </summary>
static partial class Situations
{
    public sealed class Situation
    {
        public string Name, Should, Why;
        public Func<int, Terrain, World> Create;
    }

    /// <summary>Two jets abeam on opposite headings, <paramref name="latMin"/> to <paramref name="latMax"/> m apart, at the given speeds and height: the fight starts now.</summary>
    static World Pass(int seed, Terrain terrain, float latMin, float latMax, float vMin, float vMax, float altMin = 3500f, float altMax = 6000f)
    {
        var w = new World(seed * 7919, terrain);
        var r = new SimRandom(seed * 31 + 7);
        float lateral = r.Range(latMin, latMax), alt = r.Range(altMin, altMax), v = r.Range(vMin, vMax);
        for (int team = 0; team < 2; team++)
        {
            float side = team == 0 ? -1f : 1f;
            w.Spawn(AircraftType.Base, team, new Vector3(side * lateral * 0.5f, alt + r.Range(-150f, 150f), 0f),
                new Vector3(0f, 0f, -side), v + r.Range(-10f, 10f), new BotBrain(r.NextUInt().GetHashCode()));
        }
        Sensors.Update(w);
        return w;
    }

    /// <summary>
    /// Energy edge (#133): the wide pass's geometry at one height, the row's jet at 230-260 m/s and the other at 110-130 m/s.
    /// <see cref="Play"/> gives the row to team 0 on odd seeds and team 1 on even ones, so the fast jet goes where the row is.
    /// </summary>
    static World Edge(int seed, Terrain terrain)
    {
        var w = new World(seed * 7919, terrain);
        var r = new SimRandom(seed * 31 + 7);
        float lateral = r.Range(3000f, 4000f), alt = r.Range(3500f, 6000f), fast = r.Range(230f, 260f), slow = r.Range(110f, 130f);
        int fastTeam = seed % 2 == 0 ? 1 : 0;
        for (int team = 0; team < 2; team++)
        {
            float side = team == 0 ? -1f : 1f;
            w.Spawn(AircraftType.Base, team, new Vector3(side * lateral * 0.5f, alt, 0f),
                new Vector3(0f, 0f, -side), team == fastTeam ? fast : slow, new BotBrain(r.NextUInt().GetHashCode()));
        }
        Sensors.Update(w);
        return w;
    }

    public static readonly Situation EnergyEdge = new Situation
    {
        Name = "Energy edge", Should = "energy",
        Why = "The wide pass with one jet at 230-260 m/s and the other at 110-130 m/s, at one height: about 1,800-2,800 m of "
            + "energy height apart. The fast jet must not turn level with the slow one, which out-rates it at its corner; it "
            + "goes up, where the slow jet cannot follow, and comes down on a jet with no speed left to defend.",
        Create = Edge,
    };

    public static readonly Situation[] All =
    {
        new Situation
        {
            Name = "Tight pass", Should = "pull",
            Why = "Abeam 300-700 m apart at about the corner speed: a one-circle fight where the nose that comes round first gets "
                + "the gun on in the first turn, a few seconds away. The shot is reachable, so the full pull (selling out) wins: "
                + "it is spent before the bleed matters.",
            Create = (s, t) => Pass(s, t, 300f, 700f, 160f, 200f),
        },
        new Situation
        {
            Name = "Wide pass", Should = "manage",
            Why = "Abeam 3-4 km apart, fast: nobody can reach a shot in the first turn, so the fight is two-circle and long. The "
                + "jet that dumps its speed for angles it cannot use arrives slow at the next merge; the one that held its best "
                + "sustained speed out-turns it from there and ends offensive.",
            Create = (s, t) => Pass(s, t, 3000f, 4000f, 220f, 260f),
        },
        new Situation
        {
            Name = "Slow wide pass", Should = "manage",
            Why = "Abeam 2-3 km apart, both already near the corner speed: no shot for the first turn, and a jet that pulls to "
                + "the limit now bleeds to the stall within seconds and sits there. Holding the sustained speed keeps a turn "
                + "rate the other cannot match for the rest of the fight.",
            Create = (s, t) => Pass(s, t, 2000f, 3000f, 165f, 190f),
        },
        new Situation
        {
            Name = "Low wide pass", Should = "manage",
            Why = "The slow wide pass 900-1,300 m up, under the height a bot wants before it drops the nose for speed: the jet "
                + "that sold out cannot dive to buy its speed back, so the bleed it took stays with it.",
            Create = (s, t) => Pass(s, t, 2000f, 3000f, 165f, 190f, 900f, 1300f),
        },
    };

    public static BotStyle Rule(PullRule rule, string name) => new BotStyle
    {
        Name = name, Missiles = Environment.GetEnvironmentVariable("SITGUNS") == null, Guns = true, Defend = true, Burner = true,
        Tactics = true, Pull = rule,
    };

    public static readonly BotStyle Pull = Rule(PullRule.Limit, "Pull"), Manage = Rule(PullRule.Manage, "Manage"), Situational = Rule(PullRule.Situational, "Situational");

    /// <summary>SITTRACE=3,7: print those seeds' fights every second (row first): range, nose off the other, speed, height, energy height, g, alpha, throttle, engine, missiles, defending, extending (a stalemate run out or a slash run).</summary>
    static readonly HashSet<int> TraceSeeds = new HashSet<int>((Environment.GetEnvironmentVariable("SITTRACE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse));

    sealed class Score
    {
        public int Wins, Losses, Draws, Timeouts, Fuelled;
        public float Time;
        /// <summary>Kills by the victim's nose off the killer: facing them (a head-on pass), beam, tail (the killer behind).</summary>
        public int Facing, Beam, Tail;
        /// <summary>
        /// The energy-fighter window (#133), per margin in <see cref="Margins"/>: fights in which the row's (or the column's)
        /// jet was at least that much energy height above the other while the other's nose was more than 90° off it and no
        /// shot was inside <see cref="SimConfig.BotNearShot"/>, and the seconds it spent so.
        /// </summary>
        public int[] RowFights = new int[3], ColFights = new int[3];
        public float[] RowSecs = new float[3], ColSecs = new float[3];
        /// <summary>
        /// The first pass (#145, <see cref="FirstPass"/>): summed over fights, the row's and the column's energy height at the
        /// start, at the first pass and 5 s after it (or at the last tick both jets were alive, if sooner); fights whose first
        /// pass was by range (not a shot or the 30 s cap), and the summed range at the first pass.
        /// </summary>
        public double[] RowEh = new double[3], ColEh = new double[3];
        public int ByRange;
        public double PassRange;
        /// <summary>SITPROFILE (#188): the fight's profile, and every fight's in seed order once summed.</summary>
        public Prof Profile;
        public Prof[] Profiles;
    }

    static readonly float[] Margins = { 300f, 600f, 1000f };

    static float EnergyHeight(Aircraft a) => a.Altitude + a.Speed * a.Speed / (2f * SimMath.G);

    /// <summary>Either jet's lead inside <see cref="SimConfig.BotNearShot"/> of its nose within 1,100 m (the bot's own test).</summary>
    static bool NearShot(Aircraft p, Aircraft q, float d) => d < 1100f
        && (SimMath.Angle(p.Forward, Gunnery.Aim(p, q, out _)) < SimConfig.BotNearShot * SimMath.Deg2Rad
            || SimMath.Angle(q.Forward, Gunnery.Aim(q, p, out _)) < SimConfig.BotNearShot * SimMath.Deg2Rad);

    /// <summary>Adds a tick to <paramref name="secs"/> for each margin <paramref name="me"/> is up on <paramref name="o"/> with their nose more than 90° off.</summary>
    static void Window(Aircraft me, Aircraft o, float[] secs, float dt)
    {
        if (SimMath.Angle(o.Forward, me.Position - o.Position) <= MathF.PI * 0.5f) return;
        float up = EnergyHeight(me) - EnergyHeight(o);
        for (int k = 0; k < Margins.Length; k++) if (up >= Margins[k]) secs[k] += dt;
    }

    static Score Play(int matches, Situation s, BotStyle row, BotStyle col, Terrain terrain, int first = 1, bool profile = false)
    {
        var res = new Score[matches];
        Parallel.For(0, matches, i =>
        {
            int seed = i + first;
            bool swap = seed % 2 == 0; // alternate which side is the row so the spawn cancels out
            var w = s.Create(seed, terrain);
            foreach (var a in w.Aircraft) ((BotBrain)a.Pilot).Style = (a.Team == 0) != swap ? row : col;
            var r = new Score();
            bool trace = TraceSeeds.Contains(seed);
            var lines = trace ? new List<string> { $"seed {seed} {s.Name}: {row.Name} v {col.Name}" } : null;
            float next = 0f;
            var pass = new FirstPass();
            float passAt = -1f;
            {
                var (p0, q0) = swap ? (w.Aircraft[1], w.Aircraft[0]) : (w.Aircraft[0], w.Aircraft[1]);
                r.RowEh[0] = EnergyHeight(p0); r.ColEh[0] = EnergyHeight(q0);
                if (profile) r.Profile = new Prof(p0, q0);
            }
            bool after = false;
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                if (w.Aircraft.All(a => a.Alive))
                {
                    var (p, q) = swap ? (w.Aircraft[1], w.Aircraft[0]) : (w.Aircraft[0], w.Aircraft[1]);
                    float d = Vector3.Distance(p.Position, q.Position);
                    bool near = NearShot(p, q, d);
                    if (!near)
                    {
                        Window(p, q, r.RowSecs, SimConfig.Dt);
                        Window(q, p, r.ColSecs, SimConfig.Dt);
                    }
                    if (passAt < 0f)
                    {
                        bool shot = near || p.Input.FireGun || q.Input.FireGun || w.Events.Any(e => e.Type == SimEventType.MissileLaunched);
                        r.RowEh[1] = EnergyHeight(p); r.ColEh[1] = EnergyHeight(q); r.PassRange = d;
                        if (pass.Update(p, q, shot, w.Time))
                        {
                            passAt = w.Time;
                            if (pass.ByRange) r.ByRange = 1;
                            if (trace) lines.Add($"  t {w.Time,4:0.0} first pass ({(pass.ByRange ? "range" : w.Time >= FirstPass.Cap ? "30 s" : "shot")}) d {d:0}");
                        }
                    }
                    if (!after)
                    {
                        r.RowEh[2] = EnergyHeight(p); r.ColEh[2] = EnergyHeight(q);
                        after = passAt >= 0f && w.Time >= passAt + 5f;
                    }
                    r.Profile?.Sample(SimConfig.Dt, w.Time, passAt);
                }
                if (trace && w.Time >= next && w.Aircraft.All(a => a.Alive))
                {
                    next += 1f;
                    var (p, q) = swap ? (w.Aircraft[1], w.Aircraft[0]) : (w.Aircraft[0], w.Aircraft[1]);
                    string S(Aircraft a, Aircraft o) =>
                        $"off {SimMath.Angle(a.Forward, o.Position - a.Position) * SimMath.Rad2Deg,3:0} v {a.Speed,3:0} h {a.Altitude,5:0} eh {EnergyHeight(a),5:0} g {a.LoadFactor,4:0.0} a {a.Body.Alpha * SimMath.Rad2Deg,3:0} th {a.Input.Throttle:0.0} pw {a.Body.Power:0.0} m {a.Missiles}{(a.Threat != null ? " DEF" : "    ")}{((a.Pilot as BotBrain)?.Extending == true ? " EXT" : "    ")}";
                    lines.Add($"  t {w.Time,4:0} d {Vector3.Distance(p.Position, q.Position),5:0} | {S(p, q)} | {S(q, p)}");
                }
                foreach (var e in w.Events)
                {
                    r.Profile?.Event(e, w.Time, passAt);
                    if (trace && (e.Type == SimEventType.Kill || e.Type == SimEventType.MissileLaunched)) lines.Add($"  t {w.Time,4:0} {e.Type} {e.Text}");
                    if (e.Type == SimEventType.Kill && e.ActorId >= 0)
                    {
                        var v = w.Get(e.TargetId); var k = w.Get(e.ActorId);
                        float off = SimMath.Angle(v.Forward, k.Position - v.Position) * SimMath.Rad2Deg;
                        if (off < 60f) r.Facing++; else if (off < 120f) r.Beam++; else r.Tail++;
                    }
                    if (e.Type == SimEventType.Kill && e.ActorId < 0 && !e.Text.Contains("collided with") && w.Get(e.TargetId).Fuel > 0f) r.Fuelled++;
                }
                w.Events.Clear();
            }
            if (trace)
            {
                lines.Add($"  end t {w.Time:0} winner {(w.Winner < 0 ? "none" : (w.Winner == 0) != swap ? row.Name : col.Name)}");
                lock (TraceSeeds) Console.WriteLine(string.Join("\n", lines));
            }
            int winner = w.Winner;
            if (swap && winner >= 0) winner = 1 - winner;
            if (winner == 0) r.Wins++; else if (winner == 1) r.Losses++; else r.Draws++;
            if (r.Profile != null) r.Profile.Winner = winner;
            if (w.Time >= w.TimeLimit - 0.01f) r.Timeouts++;
            r.Time = w.Time;
            for (int k = 0; k < Margins.Length; k++)
            {
                if (r.RowSecs[k] > 0f) r.RowFights[k] = 1;
                if (r.ColSecs[k] > 0f) r.ColFights[k] = 1;
            }
            res[i] = r;
        });
        return new Score
        {
            Wins = res.Sum(r => r.Wins), Losses = res.Sum(r => r.Losses), Draws = res.Sum(r => r.Draws),
            Timeouts = res.Sum(r => r.Timeouts), Fuelled = res.Sum(r => r.Fuelled), Time = res.Average(r => r.Time),
            Facing = res.Sum(r => r.Facing), Beam = res.Sum(r => r.Beam), Tail = res.Sum(r => r.Tail),
            RowFights = Enumerable.Range(0, 3).Select(k => res.Sum(r => r.RowFights[k])).ToArray(),
            ColFights = Enumerable.Range(0, 3).Select(k => res.Sum(r => r.ColFights[k])).ToArray(),
            RowSecs = Enumerable.Range(0, 3).Select(k => res.Sum(r => r.RowSecs[k])).ToArray(),
            ColSecs = Enumerable.Range(0, 3).Select(k => res.Sum(r => r.ColSecs[k])).ToArray(),
            RowEh = Enumerable.Range(0, 3).Select(k => res.Sum(r => r.RowEh[k])).ToArray(),
            ColEh = Enumerable.Range(0, 3).Select(k => res.Sum(r => r.ColEh[k])).ToArray(),
            ByRange = res.Sum(r => r.ByRange), PassRange = res.Sum(r => r.PassRange),
            Profiles = profile ? res.Select(r => r.Profile).ToArray() : null,
        };
    }

    static float Rate(Score t) => t.Wins + t.Losses == 0 ? 50f : 100f * t.Wins / (t.Wins + t.Losses);

    /// <summary>
    /// Each situation: always-pull against always-manage (does the right strategy win where BFM says it should?), then the
    /// situational bot against each. Last, the situational bot over the mixed set (every situation, the neutral pass and the
    /// normal start).
    /// </summary>
    public static void Run(int matches, Terrain terrain, Func<int, World> neutral, Func<int, World> normal, Report report)
    {
        if (ProfileOn) { ProfileRun(matches, terrain, report); return; }
        Console.WriteLine($"SITUATIONS, 1v1 ({matches} matches a pairing): row w/l/d (row's % of decided)\n");
        bool mirror = Environment.GetEnvironmentVariable("SITMIRROR") != null;
        var pairs = !mirror
            ? new[] { (Pull, Manage), (Situational, Pull), (Situational, Manage) }
            : new[] { (Pull, Rule(PullRule.Limit, "Pull 2")), (Manage, Rule(PullRule.Manage, "Manage 2")), (Situational, Rule(PullRule.Situational, "Situational 2")) };
        var mixed = mirror ? new Dictionary<string, Score>() : pairs.Skip(1).ToDictionary(p => p.Item2.Name, _ => new Score());
        var sets = All.Select(s => (s.Name, s.Should, s.Create))
            .Append(("Neutral pass", "-", (Func<int, Terrain, World>)((seed, _) => neutral(seed))))
            .Append(("Normal start", "-", (Func<int, Terrain, World>)((seed, _) => normal(seed))));
        var windows = new List<(string Start, string Pair, Score Score, bool Row)>();
        Console.WriteLine($"{"situation",-16} {"BFM says",8}{string.Concat(pairs.Select(p => $"  {p.Item1.Name + " v " + p.Item2.Name,22}"))}  {"secs",5}  {"timeout",7}  {"fuelled crash",13}  {"kills facing/beam/tail",22}");
        foreach (var (name, should, create) in sets)
        {
            var s = new Situation { Name = name, Create = create };
            Console.Write($"{name,-16} {should,8}");
            float secs = 0f; int timeouts = 0, fuelled = 0;
            var aspect = new int[3];
            foreach (var (r, c) in pairs)
            {
                var t = Play(matches, s, r, c, terrain);
                secs += t.Time / pairs.Length; timeouts += t.Timeouts; fuelled += t.Fuelled;
                aspect[0] += t.Facing; aspect[1] += t.Beam; aspect[2] += t.Tail;
                Console.Write($"  {$"{t.Wins}/{t.Losses}/{t.Draws} ({Rate(t):0}%)",22}");
                report.Add("situations", $"{name}: {r.Name} v {c.Name}", $"1-{matches}", new Dictionary<string, double>
                {
                    ["wins"] = t.Wins, ["losses"] = t.Losses, ["draws"] = t.Draws, ["winPct"] = Rate(t),
                    ["timeouts"] = t.Timeouts, ["fuelledCrashes"] = t.Fuelled, ["secs"] = t.Time,
                    ["facingKills"] = t.Facing, ["beamKills"] = t.Beam, ["tailKills"] = t.Tail,
                });
                if (should == "manage" && !mirror && r == Pull && c == Manage) windows.Add((name, "Manage v Pull", t, false));
                if (should == "manage" && !mirror && r == Situational && c == Pull) windows.Add((name, "Situational v Pull", t, true));
                if (mixed.TryGetValue(c.Name, out var m) && r == Situational)
                {
                    m.Wins += t.Wins; m.Losses += t.Losses; m.Draws += t.Draws; m.Timeouts += t.Timeouts; m.Fuelled += t.Fuelled;
                }
            }
            Console.WriteLine($"  {secs,5:0}  {timeouts,7}  {fuelled,13}  {$"{aspect[0]}/{aspect[1]}/{aspect[2]}",22}");
        }
        Console.WriteLine();
        EnergyEdgeRun(matches, terrain, mirror, windows, report);
        foreach (var (opp, m) in mixed)
        {
            Console.WriteLine($"mixed set, Situational v {opp}: {m.Wins}/{m.Losses}/{m.Draws} ({Rate(m):0}% of decided), {m.Timeouts} timeouts, {m.Fuelled} fuelled crashes");
            report.Add("situations", $"mixed: Situational v {opp}", "all", new Dictionary<string, double>
            {
                ["wins"] = m.Wins, ["losses"] = m.Losses, ["draws"] = m.Draws, ["winPct"] = Rate(m), ["timeouts"] = m.Timeouts, ["fuelledCrashes"] = m.Fuelled,
            });
        }
        Console.WriteLine("\nWhat BFM says, and why:");
        foreach (var s in All.Append(EnergyEdge)) Console.WriteLine($"  {s.Name} ({s.Should}): {s.Why}");
        Console.WriteLine();
        Stalemate.Run(matches, terrain, report);
    }

    /// <summary>
    /// Energy edge (#133), apart from the mixed set: the fast jet (always the row) flies Pull, Manage and Situational against
    /// a slow always-pull jet. SITMIRROR=1 flies fast Pull v slow Pull twice, on different seeds: the spread. Then the
    /// energy-fighter windows: how often, and for how long, the managing jet had the edge with the other nose off it.
    /// </summary>
    static void EnergyEdgeRun(int matches, Terrain terrain, bool mirror, List<(string Start, string Pair, Score Score, bool Row)> windows, Report report)
    {
        var slow = Rule(PullRule.Limit, "slow Pull");
        var runs = !mirror
            ? new[] { (Pull, 1), (Manage, 1), (Situational, 1) }
            : new[] { (Pull, 1), (Pull, matches + 1) };
        Console.WriteLine($"{"Energy edge",-16} {EnergyEdge.Should,8}{string.Concat(runs.Select(x => $"  {"fast " + x.Item1.Name + " v slow Pull" + (x.Item2 > 1 ? " (seeds 2)" : ""),30}"))}  {"secs",5}  {"timeout",7}  {"fuelled crash",13}  {"kills facing/beam/tail",22}");
        Console.Write($"{"",-16} {"",8}");
        float secs = 0f; int timeouts = 0, fuelled = 0;
        var aspect = new int[3];
        var edge = new List<(BotStyle, int, Score)>();
        foreach (var (row, first) in runs)
        {
            var t = Play(matches, EnergyEdge, row, slow, terrain, first);
            edge.Add((row, first, t));
            secs += t.Time / runs.Length; timeouts += t.Timeouts; fuelled += t.Fuelled;
            aspect[0] += t.Facing; aspect[1] += t.Beam; aspect[2] += t.Tail;
            Console.Write($"  {$"{t.Wins}/{t.Losses}/{t.Draws} ({Rate(t):0}%)",30}");
            report.Add("situations-edge", $"Energy edge: fast {row.Name} v slow Pull", $"{first}-{first + matches - 1}", new Dictionary<string, double>
            {
                ["wins"] = t.Wins, ["losses"] = t.Losses, ["draws"] = t.Draws, ["winPct"] = Rate(t),
                ["timeouts"] = t.Timeouts, ["fuelledCrashes"] = t.Fuelled, ["secs"] = t.Time,
                ["facingKills"] = t.Facing, ["beamKills"] = t.Beam, ["tailKills"] = t.Tail,
            });
            if (!mirror) windows.Add(("Energy edge", $"fast {row.Name} v slow Pull", t, true));
        }
        Console.WriteLine($"  {secs,5:0}  {timeouts,7}  {fuelled,13}  {$"{aspect[0]}/{aspect[1]}/{aspect[2]}",22}");

        // The first pass (#145): does the fast jet arrive with its edge?
        Console.WriteLine($"\nEnergy edge, the first pass (#145): mean energy height (m) of the fast jet / the slow jet / the difference, at the start,");
        Console.WriteLine($"at the first pass and 5 s after it; share of first passes by range (not a shot or the {FirstPass.Cap:0} s cap), and mean range at the pass");
        Console.WriteLine($"{"pair",-30}  {"start",-20}  {"first pass",-20}  {"pass + 5 s",-20}  {"by range",8}  {"range",6}");
        foreach (var (row, first, t) in edge)
        {
            double n = matches;
            string E(int k) => $"{t.RowEh[k] / n:0}/{t.ColEh[k] / n:0}/{(t.RowEh[k] - t.ColEh[k]) / n:0}";
            Console.WriteLine($"{"fast " + row.Name + (first > 1 ? " (seeds 2)" : ""),-30}  {E(0),-20}  {E(1),-20}  {E(2),-20}  {$"{100.0 * t.ByRange / n:0}%",8}  {t.PassRange / n,6:0}");
            report.Add("situations-pass", $"Energy edge: fast {row.Name} v slow Pull", $"{first}-{first + matches - 1}", new Dictionary<string, double>
            {
                ["ownStart"] = t.RowEh[0] / n, ["theirStart"] = t.ColEh[0] / n, ["edgeStart"] = (t.RowEh[0] - t.ColEh[0]) / n,
                ["ownPass"] = t.RowEh[1] / n, ["theirPass"] = t.ColEh[1] / n, ["edgePass"] = (t.RowEh[1] - t.ColEh[1]) / n,
                ["ownAfter"] = t.RowEh[2] / n, ["theirAfter"] = t.ColEh[2] / n, ["edgeAfter"] = (t.RowEh[2] - t.ColEh[2]) / n,
                ["byRangePct"] = 100.0 * t.ByRange / n, ["passRange"] = t.PassRange / n,
            });
        }
        if (windows.Count == 0) { Console.WriteLine(); return; }

        Console.WriteLine($"\nEnergy-fighter windows (#133): the managing jet (the fast jet in Energy edge) at least this much energy height up, the other");
        Console.WriteLine($"nose more than 90° off it, no shot inside {SimConfig.BotNearShot:0}°: share of fights that reach it, and mean seconds in it per fight that does");
        Console.WriteLine($"{"start",-16} {"pair",-26}{string.Concat(Margins.Select(m => $"  {$">= {m:0} m",16}"))}");
        foreach (var (start, pair, t, isRow) in windows)
        {
            var fights = isRow ? t.RowFights : t.ColFights;
            var wsecs = isRow ? t.RowSecs : t.ColSecs;
            Console.Write($"{start,-16} {pair,-26}");
            var metrics = new Dictionary<string, double>();
            for (int k = 0; k < Margins.Length; k++)
            {
                float share = 100f * fights[k] / matches, mean = fights[k] > 0 ? wsecs[k] / fights[k] : 0f;
                Console.Write($"  {$"{share:0}% {mean:0.0} s",16}");
                metrics[$"share{Margins[k]:0}"] = share; metrics[$"secs{Margins[k]:0}"] = mean;
            }
            Console.WriteLine();
            report.Add("situations-windows", $"{start}: {pair}", $"1-{matches}", metrics);
        }
        Console.WriteLine();
    }
}
