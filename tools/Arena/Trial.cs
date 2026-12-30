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
