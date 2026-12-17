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
        public Camera3D Cam;

        private static readonly Color Ink = new Color(0.85f, 1f, 0.9f, 0.9f), Faint = new Color(0.85f, 1f, 0.9f, 0.35f),
            Amber = new Color(1f, 0.78f, 0.3f);
        private static readonly Color Green = new Color(0.4f, 1f, 0.5f), Red = new Color(1f, 0.35f, 0.3f);
        private float _fps = 60f, _turn, _heading;

        /// <summary>
        /// Where the heading tape sits at 1080p (scaled with the screen): under the match's score line. The match's
        /// warnings start below <see cref="TapeBottom"/>.
        /// </summary>
        public const float TapeTop = 40f, TapeBottom = 108f;

        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);

        private bool Project(Vector3 world, out Vector2 p)
        {
            p = Cam.UnprojectPosition(world);
            return !Cam.IsPositionBehind(world);
        }

        private static Vector3 Dir(float azimuth, float elevation) => new Vector3(
            Mathf.Sin(azimuth) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(azimuth) * Mathf.Cos(elevation));

        private void WorldLine(Vector3 from, Vector3 a, Vector3 b, Color c, float width)
        {
            if (Project(from + a * 3000f, out var p0) && Project(from + b * 3000f, out var p1)) DrawLine(p0, p1, c, width, true);
        }

        /// <summary>
        /// Elevation lines every 10° near the nose, up to ±80°. Near vertical they are drawn the same, so they turn as you roll.
        /// </summary>
        private void PitchLadder(Vector3 from, Vector3 nose, float elevation, float s, TextStyle label)
        {
            float azimuth = Mathf.Atan2(nose.X, nose.Z);
            for (int deg = -80; deg <= 80; deg += 10)
            {
                float e = Mathf.DegToRad(deg), away = Mathf.Abs(elevation - e);
                if (deg != 0 && away > Mathf.DegToRad(24f)) continue;
                var ink = new Color(Faint, deg == 0 ? 0.45f : 0.35f * Mathf.Clamp(2f - away / Mathf.DegToRad(12f), 0f, 1f));
                float inner = Mathf.DegToRad(6f) / Mathf.Cos(e), outer = Mathf.DegToRad(deg == 0 ? 16f : 9f) / Mathf.Cos(e);
                foreach (float d in new[] { -1f, 1f })
                {
                    WorldLine(from, Dir(azimuth + d * inner, e), Dir(azimuth + d * outer, e), ink, 1.5f);
                    if (deg != 0 && Project(from + Dir(azimuth + d * (outer + Mathf.DegToRad(1.4f) / Mathf.Cos(e)), e) * 3000f, out var t))
                        Text(R(t.X - 30 * s, t.Y - 10 * s, 60 * s, 20 * s), $"{deg:+0;-0}", label.With(ink));
                }
            }
        }

        private static string Compass(int deg) => deg switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => $"{deg:000}" };

        /// <summary>
        /// Heading tape across the top: 50° of compass (north is +Z, east +X, as on the map), numbers every 10°, and the
        /// nose's heading in a box under the caret. Pointing straight up or down it keeps the last heading.
        /// </summary>
        private void HeadingTape(System.Numerics.Vector3 forward, float top, float s, TextStyle label, TextStyle readout)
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
            var box = R(cx - 30 * s, caretY + 9 * s, 60 * s, 24 * s);
            DrawRect(box, new Color(0, 0, 0, 0.35f), true);
            DrawRect(box, Ink, false, 1.5f);
            Text(box, $"{Mathf.RoundToInt(_heading) % 360:000}", readout);
        }

        protected override void DrawUi()
        {
            if (Body == null || Cam == null) return;
            float s = Mathf.Max(1f, H / 1080f);
            int px(float v) => Mathf.RoundToInt(v * s);
            var big = new TextStyle { Size = px(28), Color = Ink, Bold = true };
            var small = new TextStyle { Size = px(14), Color = Ink };
            var mid = new TextStyle { Size = px(22), Color = Colors.White, Bold = true }.Centered();
            var b = Body;
            _fps = Mathf.Lerp(_fps, (float)Engine.GetFramesPerSecond(), 0.05f);

            // Nose and flight path.
            Vector3 pos = b.Position.G();
            if (Project(pos + b.Forward.G() * 3000f, out var nose))
            {
                DrawLine(nose + new Vector2(-12, 0) * s, nose + new Vector2(-5, 0) * s, Ink, 2f, true);
                DrawLine(nose + new Vector2(5, 0) * s, nose + new Vector2(12, 0) * s, Ink, 2f, true);
                DrawLine(nose + new Vector2(0, -8) * s, nose + new Vector2(0, -3) * s, Ink, 2f, true);
            }
            if (b.Speed > 10f && Project(pos + b.Velocity.G().Normalized() * 3000f, out var path))
            {
                DrawArc(path, 8 * s, 0, Mathf.Tau, 24, Ink, 1.6f, true);
                DrawLine(path + new Vector2(8, 0) * s, path + new Vector2(16, 0) * s, Ink, 1.6f, true);
                DrawLine(path + new Vector2(-8, 0) * s, path + new Vector2(-16, 0) * s, Ink, 1.6f, true);
                DrawLine(path + new Vector2(0, -8) * s, path + new Vector2(0, -14) * s, Ink, 1.6f, true);
            }

            float elevation = Mathf.Asin(Mathf.Clamp(b.Forward.Y, -1f, 1f));
            PitchLadder(pos, b.Forward.G(), elevation, s, small.Centered());
            bool helpUp = Lab != null && Lab.ShowHelp && !Lab.Paused; // the flight test's help line has the top
            HeadingTape(b.Forward, (helpUp ? 84f : TapeTop) * s, s, small.Centered(), new TextStyle { Size = px(18), Color = Ink, Bold = true }.Centered());

            // Numbers. The speed turns green when it is right for the tightest, fastest turn.
            float best = b.BestTurnSpeed, ratio = b.Speed / Mathf.Max(best, 1f);
            bool sweet = ratio > 0.9f && ratio < 1.12f;
            float cy = H * 0.5f;
            Text(R(W * 0.5f - 330 * s, cy - 18 * s, 120 * s, 36 * s), $"{b.Speed * Conv.Knots:0}", sweet ? big.With(Green) : big);
            Text(R(W * 0.5f - 330 * s, cy + 18 * s, 160 * s, 20 * s), $"kt   M {b.Mach:0.00}", small);
            Text(R(W * 0.5f + 240 * s, cy - 18 * s, 160 * s, 36 * s), $"{b.Position.Y * Conv.Feet:#,0}", big);
            Text(R(W * 0.5f + 240 * s, cy + 18 * s, 220 * s, 20 * s), $"ft MSL   {Mathf.Round(b.Velocity.Y * Conv.Feet * 60f / 100f) * 100f:+#,0;-#,0;0} ft/min", small);
            // Height above what is under the jet, ground or sea: what matters low down, where the MSL number can mislead.
            float agl = b.Position.Y - Terrain.Shared.Surface(b.Position.X, b.Position.Z);
            Text(R(W * 0.5f + 240 * s, cy + 40 * s, 220 * s, 24 * s), $"{Mathf.Max(agl, 0f) * Conv.Feet:#,0} <size={px(14)}>ft AGL</size>",
                new TextStyle { Size = px(18), Color = agl < 300f ? Red : Ink, Bold = true });
            bool limit = b.Buffet > 0.6f, stall = b.PastLimit > 0f || b.InStall;
            string tag = stall ? "   STALL" : b.Input.OverPull ? "   LIM OFF" : limit ? "   LIMIT" : "";
            Text(R(W * 0.5f - 330 * s, cy + 48 * s, 180 * s, 24 * s), $"{b.G:0.0} g{tag}", stall ? small.With(Red) : limit || b.Input.OverPull ? small.With(Amber) : small);
            // Stalled: say so, big under the nose, until the flow is back.
            if (b.InStall) Text(R(0, cy + 90 * s, W, 30 * s), "STALL", mid.With(Red));


            // Speed against the best turn speed: the mark sits in the gap in the middle when they match.
            float tx = W * 0.5f - 345 * s, half = 60 * s;
            DrawLine(new Vector2(tx, cy - half), new Vector2(tx, cy - 9 * s), Faint, 1.5f, true);
            DrawLine(new Vector2(tx, cy + 9 * s), new Vector2(tx, cy + half), Faint, 1.5f, true);
            DrawRect(R(tx - 4 * s, cy - 9 * s, 8 * s, 18 * s), sweet ? Green : Faint, false, 1.5f);
            float my = cy - Mathf.Clamp((ratio - 1f) / 0.9f, -1f, 1f) * half;
            DrawLine(new Vector2(tx - 14 * s, my), new Vector2(tx - 2 * s, my), sweet ? Green : Ink, 3f, true);

            // Turn rate and radius, only while turning.
            _turn = Mathf.Lerp(_turn, b.TurnRate, 0.15f);
            if (_turn > 0.06f)
                Text(R(W * 0.5f - 330 * s, cy + 72 * s, 220 * s, 24 * s),
                    $"{Mathf.RadToDeg(_turn):0}°/s   {Conv.Nm(Mathf.Min(b.Speed / _turn, 9999f))}", sweet ? small.With(Green) : small);

            // Power and fuel.
            float w = 220 * s, x = (W - w) / 2f, y = H - 46 * s;
            Fill(R(x, y, w, 5 * s), new Color(1, 1, 1, 0.15f));
            Fill(R(x, y, w * 0.6f * Mathf.Min(b.Power, 1f), 5 * s), Ink);
            if (b.Power > 1f) Fill(R(x + w * 0.6f, y, w * 0.4f * Mathf.Min(b.Power - 1f, 1f), 5 * s), Amber);
            Text(R(x, y + 8 * s, w, 20 * s), b.Fuel <= 0 ? "NO FUEL" : $"{(b.Burner ? "BURNER" : "POWER")}   fuel {100f * b.Fuel / b.Frame.MaxFuel:0}%",
                (b.Burner ? small.With(Amber) : small).Centered());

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
                    $"<b>{Keybinds.FlyStickName}</b> fly · <b>{Keybinds.LookStickName}</b> look · <b>{Keybinds.ThrottleName}</b> power, then burner · <b>{P(Bind.TestReset)}</b> restart · <b>{P(Bind.Pause)}</b> pause\n" +
                    "<size=" + px(12) + $"><color=#c0d0c8>Keyboard: {K(Bind.PitchDown)}{K(Bind.RollLeft)}{K(Bind.PitchUp)}{K(Bind.RollRight)} ({K(Bind.PullToLimit)}: pull past the buffet; {K(Bind.LimiterOff)} or {P(Bind.LimiterOff)}: limiter off), {K(Bind.Burner)} burner{(Keybinds.MouseLook ? ", mouse look" : "")} · {K(Bind.TestHelp)} or {P(Bind.TestHelp)} hides this · {K(Bind.TestInvert)} or {P(Bind.TestInvert)} inverts pitch · {K(Bind.DevMenu)} or {P(Bind.DevMenu)}: sliders · {K(Bind.TestData)}: data</color></size>", small.Centered());
            if (Lab.Message != null && Time.GetTicksMsec() / 1000.0 < Lab.MessageUntil)
                Text(R(0, H * 0.28f, W, 40 * s), Lab.Message, mid);
            if (Lab.Paused)
            {
                Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.45f));
                Text(R(0, H * 0.42f, W, 40 * s), "PAUSED", mid);
                Text(R(0, H * 0.42f + 44 * s, W, 30 * s), $"{K(Bind.Pause)} / {P(Bind.Pause)}: keep flying · {K(Bind.TestQuit)} / {P(Bind.TestQuit)}: main menu · {K(Bind.TestReset)} / {P(Bind.TestReset)}: restart · {K(Bind.DevMenu)} / {P(Bind.DevMenu)}: sliders", small.Centered());
            }
        }

        private static string K(Bind b) => Keybinds.Label(b);
        private static string P(Bind b) => Keybinds.PadLabel(b);
    }
}
