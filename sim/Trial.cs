using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Branch balance-lab only, not for main: the game's numbers changed for one run, from the environment.
    ///   TRIAL="rate.BurnerThrust*0.95,radius.MaxG=7,Lock.Cone=25,Gun.Damage*1.2,SimConfig.VisualRange=3000,rate.Cma*1.1,radius.Lift*1.05"
    ///   TRIAL=@file       the same from a file, one a line, # for a remark
    ///   TRIAL_BOTS=G17    other numbers for the Hard bot: a name in tools/BalanceHarness/bots, or a file as in tools/Arena/tuned
    /// </summary>
    static class Trial
    {
        public static string Bots => Environment.GetEnvironmentVariable("TRIAL_BOTS");

        public static string HardText()
        {
            if (string.IsNullOrEmpty(Bots)) return HardNumbers.Text;
            foreach (var p in new[] { Bots, Path.Combine(Environment.GetEnvironmentVariable("TRIAL_DIR") ?? "tools/BalanceHarness/bots", Bots + ".txt") })
                if (File.Exists(p))
                {
                    string own = string.Join("\n", Array.FindAll(File.ReadAllLines(p), l => l.Contains('=') && !l.StartsWith('#')));
                    // The numbers port.py adds when a generation's own file has none.
                    foreach (var l in HardNumbers.Text.Split('\n'))
                        if ((l.StartsWith("BotField") || l.StartsWith("ManRange=") || l.StartsWith("PlanRange=")) && !("\n" + own).Contains("\n" + l.Split('=')[0] + "=")) own += "\n" + l;
                    return own;
                }
            throw new ArgumentException($"no bot numbers {Bots}");
        }

        public static void Common()
        {
            var (r, x) = (AircraftDefs.RateJet, AircraftDefs.RadiusJet);
            var frame = r.Frame.Clone(); var fbw = r.Fbw.Clone();
            Halfway(frame, x.Frame); Halfway(fbw, x.Fbw);
            r.Frame = frame; r.Fbw = fbw; x.Frame = frame.Clone(); x.Fbw = fbw.Clone();
        }

        private static void Halfway(object a, object b)
        {
            const float D = SimMath.Deg2Rad;
            static float Mid(float p, float q) => p == q ? p : p * q > 0f ? MathF.Sign(p) * MathF.Sqrt(p * q) : (p + q) / 2f;
            foreach (var f in a.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                f.SetValue(a, (f.GetValue(a), f.GetValue(b)) switch
                {
                    (float p, float q) => Mid(p, q),
                    (Flight.Derivative p, Flight.Derivative q) => new Flight.Derivative(Mid(p.At(0f), q.At(0f)), Mid(p.At(20f * D), q.At(20f * D)), Mid(p.At(40f * D), q.At(40f * D)), Mid(p.At(60f * D), q.At(60f * D))),
                    (Flight.LiftCurve p, Flight.LiftCurve q) => new Flight.LiftCurve { Slope = Mid(p.Slope, q.Slope), SeparatedLift = Mid(p.SeparatedLift, q.SeparatedLift), Points = Array.ConvertAll(Index(p.Points.Length), i => Mid(p.Points[i], q.Points[i])) },
                    var (p, _) => p,
                });
        }
        private static int[] Index(int n) { var i = new int[n]; for (int k = 0; k < n; k++) i[k] = k; return i; }

        [ModuleInitializer]
        internal static void Apply()
        {
            string all = Environment.GetEnvironmentVariable("TRIAL") ?? "";
            if (all.StartsWith('@')) all = string.Join(",", Array.FindAll(File.ReadAllLines(all[1..]), l => l.Trim().Length > 0 && !l.StartsWith('#')));
            foreach (var raw in all.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                string p = raw.Trim();
                // Both seats in one airframe, or the two swapped: what is left of the rate jet's share is its pilot's.
                if (p is "both=rate" or "both=radius" or "swap")
                {
                    var (r, x) = (AircraftDefs.RateJet, AircraftDefs.RadiusJet);
                    if (p == "both=rate") { x.Frame = r.Frame.Clone(); x.Fbw = r.Fbw.Clone(); }
                    else if (p == "both=radius") { r.Frame = x.Frame.Clone(); r.Fbw = x.Fbw.Clone(); }
                    else { (r.Frame, x.Frame) = (x.Frame, r.Frame); (r.Fbw, x.Fbw) = (x.Fbw, r.Fbw); }
                    continue;
                }
                // One shared jet in both seats, halfway between the two in every number (the two pilots still fly their own way). What follows on the line pulls them apart.
                if (p == "common") { Common(); continue; }
                int op = p.IndexOfAny(new[] { '*', '=' }), dot = p.IndexOf('.');
                float v = float.Parse(p[(op + 1)..], CultureInfo.InvariantCulture);
                string at = p[..dot], name = p[(dot + 1)..op];
                object[] on = at switch
                {
                    "rate" => new object[] { AircraftDefs.RateJet.Frame, AircraftDefs.RateJet.Fbw, AircraftDefs.RateJet },
                    "radius" => new object[] { AircraftDefs.RadiusJet.Frame, AircraftDefs.RadiusJet.Fbw, AircraftDefs.RadiusJet },
                    "Missile" => new object[] { WeaponDefs.Missile }, "Sam" => new object[] { WeaponDefs.Sam }, "Gun" => new object[] { WeaponDefs.Gun },
                    "Flare" => new object[] { WeaponDefs.Flare }, "Lock" => new object[] { WeaponDefs.Lock }, "SimConfig" => new object[] { typeof(SimConfig) }, "Blackout" => new object[] { typeof(Flight.Blackout) }, "Rule" => new object[] { typeof(RuleProbe) },
                    _ => throw new ArgumentException($"TRIAL: {p}"),
                };
                bool done = false;
                foreach (var o in on)
                {
                    var f = (o as Type ?? o.GetType()).GetField(name);
                    if (f == null) continue;
                    if (f.IsLiteral) throw new ArgumentException($"TRIAL: {name} is a constant");
                    object old = f.GetValue(o is Type ? null : o);
                    float New(float x) => p[op] == '*' ? x * v : v;
                    object now = old switch
                    {
                        float x => New(x), int x => (int)MathF.Round(New(x)), bool => v > 0.5f,
                        Flight.Derivative d when p[op] == '*' => new Flight.Derivative(d.At(0f) * v, d.At(20f * SimMath.Deg2Rad) * v, d.At(40f * SimMath.Deg2Rad) * v, d.At(60f * SimMath.Deg2Rad) * v),
                        Flight.EngineMap e when p[op] == '*' => e.Times(v),
                        Flight.LiftCurve c when p[op] == '*' => new Flight.LiftCurve { Slope = c.Slope * v, SeparatedLift = c.SeparatedLift * v, Points = Array.ConvertAll(c.Points, x => x * v) },
                        _ => throw new ArgumentException($"TRIAL: can't change {name}"),
                    };
                    f.SetValue(o is Type ? null : o, now);
                    done = true; break;
                }
                if (!done) throw new ArgumentException($"TRIAL: no number {at}.{name}");
            }
            for (int i = 0; i < SimConfig.SamFirst.Length; i++) SimConfig.SamFirst[i] *= RuleProbe.SamClock;
            for (int i = 0; i < SimConfig.SamEvery.Length; i++) SimConfig.SamEvery[i] *= RuleProbe.SamClock;
        }
    }
}
