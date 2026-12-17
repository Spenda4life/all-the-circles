using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// EXPERIMENT (branch experiment/speed-donut): the designated enemy as a ring filled by its speed instead of the box
    /// with Mach and altitude. Empty = its 1 g stall speed, full = its top speed, both at its present height, weight
    /// and stores (owner's pick, 2026-12-17). Range stays on the right. Key 4 swaps between this and the box.
    /// </summary>
    public partial class Hud
    {
        public static bool SpeedDonut = true;
        private readonly EmDiagram _donutEm = new EmDiagram();

        private void DrawSpeedDonut(Aircraft a, Vector2 sp, float dist)
        {
            var em = EmDiagram.For(a.Body, _donutEm);
            float span = Mathf.Max(em.TopSpeed - em.StallSpeed, 1f);
            float f = Mathf.Clamp((a.Speed - em.StallSpeed) / span, 0f, 1f);
            float r = (dist < 600f ? 34f : 22f) * _scale, t = 6f * _scale;
            const float top = -Mathf.Pi / 2f;
            DrawArc(sp, r, 0, Mathf.Tau, 64, new Color(0, 0, 0, 0.45f), t + 3 * _scale, true); // dark rim against bright sky
            DrawArc(sp, r, 0, Mathf.Tau, 64, new Color(1, 1, 1, 0.2f), t, true);
            if (f > 0.005f) DrawArc(sp, r, top, top + f * Mathf.Tau, Mathf.Max(4, (int)(64 * f)), Designator, t, true);
            Text(R(sp.X + r + t + 6 * _scale, sp.Y - 12 * _scale, 120 * _scale, 24 * _scale), Conv.Nm(dist), _label.With(Designator));
        }
    }
}
