using System.Collections.Generic;
using System.Linq;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>What the debrief's follow view lets be heard: every event of the match once, none of what a jump skipped, and the cockpit as it was.</summary>
    public class DebriefEarsTests
    {
        private const float Frame = 1f / 50f; // not the match's own step
        private static Replay _replay;
        private static Debrief _debrief;
        private DebriefWorld _world;
        private DebriefPlayer _player;
        private DebriefEars _ears;

        [OneTimeTearDown]
        public void PutTheGunBack() => Tuning.Reset("Gun");

        [OneTimeSetUp]
        public void RecordMatch()
        {
            T.OldGun(); // the seed is picked for a match with gun hits in it
            var start = new MatchStart { Seed = 49, TeamSize = 2, Plan = new[] { -1, 0 }, Tuning = Tuning.ExportShared() };
            var w = MatchSetup.Create(start, Terrain.Shared);
            var rec = new ReplayRecorder(start, w);
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                rec.Capture();
                w.Events.Clear();
            }
            _replay = Replay.FromBytes(rec.Finish(null).ToBytes());
            _debrief = Debrief.Build(_replay, Terrain.Shared);
        }

        [SetUp]
        public void Open()
        {
            _world = new DebriefWorld(_debrief);
            _player = new DebriefPlayer(_debrief);
            _ears = new DebriefEars();
            Step();
        }

        /// <summary>One frame of the viewer; returns how many events it let be heard.</summary>
        private int Step(bool watching = false)
        {
            _player.Advance(Frame);
            _world.Show(_player.Time);
            _ears.Tick(_player, _world, Frame, watching);
            return _ears.Heard.Count;
        }

        private static float Busy => _debrief.SimEvents.First(e => e.Event.Type == SimEventType.GunHit).Tick / SimConfig.TickRate;

        [Test]
        public void PlayedThroughEveryEventIsHeardOnceAndTheLastOnesRingOut()
        {
            Assert.That(_ears.On, Is.False, "it opens paused");
            var heard = new List<SimEvent>();
            _player.SetSpeed(2f);
            _player.Play();
            while (_player.Playing) { Step(); heard.AddRange(_ears.Heard); }
            Assert.That(heard.Where(e => e.Type != SimEventType.Sweep), Is.EqualTo(_debrief.SimEvents.Select(e => e.Event)));
            Assert.That(heard.Count(e => e.Type == SimEventType.Sweep), Is.EqualTo(_debrief.Sweeps.Count).And.GreaterThan(0));
            Assert.That((_ears.On, _ears.Playing, _ears.Cut), Is.EqualTo((true, false, false)), "at the end only what was sounding goes on");
            _player.Step(-5f);
            Step();
            Assert.That((_ears.On, _ears.Cut), Is.EqualTo((false, true)));
        }

        [Test]
        public void AJumpOrAnotherJetCutsWhatSoundsAndSetsNothingOff()
        {
            _player.Play();
            Step();
            Step();
            Assert.That((_ears.On, _ears.Cut), Is.EqualTo((true, false)));
            _player.Seek(Busy + 5f);
            Assert.That((Step(), _ears.Cut), Is.EqualTo((0, true)), "forward over a gun hit");
            Step();
            Assert.That(_ears.Cut, Is.False);
            _player.Seek(Busy - 0.5f);
            Assert.That((Step(), _ears.Cut), Is.EqualTo((0, true)), "back");
            _player.CycleJet(1);
            Assert.That((Step(), _ears.Cut), Is.EqualTo((0, true)), "another jet");
            Assert.That(_ears.Me.Id, Is.EqualTo(_player.FollowJet));
        }

        [Test]
        public void PausedFastOrFromAboveNothingIsHeard()
        {
            _player.Seek(Busy - 1f);
            _player.Play();
            Step();
            Assert.That(_ears.On, Is.True);
            _player.Pause();
            Step();
            Assert.That((_ears.On, _ears.Cut), Is.EqualTo((false, true)));
            _player.Play();
            _player.SetSpeed(4f);
            for (int i = 0; i < 50; i++) Assert.That((Step(), _ears.On), Is.EqualTo((0, false)), "4x");
            _player.SetSpeed(1f);
            _player.Camera = DebriefCamera.TopDown;
            Assert.That((Step(), _ears.On), Is.EqualTo((0, false)), "top-down");
            _player.Camera = DebriefCamera.Follow;
            Assert.That((Step(), _ears.On), Is.EqualTo((0, true)), "back in the seat");
        }

        [Test]
        public void AFriendsClockPutRightToTheHostsHearsEachEventOnce()
        {
            var heard = new List<SimEvent>();
            _player.Play();
            int cuts = 0;
            for (int i = 0; _player.Playing; i++)
            {
                if (i % 100 == 50) _player.Seek(_player.Time + (i % 200 == 50 ? 0.4f : -0.4f));
                Step(watching: true);
                heard.AddRange(_ears.Heard);
                if (_ears.Cut) cuts++;
            }
            Assert.That(heard.Where(e => e.Type != SimEventType.Sweep), Is.EqualTo(_debrief.SimEvents.Select(e => e.Event)));
            Assert.That(cuts, Is.EqualTo(1), "only when it started");
        }

        /// <summary>Between the frames kept too: the trigger and the flares left are what the gun and the count-down marks go by.</summary>
        [Test]
        public void TheTriggerAndTheFlaresAreTheMatchsAtEveryTick()
        {
            int held = 0, dropped = 0;
            _replay.Play(Terrain.Shared, w =>
            {
                _world.Show(w.Ticks / SimConfig.TickRate);
                foreach (var a in w.Aircraft)
                {
                    var b = _world.World.Aircraft[a.Id];
                    if (!a.Alive || !b.Alive) continue;
                    Assert.That(b.Input.FireGun, Is.EqualTo(a.Input.FireGun), $"tick {w.Ticks} jet {a.Id}: trigger");
                    Assert.That(b.Flares, Is.EqualTo(a.Flares), $"tick {w.Ticks} jet {a.Id}: flares");
                    if (a.Input.FireGun) held++;
                    if (a.Flares < a.Def.Flares) dropped++;
                }
            });
            Assert.That((held > 0, dropped > 0), Is.EqualTo((true, true)), "the seeded match should have both");
        }
    }
}
