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
    /// <summary>Every jet for itself: the start, who counts as an enemy, how it ends, and the same match over the wire and from a replay.</summary>
    [TestFixture]
    public class FreeForAllTests
    {
        private static MatchStart Start(int jets, int seed = 77) => new MatchStart { Seed = seed, FreeForAll = jets, Tuning = Tuning.ShareForMatch() };

        private static World Parked(int jets)
        {
            var w = MatchSetup.Create(Start(jets), null);
            foreach (var a in w.Aircraft) { a.Pilot = null; a.Frozen = true; }
            return w;
        }

        private static void Down(World w, params int[] ids)
        {
            foreach (int id in ids) w.Get(id).Alive = false;
        }

        [Test]
        public void EveryoneStartsLevelRoundACircleFacingItsMiddle([Values(3, 5, 8)] int jets)
        {
            var w = MatchSetup.Create(Start(jets), null);
            Assert.That(w.FreeForAll, Is.True);
            Assert.That(w.Teams, Is.EqualTo(jets));
            Assert.That(w.Aircraft.Select(a => a.Team), Is.EqualTo(Enumerable.Range(0, jets)));
            float side = 2f * SimConfig.SpawnDepth * MathF.Sin(MathF.PI / jets); // between neighbours
            foreach (var a in w.Aircraft)
            {
                Assert.That(SimMath.Flat(a.Position).Length(), Is.EqualTo(SimConfig.SpawnDepth).Within(1f));
                Assert.That(a.Altitude, Is.GreaterThanOrEqualTo(SimConfig.SpawnAltitude - 0.1f), "higher where the circle crosses mountains");
                Assert.That(a.Altitude, Is.EqualTo(w.Aircraft[0].Altitude).Within(0.1f), "but nobody above anybody");
                Assert.That(a.Clearance, Is.GreaterThanOrEqualTo(SimConfig.SpawnClearance - 1f));
                Assert.That(SimMath.Angle(a.Velocity, -SimMath.Flat(a.Position)), Is.LessThan(0.01f));
                Assert.That(w.Aircraft.Where(b => b != a).Min(b => Vector3.Distance(a.Position, b.Position)), Is.EqualTo(side).Within(5f));
                Assert.That(a.LeaderId, Is.LessThan(0));
                Assert.That(((BotBrain)a.Pilot).Role, Is.Null);
            }
        }

        [Test]
        public void SeatsAreNotAlwaysNextToEachOther()
        {
            var neighbours = new HashSet<bool>();
            for (int seed = 1; seed <= 20; seed++)
            {
                var w = MatchSetup.Create(Start(8, seed), null);
                float d = Vector3.Distance(w.Get(0).Position, w.Get(1).Position);
                neighbours.Add(d < 2f * SimConfig.SpawnDepth * MathF.Sin(MathF.PI / 8f) + 10f);
            }
            Assert.That(neighbours.Count, Is.EqualTo(2));
        }

        [Test]
        public void EveryOtherJetIsAnEnemyToSeersSeekersAndTheGroundRadar()
        {
            var w = Parked(3);
            // Three in a line, two behind the first: each sees whoever is ahead of it, and nobody shares it.
            for (int i = 0; i < 3; i++) w.Get(i).Body.Reset(new Vector3(0, 6000f, i * 1000f), SimMath.Forward, 200f);
            var pilot = new FixedPilot { Input = new ControlInput { Designated = 1 + 1 } };
            w.Get(0).Pilot = pilot;
            w.NextSweep = 0f;
            w.Tick(SimConfig.Dt);
            Assert.That(w.Get(0).KnownContacts, Is.EquivalentTo(new[] { 1, 2 }));
            Assert.That(w.Get(2).KnownContacts, Is.EquivalentTo(w.Get(2).OwnContacts), "nothing comes over a datalink");
            Assert.That(w.Get(0).Built.Keys, Is.EqualTo(new[] { 1 }), "the one it designates");
            for (int t = 0; t < 3; t++) Assert.That(w.Sweep[t].Keys, Is.EquivalentTo(new[] { 0, 1, 2 }.Where(id => id != t)));
            for (int t = 3; t < World.MaxTeams; t++) Assert.That(w.Sweep[t], Is.Empty);
            pilot.Input.Designated = 2 + 1;
            w.Tick(SimConfig.Dt);
            Assert.That(w.Get(0).Built.Keys, Does.Contain(2), "and the other, once it is the pick");
        }

        [Test]
        public void TheLastJetFlyingWins()
        {
            var w = Parked(4);
            Down(w, 0, 1);
            w.Tick(SimConfig.Dt);
            Assert.That(w.State, Is.EqualTo(MatchState.Running), "two are left, with teams 0 and 1 both gone");
            Down(w, 3);
            w.Tick(SimConfig.Dt);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            Assert.That(w.Winner, Is.EqualTo(2));
            Assert.That(w.Events.Last(e => e.Type == SimEventType.MatchOver).Text, Is.EqualTo("Bandit 3 wins"));
        }

        /// <summary>No draws (owner, 2026-12-29): the last two flying into each other still leaves a winner.</summary>
        [TestCase(40f, ExpectedResult = 2, TestName = "TheLastTwoCollideAndTheOneHurtLessWins")]
        [TestCase(100f, ExpectedResult = 1, TestName = "TheLastTwoCollideUnhurtAndTheOneWithMoreEnergyWins")]
        public int LastTwoCollide(float hull)
        {
            var w = Parked(3);
            Down(w, 0);
            var a = w.Get(1); var b = w.Get(2);
            a.Body.Reset(new Vector3(0f, 5000f, 0f), SimMath.Forward, 210f);
            b.Body.Reset(new Vector3(0f, 5001f, 0f), SimMath.Forward, 200f);
            a.Frozen = b.Frozen = true;
            a.PrevPosition = a.Position; b.PrevPosition = b.Position;
            a.Health = hull;
            w.Tick(SimConfig.Dt);
            Assert.That(a.Alive || b.Alive, Is.False);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            return w.Winner;
        }

        [Test]
        public void ABotMatchEndsPlaysBackFromItsReplayAndHasADebrief()
        {
            var s = Start(5, 7919);
            var w = MatchSetup.Create(s, Terrain.Shared);
            var rec = new ReplayRecorder(s, w);
            var kills = new List<string>();
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                rec.Capture();
                foreach (var e in w.Events) if (e.Type == SimEventType.Kill) kills.Add(e.Text);
                w.Events.Clear();
            }
            Assert.That(w.Aircraft.Count(a => a.Alive), Is.LessThanOrEqualTo(1).Or.EqualTo(w.Aircraft.Count - kills.Count));
            Assert.That(kills, Is.Not.Empty);
            foreach (string k in kills) Assert.That(k, Does.Not.Contain("["), "no team in the kill feed");

            var replay = Replay.FromBytes(rec.Finish(null).ToBytes());
            Assert.That(replay.Start.FreeForAll, Is.EqualTo(5));
            var d = Debrief.Build(replay, Terrain.Shared);
            Assert.That(d.Held, Is.True);
            Assert.That(d.FreeForAll, Is.True);
            Assert.That(d.Winner, Is.EqualTo(w.Winner));
            var shown = new DebriefWorld(d);
            shown.Show(d.Duration / 2f);
            Assert.That(shown.World.FreeForAll, Is.True);
        }

        [Test]
        public void AStartOnTheWireKeepsItsSizeAndRefusesABrokenOne()
        {
            foreach (int jets in new[] { 0, 3, 8, 1, 2, 9, 200 })
            {
                var w = new ByteWriter();
                new MatchStart { Seed = 5, TeamSize = 2, FreeForAll = jets }.Write(w);
                var r = new ByteReader(w.Buffer, w.Length);
                var back = MatchStart.Read(ref r);
                bool can = jets == 0 || jets >= 3 && jets <= 8;
                Assert.That(r.Ok, Is.EqualTo(can), $"{jets} jets");
                if (can) Assert.That((back.FreeForAll, back.Valid()), Is.EqualTo((jets, true)));
            }
            var late = new MatchStart { FreeForAll = 3 };
            late.Humans.Add(new MatchHuman { PlayerId = 0, Slot = 3, Name = "x" });
            Assert.That(late.Valid(), Is.False, "a seat past the last jet");
        }
    }
}
