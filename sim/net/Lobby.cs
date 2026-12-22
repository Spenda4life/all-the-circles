using System;
using System.Collections.Generic;
using System.Text;

namespace AllTheCircles.Sim.Net
{
    /// <summary>One person in the lobby. Id 0 is always the host.</summary>
    public sealed class LobbyPlayer
    {
        public int Id;
        public string Name = "";
        public int Team;
        public Store Outer = Store.Missiles, Inner = Store.Missiles;
        public AircraftType Jet = AircraftType.RateJet;

        public Loadout Loadout => Loadouts.Of(Outer, Inner) ?? Loadouts.Standard;

        public void Write(ByteWriter w)
        {
            w.U8(Id);
            w.Str(Name);
            w.U8(Team);
            w.U8(MatchSetup.Pack(Outer, Inner, Jet));
        }

        public static LobbyPlayer Read(ref ByteReader r)
        {
            var p = new LobbyPlayer { Id = r.U8(), Name = r.Str(), Team = r.U8() & 1 };
            MatchSetup.Unpack(r.U8(), out p.Outer, out p.Inner, out p.Jet);
            return p;
        }

        /// <summary>A name that fits on the HUD: printable, trimmed, at most <see cref="NetConfig.MaxNameLength"/> characters.</summary>
        public static string CleanName(string name, string fallback) => CleanText(name, fallback, NetConfig.MaxNameLength);

        /// <summary>Text from the network made fit to show: printable, no markup brackets, trimmed, at most <paramref name="max"/> characters.</summary>
        public static string CleanText(string text, string fallback, int max = 120)
        {
            var sb = new StringBuilder();
            foreach (char c in text ?? "")
                if (!char.IsControl(c) && c != '<' && c != '>' && c != '[' && c != ']') sb.Append(c);
            string s = sb.ToString().Trim();
            if (s.Length > max) s = s.Substring(0, max).Trim();
            return s.Length > 0 ? s : fallback;
        }
    }

    /// <summary>What a LAN search heard back from a host.</summary>
    public struct FoundGame
    {
        public string Address; // what to type to join: ip, or ip:port
        public int Port;
        public string HostName;
        public int Players, TeamSize;
        /// <summary>Jets in the free-for-all the host has set up; 0: a team match.</summary>
        public int FreeForAll;
        public bool InMatch;
        public double LastSeen;
        /// <summary>The host's build (issue #128). A host on another build is listed, but can't be joined.</summary>
        public BuildId Build;
        public bool SameBuild;
        /// <summary>
        /// Heard only through the frozen prefix (a host on a later protocol): its name and build are known, its lobby
        /// (<see cref="Players"/>, <see cref="TeamSize"/>, <see cref="InMatch"/>) is not.
        /// </summary>
        public bool PrefixOnly;
    }
}
