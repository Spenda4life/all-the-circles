using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

/// <summary>
/// The standard sim run and report (docs/sim-report.md). One JSON spec file fully defines a 1v1 run in three parts:
/// aircraft (the two jets and the flight rules both obey), strategy (how each bot flies) and restrictions (weapons, the
/// circle rule, the start, how many fights on which seeds). The report repeats the resolved spec, so a report alone says
/// how to fly it again, then gives the same outcome table for every run: wins, kill types, first shot, first to the six,
/// match length, head-on kills and which circle the fight was really flown in.
/// </summary>
static class SimRun
{
    // ---------- The spec ----------

    public sealed class Spec
    {
        public string Name = "unnamed";
        public string Notes = "";
        public AircraftPart Aircraft = new AircraftPart();
        public StrategyPart Strategy = new StrategyPart();
        public RestrictionPart Restrictions = new RestrictionPart();
        /// <summary>The rows of the report: each flies the spec with these restrictions changed. Empty: one row as written.</summary>
        public List<Condition> Conditions = new List<Condition>();
        /// <summary>Also fly every row as a mirror of two default jets with the default plan: it should read about 50%.</summary>
        public bool Control = true;
        /// <summary>Pass marks: in the named row, the named jet wins at least this share of decided fights.</summary>
        public List<Target> Targets = new List<Target>();
        /// <summary>What the balance picture and the benchmark are scored against.</summary>
        public BalanceGoals Goals = new BalanceGoals();
    }

    /// <summary>The balance goals (owner, 2026-12-22). The first jet listed is the two-circle (rate) jet, the second the one-circle (radius) jet.</summary>
    public sealed class BalanceGoals
    {
        /// <summary>The first jet's share of all decided fights.</summary>
        public float Overall = 0.5f;
        /// <summary>The first jet's share of two-circle fights.</summary>
        public float TwoCircle = 0.7f;
        /// <summary>The second jet's share of one-circle fights.</summary>
        public float OneCircle = 0.7f;
    }

    public sealed class AircraftPart
    {
        /// <summary>Flight rules both jets obey (off by default: the game as it is).</summary>
        public FlightRules Common = new FlightRules();
        /// <summary>Exactly two jets. Every number is relative to the game's default airframe.</summary>
        public List<JetSpec> Jets = new List<JetSpec>();
    }

    public sealed class FlightRules
    {
        /// <summary>Pulling hard below this x the 1 g stall speed departs the jet (0: off). SimConfig.DepartSpeed.</summary>
        public float DepartBelowStall = 0f;
        /// <summary>Seconds a departed jet is unloaded, nose down, before it answers the stick again.</summary>
        public float DepartSeconds = 2.5f;
        /// <summary>Slow-flight alpha cut: the limit shrinks below this dynamic pressure, Pa (0: off).</summary>
        public float SlowAlphaFromPa = 0f;
        public float SlowAlphaToPa = 2000f;
        /// <summary>Share of the alpha limit left at <see cref="SlowAlphaToPa"/>.</summary>
        public float SlowAlphaShare = 0.5f;
    }

    public sealed class JetSpec
    {
        public string Name = "jet";
        /// <summary>"RateJet" or "RadiusJet": the game's own jet as it is, and the changes to the default airframe below are not used.</summary>
        [JsonConverter(typeof(JsonStringEnumConverter))] public AircraftType? Game = null;
        /// <summary>x the default wing area.</summary>
        public float Wing = 1f;
        /// <summary>x the default dry and burner thrust.</summary>
        public float Thrust = 1f;
        /// <summary>x the default induced drag factor.</summary>
        public float InducedDrag = 1f;
        /// <summary>kg on top of the default empty mass.</summary>
        public float ExtraMass = 0f;
        /// <summary>Burner boost on top of the default.</summary>
        public float ExtraBoost = 0f;
        /// <summary>The flight computer's g limit (null: the default).</summary>
        public float? MaxG;
        /// <summary>Missiles carried (used only when the restrictions allow missiles).</summary>
        public int Missiles = 4;
    }

    public sealed class StrategyPart
    {
        /// <summary>Bots read the turn edge from the best turn rate (true), or the old 1/corner-speed reading that takes a higher g limit for a worse turn (false).</summary>
        public bool MatchupByRate = true;
        /// <summary>Degrees: a bot holding a chosen circle lets go once its nose is this close to the other jet.</summary>
        public float CircleReleaseDeg = 90f;
        /// <summary>Each jet's plan, by jet name. A jet left out flies the default plan.</summary>
        public Dictionary<string, BotPlan> Jets = new Dictionary<string, BotPlan>();
    }

    public sealed class BotPlan
    {
        /// <summary>auto: the bot reads the matchup (turn, or slash when slower-turning and faster). slash: always one pass, run, come back.</summary>
        public string Plan = "auto";
        /// <summary>limit (always pull to the limit), manage (hold the sustained turn), situational.</summary>
        public string Pull = "limit";
        /// <summary>The circle this bot picks at a pass when the restrictions leave it free: none, two or one.</summary>
        public string Circle = "none";
        /// <summary>Rate fighter: never below 0.85 x corner speed; unloads and runs to get it back.</summary>
        public bool RateFight = false;
        /// <summary>Runs out on dry power, not the burner.</summary>
        public bool DryRun = false;
        /// <summary>A slow jet pointing at it from outside gun range is kept on the beam while this bot climbs.</summary>
        public bool PunishSlow = false;
    }

    public sealed class RestrictionPart
    {
        /// <summary>guns, or full (guns and missiles).</summary>
        public string Weapons = "guns";
        /// <summary>free (bots fly their own plan), two-circle or one-circle (both bots pick that circle at every pass).</summary>
        public string Circle = "free";
        /// <summary>Damage per gun hit (health 100). Left out of a spec: the game's own (<see cref="GunDef.Damage"/>).</summary>
        public float GunDamage = WeaponDefs.Gun.Damage;
        /// <summary>No gun shot while the target's nose is within this many degrees of the shooter (0: head-on shots allowed).</summary>
        public float NoHeadOnGunDeg = 0f;
        public int Fights = 2000;
        public int FirstSeed = 10001;
        /// <summary>Start: the two jets pass on opposite headings, this far abeam (m, drawn per fight).</summary>
        public float[] AbeamM = { 150f, 400f };
        public float[] AltitudeM = { 3000f, 6000f };
        /// <summary>Each jet's height differs from the fight's by up to this (m).</summary>
        public float AltitudeJitterM = 30f;
        /// <summary>Each jet enters at this x its own corner speed (0: both drawn from <see cref="EntrySpeedMps"/>).</summary>
        public float EntryCornerFactor = 1.1f;
        public float[] EntrySpeedMps = { 170f, 240f };
        /// <summary>A fight still going at this time is a draw.</summary>
        public float? TimeLimitS = null; // null: none, as in the game; the SAM sites end it
        /// <summary>"First to the six": first to hold the other's six (inside 1,200 m, within 20 deg of the nose and 60 deg of its tail) this long.</summary>
        public float SixHoldS = 2f;
    }

    public sealed class Condition
    {
        public string Label;
        /// <summary>Overrides restrictions.circle when set.</summary>
        public string Circle;
        /// <summary>Overrides restrictions.weapons when set.</summary>
        public string Weapons;
        /// <summary>With circle free: overrides each named jet's own circle (none, two or one) from its strategy.</summary>
        public Dictionary<string, string> OwnCircle = null;
        /// <summary>
        /// pass (null: the pass start the restrictions describe) or match: the game's own match, built by
        /// <see cref="MatchSetup.Create"/> on seeds whose jet draw is one rate jet against one radius jet.
        /// </summary>
        public string Start = null;
        /// <summary>
        /// Match rows: the kind of fight the first turn is set to, one-circle or two-circle. At the first pass both bots are
        /// turned the way round that makes it (<see cref="FirstTurnSteer"/>), then fight on as they always do. Null: free.
        /// </summary>
        public string FirstTurn = null;
        /// <summary>With firstTurn: both bots keep going the way round it set for the rest of the fight, so every turn is that kind (<see cref="BotBrain.SetWay"/>).</summary>
        public bool EveryTurn = false;
        /// <summary>Per-row flight and gun rules: null keeps the spec's (aircraft.common and restrictions).</summary>
        public float? DepartBelowStall = null, DepartSeconds = null, GunDamage = null, NoHeadOnGunDeg = null;
    }

