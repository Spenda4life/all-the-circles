using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// How the game works, on the front page (owner's ask, 2026-12-23): six small moving pictures with a line or two each, and
    /// the controls under them. The pictures use the HUD's own marks (the donut, the threat bars, the lock box, the gun pip) so
    /// a player knows them in flight, and the numbers come from the rules in force. Jets are plain darts: nothing here depends
    /// on how the real ones are drawn.
    /// </summary>
    public partial class Hud
    {
        // Pictures are drawn in a box this big and scaled to the card.
        private const float PicW = 420f, PicH = 220f;
        private float _howScale; // screen pixels per picture unit
        private Vector2 _picAt;

        private static readonly Color Good = new Color(0.45f, 1f, 0.55f), Dim = new Color(1f, 1f, 1f, 0.55f);
        private static Color BlueJet => Visuals.TeamColor(0);
        private static Color RedJet => Visuals.TeamColor(1);

        private void DrawHowTo(Rect2 area)
        {
            float gap = 14 * _scale, stripH = 92 * _scale;
            float cw = (area.Size.X - 2 * gap) / 3f, ch = (area.Size.Y - stripH - 2 * gap) / 2f;
            if (cw < 150 * _scale || ch < 150 * _scale) return; // a sliver of a window: the menu alone
            _howScale = Mathf.Min(cw / 440f, ch / 372f);
            string wing = Root.FreeForAll > 0 ? "LAST JET FLYING WINS" : "LAST TEAM FLYING WINS";
            string gun = Prompt(Bind.Gun), missile = Prompt(Bind.Missile), flares = Prompt(Bind.Flares), pick = Prompt(Bind.NextTarget);
            int hits = Mathf.CeilToInt(AircraftDefs.Get(Root.PlayerJet).Health / Mathf.Max(WeaponDefs.Gun.Damage, 0.01f));

            Card(0, wing, $"Shoot them all down. Outside the closing ring, ground missiles get you in {SimConfig.OutOfBoundsKillTime:0} seconds.", PicRing);
            Card(1, "READ THE DONUTS", $"Every enemy wears one. <b>Fuller is faster. Bigger is closer.</b> White: your pick ({pick}).", PicDonuts);
            Card(2, "FIGHT YOUR FIGHT", "After the pass, the radius jet wants to meet nose to nose. The rate jet wants to chase tails.", PicCircles);
            Card(3, "GET BEHIND, THEN FIRE", $"Nose on them from behind. When the bar passes the white mark, fire ({missile}).", PicMissile);
            Card(4, "UP CLOSE, USE THE GUN", $"Put your nose on the small circle, then fire in bursts ({gun}). {hits} hits bring a jet down.", PicGun);
            Card(5, "SHAKE OFF MISSILES", $"Turn hard, burner off, flares ({flares}) late. Empty the red bar before the missile arrives.", PicDefend);
            DrawControlStrip(R(area.Position.X, area.End.Y - stripH, area.Size.X, stripH));

            void Card(int i, string head, string text, System.Action picture)
            {
                var r = R(area.Position.X + i % 3 * (cw + gap), area.Position.Y + i / 3 * (ch + gap), cw, ch);
                float k = _howScale, pad = 12 * k;
                Fill(r, new Color(0.03f, 0.06f, 0.09f, 0.82f));
                Box(r, new Color(1f, 1f, 1f, 0.16f), 1);
                int size(float v) => Mathf.RoundToInt(v * k);
                Text(R(r.Position.X, r.Position.Y + 10 * k, cw, 30 * k), head, new TextStyle { Size = size(23), Color = Colors.White, Bold = true }.Centered());
                float textH = 84 * k;
                _picAt = new Vector2(r.GetCenter().X - PicW * k / 2f, r.Position.Y + 44 * k + (ch - (44 + PicH) * k - textH) / 2f);
                Pen(true);
                picture();
                Pen(false);
                float tw = Mathf.Min(cw - 2 * pad, 440 * k);
                Text(R(r.GetCenter().X - tw / 2f, r.End.Y - textH, tw, textH - 8 * k), text,
                    new TextStyle { Size = size(18), Color = new Color(0.88f, 0.92f, 0.95f), Wrap = true, Center = true, VCenter = true });
            }
        }

        private static string Prompt(Bind b) => InputReader.Prompt(b);

        /// <summary>Shapes go in picture units (on) or screen pixels (off).</summary>
        private void Pen(bool on) => DrawSetTransform(on ? _picAt : Vector2.Zero, 0f, Vector2.One * (on ? _howScale : 1f));

        /// <summary>A word in a picture, centred on a point in picture units; drawn at its real size so it stays sharp.</summary>
        private void Word(float x, float y, string text, Color c, float size = 14f)
        {
            Pen(false);
            var at = _picAt + new Vector2(x, y) * _howScale;
            Text(R(at.X - 200, at.Y - 20, 400, 40), text, new TextStyle { Size = Mathf.RoundToInt(size * _howScale), Color = c, Bold = true }.Centered());
            Pen(true);
        }

        /// <summary>Seconds into a loop of <paramref name="length"/>.</summary>
        private static float Loop(float length) => (float)(Time.GetTicksMsec() / 1000.0 % length);
        private static float Step(float from, float to, float t) => Mathf.Clamp((t - from) / (to - from), 0f, 1f);

        /// <summary>A jet as a dart: <paramref name="heading"/> in radians, 0 to the right, clockwise.</summary>
        private void Dart(Vector2 at, float heading, Color c, float size = 13f)
        {
            Vector2 P(float x, float y) => at + new Vector2(x, y).Rotated(heading) * size;
            var tip = P(1.2f, 0); var l = P(-0.8f, -0.75f); var notch = P(-0.4f, 0); var rt = P(-0.8f, 0.75f);
            DrawPolyline(new[] { tip, l, notch, rt, tip }, new Color(0, 0, 0, 0.7f), 4f, true);
            DrawColoredPolygon(new[] { tip, l, notch }, c);
            DrawColoredPolygon(new[] { tip, notch, rt }, c.Darkened(0.2f));
        }

        // ---- the pictures

        /// <summary>The SAM ring closing over a fight from above; the jet that stays out is shot down.</summary>
        private void PicRing()
        {
            float t = Loop(8f), close = Step(1f, 5.5f, t);
            var c = new Vector2(PicW / 2f, PicH / 2f);
            const float full = 104f;
            float r = Mathf.Lerp(full, 48f, close);
            // Outside the ring, inside where it began: danger.
            DrawArc(c, (full + r) / 2f, 0, Mathf.Tau, 64, new Color(Warn, 0.22f), Mathf.Max(full - r, 0.1f));
            DrawArc(c, full, 0, Mathf.Tau, 64, new Color(1, 1, 1, 0.15f), 1.5f, true);
            DrawArc(c, r, 0, Mathf.Tau, 64, Amber, 3f, true);
            if (close is > 0f and < 1f)
                for (int i = 0; i < 4; i++)
                {
                    var d = Vector2.FromAngle(Mathf.Pi / 4f + i * Mathf.Pi / 2f);
                    var n = new Vector2(-d.Y, d.X);
                    var tip = c + d * (r + 6);
                    DrawPolyline(new[] { tip + d * 9 + n * 8, tip, tip + d * 9 - n * 8 }, Amber, 3f, true);
                }
            float a = t * 0.8f;
            Dart(c + Vector2.FromAngle(a) * 27f, a + Mathf.Pi / 2f, BlueJet, 10f);
            Dart(c + Vector2.FromAngle(a + Mathf.Pi) * 27f, a + Mathf.Pi * 1.5f, RedJet, 10f);
            // One red jet stays where it was as the ring passes it.
            var late = c + new Vector2(76f, -28f);
            if (t < 6f) Dart(late, -0.5f, RedJet, 10f);
            else
            {
                float x = 9f;
                DrawLine(late - new Vector2(x, x), late + new Vector2(x, x), Warn, 4f, true);
                DrawLine(late - new Vector2(x, -x), late + new Vector2(x, -x), Warn, 4f, true);
            }
            if (t is > 4f and < 6f) Word(late.X + 62f, late.Y, "GET INSIDE", Warn, 13f);
        }

        /// <summary>The two readings of a donut, drawn with the sizes it has in flight.</summary>
        private void PicDonuts()
        {
            // Speed: one jet's donut filling and emptying between two fixed ones.
            float[] x = { 130f, 235f, 340f };
            float sweep = 0.5f - 0.5f * Mathf.Cos(Loop(5f) / 5f * Mathf.Tau);
            Word(45f, 52f, "SPEED", Colors.White, 15f);
            float[] fill = { 0.08f, sweep, 1f };
            for (int i = 0; i < 3; i++) SpeedDonut(new Vector2(x[i], 45f), 22f, fill[i], RedJet, false, 1f);
            Word(x[0], 86f, "slow", Dim);
            Word(x[2], 86f, "fast", Dim);
            DrawLine(new Vector2(20, 105), new Vector2(PicW - 20, 105), new Color(1, 1, 1, 0.12f), 1f);
            // Distance: the sizes at three distances, the picked one in white.
            Word(45f, 158f, "DISTANCE", Colors.White, 15f);
            float[] nm = { DonutSize.FarNm, Mathf.Sqrt(DonutSize.FarNm * DonutSize.NearNm), DonutSize.NearNm };
            for (int i = 0; i < 3; i++)
            {
                SpeedDonut(new Vector2(x[i], 152f), Mathf.Min(DonutSize.Radius(nm[i] * Conv.NauticalMile), 38f), 0.6f, RedJet, i == 1, 1f);
                Word(x[i], 206f, $"{nm[i]:0.#} NM", Dim);
            }
        }

        /// <summary>
        /// The two ways a fight goes after the pass (from the owner's pictures): both turn to the same side, one circle, and
        /// meet nose to nose; or to opposite sides, two circles, each after the other's tail. The picked jet's is in green.
        /// </summary>
        private void PicCircles()
        {
            const float run = 92f, speed = 66f; // the straight way in, and picture units a second
            float t = Loop(6.5f);
            Flow(105f, 148f, 50f, false, "ONE CIRCLE", AircraftType.RadiusJet);
            Flow(315f, 92f, 36f, true, "TWO CIRCLE", AircraftType.RateJet);
            DrawLine(new Vector2(PicW / 2f, 10f), new Vector2(PicW / 2f, 208f), new Color(1, 1, 1, 0.12f), 1f);

            void Flow(float cx, float y, float r, bool two, string name, AircraftType suits)
            {
                float round = Mathf.DegToRad(two ? 300f : 160f);
                float d = Mathf.Min(t * speed, run + round * r);
                Fly(1f, -1f, y + 3f, BlueJet);
                Fly(-1f, two ? 1f : -1f, y - 3f, RedJet);
                bool yours = Root.PlayerJet == suits;
                Word(cx, 184f, name, yours ? Good : Colors.White, 16f);
                Word(cx, 206f, suits == AircraftType.RadiusJet ? "radius jet's fight" : "rate jet's fight", yours ? Good : Dim, 14f);

                // side: 1 comes in from the left, -1 from the right; turn: -1 goes up the picture, 1 down.
                void Fly(float side, float turn, float lane, Color c)
                {
                    Vector2 At(float along)
                    {
                        if (along <= run) return new Vector2(cx - side * (run - along), lane);
                        float a = (along - run) / r;
                        return new Vector2(cx + side * Mathf.Sin(a) * r, lane + turn * (1f - Mathf.Cos(a)) * r);
                    }
                    var path = new Vector2[Mathf.Max(2, Mathf.CeilToInt(d / 4f) + 1)];
                    for (int i = 0; i < path.Length; i++) path[i] = At(d * i / (path.Length - 1));
                    DrawPolyline(path, new Color(c, 0.75f), 3f, true);
                    float on = Mathf.Max(d - run, 0f) / r;
                    Dart(At(d), new Vector2(side * Mathf.Cos(on), turn * Mathf.Sin(on)).Angle(), c, 12f);
                }
            }
        }

        /// <summary>Behind an enemy, the threat bar filling to a shot; no shot from in front of its wings.</summary>
        private void PicMissile()
        {
            var th = WeaponDefs.Threat;
            var foe = new Vector2(262f, 80f);
            float t = Loop(6f);
            // Where threat builds: brightest dead astern, nothing ahead of the wings.
            const int slices = 24;
            for (int i = 0; i < slices; i++)
            {
                float a0 = Mathf.Pi / 2f + i * Mathf.Pi / slices, mid = a0 + Mathf.Pi / slices / 2f;
                float share = 1f - Mathf.Abs(mid - Mathf.Pi) / (Mathf.Pi / 2f);
                DrawColoredPolygon(new[] { foe, foe + Vector2.FromAngle(a0) * 78f, foe + Vector2.FromAngle(a0 + Mathf.Pi / slices) * 78f }, new Color(Good, 0.05f + 0.4f * share));
            }
            DrawArc(foe, 78f, -Mathf.Pi / 2f, Mathf.Pi / 2f, 32, new Color(1, 1, 1, 0.14f), 1.5f, true);
            Word(foe.X + 122f, foe.Y, "no shot\nfrom here", Dim, 14f);
            // You, swinging in behind it.
            float slide = Mathf.SmoothStep(0f, 1f, Step(0f, 1f, t));
            var me = new Vector2(62f, Mathf.Lerp(150f, foe.Y, slide));
            float toFoe = (foe - me).Angle(), aim = Mathf.Lerp(-0.9f, 0f, slide) + toFoe * slide;
            float cone = Mathf.DegToRad(th.Cone);
            DrawColoredPolygon(new[] { me, me + Vector2.FromAngle(aim - cone) * 205f, me + Vector2.FromAngle(aim + cone) * 205f }, new Color(BlueJet, 0.16f));
            Dart(me, aim, BlueJet);
            // The bar, as the HUD draws it: amber, green past the mark. Filled here in 3 s to the mark and a bit past.
            float built = th.ShotLine * 1.9f * Step(1f, 4.4f, t);
            bool good = built >= th.ShotLine;
            const float fireAt = 4.6f;
            float fly = Step(fireAt, 5.5f, t);
            if (fly < 1f) Dart(foe, 0f, RedJet);
            else
            {
                DrawCircle(foe, 20f, new Color(1f, 0.7f, 0.25f, 0.9f - Step(5.5f, 6f, t) * 0.7f));
                DrawCircle(foe, 11f, new Color(1f, 0.95f, 0.75f, 0.9f - Step(5.5f, 6f, t) * 0.7f));
            }
            if (built > 0f && fly < 1f)
            {
                float b = Mathf.Lerp(34f, 19f, Mathf.Min(built / th.ShotLine, 1f));
                Box(R(foe.X - b, foe.Y - b, b * 2, b * 2), good ? Warn : Amber, good ? 3 : 1.5f);
            }
            if (fly is > 0f and < 1f)
            {
                var m = me.Lerp(foe, fly);
                DrawLine(me, m, new Color(1, 1, 1, 0.45f), 4f, true);
                DrawCircle(m, 4f, Colors.White);
            }
            var bar = R(80f, 184f, 260f, 13f);
            float mark = bar.Position.X + bar.Size.X * th.ShotLine / (th.ShotLine * 2f);
            Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(R(bar.Position.X, bar.Position.Y, bar.Size.X * built / (th.ShotLine * 2f), bar.Size.Y), good ? HudGreen : Amber);
            Fill(R(mark - 1.5f, bar.Position.Y - 6, 3, bar.Size.Y + 12), Colors.White);
            if (good) Word(380f, bar.GetCenter().Y, "FIRE", HudGreen, 18f);
        }

        /// <summary>The nose coming onto the lead pip, and rounds going out once it is there.</summary>
        private void PicGun()
        {
            float t = Loop(5f);
            var foe = new Vector2(Mathf.Lerp(90f, 250f, t / 5f), 82f - 18f * Mathf.Sin(t / 5f * Mathf.Pi));
            var pip = foe + new Vector2(76f, -10f);
            float lag = 1f - Mathf.SmoothStep(0f, 1f, Step(0.4f, 2.2f, t));
            var nose = pip + new Vector2(-70f, 62f) * lag;
            bool on = lag < 0.02f;
            DrawDashedLine(foe + new Vector2(18, -2), pip - new Vector2(12, 0), new Color(1, 1, 1, 0.3f), 2f, 6f);
            if (on)
                for (int i = 0; i < 6; i++) // tracers from the jet below to the pip, small as they go
                {
                    float f = (Loop(0.4f) / 0.4f + i) / 6f;
                    var from = new Vector2(PicW / 2f, PicH + 4f);
                    DrawLine(from.Lerp(pip, f), from.Lerp(pip, Mathf.Min(f + 0.07f, 1f)), new Color(1f, 0.85f, 0.4f), Mathf.Lerp(5f, 1.5f, f), true);
                }
            Dart(foe, -0.12f, RedJet, 17f);
            if (on && Loop(0.25f) < 0.12f) DrawCircle(foe + new Vector2(6, 0), 5f, new Color(1f, 0.9f, 0.6f));
            Color c = on ? HudGreen : Amber;
            Circle(pip, 12f, c, 2.5f);
            DrawCircle(pip, 2f, c);
            // The nose mark of the flight HUD.
            DrawLine(nose - new Vector2(17, 0), nose - new Vector2(6, 0), HudGreen, 2.5f, true);
            DrawLine(nose + new Vector2(6, 0), nose + new Vector2(17, 0), HudGreen, 2.5f, true);
            if (!on) Word(nose.X, nose.Y + 20f, "your nose", HudGreen, 13f);
            Word(pip.X + 10f, pip.Y - 28f, "aim here", c, 13f);
        }

        /// <summary>A missile on you: the turn and the flares taking its bar to nothing just before it arrives.</summary>
        private void PicDefend()
        {
            float t = Loop(6f);
            const float impact = 4.6f, gone = 4f;
            // You, coming straight in from the left and then round a hard turn; the missile behind on the same path.
            Vector2 Path(float d, out float heading)
            {
                const float straight = 150f, r = 52f;
                if (d < straight) { heading = 0f; return new Vector2(40f + d, 132f); }
                float a = (d - straight) / r;
                heading = -a;
                return new Vector2(190f, 132f - r) + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
            }
            float mine = 62f * Mathf.Min(t, 6f);
            for (int i = 1; i <= 14; i++) // the turn's trail
            {
                float d = mine - i * 7f;
                if (d > 0f) DrawCircle(Path(d, out _), 1.6f, new Color(BlueJet, 0.6f * (1f - i / 15f)));
            }
            float flareFrom = 2.6f;
            for (int i = 0; i < 9; i++) // flares hang where they were dropped
            {
                float born = flareFrom + i * 0.15f, age = t - born;
                if (age is < 0f or > 1.6f) continue;
                var at = Path(62f * born, out float h) + Vector2.FromAngle(h + Mathf.Pi + (i % 3 - 1) * 0.7f) * (12f + 26f * Mathf.Sqrt(age));
                float glow = 1f - age / 1.6f;
                DrawCircle(at, 7f, new Color(1f, 0.6f, 0.2f, 0.35f * glow));
                DrawCircle(at, 3.2f, new Color(1f, 0.95f, 0.8f, glow));
            }
            // It closes until the lock breaks, then flies straight on.
            float gap = Mathf.Lerp(170f, 44f, Mathf.Min(t, gone) / gone);
            var tail = Path(62f * Mathf.Min(t, gone) - gap, out float mh);
            if (62f * Mathf.Min(t, gone) - gap < 0f) tail = new Vector2(40f + 62f * Mathf.Min(t, gone) - gap, 132f);
            if (t > gone) tail += Vector2.FromAngle(mh) * 130f * (t - gone);
            if (tail.X is > 4f and < PicW - 4f && tail.Y > 4f)
            {
                DrawLine(tail, tail - Vector2.FromAngle(mh) * 22f, new Color(1, 1, 1, 0.5f), 4f, true);
                DrawCircle(tail, 4.5f, Warn);
                if (t < gone) Diamond(tail, 9f, Warn);
            }
            var me = Path(mine, out float mineHeading);
            Dart(me, mineHeading, BlueJet);
            // Its bar and the clock, both running to the left end.
            var bar = R(60f, 186f, 300f, 13f);
            float threat = t < 1f ? 0.8f - 0.05f * t : t < flareFrom ? Mathf.Lerp(0.75f, 0.52f, Step(1f, flareFrom, t)) : Mathf.Lerp(0.52f, 0f, Step(flareFrom, gone, t));
            float clock = 0.8f * (1f - Step(0f, impact, t));
            if (t < gone) Fill(bar, new Color(1, 1, 1, 0.15f));
            Fill(R(bar.Position.X, bar.Position.Y, bar.Size.X * threat, bar.Size.Y), Warn);
            if (t < gone) Fill(R(bar.Position.X + bar.Size.X * clock - 1.5f, bar.Position.Y - 6, 3, bar.Size.Y + 12), Colors.White);
            else Word(PicW / 2f, bar.GetCenter().Y, "SHAKEN OFF", HudGreen, 16f);
        }

        // ---- the controls

        /// <summary>The controls a first match needs, as key caps: the player's own binds, or the controller's once it is in use.</summary>
        private void DrawControlStrip(Rect2 r)
        {
            Fill(r, new Color(0.03f, 0.06f, 0.09f, 0.82f));
            Box(r, new Color(1f, 1f, 1f, 0.16f), 1);
            bool pad = InputReader.UsingPad;
            var items = new List<(string[] Keys, string Does)>();
            void Add(string does, params Bind[] binds) => items.Add((System.Array.ConvertAll(binds, b => pad ? P(b) : K(b)), does));
            if (pad)
            {
                items.Add((new[] { Keybinds.FlyStickName }, "roll, then pull to turn"));
                items.Add((new[] { Keybinds.ThrottleName }, "power, then burner"));
            }
            else
            {
                Add("roll", Bind.RollLeft, Bind.RollRight);
                Add("pull (turns you)", Bind.PitchUp);
                Add("burner: fast, hot", Bind.Burner);
            }
            Add("slow down", Bind.SlowDown);
            Add("gun", Bind.Gun);
            Add("missile", Bind.Missile);
            Add("flares (hold)", Bind.Flares);
            Add("pick a target", Bind.NextTarget);
            Add("look at it", Bind.LookAtTarget);
            Add("big radar", Bind.Map);

            float cell = r.Size.X / items.Count, k = Mathf.Min(_howScale * 1.05f, cell / 128f);
            var cap = new TextStyle { Size = Mathf.RoundToInt(15 * k), Color = Colors.White, Bold = true }.Centered();
            var does = new TextStyle { Size = Mathf.RoundToInt(13 * k), Color = new Color(0.82f, 0.87f, 0.9f) }.Centered();
            for (int i = 0; i < items.Count; i++)
            {
                var (keys, what) = items[i];
                float cx = r.Position.X + (i + 0.5f) * cell, top = r.Position.Y + r.Size.Y / 2f - 34 * k, h = 32 * k, gap = 5 * k, total = -gap;
                var widths = new float[keys.Length];
                for (int j = 0; j < keys.Length; j++)
                {
                    widths[j] = Mathf.Max(h, _bold.GetStringSize(keys[j], HorizontalAlignment.Left, -1, cap.Size).X + 16 * k);
                    total += widths[j] + gap;
                }
                float x = cx - total / 2f;
                for (int j = 0; j < keys.Length; j++)
                {
                    var box = R(x, top, widths[j], h);
                    Fill(box, new Color(0.20f, 0.24f, 0.29f));
                    Fill(R(x, box.End.Y - 3 * k, widths[j], 3 * k), new Color(0.10f, 0.12f, 0.15f));
                    Box(box, new Color(1, 1, 1, 0.35f), 1);
                    Text(box, keys[j], cap);
                    x += widths[j] + gap;
                }
                Text(R(cx - cell / 2f, top + h + 8 * k, cell, 20 * k), what, does);
            }
        }
    }
}
