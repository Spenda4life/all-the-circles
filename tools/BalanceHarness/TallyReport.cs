using System.Collections.Generic;
using AllTheCircles.Harness;
using AllTheCircles.Sim;

/// <summary>What of a <see cref="Tally"/> goes into the JSON report: every number the text tables show.</summary>
static class TallyReport
{
    public static void Add(this Report report, string section, string key, Tally t)
    {
        float n = t.Matches == 0 ? 1 : t.Matches;
        report.Add(section, key, t.Matches == 0 ? "" : $"1-{t.Matches}", new Dictionary<string, double>
        {
            ["matches"] = t.Matches,
            ["wins"] = t.Wins,
            ["losses"] = t.Losses,
            ["draws"] = t.Draws,
            ["winPct"] = t.Rate,
            ["secs"] = t.Time / n,
            ["mergeSecs"] = t.Merged > 0 ? t.MergeTime / t.Merged : 0,
            ["timeouts"] = t.TimedOut,
            ["gunKills"] = t.Guns,
            ["missileKills"] = t.MissileKills,
            ["crashes"] = t.Crashes,
            ["fuelledCrashes"] = t.FuelledCrashes,
            ["midAirs"] = t.MidAirs,
            ["emptyCrashes"] = t.EmptyCrashes,
            ["flameouts"] = t.Flameouts,
            ["shots"] = t.Shots,
            ["hits"] = t.Hits,
            ["pkPct"] = t.Pk,
            ["decoyed"] = t.Decoyed,
            ["lost"] = t.Lost,
            ["spent"] = t.Spent,
            ["flaresPerMatch"] = t.FlaresUsed / n,
            ["fuelLeftPct"] = 100f * t.Fuel / n,
            ["extensions"] = t.Extensions,
            ["fightsExtended"] = t.Extended,
            ["atMergePct"] = t.AtMergePct,
            ["ringKills"] = t.RingKills,
            ["fuelledRingKills"] = t.FuelledRingKills,
            ["decidedAtRingStartPct"] = t.Decided == 0 ? 0 : 100f * t.DecidedAtRingStart / t.Decided,
            ["decidedAtRing23Pct"] = t.Decided == 0 ? 0 : 100f * t.DecidedAtRing23 / t.Decided,
        });
    }

    /// <summary>The run's settings: matches per pairing and every tunable that differs from the code.</summary>
    public static Report Start(string mode, int matches)
    {
        var r = new Report { Mode = mode, Matches = matches };
        foreach (var tn in Tuning.All) if (tn.Changed) r.Tuning[tn.Key] = System.Math.Round(tn.Get(), 3);
        return r;
    }
}
