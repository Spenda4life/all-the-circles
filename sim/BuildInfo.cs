using System;
using System.Reflection;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Which code this copy was built from (issue #94): the git commit, stamped at build time by Directory.Build.targets
    /// into the assembly's informational version ("1.0.0+3f2c9a1b7e04", "+...-dirty" with uncommitted changes). "unknown"
    /// when it was built without git. Replays and net logs carry it, so whoever opens one checks out the same code first:
    /// playback is same-build only. Online play is same-build only too (issue #128): <see cref="BuildId"/>.
    /// </summary>
    public static class BuildInfo
    {
        private static readonly Assembly Self = typeof(BuildInfo).Assembly;

        private static readonly string Informational =
            Self.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

        public static readonly string Commit = ReadCommit();

        /// <summary>The release this is ("0.1.0", from the vX.Y.Z tag tools/Release.ps1 puts on the commit), or "dev".</summary>
        public static readonly string Version = ReadVersion();

        /// <summary>When the commit was made (Unix seconds, UTC; 0: unknown), so two builds can tell which one is behind.</summary>
        public static readonly long CommitTime = ReadCommitTime();

        /// <summary>What the menu and lobby show, so friends can see they run the same build.</summary>
        public static string Label => Current.Label;

        /// <summary>This copy's build, as the join handshake sends it.</summary>
        public static BuildId Current => new BuildId(Version, Commit, CommitTime);

        private static string ReadCommit()
        {
            int plus = Informational.IndexOf('+');
            return plus >= 0 && plus < Informational.Length - 1 ? Informational.Substring(plus + 1) : "unknown";
        }

        private static string ReadVersion()
        {
            int plus = Informational.IndexOf('+');
            string v = plus >= 0 ? Informational.Substring(0, plus) : Informational;
            return v.Length > 0 && char.IsDigit(v[0]) ? v : "dev";
        }

        private static long ReadCommitTime()
        {
            foreach (var a in Self.GetCustomAttributes<AssemblyMetadataAttribute>())
                if (a.Key == "AtcCommitTime" && long.TryParse(a.Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long t))
                    return t;
            return 0;
        }
    }

    /// <summary>
    /// One build: its release version ("0.2.0" or "dev"), its commit ("3f2c9a1b7e04", "…-dirty", or "unknown") and the
    /// commit's time. Online play is same-build only (issue #128, the owner's call): the hello carries it, the host refuses
    /// any other, and the refusal says which side is behind when that can be told.
    /// </summary>
    public readonly struct BuildId : IEquatable<BuildId>
    {
        /// <summary>Longest version or commit the wire carries (a commit is 12 hex characters, 18 with "-dirty").</summary>
        public const int MaxField = 24;

        public readonly string Version, Commit;
        public readonly long Time;

        public BuildId(string version, string commit, long time)
        {
            Version = version ?? "dev";
            Commit = commit ?? "unknown";
            Time = time;
        }

        public string Label => Version == "dev" ? $"dev build {Commit}" : $"v{Version} ({Commit})";

        /// <summary>
        /// The build for a player to read at a glance: "Version 0.4.0", or for a build from source, which has no number,
        /// "Dev build, 21 Dec 2026 (3f2c9a1b7e04)": the date (UTC) of the commit it was made from.
        /// </summary>
        public string Title =>
            Version != "dev" ? $"Version {Version}{(Commit.EndsWith("-dirty", StringComparison.Ordinal) ? " with local changes" : "")}"
            : Time > 0 ? $"Dev build, {DateTimeOffset.FromUnixTimeSeconds(Time).UtcDateTime.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)} ({Commit})"
            : $"Dev build ({Commit})";

        /// <summary>Same code: the same version and the same commit (a dirty mark included). The time is only for ordering.</summary>
        public bool Equals(BuildId o) => Version == o.Version && Commit == o.Commit;
        public override bool Equals(object obj) => obj is BuildId o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(Version, Commit);
        public static bool operator ==(BuildId a, BuildId b) => a.Equals(b);
        public static bool operator !=(BuildId a, BuildId b) => !a.Equals(b);

        /// <summary>
        /// +1 when <paramref name="a"/> is newer, -1 when <paramref name="b"/> is, 0 when it can't be told. Two different
        /// releases compare by version; otherwise the commit times decide, when both are known and differ.
        /// </summary>
        public static int Newer(BuildId a, BuildId b)
        {
            if (UpdateCheck.CompareVersions(a.Version, b.Version, out int byVersion) && byVersion != 0) return byVersion;
            if (a.Time > 0 && b.Time > 0 && a.Time != b.Time) return a.Time > b.Time ? 1 : -1;
            return 0;
        }

        public void Write(ByteWriter w)
        {
            w.Str(Version, MaxField);
            w.Str(Commit, MaxField);
            w.U32((uint)Math.Clamp(Time, 0, uint.MaxValue));
        }

        /// <summary>Reads one; anything that couldn't be a build (too long, other characters) marks the packet broken.</summary>
        public static BuildId Read(ref ByteReader r)
        {
            string version = r.Str(), commit = r.Str();
            long time = r.U32();
            if (!r.Ok) return default;
            if (!ValidVersion(version) || !ValidCommit(commit)) { r.Ok = false; return default; }
            return new BuildId(version, commit, time);
        }

        private static bool ValidVersion(string v)
        {
            if (v == "dev") return true;
            if (v.Length == 0 || v.Length > MaxField || !char.IsAsciiDigit(v[0])) return false;
            foreach (char c in v) if (!char.IsAsciiDigit(c) && c != '.') return false;
            return true;
        }

        private static bool ValidCommit(string c)
        {
            if (c == "unknown") return true;
            string hex = c.EndsWith("-dirty", StringComparison.Ordinal) ? c.Substring(0, c.Length - 6) : c;
            if (hex.Length < 4 || c.Length > MaxField) return false;
            foreach (char ch in hex) if (!char.IsAsciiHexDigitLower(ch)) return false;
            return true;
        }
    }
}
