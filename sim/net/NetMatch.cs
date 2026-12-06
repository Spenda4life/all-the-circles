using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The server's stand-in for a pilot on the far end of a link: it flies the newest input that has arrived, holds it while
    /// nothing new comes, and ignores inputs older than one it already used (they were overtaken in transit).
    /// </summary>
    public sealed class RemotePilot : IPilot
    {
        public int AppliedTick { get; private set; } = -1;
        private InputMessage _latest;
        private bool _have;
        private int _shotsFired;

        /// <summary>Hands the pilot an input that just arrived. Returns false if it was stale and dropped.</summary>
        public bool Offer(InputMessage m)
        {
            if (_have && m.Tick <= _latest.Tick) return false;
            _latest = m;
            _have = true;
            return true;
        }

        public void Think(World w, Aircraft self, float dt, ref ControlInput input)
        {
            if (!_have) { input = new ControlInput(); return; }
            input = _latest.Input;
            input.FireMissile = _latest.MissileShots > _shotsFired;
            if (input.FireMissile) _shotsFired = _latest.MissileShots;
            AppliedTick = _latest.Tick;
        }
    }

    /// <summary>
    /// A client: its own <see cref="World"/>, overwritten by each newer snapshot that arrives and never stepped, with a pilot
    /// (a bot here) flying one jet from what that world shows. No prediction or interpolation yet: the client sees the server
    /// as it was one trip ago.
    /// </summary>
    public sealed class NetClient
    {
        public readonly World View;
        public readonly int AircraftId;
        public readonly IPilot Pilot;
        public readonly SimulatedLink Down, Up;
        public int SnapshotTick { get; private set; } = -1;
        public float SnapshotTime { get; private set; }
        public int Snapshots { get; private set; }
        public int StaleSnapshots { get; private set; }

        /// <summary>Seconds from sending an input to seeing a snapshot that includes it.</summary>
        public readonly List<float> RoundTrips = new List<float>();

        private int _shots, _ack = -1;
        private readonly List<byte[]> _inbox = new List<byte[]>();

        public NetClient(World view, int aircraftId, IPilot pilot, SimulatedLink down, SimulatedLink up)
        {
            View = view;
            AircraftId = aircraftId;
            Pilot = pilot;
            Down = down;
            Up = up;
        }

        /// <summary>Takes in what has arrived by <paramref name="now"/>, then flies one tick and sends the input.</summary>
        public void Step(float now, int tick, float dt)
        {
            _inbox.Clear();
            Down.Receive(now, _inbox);
            Snapshot newest = null;
            foreach (var data in _inbox)
            {
                var s = Snapshot.FromBytes(data);
                if (s.Tick <= SnapshotTick || (newest != null && s.Tick <= newest.Tick)) { StaleSnapshots++; continue; }
                newest = s;
            }
            if (newest != null)
            {
                newest.ApplyTo(View);
                SnapshotTick = newest.Tick;
                SnapshotTime = newest.Time;
                Snapshots++;
                foreach (var a in newest.Aircraft)
                    if (a.Id == AircraftId && a.AckInputTick > _ack)
                    {
                        _ack = a.AckInputTick;
                        RoundTrips.Add(now - _ack * dt);
                    }
            }

            var me = View.Get(AircraftId);
            if (me == null || !me.Alive || View.State != MatchState.Running) return;
            var input = me.Input;
            input.FireMissile = false;
            Pilot.Think(View, me, dt, ref input);
            me.Input = input;
            if (input.FireMissile) _shots++;
            Up.Send(new InputMessage { Tick = tick, AircraftId = AircraftId, Input = input, MissileShots = _shots }.ToBytes(), now);
        }
    }

    /// <summary>
    /// A whole match played through simulated links: an authoritative server <see cref="World"/> and one client per jet, each
    /// with a bot flying from its own delayed copy of the world. Measures how far each client's picture is from the truth and
    /// how long inputs take to arrive. Engine-free, so it runs headless (tools/NetTest).
    /// </summary>
    public sealed class NetMatch
    {
        public readonly World Server;
        public readonly List<NetClient> Clients = new List<NetClient>();
        public readonly Dictionary<int, RemotePilot> Remote = new Dictionary<int, RemotePilot>();
        public int Tick { get; private set; }

        /// <summary>Seconds from a client making an input to the server flying it, one sample per input used.</summary>
        public readonly List<float> InputDelays = new List<float>();
        /// <summary>Client view vs server truth, metres, one sample per client, jet and tick: as received, and dead-reckoned.</summary>
        public readonly List<float> PositionError = new List<float>();
        public readonly List<float> ExtrapolatedError = new List<float>();
        public int GunKills, MissileKills, Crashes;
        public readonly List<string> CrashCauses = new List<string>();

        private readonly Dictionary<int, int> _acks = new Dictionary<int, int>(), _before = new Dictionary<int, int>();
        private readonly List<byte[]> _inbox = new List<byte[]>();

        public NetMatch(int teamSize, int seed, float latency, float jitter, float loss, Flight.Terrain terrain = null)
        {
            var types = new AircraftType[teamSize];
            Server = World.CreateMatch(types, types, seed, terrain);
            foreach (var a in Server.Aircraft)
            {
                var pilot = new RemotePilot();
                a.Pilot = pilot;
                Remote[a.Id] = pilot;
                var view = World.CreateMatch(types, types, seed, terrain); // same seed: same ids and spawn points
                int linkSeed = seed * 131 + a.Id * 2;
                Clients.Add(new NetClient(view, a.Id, new BotBrain(seed * 31 + a.Id),
                    new SimulatedLink(latency, jitter, loss, linkSeed), new SimulatedLink(latency, jitter, loss, linkSeed + 1)));
            }
        }

        public bool Running => Server.State == MatchState.Running;

        public void Step()
        {
            const float dt = SimConfig.Dt;
            // The network runs on the tick count, not World.Time: a float summed tick by tick drifts by tenths of a second
            // over a match, which would swamp the delays measured here.
            int start = Tick;
            float now = start * dt;

            // 1. Inputs that have arrived go to the server's remote pilots, then the server ticks.
            foreach (var c in Clients)
            {
                _inbox.Clear();
                c.Up.Receive(now, _inbox);
                foreach (var data in _inbox)
                {
                    var m = InputMessage.FromBytes(data);
                    if (Remote.TryGetValue(m.AircraftId, out var p)) p.Offer(m);
                }
            }
            foreach (var kv in Remote) _before[kv.Key] = kv.Value.AppliedTick;
            Server.Tick(dt);
            Tick++;
            foreach (var kv in Remote)
                if (kv.Value.AppliedTick > _before[kv.Key]) InputDelays.Add((start - kv.Value.AppliedTick) * dt); // flies the step from `start`
            foreach (var e in Server.Events)
                if (e.Type == SimEventType.Kill)
                {
                    if (e.ActorId < 0) { Crashes++; CrashCauses.Add($"{e.Text} at {Tick * dt:0} s"); }
                    else if (e.Text != null && e.Text.EndsWith("guns")) GunKills++;
                    else MissileKills++;
                }
            Server.Events.Clear();
            now = Tick * dt;

            // 2. Snapshots out, every few ticks and on the last one.
            if (Tick % SimConfig.SnapshotInterval == 0 || !Running)
            {
                foreach (var kv in Remote) _acks[kv.Key] = kv.Value.AppliedTick;
                byte[] data = Snapshot.Capture(Server, Tick, _acks).ToBytes();
                foreach (var c in Clients) c.Down.Send(data, now);
            }

            // 3. Clients take in what has arrived, fly, and send input. Then measure their picture against the truth.
            foreach (var c in Clients)
            {
                c.Step(now, Tick, dt);
                if (c.SnapshotTick < 0) continue;
                float age = (Tick - c.SnapshotTick) * dt;
                foreach (var truth in Server.Aircraft)
                {
                    if (!truth.Alive) continue;
                    var seen = c.View.Get(truth.Id);
                    PositionError.Add(Vector3.Distance(seen.Position, truth.Position));
                    ExtrapolatedError.Add(Vector3.Distance(seen.Position + seen.Velocity * age, truth.Position));
                }
            }
        }

        public void Run()
        {
            while (Running) Step();
        }
    }
}
