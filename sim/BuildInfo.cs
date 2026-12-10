using System.Reflection;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Which code this copy was built from (issue #94): the git commit, stamped at build time by Directory.Build.targets
    /// into the assembly's informational version ("1.0.0+3f2c9a1b7e04", "+...-dirty" with uncommitted changes). "unknown"
    /// when it was built without git. Replays and net logs carry it, so whoever opens one checks out the same code first:
    /// playback is same-build only.
    /// </summary>
    public static class BuildInfo
    {
        private static readonly string Informational =
            typeof(BuildInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

        public static readonly string Commit = ReadCommit();

        /// <summary>The release this is ("0.1.0", from the vX.Y.Z tag tools/Release.ps1 puts on the commit), or "dev".</summary>
        public static readonly string Version = ReadVersion();

        /// <summary>What the menu and lobby show, so friends can see they run the same build.</summary>
        public static string Label => Version == "dev" ? $"dev build {Commit}" : $"v{Version} ({Commit})";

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
    }
}
