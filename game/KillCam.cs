using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Net;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The final kill in slow motion, between the end of the match and the results screen. Each copy plays its own
    /// <see cref="KillReplay"/> from what it saw, so online nobody waits for the host and skipping it (Enter, X on the
    /// controller, or a click on the line) only skips one's own. It is drawn by the match's own views and effects: SyncViews
    /// is handed the replay's world instead of the live one.
    /// </summary>
    public partial class GameRoot
    {
        /// <summary>Real seconds the live picture stays after the kill, so its explosion is seen before the cut.</summary>
        private const float KillCamDelay = 0.8f;
        /// <summary>An online client gives up on a replay whose last snapshot hasn't come by then.</summary>
        private const float KillCamPatience = 2f;
        /// <summary>A jet (or a missile) further from the replay's camera than this is drawn larger, to stay the size it has here (as the debrief does).</summary>
        private const float KillCamFullSize = 110f, KillCamMissileSize = 40f;
        /// <summary>m: how thick a round is drawn close up (the match's tracers are made for a shooter's seat).</summary>
        private const float KillCamTracer = 0.2f;

        /// <summary>The group of missiles that are gone but whose smoke still hangs in the air.</summary>
        private const string SpentMissiles = "spent-missiles";

        private enum KillCamState { None, Waiting, Playing }
        private KillCamState _killCam;
        private float _killCamClock;
        private KillTape _tape;
        private KillReplay _killReplay;
        private BlastFx _blast;
        private MatchStart _matchStart; // what the match was built from: the replay's world is built from it too

        /// <summary>The match is over and its final kill is about to be shown, or being shown: no results screen yet.</summary>
        public bool KillCamOn => _killCam != KillCamState.None && Phase == Phase.Over;
        /// <summary>The replay itself is on screen.</summary>
        public bool KillCamPlaying => _killCam == KillCamState.Playing && Phase == Phase.Over;

        /// <summary>A match starts: tape its last seconds. The dev menu's simulated network isn't taped (its events aren't timed).</summary>
        private void BeginTape(MatchStart start)
        {
            _matchStart = start;
            _tape = Net == null ? new KillTape() : null;
            if (IsClient) Client.Net.Tape = _tape;
            StopKillCam();
        }

        private void MatchEnded()
        {
            bool none = _tape == null || (_tape.HasEnd && !_tape.FinalKill(out _)); // time ran out, or the ring took the last jet
            _killCam = none ? KillCamState.None : KillCamState.Waiting;
            _killCamClock = 0f;
        }

        /// <summary>
        /// A frame of the final kill, in place of the live picture. False when there is none, or it hasn't started: the live
        /// match is drawn as usual. <paramref name="covered"/>: the Esc menu is over it, so it holds still and reads no input.
        /// </summary>
        private bool KillCamFrame(float dt, bool covered)
        {
            if (!KillCamOn) return false;
            if (covered) return _killCam == KillCamState.Playing;
            if (InputReader.ActPressed(Bind.Confirm)) { EndKillCam(); return false; }
            _killCamClock += dt;
            if (_killCam == KillCamState.Waiting)
            {
                if (_tape.HasEnd && !_tape.FinalKill(out _)) { EndKillCam(); return false; } // time ran out, or the ring took the last jet
                if (_killCamClock < KillCamDelay || (!_tape.HasEnd && _killCamClock < KillCamPatience)) return false;
                _killReplay = _tape.HasEnd ? _tape.Cut(MatchSetup.Create(_matchStart, Terrain)) : null;
                if (_killReplay == null) { EndKillCam(); return false; }
                GD.Print($"[killcam] {World.Get(_killReplay.VictimId)?.Name} by {World.Get(_killReplay.KillerId)?.Name ?? "nobody"}, " +
                         $"{(_killReplay.MissileId >= 0 ? "missile" : "no missile")}, tick {_killReplay.StartTick:0} to {_killReplay.EndTick:0}, victim {_killReplay.VictimLag:0.0} ticks back");
                _killCam = KillCamState.Playing;
                ClearMatchFx();
                _blast ??= new BlastFx(_worldRoot);
                // Up to the first frame shown, in coarse steps: it only lays the smoke that was already hanging in the air.
                const float step = 0.05f;
                while (_killReplay.Tick < _killReplay.StartTick)
                {
                    float s = Mathf.Min(step, (float)(_killReplay.StartTick - _killReplay.Tick) * SimConfig.Dt + 1e-4f);
                    _killReplay.Advance(s);
                    SyncViews(_killReplay.Stage, s, false);
                    foreach (var mv in _missileViews.Values) mv.GetNodeOrNull<Trail>("Trail")?.Advance(s);
                }
                dt = 0f;
            }

            float slow = dt * KillReplay.Speed;
            Engine.TimeScale = KillReplay.Speed; // smoke trails and shaders age by themselves
            _killReplay.Advance(slow);
            foreach (var e in _killReplay.Passed) KillCamEvent(e);
            SyncViews(_killReplay.Stage, slow, false);
            _fx.Update(slow);
            var view = _killReplay.Camera();
            Cam.Position = view.Eye.G();
            Cam.Quaternion = Conv.Look(view.Look.G());
            Cam.Fov = view.Fov;
            foreach (var v in _aircraftViews.Values) v.Scale = Vector3.One * Mathf.Max(1f, Cam.Position.DistanceTo(v.Position) / KillCamFullSize);
            foreach (var v in _missileViews.Values) v.Scale = Vector3.One * Mathf.Max(1f, Cam.Position.DistanceTo(v.Position) / KillCamMissileSize);
            _fx.DamageSmoke.Draw(Cam);
            _blast.Draw(slow, Cam);
            _scenery.Follow(Cam, Vector3.Zero);
            _flightHud.Visible = false;
            if (_killReplay.Done) EndKillCam();
            return true;
        }

        private void KillCamEvent(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Kill: _blast.Burst(e.Position.G(), _killReplay.Stage.Get(e.TargetId)?.Velocity.G() ?? Vector3.Zero); break;
                case SimEventType.MissileHit:
                case SimEventType.MissileBurst:
                case SimEventType.GunHit: _blast.Sparks(e.Position.G(), _killReplay.Stage.Get(e.TargetId)?.Velocity.G() ?? Vector3.Zero); break;
                default: return;
            }
            _sfx.OnEvent(e);
        }

        /// <summary>Over, or skipped: the results screen, over the match as it ended.</summary>
        public void EndKillCam()
        {
            bool shown = _killCam == KillCamState.Playing;
            StopKillCam();
            if (!shown) return;
            ClearMatchFx();
            _following = null; // the chase camera starts afresh
        }

        private void StopKillCam()
        {
            _killCam = KillCamState.None;
            _killReplay = null;
            Engine.TimeScale = 1.0;
            foreach (var v in _aircraftViews.Values) if (IsInstanceValid(v)) v.Scale = Vector3.One;
        }

        // `godot --path . --fixed-fps 30 -- --killshots=DIR [--seed=N] [--size=N]` flies a bot match at speed, saves the final
        // kill's replay as numbered pictures (nothing with --headless: the [killcam] line says what it was) and quits.
        private string _killShotDir;
        private int _killShots;

        private void ReadKillShotArgs(string[] args)
        {
            foreach (string a in args)
            {
                string v = a[(a.IndexOf('=') + 1)..];
                if (a.StartsWith("--killshots=")) { _killShotDir = v; _botSeat = true; }
                else if (a.StartsWith("--seed=") && int.TryParse(v, out int seed)) _seed = seed - 1; // StartMatch counts it up
                else if (a.StartsWith("--size=") && int.TryParse(v, out int size)) { TeamSize = Mathf.Clamp(size, 1, 4); FreeForAll = 0; }
            }
            if (_killShotDir != null) StartMatch();
        }

        private void RunKillShots()
        {
            TimeScale = Phase == Phase.Playing ? 30f : 1f;
            RenderingServer.RenderLoopEnabled = Phase != Phase.Playing; // the match itself isn't wanted, and drawing it is slow without a GPU
            Cam.Near = 3f;
            if (Phase != Phase.Over) return;
            if (KillCamPlaying && DisplayServer.GetName() != "headless")
            {
                DirAccess.MakeDirRecursiveAbsolute(_killShotDir);
                GetViewport().GetTexture().GetImage().SaveJpg($"{_killShotDir}/{_killShots++:0000}.jpg", 0.92f);
            }
            else if (!KillCamOn) { GD.Print($"[killcam] done: {_killShots} pictures, {KillFeed[^2]}"); GetTree().Quit(); }
        }

        /// <summary>Drops the smoke, fire and missiles in the air: the picture is about to jump to another moment.</summary>
        private void ClearMatchFx()
        {
            foreach (var v in _missileViews.Values) if (IsInstanceValid(v)) v.QueueFree();
            _missileViews.Clear();
            foreach (var spent in GetTree().GetNodesInGroup(SpentMissiles)) spent.QueueFree(); // the smoke of the ones that are gone
            foreach (var j in _jets.Values) j.ClearTrails();
            _fx.Clear();
            _blast?.Clear();
        }
    }
}
