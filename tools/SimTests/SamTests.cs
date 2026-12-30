using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The SAM sites: they come up one at a time in five rings, each on its own clock, until the map is full. A jet in the reach and
    /// sight of one is fired at with real missiles.
    /// </summary>
    public class SamTests
    {
        private static float Out(Vector3 at) => at.Length() / 1852f; // NM

        /// <summary>
        /// Owner, 2026-12-30: past 25 NM one every 15 s, 15 to 25 NM every minute, 5 to 15 NM the first at 5:00 and then every 2 minutes, the
        /// middle at 11:00, and nothing within 15 NM before 4:00.
        /// </summary>
        [Test]
        public void EachRingFillsOnItsOwnClock()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var w = new World(seed);
                var up = new int[4];
                foreach (var (at, since) in w.SamPlan)
                {
                    if (since > 660f) break;
                    float far = Out(at);
                    int ring = at == Vector3.Zero ? 3 : far >= 25f ? 0 : far >= 15f ? 1 : 2;
                    up[ring]++;
                    Assert.That(ring == 3 ? since == 660f : ring == 2 ? since >= 300f && since % 120f == 60f : since % (ring == 1 ? 60f : 15f) == 0f, $"seed {seed}: ring {ring} at {since} s");
                    Assert.That(far, Is.GreaterThanOrEqualTo(15f).Or.EqualTo(0f).Or.InRange(5f, 15f));
                    if (since < 240f) Assert.That(far, Is.GreaterThanOrEqualTo(15f));
                    Assert.That(Math.Max(Math.Abs(at.X), Math.Abs(at.Z)), Is.LessThanOrEqualTo(SamSites.Edge));
                }
                Assert.That(up[0], Is.InRange(20, 44), "it may be full by then");
                Assert.That((up[1], up[2], up[3]), Is.EqualTo((11, 4, 1)), $"seed {seed}");
            }
        }

        /// <summary>Never inside another's reach, until the whole map is in reach. Only the one on the middle comes up whatever is near it.</summary>
        [Test]
        public void TheyFillTheMapWithoutStandingInEachOthersReach()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var w = new World(seed);
                for (int i = 0; i < w.SamPlan.Length; i++)
                    for (int j = 0; j < i; j++)
                        if (w.SamPlan[i].At != Vector3.Zero)
                            Assert.That(Vector3.Distance(w.SamPlan[i].At, w.SamPlan[j].At), Is.GreaterThanOrEqualTo(SimConfig.SamReach - 1f), $"seed {seed}: {i} and {j}");
                Assert.That(w.SamPlan.Length, Is.LessThan(SimConfig.SamMost), "it stops because the map is full");
                float end = w.SamPlan[^1].Since;
                for (float x = -SamSites.Edge; x <= SamSites.Edge; x += 1000f)
                    for (float z = -SamSites.Edge; z <= SamSites.Edge; z += 1000f)
                        Assert.That(SamSites.Room(w, new Vector3(x, 0f, z), end), Is.LessThan(600f), $"seed {seed}: nothing reaches {x}, {z}");
            }
        }

        /// <summary>A new one tends to go where there is none: farther from the others than a blind draw on the same ring's free ground.</summary>
        [Test]
        public void TheyPreferTheEmptyParts()
        {
            float theirs = 0f, blind = 0f;
            var draw = new SimRandom(1);
            for (int seed = 1; seed <= 100; seed++)
            {
                var w = new World(seed);
                for (int i = 1; i < 26; i++)
                {
                    if (Out(w.SamPlan[i].At) is < 15f or >= 25f) continue;
                    Vector3 q;
                    do q = new Vector3(draw.Range(-1f, 1f), 0f, draw.Range(-1f, 1f)) * SamSites.Edge; while (Out(q) is < 15f or >= 25f || Near(q) < SimConfig.SamReach);
                    theirs += Near(w.SamPlan[i].At);
                    blind += Near(q);
                    float Near(Vector3 p) { float d = float.MaxValue; for (int j = 0; j < i; j++) d = Math.Min(d, Vector3.Distance(p, w.SamPlan[j].At)); return d; }
                }
            }
            Assert.That(theirs, Is.GreaterThan(blind * 1.08f));
        }

        [Test]
        public void TheSeedAloneSaysWhere()
        {
            Assert.That(new World(1).SamPlan, Is.EqualTo(new World(1).SamPlan));
            Assert.That(new World(2).SamPlan, Is.Not.EqualTo(new World(1).SamPlan));
        }

        [Test]
        public void FirstTimesOfInfinityMeanNone()
        {
            var was = (float[])SimConfig.SamFirst.Clone();
            try
            {
                Array.Fill(SimConfig.SamFirst, float.PositiveInfinity);
                Assert.That(SamSites.Room(new World(1), new Vector3(50000f, 0f, 0f), 3600f), Is.EqualTo(float.PositiveInfinity));
                Assert.That(SamSites.Out(new World(1), 3600f), Is.False);
            }
            finally { was.CopyTo(SimConfig.SamFirst, 0); }
        }

        /// <summary>Bounds on the defaults, so a retune that breaks one fails here.</summary>
        [Test]
        public void DefaultsStayInsideTheBounds()
        {
            Assert.That(SamSites.HuntTime, Is.LessThanOrEqualTo(660f), "nowhere is safe from 11 minutes on");
            for (int seed = 1; seed <= 40; seed++)
            {
                var w = new World(seed);
                Assert.That(SamSites.Room(w, Vector3.Zero, SimConfig.SamFirst[2] - 1f), Is.GreaterThan(0f), "the middle is free until the ring round it gets one");
                Assert.That(SamSites.Haven(w, SamSites.HuntTime - 1f, out _), "there is room somewhere until then");
                Assert.That(SamSites.Haven(w, SamSites.HuntTime, out _), Is.False);
                foreach (float r in new[] { 0f, 10000f, 40000f })
                    Assert.That(SamSites.Hunted(w, new Vector3(r, 0f, 0f), SamSites.HuntTime), "wherever a jet is, one comes for it");
                Assert.That(SamSites.Hunted(w, new Vector3(40000f, 0f, 0f), 200f), Is.False);
                Assert.That(SamSites.Hunted(w, new Vector3(0f, 0f, SamSites.Edge + 1f), 200f), "nobody leaves the map");
            }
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
                while (w.State == MatchState.Running && w.Time < 900f) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
                Assert.That(w.State, Is.EqualTo(MatchState.Over), $"seed {seed} still going after fifteen minutes");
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
            var w = new World(1) { Time = SamSites.HuntTime };
            var a = w.Spawn(AircraftType.RateJet, 0, SimMath.Forward * out_ + new Vector3(0, 4000f, 0), SimMath.Forward, 250f, new Runner { Way = SimMath.Forward, Dodge = dodge });
            T.Park(w, 1).Position = new Vector3(0, 60000f, 0); // out of it all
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
            TestContext.Out.WriteLine($"from {out_} m, dodge {dodge}: alive {a.Alive} at {w.Time - SamSites.HuntTime:0.0} s, fired {fired}, beaten {beaten}, flares {a.Flares}, {SimMath.Flat(a.Position).Length()} m out, {a.DeathCause}");
            return a;
        }

        [TestCase(3000f, TestName = "AJetInTheirReachIsShotDown")]
        [TestCase(20000f, TestName = "AJetThatRunsOutThroughTheRingsIsShotDown")]
        [TestCase(52000f, TestName = "AJetThatLeavesTheMapIsShotDown")]
        public void Runs(float from)
        {
            var a = Fly(from, false, 80f, out _, out _);
            Assert.That(a.Alive, Is.False);
            Assert.That(a.DeathCause, Is.EqualTo(World.SamKill));
        }

        [Test]
        public void HardTurnsAndFlaresBeatTheFirstMissile()
        {
            Fly(3000f, true, 60f, out _, out int beaten);
            Assert.That(beaten, Is.GreaterThan(0));
        }

        [Test]
        public void AJetOutOfReachIsLeftAlone()
        {
            var w = new World(1) { Time = SimConfig.SamFirst[2] - 30f };
            var a = T.Jet(w, 0, new Vector3(0, 3000f, 0), SimMath.Forward, 0f);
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
            Assert.That(SamSites.JustUp(w, a.Position, 2.5f), Is.True, "the HUD says so");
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
            var w = new World(1);
            var a = T.Jet(w, 0, w.SamPlan[0].At + new Vector3(3000f, 3000f, 0), SimMath.Forward, 0f);
            a.Frozen = true;
            T.Park(w, 1).Position = new Vector3(0, 60000f, 0);
            w.Time = w.SamPlan[0].Since;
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
        /// Two Cap teams orbit at home 30 km apart and, with no SAM sites, would circle for ever. The sites push them into each
        /// other's commit range: every match has a winner, most bots get out of the way of one until the middle has its own,
        /// and the same seed repeats bit for bit.
        /// </summary>
        [Test]
        public void CapVersusCapIsAlwaysDecidedAndMostBotsGetOutOfTheSamsWayWhileThereIsRoom()
        {
            int caught = 0;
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
                        if (e.Type == SimEventType.Kill && w.Time < SamSites.HuntTime && w.Get(e.TargetId).DeathCause == World.SamKill) caught++;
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
            Assert.That(caught, Is.LessThan(12), "one can come up right by a jet, but most of the 48 get out while there is room");
            Assert.That(Play(1, out _), Is.EqualTo(first), "the same seed gives the same final state");
        }
    }
}
