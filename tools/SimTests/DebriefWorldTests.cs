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
    /// The world the debrief's follow view draws a player's HUD from: at a sampled tick it is the match's own at that tick,
    /// down to what each jet's team knew and what each warning showed.
    /// </summary>
    public class DebriefWorldTests
    {
        private static Replay _replay;
        private static DebriefWorld _shown;
        private static readonly FlightBody _body = new FlightBody();

        [OneTimeTearDown]
        public void PutTheGunBack() => Tuning.Reset("Gun");

        /// <summary>One seeded 2v2 bot match (it ends with a missile in the air), with jet 0's view written as a person's.</summary>
        [OneTimeSetUp]
        public void RecordMatch()
        {
            T.OldGun(); // the seed is picked for a match with gun hits in it
            var start = new MatchStart { Seed = 49, TeamSize = 2, Plan = new[] { -1, 0 }, Tuning = Tuning.ShareForMatch() };
            var w = MatchSetup.Create(start, Terrain.Shared);
            var rec = new ReplayRecorder(start, w);
            while (w.State == MatchState.Running)
            {
                w.Get(0).PilotView = new PilotView { Person = true, TsdZoom = -1, DesignatedId = 2, Yaw = PilotView.Angle(w.Ticks) };
                w.Tick(SimConfig.Dt);
                rec.Capture();
                w.Events.Clear();
            }
            _replay = Replay.FromBytes(rec.Finish(null).ToBytes());
            _shown = new DebriefWorld(Debrief.Build(_replay, Terrain.Shared));
        }

        private static void Near(Vector3 a, Vector3 b, float by, string what) => Assert.That((a - b).Length(), Is.LessThanOrEqualTo(by), what);

        [Test]
        public void AtASampledTickItIsTheMatch()
        {
            var seen = new Dictionary<string, int>();
            void Saw(string what, int n) => seen[what] = seen.GetValueOrDefault(what) + n;
            _replay.Play(Terrain.Shared, w =>
            {
                if (w.Ticks % Debrief.SampleTicks != 0) return;
                _shown.Show(w.Ticks / SimConfig.TickRate);
                var s = _shown.World;
                string at = $"tick {w.Ticks}";
                foreach (var a in w.Aircraft)
                {
                    var b = s.Aircraft[a.Id];
                    Assert.That(b.Alive, Is.EqualTo(a.Alive), at);
                    if (!a.Alive) continue;
                    string who = $"{at} jet {a.Id}";
                    Near(b.Position, a.Position, 0.1f, who);
                    Near(b.Velocity, a.Velocity, 0.1f, who);
                    Assert.That(b.Health, Is.EqualTo(a.Health), who);
                    Assert.That(_shown.Fly(a.Id, w.Ticks / SimConfig.TickRate, _body), Is.EqualTo(1f - a.Health / a.Def.Health).Within(0.001f), who + ": how much it smokes");
                    Saw("hurt jets", a.Health < a.Def.Health ? 1 : 0);
                    Assert.That(b.LoadFactor, Is.EqualTo(a.LoadFactor).Within(0.01f), who);
                    Assert.That(b.Body.Mach, Is.EqualTo(a.Body.Mach).Within(0.002f), who);
                    Assert.That((b.Missiles, b.Flares, b.RadarOn), Is.EqualTo((a.Missiles, a.Flares, a.RadarOn)), who);
                    Assert.That(b.KnownContacts, Is.EquivalentTo(a.KnownContacts), who + ": the enemies it could see");
                    Assert.That(b.LockOnMe, Is.EqualTo(a.LockOnMe).Within(0.5f), who + ": the lock arc");
                    Saw("contacts", a.KnownContacts.Count);
                    Saw("lock", a.LockOnMe > 0f ? 1 : 0);
                }
                Assert.That(s.Missiles.Select(m => m.Id), Is.EquivalentTo(w.Missiles.Select(m => m.Id)), at);
                foreach (var m in w.Missiles)
                {
                    var n = s.Missiles.First(x => x.Id == m.Id);
                    Near(n.Position, m.Position, 0.5f, at + " missile");
                    Assert.That((n.TargetId, n.Detected), Is.EqualTo((m.TargetId, m.Detected)), at + " missile");
                    Assert.That(n.Lock, Is.EqualTo(m.Lock).Within(0.01f), at + ": the missile's lock bar");
                    Saw("missiles", 1);
                }
                Assert.That(s.Bullets.Count, Is.EqualTo(w.Bullets.Count), at);
                foreach (var b in w.Bullets)
                {
                    Near(s.Bullets.First(x => x.OwnerId == b.OwnerId && x.Serial == b.Serial).Position, b.Position, 0.5f, at + " round");
                    Saw("rounds", 1);
                }
                Assert.That(s.Flares.Select(f => f.Id), Is.EquivalentTo(w.Flares.Select(f => f.Id)), at);
                foreach (var f in w.Flares) { Near(s.Flares.First(x => x.Id == f.Id).Position, f.Position, 0.5f, at + " flare"); Saw("flares", 1); }
            });
            foreach (string what in new[] { "contacts", "lock", "missiles", "rounds", "flares", "hurt jets" })
                Assert.That(seen.GetValueOrDefault(what), Is.GreaterThan(0), $"the seeded match should have {what} to compare");
        }

        [Test]
        public void TheTimeMarkerStartsWhereItDidForThePlayer()
        {
            // The debrief has a missile's lock at its next sample, up to SampleTicks later, and one late flare pair takes off
            // dozens at once: it must be a lock the missile had in that time.
            var first = new Dictionary<int, (float Age, float Least, float Most)>();
            int compared = 0;
            _replay.Play(Terrain.Shared, w =>
            {
                foreach (var a in w.Aircraft) foreach (var m in a.AllIncoming) first.TryAdd(m.Id, (m.Age, m.Lock, m.Lock));
                foreach (var m in w.Missiles)
                    if (first.TryGetValue(m.Id, out var f) && m.Age <= f.Age + (Debrief.SampleTicks + 0.5f) * SimConfig.Dt)
                        first[m.Id] = (f.Age, Math.Min(f.Least, m.Lock), Math.Max(f.Most, m.Lock));
                if (w.Ticks % Debrief.SampleTicks != 0) return;
                _shown.Show(w.Ticks / SimConfig.TickRate);
                foreach (var m in _shown.World.Missiles)
                {
                    if (!first.TryGetValue(m.Id, out var at) || m.Warned is not { } warned) continue;
                    Assert.That(warned.Age, Is.EqualTo(at.Age).Within(Debrief.SampleTicks * SimConfig.Dt + 0.01f), $"missile {m.Id}: age");
                    Assert.That(warned.Lock, Is.InRange(at.Least - 0.5f, at.Most + 0.5f), $"missile {m.Id}: lock");
                    compared++;
                }
            });
            Assert.That(compared, Is.GreaterThan(0));
        }

        [Test]
        public void ThePlayersViewTurnsSmoothlyAndABotHasNone()
        {
            var v = _shown.ViewOf(0, 9.5f / SimConfig.TickRate); // between two samples, 6 ticks apart
            Assert.That(v.Person, Is.True);
            Assert.That(v.DesignatedId, Is.EqualTo(2));
            Assert.That(v.YawDegrees, Is.EqualTo(8.5f).Within(0.6f)); // written before the tick it is stored after
            Assert.That(_shown.ViewOf(0, 0f).Person, Is.True, "from the first moment");
            Assert.That(MathF.Abs(_shown.ViewOf(0, 181f / SimConfig.TickRate).YawDegrees), Is.EqualTo(180f).Within(1f), "through dead astern the short way");
            Assert.That(_shown.ViewOf(1, 5f), Is.EqualTo(PilotView.None));
        }

        [Test]
        public void ALostTargetRunsOnFromWhereTheTeamLastSawIt()
        {
            int held = 0, lost = 0;
            var last = new Dictionary<int, (Vector3 P, Vector3 V, int Tick)>();
            foreach (var f in _shown.Debrief.Frames)
            {
                _shown.Show(f.Tick / SimConfig.TickRate);
                var me = _shown.World.Get(0);
                var foe = _shown.World.Get(2);
                if (!me.Alive || !foe.Alive) break;
                bool known = me.KnownContacts.Contains(2);
                if (known) last[2] = (foe.Position, foe.Velocity, f.Tick);
                bool any = _shown.Designated(me, 2, out var at, out bool gone);
                Assert.That(any, Is.EqualTo(last.ContainsKey(2)), "nothing to show before it was ever seen");
                if (!any) continue;
                Assert.That(gone, Is.EqualTo(!known));
                var (p, v, t) = last[2];
                Near(at, p + v * (f.Tick - t) * SimConfig.Dt, 1f, $"tick {f.Tick}");
                if (gone) lost++; else held++;
            }
            Assert.That(held, Is.GreaterThan(0));
            TestContext.WriteLine($"held {held}, lost {lost}");
        }

        [Test]
        public void TheFeedIsTheOnePlayersOwn()
        {
            var feed = new List<string>();
            var kill = _shown.Debrief.SimEvents.First(e => e.Event.Type == SimEventType.Kill && e.Event.ActorId >= 0 && e.Event.ActorId != e.Event.TargetId);
            float after = kill.Tick / SimConfig.TickRate + 0.1f;
            _shown.News(kill.Event.ActorId, after, feed, out var toast, out _, out _);
            Assert.That(toast.Toast, Is.EqualTo("KILL"));
            Assert.That(feed, Does.Contain(HudNews.Line(kill.Event.Time, kill.Event.Text)));
            _shown.News(kill.Event.TargetId, after, feed, out toast, out _, out _);
            Assert.That(toast.Toast, Is.Not.EqualTo("KILL"));
            _shown.News(kill.Event.ActorId, 0f, feed, out toast, out _, out _);
            Assert.That(feed, Is.Empty);
        }
    }
}
