using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// The player's own threat (owner, 2026-12-21): a thin arc under the jet's tail that fills from the left as the jet
    /// becomes an easier missile target (<see cref="Aircraft.ThreatOnMe"/>). The tick is the good-shot line, where the
    /// enemy's growl turns to a lock tone: amber short of it, red past it. From the left, not the middle: the burner's
    /// threat alone then shows clear of the flame. No threat, no arc.
    /// </summary>
    public partial class Hud
    {
        private float _threatShown;

        private void DrawThreatArc(Aircraft me)
        {
            // Eased a little: online the number comes in steps, 20 a second.
            _threatShown = Mathf.Lerp(_threatShown, me.ThreatOnMe, 1f - Mathf.Exp(-(float)GetProcessDeltaTime() * 15f));
            if (_threatShown < 0.5f) return;

            var th = WeaponDefs.Threat;
            float full = Mathf.Max(th.MaxBuilt + th.MaxBase, 1f);
            float r = 215 * _scale, half = Mathf.DegToRad(30f), t = 5 * _scale;
            // With the TSD enlarged over the jet, the arc moves into the gap below it.
            var centre = new Vector2(W / 2f, _view.TsdLarge ? H - 40 * _scale - r : H / 2f + 160 * _scale);
            const float down = Mathf.Pi / 2f;
            float left = down + half; // screen y is down, so angles run right to left along the bottom
            float fill = 2f * half * Mathf.Clamp(_threatShown / full, 0f, 1f), line = 2f * half * th.ShotLine / full;
            float alpha = Mathf.Clamp(_threatShown / 5f, 0f, 1f); // fades in and out rather than popping
            Color c = _threatShown >= th.ShotLine ? Warn : Amber;

            DrawArc(centre, r, down - half, down + half, 40, new Color(0, 0, 0, 0.45f * alpha), t + 3 * _scale, true); // dark rim against bright sky
            DrawArc(centre, r, down - half, down + half, 40, new Color(1, 1, 1, 0.22f * alpha), t, true);
            DrawArc(centre, r, left, left - fill, 40, new Color(c, alpha), t, true);
            var d = Vector2.FromAngle(left - line);
            DrawLine(centre + d * (r - 7 * _scale), centre + d * (r + 7 * _scale), new Color(1, 1, 1, 0.9f * alpha), 2.5f * _scale, true);
        }
    }
}
