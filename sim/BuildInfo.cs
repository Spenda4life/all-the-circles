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
        public static readonly string Commit = Read();

        private static string Read()
        {
            string v = typeof(BuildInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            int plus = v?.IndexOf('+') ?? -1;
            return plus >= 0 && plus < v.Length - 1 ? v.Substring(plus + 1) : "unknown";
        }
    }
}
