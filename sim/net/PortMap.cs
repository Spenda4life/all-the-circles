using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace AllTheCircles.Sim.Net
{
    /// <summary>What the router said to a port mapping request (docs/network.md, "Opening the port by itself").</summary>
    public enum MapResult { Success, Conflict, OnlyPermanent, Other }

    /// <summary>
    /// A router that opens ports on request (UPnP IGD). The game's is Godot's <c>Upnp</c>/<c>UpnpDevice</c>
    /// (game/UpnpGateway.cs); tests use a fake. Every call may block for seconds, so only <see cref="PortMapper"/>'s thread
    /// makes them.
    /// </summary>
    public interface IPortGateway
    {
        /// <summary>Finds the router; false when none answers within the timeout.</summary>
        bool Discover(int timeoutMs);
        /// <summary>Maps UDP <paramref name="port"/> on the router to the same port on this PC. Lease 0 is permanent.</summary>
        MapResult Map(int port, int leaseSeconds, out int code);
        void Unmap(int port);
        /// <summary>The router's own internet address, or empty.</summary>
        string ExternalAddress();
        /// <summary>
        /// The router said its own internet side is not a public address (it hid it, or it is private): it sits behind
        /// another router, so opening its port alone doesn't reach the internet.
        /// </summary>
        bool BehindAnotherRouter { get; }
    }

    /// <summary>
    /// One hosting's port mapping, engine-free so the tests can run it: find the router, open UDP <see cref="Port"/> with a
    /// short lease, read the public address, renew at half the lease, close it on <see cref="Stop"/>. Only the one port, and
    /// only while hosting (the owner's call, docs/decisions.md 2026-12-10).
    /// </summary>
    public sealed class PortMapSession
    {
        public enum State { Working, Opened, OpenedNoAddress, DoubleNat, SharedAddress, Conflict, Refused, NoRouter, Closed }

        /// <summary>Ten minutes: short, so a crash leaves the port open for minutes, not forever. Renewed at half.</summary>
        public const int LeaseSeconds = 600;
        public const int DiscoverMs = 3000;

        public readonly int Port;
        private readonly IPortGateway _gw;
        public State Status { get; private set; } = State.Working;
        public string Address { get; private set; } = "";
        public int Code { get; private set; }
        /// <summary>The lease actually held: <see cref="LeaseSeconds"/>, or 0 on a router that only keeps permanent ones.</summary>
        public int Lease { get; private set; }
        private bool _mapped;
        private double _renewAt = double.MaxValue;

        public PortMapSession(IPortGateway gw, int port) { _gw = gw; Port = port; }

        public bool Mapped => _mapped;

        public void Start(double now)
        {
            if (!_gw.Discover(DiscoverMs)) { Status = State.NoRouter; return; }
            Lease = LeaseSeconds;
            var r = _gw.Map(Port, Lease, out int code);
            if (r == MapResult.OnlyPermanent) { Lease = 0; r = _gw.Map(Port, 0, out code); }
            Code = code;
            if (r == MapResult.Conflict) { Status = State.Conflict; return; }
            if (r != MapResult.Success) { Status = State.Refused; return; }
            _mapped = true;
            if (Lease > 0) _renewAt = now + Lease / 2.0;
            string ext = _gw.ExternalAddress() ?? "";
            bool parsed = IPAddress.TryParse(ext.Trim(), out var ip) && ip.AddressFamily == AddressFamily.InterNetwork;
            if (parsed) Address = ip.ToString();
            if (parsed && IsShared(ip)) { Status = State.SharedAddress; return; }
            if (_gw.BehindAnotherRouter || (parsed && IsPrivate(ip))) { Status = State.DoubleNat; return; }
            Status = parsed ? State.Opened : State.OpenedNoAddress;
        }

        /// <summary>The provider's shared address space (carrier-grade NAT, 100.64/10): no port on the home side reaches it.</summary>
        public static bool IsShared(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return b[0] == 100 && b[1] >= 64 && b[1] < 128;
        }

        /// <summary>Renews the lease when it's half gone. A failed renewal leaves the old one to run out; the next try is at the same pace.</summary>
        public void Tick(double now)
        {
            if (!_mapped || Lease == 0 || now < _renewAt) return;
            _gw.Map(Port, Lease, out _);
            _renewAt = now + Lease / 2.0;
        }

        /// <summary>Closes the port if this session opened it. Best effort: a router that doesn't answer lets the lease run out.</summary>
        public void Stop()
        {
            if (_mapped) _gw.Unmap(Port);
            _mapped = false;
            Status = State.Closed;
        }

        /// <summary>A home-network address: the router that gave it as its internet side is behind another router.</summary>
        public static bool IsPrivate(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return b[0] == 10 || b[0] == 127 || b[0] == 0
                || (b[0] == 172 && b[1] >= 16 && b[1] < 32)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254);
        }

        /// <summary>The host lobby's internet line for a state (rich text as the HUD draws it).</summary>
        public static string Text(State s, string address, int port)
        {
            string at = port == NetConfig.DefaultPort ? address : $"{address}:{port}";
            switch (s)
            {
                case State.Working: return $"Asking your router to open UDP port {port}…";
                case State.Opened: return $"Port {port} is open. Friends on the internet type <b>{at}</b>";
                case State.OpenedNoAddress: return $"Port {port} is open, but the router didn't say your public address: look it up (search \"what is my IP\") and give it to friends{(port == NetConfig.DefaultPort ? "" : $" with :{port}")}.";
                case State.DoubleNat: return $"Your router opened port {port}, but it sits behind another router (often the provider's modem). On that one, forward UDP port {port} to this router too (or put one of the two in bridge or access-point mode), then give friends your public address (search \"what is my IP\").";
                case State.SharedAddress: return $"Your router opened the port, but your provider shares one internet address between customers ({address}), so no port forward can reach you. A tool that puts everyone on one network (a VPN such as Tailscale or ZeroTier) works, or ask the provider for a public address.";
                case State.Conflict: return $"Another device on your network already has UDP port {port} open on the router. Host from that one, or forward the port to this PC by hand.";
                case State.Refused: return $"Your router said no (UPnP may be off in its settings). Forward UDP port {port} to this PC by hand, or turn UPnP on.";
                case State.NoRouter: return $"No router answered (UPnP is off, or this network doesn't offer it). Forward UDP port {port} to this PC by hand.";
                default: return $"Port {port} closed.";
            }
        }
    }

    /// <summary>
    /// Runs port mapping on one background thread for the life of the game, commands in order, so a stop's unmap always
    /// reaches the router before the next hosting's map (a re-host can't close its own new port). Nothing on the frame
    /// loop waits on it; the frame loop reads <see cref="Status"/>.
    /// </summary>
    public sealed class PortMapper : IDisposable
    {
        private readonly IPortGateway _gw;
        private readonly Func<double> _clock;
        private readonly Queue<(bool start, int port, int id)> _commands = new Queue<(bool, int, int)>();
        private readonly object _lock = new object();
        private readonly ManualResetEventSlim _idle = new ManualResetEventSlim(true);
        private Thread _thread;
        private PortMapSession _session;
        private int _issued;
        private bool _disposed;
        private volatile Snapshot _status = new Snapshot(0, PortMapSession.State.Closed, "", 0, 0);

        /// <summary>The current session's state; <see cref="Snapshot.Id"/> names the <see cref="Start"/> it answers.</summary>
        public sealed record Snapshot(int Id, PortMapSession.State State, string Address, int Port, int Lease);

        public PortMapper(IPortGateway gw, Func<double> clock = null)
        {
            _gw = gw;
            _clock = clock ?? (() => Environment.TickCount64 / 1000.0);
        }

        public Snapshot Status => _status;

        /// <summary>Open <paramref name="port"/> (closing any port held first). Returns the id the status will carry.</summary>
        public int Start(int port)
        {
            lock (_lock)
            {
                _issued++;
                _status = new Snapshot(_issued, PortMapSession.State.Working, "", port, 0);
                Enqueue((true, port, _issued));
                return _issued;
            }
        }

        public void Stop()
        {
            lock (_lock)
            {
                _issued++;
                _status = new Snapshot(_issued, PortMapSession.State.Closed, "", _status.Port, 0);
                Enqueue((false, 0, _issued));
            }
        }

        /// <summary>Waits up to <paramref name="ms"/> for the queue to finish (used on quit so the unmap reaches the router).</summary>
        public bool WaitIdle(int ms) => _idle.Wait(ms);

        private void Enqueue((bool, int, int) c)
        {
            _commands.Enqueue(c);
            _idle.Reset();
            Monitor.Pulse(_lock);
            if (_thread == null)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "PortMapper" };
                _thread.Start();
            }
        }

        private void Run()
        {
            while (true)
            {
                (bool start, int port, int id) c = default;
                bool command;
                lock (_lock)
                {
                    while (_commands.Count == 0 && !_disposed)
                    {
                        _idle.Set();
                        // While a lease is held, wake once a second to renew it.
                        bool renewing = _session != null && _session.Mapped && _session.Lease > 0;
                        Monitor.Wait(_lock, renewing ? 1000 : Timeout.Infinite);
                        if (renewing && _commands.Count == 0) break;
                    }
                    if (_commands.Count == 0 && _disposed) { _idle.Set(); return; }
                    command = _commands.TryDequeue(out c);
                }
                try
                {
                    if (!command) { _session?.Tick(_clock()); continue; }
                    _session?.Stop();
                    _session = null;
                    if (!c.start) continue;
                    var s = new PortMapSession(_gw, c.port);
                    _session = s;
                    s.Start(_clock());
                    Publish(c.id, s);
                }
                catch (Exception)
                {
                    // A gateway that throws is a router that said no; the game behaves as without one.
                    if (command && c.start) Publish(c.id, null, c.port);
                }
            }
        }

        private void Publish(int id, PortMapSession s, int port = 0)
        {
            lock (_lock)
            {
                if (id != _issued) return; // superseded by a later Start or Stop: its result never labels the new lobby
                _status = s == null
                    ? new Snapshot(id, PortMapSession.State.Refused, "", port, 0)
                    : new Snapshot(id, s.Status, s.Address, s.Port, s.Lease);
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed) return;
                _disposed = true;
                Monitor.Pulse(_lock);
            }
        }
    }
}
