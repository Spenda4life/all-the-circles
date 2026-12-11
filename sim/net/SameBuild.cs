namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// Online play is same-build only (issue #128, the owner's call of 2026-12-10): the host refuses a friend on any other
    /// build, even at the same protocol number, because the client predicts its jet with its own flight code and a different
    /// build flies differently. What each side is told, here so the tests read the same text the game shows. Labels come
    /// from <see cref="BuildId.Read"/>, which takes only digits, dots and hex, so nothing in them is markup.
    /// </summary>
    public static class SameBuild
    {
        /// <summary>How to update, for whoever is behind: friends play from source through Play.ps1, or from a release.</summary>
        public const string HowToUpdate = "relaunch through Play.ps1, or get the latest release";

        /// <summary>
        /// The Reject's own text, short enough that a client of any version shows it whole (they cut a reason at 120
        /// characters). A client from protocol 7 on writes its own fuller text from the build that follows it.
        /// </summary>
        public static string ShortReason(BuildId host, BuildId friend) =>
            $"Same build only. Host: {host.Label}. You: {friend.Label}.";

        /// <summary>What the refused friend sees: which side is behind, when that can be told, and what to do.</summary>
        public static string FriendReason(BuildId host, BuildId mine)
        {
            switch (BuildId.Newer(host, mine))
            {
                case 1: return $"The host is on a newer build ({host.Label}); you are on {mine.Label}. Update to play: {HowToUpdate}.";
                case -1: return $"The host is on an older build ({host.Label}); you are on {mine.Label}. Everyone plays the same build: the host needs to update.";
                default: return $"The host is on {host.Label}; you are on {mine.Label}. Everyone plays the same build: whoever is behind updates ({HowToUpdate}).";
            }
        }

        /// <summary>True when the refused friend should be offered the update: they are behind, or nobody can tell.</summary>
        public static bool FriendShouldUpdate(BuildId host, BuildId mine) => BuildId.Newer(host, mine) >= 0;

        /// <summary>The host's lobby line when it refuses <paramref name="name"/> (already cleaned).</summary>
        public static string HostNotice(string name, BuildId host, BuildId friend)
        {
            switch (BuildId.Newer(host, friend))
            {
                case 1: return $"Refused {name}: they are on an older build ({friend.Label}) and need to update";
                case -1: return $"Refused {name}: they are on a newer build ({friend.Label}). Update your game: {HowToUpdate}";
                default: return $"Refused {name}: they are on {friend.Label}, you are on {host.Label}. Whoever is behind updates";
            }
        }

        /// <summary>The LAN list's line for a host on another build: not joinable, and why.</summary>
        public static string LanReason(BuildId host, BuildId mine)
        {
            switch (BuildId.Newer(host, mine))
            {
                case 1: return $"On a newer build ({host.Label}): update to join";
                case -1: return $"On an older build ({host.Label}): the host needs to update";
                default: return $"On another build ({host.Label}; you are on {mine.Label})";
            }
        }
    }
}
