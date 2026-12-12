using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// Rate against radius (thread probe): bot fights from a neutral pass where the first turn is forced, two-circle (both
/// turn toward the other) or one-circle (one turns away), for <see cref="Forced"/> seconds; then the bots fight it out.
/// </summary>
static class Circles
{
    static readonly float Forced = float.TryParse(Environment.GetEnvironmentVariable("CIRCLEFORCE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : 6f;

    /// <summary>On the other jet's six: it is within 20 deg of our nose inside 1,200 m, and we are within 60 deg of its tail.</summary>
    static bool OnSix(Aircraft me, Aircraft o)
    {
        var d = o.Position - me.Position;
        return d.Length() < 1200f && SimMath.Angle(me.Forward, d) < 20f * SimMath.Deg2Rad && SimMath.Angle(-o.Forward, -d) < 60f * SimMath.Deg2Rad;
    }

    /// <summary>Flies a full-stick level turn one way for the first seconds, then hands the stick to the bot.</summary>
    sealed class ForcedStart : IPilot
    {
        public BotBrain Bot; public int Dir; public float HoldSpeed;
        float _pull = 1f;
        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            if (world.Time >= Forced) { Bot.Think(world, self, dt, ref input); return; }
            var b = self.Body;
            float stick = 1f;
            if (HoldSpeed > 0f)
            {
                float err = self.Speed - HoldSpeed;
                _pull = SimMath.Clamp01(_pull + 0.04f * err * dt);
                stick = SimMath.Clamp01(_pull + 0.06f * err);
            }
            float bank = MathF.Atan2(-b.Right.Y, b.Up.Y), g = Math.Max(b.G, 1.01f);
            float want = Dir * (MathF.Acos(1f / g) + SimMath.Clamp(0.004f * b.Velocity.Y, -0.3f, 0.3f));
            input = new ControlInput { Throttle = 1f, Pitch = stick, Roll = SimMath.Clamp(3f * (want - bank), -1f, 1f) };
        }
    }

    static float[] EnvPair(string n, float lo, float hi) { var v = Environment.GetEnvironmentVariable(n); if (v == null) return new[] { lo, hi }; var x = v.Split(','); return new[] { float.Parse(x[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture) }; }
    static readonly float PassLo = EnvPair("CIRCLEPASS", 300f, 900f)[0], PassHi = EnvPair("CIRCLEPASS", 300f, 900f)[1];
    static readonly float AltLo = EnvPair("CIRCLEALT", 3000f, 6000f)[0], AltHi = EnvPair("CIRCLEALT", 3000f, 6000f)[1];
    static readonly float Jitter = Environment.GetEnvironmentVariable("CIRCLEPASS") != null ? 30f : 300f;
    static readonly float Entry = float.TryParse(Environment.GetEnvironmentVariable("CIRCLEENTRY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var en) ? en : 0f;
    static readonly int SeedOffset = int.TryParse(Environment.GetEnvironmentVariable("CIRCLESEED"), out var so) ? so : 0;
    static readonly float SixHold = float.TryParse(Environment.GetEnvironmentVariable("CIRCLESIXHOLD"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sh) ? sh : 0f;
    static readonly int Trace = int.TryParse(Environment.GetEnvironmentVariable("CIRCLETRACE"), out var tr) ? tr : -1;
    static readonly string TraceGeo = Environment.GetEnvironmentVariable("CIRCLETRACEGEO") ?? "two-circle";
    static readonly Dictionary<string, float> _sus = new Dictionary<string, float>();
    static float Sustained(Jets.Variant v)
    {
        lock (_sus) { if (!_sus.TryGetValue(v.Name, out var s)) { Jets.BestSustained(v, out _, out s); _sus[v.Name] = s; } return s; }
    }

    public static void Run(int matches, Terrain terrain, IReadOnlyList<Jets.Variant> jets)
    {
        // CFG_<SimConfig field>=value: try a bot or sim number without a rebuild.
        foreach (System.Collections.DictionaryEntry kv in Environment.GetEnvironmentVariables())
        {
            string k = (string)kv.Key;
            if (k.StartsWith("GUN_"))
            {
                var gf = typeof(GunDef).GetField(k.Substring(4));
                gf.SetValue(WeaponDefs.Gun, Convert.ChangeType(kv.Value, gf.FieldType, System.Globalization.CultureInfo.InvariantCulture));
                Console.WriteLine($"Gun.{gf.Name} = {gf.GetValue(WeaponDefs.Gun)}");
                continue;
            }
            if (!k.StartsWith("CFG_")) continue;
            var fi = typeof(SimConfig).GetField(k.Substring(4));
            if (fi == null || fi.IsLiteral) { Console.WriteLine($"no settable SimConfig.{k.Substring(4)}"); continue; }
            fi.SetValue(null, Convert.ChangeType(kv.Value, fi.FieldType, System.Globalization.CultureInfo.InvariantCulture));
            Console.WriteLine($"SimConfig.{fi.Name} = {fi.GetValue(null)}");
        }
        bool guns = Environment.GetEnvironmentVariable("CIRCLEGUNS") != null;
        bool hold = Environment.GetEnvironmentVariable("CIRCLEHOLD") != null;
        if (hold) foreach (var v in jets) Console.WriteLine($"{v.Name}: forced turn holds {Sustained(v):0} m/s");
        Console.WriteLine($"FORCED FIRST TURN from a neutral pass ({matches} matches a cell, bots {(guns ? "guns only" : "full weapons")}): row's win % of decided (w/l/d, mean secs)");
        var style = guns ? BotStyle.GunsOnly : BotStyle.Full;
        for (int i = 0; i < jets.Count; i++)
            for (int j = i + 1; j < jets.Count; j++)
            {
                var (p, q) = (jets[i], jets[j]);
                Console.WriteLine($"\n  {p.Name} (row) v {q.Name}");
                foreach (var (geo, pd, qd) in Environment.GetEnvironmentVariable("CIRCLEFREEONLY") != null ? new[] { ("free (no forced turn)", 0, 0) } : new[] { ("free (no forced turn)", 0, 0), ("two-circle", 1, 1), ($"one-circle, {q.Name} turns away", 1, -1), ($"one-circle, {p.Name} turns away", -1, 1) })
                {
                    var res = new (int w, int l, int d, float t, int six)[matches];
                    var deaths = new Dictionary<string, int>();
                    float sumSame = 0f, sumOpp = 0f;
                    Parallel.For(0, matches, k =>
                    {
                        int seed = k + 1 + SeedOffset;
                        var w = new World(seed * 7919, terrain);
                        var r = new SimRandom(seed * 31 + 7);
                        float lateral = r.Range(PassLo, PassHi), alt = r.Range(AltLo, AltHi);
                        bool swap = seed % 2 == 0; // which spawn side the row jet takes
                        for (int team = 0; team < 2; team++)
                        {
                            float side = team == 0 ? -1f : 1f;
                            var a = w.Spawn(AircraftType.Fighter, team, new Vector3(side * lateral * 0.5f, alt + r.Range(-Jitter, Jitter), 0f),
                                new Vector3(0f, 0f, -side), r.Range(170f, 240f), new BotBrain(r.NextUInt().GetHashCode()));
                            ((BotBrain)a.Pilot).Style = style;
                        }
                        foreach (var a0 in w.Aircraft)
                        {
                            bool row0 = (a0.Team == 0) != swap;
                            string nm = (row0 ? p : q).Name.ToUpperInvariant();
                            string rule = Environment.GetEnvironmentVariable("CIRCLEPULL_" + nm), tac = Environment.GetEnvironmentVariable("CIRCLETACTIC_" + nm), rate = Environment.GetEnvironmentVariable("CIRCLERATE_" + nm), sl = Environment.GetEnvironmentVariable("CIRCLESLASH_" + nm), dry = Environment.GetEnvironmentVariable("CIRCLEDRY_" + nm), rel = Environment.GetEnvironmentVariable("CIRCLERELEASE_" + nm), pun = Environment.GetEnvironmentVariable("CIRCLEPUNISH_" + nm);
                            if (rule != null || tac != null || rate != null || sl != null || dry != null || pun != null || rel != null) ((BotBrain)a0.Pilot).Style = new BotStyle { Name = nm, Missiles = style.Missiles, Guns = true, Defend = true, Burner = true, Tactics = true,
                                Pull = rule != null ? Enum.Parse<PullRule>(rule) : PullRule.Limit, Circle = tac == "two" || tac == "two-once" ? 1 : tac == "one" || tac == "one-once" ? -1 : 0, CircleOnce = tac != null && tac.EndsWith("-once"), CircleRelease = rel != null ? float.Parse(rel, System.Globalization.CultureInfo.InvariantCulture) : 0f, RateFight = rate != null, Slash = sl != null, DryRun = dry != null, PunishSlow = pun != null };
                        }
                        // Each spawn's right-hand side holds the other jet, so +1 turns toward it.
                        for (int team = 0; team < 2; team++)
                        {
                            var a = w.Aircraft[team];
                            bool row = (team == 0) != swap;
                            (row ? p : q).Apply(a);
                            if (Entry > 0f) { a.Body.Reset(a.Position, a.Forward, Entry * a.Body.BestTurnSpeed); a.Body.Fuel = a.StartFuel; }
                            int dir = row ? pd : qd;
                            if (dir != 0) a.Pilot = new ForcedStart { Bot = (BotBrain)a.Pilot, Dir = dir, HoldSpeed = hold || Environment.GetEnvironmentVariable("CIRCLEHOLD_" + (row ? p : q).Name.ToUpperInvariant()) != null ? Sustained(row ? p : q) : 0f };
                        }
                        Sensors.Update(w);
                        int six = 0; // +1 row first to hold the six, -1 column first
                        float rowHold = 0f, colHold = 0f;
                        var (rowJet, colJet) = swap ? (w.Aircraft[1], w.Aircraft[0]) : (w.Aircraft[0], w.Aircraft[1]);
                        bool rowExt = false, colExt = false;
                        float sameT = 0f, oppT = 0f;
                        string firstShot = null;
                        string Opp(Aircraft me, Aircraft o)
                        {
                            if (Vector3.Distance(me.Position, o.Position) < 1100f && SimMath.Angle(me.Forward, Gunnery.Aim(me, o, out _)) < 2f * SimMath.Deg2Rad) return "gun";
                            if (style.Missiles && me.Missiles > 0 && me.LockTargetId == o.Id && me.LockProgress >= 1f && me.LockInRange) return "missile";
                            return null;
                        }
                        while (w.State == MatchState.Running)
                        {
                            if (rowJet.Alive) rowExt = rowJet.Pilot is BotBrain rb ? rb.Extending : rowJet.Pilot is ForcedStart rf && rf.Bot.Extending;
                            if (colJet.Alive) colExt = colJet.Pilot is BotBrain cb ? cb.Extending : colJet.Pilot is ForcedStart cf && cf.Bot.Extending;
                            w.Tick(SimConfig.Dt);
                            if (firstShot == null && rowJet.Alive && colJet.Alive)
                            {
                                string a1 = Opp(rowJet, colJet), a2 = Opp(colJet, rowJet);
                                if (a1 != null) firstShot = $"first shot {p.Name} {a1}"; else if (a2 != null) firstShot = $"first shot {q.Name} {a2}";
                            }
                            if (rowJet.Alive && colJet.Alive && Vector3.Distance(rowJet.Position, colJet.Position) < 3000f)
                            {
                                float sr = Vector3.Cross(rowJet.Velocity, rowJet.Acceleration).Y, sc = Vector3.Cross(colJet.Velocity, colJet.Acceleration).Y;
                                if (Math.Abs(sr) > 200f && Math.Abs(sc) > 200f) { if (Math.Sign(sr) == Math.Sign(sc)) sameT += SimConfig.Dt; else oppT += SimConfig.Dt; }
                            }
                            foreach (var e in w.Events)
                                if (e.Type == SimEventType.MissileLaunched || e.Type == SimEventType.MissileHit || e.Type == SimEventType.MissileDefeated)
                                {
                                    var shooter = e.Type == SimEventType.MissileLaunched ? w.Get(e.ActorId) : null;
                                    string who = e.Type == SimEventType.MissileLaunched ? (shooter == rowJet ? p.Name : q.Name) + " launch"
                                        : (w.Get(e.TargetId) == rowJet ? p.Name : q.Name) + (e.Type == SimEventType.MissileHit ? " hit by missile" : " defeated missile");
                                    if (e.Type == SimEventType.MissileLaunched) { var tg = colJet == shooter ? rowJet : colJet; float dd = Vector3.Distance(shooter.Position, tg.Position); who += dd < 1500 ? " <1.5km" : dd < 3000 ? " 1.5-3km" : " >3km"; who += SimMath.Angle(tg.Forward, shooter.Position - tg.Position) > 120f * SimMath.Deg2Rad ? " tail" : " not-tail"; }
                                    lock (deaths) deaths[who] = deaths.TryGetValue(who, out var c1) ? c1 + 1 : 1;
                                }
                            w.Events.Clear();
                            if (rowJet.Alive && colJet.Alive)
                            {
                                rowHold = OnSix(rowJet, colJet) ? rowHold + SimConfig.Dt : 0f;
                                colHold = OnSix(colJet, rowJet) ? colHold + SimConfig.Dt : 0f;
                                if (six == 0) six = rowHold >= SixHold ? 1 : colHold >= SixHold ? -1 : 0;
                            }
                            if (seed == Trace && geo == TraceGeo && rowJet.Alive && colJet.Alive && Math.Abs(w.Time % 2f) < SimConfig.Dt * 0.99f && w.Time < 60f)
                            {
                                string S(Aircraft a, Aircraft o) { var dd = o.Position - a.Position; return $"v {a.Speed,3:0} g {a.LoadFactor,4:0.0} nose-off {SimMath.Angle(a.Forward, dd) * SimMath.Rad2Deg,3:0} tail-off {SimMath.Angle(-o.Forward, -dd) * SimMath.Rad2Deg,3:0} h {a.Altitude,5:0}"; }
                                lock (_sus) Console.WriteLine($"      t {w.Time,4:0} d {Vector3.Distance(rowJet.Position, colJet.Position),5:0} | {p.Name}: {S(rowJet, colJet)} | {q.Name}: {S(colJet, rowJet)}{(six != 0 ? " six " + (six > 0 ? p.Name : q.Name) : "")}");
                            }
                        }
                        foreach (var (jet, ext, nm2) in new[] { (rowJet, rowExt, p.Name), (colJet, colExt, q.Name) })
                            if (!jet.Alive)
                            {
                                string cause = jet.DeathCause ?? "?";
                                int i0 = cause.IndexOf('('); if (i0 >= 0) cause = cause.Substring(i0);
                                var other = jet == rowJet ? colJet : rowJet;
                                float offA = SimMath.Angle(jet.Forward, other.Position - jet.Position) * SimMath.Rad2Deg;
                                string key = $"{nm2} died {cause}{(ext ? ", extending" : "")} {(offA < 60 ? "front" : offA < 120 ? "beam" : "tail")}";
                                lock (deaths) deaths[key] = deaths.TryGetValue(key, out var c0) ? c0 + 1 : 1;
                            }
                        int win = w.Winner;
                        if (swap && win >= 0) win = 1 - win;
                        res[k] = (win == 0 ? 1 : 0, win == 1 ? 1 : 0, win < 0 ? 1 : 0, w.Time, six);
                        lock (deaths) { sumSame += sameT; sumOpp += oppT; string fk = firstShot ?? "first shot none"; deaths[fk] = deaths.TryGetValue(fk, out var c2) ? c2 + 1 : 1; }
                    });
                    int ww = res.Sum(x => x.w), ll = res.Sum(x => x.l), dd = res.Sum(x => x.d);
                    float pct = ww + ll == 0 ? 50f : 100f * ww / (ww + ll);
                    int s1 = res.Count(x => x.six > 0), s2 = res.Count(x => x.six < 0);
                    float sixPct = s1 + s2 == 0 ? 50f : 100f * s1 / (s1 + s2);
                    if (Environment.GetEnvironmentVariable("CIRCLEDEATHS") != null) Console.WriteLine("        " + string.Join("; ", deaths.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} x{kv.Value}")));
                    int K(string who, string weapon) => deaths.Where(kv => kv.Key.StartsWith(who + " died (" + weapon)).Sum(kv => kv.Value);
                    int front = deaths.Where(kv => kv.Key.Contains(" died (guns)") && kv.Key.EndsWith("front")).Sum(kv => kv.Value);
                    int gunKills = K(p.Name, "guns") + K(q.Name, "guns");
                    Console.WriteLine($"    STD {geo,-30} | {p.Name} wins {pct,3:0}% | draws {100f * dd / matches,3:0}% | {p.Name} kills gun/msl {K(q.Name, "guns")}/{K(q.Name, "missile")} | {q.Name} kills gun/msl {K(p.Name, "guns")}/{K(p.Name, "missile")} | first to hold six {SixHold:0.#} s: {p.Name} {sixPct:0}% (none {res.Count(x => x.six == 0)}) | head-on gun kills {(gunKills > 0 ? 100f * front / gunKills : 0):0}%");
                    Console.WriteLine($"    {geo,-34} win {pct,4:0}%  six first {sixPct,4:0}%  two-circle time {100f * sumSame / Math.Max(sumSame + sumOpp, 1f),3:0}%  ({ww}/{ll}/{dd}, {res.Average(x => x.t):0} s)");
                }
            }
    }
}
