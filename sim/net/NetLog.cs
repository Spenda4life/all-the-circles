using System;
using System.Collections.Generic;
using System.Globalization;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// Net logs (issue #94): what the network did in a play-test, one plain-text line at a time, for the issue the owner
    /// opens afterwards. The host writes one beside each match's replay and each client one per session. This class only
    /// makes the lines; the game writes them to files (game/PlaytestRecorder.cs), so the tests read exactly what a file holds.
    /// </summary>
    public static class NetLog
    {
        /// <summary>The first lines of every log: which build, protocol and tuning made it, and when (UTC).</summary>
        public static IEnumerable<string> Header(string role, DateTime utc)
        {
            yield return $"# All the Circles net log, {role}";
            yield return $"# build {BuildInfo.Commit}, protocol {NetConfig.ProtocolVersion}, tuning fingerprint {Replay.TuningFingerprint():x16}";
            yield return $"# started {utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} UTC";
        }

        internal static string F(double v, string format) => v.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The host's log: the match start, then once a second a line per remote player with what the host can measure of them,
    /// and a line for the host as a whole; and a line, with its tick, for each join, drop, return, bot takeover and change of
    /// the shared tuning. Round trip and corrections are measured on each client: those are in the clients' logs.
    /// </summary>
    public sealed class HostNetLog
    {
        private readonly OnlineHost _host;
        private readonly List<string> _lines = new List<string>();
        private readonly List<OnlineHost.PeerStatus> _peers = new List<OnlineHost.PeerStatus>();
        private readonly Dictionary<int, (int Inputs, int StoodIn, int LeftOut)> _last = new Dictionary<int, (int, int, int)>();
        private double _next = double.NegativeInfinity;
        private int _lastDropped, _lastFaults;
        private ReplayRecorder _recorder;
        private bool _toldStop;

        public HostNetLog(OnlineHost host, DateTime utc)
        {
            _host = host;
            _lines.AddRange(NetLog.Header("host", utc));
            _lastDropped = host.Dropped;
            _lastFaults = host.Faults;
        }

        /// <summary>The match began: its start, and the recording to watch for a tuning change.</summary>
        public void Begin(MatchStart s, ReplayRecorder recorder)
        {
            _recorder = recorder;
            _toldStop = false;
            var people = new List<string>();
            foreach (var h in s.Humans) people.Add($"{h.Name} (player {h.PlayerId}) seat {h.Slot}, {AircraftDefs.Get(h.Jet).Name}, {h.Outer}/{h.Inner}");
            _lines.Add($"tick 0: match {s.MatchId}, seed {s.Seed}, {s.TeamSize}v{s.TeamSize}, plans {s.Plan[0]}/{s.Plan[1]}; " +
                       (people.Count > 0 ? string.Join("; ", people) : "no people"));
            _lines.Add("tick 0: shared tuning " + (string.IsNullOrEmpty(s.Tuning) ? "(all defaults)" : s.Tuning.TrimEnd('\n').Replace('\n', ';')));
        }

        /// <summary>A line of its own, at <paramref name="tick"/>.</summary>
        public void Event(int tick, string text) => _lines.Add($"tick {tick}: {text}");

        /// <summary>
        /// Call every frame with the clock and the match's tick: takes the host's events as they happen, and once a second
        /// writes the figures.
        /// </summary>
        public void Sample(double now, int tick)
        {
            foreach (var e in _host.LogEvents) Event(tick, e);
            _host.LogEvents.Clear();
            if (_recorder != null && _recorder.StoppedByTuning && !_toldStop)
            {
                _toldStop = true;
                Event(tick, $"shared tuning changed: the replay ends at tick {_recorder.Replay.Ticks}, the last flown with the old values");
            }
            if (now < _next) return;
            _next = double.IsNegativeInfinity(_next) ? now + 1.0 : Math.Max(_next + 1.0, now - 0.5);

            _host.PeerStatuses(_peers);
            foreach (var p in _peers)
            {
                _last.TryGetValue(p.PlayerId, out var was);
                int stood = Delta(p.StoodIn, was.StoodIn);
                _lines.Add($"tick {tick}: peer {p.PlayerId} {p.Name} seat {p.Seat}: heard {NetLog.F(p.SecondsSinceHeard, "0.00")} s ago, " +
                           $"inputs {Delta(p.InputsTaken, was.Inputs)}/s, delay {p.Delay} ticks, stood in {stood}/s, " +
                           $"snapshot {p.LastSnapshotBytes} B (max {p.MaxSnapshotBytes}), left out {Delta(p.LeftOut, was.LeftOut)}/s");
                _last[p.PlayerId] = (p.InputsTaken, p.StoodIn, p.LeftOut);
            }
            _lines.Add($"tick {tick}: host: {_peers.Count} remote, dropped {_host.Dropped - _lastDropped}/s ({_host.Dropped} in all), " +
                       $"faults {_host.Faults - _lastFaults}/s ({_host.Faults} in all), snapshot mean {NetLog.F(_host.MeanPacketBytes, "0")} B, max {_host.MaxPacketBytes} B");
            _lastDropped = _host.Dropped;
            _lastFaults = _host.Faults;
        }

        /// <summary>Since the last line. A player who came back is a new peer and a new pilot, counting from zero again.</summary>
        private static int Delta(int now, int was) => now >= was ? now - was : now;

        /// <summary>The lines made since the last call, for the file.</summary>
        public List<string> Take()
        {
            var taken = new List<string>(_lines);
            _lines.Clear();
            return taken;
        }
    }

    /// <summary>
    /// A client's log: once a second what --netstats prints (state, round trip, corrections, snapshot sizes and counts,
    /// dropped and broken packets), and a line each time the connection to the host goes or comes back. This is where "it
    /// felt laggy" shows.
    /// </summary>
    public sealed class ClientNetLog
    {
        private readonly OnlineClient _client;
        private readonly List<string> _lines = new List<string>();
        private double _next = double.NegativeInfinity;
        private OnlineClient.Status _state;
        private int _lastSnapshots, _lastDropped, _lastFaults;

        public ClientNetLog(OnlineClient client, DateTime utc)
        {
            _client = client;
            _lines.AddRange(NetLog.Header("client", utc));
            _state = client.State;
        }

        private string At(double now) => $"t {NetLog.F(now, "0.0")} s" + (_client.World != null ? $", match {NetLog.F(_client.World.Time, "0.0")} s" : "");

        /// <summary>Call every frame with the clock.</summary>
        public void Sample(double now)
        {
            var c = _client;
            if (c.State != _state)
            {
                string why = c.State == OnlineClient.Status.Reconnecting ? "the host went quiet: reconnecting"
                           : _state == OnlineClient.Status.Reconnecting && c.State == OnlineClient.Status.InMatch ? "reconnected"
                           : c.State == OnlineClient.Status.Closed ? "closed: " + c.CloseReason
                           : "now " + c.State;
                _lines.Add($"{At(now)}: {why}");
                _state = c.State;
            }
            if (now < _next) return;
            _next = double.IsNegativeInfinity(_next) ? now + 1.0 : Math.Max(_next + 1.0, now - 0.5);
            _lines.Add($"{At(now)}: {c.State}, round trip {NetLog.F(c.RoundTrip * 1000f, "0")} ms, correction {NetLog.F(c.LastCorrection, "0.00")} m " +
                       $"(max {NetLog.F(c.MaxCorrection, "0.00")}), snapshot {c.LastSnapshotBytes} B (mean {NetLog.F(c.MeanSnapshotBytes, "0")}, max {c.MaxSnapshotBytes}), " +
                       $"snapshots {c.Snapshots - _lastSnapshots}/s ({c.Snapshots} in all), dropped {c.Dropped - _lastDropped}/s, faults {c.Faults - _lastFaults}/s");
            _lastSnapshots = c.Snapshots;
            _lastDropped = c.Dropped;
            _lastFaults = c.Faults;
        }

        /// <summary>The lines made since the last call, for the file.</summary>
        public List<string> Take()
        {
            var taken = new List<string>(_lines);
            _lines.Clear();
            return taken;
        }
    }
}
