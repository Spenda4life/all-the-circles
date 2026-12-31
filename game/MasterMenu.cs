using System;
using System.Collections.Generic;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>One line of the <see cref="MasterMenu"/>.</summary>
    public readonly record struct MenuItem(string Label, Action Do);

    /// <summary>
    /// The menu Esc (Start on a controller) opens over every screen (owner's ask, 2026-12-21): restart, the way out of this
    /// screen, quit the game. Whoever shows it says what is on it (<see cref="Content"/>) and keeps everything underneath
    /// from reading input while it is up. Mouse or controller cursor, or the arrows or D-pad with Enter or A.
    /// </summary>
    public partial class MasterMenu : HudCanvas
    {
        /// <summary>The title, a note under it (or null) and the lines; read every frame, as online they can change. The first line closes the menu.</summary>
        public Func<(string Title, string Note, List<MenuItem> Items)> Content;

        /// <summary>What was happening on this screen, for "Send feedback"; it is shown to the player and sent with the note.</summary>
        public Func<string> Situation;

        /// <summary>"Send feedback", open over the menu.</summary>
        public FeedbackBox Feedback { get; } = new FeedbackBox { Name = "Feedback", Visible = false };

        /// <summary>"Keybinds", open over the menu.</summary>
        public KeybindsPage Binds { get; } = new KeybindsPage { Name = "Keybinds", Visible = false };
        private bool _bindsAlone; // opened from Settings, not from the menu: closing it closes the menu under it too

        private string _title, _note;
        private List<MenuItem> _items = new List<MenuItem>();
        private int _selected;
        private Vector2 _mouse;

        /// <summary>The lines on it now, for the --menu-dump check.</summary>
        public IReadOnlyList<MenuItem> Items => _items;

        public override void _Ready()
        {
            base._Ready();
            AddChild(Feedback);
            AddChild(Binds);
        }

        private float S => Mathf.Max(1f, H / 1080f);

        private Rect2 Row(int i)
        {
            float w = 400 * S, h = 48 * S, gap = 10 * S;
            float top = (H - _items.Count * (h + gap)) / 2f + 20 * S;
            return new Rect2((W - w) / 2f, top + i * (h + gap), w, h);
        }

        private int RowAt(Vector2 p)
        {
            for (int i = 0; i < _items.Count; i++) if (Row(i).HasPoint(p)) return i;
            return -1;
        }

        /// <summary>Once a frame after <see cref="InputReader.Poll"/>.</summary>
        public void Tick(bool open)
        {
            if (!open) { Feedback.Close(); Binds.Close(); Visible = false; return; }
            if (Feedback.IsOpen)
            {
                Feedback.Tick();
                if (Feedback.IsOpen) return;
                Visible = false; // back on the menu as if just opened: what closed the box must not also pick a line
            }
            if (Binds.IsOpen)
            {
                Visible = true;
                Binds.Tick();
                if (Binds.IsOpen) return;
                if (_bindsAlone) { Leave(); return; }
                Visible = false;
            }
            (_title, _note, _items) = Content();
            _items.Insert(Mathf.Max(0, _items.FindIndex(i => i.Label == "Settings")) + 1, new MenuItem("Keybinds", () => OpenKeybinds())); // on every screen
            if (Sim.Feedback.Available) _items.Insert(_items.Count - 1, new MenuItem("Send feedback", OpenFeedback)); // above Quit game
            QueueRedraw();
            if (!Visible) // just opened: what opened it must not also pick a line
            {
                Visible = true;
                _selected = 0;
                _mouse = GetLocalMousePosition();
                return;
            }
            int n = _items.Count;
            _selected = (Mathf.Min(_selected, n - 1) + InputReader.MenuStep + n) % n;
            var mouse = GetLocalMousePosition();
            int under = RowAt(mouse);
            if (mouse != _mouse && under >= 0) _selected = under; // the cursor takes over when it moves
            _mouse = mouse;

            // The controller's click takes the lit line, wherever the cursor was left; the mouse's takes the one under it.
            int pick = InputReader.ActPressed(Bind.Click) || InputReader.Pressed(GameKey.Enter) ? _selected
                : InputReader.MousePressed(0) ? under : -1;
            if (InputReader.ActPressed(Bind.Back)) pick = 0;
            if (pick < 0) return;
            Visible = false;
            _items[pick].Do();
        }

        /// <param name="alone">Closing the page closes the menu too.</param>
        public void OpenKeybinds(bool alone = false)
        {
            Visible = true;
            _bindsAlone = alone;
            Binds.Open();
            QueueRedraw();
        }

        /// <summary>Esc: closes the page open over the menu, if there is one.</summary>
        public bool ClosePage()
        {
            if (Feedback.IsOpen) { Feedback.Close(); return true; }
            if (!Binds.IsOpen) return false;
            Binds.Close();
            if (_bindsAlone) Leave();
            return true;
        }

        private void Leave()
        {
            Visible = false;
            Content().Items[0].Do();
        }

        private void OpenFeedback()
        {
            Visible = true;
            Feedback.Open(Situation());
            QueueRedraw();
        }

        protected override void DrawUi()
        {
            if (_items.Count == 0 || Binds.IsOpen) return;
            float s = S;
            int px(float v) => Mathf.RoundToInt(v * s);
            var title = new TextStyle { Size = px(40), Color = Colors.White, Bold = true }.Centered();
            var text = new TextStyle { Size = px(18), Color = Colors.White }.Centered();
            var small = new TextStyle { Size = px(14), Color = new Color(0.8f, 0.8f, 0.8f) }.Centered();
            Fill(new Rect2(0, 0, W, H), new Color(0, 0, 0, 0.72f));
            if (Feedback.IsOpen) return;
            float top = Row(0).Position.Y;
            // A solid panel, so what is under it doesn't run through the words.
            var panel = new Rect2((W - 520 * s) / 2f, top - 134 * s, 520 * s, Row(_items.Count - 1).End.Y - top + 200 * s);
            Fill(panel, new Color(0.06f, 0.09f, 0.12f));
            Box(panel, new Color(1f, 1f, 1f, 0.33f), 1f);
            Text(new Rect2(0, top - 110 * s, W, 50 * s), _title, title);
            if (_note != null) Text(new Rect2(0, top - 52 * s, W, 30 * s), _note, small);
            for (int i = 0; i < _items.Count; i++)
            {
                var r = Row(i);
                bool on = i == _selected;
                Fill(r, on ? new Color(0.30f, 0.55f, 0.38f, 0.95f) : new Color(0.18f, 0.18f, 0.21f, 0.92f));
                Box(r, on ? new Color(0.6f, 1f, 0.7f, 0.9f) : new Color(1f, 1f, 1f, 0.25f), on ? 2f : 1f);
                Text(r, _items[i].Label, text);
            }
            Text(new Rect2(0, Row(_items.Count - 1).End.Y + 14 * s, W, 24 * s),
                InputReader.UsingPad ? $"D-pad or stick: choose · {Keybinds.PadLabel(Bind.Click)}: pick · {Keybinds.PadLabel(Bind.Back)}: close"
                    : "Click, or Up and Down with Enter", small);
        }
    }
}
