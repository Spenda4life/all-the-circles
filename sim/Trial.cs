using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Helper branch only, not for main: the game's numbers changed for one run, from the environment (from branch balance-lab2).
    ///   TRIAL="rate.BurnerThrust*0.95,radius.MaxG=7,Rule.GunTail=2,Gun.Damage*1.2,SimConfig.VisualRange=3000,rate.Cma*1.1,radius.Lift*1.05"
    ///   TRIAL=@file       the same from a file, one a line, # for a remark
    /// </summary>
    static class Trial
    {
        [ModuleInitializer]
        internal static void Apply()
        {
            string all = Environment.GetEnvironmentVariable("TRIAL") ?? "";
            if (Environment.GetEnvironmentVariable("NO_SAMS") == "1") Array.Fill(SimConfig.SamFirst, float.PositiveInfinity); // probe: a fight to the end, whatever it takes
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
                int op = p.IndexOfAny(new[] { '*', '=' }), dot = p.IndexOf('.');
                float v = float.Parse(p[(op + 1)..], CultureInfo.InvariantCulture);
                string at = p[..dot], name = p[(dot + 1)..op];
                object[] on = at switch
                {
                    "rate" => new object[] { AircraftDefs.RateJet.Frame, AircraftDefs.RateJet.Fbw, AircraftDefs.RateJet },
                    "radius" => new object[] { AircraftDefs.RadiusJet.Frame, AircraftDefs.RadiusJet.Fbw, AircraftDefs.RadiusJet },
                    "Missile" => new object[] { WeaponDefs.Missile }, "Sam" => new object[] { WeaponDefs.Sam }, "Gun" => new object[] { WeaponDefs.Gun },
                    "Flare" => new object[] { WeaponDefs.Flare }, "Lock" => new object[] { WeaponDefs.Lock }, "SimConfig" => new object[] { typeof(SimConfig) }, "Blackout" => new object[] { typeof(Flight.Blackout) }, "Held" => new object[] { typeof(Flight.HeldTurn) }, "Rule" => new object[] { typeof(TrialRule) },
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
                        Flight.LiftCurve c when p[op] == '*' => new Flight.LiftCurve { Slope = c.Slope * v, SeparatedLift = c.SeparatedLift * v, Points = Array.ConvertAll(c.Points, x => x * v) },
                        _ => throw new ArgumentException($"TRIAL: can't change {name}"),
                    };
                    f.SetValue(o is Type ? null : o, now);
                    done = true; break;
                }
                if (!done) throw new ArgumentException($"TRIAL: no number {at}.{name}");
            }
        }
    }

    /// <summary>Rules tried for the balance; each is off at its default.</summary>
    static class TrialRule
    {
        /// <summary>Gun damage x this on a round from behind (within 60 deg of the way the target flies) and from in front (within 60 of against it), blending through 1 from the side.</summary>
        public static float GunTail = 1f, GunNose = 1f;
        /// <summary>Probe, not a rule to play with: each jet knows of, and is hurt by, only the enemy in its own place until one of those two is down.</summary>
        public static bool Paired = false;
        public static Aircraft PairOf(World w, Aircraft a)
        {
            int slot = 0, n = 0;
            foreach (var x in w.Aircraft) { if (x == a) break; if (x.Team == a.Team) slot++; }
            foreach (var x in w.Aircraft) if (x.Team != a.Team && n++ == slot) return x;
            return null;
        }
        /// <summary>s: a jet that has run from every enemy for this long (none within RunnerRange, all behind its wings and within RunnerFar) gets a hunting SAM site, and another every so long. 0: off.</summary>
        public static float SamRunner = 0f, RunnerRange = 1852f, RunnerFar = 15000f;
        /// <summary>SAM sites fire only at the side with fewer jets left, while the sides differ.</summary>
        public static bool SamFewer = false;
        public static bool Runs(World w, Aircraft a)
        {
            bool any = false;
            foreach (var e in w.Aircraft)
            {
                if (!e.Alive || e.Team == a.Team) continue;
                var to = e.Position - a.Position; float d = to.Length();
                if (d < RunnerRange || d < RunnerFar && System.Numerics.Vector3.Dot(to, a.Forward) > 0f) return false;
                any |= d < RunnerFar;
            }
            return any;
        }
        public static bool Spared(World w, Aircraft a)
        {
            if (!SamFewer) return false;
            int mine = 0, theirs = 0; foreach (var x in w.Aircraft) if (x.Alive) { if (x.Team == a.Team) mine++; else theirs++; }
            return mine > theirs;
        }
        /// <summary>Whether these two enemies are kept apart by Paired.</summary>
        public static bool Apart(World w, Aircraft a, Aircraft b) => PairOf(w, a) is { Alive: true } own && own != b || PairOf(w, b) is { Alive: true } his && his != a;
        public static float GunAspect(System.Numerics.Vector3 round, System.Numerics.Vector3 nose)
        {
            if (GunTail == 1f && GunNose == 1f) return 1f;
            float along = SimMath.Clamp(2f * System.Numerics.Vector3.Dot(SimMath.SafeNormalize(round, nose), nose), -1f, 1f);
            return along > 0f ? SimMath.Lerp(1f, GunTail, along) : SimMath.Lerp(1f, GunNose, -along);
        }
    }
}
