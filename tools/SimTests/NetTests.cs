using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    public class NetTests
    {
        private static readonly AircraftType[] One = { AircraftType.Base };

        [Test]
        public void InputMessageRoundTrips()
        {
            var m = new InputMessage
            {
                Tick = 1234, AircraftId = 3, MissileShots = 2, ViewLag = 24.5f,
                Input = new ControlInput { Pitch = 0.5f, Roll = -0.25f, Throttle = 0.8f, FireGun = true, Flares = true, Designated = 8 },
                View = new PilotView { Person = true, TsdZoom = -1, DesignatedId = 7, Yaw = -4500, Pitch = 321, Camera = PilotView.HalfMetres(36f) },
            };
            var r = InputMessage.FromBytes(m.ToBytes());
            Assert.That(r.Tick, Is.EqualTo(1234));
            Assert.That(r.AircraftId, Is.EqualTo(3));
            Assert.That(r.MissileShots, Is.EqualTo(2));
            Assert.That(r.ViewLag, Is.EqualTo(24.5f));
            Assert.That(r.View, Is.EqualTo(m.View));
            Assert.That(r.Input.Pitch, Is.EqualTo(0.5f));
            Assert.That(r.Input.Roll, Is.EqualTo(-0.25f));
            Assert.That(r.Input.Throttle, Is.EqualTo(0.8f));
            Assert.That(r.Input.FireGun && r.Input.Flares, Is.True);
            Assert.That(r.Input.Designated, Is.EqualTo(8), "what missiles lock is the view's designated enemy");
            Assert.That(r.Input.FireMissile, Is.False, "the missile travels as a shot count, not a flag");

            var quiet = InputMessage.FromBytes(new InputMessage { Input = new ControlInput { FireGun = false, Flares = true } }.ToBytes());
            Assert.That(quiet.Input.FireGun, Is.False);
            Assert.That(quiet.Input.Flares, Is.True);
            Assert.That(quiet.Input.OverPull, Is.False);
            Assert.That(quiet.Input.Designated, Is.Zero, "nobody designated");
            Assert.That(InputMessage.FromBytes(new InputMessage { Input = new ControlInput { Designated = 3 } }.ToBytes()).Input.Designated, Is.EqualTo(3),
                "a bot flying a client designates too, with no view of its own");
            Assert.That(InputMessage.FromBytes(new InputMessage { Input = new ControlInput { OverPull = true } }.ToBytes()).Input.OverPull, Is.True,
                "the limiter-off switch reaches the host");
        }

        [Test]
        public void SnapshotRoundTripsAndRebuildsTheClientWorld()
        {
            var server = World.CreateMatch(One, One, 42);
            for (int i = 0; i < 120; i++) server.Tick(SimConfig.Dt);
            var shooter = server.Aircraft[0];
            server.Missiles.Add(new Missile
            {
                Id = 99, Def = WeaponDefs.Missile, ShooterId = shooter.Id, Team = 0, TargetId = 1, TrackId = 1,
                Position = new Vector3(1, 2, 3), Velocity = new Vector3(0, 0, 500), Age = 1.5f, Detected = true,
            });
            server.Aircraft[1].Health = 37f;
            server.Aircraft[1].Missiles = 2;
            server.Bullets.Add(new Bullet { Velocity = new Vector3(0, 0, 1200), Age = 0.05f, OwnerId = 1, Serial = 7, Team = 1, Tick = 118, Late = 0.004f, SpreadX = 0.001f, SpreadY = -0.002f });
            server.Bullets.Add(new Bullet { Velocity = new Vector3(0, 0, 1200), Age = 0.75f, OwnerId = 1, Serial = 3, Team = 1, Tick = 75 });

            var acks = new Dictionary<int, int> { [0] = 117 };
            var bytes = Snapshot.Capture(server, 120, acks).ToBytes();
            var snap = Snapshot.FromBytes(bytes);
            Assert.That(snap.Tick, Is.EqualTo(120));
            Assert.That(snap.Time, Is.EqualTo(server.Time));
            Assert.That(snap.Aircraft.Count, Is.EqualTo(2));
            Assert.That(snap.Aircraft[0].AckInputTick, Is.EqualTo(117));
            Assert.That(snap.Aircraft[1].AckInputTick, Is.EqualTo(-1));
            Assert.That(snap.Missiles.Single().Id, Is.EqualTo(99));
            Assert.That(snap.Missiles.Single().Track, Is.EqualTo(TrackKind.Aircraft));
            Assert.That(snap.Missiles.Single().Detected, Is.True);
            var round = snap.Rounds.Single(); // only the young one: the client already flies the old one
            Assert.That(round.OwnerId, Is.EqualTo(1));
            Assert.That(round.Serial, Is.EqualTo(7));
            Assert.That(round.Tick, Is.EqualTo(118));
            Assert.That(round.Late, Is.EqualTo(0.004f).Within(SimConfig.Dt / 255f));
            Assert.That(round.SpreadX, Is.EqualTo(0.001f).Within(WeaponDefs.Gun.WidestSpread / 127f));
            Assert.That(round.SpreadY, Is.EqualTo(-0.002f).Within(WeaponDefs.Gun.WidestSpread / 127f));

            var client = World.CreateMatch(One, One, 42);
            snap.ApplyTo(client);
            Assert.That(client.Time, Is.EqualTo(server.Time));
            for (int i = 0; i < 2; i++)
            {
                Aircraft s = server.Aircraft[i], c = client.Aircraft[i];
                Assert.That(c.Id, Is.EqualTo(s.Id));
                Assert.That(c.Position, Is.EqualTo(s.Position));
                Assert.That(c.Velocity, Is.EqualTo(s.Velocity));
                Assert.That(c.Rotation, Is.EqualTo(s.Rotation));
                Assert.That(c.Body.Rates, Is.EqualTo(s.Body.Rates));
                Assert.That(c.Body.Controls, Is.EqualTo(s.Body.Controls), "the flight computer's memory, for prediction");
                Assert.That(c.Health, Is.EqualTo(s.Health));
                Assert.That(c.Missiles, Is.EqualTo(s.Missiles));
                Assert.That(c.LockTargetId, Is.EqualTo(s.LockTargetId));
            }
            var cm = client.Missiles.Single();
            Assert.That(cm.Position, Is.EqualTo(new Vector3(1, 2, 3)));
            Assert.That(cm.Homing(1), Is.True);
            Assert.That(client.Aircraft[1].Incoming, Is.SameAs(cm), "sensors are rebuilt from the snapshot");
            Assert.That(client.Bullets, Is.Empty, "rounds are the NetClient's to fly");

            // Made for jet 0: its own jet exact, the other packed (close, for drawing), its team's radar only.
            var mine = Snapshot.FromBytes(Snapshot.Capture(server, 120, acks).ToBytes(shooter.Id, shooter.Team));
            Assert.That(mine.Aircraft[0].Controls, Is.EqualTo(shooter.Body.Controls));
            Assert.That(mine.Aircraft[0].Position, Is.EqualTo(shooter.Position));
            var other = mine.Aircraft[1];
            var truth = server.Aircraft[1];
            Assert.That(other.Position, Is.EqualTo(truth.Position), "positions are never rounded");
            Assert.That(Vector3.Distance(other.Velocity, truth.Velocity), Is.LessThan(0.05f));
            Assert.That(Quaternion.Dot(other.Rotation, truth.Rotation), Is.GreaterThan(0.99999f).Or.LessThan(-0.99999f));
            Assert.That(other.Health, Is.EqualTo(37f).Within(0.1f));
            Assert.That(other.Missiles, Is.EqualTo(2));
            Assert.That(other.AckInputTick, Is.EqualTo(-1));
            Assert.That(mine.Sweep.All(b => b.Team == shooter.Team), Is.True);

            // With no room the snapshot is just its jets and radar: what the host reserves for it before the events.
            var bare = Snapshot.Capture(server, 120, acks);
            Assert.That(bare.ToBytes(shooter.Id, shooter.Team, budget: 0).Length, Is.EqualTo(bare.MandatoryBytes(shooter.Id, shooter.Team)));
            Assert.That(bare.LeftOut, Is.EqualTo(2), "the missile and the young round");
            Assert.That(Snapshot.FromBytes(bare.ToBytes(shooter.Id, shooter.Team, budget: 0)).Missiles, Is.Empty);
        }

        [Test]
        public void LinkDelaysMessages()
        {
            var link = new SimulatedLink(0.1f, 0f, 0f, 1);
            var got = new List<byte[]>();
            link.Send(new byte[] { 1 }, 0f);
            link.Send(new byte[] { 2 }, 0.05f);
            link.Receive(0.099f, got);
            Assert.That(got, Is.Empty);
            link.Receive(0.1f, got);
            Assert.That(got.Select(b => b[0]), Is.EqualTo(new byte[] { 1 }));
            link.Receive(1f, got);
            Assert.That(got.Select(b => b[0]), Is.EqualTo(new byte[] { 1, 2 }));
            Assert.That(link.Delivered, Is.EqualTo(2));
            Assert.That(link.BytesSent, Is.EqualTo(2));
        }

        [Test]
        public void LinkLosesAboutTheSetShare()
        {
            var link = new SimulatedLink(0f, 0.05f, 0.3f, 7);
            for (int i = 0; i < 5000; i++) link.Send(new byte[1], i * 0.01f);
            var got = new List<byte[]>();
            link.Receive(1000f, got);
            Assert.That(link.Dropped + got.Count, Is.EqualTo(5000));
            Assert.That(link.Dropped / 5000f, Is.InRange(0.27f, 0.33f));

            var dead = new SimulatedLink(0f, 0f, 1f, 7);
            dead.Send(new byte[1], 0f);
            dead.Receive(10f, got = new List<byte[]>());
            Assert.That(got, Is.Empty);
        }

        [Test]
        public void JitterNeverDeliversEarly()
        {
            var link = new SimulatedLink(0.1f, 0.05f, 0f, 3);
            for (int i = 0; i < 200; i++) link.Send(System.BitConverter.GetBytes(i * 0.01f), i * 0.01f);
            var got = new List<byte[]>();
            for (float t = 0f; t < 5f; t += 0.005f)
            {
                got.Clear();
                link.Receive(t, got);
                foreach (var b in got)
                {
                    float sent = System.BitConverter.ToSingle(b, 0);
                    Assert.That(t - sent, Is.GreaterThanOrEqualTo(0.1f - 1e-4f).And.LessThanOrEqualTo(0.155f + 1e-4f));
                }
            }
            Assert.That(link.InFlight, Is.Zero);
        }

        [Test]
        public void RemotePilotFliesEachInputOnceAtAFixedDelay()
        {
            var w = World.CreateMatch(One, One, 1);
            var me = w.Aircraft[0];
            var p = new RemotePilot();
            var input = new ControlInput();
            ControlInput Fly(int now) { p.Now = now; p.Think(w, me, SimConfig.Dt, ref input); return input; }

            Assert.That(Fly(0).Pitch, Is.Zero, "nothing arrived yet: hands off");
            Assert.That(p.AppliedTick, Is.EqualTo(-1));

            // Inputs made on ticks 1 and 2 arrive on server tick 6: a delay of 5 ticks. Each flies on its own tick.
            p.Now = 6;
            p.Offer(new InputMessage { Tick = 1, Input = new ControlInput { Pitch = 0.1f }, MissileShots = 1 });
            p.Offer(new InputMessage { Tick = 2, Input = new ControlInput { Pitch = 0.2f }, MissileShots = 1 });
            Assert.That(p.Delay, Is.EqualTo(5), "the longest trip sets the delay");
            Assert.That(Fly(6).Pitch, Is.EqualTo(0.1f));
            Assert.That(me.ViewDelay, Is.EqualTo(5 * SimConfig.Dt).Within(1e-6f), "no view lag sent: the rewind is the input's own delay");
            Assert.That(input.FireMissile, Is.True);
            Assert.That(p.AppliedTick, Is.EqualTo(1));
            Assert.That(Fly(7).Pitch, Is.EqualTo(0.2f), "the next tick flies the next input, not the newest");
            Assert.That(input.FireMissile, Is.False, "one shot per count");
            Assert.That(p.AppliedTick, Is.EqualTo(2));

            // Input 3 is lost: its slot flies on the freshest input there is, and still counts as slot 3.
            Assert.That(Fly(8).Pitch, Is.EqualTo(0.2f), "nothing newer had arrived on tick 8");
            Assert.That(p.AppliedTick, Is.EqualTo(3));
            Assert.That(p.StoodIn, Is.EqualTo(1));
            p.Now = 9;
            p.Offer(new InputMessage { Tick = 4, Input = new ControlInput { Pitch = 0.4f }, MissileShots = 2, ViewLag = 10.5f });
            Assert.That(Fly(9).Pitch, Is.EqualTo(0.4f));
            Assert.That(me.ViewDelay, Is.EqualTo(15.5f * SimConfig.Dt).Within(1e-6f), "the pilot saw the others 10.5 ticks before making the input, 5 ticks ago");
            Assert.That(input.FireMissile, Is.True, "the lost message's shot comes with the next count");
            Assert.That(p.AppliedTick, Is.EqualTo(4));

            p.Now = 10;
            p.Offer(new InputMessage { Tick = 5, ViewLag = 1000f });
            Fly(10);
            Assert.That(me.ViewDelay, Is.EqualTo(SimConfig.MaxRewind), "a client cannot ask for more than the rewind limit");

            // A client whose clock fell behind (a hitch) sends a negative view lag: the delay already counts the lost time.
            p.Now = 31;
            p.Offer(new InputMessage { Tick = 6, ViewLag = -15f });
            Assert.That(p.Delay, Is.EqualTo(25), "the longest trip");
            Fly(31);
            Assert.That(p.AppliedTick, Is.EqualTo(6));
            Assert.That(me.ViewDelay, Is.EqualTo(10 * SimConfig.Dt).Within(1e-6f), "25 ticks of delay less the 15 the client's clock lost");
            p.Now = 32;
            p.Offer(new InputMessage { Tick = 7, ViewLag = -40f });
            Fly(32);
            Assert.That(p.AppliedTick, Is.EqualTo(7));
            Assert.That(me.ViewDelay, Is.EqualTo(0f), "a view lag below minus the delay rewinds nothing, never into the future");
        }

        [Test]
        public void ClientsSeeTheServerOneTripLate()
        {
            var fast = new NetMatch(1, 7919, 0f, 0f, 0f, predict: false);
            for (int i = 0; i < 600 && fast.Running; i++) fast.Step();
            Assert.That(fast.InputDelays, Is.Not.Empty);
            Assert.That(fast.InputDelays.Max(), Is.LessThan(1e-4f), "no latency: an input flies the very next step");
            Assert.That(fast.PositionError.Max(), Is.LessThan(20f), "only the snapshot interval behind");

            var slow = new NetMatch(1, 7919, 0.1f, 0f, 0.02f, predict: false);
            for (int i = 0; i < 600 && slow.Running; i++) slow.Step();
            Assert.That(slow.InputDelays.Min(), Is.GreaterThanOrEqualTo(0.1f - 1e-4f));
            Assert.That(slow.InputDelays.Max(), Is.LessThan(0.1f + 2f * SimConfig.Dt));
            Assert.That(slow.Clients.All(c => c.RoundTrips.Min() >= 0.2f - 1e-4f), Is.True);
            Assert.That(slow.PositionError.Average(), Is.GreaterThan(fast.PositionError.Average()));
        }

        [Test]
        public void ControlStateLetsACopyFlyExactlyAsTheOriginal()
        {
            var w = World.CreateMatch(One, One, 3);
            var a = w.Aircraft[0];
            a.Input = new ControlInput { Pitch = 0.7f, Roll = -0.4f, Throttle = 0.9f };
            for (int i = 0; i < 30; i++) a.Fly(SimConfig.Dt);

            var copy = World.CreateMatch(One, One, 3).Aircraft[0];
            var state = AircraftState.Of(a, -1);
            state.ApplyTo(copy, w);
            copy.Input = a.Input;
            for (int i = 0; i < 30; i++) { a.Fly(SimConfig.Dt); copy.Fly(SimConfig.Dt); }
            Assert.That(copy.Position, Is.EqualTo(a.Position), "replaying the same inputs from a snapshot is exact");
            Assert.That(copy.Rotation, Is.EqualTo(a.Rotation));
        }

        [Test]
        public void SnapshotsCarryWhatIsLeftSoTheClientJetWeighsTheSame()
        {
            var nm = new NetMatch(1, 11, 0.05f, 0f, 0f);
            var spent = nm.Server.Aircraft[0];
            spent.Missiles = 0;
            spent.Flares = 10;
            spent.Bombs = 1; // the only store with weight and drag
            spent.UpdateStores();
            for (int i = 0; i < 30; i++) nm.Step();
            foreach (var c in nm.Clients)
                foreach (var s in nm.Server.Aircraft)
                {
                    var v = c.View.Get(s.Id);
                    Assert.That(v.Flares, Is.EqualTo(s.Flares));
                    Assert.That(v.Missiles, Is.EqualTo(s.Missiles));
                    Assert.That(v.Body.StoresMass, Is.EqualTo(s.Body.StoresMass));
                    Assert.That(v.Body.StoresDrag, Is.EqualTo(s.Body.StoresDrag));
                }
        }

        // Lag compensation, with the geometry under control: a frozen shooter fires one round straight ahead, and a frozen
        // target is moved by hand along a line across its path. The round, fired on tick FireTick (late enough that the
        // history reaches back), reaches the line at tick `cross`.
        private const int FireTick = 40;
        private const int Rewind = 24; // ticks: 0.4 s, about what a 150 ms link needs
        private static readonly Vector3 TargetVelocity = new Vector3(200f, 0f, 0f);

        private static (int Tick, Vector3 Point) WhereTheRoundCrosses()
        {
            var w = GunRange(out _, out _);
            const float line = 400f;
            for (int t = 0; t < 160; t++)
            {
                w.Aircraft[0].Input = new ControlInput { FireGun = t == FireTick };
                w.Tick(SimConfig.Dt);
                foreach (var b in w.Bullets)
                    if (b.Position.Z >= line)
                        return (w.Ticks, Vector3.Lerp(b.PrevPosition, b.Position, (line - b.PrevPosition.Z) / (b.Position.Z - b.PrevPosition.Z)));
            }
            throw new System.InvalidOperationException("the round never crossed the line");
        }

        private static World GunRange(out Aircraft shooter, out Aircraft target)
        {
            var w = new World(5);
            shooter = w.Spawn(AircraftType.Base, 0, new Vector3(0f, 3000f, 0f), Vector3.UnitZ, 200f, null);
            target = w.Spawn(AircraftType.Base, 1, new Vector3(-5000f, 3000f, 400f), Vector3.UnitX, 200f, null);
            shooter.Frozen = target.Frozen = true;
            return w;
        }

        /// <summary>Gun hits when the target is at <paramref name="at"/> on tick <paramref name="atTick"/>, flying on.</summary>
        private static int Hits(Vector3 at, int atTick, float viewDelay, bool history)
        {
            var w = GunRange(out var shooter, out var target);
            shooter.ViewDelay = viewDelay;
            var h = new PoseHistory(w);
            if (history) w.History = h;
            int hits = 0;
            for (int t = 0; t < 160; t++)
            {
                target.Position = at + TargetVelocity * ((w.Ticks + 1 - atTick) * SimConfig.Dt); // where it is after this tick
                shooter.Input = new ControlInput { FireGun = t == FireTick }; // one round
                w.Tick(SimConfig.Dt);
                h.Record();
                foreach (var e in w.Events) if (e.Type == SimEventType.GunHit) hits++;
                w.Events.Clear();
            }
            return hits;
        }

        [Test]
        public void LagCompensationHitsTheJetWhereTheShooterSawIt()
        {
            T.OldGun(); // all of the jet counts: the rewind is the test
            try
            {
                var (cross, point) = WhereTheRoundCrosses();
                float delay = Rewind * SimConfig.Dt;
                // The shooter saw the target crossing the round's path, but that was Rewind ticks ago: it has flown on 80 m.
                Assert.That(Hits(point, cross - Rewind, delay, history: true), Is.EqualTo(1), "rewound: a hit where the shooter aimed");
                Assert.That(Hits(point, cross - Rewind, delay, history: false), Is.Zero, "no history: the server hits on the present, a miss");
                // The other way round: the target is on the path now, but the shooter saw it 80 m short of it.
                Assert.That(Hits(point, cross, delay, history: true), Is.Zero, "rewound: the shooter did not lead what it saw");
                Assert.That(Hits(point, cross, 0f, history: true), Is.EqualTo(1), "a local pilot: no rewind");
                // Half a tick: the history is read between ticks.
                Assert.That(Hits(point, cross - Rewind, delay + 0.5f * SimConfig.Dt, history: true), Is.EqualTo(1));
            }
            finally { Tuning.Reset("Gun"); }
        }

        [Test]
        public void LagCompensationRewindsTheJetsAttitudeToo()
        {
            T.OldGun(); // all of the jet counts: the rewind is the test
            try
            {
                // The target sits still, nose across the round's path (+X), centred 4 m below it. Wings level it is 3 m tall
                // seen from the side: the round passes over. Rolled 90° its 11.5 m span stands up into the round's path. It
                // was rolled when the shooter saw it, Rewind ticks before the round arrives, and is level now.
                var (cross, point) = WhereTheRoundCrosses();
                int Shoot(bool history)
                {
                    var w = GunRange(out var shooter, out var target);
                    shooter.ViewDelay = Rewind * SimConfig.Dt;
                    target.Position = point - new Vector3(0f, 4f, 0f);
                    var h = new PoseHistory(w);
                    if (history) w.History = h;
                    int hits = 0;
                    for (int t = 0; t < 160; t++)
                    {
                        bool rolled = System.Math.Abs(w.Ticks + 1 - (cross - Rewind)) <= 3; // around the moment it was seen
                        target.Rotation = SimMath.LookRotation(Vector3.UnitX, rolled ? Vector3.UnitZ : SimMath.Up);
                        shooter.Input = new ControlInput { FireGun = t == FireTick };
                        w.Tick(SimConfig.Dt);
                        h.Record();
                        foreach (var e in w.Events) if (e.Type == SimEventType.GunHit) hits++;
                        w.Events.Clear();
                    }
                    return hits;
                }
                Assert.That(Shoot(history: true), Is.EqualTo(1), "rewound: the wing the shooter saw");
                Assert.That(Shoot(history: false), Is.Zero, "no history: the level jet of now, a miss");
            }
            finally { Tuning.Reset("Gun"); }
        }

        [Test]
        public void PoseHistoryKeepsAboutTwoSecondsAndReadsBetweenTicks()
        {
            var w = World.CreateMatch(One, One, 9);
            var h = new PoseHistory(w);
            var a = w.Aircraft[0];
            var track = new List<Vector3> { a.Position };
            var turns = new List<Quaternion> { a.Rotation };
            for (int t = 0; t < 200; t++) { w.Tick(SimConfig.Dt); h.Record(); track.Add(a.Position); turns.Add(a.Rotation); }
            Assert.That(h.PoseAt(a, 150f, out _, out var q), Is.True);
            Assert.That(q, Is.EqualTo(turns[150]), "the attitude is kept too");
            Assert.That(h.PoseAt(a, 150.5f, out _, out q), Is.True);
            Assert.That(Quaternion.Dot(q, Quaternion.Slerp(turns[150], turns[151], 0.5f)), Is.GreaterThan(0.99999f));
            Assert.That(h.PositionAt(a, 150f, out var p), Is.True);
            Assert.That(p, Is.EqualTo(track[150]));
            Assert.That(h.PositionAt(a, 150.25f, out p), Is.True);
            Assert.That(Vector3.Distance(p, Vector3.Lerp(track[150], track[151], 0.25f)), Is.LessThan(1e-3f));
            Assert.That(h.PositionAt(a, 200f, out p) && p == a.Position, Is.True, "now");
            Assert.That(h.PositionAt(a, 200 - PoseHistory.Length + 1, out _), Is.True);
            Assert.That(h.PositionAt(a, 200 - PoseHistory.Length, out _), Is.False, "too old: the round hits the present instead");
            Assert.That(PoseHistory.Length * SimConfig.Dt, Is.GreaterThan(SimConfig.MaxRewind + SimConfig.Dt));
        }

        // The thresholds of docs/decisions.md (2026-12-07): at 150 ms and 2% loss, a correction under 1 m at p99 and 10 m at
        // most; other jets within 0.5 m on average and 2 m at p95 of where the server had them at the time shown.
        [Test]
        public void PredictionAndInterpolationStayCloseToTheServerAt150ms()
        {
            var nm = new NetMatch(1, 7919, 0.15f, 0.015f, 0.02f);
            for (int i = 0; i < 1800 && nm.Running; i++) nm.Step();
            var fix = nm.Corrections.OrderBy(x => x).ToList();
            Assert.That(fix.Count, Is.GreaterThan(500), "a correction is measured on every snapshot");
            Assert.That(fix[(int)(0.99f * fix.Count)], Is.LessThan(1f), "inputs and server ticks line up: a lost input costs almost nothing");
            Assert.That(fix.Max(), Is.LessThan(10f));
            var err = nm.InterpolationError.OrderBy(x => x).ToList();
            Assert.That(err.Count, Is.GreaterThan(1000));
            Assert.That(err.Average(), Is.LessThan(0.5f));
            Assert.That(err[(int)(0.95f * err.Count)], Is.LessThan(2f));
            foreach (var c in nm.Clients)
            {
                float now = nm.Tick * SimConfig.Dt;
                Assert.That(now - c.RenderTime, Is.InRange(0.15f + SimConfig.InterpolationDelay - 1e-3f, 0.15f + 0.015f + SimConfig.Dt + SimConfig.InterpolationDelay + 1e-3f),
                    "other jets are shown one trip (seen a tick at a time) plus the interpolation delay behind");
                // The server rewinds this client's rounds by its input's trip plus how far behind that input it saw the others.
                Assert.That(nm.Server.Get(c.AircraftId).ViewDelay, Is.InRange(2f * 0.15f + SimConfig.InterpolationDelay - 2f * SimConfig.Dt,
                    2f * (0.15f + 0.015f) + SimConfig.InterpolationDelay + 3f * SimConfig.Dt));
            }
        }

        [Test]
        public void PredictionKeepsABotFlyingAt250ms()
        {
            // Without prediction a bot flying its jet from half-second-old state spirals into the ground within 35 s (#18).
            var nm = new NetMatch(1, 7919, 0.25f, 0.025f, 0.02f);
            for (int i = 0; i < 45 * 60 && nm.Running; i++) nm.Step();
            Assert.That(nm.Crashes, Is.Zero, string.Join("; ", nm.CrashCauses));
        }
    }
}
