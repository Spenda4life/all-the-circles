using System;
using System.IO;
using HttpClient = System.Net.Http.HttpClient;
using System.Threading.Tasks;
using Godot;
using AllTheCircles.Sim;

namespace AllTheCircles.Game
{
    /// <summary>
    /// An installed copy keeps itself current: it asks GitHub once at start whether a newer release is out (issue #127), and
    /// if so downloads it, installs it over this copy and opens the new one, by itself (the owner's call, 2026-12-21). It
    /// only ever does that from the front menu: a match, a lobby or a download that ends late leaves it to a click. Each
    /// release is tried by itself once; after a No to Windows' prompt or a failed install the menu keeps a button. Nothing
    /// here can keep the game from starting or playing: it all runs off the main thread, and a check that fails is silent.
    /// State is read and written on the main thread only.
    /// </summary>
    public static class Updater
    {
        private enum Step { None, Offered, Downloading, Ready, Installing }

        private static Step _step;
        private static UpdateOffer _offer;
        private static bool _canInstall; // from the menu; otherwise a click opens the releases page
        private static float _progress;
        private static string _setup;  // the checked installer, once downloaded
        private static bool _failed;
        private static bool _byItself; // this update began at start, not with a click
        private static bool _asked;    // once per start, not again on each return to the menu

        /// <summary>The last release whose installer was started without a click.</summary>
        private const string TriedPath = "user://update-tried.txt";

        private static string Folder => Path.Combine(Path.GetTempPath(), "AllTheCircles-update");

        /// <summary>
        /// Only a copy the Windows installer put there can be replaced by one: its uninstaller sits beside the game. A release
        /// run from an export folder, or another system, gets the link instead.
        /// </summary>
        private static bool Installable(UpdateOffer offer) =>
            offer.HasInstaller && OS.GetName() == "Windows" &&
            File.Exists(Path.Combine(Path.GetDirectoryName(System.Environment.ProcessPath) ?? "", "unins000.exe"));

        /// <summary>What the menu shows about a newer release; null when there is none.</summary>
        public static string Line => _step switch
        {
            Step.None => null,
            Step.Downloading => $"Downloading version {_offer.Version}: {Mathf.FloorToInt(_progress * 100f)}%",
            Step.Installing => $"Installing version {_offer.Version}",
            Step.Ready when InLobby => $"Version {_offer.Version} is ready: leave the lobby to install it",
            Step.Ready => $"Version {_offer.Version} is ready: click to install",
            _ when !_canInstall => _offer.Line,
            _ => _failed ? $"Version {_offer.Version} was not installed: click to try again" : $"Update to version {_offer.Version}",
        };

        private static GameRoot Game => ((SceneTree)Engine.GetMainLoop()).CurrentScene as GameRoot; // null in the flight test
        private static bool InLobby => Game?.Phase == Phase.Lobby;

        /// <summary>Nobody is in the middle of something. Joining a friend counts as something unless the update was clicked there.</summary>
        private static bool CanInterrupt =>
            Game is { MenuOpen: false, DevOpen: false } g && (g.Phase == Phase.Menu || (g.Phase == Phase.Join && !_byItself));

        /// <summary>
        /// Windows is asking for permission or the installer is getting ready: the game shows only that and takes no input,
        /// so no match can begin that the installer would then close.
        /// </summary>
        public static bool Installing => _step == Step.Installing;
        public static string NewVersion => _offer?.Version;

        public static bool Busy => _step == Step.Downloading || _step == Step.Installing;

