using System;
using System.Net;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The LAN join list (docs/network.md): one real-socket test that a host is found, the rest fed through
    /// <see cref="LanFinder.Accept"/> with made-up senders and clock, so the merge, expiry and sanity cases run without a LAN peer.
    /// </summary>
    public class LanFinderTests
    {
        private static readonly IPEndPoint Loop = new IPEndPoint(IPAddress.Loopback, NetConfig.DefaultPort);
        private static readonly IPEndPoint Lan = new IPEndPoint(IPAddress.Parse("192.168.1.20"), NetConfig.DefaultPort);

        private static byte[] Reply(int version, string name = "Mike", int players = 2, int teamSize = 2, bool inMatch = false, bool cut = false, BuildId? build = null, int freeForAll = 0, bool airfield = false)
        {
            var w = new ByteWriter();
            w.U8((int)PacketType.DiscoverReply);
            w.U16(version);
            if (version >= NetConfig.BuildPrefixSince) (build ?? BuildInfo.Current).Write(w);
            w.Str(name);
            w.U8(players);
            w.U8(teamSize);
            w.U8(freeForAll);
            w.Bool(airfield);
            if (!cut) w.Bool(inMatch);
            var b = new byte[w.Length];
            System.Array.Copy(w.Buffer, b, w.Length);
            return b;
        }

        private static void Feed(LanFinder f, byte[] data, IPEndPoint from, double now) => f.Accept(data, data.Length, from, now);

        [Test]
        public void FindsAHostOverLoopback()
        {
            var socket = UdpTransport.Host(0);
            var host = new OnlineHost(socket, "Mike") { TeamSize = 3, Airfield = true };
            using var finder = new LanFinder(socket.LocalPort);
            try
            {
                double now = 0;
                for (int i = 0; i < 300 && finder.Games.Count == 0; i++)
                {
                    now += 0.02;
                    finder.Poll(now);
                    host.Poll(now);
                    System.Threading.Thread.Sleep(5);
                }
                Assert.That(finder.Games.Count, Is.EqualTo(1));
                var g = finder.Games[0];
                Assert.That(g.HostName, Is.EqualTo("Mike"));
                Assert.That(g.Players, Is.EqualTo(1));
                Assert.That(g.TeamSize, Is.EqualTo(3));
                Assert.That(g.InMatch, Is.False);
                Assert.That(g.Airfield, Is.True);
                Assert.That(g.Port, Is.EqualTo(socket.LocalPort));
                Assert.That(finder.OtherVersion(now), Is.EqualTo(LanFinder.VersionNotice.None));
            }
            finally { host.Dispose(); }
        }

        [Test]
        public void ReadsEveryField()
        {
            using var f = new LanFinder(0);
            Feed(f, Reply(NetConfig.ProtocolVersion, "Ace", 5, 4, true), Lan, 0);
            Assert.That(f.Games.Count, Is.EqualTo(1));
            var g = f.Games[0];
            Assert.That((g.HostName, g.Players, g.TeamSize, g.InMatch, g.Address), Is.EqualTo(("Ace", 5, 4, true, "192.168.1.20")));
            Feed(f, Reply(NetConfig.ProtocolVersion, "Ace"), new IPEndPoint(IPAddress.Parse("192.168.1.20"), 5000), 0);
            Assert.That(f.Games[1].Address, Is.EqualTo("192.168.1.20:5000"), "a port other than the usual is part of the address");
            Assert.That(g.FreeForAll, Is.Zero, "a team match");
            Feed(f, Reply(NetConfig.ProtocolVersion, "Ace", freeForAll: 6), Lan, 0);
            Assert.That(f.Games[0].FreeForAll, Is.EqualTo(6));
            Assert.That(f.Games[0].Airfield, Is.False);
            Feed(f, Reply(NetConfig.ProtocolVersion, "Ace", 5, 4, true, airfield: true), Lan, 0);
            Assert.That((f.Games[0].Airfield, f.Games[0].TeamSize, f.Games[0].InMatch), Is.EqualTo((true, 4, true)), "attack and defend");
            Feed(f, Reply(NetConfig.ProtocolVersion, "Broken", freeForAll: 9), Lan, 0);
            Assert.That(f.Games.Exists(x => x.HostName == "Broken"), Is.False, "no such free-for-all");
        }

        [Test]
        public void AnEntryExpiresAfterItsLastReply()
        {
            using var f = new LanFinder(0);
            Feed(f, Reply(NetConfig.ProtocolVersion), Lan, 10);
            f.Accept(new byte[0], 0, Lan, 0); // nothing: an empty datagram
            Feed(f, Reply(NetConfig.ProtocolVersion), Lan, 12);
            f.Expire(15.4);
            Assert.That(f.Games.Count, Is.EqualTo(1), "3.4 s after the last reply");
            f.Expire(15.6);
            Assert.That(f.Games.Count, Is.Zero, "3.6 s after the last reply");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LoopbackAndLanAreOneEntryWithTheLanAddress(bool loopbackFirst)
        {
            using var f = new LanFinder(0);
            var data = Reply(NetConfig.ProtocolVersion);
            Feed(f, data, loopbackFirst ? Loop : Lan, 0);
            Feed(f, data, loopbackFirst ? Lan : Loop, 0.1);
            Feed(f, data, Loop, 0.2);
            Assert.That(f.Games.Count, Is.EqualTo(1));
            Assert.That(f.Games[0].Address, Is.EqualTo("192.168.1.20"));
            Assert.That(f.Games[0].LastSeen, Is.EqualTo(0.2));
        }

        [Test]
        public void BrokenOrImpossibleRepliesAreNotListed()
        {
            using var f = new LanFinder(0);
            int v = NetConfig.ProtocolVersion;
            Feed(f, Reply(v, cut: true), Lan, 0);
            var wrongType = Reply(v);
            wrongType[0] = (byte)PacketType.Snapshot;
            Feed(f, wrongType, Lan, 0);
            Feed(f, Reply(v, players: NetConfig.MaxPlayers + 1), Lan, 0);
            Feed(f, Reply(v, teamSize: 0), Lan, 0);
            Feed(f, Reply(v, teamSize: NetConfig.MaxPerTeam + 1), Lan, 0);
            Feed(f, new byte[] { (byte)PacketType.DiscoverReply, 1 }, Lan, 0); // cut inside the version
            Assert.That(f.Games, Is.Empty);
            Assert.That(f.OtherVersion(0), Is.EqualTo(LanFinder.VersionNotice.None));
        }

        [Test]
        public void TheListIsCapped()
        {
            using var f = new LanFinder(0);
            for (int i = 0; i < NetConfig.MaxFoundGames + 1; i++) Feed(f, Reply(NetConfig.ProtocolVersion, "Host" + i), Lan, 0);
            Assert.That(f.Games.Count, Is.EqualTo(NetConfig.MaxFoundGames));
            Assert.That(f.Games.Exists(g => g.HostName == "Host" + NetConfig.MaxFoundGames), Is.False);
        }

        [Test]
        public void AnOlderProtocolIsANoticeNotARow()
        {
            using var f = new LanFinder(0);
            int v = NetConfig.BuildPrefixSince; // v - 1: the last protocol before the build prefix
            Assert.That(v - 1, Is.LessThan(NetConfig.ProtocolVersion));
            Feed(f, Reply(v - 1), Lan, 0);
            Assert.That(f.Games, Is.Empty);
            Assert.That(f.OtherVersion(0), Is.EqualTo(LanFinder.VersionNotice.Older));
            // Nothing, or junk, after the version: an older build's layout is not read at all.
            var w = new ByteWriter();
            w.U8((int)PacketType.DiscoverReply);
            w.U16(v - 1);
            var bare = new byte[w.Length];
            System.Array.Copy(w.Buffer, bare, w.Length);
            Feed(f, bare, Lan, 1);
            Assert.That(f.OtherVersion(1), Is.EqualTo(LanFinder.VersionNotice.Older));
            var junk = Reply(v - 1, players: 250, teamSize: 0);
            Feed(f, junk, Lan, 2);
            Assert.That(f.Games, Is.Empty);
            Assert.That(f.OtherVersion(2), Is.EqualTo(LanFinder.VersionNotice.Older));
            Assert.That(f.OtherVersion(5.4), Is.EqualTo(LanFinder.VersionNotice.Older), "3.4 s after it was last heard");
            Assert.That(f.OtherVersion(5.6), Is.EqualTo(LanFinder.VersionNotice.None), "3.6 s after it was last heard");
        }

        private static readonly BuildId Mine = new BuildId("0.2.0", "aaaaaaaaaaaa", 2000);
        private static readonly BuildId Newer = new BuildId("0.3.0", "bbbbbbbbbbbb", 3000);
        private static readonly BuildId Older = new BuildId("0.1.0", "cccccccccccc", 1000);

        /// <summary>Same build only (issue #128): the reply carries the host's build; another build is a row, not joinable, with it.</summary>
        [Test]
        public void TheHostsBuildIsInTheReplyAndAnotherBuildIsMarked()
        {
            using var f = new LanFinder(0) { Build = Mine };
            Feed(f, Reply(NetConfig.ProtocolVersion, "Same", build: Mine), Lan, 0);
            Feed(f, Reply(NetConfig.ProtocolVersion, "Ahead", build: Newer), Lan, 0);
            Feed(f, Reply(NetConfig.ProtocolVersion, "Behind", build: Older), Lan, 0);
            Feed(f, Reply(NetConfig.ProtocolVersion, "Dirty", build: new BuildId("0.2.0", "aaaaaaaaaaaa-dirty", 2000)), Lan, 0);
            Assert.That(f.Games.Count, Is.EqualTo(4));
            var same = f.Games.Find(g => g.HostName == "Same");
            Assert.That(same.SameBuild, Is.True);
            Assert.That(same.Build.Label, Is.EqualTo("v0.2.0 (aaaaaaaaaaaa)"));
            var ahead = f.Games.Find(g => g.HostName == "Ahead");
            Assert.That(ahead.SameBuild, Is.False);
            Assert.That(SameBuild.LanReason(ahead.Build, f.Build), Is.EqualTo("On a newer build (v0.3.0 (bbbbbbbbbbbb)): update to join"));
            Assert.That(SameBuild.LanReason(f.Games.Find(g => g.HostName == "Behind").Build, f.Build), Does.Contain("the host needs to update"));
            Assert.That(f.Games.Find(g => g.HostName == "Dirty").SameBuild, Is.False, "uncommitted changes are another build");
        }

        /// <summary>A host on a later protocol is listed by its frozen prefix (build and name), not joinable; nothing past it is read.</summary>
        [Test]
        public void ALaterProtocolIsARowByItsPrefix()
        {
            using var f = new LanFinder(0) { Build = Mine };
            var w = new ByteWriter();
            w.U8((int)PacketType.DiscoverReply);
            w.U16(NetConfig.ProtocolVersion + 1);
            Newer.Write(w);
            w.Str("Future");
            w.U8(250); // a later layout's fields: not read
            var b = w.Buffer.AsSpan(0, w.Length).ToArray();
            Feed(f, b, Lan, 0);
            Assert.That(f.Games.Count, Is.EqualTo(1));
            Assert.That((f.Games[0].HostName, f.Games[0].SameBuild, f.Games[0].PrefixOnly), Is.EqualTo(("Future", false, true)));
            Assert.That(f.Games[0].Build, Is.EqualTo(Newer));
            Assert.That(f.OtherVersion(0), Is.EqualTo(LanFinder.VersionNotice.None));
        }

        [TestCase("0.2.0", "aaaaaaaaaaaaaaaaaaaaaaaaa")]  // a commit over the limit
        [TestCase("0.2.0.0.0.0.0.0.0.0.0.0.0.0", "aaaaaaaaaaaa")] // a version over it
        [TestCase("0.2.0", "<b>evil</b>")]
        [TestCase("v0.2.0", "aaaaaaaaaaaa")]
        [TestCase("0.2.0", "AAAAAAAAAAAA")]
        [TestCase("", "aaaaaaaaaaaa")]
        public void AnImpossibleBuildIsNotListed(string version, string commit)
        {
            using var f = new LanFinder(0);
            var w = new ByteWriter();
            w.U8((int)PacketType.DiscoverReply);
            w.U16(NetConfig.ProtocolVersion);
            w.Str(version);
            w.Str(commit);
            w.U32(0);
            w.Str("Mike");
            w.U8(1);
            w.U8(2);
            w.U8(0);
            w.Bool(false);
            Feed(f, w.Buffer.AsSpan(0, w.Length).ToArray(), Lan, 0);
            Assert.That(f.Games, Is.Empty);
        }

        [Test]
        public void ASameVersionReplySetsNoNotice()
        {
            using var f = new LanFinder(0);
            Feed(f, Reply(NetConfig.ProtocolVersion), Lan, 0);
            Assert.That(f.OtherVersion(0), Is.EqualTo(LanFinder.VersionNotice.None));
        }

        [TestCase("192.168.1.20", "255.255.255.0", "192.168.1.255")]
        [TestCase("10.8.0.6", "255.255.255.252", "10.8.0.7")]
        [TestCase("172.20.5.9", "255.255.0.0", "172.20.255.255")]
        public void BroadcastOfANetwork(string address, string mask, string broadcast)
        {
            Assert.That(LanFinder.BroadcastOf(IPAddress.Parse(address), IPAddress.Parse(mask)), Is.EqualTo(IPAddress.Parse(broadcast)));
        }
    }
}
