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
            foreach (int id in ids) w.Get(id).Alive = false; // for good: nothing says when it is back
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
            T.Sweep(w);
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

        /// <summary>Ramming doesn't win (owner, 2026-12-30): the last two flying into each other level on kills is a draw; more kills still win.</summary>
        [TestCase(40f, 0, ExpectedResult = -1, TestName = "TheLastTwoCollideAndItIsADrawWhoeverWasHurtLess")]
        [TestCase(100f, 0, ExpectedResult = -1, TestName = "TheLastTwoCollideUnhurtAndItIsADraw")]
        [TestCase(40f, 1, ExpectedResult = 1, TestName = "TheLastTwoCollideAndTheOneWithMoreKillsWins")]
        public int LastTwoCollide(float hull, int kills)
        {
            var w = Parked(3);
            w.Time = SimConfig.RespawnsEnd + 1f; // before that they would be back
            Down(w, 0);
            var a = w.Get(1); var b = w.Get(2);
            a.Body.Reset(new Vector3(0f, 5000f, 0f), SimMath.Forward, 210f);
            b.Body.Reset(new Vector3(0f, 5001f, 0f), SimMath.Forward, 200f);
            a.Frozen = b.Frozen = true;
            a.PrevPosition = a.Position; b.PrevPosition = b.Position;
            a.Health = hull;
            a.Kills = kills;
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
            Assert.That(w.Get(w.Winner).Kills, Is.EqualTo(SimConfig.KillsToWin));
            Assert.That(kills.Count, Is.GreaterThan(w.Aircraft.Count), "somebody went down twice");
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

            // The debrief has every life: down from each fall until it is back, and no path across the map to the fresh jet.
            Assert.That(d.Jets.Sum(j => j.Down.Count), Is.EqualTo(kills.Count));
            var path = new List<(Vector3 Position, float Time)>();
            foreach (var j in d.Jets)
                foreach (var (from, to) in j.Down)
                {
                    Assert.That(j.AliveAt(from - 1), Is.True);
                    Assert.That(j.AliveAt(from), Is.False);
                    if (to < 0) continue;
                    Assert.That((to - from) * SimConfig.Dt, Is.EqualTo(SimConfig.RespawnDelay).Within(0.05f));
                    int id = d.Jets.ToList().IndexOf(j);
                    float back = to / SimConfig.TickRate;
                    shown.Show(back - 0.5f);
                    Assert.That(shown.World.Get(id).Alive, Is.False);
                    shown.Show(back + 0.02f);
                    var a = shown.World.Get(id);
                    Assert.That((a.Alive, a.Health, a.Missiles), Is.EqualTo((true, a.Def.Health, a.Def.Missiles)));
                    Assert.That(Vector3.Distance(a.Position, d.JetAt(id, to).Position), Is.LessThan(20f));
                    new DebriefPlayer(d).JetPath(id, back - 10f, back + 1f, path);
                    for (int i = 1; i < path.Count; i++) Assert.That(Vector3.Distance(path[i].Position, path[i - 1].Position), Is.LessThan(200f));
                }
        }

        /// <summary>Shoots a jet down: one round's worth of hull left, and a shooter's round on it.</summary>
        private static void Shoot(World w, int shooter, int target)
        {
            var a = w.Get(target);
            a.Health = 0.01f;
            a.PrevPosition = a.Position;
            w.Bullets.Add(new Bullet { OwnerId = shooter, Team = shooter, Position = a.Position - a.Forward * 20f, Fired = a.Position, PrevPosition = a.Position - a.Forward * 20f, Velocity = a.Forward * 1500f });
            w.Tick(SimConfig.Dt);
            Assert.That(a.Alive, Is.False);
        }

        [Test]
        public void AJetShotDownIsBackWholeAndFullAndTheShooterScores()
        {
            var w = Parked(4);
            var a = w.Get(1);
            a.Missiles = 0; a.Flares = 0; a.GunHeat = 1f; a.GunOverheated = true;
            Shoot(w, 0, 1);
            Assert.That(w.Get(0).Kills, Is.EqualTo(1));
            Assert.That(w.ComesBack(a), Is.True);
            T.Run(w, SimConfig.RespawnDelay - 0.1f);
            Assert.That(a.Alive, Is.False);
            T.Run(w, 0.2f);
            Assert.That((a.Alive, a.Health, a.Missiles, a.Flares, a.GunOverheated, a.DeathCause), Is.EqualTo((true, a.Def.Health, a.Def.Missiles, a.Def.Flares, false, (string)null)));
            Assert.That(w.State, Is.EqualTo(MatchState.Running));
        }

        [Test]
        public void OnlyShootingAJetDownScores()
        {
            var w = Parked(4);
            w.Get(1).Body.Reset(new Vector3(0f, -50f, 0f), SimMath.Forward, 200f); // into the sea
            w.Get(2).Body.Reset(new Vector3(0f, 5000f, 0f), SimMath.Forward, 200f);
            w.Get(3).Body.Reset(new Vector3(0f, 5001f, 0f), SimMath.Forward, 200f);
            T.Run(w, 0.05f);
            Assert.That(w.Aircraft.Count(a => a.Alive), Is.EqualTo(1));
            Assert.That(w.Aircraft.Sum(a => a.Kills), Is.Zero);
            Assert.That(w.State, Is.EqualTo(MatchState.Running), "three down, but they are coming back");
            T.Run(w, SimConfig.RespawnDelay + 0.1f);
            Assert.That(w.Aircraft.All(a => a.Alive), Is.True);
        }

        [Test]
        public void ItComesBackFarFromEveryoneOnNobodysTailAndOutOfEverySamsReach([Values(3, 8)] int jets)
        {
            var random = new Random(5);
            for (int k = 0; k < 40; k++)
            {
                var w = MatchSetup.Create(Start(jets, 100 + k), Terrain.Shared);
                foreach (var o in w.Aircraft)
                {
                    o.Pilot = null; o.Frozen = true;
                    Vector3 at = SimMath.Yaw(SimMath.Forward, (float)random.NextDouble() * 6.28f) * (float)random.NextDouble() * 16000f + new Vector3(0f, 6000f, 0f);
                    o.Body.Reset(at, SimMath.Yaw(SimMath.Forward, (float)random.NextDouble() * 6.28f), 220f);
                }
                w.Time = 30f + k * 35f;
                var a = w.Get(0);
                Shoot(w, 1, 0);
                w.Missiles.Clear();
                T.Run(w, SimConfig.RespawnDelay + 0.05f);
                Assert.That(a.Alive, Is.True);
                Assert.That(a.Clearance, Is.GreaterThan(500f));
                Assert.That(SamSites.Room(w, a.Position, w.Time), Is.GreaterThan(0f), "in a SAM site's reach");
                foreach (var o in w.Aircraft)
                {
                    if (o == a || !o.Alive) continue;
                    float d = Vector3.Distance(o.Position, a.Position);
                    Assert.That(d, Is.GreaterThan(3000f));
                    if (SimMath.Angle(o.Forward, a.Position - o.Position) < 45f * SimMath.Deg2Rad && SimMath.Angle(a.Forward, a.Position - o.Position) < 45f * SimMath.Deg2Rad)
                        Assert.That(d, Is.GreaterThan(6000f), "right ahead of somebody");
                }
            }
        }

        [Test]
        public void TheFirstToFiveKillsWins()
        {
            var w = Parked(3);
            for (int k = 1; k <= SimConfig.KillsToWin; k++)
            {
                Assert.That(w.State, Is.EqualTo(MatchState.Running));
                Shoot(w, 2, k % 2);
                Assert.That(w.Get(2).Kills, Is.EqualTo(k));
                T.Run(w, SimConfig.RespawnDelay + 0.1f);
                foreach (var a in w.Aircraft) a.Frozen = true;
            }
            Assert.That((w.State, w.Winner), Is.EqualTo((MatchState.Over, 2)));
        }

        [Test]
        public void AfterTheCutOffNobodyComesBackAndTheMostKillsWin()
        {
            var w = Parked(3);
            Shoot(w, 0, 1);
            T.Run(w, SimConfig.RespawnDelay + 0.1f);
            w.Get(1).Frozen = true;
            w.Time = SimConfig.RespawnsEnd + 1f;
            w.SamHunters.Clear();
            w.Get(0).Kills = 2;
            Down(w, 0);
            Shoot(w, 2, 1);
            Assert.That((w.State, w.Winner), Is.EqualTo((MatchState.Over, 0)), "down, but with two kills to the last one flying's one");
        }

        [Test]
        public void TheSamSitesLeaveTheMiddleAloneUntilNobodyComesBack()
        {
            for (int seed = 1; seed <= 10; seed++)
            {
                var free = MatchSetup.Create(Start(5, seed), null).SamPlan;
                Assert.That(free.Where(s => s.Since < SimConfig.RespawnsEnd).Min(s => s.At.Length()), Is.GreaterThanOrEqualTo(SimConfig.SamFrom[^3] - 1500f));
                Assert.That(free.Count(s => s.Since >= SimConfig.RespawnsEnd), Is.GreaterThan(0));
                Assert.That(free[^1].Since, Is.LessThan(SimConfig.RespawnsEnd + 600f), "then it fills up fast");
            }
        }

        [Test]
        public void TheFinalKillShownIsTheWinners()
        {
            var w = Parked(4);
            var tape = new KillTape { FreeForAll = true };
            for (int i = 0; i < 90; i++) { w.Tick(SimConfig.Dt); tape.Capture(w); w.Events.Clear(); }
            w.Get(3).Kills = SimConfig.KillsToWin - 1;
            foreach (var (shooter, target) in new[] { (0, 1), (3, 2) })
            {
                var a = w.Get(target);
                a.Health = 0.01f;
                w.Bullets.Add(new Bullet { OwnerId = shooter, Team = shooter, Position = a.Position - a.Forward * 20f, Fired = a.Position, PrevPosition = a.Position - a.Forward * 20f, Velocity = a.Forward * 1500f });
            }
            w.Tick(SimConfig.Dt);
            tape.Capture(w);
            Assert.That((w.State, w.Winner), Is.EqualTo((MatchState.Over, 3)));
            Assert.That(tape.FinalKill(out var kill), Is.True);
            Assert.That((kill.ActorId, kill.TargetId), Is.EqualTo((3, 2)));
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
