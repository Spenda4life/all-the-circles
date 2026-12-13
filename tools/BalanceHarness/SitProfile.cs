using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Harness;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

/// <summary>
/// The speed-band profile of Pull v Manage (#188, child of #125), on with SITPROFILE=1: where, in multiples of each jet's
/// own 1 g stall speed at its height, the always-pull jet wins the tail. It changes nothing in the game. Off, the situations
/// run is untouched; on, it flies only Pull v Manage on the four starts and prints three tables per start (the speed bins,
/// tail-first, the deciding shot), the same summed over the three manage starts, then the reading rule fixed in #188.
/// </summary>
static partial class Situations
{
    static readonly bool ProfileOn = Environment.GetEnvironmentVariable("SITPROFILE") != null;

    // Speed bins: under 1.0, 1.0 to 4.0 in 0.25 steps, 4.0 and over.
    const int Bins = 14;
    const float BandHeight = 250f, TailRange = 1200f, TailHold = 2f, EarlyTail = 10f, MinEvents = 30f;
    static readonly float[] TailCones = { 60f, 45f };

    static int BinOf(float mult) => mult < 1f ? 0 : mult >= 4f ? Bins - 1 : Math.Min(Bins - 2, 1 + (int)((mult - 1f) / 0.25f));
    static float BinLow(int b) => b == 0 ? 0f : 1f + (b - 1) * 0.25f;
    static float BinHigh(int b) => b == Bins - 1 ? float.PositiveInfinity : 1f + b * 0.25f;
    static float BinCentre(int b) => b == 0 ? 0.875f : b == Bins - 1 ? 4.125f : 1f + (b - 0.5f) * 0.25f;
    static string BinName(int b) => b == 0 ? "under 1.00" : b == Bins - 1 ? "4.00 and over" : $"{BinLow(b):0.00}-{BinHigh(b):0.00}";

    /// <summary>Time-weighted sums for one side in one bin: seconds, flown turn rate (deg/s), energy-height rate (m/s), share of the lift-limit rate.</summary>
    sealed class Acc
    {
        public double Time, Rate, Eh, Env, EnvTime;
        public void Add(Acc o) { Time += o.Time; Rate += o.Rate; Eh += o.Eh; Env += o.Env; EnvTime += o.EnvTime; }
    }

    // Joint sums over the row's (Pull's) ticks in its bin: what the column (Manage) was doing at the same moments.
    const int JRowRate = 0, JRowH = 1, JRowFuel = 2, JRowStM = 3, JRowStD = 4, JColRate = 5, JColV = 6, JColH = 7, JColFuel = 8, JColStM = 9, JColStD = 10, JN = 11;

    struct TailEvent { public int Who, WhoBin, OtherBin; public float SincePass; }
    struct ShotEvent { public int Shooter, ShooterBin, TargetBin; public float Range, SincePass; public bool Missile; }

    /// <summary>One fight's profile, row (side 0) and column (side 1).</summary>
    sealed class Prof
    {
        public int Winner = -1; // row's view: 0 row won, 1 column won
        public readonly Acc[,] Bin = new Acc[2, Bins];
        public readonly double[,] Joint = new double[Bins, JN];
        public readonly TailEvent?[] Tail = new TailEvent?[TailCones.Length];
        public ShotEvent? Kill;

        readonly Aircraft[] _jets;
        readonly float[] _cl = new float[2], _prevEh = { float.NaN, float.NaN };
        readonly float[,] _hold = new float[TailCones.Length, 2];
        readonly ShotEvent?[] _launch = new ShotEvent?[2];
        readonly Dictionary<(int, int, int), EmDiagram>[] _em = { new Dictionary<(int, int, int), EmDiagram>(), new Dictionary<(int, int, int), EmDiagram>() };

