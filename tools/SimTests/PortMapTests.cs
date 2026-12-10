using System.Collections.Generic;
using System.Net;
using System.Threading;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>Opening the host's port by UPnP (sim/net/PortMap.cs) against a fake router.</summary>
    public class PortMapTests
    {
        private sealed class FakeRouter : IPortGateway
        {
            public bool Present = true;
            public MapResult Answer = MapResult.Success;
            public bool PermanentOnly;
            public string External = "203.0.113.7";
            public readonly List<string> Log = new List<string>();
            /// <summary>Blocks each Map until set, to hold a command in flight.</summary>
            public ManualResetEventSlim Gate;

            public bool Discover(int timeoutMs) { lock (Log) Log.Add("discover"); return Present; }

            public MapResult Map(int port, int leaseSeconds, out int code)
            {
                Gate?.Wait(5000);
                lock (Log) Log.Add($"map {port} {leaseSeconds}");
                code = Answer == MapResult.Success ? 0 : 718;
                if (PermanentOnly && leaseSeconds != 0) { code = 725; return MapResult.OnlyPermanent; }
                return Answer;
            }

            public void Unmap(int port) { lock (Log) Log.Add($"unmap {port}"); }
            public string ExternalAddress() => External;
            public bool BehindAnotherRouter { get; set; }
        }

        private static PortMapSession Run(FakeRouter r, int port = NetConfig.DefaultPort)
        {
            var s = new PortMapSession(r, port);
            s.Start(0);
            return s;
        }

        [Test]
        public void OpensThePortAndReadsTheAddress()
        {
            var r = new FakeRouter();
            var s = Run(r);
            Assert.That(s.Status, Is.EqualTo(PortMapSession.State.Opened));
            Assert.That(s.Address, Is.EqualTo("203.0.113.7"));
            Assert.That(r.Log, Is.EqualTo(new[] { "discover", $"map 47800 {PortMapSession.LeaseSeconds}" }));
            Assert.That(PortMapSession.Text(s.Status, s.Address, s.Port), Does.Contain("<b>203.0.113.7</b>"));
            Assert.That(PortMapSession.Text(s.Status, s.Address, 5000), Does.Contain("<b>203.0.113.7:5000</b>"));
        }

        [Test]
        public void RenewsAtHalfTheLeaseAndClosesOnStop()
        {
            var r = new FakeRouter();
            var s = Run(r, 5000);
            s.Tick(PortMapSession.LeaseSeconds / 2.0 - 1);
            Assert.That(r.Log.Count, Is.EqualTo(2));
            s.Tick(PortMapSession.LeaseSeconds / 2.0);
            Assert.That(r.Log[^1], Is.EqualTo($"map 5000 {PortMapSession.LeaseSeconds}"));
            s.Stop();
            Assert.That(r.Log[^1], Is.EqualTo("unmap 5000"));
            Assert.That(s.Status, Is.EqualTo(PortMapSession.State.Closed));
        }

        [Test]
        public void PermanentOnlyRouterGetsLeaseZeroAndNoRenewal()
        {
            var r = new FakeRouter { PermanentOnly = true };
            var s = Run(r);
            Assert.That(s.Status, Is.EqualTo(PortMapSession.State.Opened));
            Assert.That(s.Lease, Is.EqualTo(0));
            int n = r.Log.Count;
            s.Tick(1e6);
            Assert.That(r.Log.Count, Is.EqualTo(n));
        }

        [TestCase(MapResult.Conflict, PortMapSession.State.Conflict)]
        [TestCase(MapResult.Other, PortMapSession.State.Refused)]
        public void ARefusalOpensNothingAndStopUnmapsNothing(MapResult answer, PortMapSession.State expected)
        {
            var r = new FakeRouter { Answer = answer };
            var s = Run(r);
            Assert.That(s.Status, Is.EqualTo(expected));
            s.Stop();
            Assert.That(r.Log, Has.None.StartsWith("unmap"));
        }

        [Test]
        public void NoRouter()
        {
            var s = Run(new FakeRouter { Present = false });
            Assert.That(s.Status, Is.EqualTo(PortMapSession.State.NoRouter));
            Assert.That(s.Mapped, Is.False);
        }

        [TestCase("10.0.0.2", PortMapSession.State.DoubleNat)]
        [TestCase("172.16.0.1", PortMapSession.State.DoubleNat)]
        [TestCase("172.31.9.9", PortMapSession.State.DoubleNat)]
        [TestCase("192.168.1.1", PortMapSession.State.DoubleNat)]
        [TestCase("100.64.1.1", PortMapSession.State.SharedAddress)]
        [TestCase("100.127.255.1", PortMapSession.State.SharedAddress)]
        [TestCase("172.32.0.1", PortMapSession.State.Opened)]
        [TestCase("100.128.0.1", PortMapSession.State.Opened)]
        [TestCase("8.8.8.8", PortMapSession.State.Opened)]
        public void TheRoutersInternetSideSaysWhetherItReaches(string ip, PortMapSession.State expected)
        {
            var s = Run(new FakeRouter { External = ip });
            Assert.That(s.Status, Is.EqualTo(expected));
            Assert.That(s.Mapped, Is.True);
        }

        [Test]
        public void ARouterBehindAnotherIsDoubleNatEvenWithoutAnAddress()
        {
            // The owner's Deco behind the provider's modem hides its internet side (empty) and miniupnpc calls it disconnected.
            var s = Run(new FakeRouter { External = "", BehindAnotherRouter = true });
            Assert.That(s.Status, Is.EqualTo(PortMapSession.State.DoubleNat));
            Assert.That(s.Mapped, Is.True);
        }

        [TestCase("")]
        [TestCase("not an address")]
        [TestCase(null)]
        public void UnknownAddressIsStillOpen(string ext)
        {
            var s = Run(new FakeRouter { External = ext });
            Assert.That(s.Status, Is.EqualTo(PortMapSession.State.OpenedNoAddress));
            Assert.That(s.Mapped, Is.True);
        }

        [Test]
        public void EveryStateHasLobbyText()
        {
            foreach (PortMapSession.State st in System.Enum.GetValues(typeof(PortMapSession.State)))
                Assert.That(PortMapSession.Text(st, "203.0.113.7", NetConfig.DefaultPort), Is.Not.Empty);
        }

        private static bool WaitFor(System.Func<bool> cond)
        {
            for (int i = 0; i < 500 && !cond(); i++) Thread.Sleep(10);
            return cond();
        }

        [Test]
        public void ReHostingUnmapsTheOldPortBeforeMappingTheNewOne()
        {
            var r = new FakeRouter { Gate = new ManualResetEventSlim(false) };
            using var m = new PortMapper(r);
            int first = m.Start(47800);
            m.Stop();
            int second = m.Start(47800);
            Assert.That(m.Status.Id, Is.EqualTo(second));
            Assert.That(m.Status.State, Is.EqualTo(PortMapSession.State.Working));
            r.Gate.Set();
            Assert.That(m.WaitIdle(5000), Is.True);
            Assert.That(WaitFor(() => m.Status.State == PortMapSession.State.Opened), Is.True);
            Assert.That(m.Status.Id, Is.EqualTo(second), "the first hosting's result never labels the second lobby");
            List<string> log;
            lock (r.Log) log = new List<string>(r.Log);
            Assert.That(log, Is.EqualTo(new[] { "discover", "map 47800 600", "unmap 47800", "discover", "map 47800 600" }));
            Assert.That(first, Is.LessThan(second));
        }

        [Test]
        public void StopOnQuitReachesTheRouter()
        {
            var r = new FakeRouter();
            using var m = new PortMapper(r);
            m.Start(47800);
            Assert.That(WaitFor(() => m.Status.State == PortMapSession.State.Opened), Is.True);
            m.Stop();
            Assert.That(m.WaitIdle(1000), Is.True);
            lock (r.Log) Assert.That(r.Log[^1], Is.EqualTo("unmap 47800"));
        }

        private sealed class ThrowingRouter : IPortGateway
        {
            public bool Discover(int timeoutMs) => throw new System.InvalidOperationException("broken");
            public MapResult Map(int port, int leaseSeconds, out int code) { code = 0; return MapResult.Success; }
            public void Unmap(int port) { }
            public string ExternalAddress() => "";
            public bool BehindAnotherRouter => false;
        }

        [Test]
        public void AThrowingGatewayReportsRefused()
        {
            using var m = new PortMapper(new ThrowingRouter());
            m.Start(47800);
            Assert.That(WaitFor(() => m.Status.State == PortMapSession.State.Refused), Is.True);
        }
    }
}
