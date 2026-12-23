using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The debrief viewer's engine-free half (issue #137): the clock at each speed, seeking, the follow camera's choice of
    /// jet, the paths it draws and the top-down framing.
    /// </summary>
    public class DebriefPlayerTests
    {
        private static Debrief _debrief;

        /// <summary>One seeded 2v2 bot match to the end, recorded, and its debrief.</summary>
        [OneTimeSetUp]
        public void RecordMatch()
        {
            var start = new MatchStart { Seed = 4242, TeamSize = 2, Plan = new[] { -1, 1 }, Tuning = Tuning.ExportShared() };
            var w = MatchSetup.Create(start, Terrain.Shared);
            var rec = new ReplayRecorder(start, w);
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                rec.Capture();
                w.Events.Clear();
            }
            _debrief = Debrief.Build(rec.Replay, Terrain.Shared);
        }

        [TestCaseSource(nameof(AllSpeeds))]
        public void PlayingMovesTheClockAtTheChosenSpeed(float speed)
        {
            var p = new DebriefPlayer(_debrief);
            p.SetSpeed(speed);
            Assert.That(p.Speed, Is.EqualTo(speed));
            p.Advance(1f);
            Assert.That(p.Time, Is.EqualTo(0f), "paused: the clock stands");
            p.Play();
            for (int i = 0; i < 60; i++) p.Advance(1f / 60f);
            Assert.That(p.Time, Is.EqualTo(speed).Within(1e-4f), "one real second plays speed seconds of match");
        }

        private static IEnumerable<float> AllSpeeds() => DebriefPlayer.Speeds;

        [Test]
        public void TheSpeedsRunFromAQuarterToEightAndStepWithinThem()
        {
            Assert.That(DebriefPlayer.Speeds.First(), Is.EqualTo(0.25f));
            Assert.That(DebriefPlayer.Speeds.Last(), Is.EqualTo(8f));
            var p = new DebriefPlayer(_debrief);
            Assert.That(p.Speed, Is.EqualTo(1f), "it opens at real time");
            for (int i = 0; i < 10; i++) p.Faster();
            Assert.That(p.Speed, Is.EqualTo(8f));
            for (int i = 0; i < 10; i++) p.Slower();
            Assert.That(p.Speed, Is.EqualTo(0.25f));
            p.SetSpeed(3f);
            Assert.That(p.Speed, Is.EqualTo(2f).Or.EqualTo(4f), "a speed not on the list takes a neighbour");
        }

        [Test]
        public void PlaybackStopsAtTheEndOnceAndPlayStartsOver()
        {
            var p = new DebriefPlayer(_debrief);
            p.SetSpeed(8f);
            p.Play();
            int ends = 0;
            for (int i = 0; i < 100000 && p.Playing; i++)
            {
                p.Advance(0.1f);
                if (p.TakeEndReached()) ends++;
            }
            Assert.That(p.Playing, Is.False);
            Assert.That(p.Time, Is.EqualTo(_debrief.Duration));
            Assert.That(ends, Is.EqualTo(1));
            Assert.That(p.TakeEndReached(), Is.False, "said once");
            p.Play();
            Assert.That(p.Time, Is.EqualTo(0f), "play at the end starts over");
        }

        [Test]
        public void SeekingIsClampedAndKeepsPlayOrPause()
        {
            var p = new DebriefPlayer(_debrief);
            p.Seek(-10f);
            Assert.That(p.Time, Is.EqualTo(0f));
            p.Seek(1e9f);
            Assert.That(p.Time, Is.EqualTo(_debrief.Duration));
            p.SeekFraction(0.5f);
            Assert.That(p.Time, Is.EqualTo(_debrief.Duration / 2f).Within(1e-3f));
            Assert.That(p.Fraction, Is.EqualTo(0.5f).Within(1e-4f));
            p.Step(DebriefPlayer.StepSeconds);
            Assert.That(p.Time, Is.EqualTo(_debrief.Duration / 2f + DebriefPlayer.StepSeconds).Within(1e-3f));
            Assert.That(p.Playing, Is.False);
            p.Play();
            p.Seek(1f);
            Assert.That(p.Playing, Is.True);
            p.Seek(float.NaN);
            Assert.That(p.Time, Is.EqualTo(1f), "a NaN seek is ignored");
        }

        [Test]
        public void TheCameraIsFollowOrTopDownAndTopDownOpensFittedToEveryone()
        {
            var p = new DebriefPlayer(_debrief);
            Assert.That(p.Camera, Is.EqualTo(DebriefCamera.Follow));
            p.PanX = 500f; p.PanZ = -300f; p.ZoomTopDown(0.5f);
            p.NextCamera();
            Assert.That(p.Camera, Is.EqualTo(DebriefCamera.TopDown));
            Assert.That((p.PanX, p.PanZ, p.TopZoom), Is.EqualTo((0f, 0f, 1f)), "top-down opens on everyone");
            p.NextCamera();
            Assert.That(p.Camera, Is.EqualTo(DebriefCamera.Follow), "two cameras: the free one is gone");
            Assert.That(System.Enum.GetValues(typeof(DebriefCamera)).Length, Is.EqualTo(2));
        }

        [Test]
        public void TheTopDownZoomStaysInItsRangeAndFitPutsItBack()
        {
            var p = new DebriefPlayer(_debrief);
            for (int i = 0; i < 100; i++) p.ZoomTopDown(0.5f);
            Assert.That(p.TopZoom, Is.EqualTo(DebriefPlayer.MinTopZoom));
            for (int i = 0; i < 100; i++) p.ZoomTopDown(2f);
            Assert.That(p.TopZoom, Is.EqualTo(DebriefPlayer.MaxTopZoom));
            p.ZoomTopDown(float.NaN);
            p.ZoomTopDown(-1f);
            Assert.That(p.TopZoom, Is.EqualTo(DebriefPlayer.MaxTopZoom), "nonsense is ignored");
            p.PanX = 1234f;
            p.FitTopDown();
            Assert.That((p.PanX, p.PanZ, p.TopZoom), Is.EqualTo((0f, 0f, 1f)));
        }

        /// <summary>A friend's viewer takes the host's: the switches and framing at once, the clock only when it is off by more than the slack.</summary>
        [Test]
        public void AFriendsViewerMirrorsTheHosts()
        {
            var host = new DebriefPlayer(_debrief, 2);
            host.SetSpeed(4f);
            host.Seek(10f);
            host.Play();
            host.Camera = DebriefCamera.TopDown;
            host.PanX = 800f; host.PanZ = -200f; host.ZoomTopDown(0.5f);
            host.TopTilt = 15f; host.ShowHeights = true;
            host.OrbitYaw = 30f; host.FollowDistance = 200f;
            host.ShowLog = true;
            var sync = DebriefSync.Of(7, host);
            var friend = new DebriefPlayer(_debrief, 0);
            friend.Mirror(sync);
            Assert.That(friend.Time, Is.EqualTo(10f));
            Assert.That(friend.Playing, Is.True);
            Assert.That(friend.Speed, Is.EqualTo(4f));
            Assert.That(friend.Camera, Is.EqualTo(DebriefCamera.TopDown));
            Assert.That(friend.FollowJet, Is.EqualTo(2));
            Assert.That((friend.PanX, friend.PanZ, friend.TopZoom), Is.EqualTo((800f, -200f, 0.5f)));
            Assert.That((friend.TopTilt, friend.ShowHeights), Is.EqualTo((15f, true)));
            Assert.That((friend.OrbitYaw, friend.FollowDistance), Is.EqualTo((30f, 200f)));
            Assert.That((friend.ShowValues, friend.ShowLog, friend.ShowEm), Is.EqualTo((false, true, false)));

            // Playing, a small difference is left to run out (no jump); a large one is a seek.
            friend.Advance(0.05f);
            friend.Mirror(sync);
            Assert.That(friend.Time, Is.EqualTo(10.2f).Within(1e-4f), "within the slack: the friend's own clock runs on");
            host.Seek(30f);
            friend.Mirror(DebriefSync.Of(7, host));
            Assert.That(friend.Time, Is.EqualTo(30f), "the host seeked: so does the friend");
            host.Pause();
            host.Seek(30.1f);
            friend.Mirror(DebriefSync.Of(7, host));
            Assert.That((friend.Time, friend.Playing), Is.EqualTo((30.1f, false)), "paused: exactly where the host is");
        }

        /// <summary>The packet carries the viewer whole, and anything that can't be one is refused.</summary>
        [Test]
        public void TheDebriefPacketRoundTripsAndRefusesNonsense()
        {
            var host = new DebriefPlayer(_debrief, 3);
            host.Seek(12.5f);
            host.Camera = DebriefCamera.TopDown;
            host.PanX = -50f; host.ZoomTopDown(0.25f);
            host.TopTilt = 45f; host.ShowHeights = true;
            host.ShowEm = true;
            var w = new ByteWriter();
            DebriefSync.Of(9, host).Write(w);
            Assert.That(w.Length, Is.EqualTo(DebriefSync.Size));
            var r = new ByteReader(w.Buffer, w.Length);
            Assert.That((PacketType)r.U8(), Is.EqualTo(PacketType.DebriefSync));
            var back = DebriefSync.Read(ref r);
            Assert.That(back, Is.Not.Null);
            Assert.That((back.MatchId, back.Open, back.Time, back.Camera, back.FollowJet, back.PanX, back.TopZoom, back.ShowEm),
                Is.EqualTo((9, true, 12.5f, DebriefCamera.TopDown, 3, -50f, 0.25f, true)));
            Assert.That((back.TopTilt, back.ShowHeights, back.ShowLog), Is.EqualTo((45f, true, false)));
            var closed = new ByteWriter();
            DebriefSync.Of(9, null).Write(closed);
            r = new ByteReader(closed.Buffer, closed.Length);
            r.U8();
            Assert.That(DebriefSync.Read(ref r).Open, Is.False);

            byte[] Broken(System.Action<DebriefSync> spoil)
            {
                var s = DebriefSync.Of(9, host);
                spoil(s);
                var bw = new ByteWriter();
                s.Write(bw);
                return bw.Buffer.Take(bw.Length).ToArray();
            }
            DebriefSync Parse(byte[] b) { var br = new ByteReader(b, b.Length); br.U8(); return DebriefSync.Read(ref br); }
            Assert.That(Parse(Broken(s => s.Time = float.NaN)), Is.Null);
            Assert.That(Parse(Broken(s => s.TopZoom = 100f)), Is.Null);
            Assert.That(Parse(Broken(s => s.TopTilt = 80f)), Is.Null);
            Assert.That(Parse(Broken(s => s.SpeedIndex = 40)), Is.Null);
            Assert.That(Parse(Broken(s => s.Camera = (DebriefCamera)5)), Is.Null);
            Assert.That(Parse(Broken(s => s.FollowJet = 60)), Is.Null);
            var full = Broken(_ => { });
            Assert.That(Parse(full[..^1]), Is.Null, "short");
            Assert.That(Parse(full.Concat(new byte[] { 0 }).ToArray()), Is.Null, "long");
        }

        [Test]
        public void CyclingJetsSkipsTheDownAndWrapsBothWays()
        {
            var p = new DebriefPlayer(_debrief, 0);
            Assert.That(p.FollowJet, Is.EqualTo(0));
            p.Camera = DebriefCamera.TopDown;
            p.CycleJet(1);
            Assert.That(p.Camera, Is.EqualTo(DebriefCamera.Follow), "picking a jet follows it");
            Assert.That(p.FollowJet, Is.EqualTo(1));
            p.CycleJet(-1);
            p.CycleJet(-1);
            Assert.That(p.FollowJet, Is.EqualTo(_debrief.Jets.Count - 1), "wraps from the first to the last");

            // At the end, the jets that went down are skipped.
            var down = _debrief.Jets.Where(j => j.DeathTick >= 0).Select(j => j.Id).ToList();
            Assert.That(down, Is.Not.Empty, "the seeded match should have a kill");
            p.Seek(_debrief.Duration);
            var picked = new HashSet<int>();
            for (int i = 0; i < _debrief.Jets.Count * 2; i++) { p.CycleJet(1); picked.Add(p.FollowJet); }
            Assert.That(picked.Intersect(down), Is.Empty);
            Assert.That(picked.Count, Is.EqualTo(_debrief.Jets.Count - down.Count));
        }

        [Test]
        public void AJetIsDownFromItsDeathTick()
        {
            var p = new DebriefPlayer(_debrief);
            var j = _debrief.Jets.First(t => t.DeathTick >= 0);
            float death = j.DeathTick / SimConfig.TickRate;
            Assert.That(p.AliveAt(j.Id, death - 0.05f), Is.True);
            Assert.That(p.AliveAt(j.Id, death), Is.False);
        }

        [Test]
        public void APathRunsFromTheWindowsStartToNowThroughTheSamples()
        {
            var p = new DebriefPlayer(_debrief);
            var path = new List<(Vector3 Position, float Time)>();
            float now = _debrief.Duration * 0.5f;
            p.JetPath(0, now - DebriefPlayer.TrailSeconds, now, path);
            Assert.That(path.Count, Is.GreaterThan(2));
            Assert.That(path.First().Time, Is.EqualTo(now - DebriefPlayer.TrailSeconds).Within(1e-3f));
            Assert.That(path.Last().Time, Is.EqualTo(now).Within(1e-3f));
            Assert.That(path.Last().Position, Is.EqualTo(_debrief.At(now).Jets[0].Position), "the head is where the jet is drawn");
            for (int i = 1; i < path.Count; i++) Assert.That(path[i].Time, Is.GreaterThanOrEqualTo(path[i - 1].Time));

            // Before the match starts there is nothing to draw; a dead jet's path ends where it went down.
            p.JetPath(0, -5f, 0f, path);
            Assert.That(path, Is.Empty);
            var dead = _debrief.Jets.First(t => t.DeathTick >= 0);
            p.JetPath(dead.Id, 0f, _debrief.Duration, path);
            Assert.That(path.Last().Time, Is.EqualTo(dead.DeathTick / SimConfig.TickRate).Within(1e-3f));
        }

        [Test]
        public void AMissilePathStaysInsideItsFlight()
        {
            var m = _debrief.MissileTracks.FirstOrDefault(t => t.EndTick - t.LaunchTick > Debrief.SampleTicks * 3);
            if (m == null) Assert.Ignore("the seeded match fired no missile long enough to test");
            var path = new List<(Vector3 Position, float Time)>();
            DebriefPlayer.MissilePath(m, 0f, _debrief.Duration, path);
            Assert.That(path.First().Time, Is.EqualTo(m.LaunchTick / SimConfig.TickRate).Within(1e-3f));
            Assert.That(path.Last().Time, Is.EqualTo(m.EndTick / SimConfig.TickRate).Within(1e-3f));
            DebriefPlayer.MissilePath(m, m.EndTick / SimConfig.TickRate + 1f, _debrief.Duration, path);
            Assert.That(path, Is.Empty);
        }

        [Test]
        public void TheTiltStepsRoundAndFitLeavesItAlone()
        {
            var p = new DebriefPlayer(_debrief);
            Assert.That(p.TopTilt, Is.EqualTo(30f), "opens leaning");
            p.NextTilt();
            Assert.That(p.TopTilt, Is.EqualTo(45f));
            p.FitTopDown();
            Assert.That(p.TopTilt, Is.EqualTo(45f));
            p.NextTilt();
            Assert.That(p.TopTilt, Is.EqualTo(0f), "straight down after the last");
            p.NextTilt();
            Assert.That(p.TopTilt, Is.EqualTo(15f));
        }

        [Test]
        public void ATiltedFrameHoldsTheHeightsToo()
        {
            var picture = new DebriefPicture
            {
                Jets = new[]
                {
                    new JetSample { Position = new Vector3(0, 0, 0), Alive = true },
                    new JetSample { Position = new Vector3(0, 8000, 6000), Alive = true },
                },
            };
            DebriefPlayer.Framing(picture, out _, out float down);
            DebriefPlayer.Framing(picture, out _, out float leaning, tilt: 45f);
            Assert.That(down, Is.EqualTo(3000f));
            Assert.That(leaning, Is.EqualTo(7000f * System.MathF.Sqrt(0.5f)).Within(1f));
        }

        [Test]
        public void TopDownFramesTheJetsStillFlying()
        {
            var pic = _debrief.At(_debrief.Duration * 0.3f);
            DebriefPlayer.Framing(pic, out var centre, out float radius);
            foreach (var j in pic.Jets.Where(j => j.Alive))
            {
                float dx = j.Position.X - centre.X, dz = j.Position.Z - centre.Z;
                Assert.That(System.MathF.Sqrt(dx * dx + dz * dz), Is.LessThanOrEqualTo(radius + 1e-2f));
            }
            Assert.That(radius, Is.GreaterThanOrEqualTo(1500f), "never closer than the minimum");

            var picture = new DebriefPicture
            {
                Jets = new[]
                {
                    new JetSample { Position = new Vector3(0, 1000, 0), Alive = true },
                    new JetSample { Position = new Vector3(10000, 1000, 0), Alive = true },
                    new JetSample { Position = new Vector3(90000, 1000, 0), Alive = false },
                },
            };
            DebriefPlayer.Framing(picture, out centre, out radius);
            Assert.That(centre.X, Is.EqualTo(5000f), "the jet that is down is left out");
            Assert.That(radius, Is.EqualTo(5000f));
        }

        [Test]
        public void TheClockReadsMinutesAndSeconds()
        {
            Assert.That(DebriefPlayer.Clock(0f), Is.EqualTo("0:00"));
            Assert.That(DebriefPlayer.Clock(65.9f), Is.EqualTo("1:05"));
            Assert.That(DebriefPlayer.Clock(-3f), Is.EqualTo("0:00"));
        }
    }
}
