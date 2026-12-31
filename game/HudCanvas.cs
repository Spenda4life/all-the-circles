using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;

namespace AllTheCircles.Game
{
    public struct TextStyle
    {
        public int Size;
        public Color Color;
        public bool Bold;
        public bool Center;
        public bool VCenter;
        public bool Wrap;

        public TextStyle With(Color c) { var s = this; s.Color = c; return s; }
        public TextStyle Centered() { var s = this; s.Center = true; s.VCenter = true; return s; }
    }

    /// <summary>
    /// Immediate-mode 2D drawing on a full-screen Control: filled rects, outlines, circles,
    /// rich text (&lt;color&gt;, &lt;b&gt;, &lt;size&gt; tags), buttons and a slider.
    /// Everything is redrawn every frame from game state in <see cref="DrawUi"/>.
    /// Placeholder UI with no theme or scene setup.
    /// </summary>
    public abstract partial class HudCanvas : Control
    {
        private Font _regular;
        protected Font _bold;
        private Vector2? _click;
        private readonly Dictionary<string, Rect2> _sliderRects = new Dictionary<string, Rect2>();
        private string _dragging;
        private readonly Dictionary<string, float> _sliderValues = new Dictionary<string, float>();

        private bool _muted;
        /// <summary>Drawn under a menu: nothing on it lights up, scrolls or drags.</summary>
        protected bool Muted
        {
            get => _muted;
            set { _muted = value; if (value) { _click = null; _dragging = null; } }
        }

        /// <summary>
        /// Where the canvas is drawn on the screen: whole (the default), or shrunk into a part of it, which the debrief does
        /// to show a player's screen beside its own controls. Drawing code keeps using the full size.
        /// </summary>
        protected void DrawInto(Rect2? frame)
        {
            _frameAt = frame?.Position ?? Vector2.Zero;
            _frameScale = frame.HasValue ? frame.Value.Size.Y / Mathf.Max(H, 1f) : 1f;
            DrawSetTransform(_frameAt, 0f, Vector2.One * _frameScale);
        }
        private Vector2 _frameAt;
        private float _frameScale = 1f;
        /// <summary>A point of the screen in drawing coordinates (<see cref="DrawInto"/>).</summary>
        protected Vector2 FromScreen(Vector2 p) => (p - _frameAt) / _frameScale;

        protected float W => Size.X;
        protected float H => Size.Y;

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            FocusMode = FocusModeEnum.None;
            _regular = ThemeDB.FallbackFont;
            _bold = new FontVariation { BaseFont = _regular, VariationEmbolden = 0.8f };
        }

        /// <summary>Call once per frame after <see cref="InputReader.Poll"/>.</summary>
        protected void TickWidgets()
        {
            bool cursorFree = Input.MouseMode == Input.MouseModeEnum.Visible;
            var mouse = GetLocalMousePosition();
            _click = cursorFree && InputReader.MousePressed(0) ? mouse : (Vector2?)null;

            if (!InputReader.MouseHeld(0) || !cursorFree) _dragging = null;
            if (_click.HasValue)
                foreach (var kv in _sliderRects)
                    if (kv.Value.Grow(6).HasPoint(_click.Value)) _dragging = kv.Key;
            if (_dragging != null && _sliderRects.TryGetValue(_dragging, out var r))
                _sliderValues[_dragging] = Mathf.Clamp((mouse.X - r.Position.X) / r.Size.X, 0f, 1f);
            QueueRedraw();
        }

        public override void _Draw()
        {
            _sliderRects.Clear(); // only sliders on screen can be dragged
            DrawUi();
            _click = null;
        }

        protected abstract void DrawUi();

        // ------------------------------------------------------------------ shapes

        protected void Fill(Rect2 r, Color c) => DrawRect(r, c, true);

        protected void Box(Rect2 r, Color c, float t)
        {
            Fill(new Rect2(r.Position.X, r.Position.Y, r.Size.X, t), c);
            Fill(new Rect2(r.Position.X, r.End.Y - t, r.Size.X, t), c);
            Fill(new Rect2(r.Position.X, r.Position.Y, t, r.Size.Y), c);
            Fill(new Rect2(r.End.X - t, r.Position.Y, t, r.Size.Y), c);
        }