        public Prof(Aircraft row, Aircraft col)
        {
            _jets = new[] { row, col };
            for (int s = 0; s < 2; s++)
            {
                _cl[s] = _jets[s].Body.LiftCoefficient(_jets[s].Body.Fbw.MaxAlpha);
                for (int b = 0; b < Bins; b++) Bin[s, b] = new Acc();
            }
        }

        float Stall(int s) => StallSpeed(_jets[s].Body, _jets[s].Altitude, _cl[s]);
        int BinNow(int s) => BinOf(_jets[s].Speed / Stall(s));

        /// <summary>The lift-limit rate (rad/s) at the jet's speed, from a diagram per 250 m band, missile count and tenth of fuel.</summary>
        float Envelope(int s)
        {
            var a = _jets[s];
            var key = ((int)MathF.Floor(a.Altitude / BandHeight), a.Missiles, (int)(10f * a.Fuel / Math.Max(a.Body.Frame.MaxFuel, 1f)));
            if (!_em[s].TryGetValue(key, out var d))
                _em[s][key] = d = EmDiagram.For(a.Body.Frame, a.Body.Fbw, (key.Item1 + 0.5f) * BandHeight, a.Fuel, a.Body.StoresMass, a.Body.StoresDrag);
            return EnvelopeAt(d, a.Speed);
        }

        public void Sample(float dt, float time, float passAt)
        {
            var bins = new int[2];
            for (int s = 0; s < 2; s++)
            {
                var a = _jets[s];
                int b = bins[s] = BinNow(s);
                float eh = EnergyHeight(a);
                var acc = Bin[s, b];
                acc.Time += dt;
                acc.Rate += a.TurnRate * SimMath.Rad2Deg * dt;
                if (!float.IsNaN(_prevEh[s])) acc.Eh += eh - _prevEh[s]; // (dEh/dt) * dt
                _prevEh[s] = eh;
                float env = Envelope(s);
                if (!float.IsNaN(env) && env > 1e-4f) { acc.Env += a.TurnRate / env * dt; acc.EnvTime += dt; }
            }
            var (p, q) = (_jets[0], _jets[1]);
            var j = bins[0];
            Joint[j, JRowRate] += p.TurnRate * SimMath.Rad2Deg * dt;
            Joint[j, JRowH] += p.Altitude * dt; Joint[j, JRowFuel] += p.Fuel * dt;
            Joint[j, JRowStM] += p.Body.StoresMass * dt; Joint[j, JRowStD] += p.Body.StoresDrag * dt;
            Joint[j, JColRate] += q.TurnRate * SimMath.Rad2Deg * dt; Joint[j, JColV] += q.Speed * dt;
            Joint[j, JColH] += q.Altitude * dt; Joint[j, JColFuel] += q.Fuel * dt;
            Joint[j, JColStM] += q.Body.StoresMass * dt; Joint[j, JColStD] += q.Body.StoresDrag * dt;

            // Tail-first: one jet inside the cone off the other's tail and inside 1,200 m, held 2 s. Recorded when the hold completes.
            float d = Vector3.Distance(p.Position, q.Position);
            for (int c = 0; c < TailCones.Length; c++)
            {
                for (int s = 0; s < 2; s++)
                {
                    var me = _jets[s]; var them = _jets[1 - s];
                    bool inCone = d < TailRange && SimMath.Angle(-them.Forward, me.Position - them.Position) < TailCones[c] * SimMath.Deg2Rad;
                    _hold[c, s] = inCone ? _hold[c, s] + dt : 0f;
                }
                if (Tail[c] != null) continue;
                for (int s = 0; s < 2; s++)
                    if (_hold[c, s] >= TailHold - 1e-4f)
                    {
                        Tail[c] = new TailEvent { Who = s, WhoBin = bins[s], OtherBin = bins[1 - s], SincePass = passAt >= 0f ? time - passAt : 0f };
                        break;
                    }
            }
        }

