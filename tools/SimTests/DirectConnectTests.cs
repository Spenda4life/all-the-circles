using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace SimTests
{
    /// <summary>Connecting without port forwarding (docs/network.md): the address lookup and the hole punch. tools/nat-lab.sh runs both through real NAT.</summary>
    public class DirectConnectTests
    {
        private static readonly IPEndPoint A = new IPEndPoint(IPAddress.Parse("192.0.2.1"), 3478), B = new IPEndPoint(IPAddress.Parse("192.0.2.2"), 19302);

        private static byte[] Answer(byte[] ask, string address, int port, bool plain = false)
        {
            byte[] ip = IPAddress.Parse(address).GetAddressBytes();
            var d = new byte[32];
            d[0] = 1; d[1] = 1; d[3] = 12;
            Array.Copy(ask, 4, d, 4, 16);
            d[21] = (byte)(plain ? 0x01 : 0x20); d[23] = 8; d[25] = 1;
            d[26] = (byte)(port >> 8); d[27] = (byte)port;
            for (int i = 0; i < 4; i++) d[28 + i] = ip[i];
            if (!plain) for (int i = 0; i < 6; i++) d[26 + i] ^= d[4 + (i < 2 ? i : i - 2)];
            return d;
        }

        /// <summary>A lookup and the last question it sent to each server.</summary>
        private sealed class Rig
        {
            public readonly AddressLookup Lookup = new AddressLookup(new[] { A.ToString(), B.ToString() });
            public readonly Dictionary<IPEndPoint, byte[]> Asked = new Dictionary<IPEndPoint, byte[]>();
            public int Sent;
            public double Now;

            public Rig()
            {
                for (int i = 0; i < 500 && Asked.Count < 2; i++) { Poll(0); System.Threading.Thread.Sleep(2); }
                Assert.That(Asked.Count, Is.EqualTo(2));
            }
            public void Poll(double dt) { Now += dt; Lookup.Poll(Now, (ep, d, n) => { Asked[ep] = d; Sent++; }); }
            public void Say(IPEndPoint server, string address, int port, bool plain = false)
            {
                var d = Answer(Asked[server], address, port, plain);
                Assert.That(Lookup.Take(server, d, d.Length));
            }
        }

        [Test]
        public void FindsTheAddressAndKeepsTheRouterOpen()
        {
            var r = new Rig();
            r.Say(B, "203.0.113.7", 61234, plain: true);
            Assert.That(r.Lookup.Address.ToString(), Is.EqualTo("203.0.113.7:61234"));
            Assert.That(r.Lookup.PortVaries, Is.Null, "one server can't tell");
            r.Say(A, "203.0.113.7", 61234);
            Assert.That(r.Lookup.PortVaries, Is.False);
            Assert.That(r.Lookup.Status, Is.EqualTo(AddressLookup.State.Found));

            r.Sent = 0;
            for (int i = 0; i < 600; i++) r.Poll(0.1);
            // Some routers forget an opening after 30 s: each server is asked every 10 s for as long as the address is on show.
            Assert.That(r.Sent, Is.InRange(10, 14));

            r.Say(A, "203.0.113.7", 50000);
            r.Say(B, "203.0.113.7", 50000);
            Assert.That(r.Lookup.Address.Port, Is.EqualTo(50000));
            Assert.That(r.Lookup.Changed);
        }

        [Test]
        public void SaysWhenTheRouterUsesAPortPerDestination()
        {
            var r = new Rig();
            r.Say(A, "203.0.113.7", 61234);
            r.Say(B, "203.0.113.7", 61235);
            Assert.That(r.Lookup.PortVaries, Is.True);
        }

        [Test]
        public void NoAnswerIsSaidAndAskingSlowsDown()
        {
            var r = new Rig();
            for (int i = 0; i < 70; i++) r.Poll(0.1);
            Assert.That(r.Lookup.Status, Is.EqualTo(AddressLookup.State.NoAnswer));
            r.Sent = 0;
            for (int i = 0; i < 300; i++) r.Poll(0.1);
            Assert.That(r.Sent, Is.LessThanOrEqualTo(8));
            r.Say(A, "203.0.113.7", 61234);
            Assert.That(r.Lookup.Status, Is.EqualTo(AddressLookup.State.Found), "late is fine");
        }

        [Test]
        public void ForgedAndBrokenAnswersChangeNothing()
        {
            var r = new Rig();
            var good = Answer(r.Asked[A], "203.0.113.7", 61234);
            Assert.That(r.Lookup.Take(new IPEndPoint(IPAddress.Parse("198.51.100.9"), 3478), good, good.Length), Is.False, "not a server: the game's packet");
            var otherId = (byte[])good.Clone();
            otherId[12] ^= 1;
            r.Lookup.Take(A, otherId, otherId.Length);
            var rng = new Random(5);
            for (int k = 0; k < 20000; k++)
            {
                var d = (byte[])good.Clone();
                if (k % 2 == 0) rng.NextBytes(d); else d[new[] { 20, 22, 23, 25 }[rng.Next(4)]] ^= (byte)rng.Next(1, 256); // its attribute's type, length or family broken
                r.Lookup.Take(A, d, rng.Next(k % 2 == 0 ? 0 : 20, d.Length + 1));
            }
            for (int n = 0; n < good.Length; n++) r.Lookup.Take(A, good, n);
            Assert.That(r.Lookup.Address, Is.Null);
            r.Lookup.Take(A, good, good.Length);
            Assert.That(r.Lookup.Address, Is.Not.Null);
        }

        [TestCase("203.0.113.7:47800", true)]
        [TestCase(" 8.8.4.4:1024 ", true)]
        [TestCase("203.0.113.7", false)]          // no port
        [TestCase("203.0.113.7:", false)]
        [TestCase("203.0.113.7:70000", false)]
        [TestCase("host.example.com:47800", false)] // never looks a name up
        [TestCase("1234:47800", false)]
        [TestCase("192.168.1.5:47800", false)]
        [TestCase("127.0.0.1:47800", false)]
        [TestCase("100.70.1.1:47800", false)]
        [TestCase("224.0.0.1:47800", false)]
        [TestCase("255.255.255.255:47800", false)]
        [TestCase("8.8.8.8:53", false)]           // a system service, not a game
        [TestCase("198.51.100.4:47800", false)]   // our own
        [TestCase("198.51.100.4:50000", false)]   // same home
        [TestCase(null, false)]
        public void TakesOnlyAnInternetAddressWithItsPort(string text, bool ok)
        {
            var ep = HolePunch.ReadAddress(text, IPEndPoint.Parse("198.51.100.4:47800"), out string why);
            Assert.That(ep != null, Is.EqualTo(ok));
            Assert.That(why == null, Is.EqualTo(ok));
        }

        [Test]
        public void PunchingStopsAfterAMinuteOrWhenTheFriendIsHeard()
        {
            var friend = IPEndPoint.Parse("203.0.113.7:61234");
            int sent = 0, bytes = 0;
            var p = new HolePunch(friend);
            for (int i = 0; i < 60 * 300; i++) p.Poll(i / 60.0, (ep, d, n) => { sent++; bytes += n; });
            Assert.That(sent, Is.InRange(200, 241));
            Assert.That(bytes, Is.EqualTo(sent), "one byte each");
            Assert.That(p.Status, Is.EqualTo(HolePunch.State.NoAnswer));

            p = new HolePunch(friend);
            p.Poll(0, (ep, d, n) => { });
            p.Heard(IPEndPoint.Parse("198.51.100.9:61234"));
            Assert.That(p.Status, Is.EqualTo(HolePunch.State.Trying));
            p.Heard(IPEndPoint.Parse("203.0.113.7:9999")); // the friend's router gave it another port towards us
            Assert.That(p.Status, Is.EqualTo(HolePunch.State.Reached));
            p.Poll(1, (ep, d, n) => Assert.Fail("still sending"));
        }

        [Test]
        public void TheJoiningSocketLooksUpThenPlays()
        {
            using var stun = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            var hostSocket = UdpTransport.Host(0);
            using var server = new OnlineHost(hostSocket, "Host");
            var socket = UdpTransport.JoinLater(hostSocket.LocalPort); // taken by the host, so it gets another
            Assert.That(socket.LocalPort, Is.Not.EqualTo(hostSocket.LocalPort));
            using var client = new OnlineClient(socket, "Friend", null) { ConnectWindow = HolePunch.Window };
            socket.Lookup = new AddressLookup(new[] { "127.0.0.1:" + ((IPEndPoint)stun.Client.LocalEndPoint).Port });
            double now = 0;
            void Step()
            {
                now += 0.05;
                socket.Update(now);
                Assert.That(socket.Receive(out _, out _, out _), Is.False, "nobody's packet before it has a host");
                System.Threading.Thread.Sleep(2);
            }
            for (int i = 0; i < 500 && socket.Lookup.Address == null; i++)
            {
                Step();
                if (stun.Available == 0) continue;
                var from = new IPEndPoint(IPAddress.Any, 0);
                var ask = stun.Receive(ref from);
                Assert.That(from.Port, Is.EqualTo(socket.LocalPort), "asked from the socket the game plays on");
                stun.Send(Answer(ask, "203.0.113.7", 61234), 32, from);
            }
            Assert.That(socket.Lookup.Address?.ToString(), Is.EqualTo("203.0.113.7:61234"));

            socket.SetHost(new IPEndPoint(IPAddress.Loopback, hostSocket.LocalPort));
            hostSocket.Punch = new HolePunch(new IPEndPoint(IPAddress.Loopback, socket.LocalPort));
            // The host presses Connect 30 s later than the friend, who must still be trying.
            for (double t = 0; t < 30; t += 0.25) client.Poll(now += 0.25);
            Assert.That(client.State, Is.EqualTo(OnlineClient.Status.Connecting));
            for (int i = 0; i < 200 && client.State != OnlineClient.Status.Lobby; i++)
            {
                now += 0.05;
                server.Poll(now);
                client.Poll(now);
                System.Threading.Thread.Sleep(2);
            }
            Assert.That(client.State, Is.EqualTo(OnlineClient.Status.Lobby));
            Assert.That(hostSocket.Punch.Status, Is.EqualTo(HolePunch.State.Reached));
            Assert.That(server.Faults + client.Faults, Is.Zero);
        }
    }
}
