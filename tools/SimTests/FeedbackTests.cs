using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>What "Send feedback" posts, and what each answer of the relay means to the player.</summary>
    public class FeedbackTests
    {
        private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);
        private const string Id = "0123456789abcdef0123456789abcdef";

        private static (HttpListener, string) Listen()
        {
            var free = new TcpListener(IPAddress.Loopback, 0);
            free.Start();
            string url = $"http://127.0.0.1:{((IPEndPoint)free.LocalEndpoint).Port}/";
            free.Stop();
            var l = new HttpListener();
            l.Prefixes.Add(url);
            l.Start();
            return (l, url);
        }

        [TestCase(201, Feedback.Result.Sent)]
        [TestCase(200, Feedback.Result.Sent)]
        [TestCase(429, Feedback.Result.Busy)]
        [TestCase(413, Feedback.Result.Refused)]
        [TestCase(204, Feedback.Result.Failed)] // not something the relay says
        [TestCase(502, Feedback.Result.Failed)]
        public async Task TheAnswerDecidesWhatThePlayerIsTold(int status, Feedback.Result expected)
        {
            var (listener, url) = Listen();
            using (listener)
            {
                var sending = Feedback.Send(url, Id, "Too \"hard\"\n@me é", "v0.5.0; flying", Long);
                var context = await listener.GetContextAsync();
                using var body = JsonDocument.Parse(await new StreamReader(context.Request.InputStream).ReadToEndAsync());
                Assert.That(context.Request.HttpMethod, Is.EqualTo("POST"));
                Assert.That(context.Request.ContentType, Does.StartWith("application/json"));
                Assert.That(body.RootElement.GetProperty("id").GetString(), Is.EqualTo(Id));
                Assert.That(body.RootElement.GetProperty("note").GetString(), Is.EqualTo("Too \"hard\"\n@me é"));
                Assert.That(body.RootElement.GetProperty("details").GetString(), Is.EqualTo("v0.5.0; flying"));
                context.Response.StatusCode = status;
                context.Response.Close();
                Assert.That(await sending, Is.EqualTo(expected));
            }
        }

        [Test]
        public async Task NoAnswerNoServerAndABadAddressAreFailuresNotExceptions()
        {
            var (listener, url) = Listen();
            using (listener) Assert.That(await Feedback.Send(url, Id, "hi", "", TimeSpan.FromMilliseconds(300)), Is.EqualTo(Feedback.Result.Failed), "a relay that never answers");
            Assert.That(await Feedback.Send(url, Id, "hi", "", Long), Is.EqualTo(Feedback.Result.Failed), "nobody listening");
            Assert.That(await Feedback.Send("not an address", Id, "hi", "", Long), Is.EqualTo(Feedback.Result.Failed));
        }

        [Test]
        public void EveryFailureSaysTheNoteIsKept()
        {
            foreach (Feedback.Result r in Enum.GetValues<Feedback.Result>())
                if (r != Feedback.Result.Sent) Assert.That(Feedback.Line(r), Does.StartWith("Not sent").And.Contain("kept"));
        }
    }
}
