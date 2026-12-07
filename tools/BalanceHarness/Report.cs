using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace AllTheCircles.Harness
{
    /// <summary>
    /// The harness's numbers in machine-readable form (issue #16): one row per table line, keyed by section and row, so two
    /// runs can be diffed. No wall-clock time goes in, so the same seeds and tuning give the same file byte for byte.
    /// Engine- and sim-free so SimTests can compile it on its own.
    /// </summary>
    public sealed class Report
    {
        public string Mode { get; set; } = "standard";
        public int Matches { get; set; }
        /// <summary>Changed tunables only (the dev menu's export), empty for the code's defaults.</summary>
        public Dictionary<string, double> Tuning { get; set; } = new Dictionary<string, double>();
        public List<Row> Rows { get; set; } = new List<Row>();

        public sealed class Row
        {
            public string Section { get; set; }
            public string Key { get; set; }
            /// <summary>Match seeds the row was played on, e.g. "1-20".</summary>
            public string Seeds { get; set; }
            public Dictionary<string, double> Metrics { get; set; } = new Dictionary<string, double>();
        }

        static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public Row Add(string section, string key, string seeds, IEnumerable<KeyValuePair<string, double>> metrics)
        {
            var row = new Row { Section = section, Key = key, Seeds = seeds };
            foreach (var kv in metrics) row.Metrics[kv.Key] = Math.Round(kv.Value, 3);
            Rows.Add(row);
            return row;
        }

        public string ToJson() => JsonSerializer.Serialize(this, Options) + "\n";
        public static Report FromJson(string json) => JsonSerializer.Deserialize<Report>(json, Options);
        public static Report Load(string path) => FromJson(File.ReadAllText(path));

        /// <summary>
        /// The changes from <paramref name="before"/> to <paramref name="after"/> as a Markdown table, ready to paste into a PR:
        /// only metrics that moved, plus rows present on one side only.
        /// </summary>
        public static string Compare(Report before, Report after)
        {
            var sb = new StringBuilder();
            if (before.Mode != after.Mode) sb.Append($"Note: comparing a {before.Mode} run with a {after.Mode} run.\n");
            if (before.Matches != after.Matches) sb.Append($"Note: matches per pairing {before.Matches} -> {after.Matches}; seeds differ, so some change is noise.\n");
            foreach (var k in before.Tuning.Keys.Union(after.Tuning.Keys))
            {
                string b = before.Tuning.TryGetValue(k, out var bv) ? F(bv) : "default", a = after.Tuning.TryGetValue(k, out var av) ? F(av) : "default";
                if (b != a) sb.Append($"Tuning: {k} {b} -> {a}\n");
            }
            if (sb.Length > 0) sb.Append('\n');

            static string Id(Row r) => r.Section + "\u0001" + r.Key;
            var old = before.Rows.GroupBy(Id).ToDictionary(g => g.Key, g => g.First());
            var seen = new HashSet<string>();
            var lines = new List<string>();
            int same = 0;
            foreach (var r in after.Rows)
            {
                seen.Add(Id(r));
                if (!old.TryGetValue(Id(r), out var o)) { lines.Add($"| {r.Section} | {r.Key} | (new row) | | | |"); continue; }
                bool moved = false;
                foreach (var m in o.Metrics.Keys.Union(r.Metrics.Keys))
                {
                    bool hb = o.Metrics.TryGetValue(m, out var b), ha = r.Metrics.TryGetValue(m, out var a);
                    if (hb && ha && b == a) continue;
                    moved = true;
                    string delta = hb && ha ? (a - b >= 0 ? "+" : "") + F(a - b) : "";
                    lines.Add($"| {r.Section} | {r.Key} | {m} | {(hb ? F(b) : "")} | {(ha ? F(a) : "")} | {delta} |");
                }
                if (!moved) same++;
            }
            foreach (var o in before.Rows) if (!seen.Contains(Id(o))) lines.Add($"| {o.Section} | {o.Key} | (row gone) | | | |");

            if (lines.Count == 0) return sb.Append("No differences.\n").ToString();
            sb.Append("| section | row | metric | before | after | change |\n|---|---|---|---:|---:|---:|\n");
            foreach (var l in lines) sb.Append(l).Append('\n');
            if (same > 0) sb.Append($"\n{same} row(s) unchanged.\n");
            return sb.ToString();
        }

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
