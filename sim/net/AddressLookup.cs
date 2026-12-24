using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// Finds the address and port the internet sees for the socket the game plays on (docs/network.md, "Without port
    /// forwarding"), by asking public STUN servers (RFC 8489 binding requests) from that same socket: a web page could only
    /// tell the address, and the router picks a port per socket. It asks two servers, because a router that shows them
    /// different ports will show a friend a third one. It keeps asking, slowly, so the router's opening doesn't expire while
    /// the players swap addresses. <see cref="UdpTransport"/> drives it and hands it the servers' answers.
    /// </summary>
    public sealed class AddressLookup
    {
        public enum State { Asking, Found, NoAnswer }

        /// <summary>Two companies' public servers, so one being down only costs the port check.</summary>
        public static readonly string[] PublicServers = { "stun.cloudflare.com:3478", "stun.l.google.com:19302" };
        /// <summary>Seconds between asks until a server answers, and after (well inside the 30 s some routers forget an opening in).</summary>
        public const double Retry = 0.5, Refresh = 10.0;
        /// <summary>Seconds without any answer before saying so. It goes on asking at the slow pace.</summary>
        public const double GiveUp = 6.0;

        private const uint Cookie = 0x2112A442;
        private const int HeaderSize = 20;

        private sealed class Server
        {
            public Task<IPEndPoint> Resolving;
            public IPEndPoint Address, Seen;
            public byte[] Ask;       // the request waiting for its answer (null: none)
            public double NextAsk;
        }

        private readonly List<Server> _servers = new List<Server>();
        private double _started = -1;

        /// <summary>Our public address and port, or null until a server has said.</summary>
        public IPEndPoint Address { get; private set; }
        public State Status { get; private set; } = State.Asking;
        /// <summary>The router uses another port for each server, so a friend can't be told one that works. Null: only one server answered.</summary>
        public bool? PortVaries { get; private set; }
        /// <summary>The address moved after it was first found: a friend who already has the old one needs the new one.</summary>
        public bool Changed { get; private set; }

        public AddressLookup(IEnumerable<string> servers = null)
        {
            foreach (string s in servers ?? PublicServers)
            {
                string name = s; // looked up by name off the frame loop: it can take seconds
                _servers.Add(new Server { Resolving = Task.Run(() => UdpTransport.ParseAddress(name, 3478)) });
            }
        }

        /// <summary>Sends what is due. Call every frame.</summary>
        internal void Poll(double now, Action<IPEndPoint, byte[], int> send)
        {
            if (_started < 0) _started = now;
            foreach (var s in _servers)
            {
                if (s.Resolving != null && s.Resolving.IsCompleted)
                {
                    if (s.Resolving.IsCompletedSuccessfully) s.Address = s.Resolving.Result;
                    else _ = s.Resolving.Exception; // no such name (offline): this server never answers
                    s.Resolving = null;
                }
                if (s.Address == null || now < s.NextAsk) continue;
                // A new request each time: an answer counts only for the last one sent, so an old one can't undo a newer.
                s.Ask = Request();
                s.NextAsk = now + (s.Seen == null && now - _started < GiveUp ? Retry : Refresh);
                send(s.Address, s.Ask, s.Ask.Length);
            }
            if (Status == State.Asking && now - _started > GiveUp) Status = State.NoAnswer;
        }

        /// <summary>Takes a datagram if it came from one of the servers (whatever is in it), so the game never sees it.</summary>
        internal bool Take(IPEndPoint from, byte[] data, int length)
        {
            var s = _servers.Find(x => x.Address != null && x.Address.Equals(from));
            if (s == null) return false;
            if (s.Ask != null && ReadAnswer(data, length, s.Ask) is IPEndPoint seen)
            {
                s.Ask = null;
                s.Seen = seen;
                Update();
            }
            return true;
        }

        private void Update()
        {
            IPEndPoint first = null;
            bool varies = false;
            int answers = 0;
            foreach (var s in _servers)
            {
                if (s.Seen == null) continue;
                answers++;
                if (first == null) first = s.Seen;
                else if (!first.Equals(s.Seen)) varies = true;
            }
            PortVaries = answers > 1 ? varies : (bool?)null;
            Status = State.Found;
            // While the servers disagree the shown one stays put; there is no right one to move to.
            if (Address != null && (varies || Address.Equals(first))) return;
            if (Address != null) Changed = true;
            Address = first;
        }

        internal static byte[] Request()
        {
            var b = new byte[HeaderSize];
            BinaryPrimitives.WriteUInt16BigEndian(b, 0x0001); // binding request, no attributes
            BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(4), Cookie);
            RandomNumberGenerator.Fill(b.AsSpan(8)); // the transaction id, which the answer must repeat
            return b;
        }

        /// <summary>The address in a server's answer to <paramref name="ask"/>, or null if it isn't one.</summary>
        internal static IPEndPoint ReadAnswer(byte[] data, int length, byte[] ask)
        {
            if (length < HeaderSize || length > data.Length) return null;
            var d = new ReadOnlySpan<byte>(data, 0, length);
            if (BinaryPrimitives.ReadUInt16BigEndian(d) != 0x0101) return null; // binding success
            if (BinaryPrimitives.ReadUInt16BigEndian(d.Slice(2)) != length - HeaderSize) return null;
            if (!d.Slice(4, 16).SequenceEqual(ask.AsSpan(4, 16))) return null;
            IPEndPoint plain = null;
            for (int i = HeaderSize; i + 4 <= length;)
            {
                int type = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(i)), size = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(i + 2));
                i += 4;
                if (i + size > length) return null;
                if ((type == 0x0020 || type == 0x0001) && size == 8 && d[i + 1] == 1) // (XOR-)MAPPED-ADDRESS, IPv4
                {
                    int port = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(i + 2));
                    uint ip = BinaryPrimitives.ReadUInt32BigEndian(d.Slice(i + 4));
                    if (type == 0x0020) { port ^= (int)(Cookie >> 16); ip ^= Cookie; }
                    var b = new byte[4];
                    BinaryPrimitives.WriteUInt32BigEndian(b, ip);
                    var ep = port != 0 ? new IPEndPoint(new IPAddress(b), port) : null;
                    if (type == 0x0020) return ep; // some routers rewrite the plain one, so this one wins
                    plain = ep;
                }
                i += (size + 3) & ~3;
            }
            return plain;
        }
    }
}
