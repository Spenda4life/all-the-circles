using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>The debrief viewer's three cameras (issue #137).</summary>
    public enum DebriefCamera { Free, Follow, TopDown }

    /// <summary>
    /// The debrief viewer's state without the engine (issue #137, part 2 of #131): the playback clock (play, pause, the
    /// speeds, seeking), which camera is on and which jet it follows, and the geometry the game draws (the fading paths and
    /// the top-down framing). The game's <c>DebriefScreen</c> only feeds it real time and input and draws what it says.
    /// </summary>
    public sealed class DebriefPlayer
    {
        /// <summary>The playback speeds, slowest first.</summary>
        public static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f, 4f, 8f };
        /// <summary>How far back a flight path reaches, in match seconds (docs/decisions.md, 2026-12-11).</summary>
        public const float TrailSeconds = 20f;
        /// <summary>The arrow keys' and buttons' jump, in match seconds.</summary>
        public const float StepSeconds = 5f;

        public readonly Debrief Debrief;
        /// <summary>Match seconds shown now, 0 to <see cref="Duration"/>.</summary>
        public float Time { get; private set; }
        public bool Playing { get; private set; }
        public int SpeedIndex { get; private set; } = Array.IndexOf(Speeds, 1f);
        public DebriefCamera Camera = DebriefCamera.Follow;
        /// <summary>The jet the follow camera looks at (its id).</summary>
        public int FollowJet { get; private set; }
        /// <summary>A second jet whose energy the graph draws beside the followed jet's (issue #138), or -1.</summary>
        public int CompareJet { get; private set; } = -1;
        /// <summary>What is drawn over the playback (issue #138): all on by default.</summary>
        public bool ShowMarkers = true, ShowGraphs = true, ShowLog = true, ShowEm = true;

        private bool _endReached;

        public DebriefPlayer(Debrief debrief, int followJet = 0)
        {
            Debrief = debrief ?? throw new ArgumentNullException(nameof(debrief));
            FollowJet = debrief.Jets.Count == 0 ? -1 : Math.Clamp(followJet, 0, debrief.Jets.Count - 1);
        }

        public float Duration => Debrief.Duration;
        public float Speed => Speeds[SpeedIndex];
        /// <summary>Where the playhead is, 0 to 1.</summary>
        public float Fraction => Duration > 0f ? Time / Duration : 1f;
        public bool AtEnd => Time >= Duration;

        /// <summary>Moves the clock by <paramref name="realSeconds"/> of real time at the current speed; stops at the end.</summary>
        public void Advance(float realSeconds)
        {
            if (!Playing || realSeconds <= 0f) return;
            Time = Math.Min(Duration, Time + realSeconds * Speed);
            if (Time >= Duration) { Playing = false; _endReached = true; }
        }

        /// <summary>True once, on the first call after playback arrived at the end.</summary>
        public bool TakeEndReached()
        {
            bool r = _endReached;
            _endReached = false;
            return r;
        }

        public void Play()
        {
            if (AtEnd) Time = 0f; // play at the end starts over
            Playing = true;
        }

        public void Pause() => Playing = false;
        public void TogglePlay() { if (Playing) Pause(); else Play(); }

        /// <summary>Jumps to <paramref name="seconds"/> (clamped to the match); playing or paused stays as it was.</summary>
        public void Seek(float seconds)
        {
            if (float.IsNaN(seconds)) return;
            Time = Math.Clamp(seconds, 0f, Duration);
        }

        public void SeekFraction(float f) => Seek(f * Duration);
        public void Step(float seconds) => Seek(Time + seconds);

        public void SetSpeed(int index) => SpeedIndex = Math.Clamp(index, 0, Speeds.Length - 1);
        /// <summary>The speed nearest <paramref name="speed"/>.</summary>
        public void SetSpeed(float speed)
        {
            int best = 0;
            for (int i = 1; i < Speeds.Length; i++) if (Math.Abs(Speeds[i] - speed) < Math.Abs(Speeds[best] - speed)) best = i;
            SpeedIndex = best;
        }
        public void Faster() => SetSpeed(SpeedIndex + 1);
        public void Slower() => SetSpeed(SpeedIndex - 1);

        private void SetFollow(int id)
        {
            FollowJet = id;
            if (CompareJet == id) CompareJet = -1;
        }

        public void NextCamera() => Camera = (DebriefCamera)(((int)Camera + 1) % 3);

        /// <summary>
        /// The follow camera's next jet in id order (<paramref name="dir"/> +1) or the one before (-1), skipping jets already
        /// down at the current time; when every jet is down, any jet. Also switches to the follow camera.
        /// </summary>
        public void CycleJet(int dir)
        {
            Camera = DebriefCamera.Follow;
            int n = Debrief.Jets.Count;
            if (n == 0) return;
            dir = dir < 0 ? -1 : 1;
            int start = FollowJet < 0 ? (dir > 0 ? n - 1 : 0) : FollowJet;
            for (int k = 1; k <= n; k++)
            {
                int i = ((start + dir * k) % n + n) % n;
                if (AliveAt(i, Time)) { SetFollow(i); return; }
            }
            SetFollow(((start + dir) % n + n) % n);
        }

        /// <summary>Follows jet <paramref name="id"/> with the follow camera (a log entry's jet); a compared jet it becomes is dropped.</summary>
        public void Follow(int id)
        {
            if (id < 0 || id >= Debrief.Jets.Count) return;
            Camera = DebriefCamera.Follow;
            FollowJet = id;
            if (CompareJet == id) CompareJet = -1;
        }

        /// <summary>
        /// The jet compared with the followed one: the next in id order that is not the followed jet, and after the last,
        /// none (-1). Jets already down count: their energy up to the end is what the graph shows.
        /// </summary>
        public void CycleCompare()
        {
            int n = Debrief.Jets.Count;
            for (int i = CompareJet + 1; i < n; i++)
                if (i != FollowJet) { CompareJet = i; return; }
            CompareJet = -1;
        }

        /// <summary>Whether jet <paramref name="id"/> is still flying at <paramref name="seconds"/>.</summary>
        public bool AliveAt(int id, float seconds)
        {
            var t = Debrief.Jets[id];
            return t.DeathTick < 0 || seconds * SimConfig.TickRate < t.DeathTick;
        }

        // ------------------------------------------------------------------ geometry

        /// <summary>
        /// A jet's flight path from <paramref name="from"/> to <paramref name="to"/> seconds (clamped to its track): the
        /// samples in between, with both ends interpolated, oldest first; each point's match time beside it, for the fade.
        /// </summary>
        public void JetPath(int jet, float from, float to, List<(Vector3 Position, float Time)> into)
        {
            into.Clear();
            var t = Debrief.Jets[jet];
            if (t.Samples.Count == 0) return;
            double last = t.Samples[t.Samples.Count - 1].Tick;
            double a = Math.Max(0, from * (double)SimConfig.TickRate), b = Math.Min(last, to * (double)SimConfig.TickRate);
            if (b <= a) return;
            into.Add((Debrief.JetAt(jet, a).Position, (float)(a / SimConfig.TickRate)));
            foreach (var s in t.Samples)
                if (s.Tick > a && s.Tick < b) into.Add((s.Position, s.Tick / SimConfig.TickRate));
            into.Add((Debrief.JetAt(jet, b).Position, (float)(b / SimConfig.TickRate)));
        }

        /// <summary>A missile's track from <paramref name="from"/> to <paramref name="to"/> seconds (clamped to its flight), as <see cref="JetPath"/>.</summary>
        public static void MissilePath(MissileTrack m, float from, float to, List<(Vector3 Position, float Time)> into)
        {
            into.Clear();
            if (m.Samples.Count == 0) return;
            double a = Math.Max(m.LaunchTick, from * (double)SimConfig.TickRate), b = Math.Min(m.EndTick, to * (double)SimConfig.TickRate);
            if (b <= a) return;
            into.Add((Debrief.MissileAt(m, a), (float)(a / SimConfig.TickRate)));
            foreach (var s in m.Samples)
                if (s.Tick > a && s.Tick < b) into.Add((s.Position, s.Tick / SimConfig.TickRate));
            into.Add((Debrief.MissileAt(m, b), (float)(b / SimConfig.TickRate)));
        }

        /// <summary>
        /// What the top-down camera frames: the middle of the jets still flying in <paramref name="p"/> (every jet when none
        /// is) and the radius around it that holds them all, at least <paramref name="minRadius"/> metres.
        /// </summary>
        public static void Framing(DebriefPicture p, out Vector3 centre, out float radius, float minRadius = 1500f)
        {
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            bool any = false;
            for (int pass = 0; pass < 2 && !any; pass++)
                foreach (var j in p.Jets)
                {
                    if (pass == 0 && !j.Alive) continue;
                    min = Vector3.Min(min, j.Position);
                    max = Vector3.Max(max, j.Position);
                    any = true;
                }
            if (!any) { centre = Vector3.Zero; radius = minRadius; return; }
            centre = (min + max) * 0.5f;
            var half = (max - min) * 0.5f;
            radius = Math.Max(minRadius, MathF.Sqrt(half.X * half.X + half.Z * half.Z));
        }

        /// <summary>"m:ss" for a time in seconds.</summary>
        public static string Clock(float seconds)
        {
            int s = (int)Math.Max(0f, seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
