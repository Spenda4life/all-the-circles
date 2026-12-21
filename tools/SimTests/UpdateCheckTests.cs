using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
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

        // ---- the installer

        private const string Hash = "0123456789abcdef0123456789abcdef0123456789ABCDEF0123456789ABCDEF";

        private static string WithAsset(string name, string digest, string size) =>
            "{\"tag_name\":\"v0.4.0\",\"assets\":[{\"name\":\"notes.txt\"},{\"name\":\"" + name + "\",\"digest\":" + digest + ",\"size\":" + size +
            ",\"browser_download_url\":\"https://evil.example/x.exe\"}]}";

        [Test]
        public void TheInstallerComesFromTheConstantUrl()
        {
            var o = UpdateCheck.Newer("0.3.0", WithAsset("AllTheCircles-Setup-0.4.0.exe", "\"sha256:" + Hash + "\"", "53138795"));
            Assert.That(o.HasInstaller, Is.True);
            Assert.That(o.Size, Is.EqualTo(53138795));
            Assert.That(o.Sha256, Is.EqualTo(Hash.ToLowerInvariant()));
            Assert.That(o.Url, Is.EqualTo("https://github.com/Spenda4life/all-the-circles/releases/download/v0.4.0/AllTheCircles-Setup-0.4.0.exe"));
        }

        [TestCase("AllTheCircles-Setup-0.3.0.exe", "\"sha256:" + Hash + "\"", "100", Description = "another version's installer")]
        [TestCase("AllTheCircles-Setup-0.4.0.exe", "null", "100", Description = "no digest")]
        [TestCase("AllTheCircles-Setup-0.4.0.exe", "\"sha256:abc\"", "100", Description = "short digest")]
        [TestCase("AllTheCircles-Setup-0.4.0.exe", "\"sha256:" + Hash + "\"", "0", Description = "empty")]
        [TestCase("AllTheCircles-Setup-0.4.0.exe", "\"sha256:" + Hash + "\"", "9000000000", Description = "absurdly large")]
        [TestCase("AllTheCircles-Setup-0.4.0.exe", "\"sha256:" + Hash + "\"", "\"100\"", Description = "size not a number")]
        public void WithoutACheckableInstallerThereIsOnlyTheLine(string name, string digest, string size)
        {
            var o = UpdateCheck.Newer("0.3.0", WithAsset(name, digest, size));
            Assert.That(o.HasInstaller, Is.False);
            Assert.That(o.Line, Is.EqualTo("Version 0.4.0 is out: " + UpdateCheck.ReleasesUrl));
        }

        private sealed class Reply : HttpMessageHandler
        {
            public Func<Stream> Body;
            public HttpStatusCode Status = HttpStatusCode.OK;
            public int Asked;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
            {
                Asked++;
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StreamContent(Body()) });
            }
        }

        /// <summary>A connection that goes quiet without closing.</summary>
        private sealed class Silent : MemoryStream
        {
            public override async ValueTask<int> ReadAsync(Memory<byte> b, CancellationToken c = default) { await Task.Delay(Timeout.Infinite, c); return 0; }
        }

        private static async Task<(string path, Exception error, string[] files, int asked)> Fetch(byte[] release, Func<Stream> body, HttpStatusCode status = HttpStatusCode.OK, int times = 1)
        {
            string dir = Path.Combine(Path.GetTempPath(), "atc-update-" + Guid.NewGuid().ToString("N"));
            var offer = new UpdateOffer { Version = "0.4.0", Size = release.Length, Sha256 = Convert.ToHexString(SHA256.HashData(release)).ToLowerInvariant() };
            var reply = new Reply { Body = body, Status = status };
            using var http = new HttpClient(reply);
            string path = null;
            Exception error = null;
            try
            {
                for (int i = 0; i < times; i++) path = await UpdateInstall.Download(http, offer, dir, null, TimeSpan.FromSeconds(0.5));
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(release));
            }
            catch (Exception e) when (e is not AssertionException) { error = e; }
            var files = Directory.GetFiles(dir, "*.exe");
            Directory.Delete(dir, true);
            return (path, error, files, reply.Asked);
        }

        [Test]
        public async Task ADownloadIsKeptOnlyWhenItIsTheRelease()
        {
            var release = new byte[200_000];
            new Random(1).NextBytes(release);
            var changed = (byte[])release.Clone();
            changed[1000] ^= 1;

            var good = await Fetch(release, () => new MemoryStream(release), times: 2);
            Assert.That(good.error, Is.Null);
            Assert.That(good.asked, Is.EqualTo(1), "a second try uses the installer already there");
            foreach (var (what, body) in new (string, byte[])[] { ("changed", changed), ("cut short", release[..1000]), ("longer", [.. release, 1]) })
            {
                var bad = await Fetch(release, () => new MemoryStream(body));
                Assert.That(bad.error, Is.InstanceOf<InvalidDataException>(), what);
                Assert.That(bad.files, Is.Empty, what);
            }
            Assert.That((await Fetch(release, () => new MemoryStream(release), HttpStatusCode.NotFound)).error, Is.InstanceOf<HttpRequestException>());
            Assert.That((await Fetch(release, () => new Silent())).error, Is.InstanceOf<OperationCanceledException>(), "a dead connection gives up");
        }

        [Test]
        public async Task AnInstallerChangedAfterTheDownloadIsNotRun()
        {
            if (OperatingSystem.IsWindows()) { Assert.Ignore("the stand-in installer is a shell script"); return; }
            string dir = Directory.CreateTempSubdirectory("atc-update-").FullName;
            string setup = Path.Combine(dir, "setup.sh"), ran = Path.Combine(dir, "ran");
            try
            {
                // Like the real one: it says it is ready through the file named in /UPDATE, its third argument.
                byte[] script = Encoding.ASCII.GetBytes($"#!/bin/sh\ntouch '{ran}'\ntouch \"${{3#/UPDATE=}}\"\n");
                File.WriteAllBytes(setup, script);
                File.SetUnixFileMode(setup, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                var offer = new UpdateOffer { Version = "0.4.0", Size = script.Length, Sha256 = Convert.ToHexString(SHA256.HashData(script)) };

                File.AppendAllText(setup, "#");
                Assert.ThrowsAsync<InvalidDataException>(() => UpdateInstall.Run(setup, offer), "longer");
                script[^2] ^= 1;
                File.WriteAllBytes(setup, script);
                Assert.ThrowsAsync<InvalidDataException>(() => UpdateInstall.Run(setup, offer), "same size, other bytes");
                Assert.That(File.Exists(ran), Is.False, "nothing started");

                script[^2] ^= 1;
                File.WriteAllBytes(setup, script);
                Assert.That(await UpdateInstall.Run(setup, offer), Is.True, "the release itself runs");
                Assert.That(File.Exists(ran), Is.True);
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
