using System;
using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Replays (issue #65): a match recorded as its start and every jet's input per tick plays back with the same state
    /// hash on every tick, after a round trip through bytes, with no bot brain running.
    /// </summary>
    public class ReplayTests
    {
        private sealed class Run
        {
            public readonly List<ulong> Hashes = new List<ulong>();
            public int Shots, Flares, Rounds, Kills;
        }

        private static MatchStart Start(int seed, int size) => new MatchStart { Seed = seed, TeamSize = size, Plan = new[] { -1, 0 }, Tuning = Tuning.ExportShared() };

        private static void Fly(World w, Run run, int maxTicks, Action afterTick)
        {
            run.Hashes.Add(StateHash.Of(w));
            for (int i = 0; i < maxTicks && w.State == MatchState.Running; i++)
            {
                w.Tick(SimConfig.Dt);
                afterTick?.Invoke();
                run.Hashes.Add(StateHash.Of(w));
                foreach (var e in w.Events)
                {
                    if (e.Type == SimEventType.MissileLaunched) run.Shots++;
                    if (e.Type == SimEventType.Flares) run.Flares++;
                    if (e.Type == SimEventType.Kill) run.Kills++;
                }
                run.Rounds = Math.Max(run.Rounds, w.Bullets.Count);
                w.Events.Clear();
            }
        }

        private static Replay Record(MatchStart s, Run run)
        {
            var w = MatchSetup.Create(s, Terrain.Shared);
            var rec = new ReplayRecorder(s, w);
            Fly(w, run, int.MaxValue, rec.Capture);
            return rec.Replay;
        }

        private static Run Play(Replay r)
        {
            var run = new Run();
            Fly(r.Build(Terrain.Shared), run, r.Ticks, null);
            return run;
        }

        private static int FirstDifference(List<ulong> a, List<ulong> b)
        {
            for (int i = 0; i < Math.Min(a.Count, b.Count); i++) if (a[i] != b[i]) return i;
            return a.Count == b.Count ? -1 : Math.Min(a.Count, b.Count);
        }

        private static Replay _recorded;
        private static Run _original;
        private static byte[] _bytes;

        /// <summary>One seeded 2v2 recorded to the end, shared by the tests (a whole match takes a while to fly).</summary>
        [OneTimeSetUp]
        public void RecordMatch()
        {
            _original = new Run();
            _recorded = Record(Start(4242, 2), _original);
            _bytes = _recorded.ToBytes();
        }

        [Test]
        public void ARecordedMatchPlaysBackBitForBit()
        {
            var o = _original;
            int jetTicks = _recorded.Inputs.Sum(j => j.Count);
            float perJetMinute = _bytes.Length / (jetTicks / (60f * SimConfig.TickRate));
            TestContext.WriteLine($"REPORT replay: {_recorded.Ticks} ticks ({_recorded.Ticks / SimConfig.TickRate:0} s), {o.Shots} missiles, {o.Flares} flare drops, " +
                                  $"up to {o.Rounds} rounds in the air, {o.Kills} kills; {_bytes.Length} bytes, {perJetMinute:0} bytes per jet per minute");
            Assert.That(o.Shots, Is.GreaterThan(0), "missiles flew");
            Assert.That(o.Flares, Is.GreaterThan(0), "flares were dropped");
            Assert.That(o.Rounds, Is.GreaterThan(0), "the guns fired");

            var loaded = Replay.FromBytes(_bytes);
            Assert.That(loaded.Ticks, Is.EqualTo(_recorded.Ticks));
            var played = Play(loaded);
            int at = FirstDifference(o.Hashes, played.Hashes);
            Assert.That(at, Is.EqualTo(-1), $"playback parts from the match at tick {at}");
            Assert.That(played.Shots, Is.EqualTo(o.Shots));
            Assert.That(played.Kills, Is.EqualTo(o.Kills));
        }

        [Test]
        public void OneChangedInputDiverges()
        {
            var r = Replay.FromBytes(_bytes);
            const int tick = 100;
            var c = r.Inputs[0][tick];
            c.Pitch = c.Pitch + 0.05f;
            r.Inputs[0][tick] = c;
            var played = Play(r);
            // Input k is flown in tick k + 1, and the hash holds the stick, so it parts on exactly that tick.
            Assert.That(FirstDifference(_original.Hashes, played.Hashes), Is.EqualTo(tick + 1));
        }

        [Test]
        public void AnotherVersionIsRefused()
        {
            var bytes = (byte[])_bytes.Clone();
            bytes[4] = (byte)(Replay.Version + 1); // the version follows the 4-byte magic
            var e = Assert.Throws<ReplayException>(() => Replay.FromBytes(bytes));
            Assert.That(e.Message, Does.Contain("version"));
        }

        [Test]
        public void BrokenBytesAreRefused()
        {
            Assert.Throws<ReplayException>(() => Replay.FromBytes(_bytes.Take(_bytes.Length / 2).ToArray()));
            Assert.Throws<ReplayException>(() => Replay.FromBytes(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
        }

        [Test]
        public void OtherTuningIsRefused()
        {
            var t = Tuning.All.First(x => !x.Local && x.Key.StartsWith("Missile."));
            float old = t.Get();
            try
            {
                t.Set(old + t.Step);
                var e = Assert.Throws<ReplayException>(() => Replay.FromBytes(_bytes).Build(Terrain.Shared));
                Assert.That(e.Message, Does.Contain("tuning"));
            }
            finally
            {
                t.Apply(old);
            }
            Assert.DoesNotThrow(() => Replay.FromBytes(_bytes).Build(Terrain.Shared), "the same tuning plays again");
        }
    }
}
