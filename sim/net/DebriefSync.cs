using System;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The host's debrief viewer, sent to everyone in the session so they watch the same thing (docs/network.md, "The
    /// debrief online"): whether it is open, the playhead, the speed, the camera and its framing, the followed jet and
    /// what is drawn over it. The host sends it ten times a second while its replay of the match is on offer; a client
    /// that has the replay opens its debrief when <see cref="Open"/> says so and mirrors it (<see cref="DebriefPlayer.Mirror"/>).
    /// <para>
    /// Wire (<c>DebriefSync</c>, host to client): the match id (8 bits), flags (8 bits: open, playing, values, log, EM, height lines),
    /// the speed index and the camera (8 bits each), the followed jet (signed 8 bits), then eight floats: time, orbit yaw,
    /// orbit pitch, follow distance, pan east, pan north, top-down zoom, top-down tilt.
    /// </para>
    /// </summary>
    public sealed class DebriefSync
    {
        public int MatchId;
        public bool Open, Playing, ShowValues, ShowLog, ShowEm, ShowHeights;
        public int SpeedIndex, FollowJet;
        public DebriefCamera Camera;
        public float Time, OrbitYaw, OrbitPitch, FollowDistance = 70f, PanX, PanZ, TopZoom = 1f, TopTilt;

        /// <summary>Bytes of the packet, type included.</summary>
        public const int Size = 1 + 1 + 1 + 1 + 1 + 1 + 8 * 4;

        /// <summary>What <paramref name="p"/> shows now (null: the host's debrief is closed).</summary>
        public static DebriefSync Of(int matchId, DebriefPlayer p)
        {
            var s = new DebriefSync { MatchId = matchId, Open = p != null };
            if (p == null) return s;
            s.Playing = p.Playing;
            s.ShowValues = p.ShowValues; s.ShowLog = p.ShowLog; s.ShowEm = p.ShowEm;
            s.SpeedIndex = p.SpeedIndex;
            s.Camera = p.Camera;
            s.FollowJet = p.FollowJet;
            s.Time = p.Time;
            s.OrbitYaw = p.OrbitYaw; s.OrbitPitch = p.OrbitPitch; s.FollowDistance = p.FollowDistance;
            s.PanX = p.PanX; s.PanZ = p.PanZ; s.TopZoom = p.TopZoom;
            s.TopTilt = p.TopTilt; s.ShowHeights = p.ShowHeights;
            return s;
        }

        public void Write(ByteWriter w)
        {
            w.U8((int)PacketType.DebriefSync);
            w.U8(MatchId);
            w.U8((Open ? 1 : 0) | (Playing ? 2 : 0) | (ShowValues ? 4 : 0) | (ShowLog ? 8 : 0) | (ShowEm ? 16 : 0) | (ShowHeights ? 32 : 0));
            w.U8(SpeedIndex);
            w.U8((int)Camera);
            w.I8(FollowJet);
            w.F32(Time); w.F32(OrbitYaw); w.F32(OrbitPitch); w.F32(FollowDistance);
            w.F32(PanX); w.F32(PanZ); w.F32(TopZoom); w.F32(TopTilt);
        }

        /// <summary>The rest of a <c>DebriefSync</c> after its type, checked whole; null if it can't be one.</summary>
        public static DebriefSync Read(ref ByteReader r)
        {
            var s = new DebriefSync { MatchId = r.U8() };
            int flags = r.U8();
            s.Open = (flags & 1) != 0; s.Playing = (flags & 2) != 0;
            s.ShowValues = (flags & 4) != 0; s.ShowLog = (flags & 8) != 0; s.ShowEm = (flags & 16) != 0; s.ShowHeights = (flags & 32) != 0;
            s.SpeedIndex = r.U8();
            int camera = r.U8();
            s.FollowJet = r.I8();
            s.Time = r.F32(); s.OrbitYaw = r.F32(); s.OrbitPitch = r.F32(); s.FollowDistance = r.F32();
            s.PanX = r.F32(); s.PanZ = r.F32(); s.TopZoom = r.F32(); s.TopTilt = r.F32();
            if (!r.Ok || r.Remaining != 0 || flags > 63 || camera > (int)DebriefCamera.TopDown
                || s.SpeedIndex >= DebriefPlayer.Speeds.Length || s.FollowJet < -1 || s.FollowJet >= NetConfig.MaxPlayers) return null;
            s.Camera = (DebriefCamera)camera;
            // Anything not a number, or far past what the viewer would ever hold, is a broken packet.
            if (!Finite(s.Time, 0f, 24 * 3600f) || !Finite(s.OrbitYaw, -1e6f, 1e6f) || !Finite(s.OrbitPitch, -90f, 90f)
                || !Finite(s.FollowDistance, 1f, 1e5f) || !Finite(s.PanX, -1e6f, 1e6f) || !Finite(s.PanZ, -1e6f, 1e6f)
                || !Finite(s.TopZoom, DebriefPlayer.MinTopZoom, DebriefPlayer.MaxTopZoom)
                || !Finite(s.TopTilt, 0f, DebriefPlayer.MaxTopTilt)) return null;
            return s;
        }

        private static bool Finite(float v, float min, float max) => !float.IsNaN(v) && v >= min && v <= max;
    }
}
