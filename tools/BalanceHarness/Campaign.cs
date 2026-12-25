using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;

/// <summary>
/// The jet campaign's trial runner (harness only, never in the game). A trials file lists trials; each changes the two
/// jets' airframe or flight computer numbers and any SimConfig value by name, flies the benchmark's rows (first turn set
/// to two-circle, to one-circle, nothing set) on the game's own 1v1 bot match, and writes one line per fight with
/// everything a measure could be built from, so measures are compared afterwards on the same fights.
///
/// Trials file: { "fights": 400, "firstSeed": 10001, "rows": ["two","one","free"], "level": 1, "pinRoles": true,
///   "trials": [ { "id": "t1", "rate": { "WingArea*": 0.9, "MaxG+": 1 }, "radius": { "MaxAlpha=": 0.5 }, "cfg": { "BotTightArrive": 1.6 } } ] }
/// A jet key is a field of Airframe or FlyByWire with an operator: * multiplies, + adds, = sets. Changes apply on top of
/// the game's own jets. Each trial may override fights, firstSeed, rows, level.
/// </summary>
static class Campaign
{
    sealed class Tweak { public FieldInfo Field; public char Op; public float Value; }

    static List<Tweak> Parse(JsonElement jet)
    {
        var list = new List<Tweak>();
        if (jet.ValueKind != JsonValueKind.Object) return list;
        foreach (var p in jet.EnumerateObject())
        {
            char op = p.Name[^1];
            if (op != '*' && op != '+' && op != '=') throw new ArgumentException($"{p.Name}: end the key with *, + or =");
            string name = p.Name[..^1];
            if (name == "LiftFlat") { list.Add(new Tweak { Op = op, Value = p.Value.GetSingle() }); continue; }
            var f = typeof(Airframe).GetField(name) ?? typeof(FlyByWire).GetField(name) ?? throw new ArgumentException($"{name}: no such Airframe or FlyByWire field");
            if (f.FieldType != typeof(float)) throw new ArgumentException($"{name}: not a number");
            list.Add(new Tweak { Field = f, Op = op, Value = p.Value.GetSingle() });
        }
        return list;
    }

    static void Apply(object o, List<Tweak> tweaks)
    {
        foreach (var t in tweaks)
        {
            if (t.Field == null) { if (o is Airframe af) { var pts = af.Lift.Points; for (int i = 6; i < pts.Length; i++) pts[i] = pts[5] * t.Value; af.Lift.Points = pts; } continue; }
            if (t.Field.DeclaringType != o.GetType()) continue;
            float v = (float)t.Field.GetValue(o);
            t.Field.SetValue(o, t.Op == '*' ? v * t.Value : t.Op == '+' ? v + t.Value : t.Value);
        }
    }

    static void SetJet(AircraftDef def, List<Tweak> tweaks)
    {
        bool rate = def.Type == AircraftType.RateJet;
        def.Frame = rate ? JetAero.RateJet() : JetAero.RadiusJet(); def.Fbw = rate ? JetAero.RateJetComputer() : JetAero.RadiusJetComputer();
        Apply(def.Frame, tweaks); Apply(def.Fbw, tweaks);
    }

    /// <summary>Sets SimConfig (or "Gun.x", "Threat.x", "Missile.x") values by name; returns what they were, to put back.</summary>
    static Dictionary<string, object> SetCfg(JsonElement cfg)
    {
        var was = new Dictionary<string, object>();
        if (cfg.ValueKind != JsonValueKind.Object) return was;
        foreach (var p in cfg.EnumerateObject())
        {
            var (f, target) = CfgField(p.Name);
            was[p.Name] = f.GetValue(target);
            if (f.FieldType == typeof(bool)) f.SetValue(target, p.Value.GetBoolean());
            else if (f.FieldType == typeof(int)) f.SetValue(target, p.Value.GetInt32());
            else f.SetValue(target, p.Value.GetSingle());
        }
        return was;
    }

    static (FieldInfo, object) CfgField(string name)
    {
        object target = null; Type type = typeof(SimConfig);
        if (name.Contains('.'))
        {
            string[] parts = name.Split('.');
            target = parts[0] switch { "Gun" => WeaponDefs.Gun, "Lock" => WeaponDefs.Lock, "Hard" => BotLevels.Hard, "Missile" => WeaponDefs.Missile, "Flare" => WeaponDefs.Flare, _ => throw new ArgumentException($"{name}: Gun, Threat, Missile or Flare") };
            type = target.GetType(); name = parts[1];
        }
        var f = type.GetField(name) ?? throw new ArgumentException($"{name}: no such value");
        if (f.IsLiteral) throw new ArgumentException($"{name}: a constant");
        return (f, target);
    }

