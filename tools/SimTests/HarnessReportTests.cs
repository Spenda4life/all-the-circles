using System.Collections.Generic;
using AllTheCircles.Harness;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The balance harness's JSON report and before/after diff (tools/BalanceHarness/Report.cs, issue #16).</summary>
    public class HarnessReportTests
    {
        static Report Sample(double secs, double guns)
        {
            var r = new Report { Matches = 20 };
            r.Add("sizes", "1v1", "1-20", new Dictionary<string, double> { ["secs"] = secs, ["gunKills"] = guns });
            r.Add("sizes", "2v2", "1-20", new Dictionary<string, double> { ["secs"] = 90, ["gunKills"] = 4 });
            return r;
        }

        [Test]
        public void JsonRoundTripsByteForByte()
        {
            string json = Sample(98.123456, 3).ToJson();
            Assert.That(Report.FromJson(json).ToJson(), Is.EqualTo(json));
            Assert.That(Sample(98.123456, 3).ToJson(), Is.EqualTo(json), "the same numbers give the same file");
            Assert.That(json, Does.Contain("\"secs\": 98.123"), "metrics are rounded to 3 places");
        }

        [Test]
        public void CompareListsOnlyWhatMoved()
        {
            string diff = Report.Compare(Sample(100, 3), Sample(92.5, 5));
            Assert.That(diff, Does.Contain("| sizes | 1v1 | secs | 100 | 92.5 | -7.5 |"));
            Assert.That(diff, Does.Contain("| sizes | 1v1 | gunKills | 3 | 5 | +2 |"));
            Assert.That(diff, Does.Not.Contain("| 2v2 |"));
            Assert.That(diff, Does.Contain("1 row(s) unchanged"));
        }

        [Test]
        public void CompareReportsIdenticalRunsAndChangedSettings()
        {
            Assert.That(Report.Compare(Sample(100, 3), Sample(100, 3)), Is.EqualTo("No differences.\n"));

            var before = Sample(100, 3);
            var after = Sample(100, 3);
            after.Matches = 40;
            after.Tuning["Missile.Max turn (g)"] = 12;
            after.Add("turning fights", "Full v Classic", "1-80", new Dictionary<string, double> { ["secs"] = 70 });
            before.Add("styles 1v1", "Full v Guns", "1-20", new Dictionary<string, double> { ["secs"] = 50 });
            string diff = Report.Compare(before, after);
            Assert.That(diff, Does.Contain("matches per pairing 20 -> 40"));
            Assert.That(diff, Does.Contain("Tuning: Missile.Max turn (g) default -> 12"));
            Assert.That(diff, Does.Contain("| turning fights | Full v Classic | (new row) |"));
            Assert.That(diff, Does.Contain("| styles 1v1 | Full v Guns | (row gone) |"));
        }
    }
}
