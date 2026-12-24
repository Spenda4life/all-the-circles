using System;
using System.Net;
using System.Net.Sockets;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The host's half of connecting without port forwarding (docs/network.md): a few tiny packets to the address a friend
    /// read out, which make the host's own router let that friend's hellos in. The friend's half is the hellos themselves.
    /// It stops at the friend's first packet, or after <see cref="Window"/>. <see cref="UdpTransport"/> drives it.
    /// </summary>
    public sealed class HolePunch
    {
        public enum State { Trying, Reached, NoAnswer }

        /// <summary>Seconds both sides keep trying: they press Connect at different moments, and then no longer.</summary>
        public const double Window = 60.0;
        /// <summary>Seconds between packets.</summary>
        public const double Interval = 0.25;

        public readonly IPEndPoint Friend;
        public State Status { get; private set; } = State.Trying;
        private double _started = -1, _next;
        private static readonly byte[] Packet = { (byte)PacketType.Punch };

        public HolePunch(IPEndPoint friend) { Friend = friend; }

        internal void Poll(double now, Action<IPEndPoint, byte[], int> send)
        {
            if (Status != State.Trying) return;
            if (_started < 0) _started = now;
            if (now - _started > Window) { Status = State.NoAnswer; return; }
            if (now < _next) return;
            _next = now + Interval;
            send(Friend, Packet, Packet.Length);
        }

        /// <summary>A packet arrived. By address only: some routers give the friend another port towards us than they read out.</summary>
        internal void Heard(IPEndPoint from)
        {
            if (Status != State.Reached && from.Address.Equals(Friend.Address)) Status = State.Reached;
        }

        /// <summary>
        /// The address a friend read out, or why it can't be one. Numbers only, port included, and only an ordinary internet
        /// address and port: the game sends to it unasked, so not to a home network, a broadcast address or a system service.
        /// </summary>
        public static IPEndPoint ReadAddress(string text, IPEndPoint mine, out string why)
        {
            why = null;
            text = (text ?? "").Trim();
            int colon = text.IndexOf(':');
            string[] parts = colon > 0 ? text.Substring(0, colon).Split('.') : Array.Empty<string>();
            if (parts.Length != 4 || !IPAddress.TryParse(text.Substring(0, colon), out var ip) || ip.AddressFamily != AddressFamily.InterNetwork
                || !ushort.TryParse(text.Substring(colon + 1), out ushort port))
            {
                why = "Type the whole address your friend's game shows, with the part after the colon (like 203.0.113.7:47800).";
                return null;
            }
            if (PortMapSession.IsPrivate(ip) || PortMapSession.IsShared(ip) || ip.GetAddressBytes()[0] >= 224 || port < 1024)
            {
                why = "That isn't an address on the internet. Use the one your friend's game shows on this same screen.";
                return null;
            }
            if (mine != null && ip.Equals(mine.Address))
            {
                why = port == mine.Port ? "That's your own address. Type your friend's." : "Your friend is on the same internet connection as you: use Join online game and pick the game from the list.";
                return null;
            }
            return new IPEndPoint(ip, port);
        }
    }
}