        ShotEvent Snapshot(int shooter, float time, float passAt, bool missile) => new ShotEvent
        {
            Shooter = shooter, ShooterBin = BinNow(shooter), TargetBin = BinNow(1 - shooter), Missile = missile,
            Range = Vector3.Distance(_jets[0].Position, _jets[1].Position), SincePass = passAt >= 0f ? time - passAt : 0f,
        };

        /// <summary>The deciding shot: a gun kill at the kill, a missile kill at the killer's last launch.</summary>
        public void Event(SimEvent e, float time, float passAt)
        {
            int side = e.ActorId == _jets[0].Id ? 0 : e.ActorId == _jets[1].Id ? 1 : -1;
            if (side < 0) return;
            if (e.Type == SimEventType.MissileLaunched) _launch[side] = Snapshot(side, time, passAt, true);
            if (e.Type == SimEventType.Kill && Kill == null)
            {
                bool missile = e.Text != null && e.Text.EndsWith("with missile");
                Kill = missile && _launch[side] != null ? _launch[side] : Snapshot(side, time, passAt, missile);
            }
        }
    }

    static float StallSpeed(FlightBody b, float height, float cl) =>
        MathF.Sqrt(2f * b.Mass * SimMath.G / (Atmosphere.Density(height) * b.Frame.WingArea * Math.Max(cl, 0.01f)));

    static float EnvelopeAt(EmDiagram d, float v)
    {
        int i = Math.Clamp((int)MathF.Round(v / EmDiagram.DefaultStep) - 1, 0, d.Points.Count - 1);
        return d.Points[i].Envelope;
    }

    static float SustainedAt(EmDiagram d, float v)
    {
        int i = Math.Clamp((int)MathF.Round(v / EmDiagram.DefaultStep) - 1, 0, d.Points.Count - 1);
        return d.Points[i].Sustained;
    }

    /// <summary>One start's decided fights, summed. Side 0 is Pull (the row), side 1 Manage; outcome 0 won, 1 lost.</summary>
    sealed class Totals
    {
        public int Fights, Decided, RowWins;
        public readonly Acc[,,] Bin = new Acc[2, 2, Bins];
        public readonly double[,] Joint = new double[Bins, JN];
        public readonly List<TailEvent>[] Tail = { new List<TailEvent>(), new List<TailEvent>() };
        public int[] NoTail = new int[TailCones.Length];
        public readonly List<ShotEvent> Shots = new List<ShotEvent>();

        public Totals()
        {
            for (int s = 0; s < 2; s++) for (int o = 0; o < 2; o++) for (int b = 0; b < Bins; b++) Bin[s, o, b] = new Acc();
        }

        public void Add(Prof f)
        {
            Fights++;
            if (f.Winner < 0) return;
            Decided++;
            if (f.Winner == 0) RowWins++;
            for (int s = 0; s < 2; s++) for (int b = 0; b < Bins; b++) Bin[s, s == f.Winner ? 0 : 1, b].Add(f.Bin[s, b]);
            for (int b = 0; b < Bins; b++) for (int k = 0; k < JN; k++) Joint[b, k] += f.Joint[b, k];
            for (int c = 0; c < TailCones.Length; c++) if (f.Tail[c] is TailEvent t) Tail[c].Add(t); else NoTail[c]++;
            if (f.Kill is ShotEvent k2) Shots.Add(k2);
        }

        public void Add(Totals o)
        {
            Fights += o.Fights; Decided += o.Decided; RowWins += o.RowWins;
            for (int s = 0; s < 2; s++) for (int x = 0; x < 2; x++) for (int b = 0; b < Bins; b++) Bin[s, x, b].Add(o.Bin[s, x, b]);
            for (int b = 0; b < Bins; b++) for (int k = 0; k < JN; k++) Joint[b, k] += o.Joint[b, k];
            for (int c = 0; c < TailCones.Length; c++) { Tail[c].AddRange(o.Tail[c]); NoTail[c] += o.NoTail[c]; }
            Shots.AddRange(o.Shots);
        }

