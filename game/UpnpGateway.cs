using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Xml;
using System.Xml.Linq;
using AllTheCircles.Sim.Net;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// <see cref="IPortGateway"/> over Godot's built-in UPnP (miniupnpc), so we write no SSDP or SOAP. Called only from
    /// <see cref="PortMapper"/>'s thread. Maps through the gateway device, not <c>Upnp.AddPortMapping</c>.
    /// </summary>
    public sealed class UpnpGateway : IPortGateway
    {
        private const string Description = "All the Circles (host)";
        private UpnpDevice _device;

        public bool BehindAnotherRouter { get; private set; }

        public bool Discover(int timeoutMs)
        {
            _device = null;
            BehindAnotherRouter = false;
            var upnp = new Upnp();
            if (upnp.Discover(timeoutMs, 2, "InternetGatewayDevice") != (int)Upnp.UpnpResult.Success) return false;
            var gw = upnp.GetGateway();
            if (gw != null && gw.IsValidGateway()) { _device = gw; return true; }
            // miniupnpc calls a router "disconnected" when its internet side isn't a public address, the usual case of a mesh
            // or second router behind the provider's modem (the owner's Deco, 2026-12-10). Godot then leaves the device
            // unusable, though the router maps ports fine; fill in what miniupnpc would have and use it, and say why.
            for (int i = 0; i < upnp.GetDeviceCount(); i++)
            {
                var d = upnp.GetDevice(i);
                if (d.IgdStatus != UpnpDevice.IgdStatusEnum.Disconnected || !Complete(d)) continue;
                _device = d;
                BehindAnotherRouter = true;
                return true;
            }
            return false;
        }

        /// <summary>Reads the router's description for its WAN connection service. Only a router on the home network, a bounded reply.</summary>
        private static bool Complete(UpnpDevice d)
        {
            try
            {
                var url = new Uri(d.DescriptionUrl);
                if (!IPAddress.TryParse(url.Host, out var host) || host.AddressFamily != AddressFamily.InterNetwork || !PortMapSession.IsPrivate(host)) return false;
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(2), MaxResponseContentBufferSize = 64 * 1024 };
                string xml = http.GetStringAsync(url).GetAwaiter().GetResult();
                using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                var service = XDocument.Load(reader).Descendants().Where(e => e.Name.LocalName == "service")
                    .FirstOrDefault(e => Child(e, "serviceType").Contains("WANIPConnection") || Child(e, "serviceType").Contains("WANPPPConnection"));
                if (service == null) return false;
                var control = new Uri(url, Child(service, "controlURL"));
                if (control.Host != url.Host) return false;
                using var probe = new UdpClient(AddressFamily.InterNetwork);
                probe.Connect(host, url.Port); // no packet: just picks the local address that faces the router
                d.IgdControlUrl = control.ToString();
                d.IgdServiceType = Child(service, "serviceType");
                d.IgdOurAddr = ((IPEndPoint)probe.Client.LocalEndPoint).Address.ToString();
                d.IgdStatus = UpnpDevice.IgdStatusEnum.Ok;
                return true;
            }
            catch (Exception) { return false; }
        }

        private static string Child(XElement e, string name) => e.Elements().FirstOrDefault(c => c.Name.LocalName == name)?.Value.Trim() ?? "";

        public MapResult Map(int port, int leaseSeconds, out int code)
        {
            code = _device.AddPortMapping(port, port, Description, "UDP", leaseSeconds);
            switch ((Upnp.UpnpResult)code)
            {
                case Upnp.UpnpResult.Success: return MapResult.Success;
                case Upnp.UpnpResult.ConflictWithOtherMapping:
                case Upnp.UpnpResult.ConflictWithOtherMechanism: return MapResult.Conflict;
                case Upnp.UpnpResult.OnlyPermanentLeaseSupported: return MapResult.OnlyPermanent;
                default: return MapResult.Other;
            }
        }

        public void Unmap(int port) => _device?.DeletePortMapping(port, "UDP");

        public string ExternalAddress() => _device?.QueryExternalAddress() ?? "";
    }
}
