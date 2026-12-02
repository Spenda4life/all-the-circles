using System;
using AllTheCircles.Sim;
using Godot;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// HUD and menus. It teaches the systems: lock state, RWR, notch cue, IR tone, gun pipper, energy.
    /// </summary>
    public partial class Hud : HudCanvas
    {
        public GameRoot Root;

        private TextStyle _label, _labelCenter, _big, _small, _title, _buttonText, _buttonCenter, _desc;
        private bool _showHelp = true;
        private float _scale = 1f;
        private Action _pending;

        private static readonly Color HudGreen = new Color(0.45f, 1f, 0.55f);
        private static readonly Color Warn = new Color(1f, 0.35f, 0.25f);
        private static readonly Color Amber = new Color(1f, 0.8f, 0.3f);

        private static float Now => Time.GetTicksMsec() / 1000f;

        /// <summary>Called by <see cref="GameRoot"/> every frame after input is polled.</summary>
        public void Tick()
        {
            if (Root == null) return;
            var act = _pending;
            _pending = null;
            act?.Invoke();

            if (Root.Phase == Phase.Menu)
            {
                for (int i = 0; i < 5; i++)
                    if (InputReader.Pressed((GameKey)((int)GameKey.Alpha1 + i))) Root.ChosenType = AircraftDefs.All[i].Type;
                if (InputReader.Pressed(GameKey.Enter)) Root.StartMatch();
            }
            else if (InputReader.Pressed(GameKey.H)) _showHelp = !_showHelp;

            TickWidgets();
        }

        private int Px(float size) => Mathf.RoundToInt(size * _scale);

        private void EnsureStyles()
        {
            _scale = Mathf.Max(1f, H / 1080f);
            _label = new TextStyle { Size = Px(15), Color = HudGreen, Bold = true };
            _labelCenter = _label.Centered();
            _small = new TextStyle { Size = Px(12), Color = HudGreen };
            _big = new TextStyle { Size = Px(30), Color = HudGreen, Bold = true }.Centered();
            _title = new TextStyle { Size = Px(44), Color = Colors.White, Bold = true }.Centered();
            _buttonText = new TextStyle { Size = Px(15), Color = Colors.White, Wrap = true };
            _buttonCenter = new TextStyle { Size = Px(15), Color = Colors.White }.Centered();
            _desc = new TextStyle { Size = Px(14), Color = Colors.White, Wrap = true };
        }

        protected override void DrawUi()
        {
            if (Root == null) return;
            EnsureStyles();
            switch (Root.Phase)
            {
                case Phase.Menu: DrawMenu(); break;
                default:
                    if (Root.World == null) return;
                    DrawFlightHud();
                    if (Root.Phase == Phase.Paused) DrawPause();
                    if (Root.Phase == Phase.Over) DrawOver();
                    break;
            }
        }

        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);

        // ------------------------------------------------------------------ menu

        private void DrawMenu()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.45f));
            float w = Mathf.Min(1100 * _scale, W - 40);
            float x = (W - w) / 2f;
            float y = 30 * _scale;
            Text(R(x, y, w, 60 * _scale), "ALL THE CIRCLES", _title);
            y += 60 * _scale;
            Text(R(x, y, w, 24 * _scale), "<color=#cccccc>codename · arcade BFM sandbox · you + bots</color>", _labelCenter);
            y += 40 * _scale;

            Text(R(x, y, w, 24 * _scale), "<color=white>Pick your aircraft</color>", _label);
            y += 28 * _scale;
            float cardW = (w - 4 * 10) / 5f;
            float cardH = 250 * _scale;
            for (int i = 0; i < AircraftDefs.All.Count; i++)
            {
                var def = AircraftDefs.All[i];
                var r = R(x + i * (cardW + 10), y, cardW, cardH);
                string text = $"<b>{i + 1}. {def.Name}</b>\n<size={Px(12)}><i>{def.Role} · {def.Analogue}</i>\n\n{def.Description}</size>";
                if (Button(r, text, _buttonText, Root.ChosenType == def.Type, padded: true)) Root.ChosenType = def.Type;
            }
            y += cardH + 10 * _scale;

            // Stat bars for the selected plane.
            var sel = AircraftDefs.Get(Root.ChosenType);
            float barX = x, barW = w / 2f - 20;
            y = DrawStat(barX, y, barW, "Top speed", sel.MaxSpeed / 360f, $"{sel.MaxSpeed:0} m/s");
            y = DrawStat(barX, y, barW, "Turn rate", sel.MaxTurnRate / 22f, $"{sel.MaxTurnRate:0}°/s @ {sel.CornerSpeed:0} m/s");
            y = DrawStat(barX, y, barW, "Radar", sel.RadarRange / 30000f, sel.RadarHalfAngle >= 180 ? $"{sel.RadarRange / 1000:0} km, 360°" : $"{sel.RadarRange / 1000:0} km");
            y = DrawStat(barX, y, barW, "Stealth", 1f - Mathf.Clamp(sel.Signature / 2f, 0f, 1f), $"signature ×{sel.Signature:0.##}");
            Text(R(barX, y, barW, 24 * _scale), $"<color=white>Loadout:</color> {sel.RadarMissiles} radar · {sel.IrMissiles} IR · {sel.GunRounds} rounds · {sel.Flares} flares · {sel.Chaff} chaff", _small);

            float rx = x + w / 2f + 20, ry = y - 4 * 26 * _scale;
            Text(R(rx, ry, w / 2f, 24 * _scale), "<color=white>Match size</color>", _label);
            ry += 28 * _scale;
            for (int n = 1; n <= 4; n++)
            {
                var r = R(rx + (n - 1) * 80 * _scale, ry, 72 * _scale, 32 * _scale);
                if (Button(r, $"{n}v{n}", _buttonCenter, Root.TeamSize == n)) Root.TeamSize = n;
            }
            ry += 44 * _scale;
            Text(R(rx, ry, 200 * _scale, 24 * _scale), $"<color=white>Mouse sensitivity {Root.MouseSensitivity:0.0}</color>", _small);
            Root.MouseSensitivity = Slider("sens", R(rx + 200 * _scale, ry, 200 * _scale, 16 * _scale), Root.MouseSensitivity, 0.2f, 3f);
            ry += 34 * _scale;
            if (Button(R(rx, ry, 300 * _scale, 50 * _scale), "<b>LAUNCH  (Enter)</b>", _buttonCenter))
                _pending = Root.StartMatch;

            float hy = H - 120 * _scale;
            Text(R(x, hy, w, 110 * _scale),
                "<color=white>Controls</color>  Mouse: aim (the plane flies toward the circle) · W/S or wheel: throttle · A/D: roll · LMB: gun · RMB: fire missile · Q: switch missile · Tab: cycle target · F: flare · C: chaff · Space: jam (AWACS) · H: help · Esc: pause\n" +
                "<color=white>The loop</color>  Range beats turn (Truck > Dogfighter) · turn beats speed (Dogfighter > Interceptor) · speed beats range (Interceptor > Truck) · stealth beats radar · the AWACS beats stealth and multiplies the team.",
                _desc);
        }

        private float DrawStat(float x, float y, float w, string label, float v, string value)
        {
            Text(R(x, y, 110 * _scale, 22 * _scale), $"<color=white>{label}</color>", _small);
            var bar = R(x + 110 * _scale, y + 5 * _scale, w - 280 * _scale, 12 * _scale);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(R(bar.Position.X, bar.Position.Y, bar.Size.X * Mathf.Clamp(v, 0f, 1f), bar.Size.Y), HudGreen);
            Text(R(bar.End.X + 10, y, 170 * _scale, 22 * _scale), value, _small);
            return y + 26 * _scale;
        }

        private void DrawPause()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.5f));
            float cx = W / 2f, cy = H / 2f;
            Text(R(cx - 200, cy - 120 * _scale, 400, 50 * _scale), "PAUSED", _big);
            if (Button(R(cx - 150 * _scale, cy - 40 * _scale, 300 * _scale, 44 * _scale), "Resume (Esc)", _buttonCenter)) _pending = Root.Resume;
            if (Button(R(cx - 150 * _scale, cy + 14 * _scale, 300 * _scale, 44 * _scale), "Restart", _buttonCenter)) _pending = Root.StartMatch;
            if (Button(R(cx - 150 * _scale, cy + 68 * _scale, 300 * _scale, 44 * _scale), "Quit to menu", _buttonCenter)) _pending = Root.ReturnToMenu;
        }

        private void DrawOver()
        {
            var w = Root.World;
            Fill(R(0, H * 0.3f, W, 170 * _scale), new Color(0, 0, 0, 0.6f));
            string result = w.Winner < 0 ? "DRAW" : w.Winner == Root.Player.Team ? "<color=#66ff88>VICTORY</color>" : "<color=#ff6655>DEFEAT</color>";
            Text(R(0, H * 0.3f + 10, W, 60 * _scale), result, _title);
            Text(R(0, H * 0.3f + 80 * _scale, W, 30 * _scale),
                $"<color=white>{(w.Winner < 0 ? "Draw" : World.TeamName(w.Winner) + " team wins")} · {w.Time:0}s · your kills: {Root.Player.Kills}</color>", _labelCenter);
            Text(R(0, H * 0.3f + 115 * _scale, W, 30 * _scale), "<color=#cccccc>R: fly again · Enter: menu</color>", _labelCenter);
        }

        // ------------------------------------------------------------------ flight HUD

        private void DrawFlightHud()
        {
            var w = Root.World;
            var me = Root.Player;

            DrawTeamStatus(w);
            DrawFeed();

            if (!me.Alive)
            {
                var st = Root.SpectateTarget;
                Text(R(0, H - 90 * _scale, W, 30 * _scale), $"<color=#ff8866>Shot down: {me.DeathCause}</color>", _labelCenter);
                Text(R(0, H - 60 * _scale, W, 30 * _scale),
                    $"<color=white>Spectating {(st != null ? $"{World.TeamName(st.Team)} {st.Name}" : "-")} · Tab: next · T: speed ×{(Root.TimeScale > 1 ? 1 : 4)}</color>", _labelCenter);
                DrawContactsFor(st ?? me);
                return;
            }

            Vector3 mePos = Root.InterpPosition(me);
            Quaternion meRot = Root.InterpRotation(me);

            // Aim circle and nose marker: the classic mouse-aim pair.
            if (Project(mePos + Root.AimDirection * 2000f, out var aimPt)) Circle(aimPt, 14 * _scale, Colors.White, 2);
            Vector3 nose = mePos + meRot * Vector3.Forward * 2000f;
            if (Project(nose, out var nosePt))
            {
                Fill(R(nosePt.X - 12 * _scale, nosePt.Y - 1, 24 * _scale, 3), HudGreen);
                Fill(R(nosePt.X - 1, nosePt.Y - 12 * _scale, 3, 24 * _scale), HudGreen);
            }

            DrawContactsFor(me);
            DrawGunPipper(w, me);
            DrawFlightData(w, me);
            DrawRwr(w, me);
            DrawScope(w, me);
            DrawWarnings(me);
            if (_showHelp) DrawHelp(me);
        }

        private void DrawContactsFor(Aircraft viewer)
        {
            var w = Root.World;
            var cam = Root.Cam;
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == viewer) continue;
                bool friendly = a.Team == viewer.Team;
                bool known = friendly || viewer.KnownContacts.Contains(a.Id);
                if (!known) continue;
                Vector3 p = Root.InterpPosition(a);
                float dist = p.DistanceTo(Root.InterpPosition(viewer));
                bool locked = viewer.LockedTargetId == a.Id;
                bool onScreen = Project(p, out var sp);
                Color col = Visuals.TeamColor(a.Team);
                string tag = friendly ? a.Name : $"{a.Def.Name}  {dist / 1000f:0.0}km";

                if (onScreen)
                {
                    float s = (locked ? 22 : 14) * _scale;
                    if (friendly) Diamond(sp, 7 * _scale, col);
                    else
                    {
                        Box(R(sp.X - s, sp.Y - s, s * 2, s * 2), col, locked ? 3 : 1);
                        bool own = viewer.OwnContacts.Contains(a.Id);
                        if (!own) tag += " <size=10>(DL)</size>"; // seen only via datalink
                    }
                    Text(R(sp.X + 18 * _scale, sp.Y - 8 * _scale, 260 * _scale, 20 * _scale), (locked ? "LOCK " : "") + tag, _small.With(col));
                }
                else if (!friendly)
                {
                    // Edge arrow toward off-screen enemies.
                    Vector3 local = cam.GlobalTransform.AffineInverse() * p;
                    Vector2 dir = new Vector2(local.X, -local.Y).Normalized();
                    var center = new Vector2(W / 2f, H / 2f);
                    float r = Mathf.Min(W, H) * 0.42f;
                    var ep = center + dir * r;
                    Diamond(ep, (locked ? 9 : 6) * _scale, col);
                    Text(R(ep.X - 60, ep.Y + 8 * _scale, 120, 20 * _scale), $"{a.Def.Name} {dist / 1000f:0.0}", _small.With(col).Centered());
                }
            }
        }

        private void DrawGunPipper(World w, Aircraft me)
        {
            var t = w.Get(me.LockedTargetId);
            if (t == null || !t.Alive || me.GunRounds <= 0) return;
            float d = SVec3.Distance(me.Position, t.Position);
            if (d > 1500f) return;
            var lead = SimMath.LeadPoint(me.Position, me.Velocity, t, WeaponDefs.Gun.MuzzleSpeed);
            // The pipper shows where the target will be; put the nose there and fire.
            Vector3 offset = (lead - t.Position).G();
            if (Project(Root.InterpPosition(t) + offset, out var pp))
            {
                Circle(pp, 9 * _scale, Amber, 2);
                Fill(R(pp.X - 1, pp.Y - 1, 3, 3), Amber);
            }
        }

        private void DrawFlightData(World w, Aircraft me)
        {
            float x = 20 * _scale, y = H - 230 * _scale;
            Fill(R(x - 8, y - 6, 290 * _scale, 220 * _scale), new Color(0, 0, 0, 0.35f));
            float kts = me.Speed * 1.944f;
            string speedCol = me.Speed < me.Def.StallSpeed * 1.15f ? "#ff6655" : Mathf.Abs(me.Speed - me.Def.CornerSpeed) < 25 ? "#ffffff" : "#77ff88";
            Line(ref y, x, $"SPD <color={speedCol}>{me.Speed:000}</color> m/s  ({kts:000} kt)   corner {me.Def.CornerSpeed:0}");
            Line(ref y, x, $"ALT {me.Altitude:00000} m");
            Line(ref y, x, $"THR {me.Throttle * 100:000}%   G {me.LoadFactor:0.0}");
            // Energy bar: energy height relative to a reference (full speed at 10 km).
            float eRef = 10000f + me.Def.MaxSpeed * me.Def.MaxSpeed / (2f * SimMath.G);
            Text(R(x, y, 60 * _scale, 20 * _scale), "NRG", _label);
            var bar = R(x + 50 * _scale, y + 5 * _scale, 200 * _scale, 10 * _scale);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(R(bar.Position.X, bar.Position.Y, bar.Size.X * Mathf.Clamp(me.EnergyHeight / eRef, 0f, 1f), bar.Size.Y), HudGreen);
            y += 24 * _scale;

            string rad = me.SelectedMissile == MissileKind.Radar ? "<color=white>[RADAR]</color>" : "RADAR";
            string ir = me.SelectedMissile == MissileKind.IR ? "<color=white>[IR]</color>" : "IR";
            Line(ref y, x, $"{rad} {me.RadarMissiles}   {ir} {me.IrMissiles}   GUN {me.GunRounds}");
            Line(ref y, x, $"FLR {me.Flares}   CHF {me.Chaff}");

            // Shot status: teaches why you can or can't fire.
            string status;
            var target = w.Get(me.LockedTargetId);
            if (me.SelectedMissile == MissileKind.Radar)
            {
                var block = w.RadarShotBlocker(me, target);
                status = block == null ? "<color=white>RADAR: SHOOT</color>" : $"<color=#ffaa66>RADAR: {block}</color>";
            }
            else
            {
                var irT = w.IrTarget(me);
                status = me.IrMissiles <= 0 ? "<color=#ffaa66>IR: NONE LEFT</color>" : irT != null ? $"<color=white>IR: TONE ({irT.Def.Name})</color>" : "<color=#ffaa66>IR: NO TONE</color>";
            }
            Line(ref y, x, status);
            string dl = me.DatalinkActive ? "<color=#77ccff>DATALINK</color>" : "<color=#888888>NO DATALINK</color>";
            if (me.Jammed) dl += "  <color=#ff6655>JAMMED</color>";
            if (me.Def.CanJam) dl += me.JamTimer > 0 ? "  <color=white>JAMMING</color>" : me.JamCooldown > 0 ? $"  jam {me.JamCooldown:0}s" : "  JAM READY";
            if (me.BayOpenTimer > 0) dl += "  <color=#ffaa66>BAYS OPEN</color>";
            Line(ref y, x, dl);
        }

        private void Line(ref float y, float x, string text)
        {
            Text(R(x, y, 420 * _scale, 22 * _scale), text, _label);
            y += 22 * _scale;
        }

        /// <summary>Radar warning receiver: who is locking us, and where the missile is.</summary>
        private void DrawRwr(World w, Aircraft me)
        {
            float size = 150 * _scale;
            var c = new Vector2(W - size / 2f - 20 * _scale, size / 2f + 60 * _scale);
            Circle(c, size / 2f, new Color(0.4f, 1f, 0.5f, 0.6f), 1);
            Circle(c, 3, HudGreen, 2);
            Text(R(c.X - size / 2f, c.Y - size / 2f - 22 * _scale, size, 20 * _scale), "RWR", _labelCenter);

            foreach (var id in me.LockedBy)
            {
                var a = w.Get(id);
                if (a == null) continue;
                var p = RwrPoint(me, a.Position, c, size * 0.42f);
                Text(R(p.X - 30, p.Y - 10, 60, 20), Short(a.Type), _labelCenter.With(Amber));
            }
            if (me.MissileWarning)
            {
                bool flash = Mathf.PosMod(Now, 0.4f) < 0.25f;
                var p = RwrPoint(me, me.Position + me.MissileWarningDirection * 1000f, c, size * 0.3f);
                if (flash) Text(R(p.X - 30, p.Y - 20, 60, 40), "M", _big.With(Warn));
            }
        }

        private static Vector2 RwrPoint(Aircraft me, SVec3 worldPos, Vector2 center, float radius)
        {
            var rel = SimMath.Flat(worldPos - me.Position);
            var fwd = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            var right = new SVec3(fwd.Z, 0, -fwd.X);
            float fx = SVec3.Dot(rel, right), fz = SVec3.Dot(rel, fwd);
            var dir = new Vector2(fx, -fz).Normalized();
            return center + dir * radius;
        }

        /// <summary>Heading-up top-down scope of everything the team knows about, 40 km across.</summary>
        private void DrawScope(World w, Aircraft me)
        {
            float size = 200 * _scale;
            var rect = R(W - size - 20 * _scale, H - size - 20 * _scale, size, size);
            Fill(rect, new Color(0, 0.08f, 0, 0.5f));
            Box(rect, new Color(0.4f, 1f, 0.5f, 0.6f), 1);
            var c = rect.GetCenter();
            const float range = 20000f;
            Circle(c, size * 0.25f, new Color(0.4f, 1f, 0.5f, 0.25f), 1);
            Text(R(rect.Position.X + 4, rect.Position.Y + 2, size, 18 * _scale), $"<size={Px(11)}>SCOPE 20 km</size>", _small);
            var fwd = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            var right = new SVec3(fwd.Z, 0, -fwd.X);
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == me) continue;
                bool friendly = a.Team == me.Team;
                if (!friendly && !me.KnownContacts.Contains(a.Id)) continue;
                var rel = SimMath.Flat(a.Position - me.Position);
                var p = new Vector2(SVec3.Dot(rel, right), -SVec3.Dot(rel, fwd)) / range * (size / 2f);
                if (p.Length() > size / 2f - 4) p = p.Normalized() * (size / 2f - 4);
                Fill(R(c.X + p.X - 3, c.Y + p.Y - 3, 6, 6), Visuals.TeamColor(a.Team));
                if (a.Id == me.LockedTargetId) Box(R(c.X + p.X - 6, c.Y + p.Y - 6, 12, 12), Colors.White, 1);
            }
            foreach (var m in w.Missiles)
            {
                bool shown = m.Team == me.Team || (m.TargetId == me.Id && me.MissileWarning) || w.TeamTracksMissile(me.Team, m);
                if (!shown) continue;
                var rel = SimMath.Flat(m.Position - me.Position);
                var p = new Vector2(SVec3.Dot(rel, right), -SVec3.Dot(rel, fwd)) / range * (size / 2f);
                if (p.Length() > size / 2f) continue;
                Fill(R(c.X + p.X - 1, c.Y + p.Y - 1, 3, 3), m.Team == me.Team ? Colors.White : Warn);
            }
            Fill(R(c.X - 2, c.Y - 6, 4, 10), Colors.White);
        }

        private void DrawWarnings(Aircraft me)
        {
            float cy = 80 * _scale;
            if (me.MissileWarning)
            {
                bool flash = Mathf.PosMod(Now, 0.5f) < 0.3f;
                if (flash) Text(R(0, cy, W, 40 * _scale), "MISSILE", _big.With(Warn));
                // Notch cue: how close we are to flying perpendicular to the missile.
                var mDir = me.MissileWarningDirection;
                float aspect = Mathf.Abs(SVec3.Dot(SVec3.Normalize(me.Velocity), mDir));
                string cue = aspect < 0.12f ? "<color=#66ff88>NOTCHING — hold it, pop chaff</color>"
                           : aspect < 0.35f ? "<color=#ffcc55>near the beam — put the missile at 3 or 9 o'clock</color>"
                           : SVec3.Dot(me.Velocity, mDir) < 0 ? "<color=#ffcc55>dragging — outrun it, or turn to beam</color>"
                           : "<color=#ff8866>turn to beam it: missile at 3 or 9 o'clock</color>";
                Text(R(0, cy + 40 * _scale, W, 24 * _scale), cue, _labelCenter);
                cy += 70 * _scale;
            }
            else if (me.LockedBy.Count > 0)
            {
                Text(R(0, cy, W, 24 * _scale), "SPIKED — enemy radar lock", _labelCenter.With(Amber));
                cy += 30 * _scale;
            }
            float vy = me.Velocity.Y;
            if (me.Altitude < 1200f && vy < 0 || (vy < -1f && me.Altitude / -vy < 6f))
            {
                Text(R(0, cy, W, 40 * _scale), "PULL UP", _big.With(Warn));
                cy += 44 * _scale;
            }
            if (me.Speed < me.Def.StallSpeed * 1.1f)
            {
                Text(R(0, cy, W, 40 * _scale), "STALL — nose down, throttle up", _big.With(Amber));
                cy += 44 * _scale;
            }
            if (me.OutOfBoundsTime > 0)
                Text(R(0, cy, W, 40 * _scale), $"LEAVING ARENA  {SimConfig.OutOfBoundsKillTime - me.OutOfBoundsTime:0}s", _big.With(Amber));
        }

        private void DrawTeamStatus(World w)
        {
            int b = w.AliveCount(0), r = w.AliveCount(1);
            float t = Mathf.Max(0, w.TimeLimit - w.Time);
            Text(R(0, 10 * _scale, W, 26 * _scale),
                $"<color=#7fa8ff>BLUE {b}</color>   <color=white>{(int)t / 60}:{(int)t % 60:00}</color>   <color=#ff7766>{r} RED</color>", _labelCenter);
        }

        private void DrawFeed()
        {
            float y = 10 * _scale;
            foreach (var line in Root.KillFeed)
            {
                Text(R(20 * _scale, y, 700 * _scale, 20 * _scale), $"<color=white>{line}</color>", _small);
                y += 18 * _scale;
            }
        }

        private void DrawHelp(Aircraft me)
        {
            string role;
            switch (me.Type)
            {
                case AircraftType.Interceptor: role = "Use speed: shoot at range, then turn cold and drag their missiles. Never get into a turning fight."; break;
                case AircraftType.Dogfighter: role = "Survive the approach: notch the radar missiles, then get to the merge. Inside 3 km you're the king."; break;
                case AircraftType.MissileTruck: role = "Shoot early and often, crank to keep them in your radar cone, and extend before they reach you."; break;
                case AircraftType.Awacs: role = "Stay back, keep the team's picture alive, and jam (Space) when they push. If you die, the datalink dies too."; break;
                default: role = "They can't see you until close. Get in, shoot, and be gone. The AWACS can see you, so hunt it first."; break;
            }
            float w = 520 * _scale;
            var style = _desc;
            style.Center = true;
            Text(R(W / 2f - w / 2f, H - 60 * _scale, w, 50 * _scale),
                $"<color=#dddddd><size={Px(12)}>{role}\n(H hides this · Tab locks the nearest target)</size></color>", style);
        }

        private static string Short(AircraftType t)
        {
            switch (t)
            {
                case AircraftType.Interceptor: return "IN";
                case AircraftType.Dogfighter: return "DF";
                case AircraftType.MissileTruck: return "MT";
                case AircraftType.Awacs: return "AW";
                default: return "ST";
            }
        }

        private bool Project(Vector3 world, out Vector2 screen)
        {
            var cam = Root.Cam;
            screen = cam.UnprojectPosition(world);
            return !cam.IsPositionBehind(world) && screen.X >= 0 && screen.X <= W && screen.Y >= 0 && screen.Y <= H;
        }
    }
}
