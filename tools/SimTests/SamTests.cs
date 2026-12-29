using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The mobile SAM sites: trucks drive in on a schedule, so two teams that both wait at home are pushed into each other's
    /// commit range with time left to fight. A jet in their reach, or past them, is fired at with real missiles.
    /// </summary>
    public class SamTests
    {
        private static readonly Vector3 AtATruck = SamSites.Bearing(new World(1), 0);

        [Test]
        public void TrucksSpawnThenDriveInToTheirLastStand()
        {
            var w = new World(1);
            Assert.That(SamSites.Edge(w, AtATruck, SimConfig.SamSpawnTime - 1f), Is.EqualTo(float.PositiveInfinity));
            Assert.That(SamSites.Distance(SimConfig.SamSpawnTime), Is.EqualTo(SimConfig.SamSpawnRadius).Within(1f));
            Assert.That(SamSites.Distance(SimConfig.SamStopTime + 150f), Is.EqualTo(SimConfig.SamStopRadius).Within(1f));
            Assert.That(SamSites.Edge(w, AtATruck, SimConfig.SamSpawnTime), Is.EqualTo(SimConfig.SamSpawnRadius - SimConfig.SamReach).Within(1f));
            for (int i = 0; i < SimConfig.SamCount; i++)
                Assert.That(SimMath.Flat(SamSites.Position(w, i, 200f)).Length(), Is.EqualTo(SamSites.Distance(200f)).Within(1f));
        }

        [Test]
        public void ASpawnTimeOfInfinityMeansNoTrucks()
        {
            float was = SimConfig.SamSpawnTime;
            try
            {
                SimConfig.SamSpawnTime = float.PositiveInfinity;
                Assert.That(SamSites.Room(new World(1), AtATruck * 50000f, 3600f), Is.EqualTo(float.PositiveInfinity));
            }
            finally { SimConfig.SamSpawnTime = was; }
        }

        /// <summary>Bounds on the defaults, so a retune that breaks one fails here.</summary>
        [Test]
        public void DefaultsStayInsideTheBounds()
        {
            var w = new World(1);
            float speed = (SimConfig.SamSpawnRadius - SimConfig.SamStopRadius) / (SimConfig.SamStopTime - SimConfig.SamSpawnTime);
            Assert.That(speed, Is.LessThanOrEqualTo(60f), "a truck, not a jet");
            Assert.That(SimConfig.SamStopTime, Is.LessThanOrEqualTo(SimConfig.SamInnerTime), "the circle stands before trucks come up inside it");
            float near = float.MaxValue, far = 0f, waiting = 0f;
            for (int deg = 0; deg < 360; deg++)
            {
                var dir = SimMath.Yaw(SimMath.Forward, deg * SimMath.Deg2Rad);
                near = Math.Min(near, SamSites.Edge(w, dir, SimConfig.SamStopTime));
                far = Math.Max(far, SamSites.Edge(w, dir, SimConfig.SamStopTime));
                waiting = Math.Max(waiting, SamSites.Edge(w, dir, SimConfig.SamInnerTime - 60f));
                Assert.That(SamSites.Edge(w, dir, SimConfig.SamSpawnTime), Is.GreaterThan(SimConfig.SpawnDepth + 2000f), "nobody still at the start is in reach as they spawn");
            }
            Assert.That(near, Is.GreaterThanOrEqualTo(SimConfig.MergeRange / 2f), "room to fight at the end");
            Assert.That(far, Is.LessThan(near + 1000f), "no gap between two trucks to hide in");
            Assert.That(waiting, Is.LessThanOrEqualTo(Plans.Cap.RoleFor(0, 2).CommitRange / 2f), "two teams that wait are inside each other's commit range before trucks come up in the middle");
        }

        /// <summary>
        /// Owner, 2026-12-29: no match ends on time, so more trucks come up at random, closer and closer to the middle, until
        /// nowhere is safe.
        /// </summary>
        [Test]
        public void TrucksComeUpNearerAndNearerUntilNowhereIsSafe()
        {
            float covered = SimConfig.SamInnerTime + (SimConfig.SamInnerSteps - 1) * SimConfig.SamInnerEvery;
            Assert.That(covered, Is.LessThanOrEqualTo(480f), "nowhere left by 8 minutes, the most a match should take");
            for (int seed = 1; seed <= 40; seed++)
            {
                var w = new World(seed);
                Assert.That(SamSites.Inner(w, SimConfig.SamInnerTime - 0.1f), Is.Zero);
                Assert.That(SamSites.Haven(w, SimConfig.SamInnerTime - 0.1f, out var middle) && middle == Vector3.Zero, "until then the middle is home");
                float last = SimConfig.SamStopRadius;
                for (int k = 0; k < SimConfig.SamInnerSteps; k++)
                {
                    float at = SimConfig.SamInnerTime + k * SimConfig.SamInnerEvery;
                    Assert.That(SamSites.Inner(w, at + 0.1f), Is.EqualTo(k + 1));
                    float d = SimMath.Flat(SamSites.Position(w, SimConfig.SamCount + k, at)).Length();
                    Assert.That(d, Is.LessThan(last));
                    last = d;
                }
                Assert.That(last, Is.Zero.Within(1f));
                Assert.That(SamSites.Haven(w, covered, out _), Is.False);
                for (int deg = 0; deg < 360; deg += 10)
                    for (float r = 0f; r <= 40000f; r += 500f)
                        Assert.That(SamSites.Room(w, SimMath.Yaw(SimMath.Forward, deg * SimMath.Deg2Rad) * r, covered), Is.LessThan(0f), $"seed {seed}: {r} m out");
            }
            var a = SamSites.Position(new World(1), SimConfig.SamCount, 0f);
            Assert.That(SamSites.Position(new World(1), SimConfig.SamCount, 500f), Is.EqualTo(a), "the seed alone says where, on every machine");
            Assert.That(SamSites.Position(new World(2), SimConfig.SamCount, 0f), Is.Not.EqualTo(a), "and another match has them elsewhere");
        }

        /// <summary>Two pilots who never shoot and only save themselves: the trucks still end it.</summary>
        [Test]
        public void TwoJetsThatOnlyDefendCannotHoldOut()
        {
            var careful = new BotStyle { Name = "Careful", Defend = true, Burner = true, Tactics = true };
            for (int seed = 1; seed <= 6; seed++)
            {
                var w = MatchSetup.Create(new MatchStart { Seed = seed * 7919, TeamSize = 1, Level = 2 }, Terrain.Shared);
                foreach (var a in w.Aircraft) { ((BotBrain)a.Pilot).Style = careful; a.Missiles = 0; }
                while (w.State == MatchState.Running && w.Time < 600f) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
                Assert.That(w.State, Is.EqualTo(MatchState.Over), $"seed {seed} still going after ten minutes");
                Assert.That(w.Winner, Is.Not.EqualTo(-1));
            }
        }

        /// <summary>Flies level the way it points until told otherwise, and answers no missile.</summary>
        private sealed class Runner : IPilot
        {
            public Vector3 Way;
            public bool Dodge;
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput();
                float maxG = 4f;
                Vector3 way = Way;
                if (Dodge && me.Incoming != null)
                {
                    way = SimMath.Yaw(SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward), MathF.PI * 0.5f);
                    maxG = 9f;
                    input.Flares = me.IncomingTime < 2f;
                }
                Autopilot.Steer(me, way + new Vector3(0, 0.05f, 0), ref input, maxG); // no safety: that would turn it home
                Autopilot.HoldSpeed(me, 300f, ref input, !(Dodge && me.Incoming != null));
            }
        }

        private static Aircraft Fly(float out_, bool dodge, float seconds, out int fired, out int beaten)
        {
            var w = new World(1) { Time = SimConfig.SamStopTime };
            var a = w.Spawn(AircraftType.RateJet, 0, AtATruck * out_ + new Vector3(0, 4000f, 0), AtATruck, 250f, new Runner { Way = AtATruck, Dodge = dodge });
            T.Park(w, 1).Position = new Vector3(0, 3000f, 0); // inside, so none are fired at it
            fired = beaten = 0;
            for (int i = 0; i < seconds * 60 && a.Alive; i++)
            {
                w.Tick(SimConfig.Dt);
                foreach (var e in w.Events)
                {
                    if (e.TargetId != a.Id) continue;
                    if (e.Type == SimEventType.MissileLaunched) fired++;
                    if (e.Type == SimEventType.MissileDefeated) beaten++;
                }
                w.Events.Clear();
            }
            TestContext.Out.WriteLine($"from {out_} m, dodge {dodge}: alive {a.Alive} at {w.Time - SimConfig.SamStopTime:0.0} s, fired {fired}, beaten {beaten}, flares {a.Flares}, {SimMath.Flat(a.Position).Length()} m out, {a.DeathCause}");
            return a;
        }

        [TestCase(6000f, TestName = "AJetThatFliesIntoTheirReachIsShotDown")]
        [TestCase(20000f, TestName = "AJetThatRunsOutPastTheTrucksIsShotDown")]
        [TestCase(35000f, TestName = "AJetAlreadyFarOutsideIsShotDown")]
        public void Runs(float from)
        {
            var a = Fly(from, false, 80f, out _, out _);
            Assert.That(a.Alive, Is.False);
            Assert.That(a.DeathCause, Is.EqualTo(World.SamKill));
        }

        [Test]
        public void HardTurnsAndFlaresBeatTheFirstMissile()
        {
            Fly(6000f, true, 60f, out _, out int beaten);
            Assert.That(beaten, Is.GreaterThan(0));
        }

        [Test]
        public void AJetInsideIsLeftAlone()
        {
            var w = new World(1) { Time = SimConfig.SamStopTime };
            var a = T.Jet(w, 0, AtATruck * (SimConfig.SamStopRadius - SimConfig.SamReach - 100f) + new Vector3(0, 3000f, 0), SimMath.Forward, 0f);
            a.Frozen = true;
            T.Park(w, 1).Position = new Vector3(0, 3000f, 0);
            T.Run(w, 20f);
            Assert.That(a.SamTime, Is.EqualTo(0f));
            Assert.That(w.Missiles, Is.Empty);
        }

        /// <summary>A place no truck sees 150 m above the ground, though they reach it, and one of them sees well above it.</summary>
        private static Vector3 BehindAMountain(World w, float time)
        {
            var firing = new System.Collections.Generic.List<int>();
            for (float r = 3000f; r < 12000f; r += 250f)
                for (int deg = 0; deg < 360; deg += 5)
                {
                    var p = SimMath.Yaw(SimMath.Forward, deg * SimMath.Deg2Rad) * r;
                    p.Y = w.Surface(p) + 150f;
                    SamSites.Firing(w, p, time, firing);
                    if (firing.Count == 0 && SamSites.Room(w, p, time) < 0f) return p;
                }
            Assert.Fail("no hiding place on this map");
            return default;
        }

        /// <summary>Owner, 2026-12-29: a site needs line of sight to detect a jet and to launch at it.</summary>
        [Test]
        public void ATruckFiresOnlyAtAJetItSees()
        {
            int Fired(bool above)
            {
                var w = new World(1, Terrain.Shared) { Time = SamSites.HuntTime };
                Vector3 at = BehindAMountain(w, w.Time);
                if (above) at.Y += 5000f;
                var a = T.Jet(w, 0, at, SimMath.Forward, 0f);
                a.Frozen = true;
                T.Park(w, 1).Position = new Vector3(0, 60000f, 0);
                T.Run(w, SimConfig.SamFirstShot + 1f);
                return w.Missiles.FindAll(m => m.TargetId == a.Id).Count;
            }
            Assert.That(Fired(false), Is.Zero, "behind the mountain");
            Assert.That(Fired(true), Is.GreaterThan(0), "over it");
        }

        /// <summary>No match may stand still because a jet sits behind a mountain: once nowhere is out of reach, a truck comes up that sees it.</summary>
        [Test]
        public void AJetTheGroundHidesGetsATruckOfItsOwn()
        {
            var w = new World(1, Terrain.Shared) { Time = SamSites.HuntTime };
            var a = T.Jet(w, 0, BehindAMountain(w, w.Time), SimMath.Forward, 0f);
            a.Frozen = true;
            T.Park(w, 1).Position = new Vector3(0, 60000f, 0);
            T.Run(w, SimConfig.SamHuntAfter + 0.5f);
            Assert.That(w.SamHunters, Has.Count.GreaterThanOrEqualTo(1));
            Assert.That(SamSites.JustUp(w, 2.5f), Is.True, "the HUD says so");
            Assert.That(w.SamHunters.Exists(t => SimMath.Flat(t.At - a.Position).Length() < 6000f));

            var copy = new World(1, Terrain.Shared);
            T.Jet(copy, 0, Vector3.Zero, SimMath.Forward, 0f);
            T.Jet(copy, 1, Vector3.Zero, SimMath.Forward, 0f);
            Snapshot.FromBytes(Snapshot.Capture(w, w.Ticks).ToBytes(a.Id, 0)).ApplyTo(copy);
            Assert.That(copy.SamHunters, Is.EqualTo(w.SamHunters), "and a client is told where it is");

            bool fired = false;
            for (int i = 0; i < 60 * 6; i++) { w.Tick(SimConfig.Dt); fired |= w.Events.Exists(e => e.Type == SimEventType.MissileLaunched && e.TargetId == a.Id); w.Events.Clear(); }
            Assert.That(fired, Is.True);
        }

        /// <summary>What a client is sent is enough to know a truck's missile from a jet's.</summary>
        [Test]
        public void ATrucksMissileSurvivesTheSnapshot()
        {
            var w = new World(1) { Time = SimConfig.SamStopTime };
            var a = T.Jet(w, 0, AtATruck * 8000f + new Vector3(0, 3000f, 0), SimMath.Forward, 0f);
            a.Frozen = true;
            T.Park(w, 1).Position = new Vector3(0, 3000f, 0);
            T.Run(w, SimConfig.SamFirstShot + 0.5f);
            Assert.That(w.Missiles, Has.Count.EqualTo(1));
            var copy = new World(1);
            T.Jet(copy, 0, Vector3.Zero, SimMath.Forward, 0f);
            T.Jet(copy, 1, Vector3.Zero, SimMath.Forward, 0f);
            Snapshot.FromBytes(Snapshot.Capture(w, w.Ticks).ToBytes(a.Id, 0)).ApplyTo(copy);
            var m = copy.Missiles[0];
            Assert.That((m.ShooterId, m.Team, m.TargetId), Is.EqualTo((SamSites.ShooterId, SamSites.Team, a.Id)));
            Assert.That(m.Def, Is.SameAs(WeaponDefs.Sam));
        }

        /// <summary>
        /// Two Cap teams orbit at home 30 km apart and, with no SAM sites, would circle for ever. The trucks push them into each
        /// other's commit range: every match has a winner, no bot is shot down by a truck before they come up in the
        /// middle, and the same seed repeats bit for bit.
        /// </summary>
        [Test]
        public void CapVersusCapIsAlwaysDecidedAndNoBotDiesToTheSamsWhileThereIsRoom()
        {
            ulong Play(int seed, out World w)
            {
                var types = new[] { AircraftType.Base, AircraftType.Base };
                w = World.CreateMatch(types, types, seed * 7919, Terrain.Shared);
                Plans.Cap.Assign(w, 0);
                Plans.Cap.Assign(w, 1);
                while (w.State == MatchState.Running && w.Time < 900f)
                {
                    w.Tick(SimConfig.Dt);
                    foreach (var e in w.Events)
                        if (e.Type == SimEventType.Kill && w.Time < SimConfig.SamInnerTime)
                            Assert.That(w.Get(e.TargetId).DeathCause, Is.Not.EqualTo(World.SamKill), $"seed {seed}: jet {e.TargetId} was shot down by a SAM site at {w.Time:0} s");
                    w.Events.Clear();
                }
                return StateHash.Fold(w).Value;
            }

            ulong first = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                ulong end = Play(seed, out var w1);
                if (seed == 1) first = end;
                Assert.That((w1.State, w1.Winner), Is.Not.EqualTo((MatchState.Running, -1)).And.Not.EqualTo((MatchState.Over, -1)), $"seed {seed} has a winner");
            }
            Assert.That(Play(1, out _), Is.EqualTo(first), "the same seed gives the same final state");
        }
    }
}
