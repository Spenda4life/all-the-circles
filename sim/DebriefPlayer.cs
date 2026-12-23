using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim.Net;

namespace AllTheCircles.Sim
{
    /// <summary>The debrief viewer's cameras: behind a jet, or straight down over them all (the free camera went, 2026-12-13).</summary>
    public enum DebriefCamera { Follow, TopDown }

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
        /// <summary>
        /// What is drawn over the playback: each jet's speed, height, g and energy beside it, the event log and the EM
        /// diagram; all on by default. The timeline's markers always show.
        /// </summary>
        public bool ShowValues, ShowLog, ShowEm;

        // The cameras' framing, here so a host's debrief can be sent whole to friends watching it (DebriefSync).
        /// <summary>The follow camera's orbit around the jet (degrees) and distance behind it (metres).</summary>
        public float OrbitYaw, OrbitPitch = 12f, FollowDistance = 70f;
        /// <summary>
        /// The top-down camera's pan from the frame that holds every jet (metres east and north) and its zoom (1: everyone
        /// just fits; smaller is closer). <see cref="FitTopDown"/> puts both back.
        /// </summary>
        public float PanX, PanZ, TopZoom = 1f;

        /// <summary>
        /// How far the top-down camera leans from straight down (degrees): it stays north up and looks from the south, so a
        /// higher jet stands further up the screen than a lower one. 0 is straight down. Fit leaves it as it is.
        /// </summary>
        public float TopTilt = DefaultTopTilt;
        /// <summary>Top-down: a line from each jet straight down to the ground, which tells height from distance north.</summary>
        public bool ShowHeights;

        /// <summary>The tilts the button and key step through.</summary>
        public static readonly float[] Tilts = { 0f, 15f, 30f, 45f };
        public const float DefaultTopTilt = 30f, MaxTopTilt = 45f;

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

        private void SetFollow(int id) => FollowJet = id;

        /// <summary>Follow, then top-down (which opens fitted to everyone), then follow again.</summary>
        public void NextCamera()
        {
            Camera = Camera == DebriefCamera.Follow ? DebriefCamera.TopDown : DebriefCamera.Follow;
            if (Camera == DebriefCamera.TopDown) FitTopDown();
        }

        /// <summary>The top-down camera back on every jet: no pan, everyone in the frame.</summary>
        public void FitTopDown()
        {
            PanX = PanZ = 0f;
            TopZoom = 1f;
        }

        /// <summary>The next of <see cref="Tilts"/>, straight down again after the last.</summary>
        public void NextTilt()
        {
            int i = Array.FindIndex(Tilts, t => t > TopTilt + 0.01f);
            TopTilt = i < 0 ? Tilts[0] : Tilts[i];
        }

        /// <summary>The top-down camera's zoom, kept from a close look at one fight to well wider than everyone.</summary>
        public void ZoomTopDown(float factor)
        {
            if (float.IsNaN(factor) || factor <= 0f) return;
            TopZoom = Math.Clamp(TopZoom * factor, MinTopZoom, MaxTopZoom);
        }

        public const float MinTopZoom = 0.05f, MaxTopZoom = 4f;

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

        /// <summary>Follows jet <paramref name="id"/> with the follow camera (the jet list, a log entry's jet).</summary>
        public void Follow(int id)
        {
            if (id < 0 || id >= Debrief.Jets.Count) return;
            Camera = DebriefCamera.Follow;
            FollowJet = id;
        }

        /// <summary>
        /// Puts the viewer where a host's says it is (friends watching a host's debrief online). The clock is only moved
        /// when it is more than <paramref name="slack"/> seconds off, so a friend's playback runs smoothly between packets;
        /// paused, it goes exactly there.
        /// </summary>
        public void Mirror(DebriefSync s, float slack = 0.25f)
        {
            SpeedIndex = Math.Clamp(s.SpeedIndex, 0, Speeds.Length - 1);
            Camera = s.Camera;
            if (s.FollowJet >= 0 && s.FollowJet < Debrief.Jets.Count) FollowJet = s.FollowJet;
            ShowValues = s.ShowValues; ShowLog = s.ShowLog; ShowEm = s.ShowEm;
            OrbitYaw = s.OrbitYaw; OrbitPitch = s.OrbitPitch; FollowDistance = s.FollowDistance;
            PanX = s.PanX; PanZ = s.PanZ; TopZoom = s.TopZoom;
            TopTilt = s.TopTilt; ShowHeights = s.ShowHeights;
            float t = Math.Clamp(s.Time, 0f, Duration);
            if (!s.Playing || Math.Abs(Time - t) > slack) Time = t;
            Playing = s.Playing && Time < Duration;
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
        /// Leaning by <paramref name="tilt"/> degrees, their spread in height takes up screen too, so the radius grows to hold it.
        /// </summary>
        public static void Framing(DebriefPicture p, out Vector3 centre, out float radius, float minRadius = 1500f, float tilt = 0f)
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
            float flat = MathF.Sqrt(half.X * half.X + half.Z * half.Z), lean = tilt * MathF.PI / 180f;
            radius = Math.Max(minRadius, Math.Max(flat, flat * MathF.Cos(lean) + half.Y * MathF.Sin(lean)));
        }

        /// <summary>"m:ss" for a time in seconds.</summary>
        public static string Clock(float seconds)
        {
            int s = (int)Math.Max(0f, seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