    public sealed class Target
    {
        public string Condition = null, Jet = null;
        public float MinWinShare = 0.7f;
    }

    static readonly JsonSerializerOptions Json = new JsonSerializerOptions
    {
        IncludeFields = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // a misspelt knob is an error, not a silent default
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // ---------- One fight's outcome ----------

    struct Fight
    {
        public int Winner;          // 0 or 1 (the jet's index), -1 draw
        public string KillType;     // gun, missile, ground, collision, arena, time
        public float Length;
        public float Pass;          // when the first pass was, -1 never
        public int CleanShot;       // first after the first pass with a clean gun shot, -1 none; times are from the pass
        public float CleanShotTime;
        public int GunHit;          // first after the first pass to land a gun hit, -1 none
        public float GunHitTime;
        public float[] Turned, Flown; // each jet's degrees turned and metres flown in the first minute after the pass
        public float TurnTime;      // the seconds of that minute flown: less when the fight ends in it
        public int FirstSix;        // -1 none
        public float FirstSixTime;
        public bool HeadOnGunKill;
        public float SameWay, OppositeWay; // seconds inside 3 km with both turning hard the same way round (two-circle or a tail chase) or opposite (one-circle)
        public int FirstTurn;       // the circle the first pass was flown into: +1 two-circle, -1 one-circle, 0 no pass or no clear turn
        public List<string> TurnLog; // measuring only: one line a turn between two meetings
        public string PosLog;
        public string Probe;        // measuring only: how the jets come round to each other the first time after the pass
        public int WinnerTeam;      // the winner's team (0 or 1), -1 draw: the seat check of a match row
    }

    static void CheckFirstTurn(Condition c)
    {
        if (c.FirstTurn is not (null or "one-circle" or "two-circle")) throw new ArgumentException("firstTurn: one-circle or two-circle");
        if (c.EveryTurn && c.FirstTurn == null) throw new ArgumentException("everyTurn needs firstTurn");
        if (c.FirstTurn != null && !IsMatch(c)) throw new ArgumentException("firstTurn needs \"start\": \"match\"");
        if (c.FirstTurn != null && c.OwnCircle != null) throw new ArgumentException("firstTurn and ownCircle both pick the circle: use one");
    }

    static bool IsMatch(Condition c) => c.Start switch { null or "pass" => false, "match" => true, _ => throw new ArgumentException("start: pass or match") };

    // ---------- Run ----------

    public static int Run(string specPath, string outPath, int? fights, bool determinism = false)
    {
        if (determinism)
        {
            // Fly the spec twice: byte-equal JSON means every number in every row repeated.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var (_, first, _) = Build(specPath, fights);
            var (_, second, _) = Build(specPath, fights);
            if (first != second) { Console.WriteLine("NOT DETERMINISTIC: the same seeds gave different numbers"); return 1; }
            Console.WriteLine($"deterministic: {specPath} flown twice, identical ({clock.Elapsed.TotalSeconds:0} s)");
            return 0;
        }
        string svgPath = outPath == null ? null : Path.ChangeExtension(outPath, ".svg");
        var (text, json, svg) = Build(specPath, fights, svgPath == null ? null : Path.GetFileName(svgPath));
        Console.Write(text);
        if (outPath != null)
        {
            File.WriteAllText(outPath, text);
            File.WriteAllText(Path.ChangeExtension(outPath, ".json"), json);
            File.WriteAllText(svgPath, svg);
            Console.Error.WriteLine($"balance picture: {BalancePicture.Png(svgPath) ?? svgPath}");
        }
        return 0;
    }

    static (string md, string json, string svg) Build(string specPath, int? fights, string picture = null)
    {
        var spec = JsonSerializer.Deserialize<Spec>(File.ReadAllText(specPath), Json);
        if (fights.HasValue) spec.Restrictions.Fights = fights.Value;
        if (spec.Aircraft.Jets.Count != 2) throw new ArgumentException("aircraft.jets must list exactly two jets");
        foreach (var j in spec.Aircraft.Jets) j.MaxG ??= j.Game is AircraftType game ? AircraftDefs.Get(game).Fbw.MaxG : FlightDefaults.Fbw.MaxG;
        foreach (var j in spec.Aircraft.Jets) if (!spec.Strategy.Jets.ContainsKey(j.Name)) spec.Strategy.Jets[j.Name] = new BotPlan();
        if (spec.Conditions.Count == 0) spec.Conditions.Add(new Condition { Label = spec.Restrictions.Circle });
        foreach (var c in spec.Conditions) { c.Circle ??= spec.Restrictions.Circle; c.Weapons ??= spec.Restrictions.Weapons; c.Label ??= c.FirstTurn ?? c.Circle; CheckFirstTurn(c); }
        bool anyMatch = spec.Conditions.Any(IsMatch), allMatch = spec.Conditions.All(IsMatch);
        int[] matchSeeds = anyMatch ? MatchSeeds(spec.Restrictions.FirstSeed, spec.Restrictions.Fights) : null;

        // The shared rules are global: one spec per process.
        var fr = spec.Aircraft.Common;
        SimConfig.DepartSpeed = fr.DepartBelowStall; SimConfig.DepartTime = fr.DepartSeconds;
        SimConfig.SlowAlphaQ1 = fr.SlowAlphaFromPa; SimConfig.SlowAlphaQ0 = fr.SlowAlphaToPa; SimConfig.SlowAlphaShare = fr.SlowAlphaShare;
        SimConfig.BotMatchupRate = spec.Strategy.MatchupByRate;
        SimConfig.BotCircleRelease = spec.Strategy.CircleReleaseDeg;
        SimConfig.BotNoHeadOn = spec.Restrictions.NoHeadOnGunDeg;
        WeaponDefs.Gun.Damage = spec.Restrictions.GunDamage;

        var jets = spec.Aircraft.Jets.Select(ToVariant).ToArray();
        var md = new StringBuilder();
        var json = new Dictionary<string, object> { ["spec"] = spec };
        md.AppendLine($"# Sim report: {spec.Name}");
        md.AppendLine();
        if (spec.Notes != "") { md.AppendLine(spec.Notes); md.AppendLine(); }
        WriteSpec(md, spec);

        md.AppendLine("## Jets as flown (4,000 m, full burner)");
        md.AppendLine();
        md.AppendLine("| Jet | Mass kg | Wing loading kg/m2 | g limit | Corner m/s | Best turn deg/s | Sustained deg/s at m/s | Top speed m/s |");
        md.AppendLine("|---|---|---|---|---|---|---|");
        var perf = new Dictionary<string, Jets.Performance>();
        foreach (var (v, js) in jets.Zip(spec.Aircraft.Jets))
        {
            var p = Jets.Measure(v); perf[v.Name] = p;
            md.AppendLine($"| {v.Name} | {p.Mass:0} | {p.WingLoading:0} | {js.MaxG:0.#} | {p.BestTurnSpeed:0} | {p.BestTurn:0.0} | {p.SustainedTurn:0.0} at {p.SustainedSpeed:0} | {p.TopSpeed:0} |");
        }
        md.AppendLine();

        var rows = new List<RowOut>();
        md.AppendLine("## Results");
        md.AppendLine();
        if (picture != null) { md.AppendLine($"![Balance against the goals]({picture})"); md.AppendLine(); }
        if (!allMatch) md.AppendLine($"Each row is {spec.Restrictions.Fights:N0} fights on seeds {spec.Restrictions.FirstSeed}-{spec.Restrictions.FirstSeed + spec.Restrictions.Fights - 1}. Shares are of decided fights unless marked; ± is the 95% interval.");
        else md.AppendLine($"Each row is {spec.Restrictions.Fights:N0} fights: the first {spec.Restrictions.Fights:N0} seeds from {spec.Restrictions.FirstSeed} whose jet draw is one rate jet against one radius jet (up to seed {matchSeeds[^1]}). Shares are of decided fights unless marked; ± is the 95% interval.");
        if (anyMatch && !allMatch) md.AppendLine($"Match rows fly the first {spec.Restrictions.Fights:N0} seeds from {spec.Restrictions.FirstSeed} whose jet draw is one rate jet against one radius jet (up to seed {matchSeeds[^1]}).");
        md.AppendLine();
        var a = jets[0].Name; var b = jets[1].Name;
        md.AppendLine($"| Condition | {a} wins | Ended by the SAMs | Kills by {a}: gun / missile / ground | Kills by {b}: gun / missile / ground | First clean shot: {a} / {b} / none | First gun hit: {a} / {b} / none | Turn flown, deg/s on m: {a} / {b} | First to the six: {a} / {b} / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        var detail = new StringBuilder();
        foreach (var c in spec.Conditions)
        {
            // The rules are process-global: set this row's, fly it, put the spec's back (rows run one after another).
            float depart = SimConfig.DepartSpeed, departTime = SimConfig.DepartTime, noHeadOn = SimConfig.BotNoHeadOn, gun = WeaponDefs.Gun.Damage;
            if (c.DepartBelowStall.HasValue) SimConfig.DepartSpeed = c.DepartBelowStall.Value;
            if (c.DepartSeconds.HasValue) SimConfig.DepartTime = c.DepartSeconds.Value;
            if (c.NoHeadOnGunDeg.HasValue) SimConfig.BotNoHeadOn = c.NoHeadOnGunDeg.Value;
            if (c.GunDamage.HasValue) WeaponDefs.Gun.Damage = c.GunDamage.Value;
            Fight[] res;
            try { res = IsMatch(c) ? FlyMatch(c, new[] { a, b }, matchSeeds, spec.Restrictions.SixHoldS) : Fly(spec, c, jets, spec.Strategy.Jets[a], spec.Strategy.Jets[b]); }
            finally { SimConfig.DepartSpeed = depart; SimConfig.DepartTime = departTime; SimConfig.BotNoHeadOn = noHeadOn; WeaponDefs.Gun.Damage = gun; }
            var s = Summarise(res, a, b);
            if (Environment.GetEnvironmentVariable("TRIAL_CSV") is { } csv)
                File.WriteAllLines(csv + ".turns", res.SelectMany((x, i) => x.TurnLog.Select(l => $"{i},{x.Winner},{l}")));
            if (Environment.GetEnvironmentVariable("TRIAL_CSV") is { } csv3) File.WriteAllLines(csv3 + ".pos", res.Select(x => FormattableString.Invariant($"{x.Winner},{x.KillType}|{x.PosLog}")));
            if (Environment.GetEnvironmentVariable("TRIAL_CSV") is { } csv2)
                foreach (var x in res) File.AppendAllText(csv2, FormattableString.Invariant($"{c.Label},{x.Winner},{x.KillType},{x.Length:0.0},{x.Pass:0.0},{x.FirstTurn},{(x.HeadOnGunKill ? 1 : 0)},{x.SameWay:0.0},{x.OppositeWay:0.0}{x.Probe}\n"));
            if (IsMatch(c)) s.Team0Wins = res.Count(f => f.WinnerTeam == 0);
            rows.Add(new RowOut { Condition = c.Label, Circle = c.Circle, Weapons = c.Weapons, Control = false, FirstTurn = c.FirstTurn, EveryTurn = c.EveryTurn, Free = IsMatch(c) && c.FirstTurn == null, Summary = s });
            md.AppendLine(Row(c.Label, s, a, b));
            detail.AppendLine(Detail(c.Label, s, a, b));
            if (spec.Control && !IsMatch(c))
            {
                var std = new Jets.Variant { Name = "Standard" };
                var cres = Fly(spec, new Condition { Label = c.Label, Circle = c.Circle, Weapons = c.Weapons }, new[] { std, std }, new BotPlan(), new BotPlan());
                var cs = Summarise(cres, "Standard A", "Standard B");
                rows.Add(new RowOut { Condition = c.Label, Circle = c.Circle, Weapons = c.Weapons, Control = true, Summary = cs });
                md.AppendLine(Row($"Control: {c.Label} (default jets, default plan; first slot's share)", cs, "A", "B"));
            }
        }
        md.AppendLine();
        if (spec.Targets.Count > 0)
        {
            md.AppendLine("## Pass marks");
            md.AppendLine();
            foreach (var t in spec.Targets)
            {
                var row = rows.FirstOrDefault(r => r.Condition == t.Condition && !r.Control);
                if (row == null) { md.AppendLine($"- {t.Condition}: no such row"); continue; }
                var sm = row.Summary;
                float share = t.Jet == a ? sm.WinShare : 1f - sm.WinShare;
                md.AppendLine($"- {t.Condition}: {t.Jet} wins {share * 100f:0}% (needs {t.MinWinShare * 100f:0}%): **{(share >= t.MinWinShare ? "pass" : "fail")}**");
            }
            md.AppendLine();
        }
        var panels = Panels(spec, rows, a, md);
        md.AppendLine("## Detail by row");
        md.AppendLine();
        md.Append(detail);
        md.AppendLine("## Definitions");
        md.AppendLine();
        md.AppendLine("- **Wins**: share of decided fights (a fight ends when one jet dies; if both die at once, the one hurt less before that wins, then the one with more energy).");
        md.AppendLine("- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.");
        md.AppendLine("- **First clean shot**: first jet after the first pass to have a gun solution (gun lead within 2 deg, inside 1,100 m) with the other jet's nose at least 60 deg off it.");
        md.AppendLine("- **First gun hit**: first jet to land a round after the first pass, head-on or not.");
        md.AppendLine($"- **Turn flown**: how fast each jet's path really curved in the first {TurnRateS:0} s after the first pass, straight flying included, and the circle that makes at its mean speed. Set it against the held turn in the table of jets.");
        md.AppendLine($"- **First to the six**: first jet to hold the other's six for {spec.Restrictions.SixHoldS:0.#} s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).");
        md.AppendLine("- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.");
        md.AppendLine("- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.");
        md.AppendLine("- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.");

        json["jets"] = perf.ToDictionary(kv => kv.Key, kv => new { mass = kv.Value.Mass, wingLoading = kv.Value.WingLoading, cornerSpeed = kv.Value.BestTurnSpeed, bestTurn = kv.Value.BestTurn, sustainedTurn = kv.Value.SustainedTurn, sustainedSpeed = kv.Value.SustainedSpeed, topSpeed = kv.Value.TopSpeed });
        json["rows"] = rows;
        string guns = $"{MathF.Ceiling(100f / spec.Restrictions.GunDamage):0} gun hits up close to kill";
        return (md.ToString(), JsonSerializer.Serialize(json, Json), BalancePicture.Svg(spec.Name, $"Bots, {spec.Restrictions.Fights:N0} fights a row, {guns}", a, b, panels));
    }

    /// <summary>
    /// The balance picture's blocks: the benchmark first (rows with a set first turn, scored on the fights that went the way
    /// they were set, and the row with nothing set), then every other row as it was flown. The benchmark also gets its own table in the report.
    /// </summary>
    static List<BalancePicture.Panel> Panels(Spec spec, List<RowOut> rows, string a, StringBuilder md)
    {
        var g = spec.Goals;
        var panels = new List<BalancePicture.Panel>();
        static float Share(int won, int of) => of == 0 ? 0.5f : (float)won / of;
        var setTwo = rows.FirstOrDefault(r => r.FirstTurn == "two-circle")?.Summary;
        var setOne = rows.FirstOrDefault(r => r.FirstTurn == "one-circle")?.Summary;
        if (setTwo != null && setOne != null)
        {
            float two = Share(setTwo.TwoCircleWins0, setTwo.TwoCircleFights), one = Share(setOne.OneCircleWins0, setOne.OneCircleFights);
            int wentTwo = setTwo.TwoCircleFights, ofTwo = setTwo.Wins0 + setTwo.Wins1, wentOne = setOne.OneCircleFights, ofOne = setOne.Wins0 + setOne.Wins1;
            bool every = rows.Where(r => r.FirstTurn != null).All(r => r.EveryTurn);
            var free = rows.FirstOrDefault(r => r.Free)?.Summary;
            float all = free?.WinShare ?? (two + one) / 2f; // the game as it is; without that row, as many of each kind, whatever share went as set
            float everyTwo = setTwo.WinShare, everyOne = setOne.WinShare;
            md.AppendLine("## Benchmark");
            md.AppendLine();
            md.AppendLine((every ? "In the set fights both bots go the set way round for the whole fight." : "The first turn is set; the bots fly everything after it.")
                + " They are scored on the fights whose first turn went the way it was set. " + (free != null ? "Unrestricted is the row with nothing set." : "All fights is the mean of the two kinds, so each counts the same."));
            md.AppendLine();
            string allName = free != null ? "Unrestricted" : "All";
            float everyAll = free?.WinShare ?? (everyTwo + everyOne) / 2f;
            md.AppendLine($"| Fights | {a} wins | Goal | Ended by the SAMs | Went as set, of decided | {a} wins, went as set or not | Turning time in the set circle |");
            md.AppendLine("|---|---|---|---|---|---|---|");
            md.AppendLine($"| {allName} | **{all * 100f:0}%**{(free != null ? $" ±{free.WinInterval * 100f:0}" : "")} | {g.Overall * 100f:0}% | {(free != null ? Pct(free.ByTrucks, free.Fights) : "")} | | {everyAll * 100f:0}% | |");
            md.AppendLine($"| Two-circle | **{two * 100f:0}%** ±{Interval(two, wentTwo):0} | {g.TwoCircle * 100f:0}% | {Pct(setTwo.ByTrucks, setTwo.Fights)} | {Pct(wentTwo, ofTwo)} ({wentTwo:N0}) | {everyTwo * 100f:0}% | {setTwo.TwoCircleTime * 100f:0}% |");
            md.AppendLine($"| One-circle | **{one * 100f:0}%** ±{Interval(one, wentOne):0} | {(1f - g.OneCircle) * 100f:0}% | {Pct(setOne.ByTrucks, setOne.Fights)} | {Pct(wentOne, ofOne)} ({wentOne:N0}) | {everyOne * 100f:0}% | {(1f - setOne.TwoCircleTime) * 100f:0}% |");
            md.AppendLine();
            panels.Add(new BalancePicture.Panel("Who wins", $"{setTwo.Fights:N0} fights of each. Restricted: the {Pct(wentTwo + wentOne, ofTwo + ofOne)} that started the way they were set.", new[]
            {
                free != null ? new BalancePicture.Bar("Unrestricted", $"the bots choose, {Pct(free.ByTrucks, free.Fights)} ended by SAMs", all, g.Overall) : new BalancePicture.Bar("All fights", "each kind counts half", all, g.Overall),
                new BalancePicture.Bar(every ? "Restricted to two-circle" : "First turn two-circle", $"{Pct(setTwo.ByTrucks, setTwo.Fights)} ended by SAMs", two, g.TwoCircle),
                new BalancePicture.Bar(every ? "Restricted to one-circle" : "First turn one-circle", $"{Pct(setOne.ByTrucks, setOne.Fights)} ended by SAMs", one, 1f - g.OneCircle),
            }));
        }
        foreach (var r in rows.Where(r => !r.Control && (setTwo == null || setOne == null || r.FirstTurn == null && !r.Free)))
        {
            var s = r.Summary;
            panels.Add(new BalancePicture.Panel(r.Condition, $"{s.Fights:N0} fights, {Pct(s.ByTrucks, s.Fights)} ended by SAMs. The kind goes by the first 6 s after the first pass.", new[]
            {
                new BalancePicture.Bar("All fights", "", s.WinShare, g.Overall),
                new BalancePicture.Bar("Two-circle fights", $"{s.TwoCircleFights:N0} fights", Share(s.TwoCircleWins0, s.TwoCircleFights), g.TwoCircle),
                new BalancePicture.Bar("One-circle fights", $"{s.OneCircleFights:N0} fights", Share(s.OneCircleWins0, s.OneCircleFights), 1f - g.OneCircle),
            }));
        }
        return panels;
    }

    static float Interval(float p, int n) => n == 0 ? 0f : 196f * MathF.Sqrt(p * (1f - p) / n);

    /// <summary>
    /// The game's 1v1 bot match on <paramref name="seed"/>: no people, and each team's plan drawn as
    /// <see cref="OnlineHost.CreateMatch"/> draws it for a team with no people (same stream, same order).
    /// </summary>
    static MatchStart GameStart(int seed)
    {
        var s = new MatchStart { Seed = seed, TeamSize = 1 };
        var pick = new SimRandom(seed ^ 0x5bd1e995);
        for (int t = 0; t < 2; t++) s.Plan[t] = (int)(pick.NextUInt() % (uint)Plans.All.Count);
        return s;
    }

    /// <summary>The first <paramref name="n"/> seeds from <paramref name="first"/> whose 1v1 jet draw is one rate jet against one radius jet.</summary>
    static int[] MatchSeeds(int first, int n)
    {
        var seeds = new List<int>(n);
        for (int seed = first; seeds.Count < n; seed++)
        {
            var jets = MatchSetup.Jets(GameStart(seed));
            if (jets[0] != jets[1]) seeds.Add(seed);
        }
        return seeds.ToArray();
    }

    /// <summary>
    /// A match row: the game builds each fight (<see cref="MatchSetup.Create"/>: AircraftDefs' jets, two missiles each,
    /// rounds, spawn, plans and time limit). Jet index 0 is the rate jet, 1 the radius jet. Only the global rules and,
    /// with ownCircle, each jet's circle pick come from the spec.
    /// </summary>
    static Fight[] FlyMatch(Condition c, string[] names, int[] seeds, float sixHold)
    {
        BotStyle Own(string jet) => c.OwnCircle != null && c.OwnCircle.TryGetValue(jet, out var oc) ? Style(new BotPlan { Circle = oc }, "free", true, jet) : null;
        var own = new[] { Own(names[0]), Own(names[1]) };
        var res = new Fight[seeds.Length];
        Parallel.For(0, seeds.Length, k =>
        {
            var w = MatchSetup.Create(GameStart(seeds[k]), Terrain.Shared);
            var jet = new Aircraft[2];
            foreach (var a in w.Aircraft) jet[a.Type == AircraftType.RateJet ? 0 : 1] = a;
            for (int i = 0; i < 2; i++) if (own[i] != null) ((BotBrain)jet[i].Pilot).Style = own[i];
            string dir = Environment.GetEnvironmentVariable("TRIAL_TRACE");
            var log = dir != null && k < 60 ? new StringBuilder() : null;
            _trace = log;
            res[k] = Watch(w, jet, jet[0].Team == 1, sixHold, FirstTurnSteer.For(c, jet, seeds[k]));
            if (log != null) File.WriteAllText(Path.Combine(dir, $"{(c.Label.Contains("one") ? "one" : c.Label.Contains("two") ? "two" : "free")}-{seeds[k]}.csv"), log.ToString());
        });
        return res;
    }

    static Jets.Variant ToVariant(JetSpec j) => j.Game is AircraftType game ? new Jets.Variant
    {
        Name = j.Name, Buys = "", Pays = "", Missiles = j.Missiles,
        Change = _ => AircraftDefs.Get(game).Frame.Clone(), ChangeFbw = _ => AircraftDefs.Get(game).Fbw.Clone(),
    } : new Jets.Variant
    {
        Name = j.Name, Buys = "", Pays = "", Missiles = j.Missiles,
        Change = f =>
        {
            f.WingArea *= j.Wing; f.InducedDrag *= j.InducedDrag; f.EmptyMass += j.ExtraMass; f.BurnerBoost += j.ExtraBoost;
            f.DryThrust *= j.Thrust; f.BurnerThrust *= j.Thrust;
            return f;
        },
        ChangeFbw = c => { c.MaxG = j.MaxG.Value; return c; },
    };

    static BotStyle Style(BotPlan p, string circleRule, bool missiles, string name)
    {
        string circle = circleRule switch { "two-circle" => "two", "one-circle" => "one", "free" => p.Circle, _ => throw new ArgumentException("circle: free, two-circle or one-circle") };
        return new BotStyle
        {
            Name = name, Missiles = missiles, Guns = true, Defend = true, Burner = true, Tactics = true,
            Pull = p.Pull switch { "limit" => PullRule.Limit, "manage" => PullRule.Manage, "situational" => PullRule.Situational, _ => throw new ArgumentException("pull: limit, manage or situational") },
            Circle = circle switch { "two" => 1, "one" => -1, "none" => 0, _ => throw new ArgumentException("circle: none, two or one") },
            Slash = p.Plan switch { "slash" => true, "auto" => false, _ => throw new ArgumentException("plan: auto or slash") },
            RateFight = p.RateFight, DryRun = p.DryRun, PunishSlow = p.PunishSlow,
        };
    }

    static Fight[] Fly(Spec spec, Condition c, Jets.Variant[] jets, BotPlan plan0, BotPlan plan1)
    {
        var rs = spec.Restrictions;
        bool missiles = c.Weapons switch { "guns" => false, "full" => true, _ => throw new ArgumentException("weapons: guns or full") };
        BotPlan Own(BotPlan p, string jet) => c.OwnCircle != null && c.OwnCircle.TryGetValue(jet, out var oc) ? new BotPlan { Plan = p.Plan, Pull = p.Pull, Circle = oc, RateFight = p.RateFight, DryRun = p.DryRun, PunishSlow = p.PunishSlow } : p;
        var styles = new[] { Style(Own(plan0, jets[0].Name), c.Circle, missiles, jets[0].Name), Style(Own(plan1, jets[1].Name), c.Circle, missiles, jets[1].Name) };
        var res = new Fight[rs.Fights];
        Parallel.For(0, rs.Fights, k =>
        {
            int seed = rs.FirstSeed + k;
            var w = new World(seed * 7919, Terrain.Shared) { TimeLimit = rs.TimeLimitS ?? float.PositiveInfinity };
            var r = new SimRandom(seed * 31 + 7);
            float lateral = r.Range(rs.AbeamM[0], rs.AbeamM[1]), alt = r.Range(rs.AltitudeM[0], rs.AltitudeM[1]);
            bool swap = seed % 2 == 0; // which spawn side jet 0 takes
            for (int team = 0; team < 2; team++)
            {
                float side = team == 0 ? -1f : 1f;
                w.Spawn(AircraftType.Base, team, new Vector3(side * lateral * 0.5f, alt + r.Range(-rs.AltitudeJitterM, rs.AltitudeJitterM), 0f),
                    new Vector3(0f, 0f, -side), r.Range(rs.EntrySpeedMps[0], rs.EntrySpeedMps[1]), new BotBrain(r.NextUInt().GetHashCode()));
            }
            var jet = new Aircraft[2];
            for (int team = 0; team < 2; team++)
            {
                var a = w.Aircraft[team];
                int i = (team == 0) != swap ? 0 : 1;
                jet[i] = a;
                ((BotBrain)a.Pilot).Style = styles[i];
                jets[i].Apply(a);
                if (rs.EntryCornerFactor > 0f) a.Body.Reset(a.Position, a.Forward, rs.EntryCornerFactor * a.Body.BestTurnSpeed);
            }
            Sensors.Update(w);
            res[k] = Watch(w, jet, swap, rs.SixHoldS);
        });
        return res;
    }

    /// <summary>
    /// Measuring only. Every turn after a pass: which kind it was (both the same way round, or opposite), and which jet brought its nose
    /// back on the other first, with the other's nose how far off then. A turn starts when the jets pass inside 1,500 m, noses past each
    /// other, and ends when a nose is back within 15 deg, or after 40 s.
    /// </summary>
    sealed class Turns
    {
        public readonly List<string> Log = new List<string>();
        float _was = -1f, _from = -1f, _same, _opp; bool _away;
        readonly float[] _v = new float[2];
        public void Tick(float t, Aircraft[] jet, Vector3 gap, float closing)
        {
            float a = SimMath.Angle(jet[0].Forward, gap) * SimMath.Rad2Deg, b = SimMath.Angle(jet[1].Forward, -gap) * SimMath.Rad2Deg;
            if (_was < 0f && closing >= 0f && gap.Length() < 1500f && a > 60f && b > 60f) { _from = t; _same = _opp = 0f; _away = true; _v[0] = jet[0].Speed; _v[1] = jet[1].Speed; }
            _was = closing;
            if (!_away) return;
            float s0 = Vector3.Cross(jet[0].Velocity, jet[0].Acceleration).Y, s1 = Vector3.Cross(jet[1].Velocity, jet[1].Acceleration).Y;
            if (Math.Abs(s0) > 200f && Math.Abs(s1) > 200f) { if (Math.Sign(s0) == Math.Sign(s1)) _same += SimConfig.Dt; else _opp += SimConfig.Dt; }
            if (a < 15f || b < 15f) Put(a < 15f && b < 15f ? -1 : a < 15f ? 0 : 1, t - _from, a < 15f ? b : a);
            else if (t - _from > 40f) Put(-1, 40f, 0f);
        }
        public void End() => _away = false; // killed or crashed before a nose came back: no turn to judge
        void Put(int first, float time, float other)
        {
            _away = false;
            Log.Add(FormattableString.Invariant($"{(_same + _opp < 0.5f ? 0 : _same > _opp ? 1 : -1)},{Math.Max(_same, _opp) / Math.Max(_same + _opp, 0.01f):0.00},{first},{time:0.0},{other:0},{_v[0]:0},{_v[1]:0}"));
        }
    }

    /// <summary>Measuring only: time after the pass, each nose's angle off the other jet, range, each jet's turn seen from above (deg/s, + to the right), speeds.</summary>
    static void Pos(StringBuilder o, float t, Aircraft[] jet, Vector3 gap)
    {
        float Yaw(Aircraft j) => Vector3.Cross(j.Velocity, j.Acceleration).Y / Math.Max(j.Velocity.LengthSquared(), 1f) * SimMath.Rad2Deg;
        o.Append(FormattableString.Invariant($"{t:0.00},{SimMath.Angle(jet[0].Forward, gap) * SimMath.Rad2Deg:0},{SimMath.Angle(jet[1].Forward, -gap) * SimMath.Rad2Deg:0},{gap.Length():0},{Yaw(jet[0]):0.0},{Yaw(jet[1]):0.0},{jet[0].Speed:0},{jet[1].Speed:0};"));
    }

    [ThreadStatic] static StringBuilder _trace; // measuring only

    /// <summary>Flies <paramref name="w"/> to its end and reads the fight. <paramref name="swap"/>: jet 0 is on team 1.</summary>
    static Fight Watch(World w, Aircraft[] jet, bool swap, float sixHold, FirstTurnSteer steer = null)
    {
        var f = new Fight { CleanShot = -1, GunHit = -1, FirstSix = -1, Winner = -1, Turned = new float[2], Flown = new float[2] };
        var hold = new float[2];
        var turns = new Turns(); var pos = new StringBuilder(); float nextPos = 0f;
        string probe = null; var probeHits = new int[2]; var trace = _trace; _trace = null; float nextTrace = 0f; var v0 = new float[2];
        float prevClosing = -1f, passAt = -1f, turnSame = 0f, turnOpp = 0f;
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            if (passAt >= 0f && f.GunHit < 0)
                foreach (var e in w.Events)
                    if (e.Type == SimEventType.GunHit) { f.GunHit = e.ActorId == jet[0].Id ? 0 : 1; f.GunHitTime = w.Time - passAt; break; }
            foreach (var e in w.Events) if (e.Type == SimEventType.GunHit) { if (passAt >= 0f && probe == null) probeHits[e.ActorId == jet[0].Id ? 0 : 1]++; trace?.AppendLine(FormattableString.Invariant($"hit,{w.Time:0.00},{(e.ActorId == jet[0].Id ? 0 : 1)}")); }
            w.Events.Clear();
            if (trace != null && w.Time >= nextTrace)
            {
                nextTrace = w.Time + 0.25f;
                trace.AppendLine(FormattableString.Invariant($"at,{w.Time:0.00},{(passAt >= 0f ? 1 : 0)},{string.Join(",", jet.Select(j => FormattableString.Invariant($"{j.Position.X:0},{j.Position.Y:0},{j.Position.Z:0},{j.Speed:0},{j.Health:0},{(j.Alive ? 1 : 0)}")))}"));
            }
            if (!jet[0].Alive || !jet[1].Alive) continue;
            if (passAt >= 0f && w.Time - passAt < 0.05f) { v0[0] = jet[0].Speed; v0[1] = jet[1].Speed; }
            if (probe == null && passAt >= 0f && w.Time - passAt > 5f && Vector3.Distance(jet[0].Position, jet[1].Position) < 610f)
            {
                var ab = jet[1].Position - jet[0].Position;
                probe = FormattableString.Invariant($",{w.Time - passAt:0.0},{SimMath.Angle(jet[0].Forward, ab) * SimMath.Rad2Deg:0},{SimMath.Angle(jet[1].Forward, -ab) * SimMath.Rad2Deg:0},{jet[0].Speed:0},{jet[1].Speed:0},{v0[0]:0},{v0[1]:0},{ab.Y:0}");
            }
            for (int i = 0; i < 2; i++) hold[i] = OnSix(jet[i], jet[1 - i]) ? hold[i] + SimConfig.Dt : 0f;
            if (f.FirstSix < 0) for (int i = 0; i < 2; i++) if (hold[i] >= sixHold && f.FirstSix < 0) { f.FirstSix = i; f.FirstSixTime = w.Time; }
            var gap = jet[1].Position - jet[0].Position;
            float closing = Vector3.Dot(jet[1].Velocity - jet[0].Velocity, gap);
            if (passAt < 0f && prevClosing < 0f && closing >= 0f && gap.Length() < 2000f) passAt = w.Time; // the first pass: closing turns to opening (the start is a pass)
            prevClosing = closing;
            if (passAt >= 0f)
            {
                steer?.Update(w.Time - passAt);
                for (int i = 0; i < 2 && f.CleanShot < 0; i++)
                    if (CleanShot(jet[i], jet[1 - i])) { f.CleanShot = i; f.CleanShotTime = w.Time - passAt; }
                if (w.Time - passAt < TurnRateS)
                {
                    f.TurnTime += SimConfig.Dt;
                    for (int i = 0; i < 2; i++)
                    {
                        var v = jet[i].Velocity;
                        f.Turned[i] += Vector3.Cross(v, jet[i].Acceleration).Length() / Math.Max(v.LengthSquared(), 1f) * SimMath.Rad2Deg * SimConfig.Dt;
                        f.Flown[i] += v.Length() * SimConfig.Dt;
                    }
                }
            }
            turns.Tick(w.Time, jet, gap, closing);
            if (passAt >= 0f && w.Time >= nextPos) { nextPos = w.Time + 0.25f; Pos(pos, w.Time - passAt, jet, gap); }
            if (gap.Length() < 3000f)
            {
                float s0 = Vector3.Cross(jet[0].Velocity, jet[0].Acceleration).Y, s1 = Vector3.Cross(jet[1].Velocity, jet[1].Acceleration).Y;
                if (Math.Abs(s0) > 200f && Math.Abs(s1) > 200f)
                {
                    bool same = Math.Sign(s0) == Math.Sign(s1);
                    if (same) f.SameWay += SimConfig.Dt; else f.OppositeWay += SimConfig.Dt;
                    if (passAt >= 0f && w.Time - passAt < FirstTurnS) { if (same) turnSame += SimConfig.Dt; else turnOpp += SimConfig.Dt; }
                }
            }
        }
        f.Length = w.Time; f.Pass = passAt;
        f.FirstTurn = turnSame + turnOpp < 1f ? 0 : turnSame > turnOpp ? 1 : -1;
        int win = w.Winner;
        f.Winner = win < 0 ? -1 : (win == 0) != swap ? 0 : 1;
        if (f.Winner < 0) f.KillType = jet[0].Alive && jet[1].Alive ? "time" : "collision";
        else
        {
            var loser = jet[1 - f.Winner];
            string cause = loser.DeathCause ?? "";
            f.KillType = cause.EndsWith("(guns)") ? "gun" : cause.EndsWith("(missile)") ? "missile"
                : cause.StartsWith("collided") ? "collision" : cause == World.SamKill ? "arena" : "ground";
            if (f.KillType == "gun") f.HeadOnGunKill = SimMath.Angle(loser.Forward, jet[f.Winner].Position - loser.Position) < 60f * SimMath.Deg2Rad;
        }
        f.WinnerTeam = win;
        f.Probe = probe;
        turns.End();
        f.TurnLog = turns.Log; f.PosLog = pos.ToString();
        if (trace != null) trace.AppendLine(FormattableString.Invariant($"end,{w.Time:0.0},{f.Winner},{f.KillType},{passAt:0.0}"));
        return f;
    }

    /// <summary>
    /// The benchmark's set first turn. From the first pass each jet is turned one way round, level and hard, until its path
    /// has come round <see cref="Turned"/> degrees; after that the bot has it back, told to keep that way round if every turn is set. Seen from above, two-circle is both jets
    /// turning the same way round, each across the other's tail; one-circle is one turning each way, both to the same side
    /// of the pass, nose to nose. Which way round is the seed's, so neither jet nor side gets the better half.
    /// </summary>
    sealed class FirstTurnSteer
    {
        const float Turned = 90f, GiveUpS = 8f;
        readonly Aircraft[] _jet;
        readonly bool _two, _every;
        readonly int _side;
        readonly Vector3[] _was = new Vector3[2];
        readonly float[] _turned = new float[2];
        bool _started;

        FirstTurnSteer(Aircraft[] jet, bool two, int side, bool every) { _jet = jet; _two = two; _side = side; _every = every; }

        public static FirstTurnSteer For(Condition c, Aircraft[] jet, int seed) => c.FirstTurn switch
        {
            null => null,
            "two-circle" => new FirstTurnSteer(jet, true, 0, c.EveryTurn),
            "one-circle" => new FirstTurnSteer(jet, false, new SimRandom(seed ^ 0x3c6ef372).Chance(0.5f) ? 1 : -1, c.EveryTurn),
            _ => throw new ArgumentException("firstTurn: one-circle or two-circle"),
        };

        public void Update(float sincePass)
        {
            for (int i = 0; i < 2; i++)
            {
                if (Environment.GetEnvironmentVariable("TRIAL_STEER") is { } only && only != i.ToString()) continue; // measuring only: hold one of the two
                var brain = (BotBrain)_jet[i].Pilot;
                var way = SimMath.SafeNormalize(SimMath.Flat(_jet[i].Velocity), _jet[i].Forward);
                if (!_started)
                {
                    // Two-circle: toward the side the other jet passed on, across its tail. One-circle: one jet that way, the other away.
                    var to = SimMath.Flat(_jet[1 - i].Position - _jet[i].Position);
                    int toward = Vector3.Dot(Vector3.Cross(Vector3.UnitY, way), to) >= 0f ? 1 : -1;
                    brain.SetTurn = _two ? toward : toward * (i == 0 ? _side : -_side);
                    if (_every) brain.SetWay = brain.SetTurn; // the hard, level turn ends; the way round stays
                    _was[i] = way;
                    continue;
                }
                if (brain.SetTurn == 0) continue;
                float step = MathF.Atan2(Vector3.Dot(Vector3.Cross(_was[i], way), Vector3.UnitY), Vector3.Dot(_was[i], way)) * SimMath.Rad2Deg;
                _turned[i] += step * brain.SetTurn;
                _was[i] = way;
                if (_turned[i] >= Turned || sincePass > GiveUpS) brain.SetTurn = 0;
            }
            _started = true;
        }
    }

    /// <summary>Seconds after the first pass that say which circle it was flown into.</summary>
    const float FirstTurnS = 6f;

    /// <summary>Seconds after the first pass over which each jet's turn rate and circle are read.</summary>
    const float TurnRateS = 60f;

    static bool OnSix(Aircraft me, Aircraft o)
    {
        var d = o.Position - me.Position;
        return d.Length() < 1200f && SimMath.Angle(me.Forward, d) < 20f * SimMath.Deg2Rad && SimMath.Angle(-o.Forward, -d) < 60f * SimMath.Deg2Rad;
    }

    /// <summary>
    /// A gun solution with the other jet's nose well off us. Only counted after the first pass: before it, a lock or a
    /// head-on solution on the way in goes to the faster jet whatever the fight is (three in four of the old "first shots").
    /// </summary>
    static bool CleanShot(Aircraft me, Aircraft o) =>
        Vector3.Distance(me.Position, o.Position) < 1100f && SimMath.Angle(o.Forward, me.Position - o.Position) >= 60f * SimMath.Deg2Rad
        && SimMath.Angle(me.Forward, Gunnery.Aim(me, o, out _)) < 2f * SimMath.Deg2Rad;

    // ---------- Summary ----------

    public sealed class RowOut
    {
        public string Condition, Circle, Weapons, FirstTurn;
        public bool EveryTurn, Free; // Free: a match row with nothing set
        public bool Control;
        public Summary Summary;
    }

    public sealed class Summary
    {
        /// <summary>Draws: only in a run with a time limit, the fights it cut off. ByTrucks: the loser fell to a SAM site.</summary>
        public int Fights, Wins0, Wins1, Draws, ByTrucks;
        public float WinShare, WinInterval;
        public Dictionary<string, int> Kills0 = new Dictionary<string, int>(), Kills1 = new Dictionary<string, int>();
        public int CleanShot0, CleanShot1, CleanShotNone, GunHit0, GunHit1, GunHitNone, FirstSix0, FirstSix1, FirstSixNone;
        /// <summary>From the first pass (the six: from the start of the match).</summary>
        public float CleanShotMedianS, GunHitMedianS, FirstSixMedianS;
        /// <summary>Decided fights in which someone had a clean shot, and those the first to have it won.</summary>
        public int CleanShotDecided, CleanShotWon;
        /// <summary>Mean deg/s each jet turned in the first minute after the pass, and the radius of a circle at that rate and its mean speed.</summary>
        public float TurnRate0, TurnRate1, TurnRadius0, TurnRadius1;
        public int GunKills, HeadOnGunKills;
        public float MeanLength, MedianLength, LongestLength, TwoCircleTime;
        /// <summary>When the kill came in the fights each jet won, match clock, s: a quarter of them by, half by, three quarters by.</summary>
        public float[] KillTime0, KillTime1;
        public float PassMedianS;
        public int TwoCircleFights, TwoCircleWins0, OneCircleFights, OneCircleWins0, NoTurnFights;
        /// <summary>Match rows: decided fights won by team 0, whichever jet it flew (the seat check). Null in pass rows.</summary>
        public int? Team0Wins;
    }

    static Summary Summarise(Fight[] res, string a, string b)
    {
        var s = new Summary { Fights = res.Length };
        s.Wins0 = res.Count(f => f.Winner == 0); s.Wins1 = res.Count(f => f.Winner == 1); s.Draws = res.Count(f => f.Winner < 0);
        int n = s.Wins0 + s.Wins1;
        s.WinShare = n == 0 ? 0.5f : (float)s.Wins0 / n;
        s.WinInterval = n == 0 ? 0f : 1.96f * MathF.Sqrt(s.WinShare * (1f - s.WinShare) / n);
        foreach (var t in new[] { "gun", "missile", "ground", "collision", "arena" })
        {
            s.Kills0[t] = res.Count(f => f.Winner == 0 && f.KillType == t);
            s.Kills1[t] = res.Count(f => f.Winner == 1 && f.KillType == t);
        }
        s.CleanShot0 = res.Count(f => f.CleanShot == 0); s.CleanShot1 = res.Count(f => f.CleanShot == 1); s.CleanShotNone = res.Count(f => f.CleanShot < 0);
        s.CleanShotDecided = res.Count(f => f.CleanShot >= 0 && f.Winner >= 0); s.CleanShotWon = res.Count(f => f.CleanShot >= 0 && f.Winner == f.CleanShot);
        s.GunHit0 = res.Count(f => f.GunHit == 0); s.GunHit1 = res.Count(f => f.GunHit == 1); s.GunHitNone = res.Count(f => f.GunHit < 0);
        s.FirstSix0 = res.Count(f => f.FirstSix == 0); s.FirstSix1 = res.Count(f => f.FirstSix == 1); s.FirstSixNone = res.Count(f => f.FirstSix < 0);
        s.CleanShotMedianS = Median(res.Where(f => f.CleanShot >= 0).Select(f => f.CleanShotTime));
        s.GunHitMedianS = Median(res.Where(f => f.GunHit >= 0).Select(f => f.GunHitTime));
        float turnTime = Math.Max(res.Sum(f => f.TurnTime), 1f), turned0 = res.Sum(f => f.Turned[0]), turned1 = res.Sum(f => f.Turned[1]);
        s.TurnRate0 = turned0 / turnTime; s.TurnRate1 = turned1 / turnTime;
        s.TurnRadius0 = res.Sum(f => f.Flown[0]) / Math.Max(turned0 * SimMath.Deg2Rad, 1f); s.TurnRadius1 = res.Sum(f => f.Flown[1]) / Math.Max(turned1 * SimMath.Deg2Rad, 1f);
        s.FirstSixMedianS = Median(res.Where(f => f.FirstSix >= 0).Select(f => f.FirstSixTime));
        s.GunKills = res.Count(f => f.KillType == "gun"); s.HeadOnGunKills = res.Count(f => f.HeadOnGunKill);
        s.ByTrucks = res.Count(f => f.KillType == "arena"); s.LongestLength = res.Max(f => f.Length);
        s.MeanLength = res.Average(f => f.Length); s.MedianLength = Median(res.Select(f => f.Length));
        s.KillTime0 = Quarters(res.Where(f => f.Winner == 0).Select(f => f.Length)); s.KillTime1 = Quarters(res.Where(f => f.Winner == 1).Select(f => f.Length));
        s.PassMedianS = Median(res.Where(f => f.Pass >= 0f).Select(f => f.Pass));
        float same = res.Sum(f => f.SameWay), opp = res.Sum(f => f.OppositeWay);
        s.TwoCircleTime = same + opp > 0f ? same / (same + opp) : 0f;
        var decided = res.Where(f => f.Winner >= 0).ToArray();
        var two = decided.Where(f => f.FirstTurn > 0).ToArray();
        var one = decided.Where(f => f.FirstTurn < 0).ToArray();
        s.NoTurnFights = decided.Count(f => f.FirstTurn == 0);
        s.TwoCircleFights = two.Length; s.TwoCircleWins0 = two.Count(f => f.Winner == 0);
        s.OneCircleFights = one.Length; s.OneCircleWins0 = one.Count(f => f.Winner == 0);
        return s;
    }

    static float[] Quarters(IEnumerable<float> xs)
    {
        var v = xs.OrderBy(x => x).ToArray();
        return v.Length == 0 ? new float[3] : new[] { v[v.Length / 4], v[v.Length / 2], v[v.Length * 3 / 4] };
    }

    static float Median(IEnumerable<float> xs)
    {
        var v = xs.OrderBy(x => x).ToArray();
        return v.Length == 0 ? 0f : v[v.Length / 2];
    }

    static string Pct(int x, int n) => n == 0 ? "-" : $"{100f * x / n:0}%";

    static string Row(string label, Summary s, string a, string b)
    {
        int shots = s.CleanShot0 + s.CleanShot1, hits = s.GunHit0 + s.GunHit1, sixes = s.FirstSix0 + s.FirstSix1;
        return $"| {label} | **{s.WinShare * 100f:0}%** ±{s.WinInterval * 100f:0} | {Pct(s.ByTrucks, s.Fights)} | {s.Kills0["gun"]} / {s.Kills0["missile"]} / {s.Kills0["ground"]} | {s.Kills1["gun"]} / {s.Kills1["missile"]} / {s.Kills1["ground"]} "
             + $"| {Pct(s.CleanShot0, shots)} / {Pct(s.CleanShot1, shots)} / {s.CleanShotNone} | {Pct(s.GunHit0, hits)} / {Pct(s.GunHit1, hits)} / {s.GunHitNone} | {s.TurnRate0:0.0} / {s.TurnRate1:0.0} on {s.TurnRadius0:0} / {s.TurnRadius1:0} | {Pct(s.FirstSix0, sixes)} / {Pct(s.FirstSix1, sixes)} / {s.FirstSixNone} | {Pct(s.HeadOnGunKills, s.GunKills)} | {s.MedianLength:0} / {s.MeanLength:0} | {Pct(s.TwoCircleFights, s.TwoCircleFights + s.OneCircleFights)} | {s.TwoCircleTime * 100f:0}% |";
    }

    static string Detail(string label, Summary s, string a, string b)
    {
        var d = new StringBuilder();
        d.AppendLine($"**{label}**: {a} {s.Wins0}, {b} {s.Wins1}, ended by the SAMs {s.ByTrucks}{(s.Draws > 0 ? $", cut off undecided {s.Draws}" : "")}. The longest took {s.LongestLength:0} s.");
        d.AppendLine($"- Kills: {a} {string.Join(", ", s.Kills0.Where(kv => kv.Value > 0).Select(kv => $"{kv.Key} {kv.Value}"))}; {b} {string.Join(", ", s.Kills1.Where(kv => kv.Value > 0).Select(kv => $"{kv.Key} {kv.Value}"))}.");
        d.AppendLine($"- First clean shot a median {s.CleanShotMedianS:0} s after the first pass, first gun hit {s.GunHitMedianS:0} s; whoever had the first clean shot won {Pct(s.CleanShotWon, s.CleanShotDecided)} of the {s.CleanShotDecided} decided fights with one. First to the six a median {s.FirstSixMedianS:0} s into the match. Match length median {s.MedianLength:0} s, mean {s.MeanLength:0} s.");
        d.AppendLine($"- The kill comes a median {s.KillTime0[1]:0} s into the match when {a} wins (middle half {s.KillTime0[0]:0} to {s.KillTime0[2]:0}), {s.KillTime1[1]:0} s when {b} wins ({s.KillTime1[0]:0} to {s.KillTime1[2]:0}). The first pass is at a median {s.PassMedianS:0} s.");
        d.AppendLine($"- Wins by the circle the first pass went into: two-circle {s.TwoCircleFights} decided fights, {a} wins {Pct(s.TwoCircleWins0, s.TwoCircleFights)}; one-circle {s.OneCircleFights}, {b} wins {Pct(s.OneCircleFights - s.OneCircleWins0, s.OneCircleFights)}; no clear first turn {s.NoTurnFights}.");
        if (s.Team0Wins.HasValue)
        {
            int n = s.Wins0 + s.Wins1;
            float t0 = n == 0 ? 0.5f : (float)s.Team0Wins.Value / n;
            d.AppendLine($"- Seat check: team 0 wins {t0 * 100f:0}% ±{(n == 0 ? 0f : 1.96f * MathF.Sqrt(t0 * (1f - t0) / n)) * 100f:0} of decided fights, whichever jet it flew.");
            d.AppendLine($"- Kills by the SAM sites: {a} {s.Kills0["arena"]}, {b} {s.Kills1["arena"]}; collisions {s.Kills0["collision"] + s.Kills1["collision"]}.");
        }
        d.AppendLine();
        return d.ToString();
    }

    static void WriteSpec(StringBuilder md, Spec spec)
    {
        var rs = spec.Restrictions;
        md.AppendLine("## Setup");
        md.AppendLine();
        md.AppendLine("### Aircraft");
        md.AppendLine();
        md.AppendLine("| Jet | Wing area | Thrust | Induced drag | Extra mass kg | Extra burner boost | g limit | Missiles |");
        md.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var j in spec.Aircraft.Jets) md.AppendLine(j.Game != null ? $"| {j.Name} | the game's own (sim/flight/JetAero.cs) | | | | | {j.MaxG:0.#} | {j.Missiles} |" : $"| {j.Name} | x{j.Wing:0.##} | x{j.Thrust:0.##} | x{j.InducedDrag:0.##} | {j.ExtraMass:0} | {j.ExtraBoost:0.##} | {j.MaxG:0.#} | {j.Missiles} |");
        var fr = spec.Aircraft.Common;
        md.AppendLine();
        md.AppendLine($"Both jets: departure {(fr.DepartBelowStall > 0f ? $"below {fr.DepartBelowStall:0.##} x the 1 g stall speed, {fr.DepartSeconds:0.#} s" : "off")}; slow-flight alpha cut {(fr.SlowAlphaFromPa > 0f ? $"from {fr.SlowAlphaFromPa:0} Pa to {fr.SlowAlphaShare:0.##} of the limit at {fr.SlowAlphaToPa:0} Pa" : "off")}.");
        md.AppendLine();
        md.AppendLine("### Strategy");
        md.AppendLine();
        md.AppendLine("| Jet | Plan | Pull | Own circle (when free) | Rate fight | Dry run | Punish slow |");
        md.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var j in spec.Aircraft.Jets) { var p = spec.Strategy.Jets[j.Name]; md.AppendLine($"| {j.Name} | {p.Plan} | {p.Pull} | {p.Circle} | {Yn(p.RateFight)} | {Yn(p.DryRun)} | {Yn(p.PunishSlow)} |"); }
        md.AppendLine();
        md.AppendLine($"Both bots: matchup read from {(spec.Strategy.MatchupByRate ? "the best turn rate" : "the corner speed (old reading)")}; a chosen circle is held until the nose is within {spec.Strategy.CircleReleaseDeg:0} deg.");
        md.AppendLine();
        md.AppendLine("### Restrictions");
        md.AppendLine();
        string Own(Condition c) => c.OwnCircle != null ? ", own circle " + string.Join(", ", c.OwnCircle.Select(kv => $"{kv.Key} {kv.Value}")) : "";
        string Rules(Condition c) => (c.DepartBelowStall.HasValue ? $", departure {(c.DepartBelowStall.Value > 0f ? $"below {c.DepartBelowStall.Value:0.##} x stall" : "off")}" : "")
            + (c.DepartSeconds.HasValue ? $", departed {c.DepartSeconds.Value:0.#} s" : "")
            + (c.GunDamage.HasValue ? $", gun damage {c.GunDamage.Value:0.##}" : "")
            + (c.NoHeadOnGunDeg.HasValue ? $", head-on gun shots {(c.NoHeadOnGunDeg.Value > 0f ? $"not taken inside {c.NoHeadOnGunDeg.Value:0} deg" : "allowed")}" : "");
        md.AppendLine($"- Rows: {string.Join("; ", spec.Conditions.Select(c => IsMatch(c) ? $"{c.Label} (match start{(c.FirstTurn != null ? $", {(c.EveryTurn ? "every" : "first")} turn set to {c.FirstTurn}" : "")}{Own(c)}{Rules(c)})" : $"{c.Label} ({c.Circle}{Own(c)}, {(c.Weapons == "guns" ? "guns only" : "guns and missiles")}{Rules(c)})"))}");
        md.AppendLine($"- Gun damage {rs.GunDamage:0.##} a hit ({MathF.Ceiling(100f / rs.GunDamage):0} hits kill); head-on gun shots {(rs.NoHeadOnGunDeg > 0f ? $"not taken while the target's nose is within {rs.NoHeadOnGunDeg:0} deg" : "allowed")}.");
        md.AppendLine($"- Start: opposite headings {rs.AbeamM[0]:0}-{rs.AbeamM[1]:0} m abeam, {rs.AltitudeM[0]:0}-{rs.AltitudeM[1]:0} m up (±{rs.AltitudeJitterM:0} m each), entry {(rs.EntryCornerFactor > 0f ? $"{rs.EntryCornerFactor:0.##} x each jet's own corner speed" : $"{rs.EntrySpeedMps[0]:0}-{rs.EntrySpeedMps[1]:0} m/s")}.");
        md.AppendLine($"- {rs.Fights:N0} fights a row, seeds from {rs.FirstSeed}; {(rs.TimeLimitS is float limit ? $"cut off undecided at {limit:0} s" : "no time limit: the SAM sites end what the jets don't")}.");
        if (spec.Conditions.Any(IsMatch))
            md.AppendLine($"- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as {spec.Aircraft.Jets[0].Name}) against its radius jet (as {spec.Aircraft.Jets[1].Name}), the game's bot defaults (`BotStyle.Full`), two missiles each and rounds, its spawn {2f * SimConfig.SpawnDepth / 1000f:0} km apart, no time limit, the SAM sites, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.");
        md.AppendLine();
        md.AppendLine("<details><summary>Spec file (resolved)</summary>");
        md.AppendLine();
        md.AppendLine("```json");
        md.AppendLine(JsonSerializer.Serialize(spec, Json));
        md.AppendLine("```");
        md.AppendLine();
        md.AppendLine("</details>");
        md.AppendLine();
    }

    static string Yn(bool x) => x ? "yes" : "no";
}
