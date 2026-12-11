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
        public void TheCameraCyclesThroughAllThree()
        {
            var p = new DebriefPlayer(_debrief);
            Assert.That(p.Camera, Is.EqualTo(DebriefCamera.Follow));
            var seen = new HashSet<DebriefCamera>();
            for (int i = 0; i < 3; i++) { seen.Add(p.Camera); p.NextCamera(); }
            Assert.That(seen.Count, Is.EqualTo(3));
            Assert.That(p.Camera, Is.EqualTo(DebriefCamera.Follow));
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
