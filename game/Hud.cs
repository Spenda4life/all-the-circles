using System;
using AllTheCircles.Sim;
using Godot;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// HUD and menus. It teaches the systems: lock ring, missile warnings and the countermeasure cue, gun pipper, fuel and stores.
    /// </summary>
    public partial class Hud : HudCanvas
    {
        public GameRoot Root;

        private TextStyle _label, _labelCenter, _big, _small, _count, _title, _buttonText, _buttonCenter, _desc;
        private bool _showHelp = true;
        private float _scale = 1f;
        private Action _pending;

        public static readonly Color HudGreen = new Color(0.45f, 1f, 0.55f);
        public static readonly Color Warn = new Color(1f, 0.35f, 0.25f);
        public static readonly Color Amber = new Color(1f, 0.8f, 0.3f);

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
                for (int i = 0; i < 3; i++)
                    if (InputReader.Pressed((GameKey)((int)GameKey.Alpha1 + i))) Root.ChosenType = AircraftDefs.All[i].Type;
                if (InputReader.DpadStep != 0)
                {
                    int cur = 0;
                    while (AircraftDefs.All[cur].Type != Root.ChosenType) cur++;
                    Root.ChosenType = AircraftDefs.All[(cur + InputReader.DpadStep + 3) % 3].Type;
                }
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
            _count = new TextStyle { Size = Px(34), Color = HudGreen, Bold = true }.Centered();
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
                    if (!Root.MapOpen) DrawFlightHud();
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
            float cardW = (w - 20) / 3f;
            float cardH = 250 * _scale;
            for (int i = 0; i < AircraftDefs.All.Count; i++)
            {
                var def = AircraftDefs.All[i];
                var r = R(x + i * (cardW + 10), y, cardW, cardH);
                string text = $"<b>{i + 1}. {def.Name}</b>  {def.Lean}\n<size={Px(12)}>{def.Description}\n\n" +
                    $"Missiles {def.Missiles} · Countermeasures {def.Countermeasures}\n" +
                    $"Cruise {def.CruiseSpeed:0} m/s · Burner {def.BurnerSpeed:0} m/s\n" +
                    $"Turn radius {def.TurnRadius:0} m</size>";
                if (Button(r, text, _buttonText, Root.ChosenType == def.Type, padded: true)) Root.ChosenType = def.Type;
            }
            y += cardH + 10 * _scale;

            // Stat bars for the selected plane.
            var sel = AircraftDefs.Get(Root.ChosenType);
            float top = y, barX = x, barW = w / 2f - 20;
            y = DrawStat(barX, y, barW, "Missiles", sel.Missiles / Best(d => d.Missiles), $"{sel.Missiles}");
            y = DrawStat(barX, y, barW, "Fuel", sel.Fuel / Best(d => d.Fuel), $"{sel.Fuel:0} units");
            y = DrawStat(barX, y, barW, "Cruise", sel.CruiseSpeed / Best(d => d.CruiseSpeed), $"{sel.CruiseSpeed:0} m/s · {sel.CruiseBurn:0.##} fuel/s · {Clock(sel.Fuel / sel.CruiseBurn)}");
            y = DrawStat(barX, y, barW, "Burner", sel.BurnerSpeed / Best(d => d.BurnerSpeed), $"{sel.BurnerSpeed:0} m/s · {sel.BurnerBurn:0.##} fuel/s · {Clock(sel.Fuel / sel.BurnerBurn)}");
            DrawStat(barX, y, barW, "Turn radius", 1f / (sel.TurnRadius * Best(d => 1f / d.TurnRadius)), $"{sel.TurnRadius:0} m @ {sel.CornerSpeed:0} m/s (smaller is better)");

            float rx = x + w / 2f + 20, ry = top;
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
            if (Button(R(rx, ry, 300 * _scale, 50 * _scale), $"<b>LAUNCH  ({InputReader.Prompt("Enter", "Start")})</b>", _buttonCenter))
                _pending = Root.StartMatch;
            if (Button(R(rx + 310 * _scale, ry, 190 * _scale, 50 * _scale), Root.InvertStick ? "Stick: forward = dive" : "Stick: forward = climb", _buttonCenter, Root.InvertStick))
                Root.InvertStick = !Root.InvertStick;

            if (Button(R(rx, ry + 60 * _scale, 300 * _scale, 36 * _scale), Tuning.ChangedCount > 0 ? $"Dev mode (F1) · {Tuning.ChangedCount} changed" : "Dev mode (F1)", _buttonCenter))
                _pending = Root.OpenDev;

            if (Button(R(rx + 310 * _scale, ry + 60 * _scale, 190 * _scale, 36 * _scale), "<b>Flight test (new)</b>", _buttonCenter))
                _pending = Root.StartFlightTest;

            float hy = H - 120 * _scale;
            Text(R(x, hy, w, 110 * _scale),
                (InputReader.UsingPad
                    ? "<color=white>Controls</color>  Left stick: fly · RT: burner · LT: brake · A: gun · B: missile · X: countermeasure · Y: map · Back: help · Start: pause\n"
                    : "<color=white>Controls</color>  Mouse: aim · Shift: burner · S: brake · LMB: gun · RMB: missile · Space: countermeasure · Tab: map · H: help · Esc: pause\n") +
                "<color=white>The loop</color>  Missile beats boost (the burner is hot) · turn + countermeasure beats missile · boost + guns beats a slow turner",
                _desc);
        }

        private static float Best(System.Func<AircraftDef, float> stat)
        {
            float best = 0.0001f;
            foreach (var d in AircraftDefs.All) best = Mathf.Max(best, stat(d));
            return best;
        }

        private float DrawStat(float x, float y, float w, string label, float v, string value)
        {
            Text(R(x, y, 110 * _scale, 22 * _scale), $"<color=white>{label}</color>", _small);
            var bar = R(x + 110 * _scale, y + 5 * _scale, w - 380 * _scale, 12 * _scale);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(R(bar.Position.X, bar.Position.Y, bar.Size.X * Mathf.Clamp(v, 0f, 1f), bar.Size.Y), HudGreen);
            Text(R(bar.End.X + 10, y, 260 * _scale, 22 * _scale), value, _small);
            return y + 26 * _scale;
        }

        private void DrawPause()
        {
            Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.5f));
            float cx = W / 2f, cy = H / 2f;
            Text(R(cx - 200, cy - 120 * _scale, 400, 50 * _scale), "PAUSED", _big);
            if (Button(R(cx - 150 * _scale, cy - 40 * _scale, 300 * _scale, 44 * _scale), $"Resume ({InputReader.Prompt("Esc", "Start")})", _buttonCenter)) _pending = Root.Resume;
            if (Button(R(cx - 150 * _scale, cy + 14 * _scale, 300 * _scale, 44 * _scale), "Restart", _buttonCenter)) _pending = Root.StartMatch;
            if (Button(R(cx - 150 * _scale, cy + 68 * _scale, 300 * _scale, 44 * _scale), "Quit to menu", _buttonCenter)) _pending = Root.ReturnToMenu;
            if (Button(R(cx - 150 * _scale, cy + 122 * _scale, 300 * _scale, 44 * _scale), "Dev mode (F1)", _buttonCenter)) _pending = Root.OpenDev;
        }

        private void DrawOver()
        {
            var w = Root.World;
            Fill(R(0, H * 0.3f, W, 170 * _scale), new Color(0, 0, 0, 0.6f));
            string result = w.Winner < 0 ? "DRAW" : w.Winner == Root.Player.Team ? "<color=#66ff88>VICTORY</color>" : "<color=#ff6655>DEFEAT</color>";
            Text(R(0, H * 0.3f + 10, W, 60 * _scale), result, _title);
            Text(R(0, H * 0.3f + 80 * _scale, W, 30 * _scale),
                $"<color=white>{(w.Winner < 0 ? "Draw" : World.TeamName(w.Winner) + " team wins")} · {w.Time:0}s · your kills: {Root.Player.Kills}</color>", _labelCenter);
            Text(R(0, H * 0.3f + 115 * _scale, W, 30 * _scale), $"<color=#cccccc>{InputReader.Prompt("R", "Start")}: fly again · {InputReader.Prompt("Enter", "Back")}: menu</color>", _labelCenter);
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
                    $"<color=white>Spectating {(st != null ? $"{World.TeamName(st.Team)} {st.Name}" : "-")} · {InputReader.Prompt("F", "A")}: next · {InputReader.Prompt("Tab", "Y")}: map · {InputReader.Prompt("T", "X")}: speed ×{(Root.TimeScale > 1 ? 1 : 4)}</color>", _labelCenter);
                DrawContactsFor(st ?? me);
                return;
            }

            Vector3 mePos = Root.InterpPosition(me);
            Quaternion meRot = Root.InterpRotation(me);

            // Aim circle and nose marker: the classic mouse-aim pair.
            if (Project(mePos + Root.AimDirection * 2000f, out var aimPt)) Circle(aimPt, 14 * _scale, Colors.White, 2);
            Vector3 nose = mePos + meRot * Vector3.Forward * 2000f;
            bool noseOn = Project(nose, out var nosePt);
            if (noseOn)
            {
                Fill(R(nosePt.X - 12 * _scale, nosePt.Y - 1, 24 * _scale, 3), HudGreen);
                Fill(R(nosePt.X - 1, nosePt.Y - 12 * _scale, 3, 24 * _scale), HudGreen);
                float cone = H / 2f * Mathf.Tan(Mathf.DegToRad(SimConfig.LockHalfAngle)) / Mathf.Tan(Mathf.DegToRad(Root.Cam.Fov / 2f));
                DrawArc(nosePt, cone, 0f, Mathf.Tau, 96, new Color(HudGreen, 0.12f), 2f, true);
                if (w.Time < Root.HitMarkerUntil) Circle(nosePt, 20 * _scale, Colors.White, 3);
            }

            DrawContactsFor(me);
            DrawLockRing(w, me, noseOn ? nosePt : new Vector2(W, H) / 2f);
            DrawGunPipper(w, me);
            DrawFlightData(me);
            DrawStores(me);
            DrawScope(w, me);
            DrawWarnings(me);
            if (w.Time < Root.ToastUntil) Text(R(0, H * 0.62f, W, 40 * _scale), Root.Toast, _big.With(Root.ToastColor));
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
                bool locked = viewer.LockTargetId == a.Id;
                bool onScreen = Project(p, out var sp);
                Color col = Visuals.TeamColor(a.Team);

                if (onScreen)
                {
                    string tag = friendly ? a.Name : $"{a.Def.Name} {dist / 1000f:0.0}km{(a.Engine == EngineState.Burner ? " BURNER" : "")}";
                    float s = 14 * _scale;
                    if (friendly) Diamond(sp, 7 * _scale, col);
                    else if (dist > SimConfig.VisualRange) Box(R(sp.X - s, sp.Y - s, s * 2, s * 2), col, 1); // closer, the jet itself is visible
                    Text(R(sp.X + 18 * _scale, sp.Y - 8 * _scale, 260 * _scale, 20 * _scale), locked ? $"<b>{tag}</b>" : tag, _small.With(col));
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

        /// <summary>Closes in on the target as the lock builds. Under it: what's stopping the shot.</summary>
        private void DrawLockRing(World w, Aircraft me, Vector2 nosePt)
        {
            bool denied = w.Time < Root.DeniedUntil;
            string block = w.ShotBlocker(me);
            var t = w.Get(me.LockTargetId);
            if (t == null || !t.Alive || !Project(Root.InterpPosition(t), out var p))
            {
                // Nothing to draw the ring on, but a refused shot still needs its reason.
                if (denied && block != null) Text(R(nosePt.X - 200 * _scale, nosePt.Y + 30 * _scale, 400 * _scale, 36 * _scale), block, _big.With(Warn));
                return;
            }
            bool full = me.LockProgress >= 1f;
            float r = Mathf.Lerp(90f, 22f, me.LockProgress) * _scale;
            Color c = full && block == null ? Warn : Amber;
            if (full) Circle(p, r, c, 4);
            else for (int i = 0; i < 8; i++) DrawArc(p, r, i * Mathf.Tau / 8f, (i + 0.6f) * Mathf.Tau / 8f, 6, c, 2f, true);
            float q = World.HotQuality(World.ShotQuality(me, t), t);
            string odds = q >= 0.6f ? "GOOD SHOT" : q >= 0.35f ? "FAIR SHOT" : "POOR SHOT";
            float above = me.Position.Y - t.Position.Y;
            if (above > SimConfig.ShotFullHeight * 0.25f) odds += " · HEIGHT +";
            else if (above < -SimConfig.ShotFullHeight * 0.25f) odds += " · BELOW -";
            Color oddsColor = q >= 0.6f ? HudGreen : q >= 0.35f ? Amber : Warn;
            if (block == null || block == "LOCKING")
                Text(R(p.X - 200 * _scale, p.Y + r + 34 * _scale, 400 * _scale, 24 * _scale), odds, _labelCenter.With(oddsColor));
            string text = block == null ? "SHOOT" : block == "LOCKING" ? $"LOCKING {me.LockProgress * 100:0}%" : block;
            Text(R(p.X - 200 * _scale, p.Y + r + 6, 400 * _scale, 36 * _scale), text, denied ? _big.With(Warn) : _labelCenter.With(c));
        }

        private void DrawGunPipper(World w, Aircraft me)
        {
            Aircraft t = null;
            float best = 1500f;
            foreach (var id in me.KnownContacts)
            {
                var a = w.Get(id);
                if (a == null || !a.Alive) continue;
                float d = SVec3.Distance(me.Position, a.Position);
                if (d > best || SimMath.Angle(me.Forward, a.Position - me.Position) > Mathf.DegToRad(40f)) continue;
                best = d;
                t = a;
            }
            if (t == null) return;
            var lead = SimMath.LeadPoint(me.Position, me.Velocity, t, WeaponDefs.Gun.MuzzleSpeed);
            // The pipper shows where the target will be; put the nose there and fire.
            Vector3 offset = (lead - t.Position).G();
            if (Project(Root.InterpPosition(t) + offset, out var pp))
            {
                bool on = SimMath.Angle(me.Forward, lead - me.Position) < Mathf.DegToRad(3f);
                Color c = me.GunOverheated ? Colors.Gray : on ? HudGreen : Amber;
                Circle(pp, 9 * _scale, c, 2);
                Fill(R(pp.X - 1, pp.Y - 1, 3, 3), c);
            }
        }

        private void DrawFlightData(Aircraft me)
        {
            float x = 20 * _scale, y = H - 154 * _scale;
            Fill(R(x - 8, y - 6, 290 * _scale, 150 * _scale), new Color(0, 0, 0, 0.35f));
            string speedCol = me.Speed < me.Def.StallSpeed * 1.15f ? "#ff6655" : Mathf.Abs(me.Speed - me.Def.CornerSpeed) < 25 ? "#ffffff" : "#77ff88";
            Line(ref y, x, $"SPD <color={speedCol}>{me.Speed:000}</color> m/s   corner {me.Def.CornerSpeed:0}");
            Line(ref y, x, $"ALT {me.Altitude:00000} m   G {me.LoadFactor:0.0}");
            Line(ref y, x, me.Engine == EngineState.Burner ? "ENGINE <color=#ffcc4d>BURNER</color>" : me.Engine == EngineState.Brake ? "ENGINE BRAKE" : "ENGINE CRUISE");
            Text(R(x, y, 60 * _scale, 20 * _scale), "HULL", _label);
            float hull = me.Health / me.Def.Health;
            Bar(R(x + 60 * _scale, y + 6 * _scale, 200 * _scale, 10 * _scale), hull, hull < 0.35f ? Warn : HudGreen);
        }

        private void DrawStores(Aircraft me)
        {
            float bw = 440 * _scale, x = (W - bw) / 2f, y = H - 135 * _scale, col = bw / 3f;
            Fill(R(x, y, bw, 127 * _scale), new Color(0, 0, 0, 0.35f));

            void Count(int i, int n, string label, Color c)
            {
                Text(R(x + i * col, y + 4 * _scale, col, 42 * _scale), n.ToString(), _count.With(c));
                Text(R(x + i * col, y + 46 * _scale, col, 18 * _scale), label, _small.With(c).Centered());
            }
            Count(0, me.Missiles, "MISSILES", me.Missiles <= 0 ? Warn : HudGreen);
            Count(1, me.Countermeasures, "COUNTERMEASURES", me.Countermeasures <= 0 ? Warn : me.Countermeasures <= 2 ? Amber : HudGreen);
            Color gun = me.GunOverheated ? Warn : me.GunHeat > 0.7f ? Amber : HudGreen;
            Text(R(x + 2 * col, y + 4 * _scale, col, 42 * _scale), me.GunOverheated ? "OVERHEAT" : "GUN", _labelCenter.With(gun));
            Bar(R(x + 2 * col + 16 * _scale, y + 48 * _scale, col - 32 * _scale, 12 * _scale), me.GunHeat, gun);

            float ff = me.FuelFraction;
            var fuel = R(x + 10 * _scale, y + 72 * _scale, bw - 20 * _scale, 22 * _scale);
            Bar(fuel, ff, ff < SimConfig.BingoFraction ? Amber : HudGreen);
            Fill(R(fuel.Position.X + fuel.Size.X * SimConfig.BingoFraction - 1, fuel.Position.Y, 2, fuel.Size.Y), Colors.White);
            Text(R(x, y + 98 * _scale, bw, 22 * _scale),
                $"FUEL {ff * 100:0}%   {Clock(me.Fuel / me.Def.CruiseBurn)} cruise   {Clock(me.Fuel / me.Def.BurnerBurn)} burner", _labelCenter);
        }

        private void Line(ref float y, float x, string text)
        {
            Text(R(x, y, 420 * _scale, 22 * _scale), text, _label);
            y += 22 * _scale;
        }

        /// <summary>Own radar cone, nose up. Filled = we see it ourselves, outline = a teammate does.</summary>
        private void DrawScope(World w, Aircraft me)
        {
            float sw = 310 * _scale, sh = 318 * _scale, radius = 142 * _scale;
            var rect = R(W - sw - 20 * _scale, H - sh - 20 * _scale, sw, sh);
            var line = new Color(0.4f, 1f, 0.5f, 0.4f);
            Fill(rect, new Color(0, 0.08f, 0, 0.5f));
            Box(rect, new Color(0.4f, 1f, 0.5f, 0.6f), 1);
            var apex = new Vector2(rect.GetCenter().X, rect.Position.Y + 22 * _scale + radius);
            float from = Mathf.DegToRad(-90f - SimConfig.RadarHalfAngle), to = Mathf.DegToRad(-90f + SimConfig.RadarHalfAngle);
            for (int i = 1; i <= 3; i++) DrawArc(apex, radius * i / 3f, from, to, 32, line, 1f, true);
            DrawArc(apex, radius, 0f, Mathf.Tau, 64, new Color(line, 0.2f), 1f, true); // behind us only missiles show
            DrawLine(apex, apex + Vector2.FromAngle(from) * radius, line, 1f);
            DrawLine(apex, apex + Vector2.FromAngle(to) * radius, line, 1f);
            Text(R(rect.Position.X + 6 * _scale, rect.Position.Y + 3 * _scale, sw, 18 * _scale), $"RADAR {SimConfig.RadarRange / 1000f:0} km", _small);

            foreach (var id in me.KnownContacts)
            {
                var a = w.Get(id);
                if (a == null || !a.Alive) continue;
                var rel = SimMath.Flat(a.Position - me.Position);
                Relative(me, rel, out var fwd, out var right);
                if (rel.Length() > SimConfig.RadarRange || Mathf.Abs(Mathf.Atan2(right, fwd)) > Mathf.DegToRad(SimConfig.RadarHalfAngle)) continue;
                var p = apex + new Vector2(right, -fwd) / SimConfig.RadarRange * radius;
                float s = 3 * _scale;
                var dot = R(p.X - s, p.Y - s, s * 2, s * 2);
                Color c = Visuals.TeamColor(a.Team);
                if (me.OwnContacts.Contains(id)) Fill(dot, c);
                else Box(dot, c, 1);
                if (id == me.LockTargetId) Box(dot.Grow(3 * _scale), Colors.White, 1);
                string alt = ((a.Position.Y - me.Position.Y) / 1000f).ToString("+0;-0;0");
                Text(R(p.X + 8 * _scale, p.Y - 8 * _scale, 40 * _scale, 16 * _scale), alt, _small.With(c));
            }

            // Every missile in the air, all round: a dash pointing where it flies. Ones homing on us flash, with a line to us.
            foreach (var m in w.Missiles)
            {
                if (!m.Alive || (m.Team != me.Team && !m.Detected)) continue; // an unseen shot stays unseen
                bool onMe = m.Tracking && m.TargetId == me.Id;
                Relative(me, SimMath.Flat(m.Position - me.Position), out var mf, out var mr);
                var off = new Vector2(mr, -mf) / SimConfig.RadarRange * radius;
                if (off.Length() > radius)
                {
                    if (!onMe) continue;
                    off = off.Normalized() * radius; // too far to plot, but you need to know
                }
                Relative(me, SimMath.Flat(m.Direction), out var df, out var dr);
                var dir = new Vector2(dr, -df);
                dir = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector2.Up;
                Color c = onMe ? Warn : m.Team == me.Team ? Colors.White : Amber;
                if (!m.Tracking) c = new Color(c, 0.35f);
                var at = apex + off;
                if (onMe)
                {
                    DrawLine(apex, at, new Color(Warn, 0.35f), 1f);
                    if (Mathf.PosMod(Now, 0.3f) < 0.2f) Circle(at, 7 * _scale, Warn, 2f);
                }
                DrawLine(at - dir * 5 * _scale, at + dir * 5 * _scale, c, 2.5f * _scale, true);
            }
        }

        /// <summary>What to do about the incoming missile right now.</summary>
        private static string CmCue(Aircraft me, out bool good)
        {
            good = false;
            float t = me.ThreatTime;
            float shake = World.ShakeNeeded(me.Threat, me) - me.Threat.Shake;
            if (shake < t * 0.8f && me.Engine != EngineState.Burner && t <= SimConfig.ShakeWindow + 1.5f)
            {
                good = me.BreakingHard;
                return good ? $"HOLD THE TURN  {shake:0.0}s" : "TURN HARD: NO COUNTERMEASURE NEEDED";
            }
            if (me.Countermeasures <= 0) return "NO COUNTERMEASURES: OUT-TURN IT";
            if (me.Engine == EngineState.Burner) return "BURNER OFF";
            if (t > SimConfig.CmWindow + 2f) return "GET READY TO BREAK";
            if (!me.BreakingHard) return "TURN HARDER";
            if (t > SimConfig.CmWindow) return $"HOLD THE TURN  {t - SimConfig.CmWindow:0.0}s";
            if (me.CmCooldown > 0f) return "WAIT";
            good = true;
            return $"{InputReader.Prompt("SPACE", "X")}: COUNTERMEASURE NOW";
        }

        private void DrawWarnings(Aircraft me)
        {
            float merge = Root.NearestKnownRange();
            if (merge <= SimConfig.MergeRange)
                Text(R(0, 38 * _scale, W, 26 * _scale), $"MERGE {merge / 1000f:0.0} km", _labelCenter.With(Amber));

            bool flash = Mathf.PosMod(Now, 0.5f) < 0.3f;
            float cy = 80 * _scale;
            if (me.Threat != null)
            {
                float t = me.ThreatTime;
                if (flash)
                    Text(R(0, cy, W, 40 * _scale), $"MISSILE {ClockHour(me, me.ThreatDirection)} O'CLOCK{(t < 99f ? $"  {t:0.0}s" : "")}", _big.With(Warn));
                Chevron(me.ThreatDirection, Warn, 26 * _scale);
                // One bar per missile homing on us, most urgent on top. The tick is where a countermeasure starts to work.
                const int maxBars = 6;
                float barY = cy + 46 * _scale;
                for (int i = 0; i < Mathf.Min(me.Threats.Count, maxBars); i++)
                {
                    var m = me.Threats[i];
                    if (Project(m.Position.G(), out var mp)) Diamond(mp, 9 * _scale, Warn);
                    float mt = m.TimeToImpact(me);
                    bool inWindow = mt <= SimConfig.CmWindow;
                    var bar = R((W - 300 * _scale) / 2f, barY, 300 * _scale, 10 * _scale);
                    Bar(bar, mt / 8f, inWindow ? Warn : Amber);
                    Fill(R(bar.Position.X + bar.Size.X * Mathf.Min(1f, SimConfig.CmWindow / 8f) - 1, bar.Position.Y - 3, 2, bar.Size.Y + 6), Colors.White);
                    var from = SimMath.SafeNormalize(m.Position - me.Position, SimMath.Forward);
                    Text(R(bar.Position.X - 70 * _scale, barY - 5 * _scale, 64 * _scale, 20 * _scale), $"{ClockHour(me, from)} o'clock", _small.With(inWindow ? Warn : Amber));
                    Text(R(bar.End.X + 8 * _scale, barY - 5 * _scale, 60 * _scale, 20 * _scale), mt < 99f ? $"{mt:0.0}s" : "-", _small.With(inWindow ? Warn : Amber));
                    float need = World.ShakeNeeded(m, me);
                    if (m.Shake > 0f && need < 100f) // how close the turn is to shaking it
                        Fill(R(bar.Position.X, bar.End.Y + 1, bar.Size.X * Mathf.Min(1f, m.Shake / need), 3 * _scale), HudGreen);
                    barY += 20 * _scale;
                }
                if (me.Threats.Count > maxBars)
                {
                    Text(R(0, barY - 4 * _scale, W, 20 * _scale), $"+{me.Threats.Count - maxBars} more", _labelCenter.With(Warn));
                    barY += 20 * _scale;
                }
                string cue = CmCue(me, out bool good);
                Text(R(0, barY, W, 40 * _scale), cue, _big.With(good ? HudGreen : Amber));
                cy = barY + 44 * _scale;
            }
            if (me.LockedOnMe > 0.02f)
            {
                bool full = me.LockedOnMe >= 1f;
                Color c = full ? Warn : Amber;
                string text = full ? "LOCKED" : $"BEING LOCKED {me.LockedOnMe * 100:0}%";
                text += $"  {ClockHour(me, me.LockedFrom)} O'CLOCK";
                if (me.Engine == EngineState.Burner) text += " · YOUR BURNER SPEEDS IT UP";
                Text(R(0, cy, W, 26 * _scale), text, _labelCenter.With(c));
                Chevron(me.LockedFrom, c, 16 * _scale);
                cy += 30 * _scale;
            }
            if (me.Fuel <= 0f)
            {
                Text(R(0, cy, W, 40 * _scale), "FLAMEOUT: GLIDE", _big.With(Warn));
                cy += 44 * _scale;
            }
            else if (me.FuelFraction < SimConfig.BingoFraction)
            {
                if (flash) Text(R(0, cy, W, 40 * _scale), "BINGO FUEL", _big.With(Amber));
                cy += 44 * _scale;
            }
            float vy = me.Velocity.Y;
            if (me.Altitude < 1200f && vy < 0 || (vy < -1f && me.Altitude / -vy < 6f))
            {
                Text(R(0, cy, W, 40 * _scale), "PULL UP", _big.With(Warn));
                cy += 44 * _scale;
            }
            if (me.Speed < me.Def.StallSpeed * 1.1f)
            {
                Text(R(0, cy, W, 40 * _scale), "STALL: nose down", _big.With(Amber));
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
                case AircraftType.Interceptor: role = "Burn in on slow jets and gun them. Stay off the burner when locked."; break;
                case AircraftType.Fighter: role = "Break missiles, then out-turn them up close. Watch your speed."; break;
                default: role = "Shoot anyone on the burner. Stay beyond 1 km."; break;
            }
            float w = 520 * _scale;
            var style = _desc;
            style.Center = true;
            Text(R(W / 2f - w / 2f, H - 200 * _scale, w, 50 * _scale),
                $"<color=#dddddd><size={Px(12)}>{role}\n({InputReader.Prompt("H", "Back")} hides this · {InputReader.Prompt("Tab", "Y")}: map)</size></color>", style);
        }

        private static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

        /// <summary>Flat offset split into ahead and right of the nose.</summary>
        private static void Relative(Aircraft me, SVec3 rel, out float fwd, out float right)
        {
            var f = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            fwd = SVec3.Dot(rel, f);
            right = rel.X * f.Z - rel.Z * f.X;
        }

        private static int ClockHour(Aircraft me, SVec3 rel)
        {
            Relative(me, rel, out var f, out var r);
            int h = Mathf.PosMod(Mathf.RoundToInt(Mathf.Atan2(r, f) / (Mathf.Pi / 6f)), 12);
            return h == 0 ? 12 : h;
        }

        private Vector2 ScreenDir(SVec3 dir)
        {
            Vector3 v = Root.Cam.GlobalTransform.Basis.Inverse() * dir.G();
            var d = new Vector2(v.X, -v.Y);
            return d.Length() > 0.05f ? d.Normalized() : new Vector2(0, v.Z > 0 ? 1 : -1);
        }

        private void Chevron(SVec3 dir, Color c, float size)
        {
            var d = ScreenDir(dir);
            var n = new Vector2(-d.Y, d.X);
            var tip = new Vector2(W / 2f, H / 2f) + d * (H * 0.30f);
            DrawPolyline(new[] { tip - d * size + n * size, tip, tip - d * size - n * size }, c, 4f, true);
        }

        private void Bar(Rect2 r, float v, Color c)
        {
            Fill(r, new Color(1, 1, 1, 0.15f));
            Fill(R(r.Position.X, r.Position.Y, r.Size.X * Mathf.Clamp(v, 0f, 1f), r.Size.Y), c);
        }

        private bool Project(Vector3 world, out Vector2 screen)
        {
            var cam = Root.Cam;
            screen = cam.UnprojectPosition(world);
            return !cam.IsPositionBehind(world) && screen.X >= 0 && screen.X <= W && screen.Y >= 0 && screen.Y <= H;
        }
    }
}
