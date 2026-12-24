using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// Sends and receives whole datagrams. Peers are small numbers the transport hands out; a client's only peer is 0, the
    /// host. Delivery is not promised and order is not kept: the protocol copes. Swapping direct UDP for a relay means a new
    /// class behind this, nothing else.
    /// </summary>
    public interface ITransport : IDisposable
    {
        /// <summary>The next datagram that has arrived, if any. The buffer is only valid until the next call.</summary>
        bool Receive(out int peer, out byte[] data, out int length);
        void Send(int peer, byte[] data, int length);
        /// <summary>Forget a peer: its next packet arrives as a new peer.</summary>
        void Drop(int peer);
        /// <summary>Called once a frame with the caller's clock (s); transports that delay packets use it.</summary>
        void Update(double now);
    }

    /// <summary>Plain UDP. A host binds a port and takes packets from anyone; a client talks to one address.</summary>
    public sealed class UdpTransport : ITransport
    {
        private readonly Socket _socket;
        private readonly byte[] _buf = new byte[65536];
        private readonly Dictionary<IPEndPoint, int> _peerOf = new Dictionary<IPEndPoint, int>();
        private readonly Dictionary<int, IPEndPoint> _endpoint = new Dictionary<int, IPEndPoint>();
        private readonly bool _client;
        private IPEndPoint _server; // a client's host (null until it has the address)
        private int _nextPeer;
        private EndPoint _from = new IPEndPoint(IPAddress.Any, 0);

        public int LocalPort => ((IPEndPoint)_socket.LocalEndPoint).Port;
        /// <summary>Addresses this transport has a peer number for (each is kept until <see cref="Drop"/>).</summary>
        public int PeerCount => _endpoint.Count;

        /// <summary>Asks the internet for this socket's public address, when set (<see cref="AddressLookup"/>).</summary>
        public AddressLookup Lookup;
        /// <summary>Host: the friend whose way in is being opened, when set (<see cref="HolePunch"/>).</summary>
        public HolePunch Punch;
        private readonly Action<IPEndPoint, byte[], int> _sendTo;

        private UdpTransport(IPEndPoint bind, bool client)
        {
            _client = client;
            _sendTo = SendTo;
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            // Windows reports "port unreachable" from a peer that went away as an error on the next receive; turn that off.
            try { _socket.IOControl(-1744830452 /* SIO_UDP_CONNRESET */, new byte[] { 0 }, null); } catch { }
            _socket.ReceiveBufferSize = 1 << 20;
            _socket.SendBufferSize = 1 << 20;
            _socket.Bind(bind);
        }

        /// <summary>Host on a port (0 = any free port).</summary>
        public static UdpTransport Host(int port) => new UdpTransport(new IPEndPoint(IPAddress.Any, port), false);

        /// <summary>Join a host. Throws if the address can't be resolved.</summary>
        public static UdpTransport Join(string address, int defaultPort)
        {
            var ep = ParseAddress(address, defaultPort);
            var t = new UdpTransport(new IPEndPoint(IPAddress.Any, 0), true);
            t.SetHost(ep);
            return t;
        }

        /// <summary>
        /// A client that doesn't know its host yet: it finds its own public address first (<see cref="Lookup"/>), on the socket
        /// it then plays on. It asks for a fixed port, so most routers show the same one each time, and takes any if that is in use.
        /// </summary>
        public static UdpTransport JoinLater(int port)
        {
            try { return new UdpTransport(new IPEndPoint(IPAddress.Any, port), true); }
            catch (SocketException) { return new UdpTransport(new IPEndPoint(IPAddress.Any, 0), true); }
        }

        /// <summary>A client's host, once: from here on it listens to nobody else.</summary>
        public void SetHost(IPEndPoint host)
        {
            if (!_client || _server != null) throw new InvalidOperationException("Only a client without a host");
            _server = host;
            _peerOf[host] = 0;
            _endpoint[0] = host;
        }

        /// <summary>"1.2.3.4", "1.2.3.4:5000" or a host name, to an IPv4 endpoint.</summary>
        public static IPEndPoint ParseAddress(string address, int defaultPort)
        {
            address = (address ?? "").Trim();
            int port = defaultPort;
            int colon = address.LastIndexOf(':');
            if (colon > 0 && int.TryParse(address.Substring(colon + 1), out int p) && p > 0 && p < 65536)
            {
                port = p;
                address = address.Substring(0, colon);
            }
            if (address.Length == 0) throw new ArgumentException("No address");
            if (!IPAddress.TryParse(address, out var ip))
            {
                ip = null;
                foreach (var a in Dns.GetHostAddresses(address))
                    if (a.AddressFamily == AddressFamily.InterNetwork) { ip = a; break; }
                if (ip == null) throw new ArgumentException("Can't find " + address);
            }
            return new IPEndPoint(ip, port);
        }

        public bool Receive(out int peer, out byte[] data, out int length)
        {
            data = _buf;
            peer = -1;
            length = 0;
            while (true)
            {
                try
                {
                    if (_socket.Available <= 0) return false;
                    length = _socket.ReceiveFrom(_buf, ref _from);
                }
                catch (SocketException) { continue; } // one bad datagram; try the next
                catch (ObjectDisposedException) { return false; }
                var ep = (IPEndPoint)_from;
                if (Lookup != null && Lookup.Take(ep, _buf, length)) continue;
                Punch?.Heard(ep);
                if (_peerOf.TryGetValue(ep, out peer)) return true;
                if (_client) continue; // a client only listens to its host
                peer = _nextPeer++;
                var copy = new IPEndPoint(ep.Address, ep.Port);
                _peerOf[copy] = peer;
                _endpoint[peer] = copy;
                return true;
            }
        }

        public void Send(int peer, byte[] data, int length)
        {
            if (_endpoint.TryGetValue(peer, out var ep)) SendTo(ep, data, length);
        }

        private void SendTo(IPEndPoint ep, byte[] data, int length)
        {
            try { _socket.SendTo(data, 0, length, SocketFlags.None, ep); }
            catch (SocketException) { } // full buffer or unreachable: it's UDP, the next one will do
            catch (ObjectDisposedException) { }
        }

        public void Drop(int peer)
        {
            if (_client || !_endpoint.TryGetValue(peer, out var ep)) return;
            _endpoint.Remove(peer);
            _peerOf.Remove(ep);
        }

        public void Update(double now)
        {
            Lookup?.Poll(now, _sendTo);
            Punch?.Poll(now, _sendTo);
        }

        public void Dispose() => _socket.Dispose();
    }

    /// <summary>
    /// Wraps a transport and makes its outgoing packets late and lossy, to try play on a bad connection from one PC.
    /// Delay is applied to this side's sends only, so two copies with 50 ms each make 100 ms of round trip. For the tests it
    /// can also send a packet twice (<see cref="Duplicate"/>, each copy with its own delay) and hold one back
    /// (<see cref="Reorder"/>, up to <see cref="ReorderDelay"/> more), so later packets overtake it.
    /// </summary>
    public sealed class LaggyTransport : ITransport
    {
        private struct Pending { public double Due; public int Peer; public byte[] Data; public int Length; }

        private readonly ITransport _inner;
        private readonly List<Pending> _queue = new List<Pending>();
        private readonly SimRandom _random;
        private double _now;
        public float LagSeconds, Jitter, Loss;
        /// <summary>Chance a packet is sent twice, and chance it is held back by up to <see cref="ReorderDelay"/> seconds more.</summary>
        public float Duplicate, Reorder, ReorderDelay;

        public LaggyTransport(ITransport inner, float lagSeconds, float loss, int seed, float jitter = 0f)
        {
            _inner = inner;
            LagSeconds = lagSeconds;
            Loss = loss;
            Jitter = jitter;
            _random = new SimRandom(seed);
        }

        public bool Receive(out int peer, out byte[] data, out int length) => _inner.Receive(out peer, out data, out length);

        public void Send(int peer, byte[] data, int length)
        {
            int copies = Duplicate > 0f && _random.Chance(Duplicate) ? 2 : 1;
            for (int k = 0; k < copies; k++)
            {
                if (_random.Chance(Loss)) continue;
                var copy = new byte[length];
                Buffer.BlockCopy(data, 0, copy, 0, length);
                double due = _now + LagSeconds + _random.Range(0f, Jitter);
                if (Reorder > 0f && _random.Chance(Reorder)) due += _random.Range(0f, ReorderDelay);
                _queue.Add(new Pending { Due = due, Peer = peer, Data = copy, Length = length });
            }
        }

        public void Drop(int peer) => _inner.Drop(peer);

        public void Update(double now)
        {
            _now = now;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].Due > now) continue;
                _inner.Send(_queue[i].Peer, _queue[i].Data, _queue[i].Length);
                _queue.RemoveAt(i--);
            }
            _inner.Update(now);
        }

        public void Dispose() => _inner.Dispose();
    }

    /// <summary>An in-memory network for tests: one host, any number of clients, packets delivered on the next receive.</summary>
    public sealed class LoopbackNetwork
    {
        private readonly List<LoopbackTransport> _clients = new List<LoopbackTransport>();
        private int _lastId;
        public readonly LoopbackTransport Host;

        public LoopbackNetwork() { Host = new LoopbackTransport(this, -1); }

        public LoopbackTransport NewClient()
        {
            var c = new LoopbackTransport(this, ++_lastId);
            _clients.Add(c);
            return c;
        }

        internal void Deliver(LoopbackTransport from, int peer, byte[] data, int length)
        {
            var copy = new byte[length];
            Buffer.BlockCopy(data, 0, copy, 0, length);
            if (from == Host)
            {
                foreach (var c in _clients) if (c.Id == peer && !c.Closed && !c.Deaf) c.Inbox.Enqueue((0, copy));
            }
            else if (!from.Closed) Host.Inbox.Enqueue((from.Id, copy));
        }
    }

    public sealed class LoopbackTransport : ITransport
    {
        private readonly LoopbackNetwork _net;
        internal int Id { get; }
        internal readonly Queue<(int, byte[])> Inbox = new Queue<(int, byte[])>();
        private readonly HashSet<int> _peers = new HashSet<int>();
        /// <summary>Cut both ways (pulled the cable), or only the host's packets to this client lost.</summary>
        public bool Closed, Deaf;

        internal LoopbackTransport(LoopbackNetwork net, int id) { _net = net; Id = id; }

        /// <summary>Peers heard from and not dropped: what a UDP transport would keep an address for.</summary>
        public int PeerCount => _peers.Count;

        /// <summary>A datagram as if it came from <paramref name="peer"/> (on the host, any number: an address nobody joined from).</summary>
        public void Inject(int peer, byte[] data, int length)
        {
            var copy = new byte[length];
            Buffer.BlockCopy(data, 0, copy, 0, length);
            Inbox.Enqueue((peer, copy));
        }

        public bool Receive(out int peer, out byte[] data, out int length)
        {
            peer = -1; data = null; length = 0;
            if (Closed || Inbox.Count == 0) return false;
            var (p, d) = Inbox.Dequeue();
            peer = p; data = d; length = d.Length;
            _peers.Add(p);
            return true;
        }

        public void Send(int peer, byte[] data, int length) { if (!Closed) _net.Deliver(this, peer, data, length); }
        public void Drop(int peer) => _peers.Remove(peer);
        public void Update(double now) { }
        public void Dispose() { Closed = true; }
    }
}