    static void RestoreCfg(Dictionary<string, object> was)
    {
        foreach (var kv in was) { var (f, target) = CfgField(kv.Key); f.SetValue(target, kv.Value); }
    }

    /// <summary>CAMP_TWEAK=file.json: one trial object applied for the whole process, so every other mode (simrun and its picture) flies the changed jets.</summary>
    public static void ApplyEnv()
    {
        string path = Environment.GetEnvironmentVariable("CAMP_TWEAK");
        if (string.IsNullOrEmpty(path)) return;
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var t = doc.RootElement;
        SetJet(AircraftDefs.RateJet, Parse(Get(t, "rate")));
        SetJet(AircraftDefs.RadiusJet, Parse(Get(t, "radius")));
        SetCfg(Get(t, "cfg"));
        if (t.TryGetProperty("pinRoles", out var pin)) SimConfig.BotPinRoles = pin.GetBoolean();
        Console.Error.WriteLine($"CAMP_TWEAK applied: {path}");
    }

    static JsonElement Get(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? v : default;
    static int Int(JsonElement t, JsonElement root, string name, int dflt) => t.TryGetProperty(name, out var v) ? v.GetInt32() : root.TryGetProperty(name, out var r) ? r.GetInt32() : dflt;

    public const string Header = "trial,row,seed,winner,kill,len,passT,sep,agl,v0p,v1p,hp0p,hp1p,ft6,"
        + "s0,o0,s1,o1,s2,o2,s3,o3,s4,o4,tOpp,tSame,v0a,v1a,v0b,v1b,v0c,v1c,ata0a,ata1a,ata0b,ata1b,ata0c,ata1c,"
        + "shot,shotT,six,sixT,headOn,hp0,hp1,m0,m1,eh0b,eh1b";

    public static int Run(string trialsPath, string outDir)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(trialsPath), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = doc.RootElement;
        Directory.CreateDirectory(outDir);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool rootPin = !root.TryGetProperty("pinRoles", out var rp) || rp.GetBoolean();
        foreach (var t in root.GetProperty("trials").EnumerateArray())
        {
            string id = t.GetProperty("id").GetString();
            string file = Path.Combine(outDir, id + ".csv");
            if (File.Exists(file)) { Console.WriteLine($"{id}: already flown"); continue; }
            int fights = Int(t, root, "fights", 400), firstSeed = Int(t, root, "firstSeed", 10001), level = Int(t, root, "level", BotLevels.Default);
            var rowsEl = t.TryGetProperty("rows", out var tr) ? tr : Get(root, "rows");
            string[] rows = rowsEl.ValueKind == JsonValueKind.Array ? rowsEl.EnumerateArray().Select(x => x.GetString()).ToArray() : new[] { "two", "one" };
            SetJet(AircraftDefs.RateJet, Parse(Get(t, "rate")));
            SetJet(AircraftDefs.RadiusJet, Parse(Get(t, "radius")));
            var was = SetCfg(Get(t, "cfg"));
            SimConfig.BotPinRoles = t.TryGetProperty("pinRoles", out var tp) ? tp.GetBoolean() : rootPin;
            var sb = new StringBuilder();
            sb.AppendLine(Header);
            var note = new StringBuilder();
            try
            {
                int[] seeds = SimRun.MatchSeeds(firstSeed, fights);
                foreach (string row in rows)
                {
                    string first = row switch { "two" => "two-circle", "one" => "one-circle", "free" => null, _ => throw new ArgumentException("rows: two, one or free") };
                    var lines = new string[seeds.Length];
                    Parallel.For(0, seeds.Length, k =>
                    {
                        var start = SimRun.GameStart(seeds[k]);
                        start.Level = level;
                        var w = MatchSetup.Create(start, Terrain.Shared);
                        var jet = new Aircraft[2];
                        foreach (var a in w.Aircraft) jet[a.Type == AircraftType.RateJet ? 0 : 1] = a;
                        lines[k] = $"{id},{row},{seeds[k]}," + Watch(w, jet, SimRun.FirstTurnSteer.For(first, jet, seeds[k]));
                    });
                    foreach (var l in lines) sb.AppendLine(l);
                    int w0 = lines.Count(l => l.Split(',')[3] == "0"), w1 = lines.Count(l => l.Split(',')[3] == "1");
                    note.Append($" [radius past 27 deg {HighTicks / 60.0 / lines.Length:0.0} s a fight, its gun kills within 2.5 s of it {HighKills}]"); HighTicks = HighKills = 0;
                    note.Append($" {row} {w0}/{w1}/{lines.Length - w0 - w1}");
                }
            }
            finally
            {
                RestoreCfg(was);
                SetJet(AircraftDefs.RateJet, new List<Tweak>()); SetJet(AircraftDefs.RadiusJet, new List<Tweak>());
            }
            if (Why != null) { int tot = Why.Values.Sum() / 2; Console.WriteLine(string.Join(", ", Why.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {100.0 * x.Value / tot:0.0}%"))); Why.Clear(); }
            File.WriteAllText(file + ".tmp", sb.ToString());
            File.Move(file + ".tmp", file);
            Console.WriteLine($"{id}:{note}  (rate/radius/draw)  {clock.Elapsed.TotalSeconds:0}s");
        }
        return 0;
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> Why = Environment.GetEnvironmentVariable("WHY") != null ? new() : null;
    static long HighTicks, HighKills;
    static string F(float x) => float.IsNaN(x) ? "" : x.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Flies the match and writes the fight's line (after trial,row,seed). Jet 0 is the rate jet, 1 the radius jet. Times after the pass are from the first pass.</summary>
    static string Watch(World w, Aircraft[] jet, SimRun.FirstTurnSteer steer)
    {
        float nan = float.NaN;
        float prevClosing = -1f, passAt = -1f, sep = nan, agl = nan, v0p = nan, v1p = nan, hp0p = nan, hp1p = nan;
        var same = new float[5]; var opp = new float[5]; // 0-6, 6-15, 15-30, 30-60, 60+ s after the pass
        float accSame = 0f, accOpp = 0f, tSame = nan, tOpp = nan;
        float[] marks = { 10f, 20f, 30f };
        var v0 = new[] { nan, nan, nan }; var v1 = new[] { nan, nan, nan }; var a0 = new[] { nan, nan, nan }; var a1 = new[] { nan, nan, nan };
        float eh0 = nan, eh1 = nan;
        int shot = -1, six = -1; float shotT = nan, sixT = nan; var hold = new float[2];
        int m0 = jet[0].Missiles, m1 = jet[1].Missiles;
        float turnSame = 0f, turnOpp = 0f, lastHigh = -99f; int highA = 0;
        while (w.State == MatchState.Running)
        {
            w.Tick(SimConfig.Dt);
            w.Events.Clear();
            if (jet[1].Body.Alpha > 0.47f) { lastHigh = w.Time; highA++; }
            if (!jet[0].Alive || !jet[1].Alive) continue;
            var gap = jet[1].Position - jet[0].Position;
            float d = gap.Length();
            float closing = Vector3.Dot(jet[1].Velocity - jet[0].Velocity, gap);
            if (passAt < 0f && prevClosing < 0f && closing >= 0f && d < 2000f)
            {
                passAt = w.Time; sep = d; agl = Math.Min(Autopilot.Room(w, jet[0]), Autopilot.Room(w, jet[1]));
                v0p = jet[0].Speed / jet[0].BestTurnSpeed; v1p = jet[1].Speed / jet[1].BestTurnSpeed; hp0p = jet[0].Health; hp1p = jet[1].Health;
            }
            prevClosing = closing;
            if (passAt < 0f) continue;
            float since = w.Time - passAt;
            steer?.Update(since);
            for (int i = 0; i < 2; i++)
            {
                var me = jet[i]; var o = jet[1 - i];
                var to = o.Position - me.Position;
                bool onSix = to.Length() < 1200f && SimMath.Angle(me.Forward, to) < 20f * SimMath.Deg2Rad && SimMath.Angle(-o.Forward, -to) < 60f * SimMath.Deg2Rad;
                hold[i] = onSix ? hold[i] + SimConfig.Dt : 0f;
                if (six < 0 && hold[i] >= 2f) { six = i; sixT = since; }
                if (shot < 0 && to.Length() < 1100f && SimMath.Angle(me.Forward, Gunnery.Aim(me, o, out _)) < 2f * SimMath.Deg2Rad) { shot = i; shotT = since; }
            }
            for (int k = 0; k < 3; k++)
                if (float.IsNaN(v0[k]) && since >= marks[k])
                {
                    v0[k] = jet[0].Speed / jet[0].BestTurnSpeed; v1[k] = jet[1].Speed / jet[1].BestTurnSpeed;
                    a0[k] = SimMath.Angle(jet[0].Forward, gap) * SimMath.Rad2Deg; a1[k] = SimMath.Angle(jet[1].Forward, -gap) * SimMath.Rad2Deg;
                    if (k == 1) { eh0 = jet[0].EnergyHeight; eh1 = jet[1].EnergyHeight; }
                }
            if (d < 3000f)
            {
                float s0 = Vector3.Cross(jet[0].Velocity, jet[0].Acceleration).Y, s1 = Vector3.Cross(jet[1].Velocity, jet[1].Acceleration).Y;
                if (Math.Abs(s0) > 200f && Math.Abs(s1) > 200f)
                {
                    bool sm = Math.Sign(s0) == Math.Sign(s1);
                    if (Why != null) for (int i = 0; i < 2; i++)
                    {
                        var br = (BotBrain)jet[i].Pilot; if (br.SetWay == 0) continue;
                        bool good = Math.Sign(i == 0 ? s0 : s1) == br.SetWay;
                        float off = SimMath.Angle(jet[i].Forward, (i == 0 ? gap : -gap)) * SimMath.Rad2Deg;
                        string why = good ? "good" : jet[i].Incoming != null ? "missile" : br.Extending ? "extend" : br.Jinking ? "jink" : off < 10 ? "nose<10" : off < 25 ? "nose<25" : off < 45 ? "nose<45" : Autopilot.Room(w, jet[i]) < 500f ? "low" : "other";
                        Why.AddOrUpdate((i == 0 ? "rate " : "radius ") + why, 1, (_, v) => v + 1);
                    }
                    int bin = since < 6f ? 0 : since < 15f ? 1 : since < 30f ? 2 : since < 60f ? 3 : 4;
                    if (sm) { same[bin] += SimConfig.Dt; accSame += SimConfig.Dt; if (float.IsNaN(tSame) && accSame >= 2f) tSame = since; }
                    else { opp[bin] += SimConfig.Dt; accOpp += SimConfig.Dt; if (float.IsNaN(tOpp) && accOpp >= 2f) tOpp = since; }
                    if (since < 6f) { if (sm) turnSame += SimConfig.Dt; else turnOpp += SimConfig.Dt; }
                }
            }
        }
        System.Threading.Interlocked.Add(ref HighTicks, highA);
        int ft = turnSame + turnOpp < 1f ? 0 : turnSame > turnOpp ? 1 : -1;
        int win = w.Winner;
        int winner = win < 0 ? -1 : jet[0].Team == win ? 0 : 1;
        string kill;
        bool headOn = false;
        if (winner < 0) kill = jet[0].Alive && jet[1].Alive ? "time" : "collision";
        else
        {
            var loser = jet[1 - winner];
            string cause = loser.DeathCause ?? "";
            kill = cause.EndsWith("(guns)") ? "gun" : cause.EndsWith("(missile)") ? "missile" : cause.StartsWith("collided") ? "collision" : cause == World.SamKill ? "arena" : "ground";
            if (winner == 1 && kill == "gun" && w.Time - lastHigh < 2.5f) System.Threading.Interlocked.Increment(ref HighKills);
            if (kill == "gun") headOn = SimMath.Angle(loser.Forward, jet[winner].Position - loser.Position) < 60f * SimMath.Deg2Rad;
        }
        var c = new List<string>
        {
            winner.ToString(), kill, F(w.Time), F(passAt), F(sep), F(agl), F(v0p), F(v1p), F(hp0p), F(hp1p), ft.ToString(),
        };
        for (int b = 0; b < 5; b++) { c.Add(F(same[b])); c.Add(F(opp[b])); }
        c.Add(F(tOpp)); c.Add(F(tSame));
        for (int k = 0; k < 3; k++) { c.Add(F(v0[k])); c.Add(F(v1[k])); }
        for (int k = 0; k < 3; k++) { c.Add(F(a0[k])); c.Add(F(a1[k])); }
        c.Add(shot.ToString()); c.Add(F(shotT)); c.Add(six.ToString()); c.Add(F(sixT)); c.Add(headOn ? "1" : "0");
        c.Add(F(Math.Max(jet[0].Health, 0f))); c.Add(F(Math.Max(jet[1].Health, 0f)));
        c.Add((m0 - jet[0].Missiles).ToString()); c.Add((m1 - jet[1].Missiles).ToString());
        c.Add(F(eh0)); c.Add(F(eh1));
        return string.Join(",", c);
    }
}
