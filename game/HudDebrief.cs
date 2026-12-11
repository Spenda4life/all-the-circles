using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>The debrief viewer's controls (issue #137): the timeline, play and pause, the speeds, the cameras and the way back.</summary>
    public partial class Hud
    {
        private static readonly string[] CameraNames = { "Free", "Follow", "Top-down" };

        private void DrawDebrief()
        {
            var screen = Root.DebriefView;
            float cx = W / 2f, cy = H / 2f;
            if (screen.State == DebriefScreen.Status.Preparing)
            {
                Fill(R(0, cy - 50 * _scale, W, 100 * _scale), new Color(0, 0, 0, 0.55f));
                Text(R(0, cy - 40 * _scale, W, 44 * _scale), "DEBRIEF", _big);
                Text(R(0, cy + 8 * _scale, W, 30 * _scale), $"<color=#cccccc>Preparing the debrief: playing the match through once · {screen.Waited:0.0} s</color>", _labelCenter);
                return;
            }
            if (screen.State == DebriefScreen.Status.Failed)
            {
                Fill(R(0, cy - 90 * _scale, W, 180 * _scale), new Color(0, 0, 0, 0.6f));
                Text(R(0, cy - 80 * _scale, W, 44 * _scale), "DEBRIEF", _big);
                Text(R(cx - 400 * _scale, cy - 30 * _scale, 800 * _scale, 60 * _scale), $"<color=#ffcc66>Couldn't open it: {screen.Error}</color>", _desc);
                if (Button(R(cx - 100 * _scale, cy + 40 * _scale, 200 * _scale, 40 * _scale), $"Back ({InputReader.Prompt("Esc", "Back")})", _buttonCenter)) _pending = Root.CloseDebrief;
                return;
            }
            var p = screen.Player;
            if (p == null) return;
            var d = p.Debrief;

            // Top: what is on screen.
            Fill(R(0, 0, W, 40 * _scale), new Color(0, 0, 0, 0.45f));
            string winner = d.Winner < 0 ? "no winner" : $"{World.TeamName(d.Winner)} team won";
            Text(R(12 * _scale, 8 * _scale, W / 2f, 26 * _scale), $"<color=white>DEBRIEF</color>  <color=#cccccc>{d.Jets.Count / 2}v{d.Jets.Count / 2} · {DebriefPlayer.Clock(d.Duration)} · {winner}</color>", _label);
            string cam = CameraNames[(int)p.Camera];
            if (p.Camera == DebriefCamera.Follow && p.FollowJet >= 0)
            {
                var j = d.Jets[p.FollowJet];
                string colour = Visuals.TeamColor(j.Team).Lightened(0.35f).ToHtml(false);
                cam += $": <color=#{colour}>{j.Name}</color>{(p.AliveAt(p.FollowJet, p.Time) ? "" : " (down)")}";
            }
            Text(R(W / 2f, 8 * _scale, W / 2f - 12 * _scale, 26 * _scale), $"<color=white>Camera {cam}</color>", _label);
            if (!d.Held) Text(R(12 * _scale, 44 * _scale, W, 22 * _scale), "<color=#ffcc66>This replay stopped matching the match partway: what follows may differ from what happened.</color>", _small);

            // Bottom: timeline, then the buttons, then the keys.
            float panel = 150 * _scale;
            float top = H - panel;
            Fill(R(0, top, W, panel), new Color(0, 0, 0, 0.55f));
            float x = 20 * _scale, w = W - 40 * _scale;
            float barY = top + 14 * _scale;
            Text(R(x, barY - 4 * _scale, 140 * _scale, 24 * _scale), $"<color=white>{DebriefPlayer.Clock(p.Time)} / {DebriefPlayer.Clock(p.Duration)}</color>", _label);
            var bar = R(x + 150 * _scale, barY, w - 150 * _scale, 18 * _scale);
            Fill(R(bar.Position.X, bar.Position.Y + bar.Size.Y / 2f - 2, bar.Size.X * p.Fraction, 4), HudGreen);
            float f = Slider("debrief-time", bar, p.Fraction, 0f, 1f, out bool dragging);
            if (dragging) p.SeekFraction(f);

            float by = top + 46 * _scale, bh = 36 * _scale;
            float bx = x;
            bool Btn(float width, string text, bool selected = false)
            {
                var r = R(bx, by, width * _scale, bh);
                bx += (width + 8) * _scale;
                return Button(r, text, _buttonCenter, selected);
            }
            if (Btn(56, "|<")) p.Seek(0f);
            if (Btn(70, "-5 s")) p.Step(-DebriefPlayer.StepSeconds);
            if (Btn(110, p.Playing ? "<b>Pause</b>" : "<b>Play</b>", p.Playing)) p.TogglePlay();
            if (Btn(70, "+5 s")) p.Step(DebriefPlayer.StepSeconds);
            bx += 16 * _scale;
            for (int i = 0; i < DebriefPlayer.Speeds.Length; i++)
                if (Btn(58, $"{DebriefPlayer.Speeds[i]:0.##}x", p.SpeedIndex == i)) p.SetSpeed(i);
            bx += 16 * _scale;
            for (int i = 0; i < CameraNames.Length; i++)
                if (Btn(96, CameraNames[i], (int)p.Camera == i)) p.Camera = (DebriefCamera)i;
            if (Btn(44, "<")) p.CycleJet(-1);
            if (Btn(44, ">")) p.CycleJet(1);
            bx = Mathf.Max(bx + 16 * _scale, W - 20 * _scale - 160 * _scale);
            if (Btn(160, $"Back ({InputReader.Prompt("Esc", "Back")})")) _pending = Root.CloseDebrief;

            Text(R(x, top + 96 * _scale, w, 50 * _scale),
                "<color=#cccccc>Space: play, pause · Left, Right: 5 s back, on · [ ]: slower, faster · C: camera · F, Shift+F: next, previous jet · " +
                "right mouse: look or orbit · wheel: zoom (free camera: speed) · W A S D, Q E: move the free camera, Shift: faster · Esc: back</color>", _desc);
        }
    }
}
