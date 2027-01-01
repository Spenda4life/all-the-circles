using System.Collections.Generic;
using System.Linq;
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
        private string _tab, _page, _curve = Airframe.CurveNames[0];
        private readonly Dictionary<string, string> _lastPage = new Dictionary<string, string>(); // by tab
        private string _note;
        private ulong _noteUntil;

        public static void Load()
        {
            const string feel = "Flight feel";
            Tuning.AddExternal(feel, "Full pull is caught at best rate or radius (0 = fixed limit)", 0, 1, 1, () => FlightControls.HoldTurn ? 1 : 0, v => FlightControls.HoldTurn = v >= 0.5f);
            Tuning.AddExternal(feel, "Camera follow", 1, 30, 0.5f, () => CameraTuning.Follow, v => CameraTuning.Follow = v);
            Tuning.AddExternal(feel, "Camera look speed", 1, 30, 0.5f, () => CameraTuning.Look, v => CameraTuning.Look = v);
            Tuning.AddExternal(feel, "Over-g: seconds to black out", 0.5f, 20, 0.5f, () => Blackout.FadeTime, v => Blackout.FadeTime = v);
            Tuning.AddExternal(feel, "Over-g: seconds to see again", 0.5f, 30, 0.5f, () => Blackout.ClearTime, v => Blackout.ClearTime = v);
            Tuning.AddExternal(feel, "Final kill replay: seconds before the hit", 0.5f, 5, 0.1f, () => KillReplay.Lead, v => KillReplay.Lead = v);
            Tuning.AddExternal(feel, "Final kill replay: speed (1 = real time)", 0.1f, 1, 0.05f, () => KillReplay.Speed, v => KillReplay.Speed = v);
            const string stall = "Stall entry";
            Tuning.AddExternal(stall, "New buffet and vapour (0 = as before)", 0, 1, 1, () => StallFeel.New ? 1 : 0, v => StallFeel.New = v >= 0.5f);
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
            if (_page == null) Show(PagesOf(Tuning.Tabs().First()).First());
            if (InputReader.DpadStep != 0) // through every page, a tab after the other
            {
                var pages = Tuning.Tabs().SelectMany(PagesOf).ToList();
                Show(pages[(pages.IndexOf(_page) + InputReader.DpadStep + pages.Count) % pages.Count]);
            }
            TickWidgets();
        }

        private static IEnumerable<string> PagesOf(string tab) => Tuning.Pages.Where(p => Tuning.TabOf(p) == tab);

        private void Show(string page)
        {
            _page = page;
            _tab = Tuning.TabOf(page);
            _lastPage[_tab] = page;
        }

        /// <summary>From one jet to the other the kind of page stays, to compare them; otherwise the tab opens where it was left.</summary>
        private void OpenTab(string tab)
        {
            if (tab == _tab) return;
            bool jets = tab != Tuning.GameplayTab && _tab != Tuning.GameplayTab;
            string same = jets ? PagesOf(tab).FirstOrDefault(p => Tuning.ShortName(p) == Tuning.ShortName(_page)) : null;
            Show(same ?? _lastPage.GetValueOrDefault(tab) ?? PagesOf(tab).First());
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

            // The tabs, then the pages of the open one.
            float tabX = x, tabW = 180 * s;
            foreach (string tab in Tuning.Tabs())
            {
                if (Button(R(tabX, y, tabW, 36 * s), $"<b>{tab}</b>", btn, tab == _tab)) OpenTab(tab);
                tabX += tabW + 6 * s;
            }
            y += 42 * s;
            var pages = PagesOf(_tab).ToList();
            float pageW = Mathf.Min(180 * s, (w - 6 * s * (pages.Count - 1)) / pages.Count);
            for (int i = 0; i < pages.Count; i++)
                if (Button(R(x + i * (pageW + 6 * s), y, pageW, 30 * s), Tuning.ShortName(pages[i]), btn, pages[i] == _page)) Show(pages[i]);
            y += 44 * s;

            string page = _page;
            var curves = AircraftDefs.All.FirstOrDefault(j => page == Tuning.JetPage(j, Tuning.CurvesPage)); // the jet whose curves these are
            if (curves != null) y = DrawCurves(new Vector2(x, y), w, curves, s, text, btn);
            var shown = curves != null ? Tuning.CurvePoints(curves, _curve) : Tuning.All.FindAll(t => t.Page == page);
            var pulled = AircraftDefs.All.FirstOrDefault(j => page == Tuning.JetPage(j, Tuning.ComputerPage)); // the jet whose full pull is set here
            int rows = shown.Count + (pulled != null ? 1 : 0);
            bool plotted = curves != null || page.EndsWith(" " + Tuning.LiftPage);
            float rowH = Mathf.Min((plotted ? 26 : 34) * s, (H - 140 * s - y) / rows); // long pages squeeze to fit, and a lift page leaves room for its plot
            foreach (var t in shown)
            {
                float v = t.Get();
                string label = curves != null && t.Page != page ? $"{_curve} at {Derivative.PointAngles[0]:0} deg" : t.Label;
                Text(R(x, y + 2 * s, 300 * s, 24 * s), label, text.With(t.Changed ? amber : Colors.White));
                var bar = R(x + 310 * s, y + 4 * s, w - 690 * s, 18 * s);
                float nv = Slider(t.Key, bar, v, t.Min, t.Max, out bool dragging);
                if (dragging && Mathf.Abs(nv - v) >= t.Step * 0.5f) t.Set(nv);
                float bx = bar.End.X + 14 * s;
                if (Button(R(bx, y, 34 * s, 26 * s), "-", btn)) t.Set(v - t.Step);
                if (Button(R(bx + 40 * s, y, 34 * s, 26 * s), "+", btn)) t.Set(v + t.Step);
                Text(R(bx + 86 * s, y + 2 * s, 80 * s, 24 * s), t.Reads(t.Get()), text.With(t.Changed ? amber : Colors.White));
                if (t.Changed && Button(R(bx + 166 * s, y, 190 * s, 26 * s), $"reset to {Tuning.Format(t.Default)}", btn)) t.Apply(t.Default);
                y += rowH;
                if (pulled != null && t.Label == Tuning.PullLabel)
                {
                    Text(R(x, y + 2 * s, w, 24 * s), TurnSays(pulled), text.With(new Color(0.45f, 0.85f, 1f)));
                    y += rowH;
                }
            }
            foreach (var jet in AircraftDefs.All)
                if (page == Tuning.JetPage(jet, Tuning.LiftPage)) DrawLiftPlot(R(x, y + 12 * s, w, H - 104 * s - (y + 12 * s)), jet, s, text);
            if (page == DonutPage) DrawDonutPreview(R(x, y + 24 * s, w, 220 * s), s, text);

            float by = H - 64 * s, bw = 200 * s;
            if (Button(R(x, by, bw, 40 * s), "Reset this page", btn))
            {
                Tuning.Reset(page);
                if (curves != null) // each curve's first point too, though its slider lives on the moments page
                    foreach (string name in Airframe.CurveNames) foreach (var t in Tuning.CurvePoints(curves, name)) t.Apply(t.Default);
            }
            if (Button(R(x + bw + 10 * s, by, bw, 40 * s), "Reset everything", btn)) Tuning.Reset();
            if (Button(R(x + 2 * (bw + 10 * s), by, bw, 40 * s), "Copy changes", btn))
            {
                DisplayServer.ClipboardSet(Tuning.Export(withDefaults: true));
                Note("Copied to the clipboard");
            }
            if (Button(R(x + w - bw, by, bw, 40 * s), $"<b>Close ({InputReader.Prompt(Bind.Back)})</b>", btn)) OnClose?.Invoke();
            Text(R(x, by - 30 * s, w, 24 * s), "<color=#cccccc>Most changes apply at once, the jets' own too. Missiles, flares, health, start distance and the simulated network on or off apply from the next match.</color>", text);
        }

        private AircraftDef _turnJet;
        private string _turnFor, _turnSays;

        /// <summary>What a full pull costs this jet as its sliders are now (<see cref="LevelTurn"/>), flown again only when one has moved.</summary>
        private string TurnSays(AircraftDef jet)
        {
            string now = Tuning.ExportShared();
            if (jet == _turnJet && now == _turnFor) return _turnSays;
            _turnJet = jet;
            _turnFor = now;
            var t = LevelTurn.Fly(jet.Frame, jet.Fbw);
            return _turnSays = $"Level 180 at {LevelTurn.Height * Conv.Feet:#,0} ft, full pull and burner, in at {LevelTurn.EntryShare * 100f:0}% of corner speed ({t.Corner * LevelTurn.EntryShare * Conv.Knots:0} kt): " +
                (t.Seconds > 0f ? $"<b>out at {t.ExitShare * 100f:0}%</b> ({t.Exit * Conv.Knots:0} kt), {t.Seconds:0.0} s" : "it doesn't get round");
        }

        private static readonly Dictionary<string, string> CurveSays = new Dictionary<string, string>
        {
            ["Cma"] = "Pitch stability: below 0 the nose falls back", ["Cmq"] = "Pitch damping", ["Cmde"] = "Elevator power",
            ["Clb"] = "Roll from sideslip: below 0 rolls away from it", ["Clp"] = "Roll damping",
            ["Clda"] = "Aileron power",
            ["Cnb"] = "Yaw stability: above 0 the nose swings back into the wind", ["Cnr"] = "Yaw damping",
            ["Cndr"] = "Rudder power",
        };

        /// <summary>All of a jet's stability and control curves small, to pick one from, and the picked one large. Returns where the sliders start.</summary>
        private float DrawCurves(Vector2 at, float w, AircraftDef jet, float s, TextStyle text, TextStyle btn)
        {
            const int across = 9;
            float gap = 6 * s, tw = (w - gap * (across - 1)) / across, th = 100 * s;
            var small = text.With(new Color(0.75f, 0.78f, 0.82f));
            for (int i = 0; i < Airframe.CurveNames.Length; i++)
            {
                string name = Airframe.CurveNames[i];
                var r = R(at.X + i % across * (tw + gap), at.Y + i / across * (th + gap), tw, th);
                if (Button(r, "", btn, name == _curve)) _curve = name;
                bool changed = Tuning.CurvePoints(jet, name).Exists(t => t.Changed);
                Text(R(r.Position.X + 8 * s, r.Position.Y + 3 * s, tw, 20 * s), name, text.With(changed ? new Color(1f, 0.8f, 0.3f) : Colors.White));
                CurvePlot(r.GrowIndividual(-8 * s, -26 * s, -8 * s, -8 * s), jet, name, s, null);
            }
            float y = at.Y + th + gap + 4 * s;
            var big = R(at.X, y, w, Mathf.Max(120 * s, H - 104 * s - 30 * s * Derivative.PointAngles.Length - 24 * s - y));
            Fill(big, new Color(0.08f, 0.10f, 0.13f));
            Text(R(big.Position.X + 60 * s, big.Position.Y + 4 * s, w, 20 * s),
                $"<b>{_curve}</b>  {CurveSays[_curve]}. Across: angle of attack. {jet.Name} (blue), the other jet (grey)", small);
            var d = jet.Frame.Curve(_curve);
            string Term(int n, string power) => $" {(d.Coefficient(n) < 0f ? '-' : '+')} {Mathf.Abs(d.Coefficient(n)):0.000}{power}";
            Text(R(big.End.X - 420 * s, big.End.Y - 50 * s, 410 * s, 20 * s), $"= {d.Coefficient(0):0.000}{Term(1, "α")}{Term(2, "α²")}{Term(3, "α³")}   (α in radians)", small);
            CurvePlot(big.GrowIndividual(-60 * s, -32 * s, -16 * s, -26 * s), jet, _curve, s, small);
            return big.End.Y + 12 * s;
        }

        /// <summary>One curve of this jet over the other's, on a scale that fits both. With a style for them it gets its axes and points.</summary>
        private void CurvePlot(Rect2 r, AircraftDef jet, string name, float s, TextStyle? axes)
        {
            const float top = 60f; // degrees
            float lo = 0f, hi = 0f;
            foreach (var j in AircraftDefs.All)
                for (int a = 0; a <= top; a += 3)
                {
                    float v = j.Frame.Curve(name).At(Mathf.DegToRad(a));
                    lo = Mathf.Min(lo, v);
                    hi = Mathf.Max(hi, v);
                }
            float room = Mathf.Max((hi - lo) * 0.08f, 1e-3f);
            if (lo < 0f) lo -= room;
            if (hi > 0f) hi += room;
            if (hi - lo < 1e-3f) hi = lo + 1e-3f;
            Vector2 At(float deg, float v) => new Vector2(r.Position.X + r.Size.X * deg / top, r.End.Y - r.Size.Y * (v - lo) / (hi - lo));
            var grid = new Color(1f, 1f, 1f, 0.12f);
            var own = new Color(0.45f, 0.85f, 1f);
            if (axes is TextStyle style)
            {
                for (int a = 0; a <= top; a += 10) { DrawLine(At(a, lo), At(a, hi), grid, 1f); Text(R(At(a, lo).X - 10 * s, r.End.Y + 3 * s, 40 * s, 20 * s), $"{a}°", style); }
                float step = Mathf.Pow(10f, Mathf.Floor(Mathf.Log(hi - lo) / Mathf.Log(10f)));
                if ((hi - lo) / step < 2.5f) step /= 4f; else if ((hi - lo) / step < 5f) step /= 2f;
                for (int k = Mathf.CeilToInt(lo / step); k * step <= hi; k++)
                {
                    DrawLine(At(0f, k * step), At(top, k * step), grid, 1f);
                    Text(R(r.Position.X - 54 * s, At(0f, k * step).Y - 10 * s, 52 * s, 20 * s), Tuning.Format(k * step), style);
                }
                float limit = Mathf.RadToDeg(jet.Fbw.PullShare * jet.Frame.Lift.CriticalAngle);
                if (limit < top)
                {
                    var amber = new Color(1f, 0.8f, 0.3f);
                    DrawLine(At(limit, lo), At(limit, hi), amber, 1.5f * s);
                    Text(R(At(limit, hi).X + 5 * s, r.Position.Y, 220 * s, 20 * s), $"the pull's limit {limit:0}°", style.With(amber));
                }
            }
            DrawLine(At(0f, 0f), At(top, 0f), new Color(1f, 1f, 1f, 0.35f), 1f);
            void Line(Derivative d, Color c, float width)
            {
                var pts = new Vector2[31];
                for (int i = 0; i < pts.Length; i++) pts[i] = At(i * 2f, d.At(Mathf.DegToRad(i * 2f)));
                DrawPolyline(pts, c, width, true);
                if (axes != null && c == own) foreach (float p in Derivative.PointAngles) DrawCircle(At(p, d.At(Mathf.DegToRad(p))), 4.5f * s, c);
            }
            foreach (var j in AircraftDefs.All) if (j != jet) Line(j.Frame.Curve(name), new Color(1f, 1f, 1f, 0.35f), 1.5f * s);
            Line(jet.Frame.Curve(name), own, (axes != null ? 3f : 2f) * s);
        }

        /// <summary>This jet's lift against angle of attack as the sliders set it, with what is read off it, over the other jet's.</summary>
        private void DrawLiftPlot(Rect2 r, AircraftDef jet, float s, TextStyle text)
        {
            const int top = 60; // degrees
            Fill(r, new Color(0.08f, 0.10f, 0.13f));
            var plot = r.GrowIndividual(-44 * s, -26 * s, -16 * s, -26 * s);
            float most = 1.6f;
            foreach (var j in AircraftDefs.All) most = Mathf.Max(most, j.Frame.Lift.MaxLift * 1.15f);
            Vector2 At(float deg, float cl) => new Vector2(plot.Position.X + plot.Size.X * deg / top, plot.End.Y - plot.Size.Y * Mathf.Clamp(cl / most, 0f, 1f));
            var grid = new Color(1f, 1f, 1f, 0.12f);
            var small = text.With(new Color(0.75f, 0.78f, 0.82f));
            for (int a = 0; a <= top; a += 10) { DrawLine(At(a, 0f), At(a, most), grid, 1f); Text(R(At(a, 0f).X - 10 * s, plot.End.Y + 3 * s, 40 * s, 20 * s), $"{a}°", small); }
            for (float c = 0.5f; c < most; c += 0.5f) { DrawLine(At(0f, c), At(top, c), grid, 1f); Text(R(r.Position.X + 8 * s, At(0f, c).Y - 10 * s, 40 * s, 20 * s), $"{c:0.0}", small); }

            void Curve(LiftCurve lift, Color c, float width)
            {
                var pts = new Vector2[top * 2 + 1];
                for (int i = 0; i < pts.Length; i++) pts[i] = At(i * 0.5f, lift.Steady(Mathf.DegToRad(i * 0.5f)));
                DrawPolyline(pts, c, width, true);
            }
            foreach (var j in AircraftDefs.All) if (j != jet) Curve(j.Frame.Lift, new Color(1f, 1f, 1f, 0.3f), 1.5f * s);
            var f = jet.Frame;
            float attachedTo = Mathf.Min(top, Mathf.RadToDeg(most / Mathf.Max(f.Lift.Slope, 0.1f)));
            DrawDashedLine(At(0f, 0f), At(attachedTo, f.Lift.Slope * Mathf.DegToRad(attachedTo)), new Color(1f, 1f, 1f, 0.4f), 1.5f * s, 6 * s);
            var own = new Color(0.45f, 0.85f, 1f);
            Curve(f.Lift, own, 3f * s);

            void Mark(float rad, string label, Color c, float row)
            {
                float deg = Mathf.RadToDeg(rad);
                if (deg > top) return;
                DrawLine(At(deg, 0f), At(deg, most), c, 1.5f * s);
                Text(R(At(deg, 0f).X + 5 * s, plot.Position.Y + row * 20 * s, 260 * s, 20 * s), label, text.With(c));
            }
            Mark(f.ReattachAngle, $"flow comes back {Mathf.RadToDeg(f.ReattachAngle):0}°", new Color(0.5f, 0.9f, 0.55f), 0);
            Mark(f.Lift.CriticalAngle, $"critical angle {Mathf.RadToDeg(f.Lift.CriticalAngle):0.0}°, CL {f.Lift.MaxLift:0.00}", new Color(1f, 0.8f, 0.3f), plot.Size.Y / (20 * s) - 1.2f);
            float full = jet.Fbw.PullShare * f.Lift.CriticalAngle;
            Mark(full, $"full pull {Mathf.RadToDeg(full):0.0}°", new Color(0.9f, 0.9f, 0.9f), plot.Size.Y / (20 * s) - 2.4f);
            Mark(f.BreakAngle, $"the wing lets go {Mathf.RadToDeg(f.BreakAngle):0}°", new Color(1f, 0.45f, 0.4f), 0);
            Text(R(plot.Position.X, r.Position.Y + 3 * s, plot.Size.X, 20 * s), $"CL against angle of attack: {jet.Name.ToLowerInvariant()} (blue), the other jet (grey), flow all attached (dashed)", small);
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