        protected void Circle(Vector2 c, float r, Color col, float t) => DrawArc(c, r, 0f, Mathf.Tau, 32, col, t, true);

        protected void Diamond(Vector2 c, float s, Color col)
        {
            float d = s * Mathf.Sqrt2;
            DrawPolyline(new[] { c + new Vector2(0, -d), c + new Vector2(d, 0), c + new Vector2(0, d), c + new Vector2(-d, 0), c + new Vector2(0, -d) }, col, 2f, true);
        }

        // ------------------------------------------------------------------ widgets

        /// <summary>When set, every <see cref="Button"/> drawn adds its label here without markup (the --menu-dump check).</summary>
        protected List<string> ButtonLog;

        /// <summary>The text with its markup tags removed.</summary>
        protected static string Plain(string text) => TagRx.Replace(text, "");

        protected bool Button(Rect2 r, string text, TextStyle style, bool selected = false, bool padded = false)
        {
            ButtonLog?.Add(Plain(text));
            bool hover = !Muted && Input.MouseMode == Input.MouseModeEnum.Visible && r.HasPoint(GetLocalMousePosition());
            Color bg = selected ? new Color(0.30f, 0.55f, 0.38f, 0.95f) : hover ? new Color(0.30f, 0.30f, 0.34f, 0.92f) : new Color(0.18f, 0.18f, 0.21f, 0.88f);
            Fill(r, bg);
            Box(r, selected ? new Color(0.6f, 1f, 0.7f, 0.9f) : new Color(1f, 1f, 1f, 0.25f), selected ? 2f : 1f);
            var inner = padded ? r.GrowIndividual(-10, -8, -10, -8) : r;
            Text(inner, text, style);
            return _click.HasValue && r.HasPoint(_click.Value);
        }

        /// <summary>Where the mouse is over <paramref name="r"/> (false when it is not, or the cursor is captured).</summary>
        protected bool Hover(Rect2 r, out Vector2 at)
        {
            at = GetLocalMousePosition();
            return !Muted && Input.MouseMode == Input.MouseModeEnum.Visible && r.HasPoint(at);
        }

        /// <summary>Where this frame's click landed in <paramref name="r"/>, if it did.</summary>
        protected bool Clicked(Rect2 r, out Vector2 at)
        {
            at = _click ?? default;
            return _click.HasValue && r.HasPoint(_click.Value);
        }

        /// <summary>Horizontal slider identified by <paramref name="id"/>; returns the new value.</summary>
        protected float Slider(string id, Rect2 r, float value, float min, float max) => Slider(id, r, value, min, max, out _);

        protected float Slider(string id, Rect2 r, float value, float min, float max, out bool dragging)
        {
            _sliderRects[id] = r;
            dragging = _dragging == id;
            if (dragging && _sliderValues.TryGetValue(id, out var t)) value = Mathf.Lerp(min, max, t);
            float f = Mathf.Clamp(Mathf.InverseLerp(min, max, value), 0f, 1f);
            float cy = r.Position.Y + r.Size.Y / 2f;
            Fill(new Rect2(r.Position.X, cy - 2, r.Size.X, 4), new Color(1, 1, 1, 0.25f));
            Fill(new Rect2(r.Position.X + f * r.Size.X - 5, cy - 8, 10, 16), Colors.White);
            return value;
        }

        // ------------------------------------------------------------------ rich text

        private struct Run
        {
            public string Text;
            public Color Color;
            public int Size;
            public bool Bold;
        }

        private static readonly Regex TagRx = new Regex(@"<(/?)(color|b|size)(?:=([^>]+))?>", RegexOptions.Compiled);
        private static readonly Regex TokenRx = new Regex(@"\s+|\S+", RegexOptions.Compiled);

        private Font FontFor(bool bold) => bold ? _bold : _regular;

