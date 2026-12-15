using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The cartoon theme's flying overlay (<see cref="GameTheme"/>): no instruments and no sensors. The aim circle (where you
    /// asked to go) and the path caret (where you are going), every other aircraft marked whether or not anyone sees it,
    /// and one energy gauge: speed against the best-turn speed, with the turn you are flying now as rate and radius.
    /// </summary>
    public partial class Hud
    {
        private static readonly Color Ink = new Color(1f, 1f, 1f, 0.9f);
        private static readonly Color Sweet = new Color(0.45f, 1f, 0.55f);

        private void DrawCartoonFlight(World w, Aircraft me, Vector3 mePos)
        {
            // The aim is the middle of the screen (AimCamera looks along it); the caret is the flight path.
            Vector2 mid = new Vector2(W, H) / 2f;
            Circle(mid, 16 * _scale, Ink, 2f);
            Vector3 path = me.Velocity.G();
            if (path.LengthSquared() > 1f && Project(mePos + path.Normalized() * 600f, out var pp))
            {
                float s = 9 * _scale;
                DrawPolyline(new[] { pp + new Vector2(-s, s * 0.6f), pp + new Vector2(0, -s * 0.6f), pp + new Vector2(s, s * 0.6f) }, Ink, 3f, true);
            }
            if (w.Time < Root.HitMarkerUntil) Circle(mid, 26 * _scale, Colors.White, 3);

            foreach (var a in w.Aircraft)
            {
                if (!a.Alive || a == me) continue;
                Vector3 p = Root.InterpPosition(a);
                Color col = Visuals.TeamColor(a.Team);
                float dist = p.DistanceTo(mePos);
                bool friendly = a.Team == me.Team;
                if (Project(p, out var sp))
                {
                    float s = Mathf.Max(10f * _scale, dist < 800f ? 26f * _scale : 0f);
                    if (friendly) Diamond(sp, 6 * _scale, col);
                    else Box(R(sp.X - s, sp.Y - s, s * 2, s * 2), col, 2);
                    // Its energy at a glance: how far it is from its own best-turn speed.
                    string tag = friendly ? a.Name : $"{dist / 1000f:0.0} km  {EnergyWord(a)}";
                    Text(R(sp.X + s + 6 * _scale, sp.Y - 9 * _scale, 220 * _scale, 20 * _scale), tag, _small.With(col));
                }
                else if (!friendly)
                {
                    Vector3 local = Root.Cam.GlobalTransform.AffineInverse() * p;
                    Vector2 dir = new Vector2(local.X, -local.Y).Normalized();
                    var ep = mid + dir * Mathf.Min(W, H) * 0.42f;
                    Vector2 n = dir * 14 * _scale, t = new Vector2(-dir.Y, dir.X) * 9 * _scale;
                    DrawColoredPolygon(new[] { ep + n, ep - n * 0.4f + t, ep - n * 0.4f - t }, col);
                }
            }

            DrawLockRing(w, me, mid);
            DrawGunPipper(w, me, mePos);
            DrawEnergyGauge(me);
        }

        private static string EnergyWord(Aircraft a)
        {
            float r = a.Speed / Mathf.Max(a.BestTurnSpeed, 1f);
            return r < 0.8f ? "slow" : r > 1.25f ? "fast" : "turning";
        }

        /// <summary>
        /// Speed against the best-turn speed (the middle mark): there the rate turn is quickest. The radius turn (Ctrl or LB)
        /// tightens the circle and pulls the needle left; unloading, diving and the burner push it right.
        /// </summary>
        private void DrawEnergyGauge(Aircraft me)
        {
            float best = Mathf.Max(me.BestTurnSpeed, 1f);
            float gw = 420 * _scale, gh = 14 * _scale;
            float x0 = (W - gw) / 2f, y0 = H - 70 * _scale;
            Fill(R(x0, y0, gw, gh), new Color(0f, 0f, 0f, 0.35f));
            float sweet = 0.5f * gw; // the scale runs from standing still to twice the best-turn speed
            float band = 0.1f * gw;  // within 20% of it
            Fill(R(x0 + sweet - band, y0, band * 2, gh), new Color(Sweet.R, Sweet.G, Sweet.B, 0.35f));
            Fill(R(x0 + sweet - 1.5f * _scale, y0 - 4 * _scale, 3 * _scale, gh + 8 * _scale), Sweet);
            float k = Mathf.Clamp(me.Speed / (2f * best), 0f, 1f);
            float nx = x0 + k * gw;
            DrawColoredPolygon(new[] { new Vector2(nx, y0 - 2 * _scale), new Vector2(nx - 8 * _scale, y0 - 14 * _scale), new Vector2(nx + 8 * _scale, y0 - 14 * _scale) }, Ink);
            Fill(R(nx - 1.5f * _scale, y0, 3 * _scale, gh), Ink);
            Text(R(x0 - 90 * _scale, y0 - 3 * _scale, 84 * _scale, 20 * _scale), "slow", _small.With(Ink));
            Text(R(x0 + gw + 8 * _scale, y0 - 3 * _scale, 84 * _scale, 20 * _scale), "fast", _small.With(Ink));

            // The turn being flown, from the path's curvature (as TurnRings draws it).
            var v = me.Velocity;
            float speed = Mathf.Max(v.Length(), 1f);
            var along = v / speed;
            var across = me.Acceleration - along * System.Numerics.Vector3.Dot(along, me.Acceleration);
            float pull = across.Length();
            float rate = Mathf.RadToDeg(pull / speed);
            string turn = rate < 3f ? "straight" : $"{rate:0} °/s  ·  {speed * speed / Mathf.Max(pull, 1e-3f):0} m circle";
            bool radius = Root.Pilot != null && Root.Pilot.AimRadius;
            string mode = radius ? "<color=#ffb050>RADIUS</color>" : "<color=#73ff8c>RATE</color>";
            string burner = me.Body.Burner ? "  ·  <color=#ffb050>BURNER</color>" : "";
            Text(R(0, y0 + gh + 6 * _scale, W, 22 * _scale), $"{mode}  ·  {turn}  ·  {me.Altitude:0} m{burner}", _small.With(Ink).Centered());
        }
    }
}
