using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AllTheCircles.Sim;
using Godot;

namespace AllTheCircles.Game
{
    /// <summary>
    /// "Send feedback" on the Esc menu (owner's ask, 2026-12-22): a box to type a note in, over the menu. While it is up the
    /// keyboard is the note's (<see cref="Keybinds.Typing"/>). The ready-made notes are for a controller, which can't type.
    /// It sends off the main thread, and a note that isn't sent stays, also after quitting (user://feedback-draft.txt).
    /// </summary>
    public partial class FeedbackBox : HudCanvas
    {
        private static readonly string[] Quick = { "Something broke", "Too hard", "Too easy", "It stuttered", "That was fun" };
        private const string DraftPath = "user://feedback-draft.txt"; // the details' line, then the note

        // Static, so a note outlives the scene (the flight test is another one), and an answer finds it wherever the player is.
        private static string _note, _details = "", _status = "";
        private static string _tried, _id;
        private static bool _sending, _bad;

        private TextEdit _edit;
        private string _shown; // the note as the text box last had it
        private int _selected;
        private Vector2 _mouse;

        public bool IsOpen { get; private set; }
        public string Status => _status;
        public string Note => _note;
        public static bool Sending => _sending;

        /// <summary>Opens on the note that is still unsent, if there is one, with what was happening when it was written.</summary>
        public void Open(string details)
        {
            if (_edit == null)
            {
                _edit = new TextEdit { PlaceholderText = "What happened, or what would make it better?", WrapMode = TextEdit.LineWrappingMode.Boundary, CaretBlink = true, ContextMenuEnabled = false };
                AddChild(_edit);
            }
            if (_note == null) LoadDraft();
            if (_note.Length == 0) _details = details;
            if (!_sending) _status = "";
            _edit.Text = _shown = _note;
            _edit.SetCaretLine(_edit.GetLineCount() - 1);
            _edit.SetCaretColumn(_edit.GetLine(_edit.GetLineCount() - 1).Length);
            _selected = SendAt;
            _mouse = GetLocalMousePosition();
            IsOpen = Visible = Keybinds.Typing = true;
            Layout();
            _edit.GrabFocus();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = Visible = Keybinds.Typing = false;
            if (_edit.IsInsideTree()) _edit.ReleaseFocus();
            SaveDraft();
        }

        public override void _ExitTree() => Close();

        /// <summary>Ctrl+Enter sends. Taken here, before the text box would make a line of it.</summary>
        public override void _Input(InputEvent e)
        {
            if (!IsOpen || e is not InputEventKey { Pressed: true, Echo: false, CtrlPressed: true, Keycode: Key.Enter or Key.KpEnter }) return;
            GetViewport().SetInputAsHandled();
            Send();
        }

        // ------------------------------------------------------------------ the frame

        private int SendAt => Quick.Length;
        private int BackAt => Quick.Length + 1;
        private int Length => _note.Replace("\r", "").Length;
        private bool CanSend => !_sending && !string.IsNullOrWhiteSpace(_note) && Length <= Feedback.MaxNote;

        public void Tick()
        {
            Layout();
            _edit.Editable = !_sending;
            if (_edit.Text != _shown) { _note = _shown = _edit.Text; _status = ""; } // typed
            else if (_note != _shown) _edit.Text = _shown = _note; // sent: the box empties
            QueueRedraw();

            int n = BackAt + 1;
            _selected = (_selected + InputReader.MenuStep + n) % n; // the D-pad: the arrow keys are the note's
            var mouse = GetLocalMousePosition();
            int under = -1;
            for (int i = 0; i < n; i++) if (Spot(i).HasPoint(mouse)) under = i;
            if (mouse != _mouse && under >= 0) _selected = under;
            _mouse = mouse;
            int pick = InputReader.ActPressed(Bind.Click) ? _selected : InputReader.MousePressed(0) ? under : -1;
            if (pick == BackAt || InputReader.ActPressed(Bind.Back)) Close();
            else if (pick == SendAt) Send();
            else if (pick >= 0 && !_sending)
            {
                string t = _edit.Text.TrimEnd();
                _edit.Text = _shown = _note = (t.Length > 0 ? t + "\n" : "") + Quick[pick] + ". ";
                _status = "";
                _edit.SetCaretLine(_edit.GetLineCount() - 1);
                _edit.SetCaretColumn(_edit.GetLine(_edit.GetLineCount() - 1).Length);
            }
        }

        private static void Send()
        {
            if (_sending || string.IsNullOrWhiteSpace(_note)) return;
            string note = _note.Replace("\r", ""), details = _details;
            if (note.Length > Feedback.MaxNote) return;
            if (_tried != details + "\n" + note) { _tried = details + "\n" + note; _id = Guid.NewGuid().ToString("N"); }
            string id = _id, url = Feedback.RelayUrl;
            _sending = true;
            _bad = false;
            _status = "Sending…";
            Task.Run(async () =>
            {
                var result = await Feedback.Send(url, id, note, details, TimeSpan.FromSeconds(10));
                Callable.From(() => Answered(result)).CallDeferred();
            });
        }

