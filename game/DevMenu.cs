using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>Dev mode: sliders for every tunable number. Opens from the start or pause menu, or with F1.</summary>
    public partial class DevMenu : HudCanvas
    {
        /// <summary>Set by whoever shows it. Closing is the owner's job, through <see cref="OnClose"/>.</summary>
        public bool Open;
        public System.Action OnClose;
        private const string SavePath = "user://tuning.txt";
        private const string DonutPage = "Speed donut";
        private int _page;
        private string _note;
        private ulong _noteUntil;

        public static void Load()
        {
            const string feel = "Flight feel";
            Tuning.AddExternal(feel, "Camera follow", 1, 30, 0.5f, () => CameraTuning.Follow, v => CameraTuning.Follow = v);
            Tuning.AddExternal(feel, "Camera look speed", 1, 30, 0.5f, () => CameraTuning.Look, v => CameraTuning.Look = v);
            Tuning.AddExternal(feel, "Over-g: seconds to black out", 0.5f, 20, 0.5f, () => Blackout.FadeTime, v => Blackout.FadeTime = v);
            Tuning.AddExternal(feel, "Over-g: seconds to see again", 0.25f, 10, 0.25f, () => Blackout.ClearTime, v => Blackout.ClearTime = v);
            Tuning.AddExternal(feel, "Final kill replay: seconds before the hit", 0.5f, 5, 0.1f, () => KillReplay.Lead, v => KillReplay.Lead = v);
            Tuning.AddExternal(feel, "Final kill replay: speed (1 = real time)", 0.1f, 1, 0.05f, () => KillReplay.Speed, v => KillReplay.Speed = v);
            const string stall = "Stall entry";
            const float deg = SimMath.Rad2Deg;
            // Not sent to other players or kept in a replay (the lobby packet is full): for trying out against bots.
            Tuning.AddExternal(stall, "Stalls at alpha (deg; the limit is 24)", 26, 50, 0.5f, () => StallTuning.BreakAlpha * deg, v => StallTuning.BreakAlpha = v / deg);
            Tuning.AddExternal(stall, "Nose speed past the limit (deg/s)", 2, 60, 0.5f, () => StallTuning.Creep * deg, v => StallTuning.Creep = v / deg);
            Tuning.AddExternal(stall, "Wing rock before the stall", 0, 0.1f, 0.005f, () => StallTuning.Rock, v => StallTuning.Rock = v);
            Tuning.AddExternal(stall, "Stall sets in over (s)", 0.02f, 1, 0.02f, () => StallTuning.Ease, v => StallTuning.Ease = v);
            Tuning.AddExternal(stall, "New buffet and vapour (0 = as on main)", 0, 1, 1, () => StallFeel.New ? 1 : 0, v => StallFeel.New = v >= 0.5f);
            Tuning.AddExternal(stall, "Buffet: shake", 0, 3, 0.1f, () => StallFeel.Shake, v => StallFeel.Shake = v);
            Tuning.AddExternal(stall, "Buffet: sound", 0, 3, 0.1f, () => StallFeel.Volume, v => StallFeel.Volume = v);
            Tuning.AddExternal(stall, "Buffet: controller rumble", 0, 1, 0.1f, () => StallFeel.Rumble, v => StallFeel.Rumble = v);
            Tuning.AddExternal(DonutPage, "Smallest beyond (NM)", 1, 15, 0.5f, () => DonutSize.FarNm, v => DonutSize.FarNm = v);
            Tuning.AddExternal(DonutPage, "Size out there (px)", 2, 20, 0.5f, () => DonutSize.FarSize, v => DonutSize.FarSize = v);
            Tuning.AddExternal(DonutPage, "Biggest inside (NM)", 0.1f, 2, 0.05f, () => DonutSize.NearNm, v => DonutSize.NearNm = v);
            Tuning.AddExternal(DonutPage, "Size in there (px)", 5, 80, 1, () => DonutSize.NearSize, v => DonutSize.NearSize = v);
            Tuning.AddExternal(DonutPage, "Off-screen chevron within (NM)", 0.5f, 20, 0.5f, () => Hud.ChevronWithinNm, v => Hud.ChevronWithinNm = v);
            // Issue #20: play the match as a networked client would (sim/net/NetSession.cs). Off by default.
            const string net = "Network test";
            var link = GameRoot.NetPlaytest;
            Tuning.AddExternal(net, "Simulated network (0 off, 1 on; next match)", 0, 1, 1, () => link.On ? 1 : 0, v => link.On = v >= 0.5f);
            Tuning.AddExternal(net, "Delay each way (ms)", 0, 400, 10, () => link.LatencyMs, v => link.LatencyMs = v);
            Tuning.AddExternal(net, "Jitter (ms, extra 0 to this)", 0, 100, 5, () => link.JitterMs, v => link.JitterMs = v);
            Tuning.AddExternal(net, "Loss each way (%)", 0, 20, 1, () => link.LossPercent, v => link.LossPercent = v);
            // Issue #94: replays and net logs of every match, for play-test reports. On by default; --norecord turns it off too.
            Tuning.AddExternal(net, "Record replays and net logs (1 on, 0 off)", 0, 1, 1, () => PlaytestRecorder.Enabled ? 1 : 0, v => PlaytestRecorder.Enabled = v >= 0.5f);
            if (!FileAccess.FileExists(SavePath)) return;
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            if (f != null) Tuning.Import(f.GetAsText());
        }

        public void Save()
        {
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            if (f != null) f.StoreString(Tuning.Export());
            else GD.PushWarning("Could not save tuning: " + FileAccess.GetOpenError());
        }

        public void Tick()
        {
            Visible = Open;
            if (!Visible) return;
            int n = Tuning.Pages.Count;
            _page = (_page + InputReader.DpadStep + n) % n;
            TickWidgets();
        }

        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);
        private void Note(string s) { _note = s; _noteUntil = Time.GetTicksMsec() + 2500; }

        protected override void DrawUi()
        {
            if (!Open) return;
            float s = Mathf.Max(1f, H / 1080f);
            int px(float v) => Mathf.RoundToInt(v * s);
            var title = new TextStyle { Size = px(26), Color = Colors.White, Bold = true };
            var text = new TextStyle { Size = px(15), Color = Colors.White };
            var btn = new TextStyle { Size = px(15), Color = Colors.White }.Centered();
            var amber = new Color(1f, 0.8f, 0.3f);

            Fill(R(0, 0, W, H), new Color(0.03f, 0.04f, 0.06f, 0.96f));
            float w = Mathf.Min(1180 * s, W - 40), x = (W - w) / 2f, y = 24 * s;
            Text(R(x, y, w, 36 * s), "DEV MODE", title);
            Text(R(x + 180 * s, y + 8 * s, w, 24 * s),
                _note != null && Time.GetTicksMsec() < _noteUntil ? $"<color=#73ff8c>{_note}</color>"
                : $"<color=#cccccc>{Tuning.ChangedCount} changed from default · saved when you close this</color>", text);
            y += 48 * s;

            float tabW = (w - 6 * s * (Tuning.Pages.Count - 1)) / Tuning.Pages.Count;
            for (int i = 0; i < Tuning.Pages.Count; i++)
                if (Button(R(x + i * (tabW + 6 * s), y, tabW, 34 * s), Tuning.Pages[i], btn, i == _page)) _page = i;
            y += 50 * s;

            string page = Tuning.Pages[_page];
            int rows = Tuning.All.FindAll(t => t.Page == page).Count;
            float rowH = Mathf.Min(34 * s, (H - 140 * s - y) / rows); // long pages squeeze to fit
            foreach (var t in Tuning.All)
            {
                if (t.Page != page) continue;
                float v = t.Get();
                Text(R(x, y + 2 * s, 300 * s, 24 * s), t.Label, text.With(t.Changed ? amber : Colors.White));
                var bar = R(x + 310 * s, y + 4 * s, w - 690 * s, 18 * s);
                float nv = Slider(t.Key, bar, v, t.Min, t.Max, out bool dragging);
                if (dragging && Mathf.Abs(nv - v) >= t.Step * 0.5f) t.Set(nv);
                float bx = bar.End.X + 14 * s;
                if (Button(R(bx, y, 34 * s, 26 * s), "-", btn)) t.Set(v - t.Step);
                if (Button(R(bx + 40 * s, y, 34 * s, 26 * s), "+", btn)) t.Set(v + t.Step);
                Text(R(bx + 86 * s, y + 2 * s, 80 * s, 24 * s), Tuning.Format(t.Get()), text.With(t.Changed ? amber : Colors.White));
                if (t.Changed && Button(R(bx + 166 * s, y, 190 * s, 26 * s), $"reset to {Tuning.Format(t.Default)}", btn)) t.Apply(t.Default);
                y += rowH;
            }
            if (page == DonutPage) DrawDonutPreview(R(x, y + 24 * s, w, 220 * s), s, text);

            float by = H - 64 * s, bw = 200 * s;
            if (Button(R(x, by, bw, 40 * s), "Reset this page", btn)) Tuning.Reset(page);
            if (Button(R(x + bw + 10 * s, by, bw, 40 * s), "Reset everything", btn)) Tuning.Reset();
            if (Button(R(x + 2 * (bw + 10 * s), by, bw, 40 * s), "Copy changes", btn))
            {
                DisplayServer.ClipboardSet(Tuning.Export(withDefaults: true));
                Note("Copied to the clipboard");
            }
            if (Button(R(x + w - bw, by, bw, 40 * s), $"<b>Close ({InputReader.Prompt(Bind.Back)})</b>", btn)) OnClose?.Invoke();
            Text(R(x, by - 30 * s, w, 24 * s), "<color=#cccccc>Most changes apply at once. Missiles, flares, health, start distance and the simulated network on or off apply from the next match.</color>", text);
        }

        /// <summary>The donuts at a row of distances as they would be in flight, to set the sizes by eye.</summary>
        private void DrawDonutPreview(Rect2 r, float s, TextStyle text)
        {
            Fill(r, new Color(0.36f, 0.50f, 0.66f)); // about the sky's colour
            var label = text.Centered();
            float[] nm = { 0.2f, 0.3f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 4f, 5f, 8f };
            for (int i = 0; i < nm.Length; i++)
            {
                var at = r.Position + new Vector2((i + 0.5f) * r.Size.X / nm.Length, 95 * s);
                SpeedDonut(at, DonutSize.Radius(nm[i] * Conv.NauticalMile) * s, 0.6f, Visuals.TeamColor(1), nm[i] == 1.5f, s);
                Text(R(at.X - 50 * s, r.End.Y - 34 * s, 100 * s, 24 * s), $"{nm[i]:0.##} NM", label);
            }
            Text(R(r.Position.X, r.End.Y + 8 * s, r.Size.X, 24 * s),
                $"<color=#cccccc>As drawn in flight. Between the two distances, half as far away looks {DonutSize.PerHalving:0.0} times as big.</color>", text);
        }
    }
}