        private List<Run> Parse(string text, TextStyle st)
        {
            var runs = new List<Run>();
            var colors = new Stack<Color>(); colors.Push(st.Color);
            var sizes = new Stack<int>(); sizes.Push(st.Size);
            int bold = st.Bold ? 1 : 0;
            int pos = 0;
            foreach (Match m in TagRx.Matches(text))
            {
                if (m.Index > pos)
                    runs.Add(new Run { Text = text.Substring(pos, m.Index - pos), Color = colors.Peek(), Size = sizes.Peek(), Bold = bold > 0 });
                pos = m.Index + m.Length;
                bool close = m.Groups[1].Value == "/";
                string tag = m.Groups[2].Value, arg = m.Groups[3].Value;
                switch (tag)
                {
                    case "color":
                        if (close) { if (colors.Count > 1) colors.Pop(); }
                        else colors.Push(arg.StartsWith("#") ? Color.FromHtml(arg) : Color.FromString(arg, colors.Peek()));
                        break;
                    case "size":
                        if (close) { if (sizes.Count > 1) sizes.Pop(); }
                        else sizes.Push(int.TryParse(arg, out var n) ? n : sizes.Peek());
                        break;
                    case "b": bold += close ? -1 : 1; break;
                }
            }
            if (pos < text.Length)
                runs.Add(new Run { Text = text.Substring(pos), Color = colors.Peek(), Size = sizes.Peek(), Bold = bold > 0 });
            return runs;
        }

        private float Measure(Run r) => FontFor(r.Bold).GetStringSize(r.Text, HorizontalAlignment.Left, -1, r.Size).X;

        /// <summary>The text broken into the lines it takes in <paramref name="width"/>.</summary>
        private List<List<Run>> Lay(string text, TextStyle st, float width)
        {
            var lines = new List<List<Run>> { new List<Run>() };
            float x = 0;
            foreach (var run in Parse(text, st))
            {
                var parts = run.Text.Split('\n');
                for (int k = 0; k < parts.Length; k++)
                {
                    if (k > 0) { lines.Add(new List<Run>()); x = 0; }
                    if (parts[k].Length == 0) continue;
                    if (!st.Wrap)
                    {
                        var piece = run; piece.Text = parts[k];
                        lines[lines.Count - 1].Add(piece);
                        continue;
                    }
                    foreach (Match tok in TokenRx.Matches(parts[k]))
                    {
                        var piece = run; piece.Text = tok.Value;
                        bool space = string.IsNullOrWhiteSpace(tok.Value);
                        float w = Measure(piece);
                        if (!space && x > 0 && x + w > width) { lines.Add(new List<Run>()); x = 0; }
                        if (space && x == 0) continue;
                        lines[lines.Count - 1].Add(piece);
                        x += w;
                    }
                }
            }

            return lines;
        }

        private float LineHeight(List<Run> line, TextStyle st)
        {
            int size = st.Size;
            foreach (var r in line) size = Math.Max(size, r.Size);
            return _regular.GetHeight(size);
        }

        /// <summary>How tall <see cref="Text"/> draws it in a rect this wide.</summary>
        protected float TextHeight(string text, TextStyle st, float width)
        {
            float total = 0;
            foreach (var line in Lay(text, st, width)) total += LineHeight(line, st);
            return total;
        }

        /// <summary>Draws rich text in a rect. Unwrapped text may overflow the rect, like a HUD label.</summary>
        protected void Text(Rect2 rect, string text, TextStyle st)
        {
            if (string.IsNullOrEmpty(text)) return;
            var lines = Lay(text, st, rect.Size.X);
            float total = 0;
            foreach (var line in lines) total += LineHeight(line, st);
            float y = st.VCenter ? rect.Position.Y + (rect.Size.Y - total) / 2f : rect.Position.Y;

            foreach (var line in lines)
            {
                float lh = LineHeight(line, st);
                int maxSize = st.Size;
                float lineW = 0;
                foreach (var r in line) { lineW += Measure(r); maxSize = Math.Max(maxSize, r.Size); }
                float lx = st.Center ? rect.Position.X + (rect.Size.X - lineW) / 2f : rect.Position.X;
                float baseline = y + _regular.GetAscent(maxSize);
                foreach (var r in line)
                {
                    DrawString(FontFor(r.Bold), new Vector2(lx, baseline), r.Text, HorizontalAlignment.Left, -1, r.Size, r.Color);
                    lx += Measure(r);
                }
                y += lh;
            }
        }
    }
}
