using System.Collections.Generic;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The cartoon theme's flying overlay (<see cref="GameTheme"/>): no instruments and no sensors. The path caret (where you
    /// are going) and the line auto-fly is flying, every other aircraft marked whether or not anyone sees it, and the energy
    /// bars: yours and your target's on one scale, each split into height (potential) and speed (kinetic).
    /// </summary>
    public partial class Hud
    {
        private static readonly Color Ink = new Color(1f, 1f, 1f, 0.9f);
        private static readonly Color Sweet = new Color(0.45f, 1f, 0.55f);
        private static readonly Color Spend = new Color(1f, 0.69f, 0.31f);
        private static readonly Color HeightColour = new Color(0.36f, 0.62f, 1f);
        private static readonly Color SpeedColour = new Color(1f, 0.62f, 0.22f);
        private const float EnergyScale = 12000f; // m of energy height across the bar

        private struct EnergyTrend { public float Time, E, Rate; }
        private readonly Dictionary<int, EnergyTrend> _trends = new Dictionary<int, EnergyTrend>();

        private void DrawCartoonFlight(World w, Aircraft me, Vector3 mePos)
        {
            Vector3 path = me.Velocity.G();
            if (path.LengthSquared() > 1f && Project(mePos + path.Normalized() * 600f, out var pp))
            {
                float s = 9 * _scale;
                DrawPolyline(new[] { pp + new Vector2(-s, s * 0.6f), pp + new Vector2(0, -s * 0.6f), pp + new Vector2(s, s * 0.6f) }, Ink, 3f, true);
                if (w.Time < Root.HitMarkerUntil) Circle(pp, 26 * _scale, Colors.White, 3);
            }
            var pilot = Root.Pilot;
            if (pilot != null && pilot.Auto && Project(mePos + pilot.Commanded.G() * 600f, out var cp))
                Circle(cp, 7 * _scale, pilot.SpendTurn ? Spend : Sweet, 2f); // the line auto-fly is turning to

            Aircraft target = DrawCartoonMarks(w, me, mePos);
            DrawShot(w, me);
            DrawGunPipper(w, me, mePos);
            DrawThreat(w, me);
            DrawEnergy(w, me, target);
        }

        /// <summary>Every other aircraft, seen or not, from <paramref name="me"/>'s side; returns the player's target if drawn.</summary>
        private Aircraft DrawCartoonMarks(World w, Aircraft me, Vector3 mePos)
        {
            Aircraft target = null;
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == me) continue;
                Vector3 p = Root.InterpPosition(a);
                Color col = Visuals.TeamColor(a.Team);
                float dist = p.DistanceTo(mePos);
                bool friendly = a.Team == me.Team, chased = me == Root.Player && a.Id == Root.DesignatedId;
                if (chased) target = a;
                if (Project(p, out var sp))
                {
                    float s = Mathf.Max((chased ? 16f : 10f) * _scale, dist < 800f ? 26f * _scale : 0f);
                    if (friendly) Diamond(sp, 6 * _scale, col);
                    else Box(R(sp.X - s, sp.Y - s, s * 2, s * 2), chased ? Colors.White : col, chased ? 3 : 2);
                    string tag = friendly ? a.Name : $"{dist / 1000f:0.0} km{(chased ? "  TARGET" : "")}";
                    Text(R(sp.X + s + 6 * _scale, sp.Y - 9 * _scale, 220 * _scale, 20 * _scale), tag, _small.With(chased ? Colors.White : col));
                }
                else if (!friendly)
                {
                    Vector3 local = Root.Cam.GlobalTransform.AffineInverse() * p;
                    Vector2 dir = new Vector2(local.X, -local.Y).Normalized();
                    var ep = new Vector2(W, H) / 2f + dir * Mathf.Min(W, H) * 0.42f;
                    Vector2 n = dir * (chased ? 18 : 14) * _scale, t = new Vector2(-dir.Y, dir.X) * 9 * _scale;
                    DrawColoredPolygon(new[] { ep + n, ep - n * 0.4f + t, ep - n * 0.4f - t }, chased ? Colors.White : col);
                }
            }
            return target;
        }

        /// <summary>The controls, in one line under the score (the realistic help sits where the energy bars are).</summary>
        private void DrawCartoonHelp()
        {
            string Key(Bind b, string pad) => InputReader.Prompt(K(b), pad);
            string fly = Root.AutoFly
                ? $"Auto-fly chases the TARGET at the sustained turn · mouse or stick: nudge · hold {Key(Bind.PullToLimit, "LB")}: cash in energy"
                : $"Manual: fly it yourself · hold {Key(Bind.PullToLimit, "LB")}: pull past the buffet";
            Text(R(0, 52 * _scale, W, 20 * _scale),
                $"<color=#ffffff>{fly} · {Key(Bind.NextTarget, "RB")}: pick a target (past the last: manual) · {Key(Bind.Gun, "A")}: guns · " +
                $"{Key(Bind.Missile, "B")}: missile · {Key(Bind.Flares, "LT")}: flares · {Key(Bind.Help, "Back")}: hide</color>", _small.With(Ink).Centered());
        }

        /// <summary>Energy height (m): the height the aircraft could reach by trading all its speed, h + v²/2g.</summary>
        private static float EnergyHeight(Aircraft a) => a.Altitude + a.Speed * a.Speed / (2f * SimMath.G);

        /// <summary>Energy gained (+) or spent (-), m of energy height a second, smoothed over about half a second.</summary>
        private float Trend(World w, Aircraft a)
        {
            float e = EnergyHeight(a);
            if (!_trends.TryGetValue(a.Id, out var t) || w.Time < t.Time || w.Time - t.Time > 1f)
                t = new EnergyTrend { Time = w.Time, E = e };
            float dt = w.Time - t.Time;
            if (dt > 0.05f)
            {
                t.Rate = Mathf.Lerp(t.Rate, (e - t.E) / dt, 1f - Mathf.Exp(-dt / 0.5f));
                t.Time = w.Time;
                t.E = e;
            }
            _trends[a.Id] = t;
            return t.Rate;
        }

        /// <summary>
        /// The energy bars. Height (blue) then speed (orange), on one fixed scale so two bars compare at a glance. The green
        /// tick is where the speed would be the best-turn speed: speed short of it is slow, past it is fast. Chevrons after
        /// the bar show energy coming in (green, right) or being spent (orange, left).
        /// </summary>
        private void DrawEnergy(World w, Aircraft me, Aircraft target)
        {
            float bw = 520 * _scale, x0 = (W - bw) / 2f;
            float y0 = H - (target != null ? 96 : 70) * _scale;
            var pilot = Root.Pilot;
            bool spend = pilot != null && pilot.SpendTurn;
            // A dark panel behind the bars: the ground below is bright.
            Fill(R(x0 - 100 * _scale, y0 - 32 * _scale, bw + 160 * _scale, (target != null ? 76 : 52) * _scale), new Color(0.05f, 0.07f, 0.12f, 0.55f));
            string mode = !Root.AutoFly ? $"<color=#ffffff><b>MANUAL</b></color>   <color=#aaaaaa>{InputReader.Prompt(K(Bind.NextTarget), "RB")}: pick a target to auto-fly</color>"
                : spend ? $"<color=#ffb050><b>CASHING IN</b>  max turn, spending energy for position</color>"
                : $"<color=#73ff8c><b>SUSTAINED TURN</b>  keeping energy</color>   <color=#aaaaaa>hold {InputReader.Prompt(K(Bind.PullToLimit), "LB")}: cash in</color>";
            Text(R(0, y0 - 26 * _scale, W, 20 * _scale), mode, _small.With(Ink).Centered());
            EnergyBar(w, me, x0, y0, bw, 18 * _scale, 1f);
            Text(R(x0 - 90 * _scale, y0 + 1 * _scale, 84 * _scale, 18 * _scale), "you", _small.With(Ink));
            if (target != null)
            {
                float ty = y0 + 30 * _scale;
                EnergyBar(w, target, x0, ty, bw, 11 * _scale, 0.75f);
                Text(R(x0 - 90 * _scale, ty - 3 * _scale, 84 * _scale, 18 * _scale), target.Name, _small.With(Visuals.TeamColor(target.Team)));
            }
        }

        private void EnergyBar(World w, Aircraft a, float x0, float y0, float bw, float bh, float alpha)
        {
            float px = bw / EnergyScale;
            float h = Mathf.Clamp(a.Altitude, 0f, EnergyScale), k = a.Speed * a.Speed / (2f * SimMath.G);
            float hw = h * px, kw = Mathf.Min(k * px, bw - hw);
            Fill(R(x0, y0, bw, bh), new Color(0f, 0f, 0f, 0.35f * alpha));
            Fill(R(x0, y0, hw, bh), new Color(HeightColour, alpha));
            Fill(R(x0 + hw, y0, kw, bh), new Color(SpeedColour, alpha));
            Box(R(x0, y0, bw, bh), new Color(1f, 1f, 1f, 0.35f * alpha), 1);

            float best = a.BestTurnSpeed;
            float tick = x0 + Mathf.Min(hw + best * best / (2f * SimMath.G) * px, bw);
            Fill(R(tick - 1.5f * _scale, y0 - 4 * _scale, 3 * _scale, bh + 8 * _scale), new Color(Sweet, alpha));

            float rate = Trend(w, a);
            int n = Mathf.Abs(rate) < 8f ? 0 : Mathf.Abs(rate) < 40f ? 1 : Mathf.Abs(rate) < 120f ? 2 : 3;
            float cx = x0 + hw + kw, cy = y0 + bh / 2f, c = bh * 0.45f;
            for (int i = 0; i < n; i++)
            {
                float dir = Mathf.Sign(rate), x = cx + 6 * _scale + i * 9 * _scale; // spending points back at the bar
                var tip = new Vector2(dir > 0f ? x + c : x, cy);
                var back = dir > 0f ? x : x + c;
                DrawPolyline(new[] { new Vector2(back, cy - c), tip, new Vector2(back, cy + c) }, new Color(dir > 0f ? Sweet : Spend, alpha), 2.5f, true);
            }
        }
    }
}
