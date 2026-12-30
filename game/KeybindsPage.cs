using System;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Keybinds, over the Esc menu on any screen (owner's ask, 2026-12-30) and from Settings: every action, grouped by where it
    /// is used, with two keyboard/mouse slots and a controller slot each. Click a slot, then press the input (Esc cancels,
    /// Delete clears it, a capture gives up after a few seconds). An input moves off whatever else used it on the same screens.
    /// Above them: which stick flies, the throttle trigger, mouse look. Saved at once, on this player's own PC.
    /// </summary>
    public partial class KeybindsPage : HudCanvas
    {
        private float _scale = 1f;
        private Action _pending;
        private TextStyle _title, _desc, _buttonCenter, _small;

        public bool IsOpen { get; private set; }

        public void Open() { IsOpen = Visible = true; _pending = null; QueueRedraw(); }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = Visible = false;
            Keybinds.CancelCapture();
        }

        public override void _ExitTree() => Close();

        /// <summary>Once a frame after <see cref="InputReader.Poll"/>. Back, or Esc by whoever shows the menu, closes it.</summary>
        public void Tick()
        {
            var act = _pending;
            _pending = null;
            act?.Invoke();
            Keybinds.Tick();
            // The controller's B or Start gets out of binding a keyboard slot; Back otherwise closes the page.
            bool back = InputReader.ActPressed(Bind.Back);
            if (Keybinds.Capturing is { slot: < Keybinds.PadSlot } && (back || InputReader.ActPressed(Bind.Pause))) Keybinds.CancelCapture();
            else if (back && !Keybinds.Busy) Close();
            TickWidgets();
        }

        private int Px(float size) => Mathf.RoundToInt(size * _scale);
        private static Rect2 R(float x, float y, float w, float h) => new Rect2(x, y, w, h);

        protected override void DrawUi()
        {
            _scale = Mathf.Max(1f, H / 1080f);
            _small = new TextStyle { Size = Px(12), Color = Hud.HudGreen };
            _title = new TextStyle { Size = Px(44), Color = Colors.White, Bold = true }.Centered();
            _buttonCenter = new TextStyle { Size = Px(15), Color = Colors.White }.Centered();
            _desc = new TextStyle { Size = Px(14), Color = Colors.White, Wrap = true };
            Fill(R(0, 0, W, H), new Color(0.02f, 0.03f, 0.05f, 0.95f)); // whatever is under it must not read through
            float w = Mathf.Min(1840 * _scale, W - 30);
            float x = (W - w) / 2f;
            float y = 14 * _scale;
            Text(R(x, y, w, 50 * _scale), "KEYBINDS", _title);
            y += 52 * _scale;
            var cap = Keybinds.Capturing;
            bool live = !Keybinds.Busy; // the click or key that ends a capture must not also press a button here
            string help = cap == null
                ? "Click a slot, then press a key, mouse button or controller button. Esc cancels, Delete clears the slot. Saved as you go, on this PC only."
                : $"<color=#ffcc66>Press {(cap.Value.slot == Keybinds.PadSlot ? "a controller button" : "a key or mouse button")} for {Keybinds.Name(cap.Value.bind)} · Esc cancels · gives up in {Keybinds.CaptureLeft:0} s</color>";
            Text(R(x, y, w, 24 * _scale), $"<color=#cccccc>{help}</color>", _desc);
            y += 30 * _scale;

            // The controller's sticks and throttle, and mouse look.
            float tw = (w - 3 * 12 * _scale) / 4f, th = 36 * _scale;
            if (Button(R(x, y, tw, th), $"Flying: <b>{Keybinds.FlyStickName}</b> · look: {Keybinds.LookStickName.ToLower()}", _buttonCenter) && live)
                _pending = () => Keybinds.FlyRightStick = !Keybinds.FlyRightStick;
            if (Button(R(x + (tw + 12 * _scale), y, tw, th), $"Power and burner: <b>{Keybinds.ThrottleName}</b>", _buttonCenter) && live)
                _pending = () => Keybinds.ThrottleRight = !Keybinds.ThrottleRight;
            if (Button(R(x + 2 * (tw + 12 * _scale), y, tw, th), Keybinds.MouseLook ? "Mouse look: <b>on</b>" : "Mouse look: <b>off</b>", _buttonCenter, !Keybinds.MouseLook) && live)
                _pending = () => Keybinds.MouseLook = !Keybinds.MouseLook;
            if (Button(R(x + 3 * (tw + 12 * _scale), y, tw, th), "Reset everything to defaults", _buttonCenter) && live) _pending = Keybinds.ResetAll;
            y += th + 10 * _scale;

            // Three columns of sections, each section kept whole.
            const int cols = 3;
            float gap = 24 * _scale, colW = (w - (cols - 1) * gap) / cols;
            float rowH = 25 * _scale, headH = 30 * _scale;
            float slotW = Mathf.Min(112 * _scale, colW * 0.19f), slotGap = 4 * _scale, nameW = colW - 3 * (slotW + slotGap);
            float total = 0f;
            string last = null;
            for (int i = 0; i < Keybinds.Count; i++)
            {
                string sec = Keybinds.Section((Bind)i);
                if (sec != last) { total += headH; last = sec; }
                total += rowH;
            }
            float perCol = total / cols, top = y, cy = y, cx = x;
            int col = 0;
            last = null;
            for (int i = 0; i < Keybinds.Count; i++)
            {
                var b = (Bind)i;
                string sec = Keybinds.Section(b);
                if (sec != last)
                {
                    float secH = headH;
                    for (int j = i; j < Keybinds.Count && Keybinds.Section((Bind)j) == sec; j++) secH += rowH;
                    // Move on when this column is past its share, or the section would overflow it badly.
                    if (last != null && col < cols - 1 && (cy - top >= perCol || cy - top + secH * 0.5f > perCol))
                    {
                        col++;
                        cx = x + col * (colW + gap);
                        cy = top;
                    }
                    Text(R(cx, cy + 6 * _scale, nameW, headH), $"<color=#88ccff><b>{sec.ToUpper()}</b></color>", _small);
                    if (last == null || cy == top)
                    {
                        Text(R(cx + nameW, cy + 8 * _scale, 2 * (slotW + slotGap), headH), "<color=#888888>keyboard / mouse</color>", _small);
                        Text(R(cx + nameW + 2 * (slotW + slotGap), cy + 8 * _scale, slotW, headH), "<color=#888888>controller</color>", _small);
                    }
                    cy += headH;
                    last = sec;
                }
                Text(R(cx, cy + 3 * _scale, nameW - 6 * _scale, rowH), $"<color=white>{Keybinds.Name(b)}</color>", _small);
                for (int s = 0; s < Keybinds.Slots; s++)
                {
                    bool waiting = cap.HasValue && cap.Value.bind == b && cap.Value.slot == s;
                    string text = waiting ? "<color=#ffcc66>press…</color>" : Keybinds.Label(Keybinds.Get(b, s));
                    if (text == "") text = "<color=#666666>-</color>";
                    var r = R(cx + nameW + s * (slotW + slotGap), cy, slotW, rowH - 3 * _scale);
                    if (Button(r, $"<size={Px(12)}>{text}</size>", _buttonCenter, waiting) && live) { int slot = s; _pending = () => Keybinds.BeginCapture(b, slot); }
                }
                cy += rowH;
            }

            y = H - 54 * _scale;
            if (Keybinds.LastNote != null) Text(R(x, y + 8 * _scale, w - 230 * _scale, 24 * _scale), $"<color=#ffcc66>{Keybinds.LastNote}</color>", _desc);
            if (Button(R(x + w - 200 * _scale, y, 200 * _scale, 40 * _scale), $"Back ({InputReader.Prompt(Bind.Back)})", _buttonCenter) && live)
                _pending = Close;
        }
    }
}
