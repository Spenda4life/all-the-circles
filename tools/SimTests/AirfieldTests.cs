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
    /// Flies at the airfield, bombs it from level flight, then makes gun runs. Not a game bot: it gives the
    /// tests matches that are about the field, whatever the real bots do.
    /// </summary>
    internal sealed class Striker : IPilot
    {
        private bool _away;

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            var g = w.Airfield;
            input = new ControlInput { Designated = g.Id + 1 };
            Vector3 to = g.AimPoint - me.Position;
            float d = to.Length(), maxG = float.MaxValue;
            bool guns = me.Bombs <= 0;
            if (d < 1100f) _away = true;
            if (d > 6000f || !World.Hostile(g, me.Team)) _away = false;
            Vector3 dir;
            if (_away) dir = Autopilot.HoldHeight(w, me, me.Forward, 1500f);
            else if (!guns || d > 3000f) dir = Autopilot.HoldHeight(w, me, to, 1000f);
            else if (guns && d < 3000f) dir = Gunnery.Aim(me.Position + me.Forward * 8f, me.Velocity, g.AimPoint, g.Velocity, Vector3.Zero, out _);
            else dir = to;
            Vector3 want = dir;
            // Not in the last of a gun run: it would keep the nose off anything on the ground from about 500 m up.
            if (_away || !guns || d > 3000f) dir = Autopilot.ApplySafety(w, me, dir, ref maxG);
            Autopilot.Steer(me, dir, ref input, maxG);
            Autopilot.HoldSpeed(me, 260f, ref input, false);
            input.FireMissile = !_away && !guns && Bombing.Impact(w, me, out var at, out _) && SimMath.Flat(at - g.Position).Length() < 60f;
            input.FireGun = !_away && guns && d < 2000f && SimMath.Angle(me.Forward, want) < 1.5f * SimMath.Deg2Rad;
        }
    }

    /// <summary>
    /// Attack and defend (docs/design.md): who defends, where the field lies, who may lock and hurt it, how it ends, and the
    /// same match over the wire, from a replay and in the debrief.
    /// </summary>
    [TestFixture]
    public class AirfieldTests
    {
        private const int Field = World.FirstGroundId;

        private static MatchStart Start(int seed, int size = 2) =>
            new MatchStart { Seed = seed, TeamSize = size, Airfield = true, Tuning = Tuning.ExportShared() };

        /// <summary>A seed whose match <paramref name="team"/> defends.</summary>
        private static int SeedFor(int team, int from = 1)
        {
            while (World.DefenderOf(from) != team) from++;
            return from;
        }

        /// <summary>A 2v2 over flat ground with everyone frozen and nobody flying; team 1 (jets 2 and 3) attacks.</summary>
        private static World Parked()
        {
            var w = MatchSetup.Create(Start(SeedFor(0)), null);
            foreach (var a in w.Aircraft) { a.Pilot = null; a.Frozen = true; }
            return w;
        }

        /// <summary>Puts a jet there with its nose, not its path, that way (a start is trimmed: the nose is a little above the path).</summary>
        private static void Point(Aircraft a, Vector3 at, Vector3 nose)
        {
            a.Body.Reset(at, nose, 250f);
            a.Rotation = a.PrevRotation = SimMath.LookRotation(nose, SimMath.Up);
        }

        /// <summary>Puts a jet at <paramref name="at"/> with its nose on the field.</summary>
        private static void Aim(World w, Aircraft a, Vector3 at, float offDegrees = 0f)
        {
            Vector3 to = SimMath.SafeNormalize(w.Airfield.AimPoint - at, SimMath.Forward);
            Point(a, at, SimMath.Yaw(to, offDegrees * SimMath.Deg2Rad));
        }

        private static List<SimEvent> Run(World w, float seconds)
        {
            var seen = new List<SimEvent>();
            for (int i = 0; i < (int)(seconds * SimConfig.TickRate) && w.State == MatchState.Running; i++)
            {
                w.Tick(SimConfig.Dt);
                seen.AddRange(w.Events);
                w.Events.Clear();
            }
            return seen;
        }

        // ------------------------------------------------------------------ the start

        [Test]
        public void WhoDefendsIsAFairDrawAndTheSameOnBothEnds()
        {
            int blue = 0, runs = 0;
            const int n = 7000;
            for (int seed = 1; seed <= n; seed++)
            {
                int d = World.DefenderOf(seed);
                if (d == 0) blue++;
                if (seed > 1 && d != World.DefenderOf(seed - 1)) runs++;
            }
            TestContext.WriteLine($"REPORT blue defends {blue} of {n}, changes from one seed to the next {runs}");
            Assert.That(blue, Is.InRange(n * 0.47f, n * 0.53f));
            Assert.That(runs, Is.InRange(n * 0.47f, n * 0.53f), "a host plays seeds in a row");

            for (int seed = 1; seed <= 20; seed++)
            {
                var w = new ByteWriter();
                Start(seed).Write(w);
                var r = new ByteReader(w.Buffer, w.Length);
                World host = MatchSetup.Create(Start(seed), null), client = MatchSetup.Create(MatchStart.Read(ref r), null);
                Assert.That(r.Ok, Is.True);
                Assert.That(client.DefendingTeam, Is.EqualTo(host.DefendingTeam).And.EqualTo(World.DefenderOf(seed)));
                Assert.That(StateHash.Of(client), Is.EqualTo(StateHash.Of(host)));
            }
        }

        [Test]
        public void DefendersStartOverTheIslandAndAttackersFarOut([Values(0, 1)] int defenders)
        {
            var w = MatchSetup.Create(Start(SeedFor(defenders), 4), Terrain.Shared);
            var ahead = new[] { SimMath.Flat(w.Aircraft[0].Forward), SimMath.Flat(w.Aircraft[4].Forward) };
            foreach (var a in w.Aircraft)
            {
                float depth = -Vector3.Dot(a.Position, SimMath.SafeNormalize(ahead[a.Team], SimMath.Forward));
                Assert.That(depth, Is.EqualTo(a.Team == defenders ? GroundDefs.Airfield.DefenderDepth : GroundDefs.Airfield.AttackerDepth).Within(50f), a.Name);
                Assert.That(a.Altitude, Is.EqualTo(w.Aircraft[0].Altitude).Within(0.1f), "nobody above anybody");
                Assert.That(a.Clearance, Is.GreaterThanOrEqualTo(SimConfig.SpawnClearance - 1f));
            }
        }

        [Test]
        public void AttackersComeFromAnyDirectionAndAnotherEachRound()
        {
            var from = new int[8];
            int same = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                var start = Start(seed, 1);
                var one = MatchSetup.Create(start, null);
                one.State = MatchState.Over;
                one.Winner = 0;
                one.Ticks = 9000;
                var two = MatchSetup.Create(start.NextRound(one), null);
                float Bearing(World w)
                {
                    var p = w.Aircraft.Single(a => a.Team != w.DefendingTeam).Position;
                    Assert.That(SimMath.Flat(p).Length(), Is.EqualTo(15f * 1852f).Within(50f), "15 nautical miles");
                    return (MathF.Atan2(p.X, p.Z) / (2f * MathF.PI) + 1f) % 1f;
                }
                float b1 = Bearing(one), b2 = Bearing(two);
                from[(int)(b1 * 8f) % 8]++;
                from[(int)(b2 * 8f) % 8]++;
                if (MathF.Abs(b1 - b2) < 0.02f) same++;
            }
            TestContext.WriteLine($"REPORT attackers from each eighth of the compass: {string.Join(", ", from)}; two rounds from the same side {same} of 400");
            Assert.That(from.Min(), Is.GreaterThan(70), "100 expected");
            Assert.That(same, Is.LessThan(40));
        }

        [Test]
        public void TheBaseIsOnTheMiddleOneOfASmallIslandChainWithNothingButSeaRoundIt()
        {
            var t = Terrain.Island;
            Vector3 along = SimMath.Yaw(SimMath.Forward, AirfieldDef.RunwayLies), right = SimMath.Yaw(along, MathF.PI / 2f);
            for (float a = -700f; a <= 700f; a += 50f)
                for (float r = -200f; r <= 200f; r += 50f)
                {
                    Vector3 p = along * a + right * r;
                    Assert.That(t.Height(p.X, p.Z), Is.EqualTo(Terrain.PlainHeight).Within(0.01f), $"level under the runway and the buildings, {a} along, {r} right");
                }
            Assert.That(t.Max, Is.InRange(80f, 250f), "low islands");
            // Land in one piece each: fill from sample to sample.
            const int n = Terrain.Size;
            var seen = new bool[n * n];
            var sizes = new List<int>();
            for (int k = 0; k < n * n; k++)
            {
                if (seen[k] || t.Heights[k] <= 0f) continue;
                int size = 0;
                var todo = new Stack<int>();
                todo.Push(k);
                seen[k] = true;
                while (todo.Count > 0)
                {
                    int c = todo.Pop(), i = c % n, j = c / n;
                    size++;
                    float x = (i < n / 2 ? i : i - n) * Terrain.Cell, z = (j < n / 2 ? j : j - n) * Terrain.Cell;
                    Assert.That(MathF.Sqrt(x * x + z * z), Is.LessThan(Terrain.IslandReach), "no land outside the chain");
                    foreach (var (di, dj) in new[] { (1, 0), (n - 1, 0), (0, 1), (0, n - 1) })
                    {
                        int next = (j + dj) % n * n + (i + di) % n;
                        if (seen[next] || t.Heights[next] <= 0f) continue;
                        seen[next] = true;
                        todo.Push(next);
                    }
                }
                sizes.Add(size);
            }
            TestContext.WriteLine($"REPORT islands of {string.Join(", ", sizes.Select(c => $"{c * Terrain.Cell * Terrain.Cell / 1e6:0.00}"))} km2, highest point {t.Max:0} m");
            Assert.That(sizes.Count, Is.EqualTo(5));
            var w = MatchSetup.Create(Start(3), Terrain.Shared);
            Assert.That(w.Terrain, Is.SameAs(t));
            Assert.That(w.Airfield.Position, Is.EqualTo(new Vector3(0f, Terrain.PlainHeight, 0f)));
            Assert.That(MatchSetup.Create(new MatchStart { Seed = 3 }, Terrain.Shared).Terrain.Heights, Is.SameAs(Terrain.Shared.Heights), "every other mode keeps its map");
        }

        [Test]
        public void NoSamSitesComeHoweverLongOrFar()
        {
            var w = Parked();
            w.TimeLimit = 1000f;
            w.Time = 400f;
            foreach (var a in w.Aircraft) a.Body.Reset(new Vector3(60000f, 3000f, a.Id * 500f), SimMath.Forward, 250f);
            var seen = Run(w, 30f);
            Assert.That(seen.Any(e => e.Type == SimEventType.MissileLaunched), Is.False);
            Assert.That(SamSites.Room(w, w.Get(0).Position, w.Time), Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void TheCarrierGroupIsAtTheIslandWhenTheTimeIsUpAndNeverAground([Range(1, 40)] int seed)
        {
            var w = MatchSetup.Create(Start(seed), Terrain.Shared);
            Assert.That(w.TimeLimit, Is.EqualTo(GroundDefs.Airfield.Reinforcements).And.EqualTo(w.ReinforcementsAt));
            for (int i = 0; i < CarrierGroup.Places.Length; i++)
                for (float t = 0f; t <= w.TimeLimit; t += 10f)
                {
                    Vector3 p = CarrierGroup.Position(w, i, t);
                    Assert.That(w.Terrain.Height(p.X, p.Z), Is.LessThan(-20f), $"ship {i} at {t} s");
                }
            Assert.That(CarrierGroup.Position(w, 0, w.TimeLimit).Length(), Is.InRange(1000f, 1852f), "at the base's own island");
        }

        // ------------------------------------------------------------------ two rounds

        private static World Ended(MatchStart s, int winner, float seconds, float left)
        {
            var w = MatchSetup.Create(s, null);
            w.State = MatchState.Over;
            w.Winner = winner;
            w.Time = seconds;
            w.Airfield.Health = left * w.Airfield.MaxHealth;
            return w;
        }

        [Test]
        public void TheSecondRoundChangesSidesAndNothingElse()
        {
            var start = Start(SeedFor(0), 3);
            start.Humans.Add(new MatchHuman { PlayerId = 0, Slot = 1, Name = "Ann", Jet = AircraftType.RadiusJet });
            var one = Ended(start, 1, 200f, 0f);
            Assert.That((one.Round, one.RoundToCome, one.DefendingTeam), Is.EqualTo((0, true, 0)));
            var next = start.NextRound(one);
            Assert.That((start.Round, next.Round, next.Valid()), Is.EqualTo((0, 1, true)), "the first round's own start is left alone");
            var b = new ByteWriter();
            next.Write(b);
            var r = new ByteReader(b.Buffer, b.Length);
            var two = MatchSetup.Create(MatchStart.Read(ref r), null);
            Assert.That((r.Ok, r.Remaining), Is.EqualTo((true, 0)));
            Assert.That((two.Round, two.RoundToCome, two.DefendingTeam), Is.EqualTo((1, false, 1)));
            Assert.That(two.FirstRound, Is.EqualTo(RoundResult.Of(one)));
            Assert.That(two.Aircraft.Select(a => (a.Id, a.Team, a.Type, a.Name)), Is.EqualTo(one.Aircraft.Select(a => (a.Id, a.Team, a.Type, a.Name))));
            two.State = MatchState.Over;
            Assert.That(two.RoundToCome, Is.False);
            Assert.That(MatchSetup.Create(new MatchStart { Seed = 1 }, null).RoundToCome, Is.False);
        }

        /// <summary>Owner, 2026-12-30: the second round doesn't end at the first one's winning time.</summary>
        [Test]
        public void TheSecondRoundHasItsFullTimeWhateverTheFirstTook()
        {
            var start = Start(SeedFor(0));
            var beaten = MatchSetup.Create(start.NextRound(Ended(start, 1, 200f, 0f)), null);
            Assert.That((beaten.TimeToBeat, beaten.TimeLimit), Is.EqualTo(((float?)200f, GroundDefs.Airfield.Reinforcements)));
            foreach (var a in beaten.Aircraft) a.Pilot = new FixedPilot();
            beaten.Time = 201f;
            beaten.Tick(SimConfig.Dt);
            Assert.That(beaten.State, Is.EqualTo(MatchState.Running));
            var held = MatchSetup.Create(start.NextRound(Ended(start, 0, 200f, 0.3f)), null);
            Assert.That((held.TimeToBeat, held.TimeLimit), Is.EqualTo(((float?)null, GroundDefs.Airfield.Reinforcements)));
        }

        /// <summary>
        /// Owner, 2026-12-30: "where are they coming from" is to be a surprise. Neither where the defenders start, nor the way
        /// they face, nor the carrier group says it, and no radar shows it before the first sweep.
        /// </summary>
        [Test]
        public void NothingAtTheStartTellsDefendersWhereTheAttackersAre([Values(0, 1)] int round)
        {
            var starts = new int[4];
            var facing = new int[4];
            var ships = new int[4];
            const int n = 2000;
            for (int seed = 1; seed <= n; seed++)
            {
                var s = Start(seed);
                s.Round = round;
                s.First = new RoundResult { Winner = 0, Ticks = 9000 };
                var w = MatchSetup.Create(s, null);
                var def = w.Aircraft.First(a => a.Team == w.DefendingTeam);
                Vector3 to = SimMath.Flat(w.Aircraft.First(a => a.Team != w.DefendingTeam).Position);
                int Quarter(Vector3 v)
                {
                    float off = MathF.Atan2(v.X, v.Z) - MathF.Atan2(to.X, to.Z) + MathF.PI / 4f; // 0: toward them
                    return (int)((off / (2f * MathF.PI) + 2f) % 1f * 4f) % 4;
                }
                starts[Quarter(SimMath.Flat(def.Position))]++;
                facing[Quarter(SimMath.Flat(def.Forward))]++;
                ships[Quarter(-CarrierGroup.Course(w))]++;
            }
            foreach (var (what, q) in new[] { ("start", starts), ("face", facing), ("carrier group from", ships) })
            {
                TestContext.WriteLine($"REPORT defenders' {what}, quarters from the attackers' bearing: {string.Join(", ", q)} of {n}");
                Assert.That(q, Is.All.InRange(n * 0.21f, n * 0.29f), what);
            }
        }

        [Test]
        public void ADefendingBotDoesNotKnowTheWayBeforeAnyRadarDoes()
        {
            float toward = 0f;
            int jets = 0, bumped = 0;
            const int n = 40;
            for (int seed = 1; seed <= n; seed++)
            {
                var w = MatchSetup.Create(Start(seed, 4), Terrain.Shared);
                Run(w, AirfieldDef.FirstSweep - 1f);
                // Two teammates meet on the way round in 3 of 4,000 starts, with the rate jet's old roll and its new one alike (2027-01-02); one of them is seed 40.
                if (w.AliveCount(w.DefendingTeam) < 4) bumped++;
                var foes = w.Aircraft.Where(a => a.Team != w.DefendingTeam).ToList();
                foreach (var a in w.Aircraft.Where(a => a.Team == w.DefendingTeam && a.Alive))
                {
                    Assert.That(a.KnownContacts, Is.Empty, $"seed {seed}: seen before the first sweep");
                    Assert.That(SimMath.Flat(a.Position).Length(), Is.LessThan(6000f), "over the island");
                    jets++;
                    toward += Vector3.Dot(SimMath.SafeNormalize(SimMath.Flat(a.Position), Vector3.Zero), SimMath.SafeNormalize(SimMath.Flat(foes[0].Position), Vector3.Zero));
                }
                Assert.That(w.Sweep[w.DefendingTeam], Is.Empty);
                Run(w, SimConfig.SweepTurn + 1.5f);
                if (foes.Any(World.OnSweep)) Assert.That(w.Sweep[w.DefendingTeam], Is.Not.Empty, "then the ground radar shows a high one");
            }
            TestContext.WriteLine($"REPORT defending bots after {AirfieldDef.FirstSweep - 1f:0} s, mean share of their way from the field that is toward the attackers: {toward / jets:0.00}");
            Assert.That(MathF.Abs(toward / jets), Is.LessThan(0.3f));
            Assert.That(bumped, Is.LessThanOrEqualTo(1), "starts where teammates fly into each other");
        }

        /// <summary>Team 0 defends the first round and attacks the second.</summary>
        [TestCase(0, 300, 0.5f, 0, 100, 0f, 0, "won both")]
        [TestCase(1, 300, 0f, 1, 300, 1f, 1, "won both")]
        [TestCase(1, 200, 0f, 0, 199, 0f, 0, "both took it, the second sooner")]
        [TestCase(1, 200, 0f, 0, 200, 0f, -1, "both took it in the same time")]
        [TestCase(0, 360, 0.5f, 1, 360, 0.4f, 0, "both held, more damage in the second")]
        [TestCase(0, 360, 0.3f, 1, 200, 0.4f, 1, "both held, more damage in the first")]
        [TestCase(0, 200, 1f, 1, 190, 1f, 1, "no damage: the second defenders were done sooner")]
        [TestCase(0, 360, 1f, 1, 360, 1f, -1, "nothing between them")]
        public void WhoWinsTheMatch(int winner1, int s1, float left1, int winner2, int s2, float left2, int match, string why)
        {
            var start = Start(SeedFor(0));
            var one = Ended(start, winner1, s1, left1);
            Assert.That(one.FinalWinner, Is.EqualTo(winner1), "a first round's winner is the round's");
            Assert.That(Ended(start.NextRound(one), winner2, s2, left2).FinalWinner, Is.EqualTo(match), why);
        }

        [Test]
        public void ABrokenRoundIsRefused()
        {
            foreach (var (round, winner, ticks) in new[] { (2, 0, 100), (1, 2, 100), (1, 0, 0), (1, 1, -5) })
            {
                var s = Start(1);
                s.Round = round;
                s.First = new RoundResult { Winner = winner, Ticks = ticks };
                var b = new ByteWriter();
                s.Write(b);
                var r = new ByteReader(b.Buffer, b.Length);
                MatchStart.Read(ref r);
                Assert.That(r.Ok, Is.False, $"{round} {winner} {ticks}");
            }
            Assert.That(new MatchStart { Round = 1 }.Valid(), Is.False, "only attack and defend has rounds");
        }

        /// <summary>A base's health survives the trip to a client as the same number of steps, or the two could name different winners.</summary>
        [Test]
        public void AClientReckonsWithTheHostsDamage()
        {
            var w = Parked();
            var there = MatchSetup.Create(Start(SeedFor(0)), null);
            for (float h = 0f; h <= w.Airfield.MaxHealth; h += 0.37f)
            {
                w.Airfield.Health = h;
                Snapshot.FromBytes(Snapshot.Capture(w, 1).ToBytes(-1, -1)).ApplyTo(there);
                Assert.That(RoundResult.Of(there).Left, Is.EqualTo(RoundResult.Of(w).Left), $"health {h}");
            }
        }

        // ------------------------------------------------------------------ bombs

        /// <summary>A bomb dropped so that it lands this far from the field's middle, straight and level at this height; the events until it is down.</summary>
        private static List<SimEvent> Bomb(World w, Aircraft a, float height, float miss)
        {
            a.Pilot = new FixedPilot { Input = new ControlInput { Designated = Field + 1 } };
            Point(a, new Vector3(0f, w.Airfield.Position.Y + height, 0f), SimMath.Forward);
            Assert.That(Bombing.Impact(w, a, out var at, out float fall), Is.True);
            Vector3 from = a.Position + SimMath.Flat(w.Airfield.Position - at) + new Vector3(0f, 0f, miss);
            Point(a, from, SimMath.Forward);
            Bombing.Impact(w, a, out at, out _);
            ((FixedPilot)a.Pilot).FireMissile = true;
            var seen = Run(w, 1.5f * SimConfig.Dt);
            seen.AddRange(Run(w, fall + 2f));
            var burst = seen.Single(e => e.Type == SimEventType.BombBurst);
            // Onto the buildings it goes off a little short, on their roofs.
            Assert.That(Vector3.Distance(burst.Position, at), Is.LessThan(miss > 90f && height > 500f || miss > 140f ? 5f : 90f), "the mark tells the truth");
            return seen;
        }

        [Test]
        public void ABombOnTheBaseTakesHalfOfIt([Values(150f, 1000f, 2400f)] float height, [Values(0f, 100f, 150f)] float miss)
        {
            var w = Parked();
            var a = w.Get(2);
            Assert.That(a.Bombs, Is.EqualTo(1));
            float mass = a.Body.StoresMass;
            w.Airfield.Health = w.Airfield.MaxHealth = 100f; // the recorded match below has another
            var seen = Bomb(w, a, height, miss);
            bool hit = miss < AirfieldDef.BombReach;
            Assert.That(seen.Where(e => e.Type != SimEventType.Sweep).Select(e => (e.Type, e.ActorId, e.TargetId)), Is.EqualTo(new[]
                { (SimEventType.BombDropped, 2, Field), (SimEventType.BombBurst, 2, hit ? Field : -1) }), string.Join("; ", seen.Select(e => $"{e.Type} {e.Text}")));
            Assert.That(seen[^1].Text, hit ? Is.EqualTo("bomb hit the airbase") : Does.StartWith("bomb missed the airbase by "));
            Assert.That(w.Airfield.Share, Is.EqualTo(hit ? 0.5f : 1f));
            Assert.That((a.Bombs, a.Missiles), Is.EqualTo((0, a.Def.Missiles)));
            Assert.That(a.Body.StoresMass, Is.EqualTo(mass - WeaponDefs.Bomb.LaunchMass).Within(0.01f), "and the jet is lighter");
            Assert.That(w.ShotBlocker(a), Is.EqualTo("NO BOMBS"));
            Assert.That(w.TryDropBomb(a), Is.False);
        }

        /// <summary>The owner hit from 7 NM out (2026-12-30): from no height, speed or climb a fight sees does one carry far.</summary>
        [Test]
        public void ABombOnlyReachesTheBaseFromCloseBy()
        {
            var w = Parked();
            var a = w.Get(2);
            float Carry(float feet, float knots, float climb)
            {
                float c = climb * SimMath.Deg2Rad;
                Point(a, w.Airfield.Position + new Vector3(0f, feet * 0.3048f, 0f), SimMath.Forward);
                a.Body.Velocity = new Vector3(0f, MathF.Sin(c), MathF.Cos(c)) * (knots / 1.944f);
                Assert.That(Bombing.Impact(w, a, out var at, out _), Is.True);
                return SimMath.Flat(at - a.Position).Length() / 1852f;
            }
            float usual = 0f, most = 0f;
            for (float climb = -30f; climb <= 60f; climb += 10f)
            {
                usual = Math.Max(usual, Carry(8000f, 600f, climb));
                most = Math.Max(most, Carry(40000f, 1000f, climb));
            }
            TestContext.WriteLine($"REPORT bomb: at most {usual:0.00} NM from 8,000 ft at 600 kt, {most:0.00} NM from 40,000 ft at 1,000 kt");
            Assert.That(usual, Is.LessThan(1f));
            Assert.That(most, Is.LessThan(3f));
        }

        [Test]
        public void TwoBombsDestroyIt([Values(1, 2, 4)] int size)
        {
            var w = MatchSetup.Create(Start(SeedFor(0), size), null);
            foreach (var j in w.Aircraft) { j.Pilot = null; j.Frozen = true; }
            var a = w.Aircraft.First(j => j.Team == 1);
            w.Airfield.Health = w.Airfield.MaxHealth = 100f; // the recorded match below has another
            Bomb(w, a, 1000f, 0f);
            Assert.That(w.Airfield.Alive, Is.True, "one is not enough");
            a.Bombs = 1;
            var seen = Bomb(w, a, 1000f, 0f);
            Assert.That((w.Airfield.Alive, w.State, w.Winner), Is.EqualTo((false, MatchState.Over, 1)));
            Assert.That(seen.Single(e => e.Type == SimEventType.GroundKill).Text, Does.EndWith("destroyed the airbase with a bomb"));
        }

        [Test]
        public void ABombAndSomeGunRunsDoItToo()
        {
            var d = GroundDefs.Airfield;
            float rounds = (100f - d.BombDamage) / d.GunDamage, burst = WeaponDefs.Gun.RoundsPerSecond * WeaponDefs.Gun.SecondsToOverheat;
            Assert.That(rounds, Is.InRange(burst, 3f * burst), "hits for the other half: more than one run has before the gun overheats");
        }

        [Test]
        public void OnlyAttackersHaveBombsAndOnlyInThisMode()
        {
            var w = MatchSetup.Create(Start(SeedFor(1), 3), null);
            foreach (var a in w.Aircraft) Assert.That(a.Bombs, Is.EqualTo(a.Team == 0 ? 1 : 0));
            var defender = w.Get(3);
            defender.Bombs = 1;
            defender.Input.Designated = Field + 1;
            Assert.That(w.TryDropBomb(defender), Is.False, "not on their own base");
            Assert.That(MatchSetup.Create(new MatchStart { Seed = 1 }, null).Aircraft.All(a => a.Bombs == 0), Is.True);
        }

        // ------------------------------------------------------------------ missiles

        [Test]
        public void NoMissileLocksOrHurtsIt()
        {
            var w = Parked();
            var a = w.Get(2);
            Aim(w, a, new Vector3(0, 2500, 5000));
            a.Pilot = new FixedPilot { Input = new ControlInput { Designated = Field + 1 } };
            Run(w, 2f);
            Assert.That((a.LockTargetId, a.Lock, a.Built.Count), Is.EqualTo((-1, 0f, 0)));
            Assert.That(w.TryFireMissile(a), Is.False);
            // An id nobody has (anything can come over the network) is nothing.
            a.Pilot = new FixedPilot { FireMissile = true, Input = new ControlInput { Designated = Field + 5 + 1 } };
            Run(w, 0.5f);
            Assert.That((a.Bombs, a.Missiles, w.Missiles.Count), Is.EqualTo((1, a.Def.Missiles, 0)));

            Vector3 from = w.Airfield.Position + new Vector3(0, 1000, 200); // one after nothing, falling on the field
            w.Missiles.Add(new Missile
            {
                Id = 5000, Def = WeaponDefs.Missile, ShooterId = 2, Team = 1, TargetId = -1, TrackId = -1, Track = TrackKind.None,
                Position = from, PrevPosition = from, Velocity = Vector3.Normalize(w.Airfield.Position - from) * 600f, Mass = WeaponDefs.Missile.LaunchMass,
            });
            Run(w, 5f);
            Assert.That(w.Missiles, Is.Empty);
            Assert.That(w.Airfield.Share, Is.EqualTo(1f));
        }

        [Test]
        public void AJetDesignatedInsteadGetsAMissileNotABomb()
        {
            var w = Parked();
            var a = w.Get(2);
            Point(w.Get(0), new Vector3(0, 3000, 2000), SimMath.Forward);
            Point(a, new Vector3(0, 3000, 0), SimMath.Forward);
            var pilot = new FixedPilot { Input = new ControlInput { Designated = 1 } };
            a.Pilot = pilot;
            Run(w, 1.5f);
            pilot.FireMissile = true;
            Run(w, 1.5f * SimConfig.Dt);
            Assert.That((a.Bombs, a.Missiles), Is.EqualTo((1, a.Def.Missiles - 1)));
        }

        // ------------------------------------------------------------------ guns

        [Test]
        public void AGunRunTakesHealthOffWhateverTheShootersDelay([Values(0f, 0.3f)] float viewDelay)
        {
            var w = Parked();
            w.History = new PoseHistory(w);
            var pilot = new FixedPilot { Input = new ControlInput { FireGun = true, Designated = Field + 1 } };
            var a = w.Get(2);
            Aim(w, a, new Vector3(0, 400, 1200));
            a.Pilot = pilot;
            a.ViewDelay = viewDelay;
            float spread = WeaponDefs.Gun.SpreadRadians;
            WeaponDefs.Gun.SpreadRadians = 0.028f; // the delay alone: today's loose cone is wider than the field from here
            List<SimEvent> seen;
            try { seen = Run(w, 1f); }
            finally { WeaponDefs.Gun.SpreadRadians = spread; }
            pilot.Input.FireGun = false;
            seen.AddRange(Run(w, 3f));
            var hits = seen.Where(e => e.Type == SimEventType.GunHit).ToList();
            Assert.That(a.RoundsFired, Is.GreaterThanOrEqualTo(29));
            Assert.That(hits.Count, Is.EqualTo(a.RoundsFired), "a parked gun on a target this big");
            Assert.That(hits.All(e => e.ActorId == 2 && e.TargetId == Field && Vector3.Distance(e.Position, w.Airfield.Position) < 100f), Is.True);
            Assert.That(w.Airfield.Health, Is.EqualTo(w.Airfield.MaxHealth - hits.Count * GroundDefs.Airfield.GunDamage).Within(0.01f));
        }

        [Test]
        public void ADefendersRoundsDoItNoHarm()
        {
            var w = Parked();
            var a = w.Get(0);
            Aim(w, a, new Vector3(0, 400, 1200));
            a.Pilot = new FixedPilot { Input = new ControlInput { FireGun = true, Designated = Field + 1 } };
            var seen = Run(w, 2f);
            Assert.That(a.RoundsFired, Is.GreaterThan(30));
            Assert.That(seen.Any(e => e.Type == SimEventType.GunHit), Is.False);
            Assert.That(w.SpentRounds, Is.Empty);
            Assert.That(w.Airfield.Health, Is.EqualTo(w.Airfield.MaxHealth));
        }

        [Test]
        public void TheHitShapeIsAnUprightCylinder()
        {
            var g = new GroundTarget { Position = new Vector3(100, 50, 200), Radius = 70f, Height = 16f };
            bool Hit(float x0, float y0, float z0, float x1, float y1, float z1) => g.Hit(g.Position + new Vector3(x0, y0, z0), g.Position + new Vector3(x1, y1, z1));
            Assert.That(Hit(-500, 8, 0, 500, 8, 0), Is.True, "level, right through in one step");
            Assert.That(Hit(-500, 17, 0, 500, 17, 0), Is.False, "over the roof");
            Assert.That(Hit(-500, 8, 71, 500, 8, 71), Is.False, "past the side");
            Assert.That(Hit(-500, 8, 69, 500, 8, 69), Is.True);
            Assert.That(Hit(0, 500, 0, 0, -10, 0), Is.True, "straight down");
            Assert.That(Hit(80, 500, 0, 80, -10, 0), Is.False);
            Assert.That(Hit(-500, 8, 0, -80, 8, 0), Is.False, "short of it");
            Assert.That(Hit(80, 8, 0, 500, 8, 0), Is.False, "going away from it");
            Assert.That(Hit(-200, 216, 0, 200, -184, 0), Is.True, "a dive through the roof");
            Assert.That(Hit(-200, 316, 0, 0, 116, 0), Is.False, "a dive still above it");
            Assert.That(Hit(-60, 100, 0, 140, 0, 0), Is.False, "over it, and down past the far side");
            Assert.That(Hit(0, 8, 0, 0, 8, 0), Is.True, "inside, not moving");
            Assert.That(Hit(0, 40, 0, 0, 40, 0), Is.False);
        }

        // ------------------------------------------------------------------ how it ends

        private static void Down(World w, params int[] ids) { foreach (int id in ids) w.Get(id).Alive = false; }

        [Test]
        public void TheAttackersWinByDestroyingIt()
        {
            var w = Parked();
            w.Airfield.Health = 0.4f; // the last round
            Aim(w, w.Get(2), new Vector3(0, 400, 1200));
            w.Get(2).Pilot = new FixedPilot { Input = new ControlInput { FireGun = true, Designated = Field + 1 } };
            var seen = Run(w, 5f);
            Assert.That((w.State, w.Winner), Is.EqualTo((MatchState.Over, 1)));
            Assert.That(w.Airfield.Health, Is.Zero);
            var kill = seen.Single(e => e.Type == SimEventType.GroundKill);
            Assert.That((kill.ActorId, kill.TargetId), Is.EqualTo((2, Field)));
            Assert.That(kill.Text, Is.EqualTo("Red 1 [Red] destroyed the airbase with guns"));
            Assert.That(seen[^1].Type, Is.EqualTo(SimEventType.MatchOver));
            Assert.That(seen[^1].Text, Is.EqualTo("Red team wins the first round"));
            Assert.That(w.Get(2).Kills, Is.Zero, "kills are jets");
        }

        [Test]
        public void EveryOtherWayItEnds()
        {
            // Who is left (jets 0 and 1 defend), whether the field stands, whether time is up; and who wins (-2: it goes on).
            void Check(int[] down, bool stands, bool late, int winner, string why)
            {
                var w = Parked();
                Down(w, down);
                if (!stands) w.Airfield.Health = 0f;
                if (late) w.TimeLimit = SimConfig.Dt;
                w.Tick(SimConfig.Dt);
                Assert.That(w.State == MatchState.Over ? w.Winner : -2, Is.EqualTo(winner), why);
                Assert.That(w.Events.Count(e => e.Type == SimEventType.MatchOver), Is.EqualTo(winner == -2 ? 0 : 1), why);
            }
            Check(new int[0], true, false, -2, "nothing has happened");
            Check(new[] { 0, 2 }, true, false, -2, "one down each side");
            Check(new[] { 0, 1 }, true, false, 1, "nobody left to defend it");
            Check(new[] { 2, 3 }, true, false, 0, "the attackers are gone");
            Check(new int[0], true, true, 0, "time is up and it stands");
            Check(new[] { 0 }, true, true, 0, "time is up: jets left don't count");
            Check(new int[0], false, false, 1, "destroyed");
            // Ties: the field first, then whether an attacker is left.
            Check(new[] { 2, 3 }, false, false, 1, "the last attacker went as the field did");
            Check(new[] { 0, 1, 2, 3 }, false, false, 1, "everyone went with the field");
            Check(new[] { 0, 1, 2, 3 }, true, false, 0, "the last of both sides went together and it stands");
            Check(new int[0], false, true, 1, "destroyed on the last tick");
            Check(new[] { 0, 1 }, true, true, 0, "the last defender went as time ran out");
        }

        // ------------------------------------------------------------------ over the wire

        [Test]
        public void TheMatchStartCarriesIt()
        {
            foreach (bool airfield in new[] { false, true })
            {
                var s = Start(77, 3);
                s.Airfield = airfield;
                s.Level = 2;
                s.Humans.Add(new MatchHuman { PlayerId = 4, Slot = 1, Name = "Ann", Jet = AircraftType.RadiusJet });
                var w = new ByteWriter();
                s.Write(w);
                w.U8(123);
                var r = new ByteReader(w.Buffer, w.Length);
                var got = MatchStart.Read(ref r);
                Assert.That((got.Airfield, got.TeamSize, got.FreeForAll, got.Level, got.Seed, got.Humans.Single().Name, r.U8(), r.Ok), Is.EqualTo((airfield, 3, 0, 2, 77, "Ann", 123, true)));
                Assert.That(got.Valid(), Is.True);
                Assert.That(got.SizeName, Is.EqualTo(airfield ? "3v3 airfield" : "3v3"));
            }
            Assert.That(new MatchStart { FreeForAll = 4, Airfield = true }.Valid(), Is.False, "a free-for-all has no sides to defend it");
        }

        [Test]
        public void ASnapshotCarriesTheFieldAndWhatIsAfterIt()
        {
            var w = Parked();
            var a = w.Get(2);
            Aim(w, a, new Vector3(0, 2500, 5000));
            a.Pilot = new FixedPilot { Input = new ControlInput { Designated = Field + 1 } };
            Run(w, 1f);
            Assert.That(w.TryDropBomb(a), Is.True);
            Run(w, 1f);
            var there = MatchSetup.Create(Start(SeedFor(0)), null);
            foreach (float health in new[] { w.Airfield.MaxHealth, 37.5f, 1e-4f, 0f })
            {
                w.Airfield.Health = health;
                foreach (int viewer in new[] { -1, 0, 2 })
                {
                    var s = Snapshot.FromBytes(Snapshot.Capture(w, w.Ticks).ToBytes(viewer, viewer < 0 ? -1 : w.Get(viewer).Team));
                    s.ApplyTo(there);
                    var g = there.Airfield;
                    Assert.That((g.Id, g.Team, g.Position, g.Alive), Is.EqualTo((Field, 0, w.Airfield.Position, health > 0f)), $"health {health}: it stands until it doesn't");
                    Assert.That(g.Health, Is.EqualTo(health).Within(g.MaxHealth / 65000f));
                    Assert.That((there.Get(2).Bombs, there.Get(3).Bombs, there.Get(0).Bombs), Is.EqualTo((0, 1, 0)), "in full and packed");
                    var m = there.Missiles.Single();
                    Assert.That((m.TargetId, m.TrackId, m.Track, m.Def), Is.EqualTo((Field, Field, TrackKind.Bomb, WeaponDefs.Bomb)));
                }
            }
        }

        /// <summary>The highest id a ground target can have fits everywhere an id travels.</summary>
        [Test]
        public void EveryGroundIdSurvivesTheTrip()
        {
            var w = Parked();
            while (w.Ground.Count < World.MaxGround) w.AddGround(new GroundTarget { Name = "Truck", Team = 0, Health = 10f, MaxHealth = 10f, Radius = 5f, Height = 5f, Position = new Vector3(w.Ground.Count * 500f, 0, 0) });
            Assert.Throws<InvalidOperationException>(() => w.AddGround(new GroundTarget()));
            int last = w.Ground[^1].Id;
            Assert.That(last, Is.EqualTo(World.FirstGroundId + World.MaxGround - 1));
            w.Get(2).LockTargetId = last;
            w.Get(3).LockTargetId = last;
            w.Missiles.Add(new Missile { Id = 900, Def = WeaponDefs.Missile, ShooterId = 2, Team = 1, TargetId = last, TrackId = last, Track = TrackKind.Bomb });
            var s = Snapshot.FromBytes(Snapshot.Capture(w, 1).ToBytes(2, 1));
            Assert.That(s.Ground.Select(g => g.Id), Is.EqualTo(w.Ground.Select(g => g.Id)));
            Assert.That((s.Aircraft[2].LockTargetId, s.Aircraft[3].LockTargetId), Is.EqualTo((last, last)));
            Assert.That((s.Missiles[0].TargetId, s.Missiles[0].TrackId), Is.EqualTo((last, last)));

            var input = InputMessage.FromBytes(new InputMessage { Tick = 1, AircraftId = 2, Input = new ControlInput { Designated = last + 1 } }.ToBytes());
            Assert.That(input.Input.Designated, Is.EqualTo(last + 1));
            var b = new ByteWriter();
            b.I8(last); // an event's actor and target
            var r = new ByteReader(b.Buffer, b.Length);
            Assert.That(r.I8(), Is.EqualTo(last));
        }

        // ------------------------------------------------------------------ recorded

        private static Replay _replay;
        private static KillTape _tape;
        private static ulong _end;
        private static List<float> _health; // after each tick, from tick 0

        /// <summary>A 2v2 over real ground the attackers win on bombs and guns, recorded: the defenders only fly on.</summary>
        [OneTimeSetUp]
        public void RecordAMatch()
        {
            Tuning.Import("Airfield.Health = 130"); // more than their two bombs take: the rest is guns
            (_replay, _tape, _end, _health) = Record();
        }

        [OneTimeTearDown]
        public void PutTheHealthBack() => Tuning.Reset("Airfield");

        private static (Replay, KillTape, ulong, List<float>) Record()
        {
            var start = Start(SeedFor(0, 22)); // from 20 the two attackers, who don't watch each other, collide
            var w = MatchSetup.Create(start, Terrain.Shared);
            foreach (var a in w.Aircraft) if (a.Team == 1) { a.Pilot = new Striker(); a.PilotView = new PilotView { Person = true, TsdZoom = -1, DesignatedId = Field }; }
                else a.Pilot = new PlayerPilot { HoldCourse = true };
            var rec = new ReplayRecorder(start, w);
            var tape = new KillTape();
            var health = new List<float> { w.Airfield.Health };
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                rec.Capture();
                tape.Capture(w);
                health.Add(w.Airfield.Health);
                w.Events.Clear();
            }
            return (rec.Finish(null), tape, StateHash.Of(w), health);
        }

        [Test]
        public void AMatchIsTheSameEveryTime()
        {
            var (again, _, end, health) = Record();
            Assert.That(again.Ticks, Is.EqualTo(_replay.Ticks));
            Assert.That(again.Checkpoints, Is.EqualTo(_replay.Checkpoints));
            Assert.That(health, Is.EqualTo(_health));
            Assert.That(end, Is.EqualTo(_end));
        }

        [Test]
        public void ItsReplayPlaysBackTrue()
        {
            var bytes = _replay.ToBytes();
            var loaded = Replay.FromBytes(bytes);
            Assert.That(loaded.Start.Airfield, Is.True);
            var health = new List<float>();
            var p = loaded.Play(Terrain.Shared, w => health.Add(w.Airfield.Health), w => health.Add(w.Airfield.Health));
            TestContext.WriteLine($"REPORT airfield replay: {loaded.Ticks} ticks, {bytes.Length} bytes, {p.Compared} checkpoints, first diverged {p.FirstDiverged}");
            Assert.That(p.Compared, Is.EqualTo(loaded.Ticks / Replay.CheckpointTicks + 1));
            Assert.That(p.Held, Is.True);
            Assert.That(health, Is.EqualTo(_health));
            Assert.That((p.World.Airfield.Alive, p.World.Winner), Is.EqualTo((false, 1)));
            Assert.That(p.Events[^1].Event.Type, Is.EqualTo(SimEventType.MatchOver));
        }

        [Test]
        public void TheDebriefHasTheFieldAndNamesIt()
        {
            var d = Debrief.Build(_replay, Terrain.Shared);
            Assert.That((d.Held, d.Winner), Is.EqualTo((true, 1)));
            var g = d.Ground.Single();
            Assert.That((g.Id, g.Team, g.Kind, g.Name, g.DestroyedTick), Is.EqualTo((Field, 0, GroundKind.Airfield, "Airbase", d.Ticks)));
            Assert.That(d.GroundOf(Field), Is.SameAs(g));
            Assert.That(d.GroundOf(0), Is.Null);
            for (int t = 0; t <= d.Ticks; t++) Assert.That(g.HealthAt(t), Is.EqualTo(_health[t]), $"tick {t}");

            var marks = new DebriefMarks(d);
            var lines = d.Events.Select(marks.LogLine).ToList();
            foreach (var l in lines) TestContext.WriteLine(l);
            Assert.That(lines.Any(l => l.What.Contains('?')), Is.False, "everything has a name");
            Assert.That(lines.Any(l => l.What == "dropped a bomb"), Is.True);
            Assert.That(lines.Any(l => l.What == "bomb hit the airbase"), Is.True);
            Assert.That(d.Events.Any(e => e.Kind == DebriefEventKind.GunBurst && e.TargetId == Field && e.Text.EndsWith("on the airbase")), Is.True, "a gun run");
            var gone = d.Events.Single(e => e.Kind == DebriefEventKind.GroundKill);
            Assert.That((gone.Tick, gone.TargetId, marks.TeamOf(gone)), Is.EqualTo((d.Ticks, Field, 1)));
            Assert.That(marks.LogLine(gone).What, Does.StartWith("destroyed the airbase with "));
            Assert.That(d.Kills, Is.Empty);
        }

        [Test]
        public void TheDebriefsWorldHasTheFieldAsItWas()
        {
            var d = Debrief.Build(_replay, Terrain.Shared);
            var shown = new DebriefWorld(d);
            var feed = new List<string>();
            bool told = false, flying = false;
            for (int t = 0; t <= d.Ticks; t += 7)
            {
                float now = t / SimConfig.TickRate;
                shown.Show(now);
                var g = shown.World.Airfield;
                Assert.That(g.Health, Is.EqualTo(_health[t]), $"tick {t}");
                Assert.That(shown.World.Surface(g.Position), Is.EqualTo(g.Position.Y).Within(0.01f), "on its levelled ground");
                foreach (var a in shown.World.Aircraft)
                {
                    bool sees = shown.Designated(a, Field, out var at, out bool lost);
                    Assert.That(sees, Is.EqualTo(a.Team == 1 && _health[t] > 0f));
                    if (sees) Assert.That((at, lost), Is.EqualTo((g.AimPoint, false)));
                    shown.News(a.Id, now, feed, out var toast, out _, out _);
                    told |= toast.Toast == "TARGET DESTROYED";
                }
                flying |= shown.World.Missiles.Any(m => m.IsBomb && m.TargetId == Field && m.Def == WeaponDefs.Bomb);
            }
            shown.Show(d.Duration);
            Assert.That(shown.World.Airfield.Alive, Is.False);
            shown.News(2, d.Duration, feed, out _, out _, out _);
            Assert.That(feed.Any(l => l.Contains("destroyed the airbase")), Is.True);
            Assert.That(flying, Is.True, "bombs falling on it");
        }

        [Test]
        public void AMatchThatEndsWithTheFieldHasNoFinalKillToShow()
        {
            Assert.That(_tape.HasEnd, Is.True);
            Assert.That(_tape.FinalKill(out _), Is.False);
            Assert.That(_tape.Cut(MatchSetup.Create(_replay.Start, Terrain.Shared)), Is.Null);

            // Even with a jet lost on the same tick: that isn't what ended it.
            _tape.Add(new SimEvent { Type = SimEventType.Kill, Time = _replay.Ticks * SimConfig.Dt, ActorId = 2, TargetId = 0, Text = "missile" });
            Assert.That(_tape.FinalKill(out _), Is.False);
        }

        /// <summary>One that ends with the last attacker shot down is replayed as ever, with the field as it stood.</summary>
        [Test]
        public void TheLastAttackersEndIsShownWithTheFieldAsItStood()
        {
            var start = Start(SeedFor(0));
            var w = MatchSetup.Create(start, null);
            foreach (var a in w.Aircraft) { a.Pilot = null; a.Frozen = true; }
            Down(w, 3);
            w.Airfield.Health = 50f;
            var victim = w.Get(2);
            Point(victim, new Vector3(0, 3000, 1500), SimMath.Forward);
            Point(w.Get(0), new Vector3(0, 3000, 1300), SimMath.Forward);
            w.Get(0).Pilot = new FixedPilot { Input = new ControlInput { FireGun = true, Designated = 3 } };
            var tape = new KillTape();
            for (int i = 0; i < 90; i++) { w.Get(0).GunHeat = 0f; w.Get(0).GunOverheated = false; if (i < 80) victim.Health = victim.Def.Health; w.Tick(SimConfig.Dt); tape.Capture(w); w.Events.Clear(); }
            for (int i = 0; i < 300 && w.State == MatchState.Running; i++) { w.Get(0).GunHeat = 0f; w.Get(0).GunOverheated = false; w.Tick(SimConfig.Dt); tape.Capture(w); w.Events.Clear(); }
            Assert.That((w.State, w.Winner), Is.EqualTo((MatchState.Over, 0)));
            var r = tape.Cut(MatchSetup.Create(start, null));
            Assert.That(r, Is.Not.Null);
            Assert.That((r.VictimId, r.KillerId), Is.EqualTo((2, 0)));
            Assert.That(r.Stage.Airfield.Health, Is.EqualTo(50f).Within(0.01f));
        }
    }
}
