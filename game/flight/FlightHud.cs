using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// A quiet flight HUD: where the nose points, where you are really going, and a few numbers. The flight test and the
    /// match both draw it; the match adds its combat overlay on top.
    /// </summary>
    public partial class FlightHud : HudCanvas
    {
        public FlightLab Lab;      // the flight test's extras (help, data, pause); null in the match
        public FlightBody Body;
        /// <summary>The ground under it: the match's, at its start spot.</summary>
        public Terrain Ground = Terrain.Shared;
        public Camera3D Cam;
        /// <summary>The part of the screen it is drawn in (the debrief), or null for all of it.</summary>
        public Rect2? Frame;
        /// <summary>0..1: the view blacked out by over-g, from the edges in (<see cref="ChaseCamera.Dark"/>).</summary>
        public float Dark;
        private ColorRect _dark;

        // Tunnel vision: clear inside a circle that shrinks from the corners of the screen to nothing, soft at the edge.
        private const string DarkShader = @"
shader_type canvas_item;
uniform float dark = 0.0;
void fragment() {
    float clear = mix(1.0, -0.6, dark);
    COLOR = vec4(0.0, 0.0, 0.0, smoothstep(clear, clear + 0.6, length(UV - 0.5) * 1.41421356));
}";

        public override void _Ready()
        {
            base._Ready();
            // Behind the instruments, which stay readable: over the world, under every number.
            _dark = new ColorRect
            {
                Name = "Blackout", ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore, Visible = false,
                Material = new ShaderMaterial { Shader = new Shader { Code = DarkShader } },
            };
            AddChild(_dark);
        }

        public override void _Process(double delta)
        {
            _dark.Visible = Dark > 0.001f;
            if (!_dark.Visible) return;
            var r = Frame ?? new Rect2(Vector2.Zero, Size);
            _dark.Position = r.Position;
            _dark.Size = r.Size;
            ((ShaderMaterial)_dark.Material).SetShaderParameter("dark", Dark);
        }

        private static readonly Color Ink = new Color(0.85f, 1f, 0.9f, 0.9f), Faint = new Color(0.85f, 1f, 0.9f, 0.35f),
            Amber = new Color(1f, 0.78f, 0.3f);
        private static readonly Color Green = new Color(0.4f, 1f, 0.5f), Red = new Color(1f, 0.35f, 0.3f);
        private float _fps = 60f, _heading;

        /// <summary>The TSD is enlarged over the middle: speed, g and height move up beside the heading tape, and the marks out in the world go.</summary>
        public bool UnderTsd;

        /// <summary>
        /// Where the heading tape sits at 1080p (scaled with the screen): under the match's score line. The match's
        /// warnings start below <see cref="TapeBottom"/>.
        /// </summary>
        public const float TapeTop = 40f, TapeBottom = 108f;
        /// <summary>The AGL readout shows below 5,000 ft over the sea, and within 1,000 ft of the ground wherever that is: the peaks stand higher.</summary>
        private const float AglShowBelowMsl = 5000f / Conv.Feet, AglShowBelow = 1000f / Conv.Feet;

        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);

        /// <summary>
        /// How far along the nose and the flight path their marks are drawn. The camera sits above the jet, so a mark far beyond
        /// a close target appears beside it; in gun range the match puts them at the target's own range (HudView.EaseMark).
        /// </summary>
        public float MarkRange = HudView.FarMark;

        // The view locked on the target turns away from the nose, and the marks out in the world leave the screen with it.
        // Then the pitch lines, a nose mark and the flight path stay up in the middle, drawn as they look straight ahead
        // (owner's ask, 2026-12-30). Near the nose the real ones do, and those are the ones to aim with: the two sets fade
        // into each other between these angles of the view off the nose.
        private const float HeldFrom = 12f, HeldFull = 25f; // degrees
        private float _held;
        private Quaternion _ahead = Quaternion.Identity;

        /// <summary>Tell it, each frame, how the view stands: on the target or not.</summary>
        public void HoldInView(ChaseCamera view, bool onTarget, float dt)
        {
            _ahead = view.Ahead;
            float yaw = Mathf.DegToRad(view.View.X), pitch = Mathf.DegToRad(view.View.Y);
            float off = Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(Mathf.Cos(yaw) * Mathf.Cos(pitch), -1f, 1f)));
            float want = onTarget ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp((off - HeldFrom) / (HeldFull - HeldFrom), 0f, 1f)) : 0f;
            _held = Mathf.Lerp(_held, want, 1f - Mathf.Exp(-12f * dt));
            if (Mathf.Abs(_held - want) < 0.01f) _held = want;
        }

        /// <summary>Where a direction would be on the screen with the view straight ahead.</summary>
        private bool ProjectAhead(Vector3 dir, out Vector2 p)
        {
            Vector3 d = _ahead.Inverse() * dir;
            float f = H * 0.5f / Mathf.Tan(Mathf.DegToRad(Cam.Fov) * 0.5f) / Mathf.Max(-d.Z, 1e-3f);
            p = new Vector2(W * 0.5f + d.X * f, H * 0.5f - d.Y * f);
            return d.Z < -0.1f;
        }

        private bool Project(Vector3 world, out Vector2 p)
        {
            p = FromScreen(Cam.UnprojectPosition(world));
            return !Cam.IsPositionBehind(world);
        }

        private static Vector3 Dir(float azimuth, float elevation) => new Vector3(
            Mathf.Sin(azimuth) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(azimuth) * Mathf.Cos(elevation));

        /// <summary>A direction from the jet on the screen: out in the world, or held in the middle.</summary>
        private bool ProjectDir(Vector3 from, Vector3 dir, bool held, out Vector2 p) =>
            held ? ProjectAhead(dir, out p) : Project(from + dir * 3000f, out p);

        /// <summary>
        /// Elevation lines every 10° near the nose, up to ±80°. Near vertical they are drawn the same, so they turn as you roll.
        /// </summary>
        private void PitchLadder(Vector3 from, Vector3 nose, float elevation, float s, TextStyle label, bool held, float strength)
        {
            float azimuth = Mathf.Atan2(nose.X, nose.Z);
            for (int deg = -80; deg <= 80; deg += 10)
            {
                float e = Mathf.DegToRad(deg), away = Mathf.Abs(elevation - e);
                if (deg != 0 && away > Mathf.DegToRad(24f)) continue;
                var ink = new Color(Faint, strength * (deg == 0 ? 0.45f : 0.35f * Mathf.Clamp(2f - away / Mathf.DegToRad(12f), 0f, 1f)));
                float inner = Mathf.DegToRad(6f) / Mathf.Cos(e), outer = Mathf.DegToRad(deg == 0 ? 16f : 9f) / Mathf.Cos(e);
                foreach (float d in new[] { -1f, 1f })
                {
                    if (ProjectDir(from, Dir(azimuth + d * inner, e), held, out var p0) && ProjectDir(from, Dir(azimuth + d * outer, e), held, out var p1))
                        DrawLine(p0, p1, ink, 1.5f, true);
                    if (deg != 0 && ProjectDir(from, Dir(azimuth + d * (outer + Mathf.DegToRad(1.4f) / Mathf.Cos(e)), e), held, out var t))
                        Text(R(t.X - 30 * s, t.Y - 10 * s, 60 * s, 20 * s), $"{deg:+0;-0}", label.With(ink));
                }
            }
        }

        private void PathMark(Vector2 at, float s, float strength)
        {
            var ink = new Color(Ink, Ink.A * strength);
            DrawArc(at, 8 * s, 0, Mathf.Tau, 24, ink, 1.6f, true);
            DrawLine(at + new Vector2(8, 0) * s, at + new Vector2(16, 0) * s, ink, 1.6f, true);
            DrawLine(at + new Vector2(-8, 0) * s, at + new Vector2(-16, 0) * s, ink, 1.6f, true);
            DrawLine(at + new Vector2(0, -8) * s, at + new Vector2(0, -14) * s, ink, 1.6f, true);
        }

        private static string Compass(int deg) => deg switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => $"{deg:000}" };

        /// <summary>
        /// Heading tape across the top: 50° of compass (north is +Z, east +X), numbers every 10°, and the
        /// caret under the nose's heading (no boxed number: owner's ask, 2026-12-21). Pointing straight up or down it keeps the last heading.
        /// </summary>
        private void HeadingTape(System.Numerics.Vector3 forward, float top, float s, TextStyle label)
        {
            if (forward.X * forward.X + forward.Z * forward.Z > 1e-4f)
                _heading = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(forward.X, forward.Z)), 360f);
            float cx = W * 0.5f, half = 180f * s, span = 25f, ppd = half / span;
            float tickY = top + 20 * s;
            for (int deg = Mathf.CeilToInt((_heading - span) / 5f) * 5; deg <= _heading + span; deg += 5)
            {
                float x = cx + (deg - _heading) * ppd;
                var ink = new Color(Ink, Ink.A * Mathf.Clamp((half - Mathf.Abs(x - cx)) / (50f * s), 0f, 1f)); // fades at the ends
                int d = ((deg % 360) + 360) % 360;
                bool major = d % 10 == 0;
                DrawLine(new Vector2(x, tickY), new Vector2(x, tickY + (major ? 9 : 5) * s), ink, 1.5f, true);
                if (major) Text(R(x - 30 * s, top, 60 * s, 18 * s), Compass(d), label.With(ink));
            }
            float caretY = tickY + 11 * s;
            DrawPolyline(new[] { new Vector2(cx - 6 * s, caretY + 7 * s), new Vector2(cx, caretY), new Vector2(cx + 6 * s, caretY + 7 * s) }, Ink, 2f, true);
        }

        protected override void DrawUi()
        {
            if (Body == null || Cam == null) return;
            DrawInto(Frame);
            float s = Mathf.Max(1f, H / 1080f);
            int px(float v) => Mathf.RoundToInt(v * s);
            var big = new TextStyle { Size = px(28), Color = Ink, Bold = true };
            var small = new TextStyle { Size = px(14), Color = Ink };
            var mid = new TextStyle { Size = px(22), Color = Colors.White, Bold = true }.Centered();
            var b = Body;
            _fps = Mathf.Lerp(_fps, (float)Engine.GetFramesPerSecond(), 0.05f);

            // Nose and flight path.
            Vector3 pos = b.Position.G();
            if (!UnderTsd && Project(pos + b.Forward.G() * MarkRange, out var nose))
            {
                DrawLine(nose + new Vector2(-12, 0) * s, nose + new Vector2(-5, 0) * s, Ink, 2f, true);
                DrawLine(nose + new Vector2(5, 0) * s, nose + new Vector2(12, 0) * s, Ink, 2f, true);
                DrawLine(nose + new Vector2(0, -8) * s, nose + new Vector2(0, -3) * s, Ink, 2f, true);
            }
            Vector3 going = b.Speed > 10f ? b.Velocity.G().Normalized() : Vector3.Zero;
            if (!UnderTsd && _held < 1f && b.Speed > 10f && Project(pos + going * MarkRange, out var path)) PathMark(path, s, 1f - _held);

            float elevation = Mathf.Asin(Mathf.Clamp(b.Forward.Y, -1f, 1f));
            if (!UnderTsd && _held < 1f) PitchLadder(pos, b.Forward.G(), elevation, s, small.Centered(), false, 1f - _held);
            if (!UnderTsd && _held > 0f)
            {
                PitchLadder(pos, b.Forward.G(), elevation, s, small.Centered(), true, _held);
                if (b.Speed > 10f && ProjectAhead(going, out var heldPath)) PathMark(heldPath, s, _held);
                // The nose, as a little winged W: not the aiming mark, which stays where the nose really points.
                if (ProjectAhead(b.Forward.G(), out var n))
                    DrawPolyline(new[] { n + new Vector2(-26, 0) * s, n + new Vector2(-12, 0) * s, n + new Vector2(-6, 8) * s, n, n + new Vector2(6, 8) * s,
                        n + new Vector2(12, 0) * s, n + new Vector2(26, 0) * s }, new Color(Ink, Ink.A * _held), 2f, true);
            }
            bool helpUp = Lab != null && Lab.ShowHelp && !Lab.Paused; // the flight test's help line has the top
            HeadingTape(b.Forward, (helpUp ? 84f : TapeTop) * s, s, small.Centered());

            // Numbers. The speed turns green when it is right for the turn a full pull is caught at.
            bool gates = b.Input.HoldTurn;
            float best = gates ? b.GateTurn.Speed : b.BestTurnSpeed, ratio = b.Speed / Mathf.Max(best, 1f);
            bool sweet = ratio > 0.9f && ratio < 1.12f;
            float cy = UnderTsd ? 66 * s : H * 0.5f;
            Text(R(W * 0.5f - 330 * s, cy - 18 * s, 120 * s, 36 * s), $"{b.Speed * Conv.Knots:0}", sweet ? big.With(Green) : big);
            Text(R(W * 0.5f - 330 * s, cy + 18 * s, 160 * s, 20 * s), b.Input.Brake > 0f ? "kt   BRAKE" : "kt", b.Input.Brake > 0f ? small.With(Amber) : small); // no Mach, no climb rate, no turn rate: cut as clutter (owner's ask, 2026-12-21)
            Text(R(W * 0.5f + 240 * s, cy - 18 * s, 160 * s, 36 * s), $"{b.Position.Y * Conv.Feet:#,0}", big);
            Text(R(W * 0.5f + 240 * s, cy + 18 * s, 220 * s, 20 * s), "ft MSL", small);
            // Height above what is under the jet, ground or sea: what matters low down, where the MSL number can mislead.
            float agl = b.Position.Y - Ground.Surface(b.Position.X, b.Position.Z);
            if (b.Position.Y < AglShowBelowMsl || agl < AglShowBelow) // only when low (owner's asks, 2026-12-21 and 2026-12-30)
                Text(R(W * 0.5f + 240 * s, cy + 40 * s, 220 * s, 24 * s), $"{Mathf.Max(agl, 0f) * Conv.Feet:#,0} <size={px(14)}>ft AGL</size>",
                new TextStyle { Size = px(18), Color = agl < 300f ? Red : Ink, Bold = true });
            bool limit = b.Alpha > b.PullNow - FlightBody.LimitMargin, stall = b.InStall; // LIM OFF while the horn may sound, STALL once it is one
            string tag = stall ? "   STALL" : gates ? "" : b.Input.OverPull ? "   LIM OFF" : limit ? "   LIMIT" : "";
            Text(R(W * 0.5f - 330 * s, cy + 48 * s, 180 * s, 24 * s), $"{b.G:0.0} g{tag}", stall ? small.With(Red) : limit && !gates || b.Input.OverPull ? small.With(Amber) : small);
            // What a full pull is caught at, under the g (owner, 2027-01-01), always (owner, 2027-01-02) and dim until one is: its name
            // stays when the speed is out of the band, which the mark shows.
            if (gates)
            {
                var ink = b.Input.OverPull ? Amber : sweet ? Green : Ink;
                Text(R(W * 0.5f - 330 * s, cy + 70 * s, 160 * s, 20 * s), b.Input.OverPull ? "Override" : b.NextGate == PullGate.Rate ? "Rate" : "Radius",
                    small.With(b.Gate == PullGate.None ? new Color(ink, ink.A * 0.55f) : ink));
            }
            // Stalled: say so, big under the nose, until the flow is back.
            if (b.InStall) Text(R(0, UnderTsd ? 108 * s : cy + 90 * s, W, 30 * s), "STALL", mid.With(Red));

            // Speed against that turn's: the mark sits in the gap in the middle when they match.
            float tx = W * 0.5f - 345 * s, half = 60 * s;
            DrawLine(new Vector2(tx, cy - half), new Vector2(tx, cy - 9 * s), Faint, 1.5f, true);
            DrawLine(new Vector2(tx, cy + 9 * s), new Vector2(tx, cy + half), Faint, 1.5f, true);
            DrawRect(R(tx - 4 * s, cy - 9 * s, 8 * s, 18 * s), sweet ? Green : Faint, false, 1.5f);
            float my = cy - Mathf.Clamp((ratio - 1f) / 0.9f, -1f, 1f) * half;
            DrawLine(new Vector2(tx - 14 * s, my), new Vector2(tx - 2 * s, my), sweet ? Green : Ink, 3f, true);

            // Sideslip: a small ball that shows any the flight computer has not yet taken out. Hidden when centred.
            float slip = b.Beta * Mathf.RadToDeg(1f);
            if (Mathf.Abs(slip) > 0.4f)
            {
                var c = new Vector2(W * 0.5f, H - 70 * s);
                DrawLine(c - new Vector2(60 * s, 0), c + new Vector2(60 * s, 0), Faint, 1.5f, true);
                DrawLine(c - new Vector2(0, 6 * s), c + new Vector2(0, 6 * s), Faint, 1.5f, true);
                DrawCircle(c + new Vector2(Mathf.Clamp(-slip / 12f, -1f, 1f) * 60 * s, 0), 4.5f * s, Ink);
            }

            if (Lab == null) return;
            if (Lab.ShowData)
            {
                var i = b.Input;
                Text(R(20 * s, 20 * s, 500 * s, 400 * s),
                    $"{_fps:0} fps\nalpha {Mathf.RadToDeg(b.Alpha):0.0}°  beta {slip:0.0}°\nasked {b.RequestedG:0.0} g, pulling {b.G:0.0} g\n" +
                    $"pitch {Mathf.RadToDeg(b.PitchRate):0}  roll {Mathf.RadToDeg(b.RollRate):0}  yaw {Mathf.RadToDeg(b.YawRate):0} °/s\n" +
                    $"elevator {Mathf.RadToDeg(b.Elevator):0.0}  aileron {Mathf.RadToDeg(b.Aileron):0.0}  rudder {Mathf.RadToDeg(b.Rudder):0.0}°\n" +
                    $"stick {i.Pitch:0.00} {i.Roll:0.00}  throttle {i.Throttle:0.00}\nmass {b.Mass:0} kg", small);
            }
            if (Lab.ShowHelp && !Lab.Paused)
                Text(R(0, 16 * s, W, 60 * s),
                    $"<b>{Keybinds.FlyStickName}</b> fly · <b>{Keybinds.LookStickName}</b> look · <b>{Keybinds.ThrottleName}</b> power, then burner · <b>{P(Bind.TestReset)}</b> restart · <b>{P(Bind.Pause)}</b> menu\n" +
                    "<size=" + px(12) + $"><color=#c0d0c8>Keyboard: {K(Bind.PitchDown)}{K(Bind.RollLeft)}{K(Bind.PitchUp)}{K(Bind.RollRight)} ({K(Bind.LimiterOff)} or {P(Bind.LimiterOff)}: limiter off), {K(Bind.Burner)} burner, {K(Bind.SlowDown)} or {P(Bind.SlowDown)} slow down{(Keybinds.MouseLook ? ", mouse look" : "")} · {K(Bind.TestHelp)} or {P(Bind.TestHelp)} hides this · {K(Bind.TestInvert)} or {P(Bind.TestInvert)} inverts pitch · {K(Bind.DevMenu)} or {P(Bind.DevMenu)}: sliders · {K(Bind.TestData)}: data</color></size>", small.Centered());
            if (Lab.Message != null && Time.GetTicksMsec() / 1000.0 < Lab.MessageUntil)
                Text(R(0, H * 0.28f, W, 40 * s), Lab.Message, mid);
        }

        private static string K(Bind b) => Keybinds.Label(b);
        private static string P(Bind b) => Keybinds.PadLabel(b);
    }
}
