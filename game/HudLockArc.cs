using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// What makes the player a target (owner, 2026-12-21 and 2026-12-24): a thin red arc under the jet's tail that fills from the
    /// left with the most lock a seen enemy has on us (<see cref="Aircraft.LockOnMe"/>), and an orange line outside it with our
    /// heat, which makes that lock build faster. From the left, not the middle: it then shows clear of the flame. Neither, no arc.
    /// </summary>
    public partial class Hud
    {
        private float _lockOnMeShown;

        private void DrawLockArc(Aircraft me)
        {
            // Eased a little: online the number comes in steps, 20 a second.
            _lockOnMeShown = Mathf.Lerp(_lockOnMeShown, me.LockOnMe, 1f - Mathf.Exp(-(float)GetProcessDeltaTime() * 15f));
            var k = WeaponDefs.Lock;
            float heat = Mathf.Clamp((me.Heat - 1f) / Mathf.Max(k.MaxHeat - 1f, 0.01f), 0f, 1f);
            float alpha = Mathf.Clamp(Mathf.Max(_lockOnMeShown / 5f, heat * 20f), 0f, 1f); // fades in and out rather than popping
            if (alpha < 0.1f) return;

            float r = 215 * _scale, half = Mathf.DegToRad(30f), t = 5 * _scale;
            // With the TSD enlarged over the jet, the arc moves into the gap below it.
            var centre = new Vector2(W / 2f, _view.TsdLarge ? H - 40 * _scale - r : H / 2f + 160 * _scale);
            const float down = Mathf.Pi / 2f;
            float left = down + half; // screen y is down, so angles run right to left along the bottom
            float fill = 2f * half * Mathf.Clamp(_lockOnMeShown / Mathf.Max(k.Max, 1f), 0f, 1f);

            DrawArc(centre, r, down - half, down + half, 40, new Color(0, 0, 0, 0.45f * alpha), t + 3 * _scale, true); // dark rim against bright sky
            DrawArc(centre, r, down - half, down + half, 40, new Color(1, 1, 1, 0.22f * alpha), t, true);
            if (fill > 0.001f) DrawArc(centre, r, left, left - fill, 40, new Color(Warn, alpha), t, true);
            if (heat > 0.001f) DrawArc(centre, r + 7 * _scale, left, left - 2f * half * heat, 40, new Color(1f, 0.6f, 0.15f, alpha), 2.5f * _scale, true);
        }
    }
}
