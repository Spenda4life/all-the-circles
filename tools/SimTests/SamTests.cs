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
            Assert.That(SamSites.Distance(SimConfig.TimeLimit), Is.EqualTo(SimConfig.SamStopRadius).Within(1f));
            Assert.That(SamSites.Edge(w, AtATruck, SimConfig.SamSpawnTime), Is.EqualTo(SimConfig.SamSpawnRadius - SimConfig.SamReach).Within(1f));
            for (int i = 0; i < SimConfig.SamCount; i++)
                Assert.That(SimMath.Flat(SamSites.Position(w, i, 200f)).Length(), Is.EqualTo(SamSites.Distance(200f)).Within(1f));
        }

        [Test]
        public void NoSpawnTimeBeforeTheLimitMeansNoTrucks()
        {
            float was = SimConfig.SamSpawnTime;
            try
            {
                SimConfig.SamSpawnTime = SimConfig.TimeLimit;
                Assert.That(SamSites.Room(new World(1), AtATruck * 50000f, SimConfig.TimeLimit), Is.EqualTo(float.PositiveInfinity));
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
            Assert.That(SimConfig.SamStopTime, Is.LessThanOrEqualTo(SimConfig.TimeLimit - 60f), "a minute with the space at its smallest");
            float near = float.MaxValue, far = 0f, waiting = 0f;
            for (int deg = 0; deg < 360; deg++)
            {
                var dir = SimMath.Yaw(SimMath.Forward, deg * SimMath.Deg2Rad);
                near = Math.Min(near, SamSites.Edge(w, dir, SimConfig.SamStopTime));
                far = Math.Max(far, SamSites.Edge(w, dir, SimConfig.SamStopTime));
                waiting = Math.Max(waiting, SamSites.Edge(w, dir, SimConfig.TimeLimit - 180f));
                Assert.That(SamSites.Edge(w, dir, SimConfig.SamSpawnTime), Is.GreaterThan(SimConfig.SpawnDepth + 2000f), "nobody still at the start is in reach as they spawn");
            }
            Assert.That(near, Is.GreaterThanOrEqualTo(SimConfig.MergeRange / 2f), "room to fight at the end");
            Assert.That(far, Is.LessThan(near + 1000f), "no gap between two trucks to hide in");
            Assert.That(waiting, Is.LessThanOrEqualTo(Plans.Cap.RoleFor(0, 2).CommitRange / 2f), "two teams that wait are inside each other's commit range with 180 s left");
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
        /// Two Cap teams orbit at home 30 km apart and, with no SAM sites, draw every time. The trucks push them into each
        /// other's commit range: most matches are decided (about 1 in 7 one-on-ones still ends in a draw, so no single seed
        /// says much), no bot is shot down by a truck, and the same seed repeats bit for bit.
        /// </summary>
        [Test]
        public void CapVersusCapIsMostlyDecidedAndNoBotDiesToTheSams()
        {
            ulong Play(int seed, out World w)
            {
                var types = new[] { AircraftType.Base, AircraftType.Base };
                w = World.CreateMatch(types, types, seed * 7919, Terrain.Shared);
                Plans.Cap.Assign(w, 0);
                Plans.Cap.Assign(w, 1);
                while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
                return StateHash.Fold(w).Value;
            }

            const int Matches = 12;
            int decided = 0;
            ulong first = 0;
            for (int seed = 1; seed <= Matches; seed++)
            {
                ulong end = Play(seed, out var w1);
                if (seed == 1) first = end;
                foreach (var a in w1.Aircraft)
                    Assert.That(a.DeathCause, Is.Not.EqualTo(World.SamKill), $"seed {seed}: jet {a.Id} was shot down by a SAM site");
                if (w1.Winner != -1) decided++;
            }
            Assert.That(decided, Is.GreaterThanOrEqualTo(Matches / 2), "matches decided before the time limit");
            Assert.That(Play(1, out _), Is.EqualTo(first), "the same seed gives the same final state");
        }
    }
}
