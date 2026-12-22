using System.Collections.Generic;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Every enemy on the HUD is a ring filled by its speed: empty at its 1 g stall speed, full at its top speed, both
    /// at its present height, weight and stores (owner's pick, 2026-12-17/19). Range in NM beside it is the only number.
    /// The designated enemy's ring is white and heavier, inside four corner brackets.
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

        private void DrawSpeedDonut(Aircraft a, Vector2 sp, float dist, bool designated, bool locked, Color team)
        {
            float f = SpeedFraction(a);
            bool close = dist < 600f; // close in, frame the jet itself
            float r = (designated ? (close ? 34f : 22f) : (close ? 30f : 15f)) * _scale;
            float t = (designated ? 6f : 4f) * _scale;
            Color c = designated ? Designator : team;
            const float top = -Mathf.Pi / 2f;
            DrawArc(sp, r, 0, Mathf.Tau, 48, new Color(0, 0, 0, 0.45f), t + 3 * _scale, true); // dark rim against bright sky
            DrawArc(sp, r, 0, Mathf.Tau, 48, new Color(c, 0.22f), t, true);
            if (f > 0.005f) DrawArc(sp, r, top, top + f * Mathf.Tau, Mathf.Max(4, (int)(48 * f)), c, t, true);
            float textX = sp.X + r + t + 6 * _scale;
            if (designated)
            {
                // The designation cue: corner brackets round the ring, like a target designator box with its sides cut away.
                float b = r + t + 7 * _scale, l = 10 * _scale;
                foreach (var (sx, sy) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    var corner = sp + new Vector2(sx * b, sy * b);
                    DrawPolyline(new[] { corner - new Vector2(0, sy * l), corner, corner - new Vector2(sx * l, 0) }, new Color(0, 0, 0, 0.5f), 5f * _scale);
                    DrawPolyline(new[] { corner - new Vector2(0, sy * l), corner, corner - new Vector2(sx * l, 0) }, Designator, 2.5f * _scale);
                }
                textX = sp.X + b + 8 * _scale;
            }
            string range = Conv.Nm(dist);
            Text(R(textX, sp.Y - (designated ? 12 : 8) * _scale, 140 * _scale, 24 * _scale), locked ? $"<b>{range}</b>" : range,
                 designated ? _label.With(Designator) : _small.With(team));
        }
    }
}
