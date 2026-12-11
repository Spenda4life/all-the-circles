using System;
using System.Text.Json;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Whether a newer release is out (issue #127): the game asks GitHub's "latest release" once at start and the menu says
    /// so. The decisions are here, engine-free and tested; the one request is in the game (GameRoot). Nothing from the
    /// answer reaches the screen but three parsed integers, and the link is always <see cref="ReleasesUrl"/>.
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
        /// The menu's line when the release in <paramref name="json"/> (GitHub's answer) is strictly newer than
        /// <paramref name="currentVersion"/>; null for anything else: broken JSON, no tag, a tag that isn't exactly vX.Y.Z,
        /// an equal or older release, or a current version that isn't X.Y.Z.
        /// </summary>
        public static string NewerLine(string currentVersion, string json)
        {
            if (!TryParse(currentVersion, out var current) || json == null) return null;
            string tag;
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
                if (!doc.RootElement.TryGetProperty("tag_name", out var t) || t.ValueKind != JsonValueKind.String) return null;
                tag = t.GetString();
            }
            catch (JsonException) { return null; }
            if (tag == null || tag.Length < 2 || tag[0] != 'v' || !TryParse(tag.Substring(1), out var latest)) return null;
            if (Compare(latest, current) <= 0) return null;
            return $"Version {latest.Major}.{latest.Minor}.{latest.Patch} is out: {ReleasesUrl}";
        }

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
}
