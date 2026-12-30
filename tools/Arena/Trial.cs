using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using AllTheCircles.Sim;

/// <summary>
/// Measuring only (branch bots-balance): changes to the game for one run, from the environment, in Arena and in BalanceHarness.
///   TRIAL="rate.BurnerThrust*0.95,radius.MaxG=7,gun=old"   numbers of a jet's airframe or flight computer, times or set to
///   TRIAL_HARD=file                                         other numbers for the Hard bot (BalanceHarness), as in tools/Arena/tuned
///   TRIAL_HOLD=1                                            the look ahead keeps a set way round (BotBrain.SetWay); without it it knows nothing of one
/// </summary>
static class Trial
{
    [ModuleInitializer]
    internal static void Apply()
    {
        foreach (var p in (Environment.GetEnvironmentVariable("TRIAL") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (p == "gun=old") { var g = WeaponDefs.Gun; g.Damage = g.DamageFar = 4f; g.FarRange = 1e6f; continue; }
            // Both seats in one airframe, or the two airframes swapped: what is left of the rate jet's share is its pilot's.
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
            var def = p[..dot] switch { "rate" => AircraftDefs.RateJet, "radius" => AircraftDefs.RadiusJet, _ => throw new ArgumentException(p) };
            string name = p[(dot + 1)..op];
            object at = def.Frame.GetType().GetField(name) != null ? def.Frame : def.Fbw;
            var f = at.GetType().GetField(name) ?? throw new ArgumentException($"no number {name}");
            f.SetValue(at, p[op] == '*' ? (float)f.GetValue(at) * v : v);
        }
    }
}