        private static void Answered(Feedback.Result result)
        {
            _sending = false;
            _status = Feedback.Line(result);
            _bad = result != Feedback.Result.Sent;
            if (!_bad) { _note = ""; _tried = null; }
            SaveDraft();
        }

        private static void LoadDraft()
        {
            _note = "";
            using var f = FileAccess.Open(DraftPath, FileAccess.ModeFlags.Read);
            if (f == null || f.GetLength() > 100_000) return;
            string[] parts = f.GetAsText().Split('\n', 2);
            if (parts.Length == 2) (_details, _note) = (parts[0], parts[1]);
        }

        private static void SaveDraft()
        {
            if (_note.Length == 0) { if (FileAccess.FileExists(DraftPath)) DirAccess.RemoveAbsolute(DraftPath); return; }
            using var f = FileAccess.Open(DraftPath, FileAccess.ModeFlags.Write);
            f?.StoreString(_details + "\n" + _note);
        }

        // ------------------------------------------------------------------ drawing

        private float S => Mathf.Max(1f, H / 1080f);
        private Rect2 Frame => new Rect2(W / 2f - 380 * S, H / 2f - 290 * S, 760 * S, 580 * S);

        /// <summary>A button's place: the ready-made notes in a row, then Send and Back.</summary>
        private Rect2 Spot(int i)
        {
            var f = Frame;
            float x = f.Position.X + 30 * S, w = f.Size.X - 60 * S, gap = 10 * S;
            if (i < SendAt)
            {
                float each = (w - gap * (Quick.Length - 1)) / Quick.Length;
                return new Rect2(x + i * (each + gap), f.Position.Y + 330 * S, each, 36 * S);
            }
            float half = (w - gap) / 2f;
            return new Rect2(x + (i - SendAt) * (half + gap), f.End.Y - 78 * S, half, 48 * S);
        }

        private void Layout()
        {
            var f = Frame;
            _edit.Position = new Vector2(f.Position.X + 30 * S, f.Position.Y + 96 * S);
            _edit.Size = new Vector2(f.Size.X - 60 * S, 200 * S);
            _edit.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(18 * S));
        }

        protected override void DrawUi()
        {
            float s = S;
            int px(float v) => Mathf.RoundToInt(v * s);
            var f = Frame;
            var grey = new Color(0.8f, 0.8f, 0.8f);
            var title = new TextStyle { Size = px(30), Color = Colors.White, Bold = true }.Centered();
            var small = new TextStyle { Size = px(14), Color = grey };
            Rect2 Line(float y, float h) => new Rect2(f.Position.X + 30 * s, f.Position.Y + y * s, f.Size.X - 60 * s, h * s);

            Fill(f, new Color(0.09f, 0.09f, 0.11f, 0.97f));
            Box(f, new Color(1f, 1f, 1f, 0.25f), 1f);
            Text(Line(20, 44), "SEND FEEDBACK", title);
            Text(Line(66, 22), "Anyone can read it: it is posted on the game's public GitHub page, without your name.", small.Centered());
            int left = Feedback.MaxNote - Length;
            Text(Line(300, 22), left >= 0 ? $"{left} characters left" : $"{-left} characters too many", left >= 0 ? small : small.With(Hud.Warn));

            var labels = new List<string>(Quick) { _sending ? "Sending…" : InputReader.Prompt("Send (Ctrl+Enter)", "Send"), $"Back ({InputReader.Prompt("Esc", Keybinds.PadLabel(Bind.Back))})" };
            for (int i = 0; i < labels.Count; i++)
            {
                var r = Spot(i);
                bool on = i == _selected, dim = i == SendAt && !CanSend;
                Fill(r, on && !dim ? new Color(0.30f, 0.55f, 0.38f, 0.95f) : new Color(0.18f, 0.18f, 0.21f, 0.92f));
                Box(r, on ? new Color(0.6f, 1f, 0.7f, 0.9f) : new Color(1f, 1f, 1f, 0.25f), on ? 2f : 1f);
                Text(r, labels[i], new TextStyle { Size = px(i < SendAt ? 14 : 18), Color = dim ? new Color(1f, 1f, 1f, 0.4f) : Colors.White }.Centered());
            }

            var wrap = small;
            wrap.Wrap = true;
            Text(Line(382, 66), $"Sent with it: {_details}. Nothing else about you or your PC.", wrap);
            wrap.Size = px(16);
            wrap.Color = _sending ? grey : _bad ? Hud.Amber : Hud.HudGreen;
            Text(Line(446, 48), _status, wrap);
        }
    }
}
