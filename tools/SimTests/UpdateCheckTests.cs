using System.Text;
using System.Text.RegularExpressions;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The start-up update notice (issue #127): which builds ask, and what GitHub's answer may put on screen.</summary>
    public class UpdateCheckTests
    {
        private static string Release(string tag) => "{\"url\":\"https://evil.example/x\",\"tag_name\":\"" + tag + "\",\"name\":\"Click https://evil.example\"}";

        [Test]
        public void NewerReleaseGivesTheLine()
        {
            Assert.That(UpdateCheck.NewerLine("0.1.0", Release("v0.2.0")), Is.EqualTo("Version 0.2.0 is out: " + UpdateCheck.ReleasesUrl));
            Assert.That(UpdateCheck.NewerLine("0.1.0", Release("v0.1.1")), Is.Not.Null);
            Assert.That(UpdateCheck.NewerLine("0.9.0", Release("v0.10.0")), Is.EqualTo("Version 0.10.0 is out: " + UpdateCheck.ReleasesUrl), "parts compare as numbers");
            Assert.That(UpdateCheck.NewerLine("0.99.99", Release("v1.0.0")), Is.EqualTo("Version 1.0.0 is out: " + UpdateCheck.ReleasesUrl));
        }

        [Test]
        public void EqualOrOlderReleaseGivesNothing()
        {
            Assert.That(UpdateCheck.NewerLine("0.2.0", Release("v0.2.0")), Is.Null);
            Assert.That(UpdateCheck.NewerLine("0.2.0", Release("v0.1.9")), Is.Null);
            Assert.That(UpdateCheck.NewerLine("0.10.0", Release("v0.9.0")), Is.Null);
        }

        [TestCase("v0.2.0-beta")]
        [TestCase("v0.2")]
        [TestCase("0.2.0")]
        [TestCase("v0.2.0 extra")]
        [TestCase("v0.2.0.1")]
        [TestCase("v0..2")]
        [TestCase("v-1.2.0")]
        [TestCase("v0.٢.0")] // non-ASCII digits
        [TestCase("v99999999999.0.0")]
        [TestCase("")]
        public void TagsThatAreNotExactlyVXYZGiveNothing(string tag) =>
            Assert.That(UpdateCheck.NewerLine("0.1.0", Release(tag)), Is.Null);

        [Test]
        public void BrokenOrOddAnswersGiveNothing()
        {
            Assert.That(UpdateCheck.NewerLine("dev", Release("v9.0.0")), Is.Null, "a dev build never compares");
            Assert.That(UpdateCheck.NewerLine("0.1.0-dirty", Release("v9.0.0")), Is.Null);
            Assert.That(UpdateCheck.NewerLine("0.1.0", "{\"tag_name\":\"v9.0.0\""), Is.Null, "broken JSON");
            Assert.That(UpdateCheck.NewerLine("0.1.0", "not json"), Is.Null);
            Assert.That(UpdateCheck.NewerLine("0.1.0", ""), Is.Null);
            Assert.That(UpdateCheck.NewerLine("0.1.0", null), Is.Null);
            Assert.That(UpdateCheck.NewerLine("0.1.0", "{\"name\":\"v9.0.0\"}"), Is.Null, "no tag_name");
            Assert.That(UpdateCheck.NewerLine("0.1.0", "{\"tag_name\":9}"), Is.Null);
            Assert.That(UpdateCheck.NewerLine("0.1.0", "[\"v9.0.0\"]"), Is.Null);
            Assert.That(UpdateCheck.NewerLine("0.1.0", "{\"message\":\"Not Found\"}"), Is.Null, "GitHub's 404 body");
        }

        [Test]
        public void LongReleaseNotesStillParse()
        {
            var body = new StringBuilder();
            while (body.Length < 200_000) body.Append("Fixed a thing in the radar. ");
            string json = "{\"tag_name\":\"v0.3.0\",\"body\":\"" + body + "\"}";
            Assert.That(json.Length, Is.GreaterThan(200_000));
            Assert.That(UpdateCheck.NewerLine("0.1.0", json), Is.EqualTo("Version 0.3.0 is out: " + UpdateCheck.ReleasesUrl));
        }

        /// <summary>The line is the constant text and three numbers: nothing else from the answer (its URLs, its name) reaches the screen.</summary>
        [Test]
        public void TheLineHoldsOnlyTheConstantAndTheNumbers()
        {
            string line = UpdateCheck.NewerLine("0.1.0", Release("v12.345.6789"));
            Assert.That(line, Does.Match("^Version [0-9]+\\.[0-9]+\\.[0-9]+ is out: " + Regex.Escape(UpdateCheck.ReleasesUrl) + "$"));
            Assert.That(line, Does.Not.Contain("evil"));
            Assert.That(UpdateCheck.ReleasesUrl, Does.StartWith("github.com/Spenda4life/all-the-circles/"));
        }

        [Test]
        public void OnlyAnInstalledReleaseAsks()
        {
            Assert.That(UpdateCheck.ShouldCheck("0.1.0", headless: false, quitRun: false, optOut: false), Is.True);
            Assert.That(UpdateCheck.ShouldCheck("dev", false, false, false), Is.False, "dev build");
            Assert.That(UpdateCheck.ShouldCheck("0.1.0", true, false, false), Is.False, "headless");
            Assert.That(UpdateCheck.ShouldCheck("0.1.0", false, true, false), Is.False, "--quit run");
            Assert.That(UpdateCheck.ShouldCheck("0.1.0", false, false, true), Is.False, "--noupdatecheck");
            Assert.That(UpdateCheck.ShouldCheck("", false, false, false), Is.False);
            Assert.That(UpdateCheck.ShouldCheck(null, false, false, false), Is.False);
        }
    }
}
