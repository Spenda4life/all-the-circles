using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace AllTheCircles.Sim.Net
{
    /// <summary>
    /// The host's address on the internet, the one friends type. Neither this PC nor its router can be relied on to know it
    /// (behind two routers both hold home-network addresses), so ask a server outside which address the call came from.
    /// It says nothing about whether the port is open.
    /// </summary>
    public static class PublicAddress
    {
        /// <summary>Amazon's own "what is my IP": the answer is the address and nothing else. --addressurl=URL sets it for a run.</summary>
        public static string Url = "https://checkip.amazonaws.com/";

        public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

        /// <summary>The address, or null for any failure; never throws. The caller's thread never waits on it.</summary>
        public static Task<string> Find(string url, TimeSpan timeout) => Task.Run(async () =>
        {
            try
            {
                using var handler = new SocketsHttpHandler
                {
                    UseProxy = false, // a proxy's address is not where friends reach this PC
                    ConnectCallback = async (c, cancel) => // the game speaks IPv4 only, so ask over IPv4
                    {
                        var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                        try { await s.ConnectAsync(c.DnsEndPoint, cancel); return new NetworkStream(s, true); }
                        catch { s.Dispose(); throw; }
                    },
                };
                using var http = new HttpClient(handler) { Timeout = timeout, MaxResponseContentBufferSize = 1024 };
                return Parse(await http.GetStringAsync(url));
            }
            catch (Exception) { return null; } // offline, a timeout, a refusal, a broken answer
        });

        /// <summary>The answer if it is one public IPv4 address, else null.</summary>
        public static string Parse(string answer)
        {
            string text = (answer ?? "").Trim();
            // ToString: "1234" and "010.1.1.1" parse too, as other addresses than they look.
            if (!IPAddress.TryParse(text, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || ip.ToString() != text) return null;
            return PortMapSession.IsPrivate(ip) || PortMapSession.IsShared(ip) || ip.GetAddressBytes()[0] >= 224 ? null : text;
        }
    }
}
