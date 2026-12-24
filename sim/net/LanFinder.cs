using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// Asks the local network who is hosting, once a second, by broadcast (the limited one and each adapter's own). Hosts
    /// answer with their build, their name and how full they are. Nothing to type, so a controller can join a game in the same
    /// house. A host on another build is listed as not joinable, with its build (issue #128); one on a protocol older than
    /// <see cref="NetConfig.BuildPrefixSince"/> can't say its build, so it is not listed and <see cref="OtherVersion"/> says one
    /// was heard.
    /// </summary>
    public sealed class LanFinder : IDisposable
    {
        private readonly Socket _socket;
        private readonly byte[] _buf = new byte[2048];
        private readonly ByteWriter _w = new ByteWriter();
        private readonly int _port;
        private double _nextAsk;
        private EndPoint _from = new IPEndPoint(IPAddress.Any, 0);

        public readonly List<FoundGame> Games = new List<FoundGame>();
        /// <summary>This copy's build, which a host must match to be joined. Tests set another.</summary>
        public BuildId Build = BuildInfo.Current;

        public LanFinder(int port = NetConfig.DefaultPort)
        {
            _port = port;
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true };
            try { _socket.IOControl(-1744830452 /* SIO_UDP_CONNRESET */, new byte[] { 0 }, null); } catch { }
            _socket.Bind(new IPEndPoint(IPAddress.Any, 0));
        }

        /// <summary>When a host on another protocol version was last heard, and whether it is newer than this build.</summary>
        public double OtherVersionSeen = double.NegativeInfinity;
        public bool OtherVersionIsNewer;

        public enum VersionNotice { None, Newer, Older }

        /// <summary>
        /// A game on another build answered within the last 3.5 s. Only its version can be read (another build's reply layout is
        /// not ours to parse), so the join screen says so in one line instead of listing a row it could not fill.
        /// </summary>
        public VersionNotice OtherVersion(double now)
        {
            if (now - OtherVersionSeen > ExpireAfter) return VersionNotice.None;
            return OtherVersionIsNewer ? VersionNotice.Newer : VersionNotice.Older;
        }

        public const double ExpireAfter = 3.5;

        public void Poll(double now)
        {
            if (now >= _nextAsk)
            {
                _nextAsk = now + 1.0;
                _w.Reset();
                _w.U8((int)PacketType.Discover);
                _w.U16(NetConfig.ProtocolVersion);
                Ask(IPAddress.Broadcast);
                Ask(IPAddress.Loopback);
                // The limited broadcast leaves by one adapter only (on Windows the preferred route), so a VPN or a virtual
                // adapter can send it into the wrong network: ask each adapter's own network too.
                foreach (var b in AdapterBroadcasts()) Ask(b);
            }
            for (int k = 0; k < NetConfig.MaxPacketsPerPoll; k++)
            {
                int n;
                try
                {
                    if (_socket.Available <= 0) break;
                    n = _socket.ReceiveFrom(_buf, ref _from);
                }
                catch (SocketException) { continue; }
                catch (ObjectDisposedException) { return; }
                Accept(_buf, n, (IPEndPoint)_from, now);
            }
            Expire(now);
        }

        /// <summary>Drops games not heard from for <see cref="ExpireAfter"/> seconds (a host that closed, or left the network).</summary>
        public void Expire(double now) => Games.RemoveAll(x => now - x.LastSeen > ExpireAfter);

        private void Ask(IPAddress to)
        {
            try { _socket.SendTo(_w.Buffer, 0, _w.Length, SocketFlags.None, new IPEndPoint(to, _port)); } catch (SocketException) { }
        }

        /// <summary>Handles one datagram heard from <paramref name="from"/>: a host's answer is listed, anything else is ignored.</summary>
        public void Accept(byte[] data, int length, IPEndPoint from, double now)
        {
            var r = new ByteReader(data, length);
            if ((PacketType)r.U8() != PacketType.DiscoverReply) return;
            int version = r.U16();
            if (!r.Ok) return;
            if (version < NetConfig.BuildPrefixSince)
            {
                OtherVersionSeen = now;
                OtherVersionIsNewer = version > NetConfig.ProtocolVersion;
                return;
            }
            // The frozen prefix: build, then the host's name. Past it, only our own protocol's layout is ours to read.
            var g = new FoundGame { Build = BuildId.Read(ref r), HostName = r.Str(), LastSeen = now };
            if (version == NetConfig.ProtocolVersion) { g.Players = r.U8(); g.TeamSize = r.U8(); g.FreeForAll = r.U8(); g.Airfield = r.Bool(); g.InMatch = r.Bool(); }
            else { g.PrefixOnly = true; g.TeamSize = 1; }
            // Anything on the LAN can answer: a broken answer, or one that couldn't come from a host, is not listed.
            if (!r.Ok || g.Players > NetConfig.MaxPlayers || g.TeamSize < 1 || g.TeamSize > NetConfig.MaxPerTeam || !NetConfig.FreeForAllOk(g.FreeForAll)) return;
            g.SameBuild = !g.PrefixOnly && g.Build == Build;
            g.HostName = LobbyPlayer.CleanName(g.HostName, "Host");
            g.Port = from.Port;
            g.Address = from.Port == NetConfig.DefaultPort ? from.Address.ToString() : $"{from.Address}:{from.Port}";
            // A host on this PC answers on loopback and on the LAN: keep one entry, with the LAN address.
            int i = Games.FindIndex(x => x.HostName == g.HostName && x.Port == g.Port);
            if (i < 0) { if (Games.Count < NetConfig.MaxFoundGames) Games.Add(g); }
            else if (IPAddress.IsLoopback(from.Address) && !Games[i].Address.StartsWith("127.")) { g.Address = Games[i].Address; Games[i] = g; }
            else Games[i] = g;
        }

        public void Dispose() => _socket.Dispose();

        /// <summary>This PC's addresses on the local network, for the host to read out to friends.</summary>
        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            foreach (var (address, _) in Adapters())
                if (!list.Contains(address.ToString())) list.Add(address.ToString());
            return list;
        }

        /// <summary>The broadcast address of each up, non-loopback IPv4 adapter that has a mask.</summary>
        public static List<IPAddress> AdapterBroadcasts()
        {
            var list = new List<IPAddress>();
            foreach (var (address, mask) in Adapters())
            {
                if (mask == null) continue;
                var b = BroadcastOf(address, mask);
                if (!list.Contains(b)) list.Add(b);
            }
            return list;
        }

        /// <summary>The directed broadcast address of a network: every host bit set (address | ~mask).</summary>
        public static IPAddress BroadcastOf(IPAddress address, IPAddress mask)
        {
            byte[] a = address.GetAddressBytes(), m = mask.GetAddressBytes();
            var b = new byte[a.Length];
            for (int i = 0; i < a.Length; i++) b[i] = (byte)(a[i] | ~m[i]);
            return new IPAddress(b);
        }

        private static List<(IPAddress address, IPAddress mask)> Adapters()
        {
            var list = new List<(IPAddress, IPAddress)>();
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        IPAddress mask = null;
                        try { mask = ua.IPv4Mask; } catch (Exception) { }
                        if (mask != null && mask.Equals(IPAddress.Any)) mask = null;
                        list.Add((ua.Address, mask));
                    }
                }
            }
            catch (Exception) { }
            return list;
        }
    }
}
