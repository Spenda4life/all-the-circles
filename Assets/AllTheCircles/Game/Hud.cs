using System.Collections.Generic;
using AllTheCircles.Sim;
using UnityEngine;
using SVec3 = System.Numerics.Vector3;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Immediate-mode HUD and menus. Placeholder UI with zero dependencies (no UGUI, no TextMeshPro).
    /// It teaches the systems: lock state, RWR, notch cue, IR tone, gun pipper, energy.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public GameRoot Root;

        private Texture2D _white;
        private GUIStyle _label, _labelCenter, _big, _small, _box, _title, _button, _desc;
        private bool _showHelp = true;
        private float _scale = 1f;

        private static readonly Color HudGreen = new Color(0.45f, 1f, 0.55f);
        private static readonly Color Warn = new Color(1f, 0.35f, 0.25f);
        private static readonly Color Amber = new Color(1f, 0.8f, 0.3f);

        private void Awake()
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }

        // Key handling lives here, not in OnGUI (which runs several times per frame).
        private void Update()
        {
            if (Root == null) return;
            if (Root.Phase == Phase.Menu)
            {
                for (int i = 0; i < 5; i++)
                    if (InputReader.Pressed((GameKey)((int)GameKey.Alpha1 + i))) Root.ChosenType = AircraftDefs.All[i].Type;
                if (InputReader.Pressed(GameKey.Enter)) Root.StartMatch();
            }
            else if (InputReader.Pressed(GameKey.H)) _showHelp = !_showHelp;
        }

        private void EnsureStyles()
        {
            _scale = Mathf.Max(1f, Screen.height / 1080f);
            if (_label != null && Mathf.Approximately(_label.fontSize, Mathf.RoundToInt(15 * _scale))) return;
            int fs = Mathf.RoundToInt(15 * _scale);
            _label = new GUIStyle(GUI.skin.label) { fontSize = fs, fontStyle = FontStyle.Bold, richText = true };
            _label.normal.textColor = HudGreen;
            _labelCenter = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter };
            _small = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(12 * _scale), fontStyle = FontStyle.Normal };
            _big = new GUIStyle(_labelCenter) { fontSize = Mathf.RoundToInt(30 * _scale) };
            _title = new GUIStyle(_labelCenter) { fontSize = Mathf.RoundToInt(44 * _scale) };
            _title.normal.textColor = Color.white;
            _box = new GUIStyle(GUI.skin.box);
            _button = new GUIStyle(GUI.skin.button) { fontSize = fs, wordWrap = true, richText = true, alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 8, 8) };
            _desc = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(14 * _scale), wordWrap = true, richText = true };
            _desc.normal.textColor = Color.white;
        }

        private void OnGUI()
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

        // ------------------------------------------------------------------ menu

        private void DrawMenu()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.45f));
            float w = Mathf.Min(1100 * _scale, Screen.width - 40);
            float x = (Screen.width - w) / 2f;
            float y = 30 * _scale;
            GUI.Label(new Rect(x, y, w, 60 * _scale), "ALL THE CIRCLES", _title);
            y += 60 * _scale;
            GUI.Label(new Rect(x, y, w, 24 * _scale), "<color=#cccccc>codename · arcade BFM sandbox · you + bots</color>", _labelCenter);
            y += 40 * _scale;

            GUI.Label(new Rect(x, y, w, 24 * _scale), "<color=white>Pick your aircraft</color>", _label);
            y += 28 * _scale;
            float cardW = (w - 4 * 10) / 5f;
            float cardH = 250 * _scale;
            for (int i = 0; i < AircraftDefs.All.Count; i++)
            {
                var def = AircraftDefs.All[i];
                var r = new Rect(x + i * (cardW + 10), y, cardW, cardH);
                bool selected = Root.ChosenType == def.Type;
                var prev = GUI.backgroundColor;
                GUI.backgroundColor = selected ? new Color(0.5f, 0.9f, 0.6f) : Color.white;
                string text = $"<b>{i + 1}. {def.Name}</b>\n<size={Mathf.RoundToInt(12 * _scale)}><i>{def.Role} · {def.Analogue}</i>\n\n{def.Description}</size>";
                if (GUI.Button(r, text, _button)) Root.ChosenType = def.Type;
                GUI.backgroundColor = prev;
            }
            y += cardH + 10 * _scale;

            // Stat bars for the selected plane.
            var sel = AircraftDefs.Get(Root.ChosenType);
            float barX = x, barW = w / 2f - 20;
            y = DrawStat(barX, y, barW, "Top speed", sel.MaxSpeed / 360f, $"{sel.MaxSpeed:0} m/s");
            y = DrawStat(barX, y, barW, "Turn rate", sel.MaxTurnRate / 22f, $"{sel.MaxTurnRate:0}°/s @ {sel.CornerSpeed:0} m/s");
            y = DrawStat(barX, y, barW, "Radar", sel.RadarRange / 30000f, sel.RadarHalfAngle >= 180 ? $"{sel.RadarRange / 1000:0} km, 360°" : $"{sel.RadarRange / 1000:0} km");
            y = DrawStat(barX, y, barW, "Stealth", 1f - Mathf.Clamp01(sel.Signature / 2f), $"signature ×{sel.Signature:0.##}");
            GUI.Label(new Rect(barX, y, barW, 24 * _scale), $"<color=white>Loadout:</color> {sel.RadarMissiles} radar · {sel.IrMissiles} IR · {sel.GunRounds} rounds · {sel.Flares} flares · {sel.Chaff} chaff", _small);

            float rx = x + w / 2f + 20, ry = y - 4 * 26 * _scale;
            GUI.Label(new Rect(rx, ry, w / 2f, 24 * _scale), "<color=white>Match size</color>", _label);
            ry += 28 * _scale;
            for (int n = 1; n <= 4; n++)
            {
                var r = new Rect(rx + (n - 1) * 80 * _scale, ry, 72 * _scale, 32 * _scale);
                var prev = GUI.backgroundColor;
                GUI.backgroundColor = Root.TeamSize == n ? new Color(0.5f, 0.9f, 0.6f) : Color.white;
                if (GUI.Button(r, $"{n}v{n}")) Root.TeamSize = n;
                GUI.backgroundColor = prev;
            }
            ry += 44 * _scale;
            GUI.Label(new Rect(rx, ry, 200 * _scale, 24 * _scale), $"<color=white>Mouse sensitivity {Root.MouseSensitivity:0.0}</color>", _small);
            Root.MouseSensitivity = GUI.HorizontalSlider(new Rect(rx + 200 * _scale, ry + 6, 200 * _scale, 20), Root.MouseSensitivity, 0.2f, 3f);
            ry += 34 * _scale;
            if (GUI.Button(new Rect(rx, ry, 300 * _scale, 50 * _scale), "<b>  LAUNCH  (Enter)</b>", _button))
                Root.StartMatch();

            float hy = Screen.height - 120 * _scale;
            GUI.Label(new Rect(x, hy, w, 110 * _scale),
                "<color=white>Controls</color>  Mouse: aim (the plane flies toward the circle) · W/S or wheel: throttle · A/D: roll · LMB: gun · RMB: fire missile · Q: switch missile · Tab: cycle target · F: flare · C: chaff · Space: jam (AWACS) · H: help · Esc: pause\n" +
                "<color=white>The loop</color>  Range beats turn (Truck > Dogfighter) · turn beats speed (Dogfighter > Interceptor) · speed beats range (Interceptor > Truck) · stealth beats radar · the AWACS beats stealth and multiplies the team.",
                _desc);
        }

        private float DrawStat(float x, float y, float w, string label, float v, string value)
        {
            GUI.Label(new Rect(x, y, 110 * _scale, 22 * _scale), $"<color=white>{label}</color>", _small);
            var bar = new Rect(x + 110 * _scale, y + 5 * _scale, w - 280 * _scale, 12 * _scale);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(v), bar.height), HudGreen);
            GUI.Label(new Rect(bar.xMax + 10, y, 170 * _scale, 22 * _scale), value, _small);
            return y + 26 * _scale;
        }

        private void DrawPause()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.5f));
            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            GUI.Label(new Rect(cx - 200, cy - 120 * _scale, 400, 50 * _scale), "PAUSED", _big);
            if (GUI.Button(new Rect(cx - 150 * _scale, cy - 40 * _scale, 300 * _scale, 44 * _scale), "Resume (Esc)", _button)) { Root.Phase = Phase.Playing; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (GUI.Button(new Rect(cx - 150 * _scale, cy + 14 * _scale, 300 * _scale, 44 * _scale), "Restart", _button)) Root.StartMatch();
            if (GUI.Button(new Rect(cx - 150 * _scale, cy + 68 * _scale, 300 * _scale, 44 * _scale), "Quit to menu", _button)) Root.ReturnToMenu();
        }

        private void DrawOver()
        {
            var w = Root.World;
            Fill(new Rect(0, Screen.height * 0.3f, Screen.width, 170 * _scale), new Color(0, 0, 0, 0.6f));
            string result = w.Winner < 0 ? "DRAW" : w.Winner == Root.Player.Team ? "<color=#66ff88>VICTORY</color>" : "<color=#ff6655>DEFEAT</color>";
            GUI.Label(new Rect(0, Screen.height * 0.3f + 10, Screen.width, 60 * _scale), result, _title);
            GUI.Label(new Rect(0, Screen.height * 0.3f + 80 * _scale, Screen.width, 30 * _scale),
                $"<color=white>{(w.Winner < 0 ? "Draw" : World.TeamName(w.Winner) + " team wins")} · {w.Time:0}s · your kills: {Root.Player.Kills}</color>", _labelCenter);
            GUI.Label(new Rect(0, Screen.height * 0.3f + 115 * _scale, Screen.width, 30 * _scale), "<color=#cccccc>R: fly again · Enter: menu</color>", _labelCenter);
        }

        // ------------------------------------------------------------------ flight HUD

        private void DrawFlightHud()
        {
            var w = Root.World;
            var me = Root.Player;
            var cam = Root.Cam;

            DrawTeamStatus(w);
            DrawFeed();

            if (!me.Alive)
            {
                var st = Root.SpectateTarget;
                GUI.Label(new Rect(0, Screen.height - 90 * _scale, Screen.width, 30 * _scale),
                    $"<color=#ff8866>Shot down: {me.DeathCause}</color>", _labelCenter);
                GUI.Label(new Rect(0, Screen.height - 60 * _scale, Screen.width, 30 * _scale),
                    $"<color=white>Spectating {(st != null ? $"{World.TeamName(st.Team)} {st.Name}" : "-")} · Tab: next · T: speed ×{(Root.TimeScale > 1 ? 1 : 4)}</color>", _labelCenter);
                DrawContactsFor(st ?? me, cam);
                return;
            }

            Vector3 mePos = Root.InterpPosition(me);
            Quaternion meRot = Root.InterpRotation(me);

            // Aim circle and nose marker: the classic mouse-aim pair.
            if (Project(cam, mePos + Root.AimDirection * 2000f, out var aimPt)) Circle(aimPt, 14 * _scale, Color.white, 2);
            Vector3 nose = mePos + meRot * Vector3.forward * 2000f;
            if (Project(cam, nose, out var nosePt))
            {
                Fill(new Rect(nosePt.x - 12 * _scale, nosePt.y - 1, 24 * _scale, 3), HudGreen);
                Fill(new Rect(nosePt.x - 1, nosePt.y - 12 * _scale, 3, 24 * _scale), HudGreen);
            }

            DrawContactsFor(me, cam);
            DrawGunPipper(w, me, cam);
            DrawFlightData(w, me);
            DrawRwr(w, me);
            DrawScope(w, me);
            DrawWarnings(w, me);
            if (_showHelp) DrawHelp(me);
        }

        private void DrawContactsFor(Aircraft viewer, Camera cam)
        {
            var w = Root.World;
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == viewer) continue;
                bool friendly = a.Team == viewer.Team;
                bool known = friendly || viewer.KnownContacts.Contains(a.Id);
                if (!known) continue;
                Vector3 p = Root.InterpPosition(a);
                float dist = Vector3.Distance(p, Root.InterpPosition(viewer));
                bool locked = viewer.LockedTargetId == a.Id;
                bool onScreen = Project(cam, p, out var sp);
                Color col = Visuals.TeamColor(a.Team);
                string tag = friendly ? a.Name : $"{a.Def.Name}  {dist / 1000f:0.0}km";

                if (onScreen)
                {
                    float s = (locked ? 22 : 14) * _scale;
                    if (friendly) Diamond(sp, 7 * _scale, col);
                    else
                    {
                        Box(new Rect(sp.x - s, sp.y - s, s * 2, s * 2), col, locked ? 3 : 1);
                        bool own = viewer.OwnContacts.Contains(a.Id);
                        if (!own) tag += " <size=10>(DL)</size>"; // seen only via datalink
                    }
                    var style = new GUIStyle(_small);
                    style.normal.textColor = col;
                    GUI.Label(new Rect(sp.x + 18 * _scale, sp.y - 8 * _scale, 260 * _scale, 20 * _scale), (locked ? "LOCK " : "") + tag, style);
                }
                else if (!friendly)
                {
                    // Edge arrow toward off-screen enemies.
                    Vector3 local = cam.transform.InverseTransformPoint(p);
                    Vector2 dir = new Vector2(local.x, -local.y).normalized;
                    var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
                    float r = Mathf.Min(Screen.width, Screen.height) * 0.42f;
                    var ep = center + dir * r;
                    var style = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter };
                    style.normal.textColor = col;
                    Diamond(ep, (locked ? 9 : 6) * _scale, col);
                    GUI.Label(new Rect(ep.x - 60, ep.y + 8 * _scale, 120, 20 * _scale), $"{a.Def.Name} {dist / 1000f:0.0}", style);
                }
            }
        }

        private void DrawGunPipper(World w, Aircraft me, Camera cam)
        {
            var t = w.Get(me.LockedTargetId);
            if (t == null || !t.Alive || me.GunRounds <= 0) return;
            float d = SVec3.Distance(me.Position, t.Position);
            if (d > 1500f) return;
            var lead = SimMath.LeadPoint(me.Position, me.Velocity, t, WeaponDefs.Gun.MuzzleSpeed);
            // The pipper shows where the target will be; put the nose there and fire.
            Vector3 offset = (lead - t.Position).U();
            if (Project(cam, Root.InterpPosition(t) + offset, out var pp))
            {
                Circle(pp, 9 * _scale, Amber, 2);
                Fill(new Rect(pp.x - 1, pp.y - 1, 3, 3), Amber);
            }
        }

        private void DrawFlightData(World w, Aircraft me)
        {
            float x = 20 * _scale, y = Screen.height - 230 * _scale;
            Fill(new Rect(x - 8, y - 6, 290 * _scale, 220 * _scale), new Color(0, 0, 0, 0.35f));
            float kts = me.Speed * 1.944f;
            string speedCol = me.Speed < me.Def.StallSpeed * 1.15f ? "#ff6655" : Mathf.Abs(me.Speed - me.Def.CornerSpeed) < 25 ? "#ffffff" : "#77ff88";
            Line(ref y, x, $"SPD <color={speedCol}>{me.Speed:000}</color> m/s  ({kts:000} kt)   corner {me.Def.CornerSpeed:0}");
            Line(ref y, x, $"ALT {me.Altitude:00000} m");
            Line(ref y, x, $"THR {me.Throttle * 100:000}%   G {me.LoadFactor:0.0}");
            // Energy bar: energy height relative to a reference (full speed at 10 km).
            float eRef = 10000f + me.Def.MaxSpeed * me.Def.MaxSpeed / (2f * SimMath.G);
            GUI.Label(new Rect(x, y, 60 * _scale, 20 * _scale), "NRG", _label);
            var bar = new Rect(x + 50 * _scale, y + 5 * _scale, 200 * _scale, 10 * _scale);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(me.EnergyHeight / eRef), bar.height), HudGreen);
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
            GUI.Label(new Rect(x, y, 420 * _scale, 22 * _scale), text, _label);
            y += 22 * _scale;
        }

        /// <summary>Radar warning receiver: who is locking us, and where the missile is.</summary>
        private void DrawRwr(World w, Aircraft me)
        {
            float size = 150 * _scale;
            var c = new Vector2(Screen.width - size / 2f - 20 * _scale, size / 2f + 60 * _scale);
            Circle(c, size / 2f, new Color(0.4f, 1f, 0.5f, 0.6f), 1);
            Circle(c, 3, HudGreen, 2);
            GUI.Label(new Rect(c.x - size / 2f, c.y - size / 2f - 22 * _scale, size, 20 * _scale), "RWR", _labelCenter);

            foreach (var id in me.LockedBy)
            {
                var a = w.Get(id);
                if (a == null) continue;
                var p = RwrPoint(me, a.Position, c, size * 0.42f);
                var st = new GUIStyle(_labelCenter); st.normal.textColor = Amber;
                GUI.Label(new Rect(p.x - 30, p.y - 10, 60, 20), Short(a.Type), st);
            }
            if (me.MissileWarning)
            {
                bool flash = Mathf.Repeat(Time.unscaledTime, 0.4f) < 0.25f;
                var p = RwrPoint(me, me.Position + me.MissileWarningDirection * 1000f, c, size * 0.3f);
                if (flash) { var st = new GUIStyle(_big); st.normal.textColor = Warn; GUI.Label(new Rect(p.x - 30, p.y - 20, 60, 40), "M", st); }
            }
        }

        private static Vector2 RwrPoint(Aircraft me, SVec3 worldPos, Vector2 center, float radius)
        {
            var rel = SimMath.Flat(worldPos - me.Position);
            var fwd = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            var right = new SVec3(fwd.Z, 0, -fwd.X);
            float fx = SVec3.Dot(rel, right), fz = SVec3.Dot(rel, fwd);
            var dir = new Vector2(fx, -fz).normalized;
            return center + dir * radius;
        }

        /// <summary>Heading-up top-down scope of everything the team knows about, 40 km across.</summary>
        private void DrawScope(World w, Aircraft me)
        {
            float size = 200 * _scale;
            var rect = new Rect(Screen.width - size - 20 * _scale, Screen.height - size - 20 * _scale, size, size);
            Fill(rect, new Color(0, 0.08f, 0, 0.5f));
            Box(rect, new Color(0.4f, 1f, 0.5f, 0.6f), 1);
            var c = rect.center;
            const float range = 20000f;
            Circle(c, size * 0.25f, new Color(0.4f, 1f, 0.5f, 0.25f), 1);
            GUI.Label(new Rect(rect.x + 4, rect.y + 2, size, 18 * _scale), $"<size={Mathf.RoundToInt(11 * _scale)}>SCOPE 20 km</size>", _small);
            var fwd = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            var right = new SVec3(fwd.Z, 0, -fwd.X);
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == me) continue;
                bool friendly = a.Team == me.Team;
                if (!friendly && !me.KnownContacts.Contains(a.Id)) continue;
                var rel = SimMath.Flat(a.Position - me.Position);
                var p = new Vector2(SVec3.Dot(rel, right), -SVec3.Dot(rel, fwd)) / range * (size / 2f);
                if (p.magnitude > size / 2f - 4) p = p.normalized * (size / 2f - 4);
                var col = Visuals.TeamColor(a.Team);
                Fill(new Rect(c.x + p.x - 3, c.y + p.y - 3, 6, 6), col);
                if (a.Id == me.LockedTargetId) Box(new Rect(c.x + p.x - 6, c.y + p.y - 6, 12, 12), Color.white, 1);
            }
            foreach (var m in w.Missiles)
            {
                bool shown = m.Team == me.Team || (m.TargetId == me.Id && me.MissileWarning) || w.TeamTracksMissile(me.Team, m);
                if (!shown) continue;
                var rel = SimMath.Flat(m.Position - me.Position);
                var p = new Vector2(SVec3.Dot(rel, right), -SVec3.Dot(rel, fwd)) / range * (size / 2f);
                if (p.magnitude > size / 2f) continue;
                Fill(new Rect(c.x + p.x - 1, c.y + p.y - 1, 3, 3), m.Team == me.Team ? Color.white : Warn);
            }
            Fill(new Rect(c.x - 2, c.y - 6, 4, 10), Color.white);
        }

        private void DrawWarnings(World w, Aircraft me)
        {
            float cy = 80 * _scale;
            if (me.MissileWarning)
            {
                bool flash = Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.3f;
                var st = new GUIStyle(_big); st.normal.textColor = Warn;
                if (flash) GUI.Label(new Rect(0, cy, Screen.width, 40 * _scale), "MISSILE", st);
                // Notch cue: how close we are to flying perpendicular to the missile.
                var mDir = me.MissileWarningDirection;
                float aspect = Mathf.Abs(SVec3.Dot(SVec3.Normalize(me.Velocity), mDir));
                string cue = aspect < 0.12f ? "<color=#66ff88>NOTCHING — hold it, pop chaff</color>"
                           : aspect < 0.35f ? "<color=#ffcc55>near the beam — put the missile at 3 or 9 o'clock</color>"
                           : SVec3.Dot(me.Velocity, mDir) < 0 ? "<color=#ffcc55>dragging — outrun it, or turn to beam</color>"
                           : "<color=#ff8866>turn to beam it: missile at 3 or 9 o'clock</color>";
                GUI.Label(new Rect(0, cy + 40 * _scale, Screen.width, 24 * _scale), cue, _labelCenter);
                cy += 70 * _scale;
            }
            else if (me.LockedBy.Count > 0)
            {
                var st = new GUIStyle(_labelCenter); st.normal.textColor = Amber;
                GUI.Label(new Rect(0, cy, Screen.width, 24 * _scale), "SPIKED — enemy radar lock", st);
                cy += 30 * _scale;
            }
            float vy = me.Velocity.Y;
            if (me.Altitude < 1200f && vy < 0 || (vy < -1f && me.Altitude / -vy < 6f))
            {
                var st = new GUIStyle(_big); st.normal.textColor = Warn;
                GUI.Label(new Rect(0, cy, Screen.width, 40 * _scale), "PULL UP", st);
                cy += 44 * _scale;
            }
            if (me.Speed < me.Def.StallSpeed * 1.1f)
            {
                var st = new GUIStyle(_big); st.normal.textColor = Amber;
                GUI.Label(new Rect(0, cy, Screen.width, 40 * _scale), "STALL — nose down, throttle up", st);
                cy += 44 * _scale;
            }
            if (me.OutOfBoundsTime > 0)
            {
                var st = new GUIStyle(_big); st.normal.textColor = Amber;
                GUI.Label(new Rect(0, cy, Screen.width, 40 * _scale), $"LEAVING ARENA  {SimConfig.OutOfBoundsKillTime - me.OutOfBoundsTime:0}s", st);
            }
        }

        private void DrawTeamStatus(World w)
        {
            int b = w.AliveCount(0), r = w.AliveCount(1);
            float t = Mathf.Max(0, w.TimeLimit - w.Time);
            GUI.Label(new Rect(0, 10 * _scale, Screen.width, 26 * _scale),
                $"<color=#7fa8ff>BLUE {b}</color>   <color=white>{(int)t / 60}:{(int)t % 60:00}</color>   <color=#ff7766>{r} RED</color>", _labelCenter);
        }

        private void DrawFeed()
        {
            float y = 10 * _scale;
            foreach (var line in Root.KillFeed)
            {
                GUI.Label(new Rect(20 * _scale, y, 700 * _scale, 20 * _scale), $"<color=white>{line}</color>", _small);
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
            GUI.Label(new Rect(Screen.width / 2f - w / 2f, Screen.height - 60 * _scale, w, 50 * _scale),
                $"<color=#dddddd><size={Mathf.RoundToInt(12 * _scale)}>{role}\n(H hides this · Tab locks the nearest target)</size></color>", new GUIStyle(_desc) { alignment = TextAnchor.UpperCenter });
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

        // ------------------------------------------------------------------ drawing primitives

        private static bool Project(Camera cam, Vector3 world, out Vector2 screen)
        {
            var p = cam.WorldToScreenPoint(world);
            screen = new Vector2(p.x, Screen.height - p.y);
            return p.z > 0 && p.x >= 0 && p.x <= Screen.width && p.y >= 0 && p.y <= Screen.height;
        }

        private void Fill(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = prev;
        }

        private void Box(Rect r, Color c, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        private void Diamond(Vector2 c, float s, Color col)
        {
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, c);
            Box(new Rect(c.x - s, c.y - s, s * 2, s * 2), col, 2);
            GUI.matrix = m;
        }

        private void Circle(Vector2 c, float r, Color col, float t)
        {
            const int seg = 24;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Fill(new Rect(c.x + Mathf.Cos(a) * r - t / 2, c.y + Mathf.Sin(a) * r - t / 2, t + 1, t + 1), col);
            }
        }
    }
}
