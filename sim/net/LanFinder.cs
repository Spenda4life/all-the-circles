using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// Asks the local network who is hosting, once a second, by broadcast. Hosts answer with their name and how full they
    /// are. Nothing to type, so a controller can join a game in the same house.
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

        public LanFinder(int port = NetConfig.DefaultPort)
        {
            _port = port;
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true };
            try { _socket.IOControl(-1744830452 /* SIO_UDP_CONNRESET */, new byte[] { 0 }, null); } catch { }
            _socket.Bind(new IPEndPoint(IPAddress.Any, 0));
        }

        public void Poll(double now)
        {
            if (now >= _nextAsk)
            {
                _nextAsk = now + 1.0;
                _w.Reset();
                _w.U8((int)PacketType.Discover);
                _w.U16(NetConfig.ProtocolVersion);
                try { _socket.SendTo(_w.Buffer, 0, _w.Length, SocketFlags.None, new IPEndPoint(IPAddress.Broadcast, _port)); } catch (SocketException) { }
                try { _socket.SendTo(_w.Buffer, 0, _w.Length, SocketFlags.None, new IPEndPoint(IPAddress.Loopback, _port)); } catch (SocketException) { }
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
                var r = new ByteReader(_buf, n);
                if ((PacketType)r.U8() != PacketType.DiscoverReply) continue;
                int version = r.U16();
                var g = new FoundGame { HostName = r.Str(), Players = r.U8(), TeamSize = r.U8(), InMatch = r.Bool(), LastSeen = now };
                // Anything on the LAN can answer: a broken answer, or one that couldn't come from a host, is not listed.
                if (!r.Ok || version != NetConfig.ProtocolVersion || g.Players > NetConfig.MaxPlayers || g.TeamSize < 1 || g.TeamSize > NetConfig.MaxPerTeam) continue;
                g.HostName = LobbyPlayer.CleanName(g.HostName, "Host");
                var ep = (IPEndPoint)_from;
                g.Port = ep.Port;
                g.Address = ep.Port == NetConfig.DefaultPort ? ep.Address.ToString() : $"{ep.Address}:{ep.Port}";
                // A host on this PC answers on loopback and on the LAN: keep one entry, with the LAN address.
                int i = Games.FindIndex(x => x.HostName == g.HostName && x.Port == g.Port);
                if (i < 0) { if (Games.Count < NetConfig.MaxFoundGames) Games.Add(g); }
                else if (IPAddress.IsLoopback(ep.Address) && !Games[i].Address.StartsWith("127.")) { g.Address = Games[i].Address; Games[i] = g; }
                else Games[i] = g;
            }
            Games.RemoveAll(x => now - x.LastSeen > 3.5);
        }

        public void Dispose() => _socket.Dispose();

        /// <summary>This PC's addresses on the local network, for the host to read out to friends.</summary>
        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !list.Contains(ua.Address.ToString())) list.Add(ua.Address.ToString());
                }
            }
            catch (Exception) { }
            return list;
        }
    }
}