        public double SideTime(int s, int b) => Bin[s, 0, b].Time + Bin[s, 1, b].Time;
    }

    /// <summary>SITPROFILE=1: Pull v Manage on the four starts, profiled; then the #188 reading rule over the three manage starts.</summary>
    static void ProfileRun(int matches, Terrain terrain, Report report)
    {
        Console.WriteLine($"SITUATIONS PROFILE (#188), Pull v Manage, {matches} fights a start: speed as a multiple of each jet's own 1 g stall speed at its height\n");
        // The reference jet for the bins' m/s and Pa: a Base jet as it spawns (full fuel, full loadout).
        var refBody = All[0].Create(1, terrain).Aircraft[0].Body;
        float cl = refBody.LiftCoefficient(refBody.Fbw.MaxAlpha);
        var refEm = EmDiagram.For(refBody.Frame, refBody.Fbw, 1000f, refBody.Fuel, refBody.StoresMass, refBody.StoresDrag);
        float corner = refEm.CornerSpeed / refEm.StallSpeed;
        float wingLoad = refBody.Mass * SimMath.G / (refBody.Frame.WingArea * cl); // q at 1.0 x the stall speed, any height
        float Vs(float h) => StallSpeed(refBody, h, cl);
        string Ref(int b) => $"{BinCentre(b) * Vs(1000f),5:0} {BinCentre(b) * Vs(5000f),5:0} {BinCentre(b) * BinCentre(b) * wingLoad,6:0}{(BinLow(b) <= corner && corner < BinHigh(b) ? " *" : "  ")}";
        Console.WriteLine($"Reference jet as it spawns ({refBody.Mass:0} kg): 1 g stall speed {Vs(1000f):0} m/s at 1 km, {Vs(5000f):0} m/s at 5 km, {wingLoad:0} Pa; corner at {corner:0.00} x the stall speed (* marks its bin).");
        Console.WriteLine("Each bin's m/s at 1 km and 5 km and its dynamic pressure are at the bin's centre (0.875 and 4.125 for the open ends).\n");

        var manage = new Totals();
        foreach (var s in All)
        {
            var t = Play(matches, s, Pull, Manage, terrain, profile: true);
            var tot = new Totals();
            foreach (var f in t.Profiles) tot.Add(f);
            PrintStart(s.Name, tot, Ref, report);
            if (s.Should == "manage") manage.Add(tot);
        }
        PrintStart("Three manage starts", manage, Ref, report);
        Rule(manage, refBody, cl, corner, wingLoad, report);
    }

