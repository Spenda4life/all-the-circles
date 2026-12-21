using System;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Whether a newer release is out (issue #127): the game asks GitHub's "latest release" once at start and the menu says
    /// so. The decisions are here, engine-free and tested; the one request is in the game (GameRoot). Nothing from the
    /// answer reaches the screen but three parsed integers, and every link is built here from them and constants.
    /// </summary>
    public static class UpdateCheck
    {
        /// <summary>Where friends get the game. Shown without "https://"; the menu opens it with the scheme added.</summary>
        public const string ReleasesUrl = "github.com/Spenda4life/all-the-circles/releases/latest";

        /// <summary>GitHub's API for the newest published release (no drafts, no prereleases; 404 while there is none).</summary>
        public const string ApiUrl = "https://api.github.com/repos/Spenda4life/all-the-circles/releases/latest";

        /// <summary>
        /// Only an installed release asks: never a dev build (every untagged or source build), a headless run, a --quit run
        /// (the smoke tests) or a copy started with --noupdatecheck.
        /// </summary>
        public static bool ShouldCheck(string version, bool headless, bool quitRun, bool optOut) =>
            !headless && !quitRun && !optOut && TryParse(version, out _);

        /// <summary>
        /// The release in <paramref name="json"/> (GitHub's answer) when it is strictly newer than
        /// <paramref name="currentVersion"/>; null for anything else: broken JSON, no tag, a tag that isn't exactly vX.Y.Z,
        /// an equal or older release, or a current version that isn't X.Y.Z. Its installer counts only with a sane size and
        /// a SHA-256 to check the download against; without them there is still a line to show, but nothing to install.
        /// </summary>
        public static UpdateOffer Newer(string currentVersion, string json)
        {
            if (!TryParse(currentVersion, out var current) || json == null) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                string tag = Str(root, "tag_name");
                if (tag == null || tag.Length < 2 || tag[0] != 'v' || !TryParse(tag.Substring(1), out var latest)) return null;
                if (Compare(latest, current) <= 0) return null;
                var offer = new UpdateOffer { Version = $"{latest.Major}.{latest.Minor}.{latest.Patch}" };
                if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                    foreach (var a in assets.EnumerateArray())
                    {
                        if (Str(a, "name") != offer.FileName) continue;
                        string digest = Str(a, "digest");
                        if (digest == null || !Sha256Digest.IsMatch(digest)) continue;
                        if (!a.TryGetProperty("size", out var n) || n.ValueKind != JsonValueKind.Number || !n.TryGetInt64(out long size)) continue;
                        if (size <= 0 || size > MaxInstallerBytes) continue;
                        offer.Size = size;
                        offer.Sha256 = digest.Substring(7).ToLowerInvariant();
                    }
                return offer;
            }
            catch (JsonException) { return null; }
        }

        /// <summary>The menu's line for <see cref="Newer"/> when this copy can't install it by itself; null when there is none.</summary>
        public static string NewerLine(string currentVersion, string json) => Newer(currentVersion, json)?.Line;

        private const long MaxInstallerBytes = 500_000_000; // about ten times today's: anything past it is not our installer
        private static readonly Regex Sha256Digest = new Regex(@"\Asha256:[0-9a-fA-F]{64}\z");

        private static string Str(JsonElement e, string name) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        /// <summary>
        /// Compares two X.Y.Z versions (<paramref name="cmp"/>: +1 when <paramref name="a"/> is newer, -1 older, 0 equal);
        /// false when either isn't exactly three integers ("dev", say).
        /// </summary>
        public static bool CompareVersions(string a, string b, out int cmp)
        {
            cmp = 0;
            if (!TryParse(a, out var va) || !TryParse(b, out var vb)) return false;
            cmp = Math.Sign(Compare(va, vb));
            return true;
        }

        private readonly record struct Ver(int Major, int Minor, int Patch);

        private static int Compare(Ver a, Ver b) =>
            a.Major != b.Major ? a.Major.CompareTo(b.Major) : a.Minor != b.Minor ? a.Minor.CompareTo(b.Minor) : a.Patch.CompareTo(b.Patch);

        /// <summary>Exactly three non-negative integers in ASCII digits, dot-separated, nothing else.</summary>
        private static bool TryParse(string s, out Ver v)
        {
            v = default;
            if (s == null) return false;
            var parts = s.Split('.');
            if (parts.Length != 3) return false;
            var n = new int[3];
            for (int i = 0; i < 3; i++)
            {
                string p = parts[i];
                if (p.Length == 0 || p.Length > 9) return false;
                foreach (char c in p) if (c < '0' || c > '9') return false;
                n[i] = int.Parse(p, System.Globalization.CultureInfo.InvariantCulture);
            }
            v = new Ver(n[0], n[1], n[2]);
            return true;
        }
    }

    /// <summary>A newer release, and its installer when GitHub's answer says enough to check the download.</summary>
    public sealed class UpdateOffer
    {
        public string Version;
        public long Size;
        /// <summary>Lowercase hex; null when the installer can't be checked, so it isn't installed from the game.</summary>
        public string Sha256;

        public bool HasInstaller => Sha256 != null;
        /// <summary>The name tools/Release.ps1 gives the installer.</summary>
        public string FileName => $"AllTheCircles-Setup-{Version}.exe";
        public string Url => $"https://github.com/Spenda4life/all-the-circles/releases/download/v{Version}/{FileName}";
        public string Line => $"Version {Version} is out: {UpdateCheck.ReleasesUrl}";
    }
}
