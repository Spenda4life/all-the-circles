using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// A note from the player to whoever makes the game: the engine-free half of "Send feedback". It goes to a small relay
    /// (tools/feedback-relay), which posts it as a GitHub issue, so no key is in the game.
    /// </summary>
    public static class Feedback
    {
        /// <summary>
        /// The relay's address. Empty: there is none, and the menu doesn't offer feedback.
        /// --feedbackurl=URL sets it for a run.
        /// </summary>
        public static string RelayUrl = "https://all-the-circles-relay.allthecircles.workers.dev/";

        public static bool Available => RelayUrl.Length > 0;

        /// <summary>Characters in a note; the relay's limit too (worker.js).</summary>
        public const int MaxNote = 1000;

        public enum Result { Sent, Busy, Refused, Failed }

        /// <summary>What the player reads after a try. Only <see cref="Result.Sent"/> lets go of the note.</summary>
        public static string Line(Result r) => r switch
        {
            Result.Sent => "Sent. Thank you!",
            Result.Busy => "Not sent: too many notes right now. Yours is kept here; try again in a few minutes.",
            Result.Refused => "Not sent: this note wasn't accepted. It is kept here; try changing it, or update the game.",
            _ => "Not sent: couldn't reach the feedback service. Your note is kept here; try again later.",
        };

        /// <summary>
        /// Sends one note; never throws. <paramref name="id"/> (32 hex digits) stays the same when the same note is tried
        /// again, so one that got through before its answer was lost isn't posted twice.
        /// </summary>
        public static async Task<Result> Send(string url, string id, string note, string details, TimeSpan timeout)
        {
            try
            {
                using var http = new HttpClient { Timeout = timeout, MaxResponseContentBufferSize = 1 << 16 };
                using var content = new StringContent(JsonSerializer.Serialize(new { id, note, details }), Encoding.UTF8, "application/json");
                using var response = await http.PostAsync(url, content).ConfigureAwait(false);
                int code = (int)response.StatusCode;
                return code is 200 or 201 ? Result.Sent : code == 429 ? Result.Busy : code is 400 or 413 or 415 ? Result.Refused : Result.Failed;
            }
            catch (Exception) { return Result.Failed; } // offline, a timeout, a broken address or answer
        }
    }
}