    static void PrintStart(string name, Totals t, Func<int, string> refCols, Report report)
    {
        Console.WriteLine($"== {name}: {t.Decided} of {t.Fights} fights decided, Pull won {t.RowWins} ({(t.Decided > 0 ? 100.0 * t.RowWins / t.Decided : 0):0}%)");
        string[] side = { "Pull", "Manage" }, outc = { "won", "lost" };
        // 1. Speed bins.
        Console.WriteLine("Speed bins: per side and outcome, share of that side's time / mean flown turn rate deg/s / mean energy-height rate m/s / flown rate as % of the lift-limit rate");
        Console.Write($"{"x stall",-14} {"@1km",5} {"@5km",5} {"q Pa",6}  ");
        for (int s = 0; s < 2; s++) for (int o = 0; o < 2; o++) Console.Write($"  {side[s] + " " + outc[o],-24}");
        Console.WriteLine();
        var totals = new double[2, 2];
        for (int s = 0; s < 2; s++) for (int o = 0; o < 2; o++) for (int b = 0; b < Bins; b++) totals[s, o] += t.Bin[s, o, b].Time;
        for (int b = 0; b < Bins; b++)
        {
            Console.Write($"{BinName(b),-14} {refCols(b)}");
            var m = new Dictionary<string, double>();
            for (int s = 0; s < 2; s++)
                for (int o = 0; o < 2; o++)
                {
                    var a = t.Bin[s, o, b];
                    double share = totals[s, o] > 0 ? 100.0 * a.Time / totals[s, o] : 0, rate = a.Time > 0 ? a.Rate / a.Time : 0,
                        eh = a.Time > 0 ? a.Eh / a.Time : 0, env = a.EnvTime > 0 ? 100.0 * a.Env / a.EnvTime : 0;
                    Console.Write($"  {$"{share,4:0.0}% {rate,4:0.0} {eh,6:0.0} {env,4:0}%",-24}");
                    string k = side[s].ToLowerInvariant() + (o == 0 ? "Won" : "Lost");
                    m[k + "TimePct"] = share; m[k + "Rate"] = rate; m[k + "EhRate"] = eh; m[k + "EnvPct"] = env;
                }
            Console.WriteLine();
            for (int c = 0; c < TailCones.Length; c++)
                for (int s = 0; s < 2; s++) m[$"tail{TailCones[c]:0}{side[s]}"] = t.Tail[c].Count(e => e.Who == s && e.WhoBin == b);
            for (int s = 0; s < 2; s++)
            {
                m[$"kills{side[s]}ShooterBin"] = t.Shots.Count(e => e.Shooter == s && e.ShooterBin == b);
                m[$"kills{side[s]}TargetBin"] = t.Shots.Count(e => e.Shooter == s && e.TargetBin == b);
            }
            report.Add("situations-profile", $"{name}: bin {BinName(b)}", "1-" + t.Fights, m);
        }

        // 2. Tail-first.
        Console.WriteLine($"\nTail-first: the first jet inside {TailCones[0]:0}° (and {TailCones[1]:0}°) of the other's tail within {TailRange:0} m for {TailHold:0} s, by the jet's own bin then; per 100 s of its time in that bin; other: the victim's bin");
        Console.WriteLine($"{"x stall",-14} {"Pull s",7} {"Pull 60",7} {"/100 s",6} {"other",5}  {"Mng s",7} {"Mng 60",7} {"/100 s",6} {"other",5}  {"Pull 45",7} {"Mng 45",7}");
        for (int b = 0; b < Bins; b++)
        {
            Console.Write($"{BinName(b),-14}");
            for (int s = 0; s < 2; s++)
            {
                double secs = t.SideTime(s, b);
                int n = t.Tail[0].Count(e => e.Who == s && e.WhoBin == b), other = t.Tail[0].Count(e => e.Who == 1 - s && e.OtherBin == b);
                Console.Write($" {secs,7:0} {n,7} {(secs > 0 ? 100.0 * n / secs : 0),6:0.00} {other,5} ");
            }
            Console.WriteLine($" {t.Tail[1].Count(e => e.Who == 0 && e.WhoBin == b),7} {t.Tail[1].Count(e => e.Who == 1 && e.WhoBin == b),7}");
        }
        var sum = new Dictionary<string, double> { ["fights"] = t.Fights, ["decided"] = t.Decided, ["pullWins"] = t.RowWins };
        for (int c = 0; c < TailCones.Length; c++)
        {
            var ev = t.Tail[c];
            Console.Write($"{TailCones[c]:0}°: none {t.NoTail[c]}");
            for (int s = 0; s < 2; s++)
            {
                var mine = ev.Where(e => e.Who == s).ToList();
                double mean = mine.Count > 0 ? mine.Average(e => e.SincePass) : 0, early = mine.Count > 0 ? 100.0 * mine.Count(e => e.SincePass < EarlyTail) / mine.Count : 0;
                Console.Write($"; {side[s]} {mine.Count}, {mean:0.0} s after the first pass on average, {early:0}% before pass + {EarlyTail:0} s");
                sum[$"tail{TailCones[c]:0}{side[s]}"] = mine.Count; sum[$"tail{TailCones[c]:0}{side[s]}SincePass"] = mean; sum[$"tail{TailCones[c]:0}{side[s]}EarlyPct"] = early;
            }
            sum[$"tail{TailCones[c]:0}None"] = t.NoTail[c];
            Console.WriteLine();
        }

        // 3. The deciding shot.
        Console.WriteLine("\nThe deciding shot (a gun kill at the kill, a missile kill at the killer's last launch): kills by the shooter's bin and by the target's bin");
        Console.WriteLine($"{"x stall",-14} {"Pull shooter",12} {"Mng target",10}  {"Mng shooter",11} {"Pull target",11}");
        for (int b = 0; b < Bins; b++)
            Console.WriteLine($"{BinName(b),-14} {t.Shots.Count(e => e.Shooter == 0 && e.ShooterBin == b),12} {t.Shots.Count(e => e.Shooter == 0 && e.TargetBin == b),10}  {t.Shots.Count(e => e.Shooter == 1 && e.ShooterBin == b),11} {t.Shots.Count(e => e.Shooter == 1 && e.TargetBin == b),11}");
        for (int s = 0; s < 2; s++)
        {
            var mine = t.Shots.Where(e => e.Shooter == s).ToList();
            double range = mine.Count > 0 ? mine.Average(e => e.Range) : 0, since = mine.Count > 0 ? mine.Average(e => e.SincePass) : 0;
            Console.WriteLine($"{side[s]} kills {mine.Count} ({mine.Count(e => e.Missile)} missile, {mine.Count(e => !e.Missile)} gun): mean range {range:0} m, {since:0.0} s after the first pass");
            sum[$"kills{side[s]}"] = mine.Count; sum[$"kills{side[s]}Missile"] = mine.Count(e => e.Missile);
            sum[$"kills{side[s]}Range"] = range; sum[$"kills{side[s]}SincePass"] = since;
        }
        Console.WriteLine();
        report.Add("situations-profile", $"{name}: summary", "1-" + t.Fights, sum);
    }

