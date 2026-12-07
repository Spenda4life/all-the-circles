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

        public Loadout Loadout => Loadouts.Of(Outer, Inner) ?? Loadouts.Standard;

        public void Write(ByteWriter w)
        {
            w.U8(Id);
            w.Str(Name);
            w.U8(Team);
            w.U8((int)Outer);
            w.U8((int)Inner);
        }

        public static LobbyPlayer Read(ref ByteReader r) => new LobbyPlayer
        {
            Id = r.U8(), Name = r.Str(), Team = r.U8() & 1, Outer = MatchSetup.StoreOf(r.U8()), Inner = MatchSetup.StoreOf(r.U8()),
        };

        /// <summary>A name that fits on the HUD: printable, trimmed, at most <see cref="NetConfig.MaxNameLength"/> characters.</summary>
        public static string CleanName(string name, string fallback)
        {
            var sb = new StringBuilder();
            foreach (char c in name ?? "")
                if (!char.IsControl(c) && c != '<' && c != '>' && c != '[' && c != ']') sb.Append(c);
            string s = sb.ToString().Trim();
            if (s.Length > NetConfig.MaxNameLength) s = s.Substring(0, NetConfig.MaxNameLength).Trim();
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
        public bool InMatch;
        public double LastSeen;
    }
}
