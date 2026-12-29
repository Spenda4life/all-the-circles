using System;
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
    /// The debrief model (issue #136): built from a replay, its kills are the match's, its tracks cover every jet from the
    /// first tick to its death or the end, and the picture at a sampled tick is the world's state at that tick.
    /// </summary>
    public class DebriefTests
    {
        private static Replay _replay;
        private static Debrief _debrief;
        private static readonly List<(int Tick, int Killer, int Victim)> _kills = new List<(int, int, int)>();
        private static int _gunHits, _launches;

        /// <summary>One seeded 2v2 bot match to the end, recorded, and its debrief.</summary>
        [OneTimeSetUp]
        public void RecordMatch()
        {
            var start = new MatchStart { Seed = 777, TeamSize = 2, Plan = new[] { -1, 0 }, Tuning = Tuning.ShareForMatch() };
            var w = MatchSetup.Create(start, Terrain.Shared);
            var rec = new ReplayRecorder(start, w);
            _kills.Clear();
            _gunHits = _launches = 0;
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                rec.Capture();
                foreach (var e in w.Events)
                {
                    if (e.Type == SimEventType.Kill) _kills.Add((w.Ticks, e.ActorId, e.TargetId));
                    if (e.Type == SimEventType.GunHit) _gunHits++;
                    if (e.Type == SimEventType.MissileLaunched) _launches++;
                }
                w.Events.Clear();
            }
            _replay = rec.Replay;
            _debrief = Debrief.Build(_replay, Terrain.Shared);
        }

        [Test]
        public void TheKillsAreTheMatchsKillsOneForOne()
        {
            var kills = _debrief.Kills.Select(e => (e.Tick, e.ActorId, e.TargetId)).ToList();
            Assert.That(_kills, Is.Not.Empty, "the seeded match should have kills");
            Assert.That(kills, Is.EqualTo(_kills));
            Assert.That(_debrief.Held, Is.True);
        }

        [Test]
        public void EveryJetHasSamplesFromTheFirstTickToItsDeathOrTheEnd()
        {
            Assert.That(_debrief.Jets.Count, Is.EqualTo(4));
            foreach (var j in _debrief.Jets)
            {
                var s = j.Samples;
                Assert.That(s[0].Tick, Is.EqualTo(0), j.Name);
                int last = j.DeathTick >= 0 ? j.DeathTick : _debrief.Ticks;
                Assert.That(s[^1].Tick, Is.EqualTo(last), j.Name);
                Assert.That(s[^1].Alive, Is.EqualTo(j.DeathTick < 0), j.Name);
                for (int i = 1; i < s.Count; i++)
                {
                    Assert.That(s[i].Tick - s[i - 1].Tick, Is.InRange(1, Debrief.SampleTicks), $"{j.Name} sample {i}");
                    if (i < s.Count - 1) Assert.That(s[i].Alive, Is.True, $"{j.Name} sample {i}");
                }
            }
            Assert.That(_debrief.Ticks, Is.EqualTo(_replay.Ticks));
        }

        [Test]
        public void ThePictureAtASampledTickIsTheWorldAtThatTick()
        {
            // Play the replay again and compare the world, tick by tick, with the debrief's lookup.
            int compared = 0;
            void Compare(World w)
            {
                if (w.Ticks % Debrief.SampleTicks != 0) return;
                var p = _debrief.AtTick(w.Ticks);
                foreach (var a in w.Aircraft)
                {
                    var t = _debrief.Jets[a.Id];
                    if (t.DeathTick >= 0 && w.Ticks > t.DeathTick) { Assert.That(p.Jets[a.Id].Alive, Is.False); continue; }
                    var j = p.Jets[a.Id];
                    Assert.That(j.Position, Is.EqualTo(a.Position), $"{a.Name} at tick {w.Ticks}");
                    Assert.That(j.Rotation, Is.EqualTo(a.Rotation));
                    Assert.That(j.Speed, Is.EqualTo(a.Speed));
                    Assert.That(j.G, Is.EqualTo(a.LoadFactor));
                    Assert.That(j.Energy, Is.EqualTo(a.EnergyHeight));
                    Assert.That(j.Height, Is.EqualTo(a.Altitude));
                    Assert.That(j.Alive, Is.EqualTo(a.Alive));
                    compared++;
                }
                foreach (var m in w.Missiles)
                {
                    var hit = p.Missiles.Where(x => x.Missile.Id == m.Id).ToList();
                    Assert.That(hit.Count, Is.EqualTo(1), $"missile {m.Id} at tick {w.Ticks}");
                    if (hit[0].Missile.LaunchTick != w.Ticks || w.Ticks % Debrief.SampleTicks == 0)
                        Assert.That(hit[0].Position, Is.EqualTo(m.Position));
                }
            }
            var play = _replay.Play(Terrain.Shared, Compare, Compare);
            Assert.That(play.Held, Is.True);
            Assert.That(compared, Is.GreaterThan(1000));
        }

        [Test]
        public void BetweenSamplesThePictureLiesBetweenItsNeighbours()
        {
            foreach (var j in _debrief.Jets)
            {
                for (int i = 1; i < j.Samples.Count; i++)
                {
                    var a = j.Samples[i - 1];
                    var b = j.Samples[i];
                    if (b.Tick - a.Tick < 2) continue;
                    double mid = (a.Tick + b.Tick) / 2.0 + 0.25;
                    var m = _debrief.JetAt(j.Id, mid);
                    Between(m.Position.X, a.Position.X, b.Position.X);
                    Between(m.Position.Y, a.Position.Y, b.Position.Y);
                    Between(m.Position.Z, a.Position.Z, b.Position.Z);
                    Between(m.Speed, a.Speed, b.Speed);
                    Between(m.G, a.G, b.G);
                    Between(m.Energy, a.Energy, b.Energy);
                    Assert.That(m.Alive, Is.True, "alive until the sample of its death");
                    Assert.That(Quaternion.Dot(m.Rotation, a.Rotation) > 0.9f || Quaternion.Dot(m.Rotation, b.Rotation) > 0.9f, Is.True);
                }
            }
            // And in seconds: the same lookup, by time.
            var byTime = _debrief.At(10f);
            var byTick = _debrief.AtTick(10 * SimConfig.TickRate);
            Assert.That(Vector3.Distance(byTime.Jets[0].Position, byTick.Jets[0].Position), Is.LessThan(0.01f));
        }

        private static void Between(float v, float a, float b)
        {
            float lo = MathF.Min(a, b), hi = MathF.Max(a, b), eps = 1e-3f * MathF.Max(1f, MathF.Max(MathF.Abs(a), MathF.Abs(b)));
            Assert.That(v, Is.InRange(lo - eps, hi + eps));
        }

        [Test]
        public void GunFireIsGroupedIntoBurstsWithEveryHit()
        {
            var bursts = _debrief.Events.Where(e => e.Kind == DebriefEventKind.GunBurst).ToList();
            Assert.That(bursts.Sum(b => b.Hits), Is.EqualTo(_gunHits));
            Assert.That(bursts, Is.Not.Empty);
            foreach (var b in bursts)
            {
                Assert.That(b.Rounds, Is.GreaterThan(0));
                Assert.That(b.EndTick, Is.GreaterThanOrEqualTo(b.Tick));
                Assert.That(b.Text, Does.Contain("fired"));
            }
            // Two bursts from the same gun are more than the gap apart.
            foreach (var g in bursts.GroupBy(b => b.ActorId))
            {
                var list = g.OrderBy(b => b.Tick).ToList();
                for (int i = 1; i < list.Count; i++) Assert.That(list[i].Tick - list[i - 1].EndTick, Is.GreaterThan(Debrief.BurstGapTicks));
            }
            Assert.That(_debrief.Events.Count(e => e.Kind == DebriefEventKind.MissileLaunch), Is.EqualTo(_launches));
            Assert.That(_debrief.MissileTracks.Count, Is.LessThanOrEqualTo(_launches));
            Assert.That(_debrief.Events.Select(e => e.Tick), Is.Ordered);
            Assert.That(_debrief.Events.Last().Kind, Is.EqualTo(DebriefEventKind.MatchOver));
        }

        [Test]
        public void MissileTracksRunFromLaunchToEnd()
        {
            Assert.That(_debrief.MissileTracks, Is.Not.Empty);
            foreach (var m in _debrief.MissileTracks)
            {
                Assert.That(m.Samples[0].Tick, Is.EqualTo(m.LaunchTick));
                Assert.That(m.Samples[^1].Tick, Is.EqualTo(m.EndTick));
                for (int i = 1; i < m.Samples.Count; i++) Assert.That(m.Samples[i].Tick, Is.GreaterThan(m.Samples[i - 1].Tick));
                if (m.ShooterId == SamSites.ShooterId) continue; // a truck's, and nobody's
                Assert.That(_debrief.Jets[m.ShooterId].Team, Is.Not.EqualTo(_debrief.Jets[m.TargetId].Team));
            }
        }

        [Test]
        public void ACutShortReplayGivesTheReasonNotAnException()
        {
            var bytes = _replay.ToBytes();
            var cut = bytes.Take(bytes.Length / 2).ToArray();
            Assert.That(Debrief.TryBuild(cut, Terrain.Shared, out var d, out string error), Is.False);
            Assert.That(d, Is.Null);
            Assert.That(error, Does.Contain("cut short").Or.Contain("corrupt"));

            Assert.That(Debrief.TryBuild(new byte[] { 1, 2, 3 }, Terrain.Shared, out _, out error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void AnotherBuildsReplayIsRefusedWithTheReason()
        {
            var other = Replay.FromBytes(_replay.ToBytes());
            other.Commit = "0123456789ab";
            Assert.That(Debrief.TryBuild(other, Terrain.Shared, out var d, out string error), Is.False);
            Assert.That(d, Is.Null);
            Assert.That(error, Does.Contain("0123456789ab").And.Contain("same build"));

            // Through bytes too: the commit is in the header.
            Assert.That(Debrief.TryBuild(other.ToBytes(), Terrain.Shared, out _, out error), Is.False);
            Assert.That(error, Does.Contain("same build"));
        }

        [Test]
        public void An8Minute4v4StaysSmall()
        {
            // The bound, not a match: 8 jets sampled every SampleTicks for 8 minutes, at the struct's size.
            long ticks = (long)(8 * 60 * SimConfig.TickRate);
            long bytes = 8 * (ticks / Debrief.SampleTicks + 2) * System.Runtime.CompilerServices.Unsafe.SizeOf<JetSample>();
            Assert.That(bytes, Is.LessThan(4L * 1024 * 1024));
        }
    }
}
