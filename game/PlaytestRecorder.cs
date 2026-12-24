using System;
using System.Collections.Generic;
using System.IO;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Play-test evidence (issue #94): every offline match and every match this copy hosts is recorded (sim/Replay.cs) and
    /// written to user://replays/ when it ends, is left, or the game quits; the host also writes a net log beside it, and an
    /// online client writes one of its own to user://netlogs/ (sim/net/NetLog.cs makes the lines). The newest 20 of each are
    /// kept. Attaching them to an issue is how a play-test problem gets reported (README). Off with the dev menu's Network
    /// test switch or --norecord. Recording reads the world and changes nothing in it.
    /// </summary>
    public sealed class PlaytestRecorder
    {
        public const string ReplayDir = "user://replays", ClientLogDir = "user://netlogs";
        public const int Keep = 20;

        /// <summary>The dev menu's switch (a local value: never sent to other players) and --norecord.</summary>
        public static bool Enabled = true;

        private ReplayRecorder _recorder;
        private IReadOnlyList<SessionRecord> _session; // the host's seat changes for this match (null offline)
        private string _name; // the match's file name, without the extension
        private World _world;
        private HostNetLog _hostLog;
        private StreamWriter _hostFile;
        private ClientNetLog _clientLog;
        private StreamWriter _clientFile;

        /// <summary>The replay this copy wrote last (the debrief's source after a match, issue #137), or null.</summary>
        public byte[] LastBytes { get; private set; }

        /// <summary>A host's match is being logged (it takes the host's join and drop lines).</summary>
        public bool LogsHost => _hostLog != null;

        private static string Dir(string user)
        {
            string dir = ProjectSettings.GlobalizePath(user);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static string Stamp(DateTime utc) => utc.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>A match starts (offline, or on this host with <paramref name="host"/>): the last one is written, this one recorded.</summary>
        public void BeginMatch(MatchStart start, World world, OnlineHost host)
        {
            EndMatch();
            LastBytes = null; // a debrief after this match is of this match or none
            if (!Enabled) return;
            var utc = DateTime.UtcNow;
            _name = $"{Stamp(utc)}-{start.SizeName.Replace(' ', '-')}";
            _world = world;
            _recorder = new ReplayRecorder(start, world);
            _session = host?.SessionEvents; // the host's list for this match: the next match gets a new one
            if (host == null) return;
            try
            {
                _hostFile = new StreamWriter(Path.Combine(Dir(ReplayDir), _name + ".netlog.txt")) { AutoFlush = true };
                _hostLog = new HostNetLog(host, utc);
                _hostLog.Begin(start, _recorder);
            }
            catch (Exception e) { Warn("Could not start the net log: " + e.Message); _hostFile = null; _hostLog = null; }
        }

        /// <summary>After each tick of the world this copy runs, before its events are cleared.</summary>
        public void AfterTick() => _recorder?.Capture();

        /// <summary>Every frame: the net logs sample and write.</summary>
        public void Poll(double now)
        {
            if (_hostLog != null) { _hostLog.Sample(now, _world?.Ticks ?? 0); Write(_hostFile, _hostLog.Take()); }
            if (_clientLog != null) { _clientLog.Sample(now); Write(_clientFile, _clientLog.Take()); }
        }

        /// <summary>The match ended, was left, or the game is closing: write the replay and close the host's log. Once.</summary>
        public void EndMatch()
        {
            if (_recorder == null) return;
            try
            {
                if (_hostLog != null)
                {
                    _hostLog.Event(_world?.Ticks ?? 0, $"match ended; the replay holds {_recorder.Replay.Ticks} ticks");
                    Write(_hostFile, _hostLog.Take());
                }
                LastBytes = _recorder.Finish(_session).ToBytes();
                File.WriteAllBytes(Path.Combine(Dir(ReplayDir), _name + ".atcr"), LastBytes);
                Prune(Dir(ReplayDir), "*.atcr", ".netlog.txt");
            }
            catch (Exception e) { Warn("Could not save the replay: " + e.Message); }
            _hostFile?.Dispose();
            _hostFile = null;
            _hostLog = null;
            _recorder = null;
            _session = null;
            _world = null;
        }

        /// <summary>The newest replay in <see cref="ReplayDir"/> (the menu's "Debrief last match"), or null when there is none.</summary>
        public static string Newest()
        {
            try
            {
                string dir = ProjectSettings.GlobalizePath(ReplayDir);
                if (!Directory.Exists(dir)) return null;
                string best = null;
                foreach (var f in Directory.GetFiles(dir, "*.atcr"))
                    if (best == null || string.CompareOrdinal(Path.GetFileName(f), Path.GetFileName(best)) > 0) best = f; // names start with the UTC time
                return best;
            }
            catch (Exception) { return null; }
        }

        /// <summary>This copy joined a host: its own log, for the session.</summary>
        public void BeginClient(OnlineClient client)
        {
            EndClient();
            if (!Enabled) return;
            var utc = DateTime.UtcNow;
            try
            {
                string dir = Dir(ClientLogDir);
                _clientFile = new StreamWriter(Path.Combine(dir, $"{Stamp(utc)}-client.netlog.txt")) { AutoFlush = true };
                _clientLog = new ClientNetLog(client, utc);
                Write(_clientFile, _clientLog.Take());
                Prune(dir, "*-client.netlog.txt", null);
            }
            catch (Exception e) { Warn("Could not start the net log: " + e.Message); _clientFile = null; _clientLog = null; }
        }

        public void EndClient()
        {
            if (_clientLog != null) Write(_clientFile, _clientLog.Take());
            _clientFile?.Dispose();
            _clientFile = null;
            _clientLog = null;
        }

        private static void Write(StreamWriter file, List<string> lines)
        {
            if (file == null) return;
            try { foreach (var l in lines) file.WriteLine(l); }
            catch (Exception e) { Warn("Could not write the net log: " + e.Message); }
        }

        /// <summary>Keeps the newest <see cref="Keep"/> files matching <paramref name="pattern"/>, and each one's companion log.</summary>
        private static void Prune(string dir, string pattern, string companion)
        {
            var files = new List<string>(Directory.GetFiles(dir, pattern));
            files.Sort(string.CompareOrdinal); // the names start with the UTC time
            for (int i = 0; i < files.Count - Keep; i++)
            {
                File.Delete(files[i]);
                if (companion != null)
                {
                    string log = Path.Combine(dir, Path.GetFileNameWithoutExtension(files[i]) + companion);
                    if (File.Exists(log)) File.Delete(log);
                }
            }
        }

        private static void Warn(string text) => GD.PushWarning(text);
    }
}
