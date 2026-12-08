using System;
using System.Collections.Generic;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The dev menu's network play-test settings: whether a match routes the local player through simulated links, and how
    /// bad the links are (each way). Off by default.
    /// </summary>
    public sealed class LinkSettings
    {
        public bool On;
        public float LatencyMs = 100f;  // one way
        public float JitterMs = 10f;    // extra delay per message, 0..this
        public float LossPercent = 2f;  // each way

        public float Latency => Math.Max(0f, LatencyMs) / 1000f;
        public float Jitter => Math.Max(0f, JitterMs) / 1000f;
        public float Loss => Math.Clamp(LossPercent / 100f, 0f, 1f);

        /// <summary>For the HUD, so a match played through the link never passes for a local one.</summary>
        public string Label => $"SIM NET {LatencyMs:0} ms +0-{JitterMs:0} · {LossPercent:0.#}% loss";
    }

    /// <summary>
    /// One local player played as a networked client would play (issue #20): the match runs on an authoritative server
    /// <see cref="World"/> where the player's jet is flown by a <see cref="RemotePilot"/>, and the player flies, sees and hears a
    /// client <see cref="NetClient"/>'s world, fed through two <see cref="SimulatedLink"/>s. The client predicts its own jet
    /// and interpolates the others (step 2). The bots live on the server, as they would on a host. Events (kills, hits,
    /// launches) are not in snapshots; they reach the client with the first snapshot at or after their tick, as a reliable
    /// channel would deliver them. A flare-pair event carries its pair, as online: the client flies it on the clock the
    /// dropping jet is drawn on and draws it in the view's Flares, and the event (the sound) lands in the view's Events on
    /// the tick the pair is first drawn (<see cref="NetClient.AddFlares"/>). Map orders the player gives on the client go to
    /// the server at once: they are slow commands and this is a test of flying feel, not of order latency.
    /// </summary>
    public sealed class NetSession
    {
        public readonly World Server;
        public readonly NetClient Client;
        /// <summary>Where the server's jets were; the server hit-tests gun rounds against it (step 3's lag compensation).</summary>
        public readonly PoseHistory History;
        public readonly RemotePilot Remote;
        public readonly int PlayerId;
        public int Tick { get; private set; }

        /// <summary>The client's world: draw, hear and read the HUD from this.</summary>
        public World View => Client.View;

        private readonly SimulatedLink _down, _up;
        private readonly List<(int Tick, SimEvent Event)> _events = new List<(int, SimEvent)>();
        private readonly List<byte[]> _inbox = new List<byte[]>();
        private readonly Dictionary<int, int> _acks = new Dictionary<int, int>();

        /// <param name="server">The match, set up (orders, plans, loadouts, names) and not yet ticked.</param>
        /// <param name="view">A second world from the same <see cref="World.CreateMatch"/> call (same teams, seed, terrain).</param>
        /// <param name="pilot">Flies the player's jet on the client (the player's own pilot).</param>
        public NetSession(World server, World view, int playerId, IPilot pilot, float latency, float jitter, float loss, int seed)
        {
            if (server.Aircraft.Count != view.Aircraft.Count)
                throw new ArgumentException("the client world must come from the same CreateMatch call as the server's");
            Server = server;
            History = new PoseHistory(server);
            server.History = History;
            PlayerId = playerId;
            for (int i = 0; i < server.Aircraft.Count; i++)
            {
                Aircraft s = server.Aircraft[i], v = view.Aircraft[i];
                if (s.Id != v.Id) throw new ArgumentException("the client world's aircraft ids differ from the server's");
                v.Name = s.Name;
                v.IsPlayer = s.IsPlayer;
                v.Order = s.Order;
                if (s.Loadout != null) v.Apply(s.Loadout);
            }
            var me = server.Get(playerId) ?? throw new ArgumentException($"no aircraft {playerId} on the server");
            Remote = new RemotePilot();
            me.Pilot = Remote;
            view.Get(playerId).Pilot = pilot; // not flown by the view (it never ticks); set so the two worlds read alike
            _down = new SimulatedLink(latency, jitter, loss, seed * 2 + 1);
            _up = new SimulatedLink(latency, jitter, loss, seed * 2 + 2);
            Client = new NetClient(view, playerId, pilot, _down, _up);
        }

        /// <summary>Changes how bad both links are from now on (messages already in flight keep their arrival times).</summary>
        public void SetLink(float latency, float jitter, float loss)
        {
            foreach (var l in new[] { _down, _up })
            {
                l.Latency = latency;
                l.Jitter = jitter;
                l.Loss = loss;
            }
        }

        /// <summary>Seconds from the player's input to seeing it in a snapshot, newest (0 until one has come back).</summary>
        public float RoundTrip => Client.RoundTrips.Count > 0 ? Client.RoundTrips[Client.RoundTrips.Count - 1] : 0f;

        /// <summary>
        /// One tick of the whole loop: inputs that have arrived go to the server, which ticks (until the match is over); a
        /// snapshot goes out every <see cref="SimConfig.SnapshotInterval"/> ticks; the client takes in what has arrived, flies
        /// the player's input and sends it. Events the client now has a snapshot for land in <see cref="View"/>'s Events (a
        /// flare pair's when the pair is first drawn).
        /// </summary>
        public void Step()
        {
            const float dt = SimConfig.Dt;
            int start = Tick;
            float now = start * dt;
            bool running = Server.State == MatchState.Running;

            foreach (var v in View.Aircraft) // orders given on the client's map
            {
                var s = Server.Get(v.Id);
                if (s != null && !v.IsPlayer) s.Order = v.Order;
            }

            Remote.Now = start;
            _inbox.Clear();
            Client.Up.Receive(now, _inbox);
            foreach (var data in _inbox)
            {
                var m = InputMessage.FromBytes(data);
                if (m.AircraftId == PlayerId) Remote.Offer(m);
            }
            if (running)
            {
                Server.Tick(dt);
                History.Record();
                foreach (var e in Server.Events)
                {
                    // A flare pair goes to the client with its flares; it holds the pair until a snapshot at or after this tick.
                    if (e.Type == SimEventType.Flares) Client.AddFlares(start + 1, NetClient.ReleasedFlares(Server, e.ActorId), e);
                    else _events.Add((start + 1, e));
                }
                Server.Events.Clear();
            }
            Tick++;
            now = Tick * dt;

            // Every few ticks, and once on the tick the match ends.
            if (running && (Tick % SimConfig.SnapshotInterval == 0 || Server.State != MatchState.Running))
            {
                _acks[PlayerId] = Remote.AppliedTick;
                Client.Down.Send(Snapshot.Capture(Server, Tick, _acks).ToBytes(PlayerId, Server.Get(PlayerId).Team), now);
            }

            Client.Step(now, Tick, dt);

            int n = 0;
            while (n < _events.Count && _events[n].Tick <= Client.SnapshotTick)
            {
                var e = _events[n++].Event;
                View.Events.Add(e);
                // Not in snapshots; the HUD shows it when the player is shot down.
                if (e.Type == SimEventType.Kill && View.Get(e.TargetId) is Aircraft dead) dead.DeathCause = Server.Get(e.TargetId)?.DeathCause;
            }
            _events.RemoveRange(0, n);
        }
    }
}
