using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// How big an enemy's speed donut is for its distance (owner's ask, 2026-12-23): tiny beyond <see cref="FarNm"/>, then
    /// growing to <see cref="NearSize"/> at <see cref="NearNm"/>. Between them the same ratio of distances always gives the
    /// same ratio of sizes, so two donuts compare the same way at any range. Distances in NM, sizes the ring's radius in
    /// pixels on a 1080-line screen; all four are on the F1 menu's Speed donut page.
    /// </summary>
    public static class DonutSize
    {
        public static float FarNm = 5f, FarSize = 5f, NearNm = 0.3f, NearSize = 32f;

        /// <summary>The ring's radius at a distance in metres.</summary>
        public static float Radius(float metres)
        {
            float near = Mathf.Max(NearNm, 0.01f), far = Mathf.Max(FarNm, near * 1.01f);
            float nm = Mathf.Clamp(metres / Conv.NauticalMile, near, far);
            return FarSize * Mathf.Pow(NearSize / FarSize, Mathf.Log(far / nm) / Mathf.Log(far / near));
        }

        /// <summary>How much bigger a donut is than one twice as far away (between the two distances).</summary>
        public static float PerHalving => Radius(NearNm * Conv.NauticalMile) / Radius(2f * NearNm * Conv.NauticalMile);
    }

    public abstract partial class HudCanvas
    {
        /// <summary>The designation's colour: white, apart from the team colours and the seeker's amber.</summary>
        public static readonly Color Designator = new Color(1f, 1f, 1f, 0.95f);

        /// <summary>
        /// A speed donut: ring radius <paramref name="r"/> filled clockwise from the top by <paramref name="fill"/>. The
        /// designated one is white inside four corner brackets, but no bigger, so its size still tells its distance.
        /// </summary>
        protected void SpeedDonut(Vector2 at, float r, float fill, Color team, bool designated, float scale)
        {
            float t = Mathf.Clamp(r * 0.24f, 2.5f * scale, 6f * scale);
            Color c = designated ? Designator : team;
            const float top = -Mathf.Pi / 2f;
            DrawArc(at, r, 0, Mathf.Tau, 48, new Color(0, 0, 0, 0.45f), t + 3 * scale, true); // dark rim against bright sky
            DrawArc(at, r, 0, Mathf.Tau, 48, new Color(c, 0.22f), t, true);
            if (fill > 0.005f) DrawArc(at, r, top, top + fill * Mathf.Tau, Mathf.Max(4, (int)(48 * fill)), c, t, true);
            if (!designated) return;
            // The designation cue: corner brackets round the ring, like a target designator box with its sides cut away.
            float b = Mathf.Max(r + t + 5 * scale, 15 * scale), l = Mathf.Min(10 * scale, b * 0.5f);
            foreach (var (sx, sy) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
            {
                var corner = at + new Vector2(sx * b, sy * b);
                var bracket = new[] { corner - new Vector2(0, sy * l), corner, corner - new Vector2(sx * l, 0) };
                DrawPolyline(bracket, new Color(0, 0, 0, 0.5f), 5f * scale);
                DrawPolyline(bracket, Designator, 2.5f * scale);
            }
        }
    }

    /// <summary>
    /// Every enemy on the HUD is a ring filled by its speed: empty at its 1 g stall speed, full at its top speed, both
    /// at its present height, weight and stores (owner's pick, 2026-12-17/19). Its size is its distance (<see cref="DonutSize"/>),
    /// for comparing two at a glance; no number: the range itself is read off the TSD's rings (owner's ask, 2026-12-22).
    /// </summary>
    public partial class Hud
    {
        private readonly EmDiagram _donutEm = new EmDiagram();
        private readonly Dictionary<int, (double At, float Stall, float Top)> _donutSpan = new Dictionary<int, (double, float, float)>();
        private const double DonutSpanEvery = 0.5; // s: stall and top speed change slowly (height, weapons), the diagram is not free

        /// <summary>Fill of the ring, 0 at the jet's stall speed to 1 at its top speed.</summary>
        private float SpeedFraction(Aircraft a)
        {
            double now = _view.World.Time;
            if (!_donutSpan.TryGetValue(a.Id, out var span) || now - span.At > DonutSpanEvery || now < span.At)
            {
                var em = EmDiagram.For(a.Body, _donutEm);
                span = (now, em.StallSpeed, em.TopSpeed);
                _donutSpan[a.Id] = span;
            }
            return Mathf.Clamp((a.Speed - span.Stall) / Mathf.Max(span.Top - span.Stall, 1f), 0f, 1f);
        }

        private void DrawSpeedDonut(Aircraft a, Vector2 sp, float dist, bool designated, Color team) =>
            SpeedDonut(sp, DonutSize.Radius(dist) * _scale, SpeedFraction(a), team, designated, _scale);
    }
}
