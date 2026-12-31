using System;
using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The debrief's follow view (owner's ask, 2026-12-22): "just what that player would have seen in their HUD". The
    /// followed jet's own chase view, turned the way its player had it turned, with its own HUD, drawn by the game's HUD code
    /// from the match as it stood (<see cref="DebriefWorld"/>). The player's whole screen is shown, shrunk to leave the jet
    /// list and the timeline clear. The world is drawn as in the match: jets their own size, tracers, flares, smoke; none of
    /// the debrief's names, paths or marks. A bot has no HUD: it gets the one a player in its seat would have had, looking
    /// straight ahead with nothing designated.
    /// </summary>
    public partial class DebriefScreen
    {
        /// <summary>At 1080p: the bar above the player's screen, and the timeline and buttons under it.</summary>
        public const float HudTop = 40f, HudBottom = 128f;
        private const float Near = 0.3f, Far = 100000f; // the match camera's

        private DebriefWorld _world;
        private readonly ChaseCamera _chase = new ChaseCamera();
        private readonly FlightBody _body = new FlightBody();
        private readonly HudView _hud = new HudView();
        private readonly List<string> _feed = new List<string>();
        private readonly List<JetModel> _jets = new List<JetModel>();
        private readonly List<Flare> _flares = new List<Flare>();
        private FxSystem _fx;
        private AirfieldView _field;
        private int _hudJet = -1;
        private float _hudTime;

        /// <summary>The jet whose player's view is shown, or -1: the top-down camera is on, or the followed jet is down.</summary>
        private int HudJet => _world != null && Player.Camera == DebriefCamera.Follow && Player.FollowJet >= 0 && Player.AliveAt(Player.FollowJet, Player.Time) ? Player.FollowJet : -1;

        /// <summary>The followed player's HUD at the playhead, or null when none is shown.</summary>
        public HudView HudNow => State == Status.Ready && _hudJet >= 0 ? _hud : null;
        /// <summary>The followed jet had a person looking at a HUD at the playhead (false: a bot flew it).</summary>
        public bool HudOfPerson { get; private set; }

        /// <summary>Where on the screen the player's own is drawn: as high as the bars leave, to the right of the jet list.</summary>
        public Rect2 HudFrame
        {
            get
            {
                Vector2 size = GetViewport().GetVisibleRect().Size;
                float s = Mathf.Max(1f, size.Y / 1080f), top = (HudTop + (Player.Debrief.Held ? 0f : 24f)) * s;
                float share = Mathf.Max(0.3f, (size.Y - top - HudBottom * s) / size.Y);
                return new Rect2(size.X * (1f - share), top, size * share);
            }
        }

        private void LeaveHud()
        {
            if (_hudJet < 0) return;
            _hudJet = -1;
            _fx?.Clear();
            _fx?.SyncFlares(new List<Flare>(), 1f, 0f);
            Cam.SetPerspective(62f, Near, Far);
            _headingSet = false;
        }

        /// <summary>One frame of the follow view: the camera, the effects, and what the HUD is drawn from.</summary>
        private void HudTick()
        {
            float now = Player.Time;
            int jet = HudJet;
            var me = _world.World.Aircraft[jet];
            float dt = now - _hudTime;
            // Played on (up to a frame's worth at 8x), or a jump: then the camera and the smoke are run up to here first.
            bool jumped = jet != _hudJet || now < _hudTime || dt > 1f;
            if (jumped) dt = 10f; // the marks stand where they had settled
            if (jumped)
            {
                float t = Mathf.Max(0f, now - Mathf.Max(2f, Blackout.FadeTime + Blackout.ClearTime)); // far enough back for a blackout still clearing
                _world.Fly(jet, t, _body);
                _chase.Reset(_body.Rotation.G());
                while (t < now)
                {
                    float step = Mathf.Min(0.05f, now - t);
                    t += step;
                    _world.Fly(jet, t, _body);
                    Chase(jet, _body, t, step);
                }
                _fx.Clear();
                for (float f = Mathf.Max(0f, now - 8f); f < now;)
                {
                    float to = Mathf.Min(now, f + 0.1f);
                    Effects(f, to, draw: to >= now);
                    f = to;
                }
                if (now <= 0f) Effects(0f, 0f, draw: true);
            }
            else Effects(_hudTime, now, draw: true);
            Chase(jet, me.Body, now, jumped ? 0f : dt);
            _fx.SyncBullets(_world.World.Bullets);
            _fx.Smoke.Draw(Cam); // after the camera has moved: it thins by where the camera is
            Frame();
            Scenery.CloudsVisible = true;
            if (Scenery.Env != null) Scenery.Env.FogEnabled = true;
            Scenery.Follow(Cam, Player.Playing ? me.Velocity.G() : Vector3.Zero);
            _hudJet = jet;
            _hudTime = now;
            ReadHud(me, now);
            _hud.Jumped = jumped;
            _hud.AimRange = HudView.EaseMark(_world.World, me, _hud.DesignatedId, _hud.AimRange, dt);
        }

        /// <summary>How far over-g had blacked out the followed player's view.</summary>
        public float HudDark => _chase.Dark;
        /// <summary>The camera that shows its view.</summary>
        public ChaseCamera HudCamera => _chase;

        /// <summary>The match's own chase camera, with the look the player had.</summary>
        private void Chase(int jet, FlightBody body, float time, float dt)
        {
            var v = _world.ViewOf(jet, time);
            _chase.Update(Cam, body.Position.G(), body.Rotation.G(), body, Vector2.Zero, dt, false,
                (x, z) => Terrain.Surface(x, -z), view: new Vector2(v.YawDegrees, v.PitchDegrees),
                distance: v.Camera > 0 ? v.CameraMetres : CameraTuning.DefaultDistance);
        }

        /// <summary>
        /// The camera now fills the window with what it shows of the whole screen; make it show that inside
        /// <see cref="HudFrame"/> instead, and simply more of the world around it.
        /// </summary>
        private void Frame()
        {
            Vector2 window = GetViewport().GetVisibleRect().Size;
            var frame = HudFrame;
            float size = 2f * Near * Mathf.Tan(Mathf.DegToRad(Cam.Fov * 0.5f)) * window.Y / frame.Size.Y; // the near plane's height
            Vector2 off = (frame.GetCenter() - window / 2f) * size / window.Y;
            Cam.SetFrustum(size, new Vector2(-off.X, off.Y), Near, Far);
        }

        private static bool Burning(MissileTrack m, float time) =>
            m.LaunchTick <= time * SimConfig.TickRate && time * SimConfig.TickRate < m.EndTick && time < m.LaunchTick / SimConfig.TickRate + WeaponDefs.MissileOf(m.ShooterId, m.Bomb).BurnTime;

        /// <summary>Explosions, sparks, motor and flare smoke and hit jets' smoke from <paramref name="from"/> to <paramref name="to"/>, as the match draws them.</summary>
        private void Effects(float from, float to, bool draw)
        {
            foreach (var (tick, e) in _world.Debrief.SimEvents)
            {
                float t = tick / SimConfig.TickRate;
                if (t > to) break;
                if (t <= from) continue;
                if (e.Type == SimEventType.Kill) _fx.Explosion(e.Position.G(), 40f);
                else if (e.Type is SimEventType.MissileHit or SimEventType.MissileBurst) _fx.Explosion(e.Position.G(), 25f);
                else if (e.Type == SimEventType.BombBurst) _field?.BombBurst(e.Position.G());
                else if (e.Type == SimEventType.GunHit) _fx.Spark(e.Position.G());
            }
            foreach (var (tick, e) in _world.Debrief.Sweeps)
                if (tick / SimConfig.TickRate is var t && t > from && t <= to && e.TargetId >= 0)
                    _jets[_world.World.Aircraft.FindIndex(a => a.Id == e.TargetId)].Sweep();
            _fx.Update(to - from);
            _world.FlaresAt(to, _flares);
            _fx.SyncFlares(_flares, 1f, to - from, draw);
            for (int i = 0; i < _jets.Count; i++)
            {
                float hurt = _world.Fly(i, to, _body);
                _fx.Smoke.Lay(i, hurt, _body.Position.G(), _body.Rotation.G(), to - from);
            }
            foreach (var m in _world.Debrief.MissileTracks)
            {
                float tick = to * SimConfig.TickRate, age = to - m.LaunchTick / SimConfig.TickRate, lit = MissileLaunch.Lit(m.ShooterId, age);
                bool burning = Burning(m, to) && lit >= 0f;
                if (!burning) { _fx.Smoke.LayRocket(m.Id, false, Vector3.Zero, 0f); continue; }
                Vector3 at = Debrief.MissileAt(m, tick).G(), carry = Vector3.Zero;
                Quaternion look = Conv.Look(Debrief.MissileAt(m, tick + 1).G() - at);
                if (age < MissileLaunch.Settled && m.ShooterId >= 0 && m.ShooterId < _jets.Count) // where the launch draws it
                {
                    _world.Fly(m.ShooterId, to, _body);
                    carry = _body.Velocity.G();
                    (at, look) = MissileLaunch.Leaving(at, look, age, _body.Position.G(), _body.Rotation.G(), _body.G, _jets[m.ShooterId].Station(_world.World.Aircraft[m.ShooterId].Missiles));
                }
                _fx.Smoke.LayRocket(m.Id, burning, at + look * MissileLaunch.Nozzle, to - from, lit, look * Vector3.Forward, carry);
            }
            _fx.Smoke.Age(to - from);
        }

        private void ReadHud(Aircraft me, float now)
        {
            var view = _world.ViewOf(me.Id, now);
            HudOfPerson = view.Person;
            var h = _hud;
            h.World = _world.World;
            h.Me = me;
            h.DesignatedId = -1;
            h.DesignatedPoint = null;
            h.DesignationLost = false;
            if (view.DesignatedId >= 0 && _world.Designated(me, view.DesignatedId, out var at, out bool lost))
            {
                h.DesignatedId = view.DesignatedId;
                h.DesignatedPoint = at.G();
                h.DesignationLost = lost;
            }
            h.Padlock = view.Padlock;
            h.TsdLarge = view.TsdLarge;
            h.TsdZoom = view.TsdZoom;
            _world.News(me.Id, now, _feed, out var toast, out h.HitMarker, out h.ShotRefused);
            h.Feed = _feed;
            h.Toast = toast.Toast;
            h.ToastColor = toast.Bad ? Hud.Warn : Hud.HudGreen;
        }
    }
}