        /// <summary>
        /// One GET of GitHub's latest release, for installed releases only (<see cref="UpdateCheck.ShouldCheck"/>). Every
        /// failure is silent: offline, a timeout, a refusal or rate limit, 404 (no release yet), an oversized or broken answer.
        /// </summary>
        public static void Check(bool quitRun, bool optOut)
        {
            if (_asked) return;
            _asked = true;
            bool headless = DisplayServer.GetName() == "headless"; // --headless is an engine argument: our parser never sees it
            if (!UpdateCheck.ShouldCheck(BuildInfo.Version, headless, quitRun, optOut)) return;
            Task.Run(async () =>
            {
                // The installer that brought this version; it may still be closing, then the next start clears it.
                try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); } catch (Exception) { }
                try
                {
                    using var http = Client(TimeSpan.FromSeconds(5));
                    http.MaxResponseContentBufferSize = 1 << 20;
                    http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                    using var response = await http.GetAsync(UpdateCheck.ApiUrl);
                    if (!response.IsSuccessStatusCode) return;
                    var offer = UpdateCheck.Newer(BuildInfo.Version, await response.Content.ReadAsStringAsync());
                    if (offer != null) OnMain(() => { _offer = offer; _canInstall = Installable(offer); _step = Step.Offered; StartByItself(); });
                }
                catch (Exception) { } // silent by design: the notice is a nicety, never an error
            });
        }

        /// <summary>The update line or a "Get the latest release" button was clicked: update this copy, or open the releases page.</summary>
        public static void Click()
        {
            if (Busy) return;
            if (!_canInstall) { OS.ShellOpen("https://" + UpdateCheck.ReleasesUrl); return; }
            _byItself = false;
            if (_step == Step.Ready) { if (CanInterrupt) Install(); return; }
            Download();
        }

        /// <summary>At start only. Not again for a release whose installer ran before: it was refused, or it doesn't take.</summary>
        private static void StartByItself()
        {
            _byItself = true;
            if (!_canInstall || !CanInterrupt || Tried() == _offer.Version) return;
            Download();
        }

        private static string Tried()
        {
            using var f = Godot.FileAccess.Open(TriedPath, Godot.FileAccess.ModeFlags.Read);
            return f?.GetAsText().Trim();
        }

        /// <summary>False when it can't be kept: then the game must not install by itself, or it might at every start.</summary>
        private static bool RememberTried()
        {
            using (var f = Godot.FileAccess.Open(TriedPath, Godot.FileAccess.ModeFlags.Write)) f?.StoreString(_offer.Version);
            return Tried() == _offer.Version;
        }

        private static void Download()
        {
            _step = Step.Downloading;
            _progress = 0f;
            _failed = false;
            var offer = _offer;
            Task.Run(async () =>
            {
                try
                {
                    using var http = Client(System.Threading.Timeout.InfiniteTimeSpan);
                    float shown = 0f;
                    string setup = await UpdateInstall.Download(http, offer, Folder, p =>
                    {
                        if (p < shown + 0.01f) return;
                        shown = p;
                        OnMain(() => _progress = p);
                    }, TimeSpan.FromSeconds(20));
                    OnMain(() =>
                    {
                        _setup = setup;
                        _step = Step.Ready;
                        if (CanInterrupt && (!_byItself || RememberTried())) Install(); // else it waits for a click
                    });
                }
                catch (Exception e) { OnMain(() => Fail(e.Message)); }
            });
        }

        private static void Install()
        {
            _step = Step.Installing;
            string setup = _setup;
            var offer = _offer;
            Task.Run(async () =>
            {
                try
                {
                    bool quit = await UpdateInstall.Run(setup, offer);
                    OnMain(() => { if (quit) ((SceneTree)Engine.GetMainLoop()).Quit(); else Fail("the installer was cancelled"); });
                }
                catch (Exception e) { OnMain(() => Fail(e.Message)); }
            });
        }

        private static void Fail(string why)
        {
            GD.Print($"[update] {why}");
            _failed = true;
            _step = Step.Offered;
        }

        private static HttpClient Client(TimeSpan timeout)
        {
            var http = new HttpClient { Timeout = timeout };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"AllTheCircles/{BuildInfo.Version}");
            return http;
        }

        private static void OnMain(Action a) => Callable.From(a).CallDeferred();
    }
}
