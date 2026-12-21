using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Fetches a newer release's installer, checks it and runs it over this copy. Engine-free so it can be tested; the
    /// menu's side is game/Updater.cs, the installer's is tools/installer/AllTheCircles.iss (/UPDATE).
    /// </summary>
    public static class UpdateInstall
    {
        /// <summary>Held while the game is still open during an update: the installer waits for it before replacing files.</summary>
        public const string MutexName = "AllTheCircles.Update";

        /// <summary>
        /// Downloads the offer's installer into <paramref name="folder"/> and returns its path. Throws unless the bytes are
        /// exactly the size and SHA-256 GitHub gave. A copy already there that checks out is used as it is.
        /// </summary>
        public static async Task<string> Download(HttpClient http, UpdateOffer offer, string folder, Action<float> progress, TimeSpan stall)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, offer.FileName), part = path + ".part";
            if (File.Exists(path) && Matches(path, offer)) return path;

            // The client has no overall timeout (a slow line may need minutes): each step must make progress instead.
            using var cancel = new CancellationTokenSource(stall);
            using (var response = await http.GetAsync(offer.Url, HttpCompletionOption.ResponseHeadersRead, cancel.Token))
            {
                response.EnsureSuccessStatusCode();
                using var from = await response.Content.ReadAsStreamAsync(cancel.Token);
                using var to = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None);
                var buffer = new byte[1 << 16];
                long got = 0;
                while (true)
                {
                    cancel.CancelAfter(stall);
                    int n = await from.ReadAsync(buffer, cancel.Token);
                    if (n == 0) break;
                    got += n;
                    if (got > offer.Size) throw new InvalidDataException("the download is larger than the release");
                    await to.WriteAsync(buffer.AsMemory(0, n), cancel.Token);
                    progress?.Invoke((float)got / offer.Size);
                }
            }
            if (!Matches(part, offer)) { File.Delete(part); throw new InvalidDataException("the download does not match the release"); }
            File.Move(part, path, overwrite: true);
            return path;
        }

        private static bool Matches(string path, UpdateOffer offer)
        {
            using var f = File.OpenRead(path);
            return Matches(f, offer);
        }

        private static bool Matches(FileStream f, UpdateOffer offer)
        {
            return f.Length == offer.Size && Convert.ToHexString(SHA256.HashData(f)).Equals(offer.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Starts the installer over this copy. True once it is past Windows' permission prompt and about to replace files:
        /// the game must now quit, and the installer opens the new one. False when it ended before that (the player said
        /// no, or it couldn't run): nothing has changed and the game carries on. Throws when the file is no longer the release.
        /// </summary>
        public static async Task<bool> Run(string setup, UpdateOffer offer)
        {
            // It may have waited a whole match in a folder any program can write to, and is about to run as administrator:
            // check it again, and hold it open so nothing can change it (on Windows) until the installer is running.
            using var file = new FileStream(setup, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!Matches(file, offer)) throw new InvalidDataException("the installer changed after it was downloaded");
            string ready = setup + ".ready";
            File.Delete(ready);
            // Held to the end of the process on success, so the installer sees the game go.
            var open = new Mutex(false, MutexName);
            bool started = false;
            try
            {
                // Through the shell, which is what lets Windows ask for administrator rights.
                using var p = Process.Start(new ProcessStartInfo(setup, $"/SILENT /NORESTART /UPDATE=\"{ready}\"") { UseShellExecute = true });
                if (p == null) return false;
                while (!(started = File.Exists(ready)) && !p.HasExited) await Task.Delay(100);
                return started = started || File.Exists(ready);
            }
            finally
            {
                if (started) GC.KeepAlive(_held = open);
                else open.Dispose();
            }
        }

        private static Mutex _held;
    }
}
