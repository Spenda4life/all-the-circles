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
            return rec.Finish(null); // offline: no seat changes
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
        public void AStartCarryingALoadoutTheGameNoLongerFliesStillLoadsAndPlays()
        {
            // #163: a start (an older build's lobby, a replay) can carry pylons a match no longer gives; they still build and play.
            var old = Loadouts.Of(Store.Jammer, Store.Jammer);
            var s = Start(77, 1);
            s.Humans.Add(new MatchHuman { PlayerId = 0, Slot = 0, Name = "Old", Outer = old.Outer, Inner = old.Inner });

            var bw = new ByteWriter();
            s.Write(bw);
            var br = new ByteReader(bw.Buffer, bw.Length);
            var read = MatchStart.Read(ref br);
            Assert.That(br.Ok, Is.True);
            Assert.That(MatchSetup.Create(read, Terrain.Shared).Get(0).Loadout, Is.SameAs(old), "the match start over the network keeps it");

            var w = MatchSetup.Create(s, Terrain.Shared);
            w.Get(0).Pilot = new BotBrain(5);
            var rec = new ReplayRecorder(s, w);
            var original = new Run();
            Fly(w, original, 1800, rec.Capture);
            var loaded = Replay.FromBytes(rec.Finish(null).ToBytes());
            var back = loaded.Build(Terrain.Shared);
            Assert.That(back.Get(0).Loadout, Is.SameAs(old));
            var played = new Run();
            Fly(back, played, loaded.Ticks, null);
            Assert.That(FirstDifference(original.Hashes, played.Hashes), Is.EqualTo(-1));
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
        public void AnOfflineRecordingHasNoSeatChanges()
        {
            Assert.That(_recorded.Session, Is.Empty);
            Assert.That(Replay.FromBytes(_bytes).Session, Is.Empty);
        }

        [Test]
        public void TheLimiterOffSwitchIsRecorded()
        {
            var r = Replay.FromBytes(_bytes);
            const int tick = 100;
            var c = r.Inputs[0][tick];
            c.OverPull = true;
            r.Inputs[0][tick] = c;
            var back = Replay.FromBytes(r.ToBytes());
            Assert.That(back.Inputs[0][tick].OverPull, Is.True);
            Assert.That(back.Inputs[0][tick - 1].OverPull || back.Inputs[0][tick + 1].OverPull, Is.False, "held only where it was");
        }

        [Test]
        public void TheDesignatedEnemyIsRecordedTickByTick()
        {
            var r = Replay.FromBytes(_bytes);
            var inputs = r.Inputs[0];
            for (int i = 100; i < 103; i++) { var c = inputs[i]; c.Designated = 2; inputs[i] = c; }
            var back = Replay.FromBytes(r.ToBytes()).Inputs[0];
            Assert.That(back.GetRange(99, 5).Select(c => c.Designated), Is.EqualTo(new[] { 0, 2, 2, 2, 0 }));
        }

        [Test]
        public void WhereAPlayerLookedSurvivesTheBytes()
        {
            var r = Replay.FromBytes(_bytes);
            Assert.That(r.Views.Count, Is.EqualTo(r.Inputs.Count));
            Assert.That(r.Views.SelectMany(v => v), Is.All.EqualTo(PilotView.None), "a bot has no HUD");
            Assert.That(r.Views[0].Count, Is.EqualTo(r.Ticks / Replay.ViewTicks + 1));
            var looked = new PilotView { Person = true, Padlock = true, TsdLarge = true, TsdZoom = 2, DesignatedId = 1, Yaw = PilotView.Angle(170.5f), Pitch = PilotView.Angle(-12.25f), Camera = PilotView.HalfMetres(41.5f) };
            r.Views[0][5] = r.Views[0][6] = looked;
            var back = Replay.FromBytes(r.ToBytes());
            for (int j = 0; j < r.Views.Count; j++) Assert.That(back.Views[j], Is.EqualTo(r.Views[j]));
            Assert.That(back.Views[0][6].YawDegrees, Is.EqualTo(170.5f));
            Assert.That(back.Views[0][6].CameraMetres, Is.EqualTo(41.5f));
            Assert.That(back.Views[0][6].TsdZoom, Is.EqualTo(2));
            Assert.That(back.Views[0][6].DesignatedId, Is.EqualTo(1));
        }

        [Test]
        public void AnotherVersionIsRefused()
        {
            Assert.That(Replay.Version, Is.EqualTo(11));
            foreach (int v in new[] { Replay.Version - 1, Replay.Version + 1 }) // 10: before missiles chased flares
            {
                var bytes = (byte[])_bytes.Clone();
                bytes[4] = (byte)v; // the version follows the 4-byte magic
                var e = Assert.Throws<ReplayException>(() => Replay.FromBytes(bytes));
                Assert.That(e.Message, Is.EqualTo($"replay format version {v}; this build plays version {Replay.Version} only"));
            }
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

        // ------------------------------------------------------------------ format 2: checkpoints, build, exact tuning (#94)

        [Test]
        public void EveryCheckpointHoldsOnPlayback()
        {
            var p = Replay.FromBytes(_bytes).Play(Terrain.Shared);
            Assert.That(_recorded.Checkpoints.Count, Is.EqualTo(_recorded.Ticks / Replay.CheckpointTicks + 1), "one at tick 0, then one a second");
            Assert.That(p.Compared, Is.EqualTo(_recorded.Checkpoints.Count));
            Assert.That(p.Held, Is.True, $"checkpoint {p.FirstDiverged} differed");
            Assert.That(p.Events.Count(e => e.Event.Type == SimEventType.Kill), Is.EqualTo(_original.Kills));
        }

        [Test]
        public void AnAlteredInputFailsAtTheFirstCheckpointAfterIt()
        {
            var r = Replay.FromBytes(_bytes);
            const int tick = 100; // flown in tick 101: the checkpoint at tick 120 (second 2) is the first to see it
            var c = r.Inputs[0][tick];
            c.Pitch += 0.05f;
            r.Inputs[0][tick] = c;
            var p = Replay.FromBytes(r.ToBytes()).Play(Terrain.Shared);
            Assert.That(p.FirstDiverged, Is.EqualTo(2));
            Assert.That(p.Compared, Is.GreaterThan(2), "the playback goes on past it");
        }

        [Test]
        public void AnAlteredFingerprintIsRefused()
        {
            var r = Replay.FromBytes(_bytes);
            r.Fingerprint ^= 1;
            var e = Assert.Throws<ReplayException>(() => Replay.FromBytes(r.ToBytes()).Play(Terrain.Shared));
            Assert.That(e.Message, Does.Contain("tuning"));
        }

        [Test]
        public void AVersion1HeaderIsRefused()
        {
            var bytes = (byte[])_bytes.Clone();
            bytes[4] = 1;
            bytes[5] = 0;
            var e = Assert.Throws<ReplayException>(() => Replay.FromBytes(bytes));
            Assert.That(e.Message, Does.Contain("version 1"));
        }

        [Test]
        public void TheBuildCommitAndNamesRoundTrip()
        {
            var r = Replay.FromBytes(_bytes);
            Assert.That(r.Commit, Is.EqualTo(BuildInfo.Commit));
            Assert.That(r.Protocol, Is.EqualTo(NetConfig.ProtocolVersion));
            r.Commit = "0123456789ab-dirty";
            r.Names[1] = "Wing 1";
            var back = Replay.FromBytes(r.ToBytes());
            Assert.That(back.Commit, Is.EqualTo("0123456789ab-dirty"));
            Assert.That(back.Names, Is.EqualTo(r.Names));
            Assert.That(back.Build(Terrain.Shared).Aircraft[1].Name, Is.EqualTo("Wing 1"));
        }

        /// <summary>
        /// A play-test file is recorded with the dev menu's values changed, one of them three steps of 0.1 (not a number "0.###"
        /// text writes back exactly). A process at defaults takes the file's own values and plays it true.
        /// </summary>
        [Test]
        public void AMatchRecordedWithTunedValuesPlaysAtDefaultsAfterImportingThem()
        {
            var steps = Tuning.All.First(x => x.Key == "Threat.Turn drain");
            var big = Tuning.All.First(x => x.Key == "Missile.Max turn (g)");
            Assert.That(steps.Step, Is.EqualTo(0.05f));
            try
            {
                for (int i = 0; i < 3; i++) steps.Set(steps.Get() + steps.Step); // three clicks on the dev menu
                big.Set(big.Get() + 4f);
                var start = Start(777, 2);
                var w = MatchSetup.Create(start, Terrain.Shared);
                var rec = new ReplayRecorder(start, w);
                Fly(w, new Run(), 20 * (int)SimConfig.TickRate, rec.Capture);
                byte[] bytes = rec.Replay.ToBytes();

                Tuning.ImportShared(""); // another PC, at defaults
                var r = Replay.FromBytes(bytes);
                Assert.Throws<ReplayException>(() => r.Build(Terrain.Shared), "not without its own values");
                r.UseItsTuning();
                Assert.That(Replay.TuningFingerprint(), Is.EqualTo(r.Fingerprint), "the exact values came back");
                var p = r.Play(Terrain.Shared);
                Assert.That(p.Compared, Is.EqualTo(21));
                Assert.That(p.Held, Is.True, $"checkpoint {p.FirstDiverged} differed");
            }
            finally { Tuning.ImportShared(""); }
        }

        /// <summary>A change to the shared tuning mid-match stops the recording on the tick before; what was recorded plays true.</summary>
        [Test]
        public void AMidMatchTuningChangeEndsTheRecordingOnTheTickBefore()
        {
            var t = Tuning.All.First(x => x.Key == "Gun.Damage per hit");
            float old = t.Get();
            var start = Start(31337, 1);
            var w = MatchSetup.Create(start, Terrain.Shared);
            var rec = new ReplayRecorder(start, w);
            try
            {
                Fly(w, new Run(), 5 * (int)SimConfig.TickRate, rec.Capture);
                Assert.That(rec.StoppedByTuning, Is.False);
                t.Set(old + t.Step);
                Fly(w, new Run(), 2 * (int)SimConfig.TickRate, rec.Capture);
                Assert.That(rec.StoppedByTuning, Is.True);
                Assert.That(rec.Replay.Ticks, Is.EqualTo(5 * (int)SimConfig.TickRate));
            }
            finally { t.Apply(old); }
            var p = Replay.FromBytes(rec.Replay.ToBytes()).Play(Terrain.Shared);
            Assert.That(p.Compared, Is.EqualTo(6));
            Assert.That(p.Held, Is.True);
        }
    }
}