    /// <summary>The reading rule of #188, fixed before the run: 60° tail-first, summed over the three manage starts.</summary>
    static void Rule(Totals t, FlightBody refBody, float cl, float corner, float wingLoad, Report report)
    {
        Console.WriteLine($"== The reading rule (#188), 60° tail-first over the three manage starts ({t.Decided} decided of {t.Fights} fights)");
        var m = new Dictionary<string, double> { ["fights"] = t.Fights, ["decided"] = t.Decided, ["corner"] = corner };
        var pullTails = t.Tail[0].Where(e => e.Who == 0).ToList();
        double early = pullTails.Count > 0 ? 100.0 * pullTails.Count(e => e.SincePass < EarlyTail) / pullTails.Count : 0;
        m["pullTails"] = pullTails.Count; m["earlyPct"] = early;
        string earlyLine = $"Early tail: {early:0}% of Pull's {pullTails.Count} tail-firsts came before first pass + {EarlyTail:0} s{(early > 50 ? ": over half, so the target is about the first turn" : "")}.";

        int best = -1; double bestRate = -1;
        for (int b = 0; b < Bins; b++)
        {
            int n = pullTails.Count(e => e.WhoBin == b);
            double secs = t.SideTime(0, b);
            if (n < MinEvents || secs <= 0) continue;
            double per = 100.0 * n / secs;
            if (per > bestRate) { bestRate = per; best = b; }
        }
        if (best < 0)
        {
            Console.WriteLine($"No deciding bin: no Pull bin has {MinEvents:0} tail-first events. {earlyLine}\n");
            m["decidingBin"] = -1;
            report.Add("situations-profile", "reading rule", "1-" + t.Fights / 3, m);
            return;
        }
        double tb = t.SideTime(0, best);
        double J(int k) => t.Joint[best, k] / tb;
        double pullRate = J(JRowRate), mngRate = J(JColRate), gap = pullRate - mngRate;
        int events = pullTails.Count(e => e.WhoBin == best);
        float c = BinCentre(best);
        var pullBody = new FlightBody { Frame = refBody.Frame, Fbw = refBody.Fbw, Fuel = (float)J(JRowFuel), StoresMass = (float)J(JRowStM), StoresDrag = (float)J(JRowStD) };
        float vsPull = StallSpeed(pullBody, (float)J(JRowH), cl);
        float vs1 = StallSpeed(refBody, 1000f, cl), vs5 = StallSpeed(refBody, 5000f, cl);
        Console.WriteLine($"Deciding bin: {BinName(best)} x the stall speed ({c * vs1:0} m/s at 1 km, {c * vs5:0} m/s at 5 km, {c * c * wingLoad:0} Pa at its centre): "
            + $"{events} tail-firsts by Pull in {tb:0} s of Pull's time there, {bestRate:0.00} per 100 s.");
        Console.WriteLine($"Gap: over those {tb:0} s Pull flew {pullRate:0.0} deg/s and Manage {mngRate:0.0} deg/s: {gap:0.0} deg/s.");
        m["decidingBin"] = best; m["decidingLow"] = BinLow(best); m["events"] = events; m["pullSecs"] = tb; m["per100s"] = bestRate;
        m["pullRate"] = pullRate; m["manageRate"] = mngRate; m["gap"] = gap; m["q"] = c * c * wingLoad;
        string branch;
        if (BinHigh(best) > corner || gap < 2.0)
        {
            branch = "energy";
            Console.WriteLine($"Where: {(BinHigh(best) > corner ? $"the bin is at or above the corner ({corner:0.00})" : "the gap is under 2 deg/s")}, so the tail is not won by slow-end turn rate; the lever is on the energy side (thrust or drag).");
        }
        else
        {
            var mngEm = EmDiagram.For(refBody.Frame, refBody.Fbw, (float)J(JColH), (float)J(JColFuel), (float)J(JColStM), (float)J(JColStD));
            float sus = SustainedAt(mngEm, (float)J(JColV)) * SimMath.Rad2Deg;
            m["manageSpeed"] = J(JColV); m["manageHeight"] = J(JColH); m["manageSustained"] = float.IsNaN(sus) ? -1 : sus;
            Console.WriteLine($"Manage there: {J(JColV):0} m/s at {J(JColH):0} m, sustained rate {(float.IsNaN(sus) ? "none (cannot hold level)" : $"{sus:0.0} deg/s")}, flown {mngRate:0.0} deg/s.");
            if (!float.IsNaN(sus) && mngRate < 0.8 * sus)
            {
                branch = "bot";
                Console.WriteLine($"Airframe or bot: Manage flies {100 * mngRate / sus:0}% of its sustained rate, under 80%: Manage is not flying its airframe; the next step is a bot proposal, not physics.");
            }
            else
            {
                branch = "target";
                var pullEm = EmDiagram.For(refBody.Frame, refBody.Fbw, (float)J(JRowH), pullBody.Fuel, pullBody.StoresMass, pullBody.StoresDrag);
                float env = EnvelopeAt(pullEm, c * vsPull) * SimMath.Rad2Deg;
                double target = env - mngRate;
                m["pullEnvelope"] = env; m["target"] = target;
                Console.WriteLine($"Target: Pull's lift-limit rate at {c:0.000} x its stall speed ({c * vsPull:0} m/s at its mean {J(JRowH):0} m) is {env:0.0} deg/s; "
                    + $"less Manage's {mngRate:0.0}: {target:0.0} deg/s at {c * c * wingLoad:0} Pa. The lever is a slow-q alpha cut or a departure line there.");
            }
        }
        m["branch"] = branch == "energy" ? 1 : branch == "bot" ? 2 : 3;
        Console.WriteLine(earlyLine + "\n");
        report.Add("situations-profile", "reading rule", "1-" + t.Fights / 3, m);
    }
}
