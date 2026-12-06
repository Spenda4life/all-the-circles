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
        private static readonly AircraftType[] One = { AircraftType.Fighter };

        [Test]
        public void InputMessageRoundTrips()
        {
            var m = new InputMessage
            {
                Tick = 1234, AircraftId = 3, MissileShots = 2,
                Input = new ControlInput { Pitch = 0.5f, Roll = -0.25f, Yaw = 1f, Throttle = 0.8f, Brake = 0.1f, FireGun = true, Flares = true },
            };
            var r = InputMessage.FromBytes(m.ToBytes());
            Assert.That(r.Tick, Is.EqualTo(1234));
            Assert.That(r.AircraftId, Is.EqualTo(3));
            Assert.That(r.MissileShots, Is.EqualTo(2));
            Assert.That(r.Input.Pitch, Is.EqualTo(0.5f));
            Assert.That(r.Input.Roll, Is.EqualTo(-0.25f));
            Assert.That(r.Input.Yaw, Is.EqualTo(1f));
            Assert.That(r.Input.Throttle, Is.EqualTo(0.8f));
            Assert.That(r.Input.Brake, Is.EqualTo(0.1f));
            Assert.That(r.Input.FireGun && r.Input.Flares, Is.True);
            Assert.That(r.Input.FireMissile, Is.False, "the missile travels as a shot count, not a flag");

            var quiet = InputMessage.FromBytes(new InputMessage { Input = new ControlInput { FireGun = false, Flares = true } }.ToBytes());
            Assert.That(quiet.Input.FireGun, Is.False);
            Assert.That(quiet.Input.Flares, Is.True);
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
                Assert.That(c.Fuel, Is.EqualTo(s.Fuel));
                Assert.That(c.Health, Is.EqualTo(s.Health));
                Assert.That(c.Missiles, Is.EqualTo(s.Missiles));
                Assert.That(c.LockTargetId, Is.EqualTo(s.LockTargetId));
            }
            var cm = client.Missiles.Single();
            Assert.That(cm.Position, Is.EqualTo(new Vector3(1, 2, 3)));
            Assert.That(cm.Homing(1), Is.True);
            Assert.That(client.Aircraft[1].Threat, Is.SameAs(cm), "sensors are rebuilt from the snapshot");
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
        public void RemotePilotHoldsTheNewestInputAndFiresOncePerShot()
        {
            var w = World.CreateMatch(One, One, 1);
            var me = w.Aircraft[0];
            var p = new RemotePilot();
            var input = new ControlInput();

            p.Think(w, me, SimConfig.Dt, ref input);
            Assert.That(input.Pitch, Is.Zero, "nothing arrived yet: hands off");
            Assert.That(p.AppliedTick, Is.EqualTo(-1));

            Assert.That(p.Offer(new InputMessage { Tick = 5, Input = new ControlInput { Pitch = 0.5f }, MissileShots = 1 }), Is.True);
            Assert.That(p.Offer(new InputMessage { Tick = 4, Input = new ControlInput { Pitch = -1f } }), Is.False, "overtaken in transit");
            p.Think(w, me, SimConfig.Dt, ref input);
            Assert.That(input.Pitch, Is.EqualTo(0.5f));
            Assert.That(input.FireMissile, Is.True);
            Assert.That(p.AppliedTick, Is.EqualTo(5));

            p.Think(w, me, SimConfig.Dt, ref input);
            Assert.That(input.Pitch, Is.EqualTo(0.5f), "held while nothing new comes");
            Assert.That(input.FireMissile, Is.False, "one shot per count");

            // The message with the second shot is lost; the next one still carries the count.
            p.Offer(new InputMessage { Tick = 7, MissileShots = 2 });
            p.Think(w, me, SimConfig.Dt, ref input);
            Assert.That(input.FireMissile, Is.True);
        }

        [Test]
        public void ClientsSeeTheServerOneTripLate()
        {
            var fast = new NetMatch(1, 7919, 0f, 0f, 0f);
            for (int i = 0; i < 600 && fast.Running; i++) fast.Step();
            Assert.That(fast.InputDelays, Is.Not.Empty);
            Assert.That(fast.InputDelays.Max(), Is.LessThan(1e-4f), "no latency: an input flies the very next step");
            Assert.That(fast.PositionError.Max(), Is.LessThan(20f), "only the snapshot interval behind");

            var slow = new NetMatch(1, 7919, 0.1f, 0f, 0.02f);
            for (int i = 0; i < 600 && slow.Running; i++) slow.Step();
            Assert.That(slow.InputDelays.Min(), Is.GreaterThanOrEqualTo(0.1f - 1e-4f));
            Assert.That(slow.InputDelays.Max(), Is.LessThan(0.1f + 2f * SimConfig.Dt));
            Assert.That(slow.Clients.All(c => c.RoundTrips.Min() >= 0.2f - 1e-4f), Is.True);
            Assert.That(slow.PositionError.Average(), Is.GreaterThan(fast.PositionError.Average()));
            Assert.That(slow.ExtrapolatedError.Average(), Is.LessThan(slow.PositionError.Average()), "dead reckoning helps");
        }
    }
}
