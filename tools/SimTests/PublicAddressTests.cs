using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>The address a host gives friends (sim/net/PublicAddress.cs), against a server on this PC.</summary>
    public class PublicAddressTests
    {
        private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);

        [TestCase("203.0.113.7\n", "203.0.113.7")]
        [TestCase(" 8.8.8.8 ", "8.8.8.8")]
        [TestCase("192.168.0.2", null)]      // a home router's, no use to friends
        [TestCase("100.64.1.1", null)]       // a provider's shared range
        [TestCase("224.0.0.1", null)]
        [TestCase("2001:db8::1", null)]      // the game speaks IPv4
        [TestCase("1234", null)]             // parses as 0.0.4.210
        [TestCase("<html>203.0.113.7</html>", null)] // a hotel's sign-in page
        [TestCase("", null)]
        [TestCase(null, null)]
        public void OnlyOnePublicIPv4AddressCounts(string answer, string expected) =>
            Assert.That(PublicAddress.Parse(answer), Is.EqualTo(expected));

        private static (TcpListener, string) Listen()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            return (l, $"http://127.0.0.1:{((IPEndPoint)l.LocalEndpoint).Port}/");
        }

        [TestCase("200 OK", "203.0.113.7")]
        [TestCase("503 Busy", null)]
        public async Task AsksTheServer(string status, string expected)
        {
            var (listener, url) = Listen();
            var finding = PublicAddress.Find(url, Long);
            using (var c = await listener.AcceptTcpClientAsync())
            {
                var stream = c.GetStream();
                await stream.ReadAsync(new byte[4096]);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: 12\r\nConnection: close\r\n\r\n203.0.113.7\n"));
                Assert.That(await finding, Is.EqualTo(expected));
            }
            listener.Stop();
        }

        [Test]
        public async Task NoAnswerNoServerAndABadAddressAreNullNotExceptions()
        {
            var (listener, url) = Listen();
            Assert.That(await PublicAddress.Find(url, TimeSpan.FromMilliseconds(300)), Is.Null, "a server that never answers");
            listener.Stop();
            Assert.That(await PublicAddress.Find(url, Long), Is.Null, "nobody listening");
            Assert.That(await PublicAddress.Find("not an address", Long), Is.Null);
        }
    }
}
