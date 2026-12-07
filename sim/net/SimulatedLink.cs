using System;
using System.Collections.Generic;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// One direction of a connection as a <see cref="NetClient"/> sees it: a simulated link in tests and the dev menu's
    /// network test, or a real UDP connection online (<see cref="OnlineClient"/>). Times are on the caller's tick clock.
    /// </summary>
    public interface INetLink
    {
        void Send(byte[] data, float now);
        /// <summary>Moves every message that has arrived by <paramref name="now"/> into <paramref name="into"/>, earliest first.</summary>
        void Receive(float now, List<byte[]> into);
        long BytesSent { get; }
    }

    /// <summary>
    /// One direction of a network connection, simulated: each message arrives after <see cref="Latency"/> plus a random
    /// 0..<see cref="Jitter"/>, or never, with probability <see cref="Loss"/>. Like UDP, jitter can reorder messages; the
    /// receiver sorts that out. Seeded, so a run repeats.
    /// </summary>
    public sealed class SimulatedLink : INetLink
    {
        public float Latency; // s, one way
        public float Jitter;  // s, extra delay drawn uniformly per message
        public float Loss;    // 0..1

        public int Sent, Dropped, Delivered;
        public long BytesSent { get; private set; }

        private readonly SimRandom _rng;
        private readonly List<(float Arrive, long Order, byte[] Data)> _inFlight = new List<(float, long, byte[])>();
        private long _order;

        public SimulatedLink(float latency, float jitter, float loss, int seed)
        {
            Latency = latency;
            Jitter = jitter;
            Loss = loss;
            _rng = new SimRandom(seed);
        }

        public int InFlight => _inFlight.Count;

        public void Send(byte[] data, float now)
        {
            Sent++;
            BytesSent += data.Length;
            if (_rng.Chance(Loss)) { Dropped++; return; }
            _inFlight.Add((now + Latency + Jitter * _rng.Value(), _order++, data));
        }

        /// <summary>Moves every message that has arrived by <paramref name="now"/> into <paramref name="into"/>, earliest first.</summary>
        public void Receive(float now, List<byte[]> into)
        {
            _inFlight.Sort((a, b) => a.Arrive != b.Arrive ? a.Arrive.CompareTo(b.Arrive) : a.Order.CompareTo(b.Order));
            int n = 0;
            while (n < _inFlight.Count && _inFlight[n].Arrive <= now) into.Add(_inFlight[n++].Data);
            _inFlight.RemoveRange(0, n);
            Delivered += n;
        }
    }
}
