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
    /// <summary>The final kill's replay: what is taped, which endings have one, and that it shows what happened.</summary>
    public class KillReplayTests
    {
        private sealed class Flown
        {
            public World World;
            public KillTape Tape = new KillTape();
            public Dictionary<int, Snapshot> Truth = new Dictionary<int, Snapshot>();
            public SimEvent LastKill;
            public MatchStart Start;
            public World Stage() => MatchSetup.Create(Start, Terrain.Shared);
        }

        private static Flown Fly(int seed, int size, int level)
        {
            var f = new Flown { Start = new MatchStart { Seed = seed, TeamSize = size, Level = level, Plan = new[] { -1, 0 }, Tuning = Tuning.ShareForMatch() } };
            f.World = MatchSetup.Create(f.Start, Terrain.Shared);
            while (f.World.State == MatchState.Running)
            {
                f.World.Tick(SimConfig.Dt);
                f.Tape.Capture(f.World);
                f.Truth[f.World.Ticks] = Snapshot.Capture(f.World, f.World.Ticks);
                // Two on one tick (a mid-air is one each): the first, a shot before a crash, as KillTape.FinalKill picks it.
                bool first = true;
                foreach (var e in f.World.Events)
                    if (e.Type == SimEventType.Kill && (first || (e.ActorId >= 0 && f.LastKill.ActorId < 0))) { f.LastKill = e; first = false; }
                f.World.Events.Clear();
            }
            return f;
        }

        private static List<Flown> _matches;

        /// <summary>A handful of matches to their end, shared by the tests: missile and gun kills among them.</summary>
        [OneTimeSetUp]
        public void FlyMatches()
        {
            var flown = new Flown[12];
            System.Threading.Tasks.Parallel.For(0, flown.Length, i => flown[i] = Fly(360 + i, 1 + i % 3, BotLevels.Default));
            _matches = flown.ToList();
            // Missiles end nearly every match between Medium bots; Hard ones beat most missiles, so fly those until one ends by guns.
            for (int seed = 372; seed < 408 && !Replays().Any(x => x.Replay.KillerId >= 0 && x.Replay.MissileId < 0); seed++) _matches.Add(Fly(seed, 1, 2));
        }

        private static IEnumerable<(Flown Match, KillReplay Replay)> Replays()
        {
            foreach (var m in _matches) if (m.Tape.Cut(m.Stage()) is KillReplay r) yield return (m, r);
        }

        [Test]
        public void MostMatchesEndWithAKillToShow()
        {
            var r = Replays().ToList();
            Assert.That(r.Count, Is.GreaterThanOrEqualTo(6), "replays");
            Assert.That(r.Any(x => x.Replay.MissileId >= 0), "none by missile");
            Assert.That(r.Any(x => x.Replay.KillerId >= 0 && x.Replay.MissileId < 0), "none by guns");
            foreach (var (m, k) in r)
            {
                Assert.That(k.VictimId, Is.EqualTo(m.LastKill.TargetId));
                Assert.That(k.MissileId >= 0, Is.EqualTo((m.LastKill.ActorId >= 0 && m.LastKill.Text.EndsWith("missile")) || m.LastKill.Text.EndsWith(World.SamKill)), m.LastKill.Text);
            }
        }

        [Test]
        public void ItShowsTheMatchAsItWasFlown()
        {
            foreach (var (m, r) in Replays())
            {
                while (!r.Done && r.Tick < r.KillTick - 1.5)
                {
                    r.Advance(SimConfig.Dt);
                    int tick = (int)Math.Round(r.Tick);
                    var truth = m.Truth[tick];
                    foreach (var a in truth.Aircraft)
                        Assert.That(Vector3.Distance(r.Stage.Get(a.Id).Position, a.Position), Is.LessThan(0.5f), $"jet {a.Id} at {tick}");
                    Assert.That(r.Stage.Missiles.Select(x => x.Id), Is.EquivalentTo(truth.Missiles.Select(x => x.Id)), $"missiles at {tick}");
                }
            }
        }

        /// <summary>Offline no round is hit-tested in the past, wherever on the jet it lands: Hard bots hit from ahead and from the side too.</summary>
        [Test]
        public void OfflineTheVictimIsNeverShownInThePast()
        {
            var flown = new Flown[12];
            System.Threading.Tasks.Parallel.For(0, flown.Length, i => flown[i] = Fly(360 + i, 1 + i % 3, 2));
            int guns = 0;
            foreach (var m in flown)
                if (m.Tape.Cut(m.Stage()) is KillReplay r)
                {
                    Assert.That(r.VictimLag, Is.Zero, m.LastKill.Text);
                    if (r.KillerId >= 0 && r.MissileId < 0) guns++;
                }
            Assert.That(guns, Is.GreaterThan(3), "gun kills");
        }

        [Test]
        public void TheVictimGoesDownAtTheKillAndTheHitIsShown()
        {
            foreach (var (m, r) in Replays())
            {
                bool kill = false, hit = false;
                while (!r.Done)
                {
                    r.Advance(0.01f);
                    var victim = r.Stage.Get(r.VictimId);
                    Assert.That(victim.Alive, Is.EqualTo(r.Tick < r.KillTick));
                    foreach (var e in r.Passed)
                    {
                        kill |= e.Type == SimEventType.Kill && e.TargetId == r.VictimId;
                        hit |= (e.Type == SimEventType.GunHit || e.Type == SimEventType.MissileHit) && e.TargetId == r.VictimId;
                    }
                }
                Assert.That(kill, "no kill passed");
                if (m.LastKill.ActorId >= 0) Assert.That(hit, "no hit passed");
            }
        }

        [Test]
        public void TheCameraKeepsTheVictimAndTheShooterInThePicture()
        {
            foreach (var (_, r) in Replays())
            {
                r.Advance((float)(r.StartTick - r.Tick) * SimConfig.Dt);
                Vector3? eye = null;
                while (!r.Done)
                {
                    r.Advance(1f / 60f * KillReplay.Speed);
                    var v = r.Camera();
                    float half = v.Fov * 0.5f;
                    float Off(int id) => MathF.Acos(SimMath.Clamp(Vector3.Dot(Vector3.Normalize(r.Stage.Get(id).Position - v.Eye), v.Look), -1f, 1f)) * 180f / MathF.PI;
                    if (r.Tick < r.KillTick) Assert.That(Off(r.VictimId), Is.LessThan(half), $"victim at {r.Tick}");
                    if (r.KillerId >= 0 && r.Tick < r.KillTick) Assert.That(Off(r.KillerId), Is.LessThan(half * 1.6f), $"shooter at {r.Tick}"); // the picture is 1.78 times as wide as high
                    Assert.That(v.Eye.Y, Is.GreaterThan(r.Stage.Surface(v.Eye)));
                    if (eye is Vector3 was) Assert.That(Vector3.Distance(was, v.Eye), Is.LessThan(15f), $"camera jumped at {r.Tick}");
                    eye = v.Eye;
                }
            }
        }

        private static KillTape TapeOf(params SimEvent[] last)
        {
            var w = MatchSetup.Create(new MatchStart { Seed = 5, TeamSize = 1, Tuning = Tuning.ShareForMatch() }, Terrain.Shared);
            var tape = new KillTape();
            for (int i = 0; i < 180; i++) { w.Tick(SimConfig.Dt); w.Events.Clear(); tape.Capture(w); }
            w.Ticks++;
            w.State = MatchState.Over;
            foreach (var e in last) { var x = e; x.Time = w.Time; w.Events.Add(x); }
            tape.Capture(w);
            return tape;
        }

        private static SimEvent Down(int target, string how, int by = -1) => new SimEvent { Type = SimEventType.Kill, ActorId = by, TargetId = target, Text = $"Jet [Red] {how}" };

        [Test]
        public void TimeRunningOutHasNoReplay()
        {
            Assert.That(TapeOf().FinalKill(out _), Is.False, "time ran out");
            Assert.That(TapeOf(Down(1, World.SamKill)).FinalKill(out _), "a SAM site's missile is there to see");
        }

        [Test]
        public void CrashesAndMidAirsHaveOne()
        {
            Assert.That(TapeOf(Down(1, "hit the ground")).FinalKill(out var crash));
            Assert.That(crash.TargetId, Is.EqualTo(1));
            var start = new MatchStart { Seed = 5, TeamSize = 1, Tuning = Tuning.ShareForMatch() };
            var r = TapeOf(Down(0, "collided with B"), Down(1, "collided with A")).Cut(MatchSetup.Create(start, Terrain.Shared));
            Assert.That((r.VictimId, r.KillerId), Is.EqualTo((0, 1)));
        }

        [Test]
        public void AShotCountsBeforeACrashOnTheSameTick()
        {
            Assert.That(TapeOf(Down(0, "hit the ground"), Down(1, "guns", by: 0)).FinalKill(out var k));
            Assert.That(k.TargetId, Is.EqualTo(1));
        }

        [Test]
        public void TheTapeKeepsOnlyTheEnd()
        {
            foreach (var m in _matches)
                Assert.That(m.Tape.Shots.Count, Is.LessThanOrEqualTo(KillTape.KeepTicks + 1));
        }

        /// <summary>A client on a bad link: its replay, from the snapshots that came, is the host's match to within a metre or so.</summary>
        [Test]
        public void AClientsTapeShowsTheSameKill()
        {
            var match = new NetMatch(1, 7, 0.05f, 0.01f, 0.05f, Terrain.Shared);
            var tape = new KillTape();
            match.Clients[0].Tape = tape;
            var truth = new Dictionary<int, Vector3[]>();
            var end = new List<SimEvent>();
            while (match.Running)
            {
                // Step clears the events, so watch who dies from outside: a kill's event as the host would send it.
                var alive = match.Server.Aircraft.Select(a => a.Alive).ToArray();
                match.Step();
                truth[match.Server.Ticks] = match.Server.Aircraft.Select(a => a.Position).ToArray();
                foreach (var a in match.Server.Aircraft)
                    if (alive[a.Id] && !a.Alive) end.Add(new SimEvent { Type = SimEventType.Kill, ActorId = 1 - a.Id, TargetId = a.Id, Time = match.Server.Time, Position = a.Position, Text = a.DeathCause });
            }
            if (end.Count == 0) Assert.Ignore("this seed ended without a kill");
            foreach (var e in end) tape.Add(e);
            tape.Add(Snapshot.FromBytes(Snapshot.Capture(match.Server, match.Server.Ticks).ToBytes(0, 0))); // the host repeats the last one until it is in
            var r = tape.Cut(MatchSetup.Create(new MatchStart { Seed = 7, TeamSize = 1, Tuning = Tuning.ShareForMatch() }, Terrain.Shared));
            Assert.That(r, Is.Not.Null);
            while (r.Tick < r.KillTick - 1.5)
            {
                r.Advance(SimConfig.Dt);
                var at = truth[(int)Math.Round(r.Tick)];
                for (int i = 0; i < at.Length; i++) Assert.That(Vector3.Distance(r.Stage.Get(i).Position, at[i]), Is.LessThan(1.5f), $"jet {i} at {r.Tick}");
            }
        }
    }
}
