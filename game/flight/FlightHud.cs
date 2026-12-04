using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>A quiet flight HUD: where the nose points, where you are really going, and a few numbers.</summary>
    public partial class FlightHud : HudCanvas
    {
        public FlightLab Lab;

        private static readonly Color Ink = new Color(0.85f, 1f, 0.9f, 0.9f), Faint = new Color(0.85f, 1f, 0.9f, 0.35f),
            Amber = new Color(1f, 0.78f, 0.3f);
        private float _fps = 60f;

        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);

        private bool Project(Vector3 world, out Vector2 p)
        {
            p = Lab.Cam.UnprojectPosition(world);
            return !Lab.Cam.IsPositionBehind(world);
        }

        protected override void DrawUi()
        {
            if (Lab == null) return;
            float s = Mathf.Max(1f, H / 1080f);
            int px(float v) => Mathf.RoundToInt(v * s);
            var big = new TextStyle { Size = px(28), Color = Ink, Bold = true };
            var small = new TextStyle { Size = px(14), Color = Ink };
            var mid = new TextStyle { Size = px(22), Color = Colors.White, Bold = true }.Centered();
            var b = Lab.Body;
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

            // Horizon: two short bars, drawn in the world so they roll with it.
            Vector3 flat = -Lab.Cam.GlobalTransform.Basis.Z;
            flat.Y = 0;
            if (flat.LengthSquared() > 0.04f)
            {
                flat = flat.Normalized();
                Vector3 side = flat.Cross(Vector3.Up);
                Vector3 at = Lab.Cam.GlobalPosition + flat * 3000f;
                foreach (float d in new[] { -1f, 1f })
                    if (Project(at + side * d * 350f, out var p0) && Project(at + side * d * 900f, out var p1))
                        DrawLine(p0, p1, Faint, 1.5f, true);
            }

            // Numbers.
            float cy = H * 0.5f;
            Text(R(W * 0.5f - 330 * s, cy - 18 * s, 120 * s, 36 * s), $"{b.Speed * 3.6f:0}", big);
            Text(R(W * 0.5f - 330 * s, cy + 18 * s, 160 * s, 20 * s), $"km/h  M {b.Mach:0.00}", small);
            Text(R(W * 0.5f + 240 * s, cy - 18 * s, 140 * s, 36 * s), $"{b.Position.Y:0}", big);
            Text(R(W * 0.5f + 240 * s, cy + 18 * s, 160 * s, 20 * s), $"m   {b.Velocity.Y:+0;-0;0} m/s", small);
            bool limit = b.Buffet > 0.6f;
            Text(R(W * 0.5f - 330 * s, cy + 48 * s, 160 * s, 24 * s), $"{b.G:0.0} g{(limit ? "   LIMIT" : "")}", limit ? small.With(Amber) : small);

            // Power and fuel.
            float w = 220 * s, x = (W - w) / 2f, y = H - 46 * s;
            Fill(R(x, y, w, 5 * s), new Color(1, 1, 1, 0.15f));
            Fill(R(x, y, w * 0.6f * Mathf.Min(b.Power, 1f), 5 * s), Ink);
            if (b.Power > 1f) Fill(R(x + w * 0.6f, y, w * 0.4f * Mathf.Min(b.Power - 1f, 1f), 5 * s), Amber);
            Text(R(x, y + 8 * s, w, 20 * s), b.Fuel <= 0 ? "NO FUEL" : $"{(b.Burner ? "BURNER" : b.Brake > 0.3f ? "BRAKE" : "POWER")}   fuel {100f * b.Fuel / b.Frame.MaxFuel:0}%",
                (b.Burner ? small.With(Amber) : small).Centered());

            // Sideslip: a small ball that shows what the shoulder buttons are doing. Hidden when centred.
            float slip = b.Beta * Mathf.RadToDeg(1f);
            if (Mathf.Abs(slip) > 0.4f)
            {
                var c = new Vector2(W * 0.5f, H - 70 * s);
                DrawLine(c - new Vector2(60 * s, 0), c + new Vector2(60 * s, 0), Faint, 1.5f, true);
                DrawLine(c - new Vector2(0, 6 * s), c + new Vector2(0, 6 * s), Faint, 1.5f, true);
                DrawCircle(c + new Vector2(Mathf.Clamp(-slip / 12f, -1f, 1f) * 60 * s, 0), 4.5f * s, Ink);
            }

            if (Lab.ShowData)
            {
                var i = b.Input;
                Text(R(20 * s, 20 * s, 500 * s, 400 * s),
                    $"{_fps:0} fps\nalpha {Mathf.RadToDeg(b.Alpha):0.0}°  beta {slip:0.0}°\nasked {b.RequestedG:0.0} g, pulling {b.G:0.0} g\n" +
                    $"pitch {Mathf.RadToDeg(b.PitchRate):0}  roll {Mathf.RadToDeg(b.RollRate):0}  yaw {Mathf.RadToDeg(b.YawRate):0} °/s\n" +
                    $"elevator {Mathf.RadToDeg(b.Elevator):0.0}  aileron {Mathf.RadToDeg(b.Aileron):0.0}  rudder {Mathf.RadToDeg(b.Rudder):0.0}°\n" +
                    $"stick {i.Pitch:0.00} {i.Roll:0.00}  yaw {i.Yaw:0} → {b.SlipRequest:0.00}  throttle {i.Throttle:0.00}\nmass {b.Mass:0} kg", small);
            }
            if (Lab.ShowHelp && !Lab.Paused)
                Text(R(0, 16 * s, W, 60 * s),
                    "<b>Left stick</b> fly · <b>Right stick</b> look · <b>L1/R1</b> yaw · <b>R2</b> power, then burner · <b>L2</b> brake · <b>Back</b> restart · <b>Start</b> pause\n" +
                    "<size=" + px(12) + "><color=#c0d0c8>Keyboard: WASD or arrows, Q/E yaw, Shift burner, Ctrl brake, mouse look · H or D-pad up hides this · D-pad right inverts pitch · F1 or left-stick click: sliders · F3: data</color></size>", small.Centered());
            if (Lab.Message != null && Time.GetTicksMsec() / 1000.0 < Lab.MessageUntil)
                Text(R(0, H * 0.28f, W, 40 * s), Lab.Message, mid);
            if (Lab.Paused)
            {
                Fill(R(0, 0, W, H), new Color(0, 0, 0, 0.45f));
                Text(R(0, H * 0.42f, W, 40 * s), "PAUSED", mid);
                Text(R(0, H * 0.42f + 44 * s, W, 30 * s), "Esc / Start: keep flying · Enter / B: main menu · R / Back: restart · F1 / left-stick click: sliders", small.Centered());
            }
        }
    }
}
