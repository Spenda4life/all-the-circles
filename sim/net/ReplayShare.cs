using System;
using System.Collections.Generic;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The host's replay sent to a client after the match, so everyone in an online session can open the debrief (issue #139,
    /// docs/network.md, "The debrief online"). The client pulls: it asks for numbered chunks, a window at a time, and asks
    /// again for the ones that don't come; the host answers from a per-peer queue at a bounded rate, so a client that never
    /// asks costs it nothing. Every chunk carries the file's size and hash, so the client knows the whole from the first one
    /// it gets and checks it at the end.
    /// <para>
    /// Wire: <c>ReplayAsk</c> (client to host) is the match id, a count (at most <see cref="NetConfig.ReplayWindow"/>) and that
    /// many chunk numbers (16 bits). <c>ReplayData</c> (host to client) is the match id and a status: <see cref="Ready"/>
    /// then the file's size (32 bits), its <see cref="Hash"/> (64 bits), the chunk number (16 bits) and the chunk's bytes
    /// (exactly <see cref="NetConfig.ReplayChunkBytes"/>, the last one the rest); <see cref="NotYet"/> or <see cref="None"/>
    /// alone.
    /// </para>
    /// </summary>
    public static class ReplayShare
    {
        /// <summary><c>ReplayData</c> statuses: a chunk follows; the match is still on; the host has no recording of it.</summary>
        public const int Ready = 0, NotYet = 1, None = 2;

        /// <summary>Bytes of a <c>ReplayData</c> packet before a chunk's bytes.</summary>
        public const int DataHeader = 1 + 1 + 1 + 4 + 8 + 2;

        /// <summary>FNV-1a, 64-bit, over the file's bytes.</summary>
        public static ulong Hash(byte[] data)
        {
            ulong h = 14695981039346656037UL;
            foreach (byte b in data) { h ^= b; h *= 1099511628211UL; }
            return h;
        }

        public static int ChunkCount(int size) => (size + NetConfig.ReplayChunkBytes - 1) / NetConfig.ReplayChunkBytes;

        /// <summary>Bytes in chunk <paramref name="index"/> of a file of <paramref name="size"/> bytes.</summary>
        public static int ChunkLength(int size, int index) => Math.Min(NetConfig.ReplayChunkBytes, size - index * NetConfig.ReplayChunkBytes);

        public static void WriteAsk(ByteWriter w, int matchId, IReadOnlyList<int> indices)
        {
            w.U8((int)PacketType.ReplayAsk);
            w.U8(matchId);
            w.U8(indices.Count);
            foreach (int i in indices) w.U16(i);
        }

        public static void WriteStatus(ByteWriter w, int matchId, int status)
        {
            w.U8((int)PacketType.ReplayData);
            w.U8(matchId);
            w.U8(status);
        }

        public static void WriteChunk(ByteWriter w, int matchId, byte[] file, ulong hash, int index)
        {
            WriteStatus(w, matchId, Ready);
            w.U32((uint)file.Length);
            w.U64(hash);
            w.U16(index);
            w.Raw(file.AsSpan(index * NetConfig.ReplayChunkBytes, ChunkLength(file.Length, index)).ToArray());
        }
    }

    /// <summary>A client's download of the host's replay (<see cref="OnlineClient.FetchReplay"/>). Engine-free.</summary>
    public sealed class ReplayDownload
    {
        public enum Status { Waiting, Fetching, Done, Failed }

        public readonly int MatchId;
        public Status State { get; private set; } = Status.Waiting;
        /// <summary>The host said the match isn't over yet (it keeps being asked).</summary>
        public bool HostNotReady { get; private set; }
        /// <summary>The whole file, once <see cref="Status.Done"/> (its hash matched).</summary>
        public byte[] Bytes { get; private set; }
        public string Error { get; private set; }
        public int Size { get; private set; }
        public int Received { get; private set; }
        public int ChunkCount { get; private set; }
        /// <summary>0..1: chunks in of the whole.</summary>
        public float Progress => State == Status.Done ? 1f : ChunkCount > 0 ? (float)Received / ChunkCount : 0f;
        /// <summary>Chunks that arrived twice (a resend that crossed the late original), and restarts after a bad hash.</summary>
        public int Duplicates { get; private set; }
        public int Restarts { get; private set; }
        public double Started { get; }
        /// <summary>When it finished (or failed), on the client's clock.</summary>
        public double Finished { get; private set; } = -1;

        private ulong _hash;
        private byte[] _data;
        private bool[] _have;
        private double[] _asked; // when each chunk was last asked for (-1: never)
        private double _nextAsk, _lastProgress;
        private int _mismatched;
        private readonly List<int> _ask = new List<int>(NetConfig.ReplayWindow);

        public ReplayDownload(int matchId, double now)
        {
            MatchId = matchId;
            Started = now;
            _nextAsk = now;
            _lastProgress = now;
        }

        public bool Active => State == Status.Waiting || State == Status.Fetching;

        /// <summary>
        /// The chunks to ask for now, if it is time: the first missing ones not asked for within
        /// <see cref="NetConfig.ReplayResend"/>, while fewer than <see cref="NetConfig.ReplayWindow"/> are in flight. Before the
        /// size is known, the first window. Empty when nothing is due.
        /// </summary>
        public IReadOnlyList<int> Due(double now)
        {
            _ask.Clear();
            if (!Active || now < _nextAsk) return _ask;
            // The host answers a joined player while it hears them, so a long silence is a host that can't send it.
            if (!HostNotReady && now - _lastProgress > NetConfig.ReplayStall) { Fail("the download stalled", now); return _ask; }
            if (State == Status.Waiting)
            {
                // Before the first chunk: the first window (numbers past the end are ignored by the host).
                _nextAsk = now + NetConfig.ReplayResend;
                for (int i = 0; i < NetConfig.ReplayWindow; i++) _ask.Add(i);
                return _ask;
            }
            _nextAsk = now + NetConfig.ReplayAskInterval;
            int inFlight = 0;
            for (int i = 0; i < ChunkCount; i++) if (!_have[i] && _asked[i] >= 0 && now - _asked[i] < NetConfig.ReplayResend) inFlight++;
            for (int i = 0; i < ChunkCount && inFlight + _ask.Count < NetConfig.ReplayWindow; i++)
            {
                if (_have[i] || (_asked[i] >= 0 && now - _asked[i] < NetConfig.ReplayResend)) continue;
                _asked[i] = now;
                _ask.Add(i);
            }
            return _ask;
        }

        /// <summary>The host's answer: not over yet, or no recording (the download fails).</summary>
        public void OnStatus(int status, double now)
        {
            if (!Active) return;
            _lastProgress = now;
            if (status == ReplayShare.NotYet) { HostNotReady = true; return; }
            Fail("the host has no recording of this match", now);
        }

        /// <summary>
        /// A chunk. False if it can't be one of this file (the caller counts it as a broken packet): a size of 0 or over the
        /// cap, a chunk number past the end, the wrong length, or another file than the one under way (another size or
        /// hash: the host offers one per match, so it is broken). Only if more of those come than a window's worth was the
        /// first chunk the broken one: the download starts over on the newcomer's file.
        /// </summary>
        public bool OnChunk(int size, ulong hash, int index, byte[] chunk, double now)
        {
            if (size <= 0 || size > NetConfig.MaxReplayBytes) return false;
            int count = ReplayShare.ChunkCount(size);
            if (index < 0 || index >= count || chunk.Length != ReplayShare.ChunkLength(size, index)) return false;
            if (!Active) return true;
            if (State == Status.Fetching && (size != Size || hash != _hash))
            {
                if (++_mismatched <= NetConfig.ReplayWindow) return false;
                if (++Restarts > 1) { Fail("the host's replay changed while it was downloading", now); return true; }
                Begin(size, hash, -1);
            }
            else if (State == Status.Waiting) Begin(size, hash, now);
            HostNotReady = false;
            _lastProgress = now;
            if (_have[index]) { Duplicates++; return true; }
            Buffer.BlockCopy(chunk, 0, _data, index * NetConfig.ReplayChunkBytes, chunk.Length);
            _have[index] = true;
            Received++;
            if (Received < ChunkCount) return true;
            if (ReplayShare.Hash(_data) != _hash)
            {
                // A chunk that UDP's checksum let through broken: fetch it all again, once.
                if (++Restarts > 1) { Fail("the replay arrived broken twice (its hash did not match)", now); return true; }
                Begin(size, hash, -1);
                return true;
            }
            Bytes = _data;
            State = Status.Done;
            Finished = now;
            return true;
        }

        /// <param name="askedAt">When the first window was asked for (it is in flight), or -1: nothing is.</param>
        private void Begin(int size, ulong hash, double askedAt)
        {
            Size = size;
            _hash = hash;
            ChunkCount = ReplayShare.ChunkCount(size);
            _data = new byte[size];
            _have = new bool[ChunkCount];
            _asked = new double[ChunkCount];
            for (int i = 0; i < ChunkCount; i++) _asked[i] = i < NetConfig.ReplayWindow ? askedAt : -1;
            Received = 0;
            _mismatched = 0;
            State = Status.Fetching;
            _nextAsk = double.MinValue; // ask for the rest at once
        }

        public void Fail(string why, double now)
        {
            if (!Active) return;
            Error = why;
            State = Status.Failed;
            Finished = now;
            _data = null;
        }
    }
}
